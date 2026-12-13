using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Arcade vehicle controller. The builder authors seven vehicle visuals as
    /// children of <see cref="visualRoot"/>, each named exactly after its
    /// <see cref="VehicleType"/> (Bicycle, EBike, Scooter, Motorcycle, Car, Van,
    /// Drone); SetVehicle toggles the matching child and re-collects its wheels
    /// (any descendant whose name starts with "Wheel"; "WheelF*" are steered).
    ///
    /// Driving model: simplified bicycle model on a Rigidbody. Forward speed is
    /// driven toward a throttle target with acceleration/brake rates, lateral
    /// velocity is damped by grip, and yaw rate scales with speed and steering.
    /// The Drone ignores gravity and holds a fixed hover height.
    /// No per-frame allocations: all lists/blocks are cached and reused.
    /// </summary>
    public class VehicleController : MonoBehaviour
    {
        [Header("Builder-wired references")]
        public List<VehicleConfig> vehicles = new List<VehicleConfig>();
        public Transform visualRoot;
        public Rigidbody rb;
        public EconomyService economy;
        public CourierAnimator courier;

        [Header("Input (written by InputReader)")]
        public float throttleInput;
        public float steerInput;
        public bool brakeInput;

        [Header("Tuning")]
        public float maxReverseSpeed = 3f;
        public float grip = 9f;
        public float wheelRadius = 0.32f;
        public float droneHoverHeight = 6f;
        public float droneVerticalSpeed = 3f;

        /// <summary>Wheels of the currently active visual (rebuilt on SetVehicle).</summary>
        public List<Transform> wheels = new List<Transform>();

        public VehicleType CurrentType { get; private set; }
        public VehicleConfig CurrentConfig { get; private set; }
        public bool HasVehicle { get { return CurrentConfig != null; } }
        public bool IsDrone { get { return CurrentType == VehicleType.Drone; } }

        // Effective stats after upgrade multipliers (set in SetVehicle).
        public float EffectiveMaxSpeed { get; private set; }
        public float EffectiveAcceleration { get; private set; }
        public float EffectiveBrakeForce { get; private set; }
        public float EffectiveTurnSpeed { get; private set; }
        public int StorageUpgradeLevel { get; private set; }
        public int DurabilityUpgradeLevel { get; private set; }

        /// <summary>Yaw rate applied last FixedUpdate, deg/s (QA/diagnostics).</summary>
        public float YawRateDegPerSec { get; private set; }

        public float SpeedMs { get; private set; }
        public float SpeedKmh { get { return SpeedMs * 3.6f; } }
        public float ForwardSpeedMs { get; private set; }
        public bool IsStopped { get { return SpeedMs < 0.5f; } }
        public float SpeedNormalized
        {
            get { return EffectiveMaxSpeed > 0.01f ? Mathf.Clamp01(SpeedMs / EffectiveMaxSpeed) : 0f; }
        }

        private readonly List<Transform> _frontWheels = new List<Transform>();
        private readonly HashSet<Transform> _frontWheelSet = new HashSet<Transform>();
        private readonly List<Transform> _searchStack = new List<Transform>();
        private readonly List<Renderer> _paintRenderers = new List<Renderer>();
        private MaterialPropertyBlock _paintBlock;
        private float _wheelAngle;
        private float _hoverTargetY;
        private bool _initialized;

        private void Awake()
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (visualRoot == null)
            {
                Transform found = transform.Find("VisualRoot");
                if (found != null) visualRoot = found;
            }
            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            EnsureFrictionlessCapsule();
            _paintBlock = new MaterialPropertyBlock();
            _hoverTargetY = droneHoverHeight;
        }

        private static PhysicsMaterial _frictionless;

        /// <summary>
        /// The arcade controller sets rigidbody velocity directly and
        /// models grip/braking itself, so ground friction must not fight
        /// it. With the default material (dynamic friction 0.6) the
        /// contact solver cancels up to mu*g*dt ~= 0.118 m/s of
        /// tangential velocity per physics step, while the bicycle's
        /// drive adds only acceleration*dt = 4*0.02 = 0.08 m/s per step:
        /// friction wins every step and the bicycle can never start
        /// moving (Harry's on-device report, reproduced in Play mode
        /// 2026-12-13: throttle 1.0, velocity zeroed each step, speed
        /// stuck at exactly 0.08 m/s). A frictionless capsule material
        /// (frictionCombine Minimum, so it wins against any ground
        /// material) is the standard fix for velocity-driven controllers.
        /// </summary>
        private void EnsureFrictionlessCapsule()
        {
            CapsuleCollider cap = GetComponent<CapsuleCollider>();
            if (cap == null) return;
            if (_frictionless == null)
            {
                _frictionless = new PhysicsMaterial("PlayerFrictionless")
                {
                    dynamicFriction = 0f,
                    staticFriction = 0f,
                    bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine = PhysicsMaterialCombine.Minimum,
                };
            }
            cap.sharedMaterial = _frictionless;
        }

        private void Start()
        {
            EnsureFrictionlessCapsule();
            // Bootstrap normally selects the saved vehicle first; this covers a
            // scene run without bootstrap (harness / isolated testing).
            if (!_initialized)
            {
                VehicleType start = VehicleType.Bicycle;
                SaveService save = SaveService.Instance;
                if (save != null && save.Data != null && !string.IsNullOrEmpty(save.Data.selectedVehicle))
                {
                    VehicleType parsed;
                    if (Enum.TryParse(save.Data.selectedVehicle, out parsed)) start = parsed;
                }
                SetVehicle(start);
            }
        }

        private void OnDisable()
        {
            throttleInput = 0f;
            steerInput = 0f;
            brakeInput = false;
        }

        /// <summary>Convenience for InputReader / tests.</summary>
        public void SetInputs(float throttle, float steer, bool brake)
        {
            throttleInput = Mathf.Clamp(throttle, -1f, 1f);
            steerInput = Mathf.Clamp(steer, -1f, 1f);
            brakeInput = brake;
        }

        public VehicleConfig ConfigFor(VehicleType type)
        {
            if (vehicles == null) return null;
            for (int i = 0; i < vehicles.Count; i++)
            {
                if (vehicles[i] != null && vehicles[i].type == type) return vehicles[i];
            }
            return null;
        }

        /// <summary>
        /// Applies config stats, upgrade multipliers and the matching visual.
        /// Safe to call before Start and repeatedly (garage/shop switching).
        /// </summary>
        public void SetVehicle(VehicleType type)
        {
            VehicleConfig config = ConfigFor(type);
            bool changed = !_initialized || type != CurrentType;
            CurrentType = type;
            CurrentConfig = config;
            _initialized = true;

            // Base stats with sane fallbacks if a config asset is missing.
            float maxSpeed = config != null ? config.maxSpeed : 8f;
            float acceleration = config != null ? config.acceleration : 6f;
            float brakeForce = config != null ? config.brakeForce : 10f;
            float turnSpeed = config != null ? config.turnSpeed : 90f;

            // Upgrade multipliers. Stat names per CONTRACTS.md.
            EconomyService eco = economy != null ? economy : EconomyService.Instance;
            int handling = eco != null ? eco.UpgradeLevel(type, "handling") : 0;
            int braking = eco != null ? eco.UpgradeLevel(type, "braking") : 0;
            int energy = eco != null ? eco.UpgradeLevel(type, "energy") : 0;
            StorageUpgradeLevel = eco != null ? eco.UpgradeLevel(type, "storage") : 0;
            DurabilityUpgradeLevel = eco != null ? eco.UpgradeLevel(type, "durability") : 0;

            EffectiveTurnSpeed = turnSpeed * (1f + 0.08f * handling);
            EffectiveBrakeForce = brakeForce * (1f + 0.10f * braking);
            // Energy upgrades raise the achievable top speed slightly; the
            // posted speed limit still applies via the violation system.
            EffectiveMaxSpeed = maxSpeed * (1f + 0.03f * energy);
            EffectiveAcceleration = acceleration;
            // Per-vehicle handling detail (v1.1 configs; fallbacks keep
            // pre-v1.1 assets behaving exactly as before).
            if (config != null)
            {
                grip = config.grip > 0.1f ? config.grip : 9f;
                maxReverseSpeed = config.maxReverseSpeed > 0.1f
                    ? config.maxReverseSpeed : 3f;
                wheelRadius = config.wheelRadius > 0.05f
                    ? config.wheelRadius : 0.32f;
            }

            ToggleVisual(type);
            CollectWheelsAndPaint(type);
            ApplyPaint();

            if (rb != null)
            {
                rb.useGravity = !IsDrone;
                if (IsDrone)
                {
                    _hoverTargetY = droneHoverHeight;
                    Vector3 v = rb.linearVelocity;
                    v.y = 0f;
                    rb.linearVelocity = v;
                }
            }
            if (courier != null)
            {
                // No visible rider on the drone.
                courier.gameObject.SetActive(!IsDrone);
                courier.SetRiding(!IsDrone);
            }

            if (changed) GameEvents.RaiseVehicleChanged(type);
        }

        private void ToggleVisual(VehicleType type)
        {
            if (visualRoot == null) return;
            string wanted = type.ToString();
            for (int i = 0; i < visualRoot.childCount; i++)
            {
                Transform child = visualRoot.GetChild(i);
                child.gameObject.SetActive(child.name == wanted);
            }
        }

        private void CollectWheelsAndPaint(VehicleType type)
        {
            wheels.Clear();
            _frontWheels.Clear();
            _frontWheelSet.Clear();
            _paintRenderers.Clear();
            if (visualRoot == null) return;

            Transform active = visualRoot.Find(type.ToString());
            if (active == null) return;

            // Iterative DFS with a reused stack (no recursion, no allocation
            // beyond the pre-sized lists; runs only on vehicle switch).
            _searchStack.Clear();
            _searchStack.Add(active);
            while (_searchStack.Count > 0)
            {
                int last = _searchStack.Count - 1;
                Transform node = _searchStack[last];
                _searchStack.RemoveAt(last);

                if (node != active)
                {
                    if (node.name.StartsWith("Wheel", StringComparison.Ordinal))
                    {
                        wheels.Add(node);
                        if (node.name.StartsWith("WheelF", StringComparison.Ordinal))
                        {
                            _frontWheels.Add(node);
                            _frontWheelSet.Add(node);
                        }
                    }
                    else if (node.name.StartsWith("Body", StringComparison.Ordinal))
                    {
                        Renderer r = node.GetComponent<Renderer>();
                        if (r != null) _paintRenderers.Add(r);
                    }
                }
                for (int i = node.childCount - 1; i >= 0; i--)
                    _searchStack.Add(node.GetChild(i));
            }
        }

        private void ApplyPaint()
        {
            if (CurrentConfig == null || _paintRenderers.Count == 0) return;
            if (_paintBlock == null) _paintBlock = new MaterialPropertyBlock();
            _paintBlock.Clear();
            _paintBlock.SetColor("_BaseColor", CurrentConfig.paintColor);
            _paintBlock.SetColor("_Color", CurrentConfig.paintColor);
            for (int i = 0; i < _paintRenderers.Count; i++)
            {
                if (_paintRenderers[i] != null)
                    _paintRenderers[i].SetPropertyBlock(_paintBlock);
            }
        }

        /// <summary>Teleport to a spawn pose with zero velocity (respawn/reset).</summary>
        public void ResetToSpawn(Vector3 position, Quaternion rotation)
        {
            throttleInput = 0f;
            steerInput = 0f;
            brakeInput = false;
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = position;
                rb.rotation = rotation;
            }
            else
            {
                transform.SetPositionAndRotation(position, rotation);
            }
            if (IsDrone) _hoverTargetY = droneHoverHeight;
            SpeedMs = 0f;
            ForwardSpeedMs = 0f;
            YawRateDegPerSec = 0f;
        }

        private void FixedUpdate()
        {
            if (rb == null) return;
            float dt = Time.fixedDeltaTime;
            if (dt <= 0f) return;

            Vector3 velocity = rb.linearVelocity;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);

            float forwardSpeed = Vector3.Dot(velocity, forward);
            float lateralSpeed = Vector3.Dot(velocity, right);

            float throttle = Mathf.Clamp(throttleInput, -1f, 1f);
            float steer = Mathf.Clamp(steerInput, -1f, 1f);

            // A sleeping body must never swallow the first input (e.g. the
            // bicycle at spawn after the menu): any drive demand wakes it.
            if ((throttle != 0f || steer != 0f) && rb.IsSleeping())
                rb.WakeUp();

            // Throttle curve: gentler low end for fine control, full
            // demand still reaches full speed (no added latency: the
            // curve is instantaneous, smoothing lives in InputReader).
            float curve = CurrentConfig != null && CurrentConfig.throttleCurve > 0.5f
                ? CurrentConfig.throttleCurve : 1f;
            float shaped = Mathf.Sign(throttle)
                * Mathf.Pow(Mathf.Abs(throttle), curve);
            float targetSpeed;
            if (brakeInput) targetSpeed = 0f;
            else if (shaped >= 0f) targetSpeed = shaped * EffectiveMaxSpeed;
            else targetSpeed = shaped * maxReverseSpeed;

            // Choose rate: braking when stopping or opposing current motion.
            bool braking = brakeInput
                || (Mathf.Abs(targetSpeed) < Mathf.Abs(forwardSpeed)
                    && Mathf.Sign(targetSpeed) == Mathf.Sign(forwardSpeed))
                || (targetSpeed != 0f && forwardSpeed != 0f
                    && Mathf.Sign(targetSpeed) != Mathf.Sign(forwardSpeed));
            float rate;
            if (braking)
            {
                // Released throttle coasts down gently; explicit brake
                // (button / stick down) uses full brake force.
                bool coasting = !brakeInput && Mathf.Abs(throttle) < 0.01f;
                float coast = CurrentConfig != null
                    && CurrentConfig.coastDeceleration > 0.1f
                    ? CurrentConfig.coastDeceleration : 1.6f;
                rate = coasting ? coast : EffectiveBrakeForce;
            }
            else
            {
                // Acceleration tapers near top speed (engine curve):
                // strong launch, calm approach to vmax, no overshoot.
                float speedNorm = Mathf.Clamp01(
                    Mathf.Abs(forwardSpeed) / Mathf.Max(1f, EffectiveMaxSpeed));
                rate = EffectiveAcceleration * (1f - 0.35f * speedNorm);
            }
            forwardSpeed = Mathf.MoveTowards(forwardSpeed, targetSpeed, rate * dt);
            if (brakeInput && Mathf.Abs(forwardSpeed) < 0.05f) forwardSpeed = 0f;

            // Grip kills sideways sliding (arcade feel, no drift unless fast).
            float gripFactor = Mathf.Exp(-grip * dt);
            lateralSpeed *= gripFactor;

            // Steering: yaw rate grows with speed, eases off near top speed,
            // and inverts in reverse like a real vehicle.
            float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 3f)
                * (1f - 0.35f * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / Mathf.Max(1f, EffectiveMaxSpeed)));
            float directionSign = forwardSpeed < -0.05f ? -1f : 1f;
            // Turning-radius model: yaw = v * tan(lock) / wheelbase,
            // capped by the config turn-speed and the speed factor so
            // low-speed manoeuvring is tight and high-speed stable.
            float lockDeg = CurrentConfig != null
                && CurrentConfig.steeringLockDeg > 1f
                ? CurrentConfig.steeringLockDeg : 32f;
            float wheelbase = CurrentConfig != null
                && CurrentConfig.wheelbase > 0.2f
                ? CurrentConfig.wheelbase : 1.1f;
            float radiusYaw = Mathf.Abs(forwardSpeed)
                * Mathf.Tan(Mathf.Abs(steer) * lockDeg * Mathf.Deg2Rad)
                / wheelbase * Mathf.Rad2Deg;
            float yawRate = Mathf.Sign(steer) * directionSign
                * Mathf.Min(radiusYaw, EffectiveTurnSpeed * speedFactor);
            if (IsDrone)
            {
                // Drone yaws freely even while hovering.
                yawRate = steer * EffectiveTurnSpeed;
            }
            YawRateDegPerSec = yawRate;
            if (Mathf.Abs(yawRate) > 0.001f)
            {
                Quaternion yaw = Quaternion.AngleAxis(yawRate * dt, Vector3.up);
                rb.MoveRotation(yaw * rb.rotation);
            }

            Vector3 newVelocity = forward * forwardSpeed + right * lateralSpeed;
            if (IsDrone)
            {
                float yError = _hoverTargetY - rb.position.y;
                newVelocity.y = Mathf.Clamp(yError * 2f, -droneVerticalSpeed, droneVerticalSpeed);
            }
            else
            {
                newVelocity.y = velocity.y; // gravity owns vertical motion
            }
            rb.linearVelocity = newVelocity;

            ForwardSpeedMs = forwardSpeed;
            SpeedMs = Mathf.Sqrt(forwardSpeed * forwardSpeed + lateralSpeed * lateralSpeed);

            SpinWheels(forwardSpeed, steer, dt);

            if (courier != null && !IsDrone)
                courier.SetRideLean(steer, SpeedNormalized);
        }

        private void SpinWheels(float forwardSpeed, float steer, float dt)
        {
            if (wheels.Count == 0) return;
            float radius = Mathf.Max(0.05f, wheelRadius);
            _wheelAngle = Mathf.Repeat(_wheelAngle + forwardSpeed / radius * Mathf.Rad2Deg * dt, 360f);
            float steerAngle = steer * 28f;
            for (int i = 0; i < wheels.Count; i++)
            {
                Transform wheel = wheels[i];
                if (wheel == null) continue;
                bool isFront = _frontWheelSet.Contains(wheel);
                wheel.localRotation = Quaternion.Euler(_wheelAngle, isFront ? steerAngle : 0f, 0f);
            }
        }
    }
}
