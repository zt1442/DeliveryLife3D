using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Elevated follow camera. Orbits around the target with right-mouse drag,
    /// zooms with the mouse wheel / two-finger pinch, gently auto-aligns behind
    /// the vehicle while driving, recenters on demand (C key via InputReader),
    /// and supports trauma-based shake (disabled by reduced motion).
    /// Position uses SmoothDamp; rotation slerps toward the look target.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        [Header("Builder-wired references")]
        public Transform target;
        public VehicleController vehicle;
        public SaveService save;

        [Header("Framing")]
        public Vector3 offset = new Vector3(0f, 14f, -13f);
        public Vector3 lookOffset = new Vector3(0f, 1.2f, 0f);
        public float positionSmoothTime = 0.18f;
        public float rotationSmooth = 8f;

        [Header("Orbit / zoom")]
        public float orbitSensitivity = 0.35f;
        public float minPitch = 25f;
        public float maxPitch = 72f;
        public float minDistance = 10f;
        public float maxDistance = 28f;
        public float zoomSpeed = 2.5f;
        public bool followHeading = true;
        public float headingFollowRate = 1.2f;
        public float manualOrbitHoldSeconds = 3f;

        [Header("Accessibility")]
        public bool reducedMotion;

        public float Yaw { get { return _yaw; } }
        public float Pitch { get { return _pitch; } }
        public float Distance { get { return _distance; } }

        private float _yaw;
        private float _pitch;
        private float _distance;
        private float _defaultPitch;
        private float _defaultDistance;
        private Vector3 _velocity;
        private float _trauma;
        private float _timeSinceManualOrbit = 999f;
        private float _lastPinchDistance = -1f;
        private bool _initialized;

        private void Awake()
        {
            _distance = Mathf.Max(1f, offset.magnitude);
            _pitch = Mathf.Asin(Mathf.Clamp(offset.y / _distance, -1f, 1f)) * Mathf.Rad2Deg;
            _yaw = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
            _defaultPitch = _pitch;
            _defaultDistance = _distance;
            _initialized = true;
            SnapToTarget();
        }

        /// <summary>Immediately places the camera at the desired pose.</summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            transform.position = DesiredPosition();
            transform.LookAt(target.position + lookOffset);
            _velocity = Vector3.zero;
        }

        /// <summary>Smoothly swings behind the target and restores default framing.</summary>
        public void Recenter()
        {
            if (target != null) _yaw = target.eulerAngles.y;
            _pitch = _defaultPitch;
            _distance = _defaultDistance;
            _timeSinceManualOrbit = manualOrbitHoldSeconds; // allow heading follow again
        }

        /// <summary>Adds shake trauma (0..1). Ignored under reduced motion.</summary>
        public void Shake(float amount)
        {
            if (IsReducedMotion()) return;
            _trauma = Mathf.Clamp01(_trauma + Mathf.Clamp01(amount));
        }

        private bool IsReducedMotion()
        {
            if (reducedMotion) return true;
            SaveService svc = save != null ? save : SaveService.Instance;
            return svc != null && svc.Data != null && svc.Data.reducedMotion;
        }

        private Vector3 DesiredPosition()
        {
            Quaternion orbit = Quaternion.Euler(_pitch, _yaw, 0f);
            return target.position + orbit * new Vector3(0f, 0f, -_distance);
        }

        private void LateUpdate()
        {
            if (!_initialized || target == null) return;
            float dt = Time.unscaledDeltaTime;
            _timeSinceManualOrbit += dt;

            HandleOrbitInput(dt);
            HandleZoomInput();

            // Gentle heading follow while driving, unless the player recently
            // orbited manually.
            if (followHeading && _timeSinceManualOrbit > manualOrbitHoldSeconds)
            {
                bool moving = vehicle == null || vehicle.SpeedMs > 2f;
                if (moving)
                {
                    float targetYaw = target.eulerAngles.y;
                    _yaw = Mathf.LerpAngle(_yaw, targetYaw,
                        1f - Mathf.Exp(-headingFollowRate * dt));
                }
            }

            Vector3 desired = DesiredPosition();
            transform.position = Vector3.SmoothDamp(
                transform.position, desired, ref _velocity, positionSmoothTime,
                Mathf.Infinity, dt);

            Vector3 lookPoint = target.position + lookOffset;
            Vector3 toLook = lookPoint - transform.position;
            if (toLook.sqrMagnitude > 0.0001f)
            {
                Quaternion desiredRotation = Quaternion.LookRotation(toLook.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, desiredRotation,
                    1f - Mathf.Exp(-rotationSmooth * dt));
            }

            ApplyShake(dt);
        }

        private void HandleOrbitInput(float dt)
        {
            if (Input.GetMouseButton(1))
            {
                float dx = Input.GetAxis("Mouse X");
                float dy = Input.GetAxis("Mouse Y");
                if (Mathf.Abs(dx) > 0.0001f || Mathf.Abs(dy) > 0.0001f)
                {
                    _yaw += dx * orbitSensitivity * 60f * dt;
                    _pitch = Mathf.Clamp(_pitch - dy * orbitSensitivity * 60f * dt, minPitch, maxPitch);
                    _timeSinceManualOrbit = 0f;
                }
            }
        }

        private void HandleZoomInput()
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.0001f)
                _distance = Mathf.Clamp(_distance - scroll * zoomSpeed * 10f, minDistance, maxDistance);

            // Two-finger pinch zoom.
            if (Input.touchCount == 2)
            {
                Vector2 a = Input.GetTouch(0).position;
                Vector2 b = Input.GetTouch(1).position;
                float pinch = Vector2.Distance(a, b);
                if (_lastPinchDistance > 0f)
                {
                    float delta = (pinch - _lastPinchDistance) * 0.02f;
                    _distance = Mathf.Clamp(_distance - delta, minDistance, maxDistance);
                }
                _lastPinchDistance = pinch;
            }
            else
            {
                _lastPinchDistance = -1f;
            }
        }

        private void ApplyShake(float dt)
        {
            if (_trauma <= 0f) return;
            _trauma = Mathf.Max(0f, _trauma - dt * 1.6f);
            if (IsReducedMotion()) { _trauma = 0f; return; }
            float strength = _trauma * _trauma * 0.45f;
            float t = Time.unscaledTime * 42f;
            Vector3 shakeOffset = new Vector3(
                Mathf.Sin(t * 1.13f), Mathf.Sin(t * 1.71f + 1.3f), Mathf.Sin(t * 0.97f + 2.1f))
                * strength;
            transform.position += shakeOffset;
        }
    }
}
