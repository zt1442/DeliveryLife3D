using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Third-person follow camera (reconstruction v1.1 brief framing).
    /// Framing defaults (asserted by QAHarness): offset (0, 4.0, -5.6) =
    /// distance 6.9 m, pitch 35.5 deg, height 4.0 m, FOV 60 — inside the
    /// brief range (distance 6-7 m, height 3.5-4.5 m, FOV 58-62).
    /// Vehicle profiles pull back for car/van, tighten for drone.
    /// Legacy serialized values are migrated in Awake.
    /// Critically-damped SmoothDamp follow, heading follow with look-ahead
    /// into turns, subtle speed FOV/distance, sphere-cast collision
    /// pull-in (fast in, slow release), orbit/zoom/recenter, trauma shake
    /// (off under reduced motion), menu-showcase + garage orbit modes.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public enum CameraMode { Follow, MenuShowcase, GarageOrbit }

        [Header("Builder-wired references")]
        public Transform target;
        public VehicleController vehicle;
        public SaveService save;

        [Header("Framing (dist 6.9m, pitch 35.5deg, height 4.0m, FOV 60)")]
        public Vector3 offset = new Vector3(0f, 4.0f, -5.6f);
        public Vector3 lookOffset = new Vector3(0f, 1.15f, 0f);
        public float positionSmoothTime = 0.14f;
        public float rotationSmooth = 9f;
        public float baseFieldOfView = 60f;

        [Header("Orbit / zoom")]
        public float orbitSensitivity = 0.35f;
        public float minPitch = 22f;
        public float maxPitch = 62f;
        public float minDistance = 4.5f;
        public float maxDistance = 11f;
        public float zoomSpeed = 2.5f;
        public bool followHeading = true;
        public float headingFollowRate = 1.6f;
        public float manualOrbitHoldSeconds = 3f;

        [Header("Speed feel (subtle)")]
        public float speedFovBoost = 4f;
        public float speedDistanceBoost = 0.9f;
        public float speedPitchDrop = 3f;
        public float lookAheadMeters = 3.2f;
        public float turnYawLeadDegrees = 11f;

        [Header("Collision avoidance")]
        public bool collisionAvoidance = true;
        public float collisionRadius = 0.35f;
        public float collisionMinDistance = 2.2f;
        public LayerMask collisionMask = ~0;

        [Header("Showcase / garage orbit")]
        public float showcaseRadius = 9f;
        public float showcaseHeight = 3.4f;
        public float showcaseOrbitDegreesPerSecond = 6f;
        public float garageRadius = 6.5f;
        public float garageHeight = 2.3f;
        public float garageOrbitDegreesPerSecond = 10f;
        public float showcaseFieldOfView = 46f;

        [Header("Accessibility")]
        public bool reducedMotion;

        [SerializeField] private Transform menuFocus;
        [SerializeField] private Transform garageFocus;

        public float Yaw { get { return _yaw; } }
        public float Pitch { get { return _pitch; } }
        public float Distance { get { return _distance; } }
        public CameraMode Mode { get { return _mode; } }
        public bool IsShowcase { get { return _mode != CameraMode.Follow; } }
        public float EffectiveDistance { get { return _effectiveDistance; } }
        public float CurrentFieldOfView
        {
            get { return _camera != null ? _camera.fieldOfView : baseFieldOfView; }
        }
        public bool IsReducedMotionActive { get { return IsReducedMotion(); } }

        private Camera _camera;
        private CameraMode _mode = CameraMode.Follow;
        private Transform _showcaseFocus;
        private float _showcaseYaw;
        private float _yaw, _pitch, _distance, _defaultPitch, _defaultDistance;
        private float _effectiveDistance;
        private float _collisionDistance = -1f;
        private Vector3 _velocity, _lookVelocity, _smoothedLookPoint;
        private bool _lookInitialized;
        private float _trauma;
        private float _timeSinceManualOrbit = 999f;
        private float _lastPinchDistance = -1f;
        private bool _initialized;

        private void Awake()
        {
            MigrateLegacyFraming();
            _camera = GetComponent<Camera>();
            if (collisionMask.value == ~0) collisionMask = ~(1 << 5 | 1 << 8); // not UI/minimap
            float mag = Mathf.Max(0.01f, offset.magnitude);
            _distance = Mathf.Clamp(mag, minDistance, maxDistance);
            _pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(offset.y / mag, -1f, 1f)) * Mathf.Rad2Deg,
                minPitch, maxPitch);
            _yaw = target != null ? target.eulerAngles.y
                : Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
            _defaultPitch = _pitch;
            _defaultDistance = _distance;
            _effectiveDistance = _distance;
            _initialized = true;
            SnapToTarget();
        }

        /// <summary>Replace exactly the pre-polish serialized values; respect others.</summary>
        private void MigrateLegacyFraming()
        {
            if ((offset - new Vector3(0f, 14f, -13f)).sqrMagnitude < 0.001f
                || (offset - new Vector3(0f, 6.4f, -8.6f)).sqrMagnitude < 0.001f)
                offset = new Vector3(0f, 4.0f, -5.6f);
            if (Mathf.Approximately(baseFieldOfView, 52f)) baseFieldOfView = 60f;
            if (minDistance >= 6f) minDistance = 4.5f;
            if (maxDistance >= 14f) maxDistance = 11f;
            if (maxPitch >= 72f) maxPitch = 62f;
            if (Mathf.Approximately(positionSmoothTime, 0.18f)) positionSmoothTime = 0.14f;
        }

        // ------------------------------------------------------------- modes
        public void SetFollowMode()
        {
            _mode = CameraMode.Follow;
            _showcaseFocus = null;
            Recenter();
            SnapToTarget();
        }

        /// <summary>Slow menu-backdrop orbit. Null focus = menuFocus/target.</summary>
        public void SetMenuShowcase(Transform focus)
        {
            _mode = CameraMode.MenuShowcase;
            _showcaseFocus = focus != null ? focus : (menuFocus != null ? menuFocus : target);
            _showcaseYaw = transform.eulerAngles.y;
        }
        public void SetMenuShowcase() { SetMenuShowcase(null); }

        /// <summary>Tighter showroom orbit for garage / vehicle shop.</summary>
        public void SetGarageOrbit(Transform focus)
        {
            _mode = CameraMode.GarageOrbit;
            _showcaseFocus = focus != null ? focus : (garageFocus != null ? garageFocus : target);
            _showcaseYaw = transform.eulerAngles.y;
        }
        public void SetGarageOrbit() { SetGarageOrbit(null); }

        public void SetMode(CameraMode mode, Transform focus)
        {
            if (mode == CameraMode.MenuShowcase) SetMenuShowcase(focus);
            else if (mode == CameraMode.GarageOrbit) SetGarageOrbit(focus);
            else SetFollowMode();
        }

        // ------------------------------------------------------------ public
        public void SnapToTarget()
        {
            if (_mode != CameraMode.Follow) { UpdateShowcase(0f, true); return; }
            if (target == null) return;
            transform.position = DesiredPosition(_distance, _pitch);
            _smoothedLookPoint = target.position + lookOffset;
            _lookInitialized = true;
            transform.LookAt(_smoothedLookPoint);
            _velocity = Vector3.zero;
            _lookVelocity = Vector3.zero;
            ApplyFieldOfView(0f, true);
        }

        public void Recenter()
        {
            if (target != null) _yaw = target.eulerAngles.y;
            _pitch = _defaultPitch;
            _distance = _defaultDistance;
            _timeSinceManualOrbit = manualOrbitHoldSeconds;
        }

        /// <summary>Trauma shake 0..1. Ignored under reduced motion.</summary>
        public void Shake(float amount)
        {
            if (IsReducedMotion()) return;
            _trauma = Mathf.Clamp01(_trauma + Mathf.Clamp01(amount));
        }

        /// <summary>Pure framing spec check for QAHarness.</summary>
        public bool IsFramingWithinSpec(out string detail)
        {
            float dist = offset.magnitude;
            float pitch = Mathf.Asin(Mathf.Clamp(offset.y / Mathf.Max(0.01f, dist), -1f, 1f))
                * Mathf.Rad2Deg;
            bool ok = dist >= 5.8f && dist <= 7.4f && pitch >= 28f && pitch <= 45f
                && offset.y >= 3.5f && offset.y <= 4.5f
                && baseFieldOfView >= 58f && baseFieldOfView <= 62f
                && minDistance <= dist && maxDistance >= dist;
            detail = "distance=" + dist.ToString("0.0") + "m pitch=" + pitch.ToString("0.0")
                + "deg height=" + offset.y.ToString("0.0") + "m fov=" + baseFieldOfView;
            return ok;
        }

        /// <summary>Desired follow position for a target pose (tests/tools).</summary>
        public Vector3 ComputeDesiredPosition(Vector3 targetPosition, float yawDegrees)
        {
            float dist = offset.magnitude;
            float pitch = Mathf.Asin(Mathf.Clamp(offset.y / Mathf.Max(0.01f, dist), -1f, 1f))
                * Mathf.Rad2Deg;
            return targetPosition + Quaternion.Euler(pitch, yawDegrees, 0f)
                * new Vector3(0f, 0f, -dist);
        }

        private bool IsReducedMotion()
        {
            if (reducedMotion) return true;
            SaveService svc = save != null ? save : SaveService.Instance;
            return svc != null && svc.Data != null && svc.Data.reducedMotion;
        }

        private Vector3 DesiredPosition(float distance, float pitch)
        {
            return target.position + Quaternion.Euler(pitch, _yaw, 0f)
                * new Vector3(0f, 0f, -distance);
        }

        private void LateUpdate()
        {
            if (!_initialized) return;
            float dt = Time.unscaledDeltaTime;
            if (_mode != CameraMode.Follow) { UpdateShowcase(dt, false); return; }
            if (target == null) return;
            _timeSinceManualOrbit += dt;
            HandleOrbitInput(dt);
            HandleZoomInput();

            float speedNorm = vehicle != null && vehicle.HasVehicle ? vehicle.SpeedNormalized : 0f;
            bool reduced = IsReducedMotion();
            float steer = vehicle != null ? vehicle.steerInput : 0f;

            if (followHeading && _timeSinceManualOrbit > manualOrbitHoldSeconds
                && (vehicle == null || vehicle.SpeedMs > 1.5f))
            {
                float lead = reduced ? 0f : steer * speedNorm * turnYawLeadDegrees;
                float rate = headingFollowRate * (reduced ? 0.7f : 1f);
                _yaw = Mathf.LerpAngle(_yaw, target.eulerAngles.y + lead,
                    1f - Mathf.Exp(-rate * dt));
            }

            float wantedDistance = _distance * VehicleDistanceScale()
                + (reduced ? 0f : speedNorm * speedDistanceBoost);
            float wantedPitch = Mathf.Clamp(
                _pitch - (reduced ? 0f : speedNorm * speedPitchDrop), minPitch, maxPitch);
            Vector3 lookAnchor = target.position + lookOffset;
            float clear = CollisionClearDistance(lookAnchor, wantedDistance, wantedPitch, dt);
            _effectiveDistance = clear;

            // Critically-damped spring: no overshoot.
            transform.position = Vector3.SmoothDamp(transform.position,
                DesiredPosition(clear, wantedPitch), ref _velocity,
                positionSmoothTime, Mathf.Infinity, dt);

            Vector3 forward = target.forward; forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 lookPoint = lookAnchor
                + forward * (reduced ? lookAheadMeters * 0.4f : speedNorm * lookAheadMeters)
                + right * (reduced ? 0f : steer * speedNorm * 1.4f);
            if (!_lookInitialized) { _smoothedLookPoint = lookPoint; _lookInitialized = true; }
            _smoothedLookPoint = Vector3.SmoothDamp(_smoothedLookPoint, lookPoint,
                ref _lookVelocity, 0.12f, Mathf.Infinity, dt);

            Vector3 toLook = _smoothedLookPoint - transform.position;
            if (toLook.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(toLook.normalized, Vector3.up),
                    1f - Mathf.Exp(-rotationSmooth * dt));
            }
            ApplyFieldOfView(reduced ? 0f : speedNorm, false);
            ApplyShake(dt);
        }

        private void ApplyFieldOfView(float speedNorm, bool snap)
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera == null) return;
            float wanted = _mode == CameraMode.Follow
                ? baseFieldOfView + VehicleFovOffset() + speedNorm * speedFovBoost
                : showcaseFieldOfView;
            _camera.fieldOfView = snap ? wanted
                : Mathf.MoveTowards(_camera.fieldOfView, wanted, Time.unscaledDeltaTime * 14f);
        }

        private float CollisionClearDistance(Vector3 anchor, float wanted, float pitch, float dt)
        {
            if (!collisionAvoidance) return wanted;
            Vector3 direction = Quaternion.Euler(pitch, _yaw, 0f) * new Vector3(0f, 0f, -1f);
            float clear = wanted;
            RaycastHit hit;
            if (Physics.SphereCast(anchor, collisionRadius, direction, out hit, wanted,
                    collisionMask, QueryTriggerInteraction.Ignore)
                && (target == null || !hit.transform.IsChildOf(target)))
            {
                clear = Mathf.Clamp(hit.distance, collisionMinDistance, wanted);
            }
            if (_collisionDistance < 0f || clear < _collisionDistance)
                _collisionDistance = clear; // pull in immediately
            else
                _collisionDistance = Mathf.MoveTowards(_collisionDistance, clear, dt * 6f);
            return Mathf.Min(wanted, _collisionDistance);
        }

        private void UpdateShowcase(float dt, bool snap)
        {
            Transform focus = _showcaseFocus != null ? _showcaseFocus : target;
            if (focus == null) return;
            bool garage = _mode == CameraMode.GarageOrbit;
            float radius = garage ? garageRadius : showcaseRadius;
            float height = garage ? garageHeight : showcaseHeight;
            float orbitSpeed = IsReducedMotion() ? 0f
                : (garage ? garageOrbitDegreesPerSecond : showcaseOrbitDegreesPerSecond);

            if (Input.GetMouseButton(0) || Input.GetMouseButton(1))
                _showcaseYaw += Input.GetAxis("Mouse X") * orbitSensitivity * 90f * dt;
            else
                _showcaseYaw += orbitSpeed * dt;

            float rad = _showcaseYaw * Mathf.Deg2Rad;
            Vector3 desired = focus.position + new Vector3(
                Mathf.Sin(rad) * radius, height, -Mathf.Cos(rad) * radius);
            if (snap) { transform.position = desired; _velocity = Vector3.zero; }
            else transform.position = Vector3.SmoothDamp(transform.position, desired,
                ref _velocity, 0.35f, Mathf.Infinity, dt);

            Vector3 toLook = focus.position + Vector3.up * 1.1f - transform.position;
            if (toLook.sqrMagnitude > 0.0001f)
            {
                Quaternion rot = Quaternion.LookRotation(toLook.normalized, Vector3.up);
                transform.rotation = snap ? rot
                    : Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-6f * dt));
            }
            ApplyFieldOfView(0f, snap);
        }

        /// <summary>Per-vehicle camera profile: bigger vehicles sit
        /// further back so the body never fills the frame.</summary>
        private float VehicleDistanceScale()
        {
            if (vehicle == null) return 1f;
            switch (vehicle.CurrentType)
            {
                case VehicleType.Car: return 1.22f;
                case VehicleType.Van: return 1.32f;
                case VehicleType.Motorcycle: return 1.08f;
                case VehicleType.Drone: return 0.9f;
                default: return 1f; // bicycle / e-bike / scooter
            }
        }

        private float VehicleFovOffset()
        {
            if (vehicle == null) return 0f;
            switch (vehicle.CurrentType)
            {
                case VehicleType.Car:
                case VehicleType.Van: return -2f;
                case VehicleType.Drone: return 2f;
                default: return 0f;
            }
        }

        private void HandleOrbitInput(float dt)
        {
            // Mouse camera drag: left or right button (desktop). Left
            // drag is ignored while the pointer is over UI so HUD
            // buttons/joystick keep priority; touch uses the joystick.
            bool left = Input.GetMouseButton(0) && Input.touchCount == 0;
            if (left && UnityEngine.EventSystems.EventSystem.current != null
                && UnityEngine.EventSystems.EventSystem.current
                    .IsPointerOverGameObject())
                left = false;
            if (!left && !Input.GetMouseButton(1)) return;
            float dx = Input.GetAxis("Mouse X");
            float dy = Input.GetAxis("Mouse Y");
            if (Mathf.Abs(dx) <= 0.0001f && Mathf.Abs(dy) <= 0.0001f) return;
            _yaw += dx * orbitSensitivity * 60f * dt;
            _pitch = Mathf.Clamp(_pitch - dy * orbitSensitivity * 60f * dt, minPitch, maxPitch);
            _timeSinceManualOrbit = 0f;
        }

        private void HandleZoomInput()
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.0001f)
            {
                _distance = Mathf.Clamp(_distance - scroll * zoomSpeed * 10f, minDistance, maxDistance);
                _timeSinceManualOrbit = 0f;
            }
            if (Input.touchCount == 2)
            {
                float pinch = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
                if (_lastPinchDistance > 0f)
                {
                    _distance = Mathf.Clamp(
                        _distance - (pinch - _lastPinchDistance) * 0.02f, minDistance, maxDistance);
                    _timeSinceManualOrbit = 0f;
                }
                _lastPinchDistance = pinch;
            }
            else _lastPinchDistance = -1f;
        }

        private void ApplyShake(float dt)
        {
            if (_trauma <= 0f) return;
            _trauma = Mathf.Max(0f, _trauma - dt * 1.6f);
            if (IsReducedMotion()) { _trauma = 0f; return; }
            float strength = _trauma * _trauma * 0.35f;
            float t = Time.unscaledTime * 42f;
            transform.position += new Vector3(
                Mathf.Sin(t * 1.13f), Mathf.Sin(t * 1.71f + 1.3f), Mathf.Sin(t * 0.97f + 2.1f))
                * strength;
        }
    }
}
