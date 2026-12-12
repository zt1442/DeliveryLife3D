using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Legacy-input reader (keyboard + touch state written by HUD controls).
    /// Merges keyboard axes with touch fields, applies the saved steering
    /// sensitivity, smooths steering, and writes into the VehicleController
    /// every frame. One-shot actions use a consume pattern so exactly one
    /// consumer handles each press.
    ///
    /// Keys: Horizontal/Vertical axes (arrows/WASD), Space brake, E/F interact,
    /// Esc/P pause, M map, C recenter camera.
    /// </summary>
    public class InputReader : MonoBehaviour
    {
        [Header("Builder-wired references")]
        public VehicleController vehicle;
        public CameraRig cameraRig;
        public SaveService save;

        [Header("Touch state (written by HUD touch controls)")]
        public float touchSteer;
        public float touchThrottle;
        public bool touchBrake;

        [Header("Tuning")]
        public bool inputEnabled = true;
        public float steerSmoothing = 10f;
        public float throttleSmoothing = 14f;

        /// <summary>Current merged, smoothed values actually sent to the vehicle.</summary>
        public float Steering { get; private set; }
        public float Throttle { get; private set; }
        public bool Braking { get; private set; }

        // Frame-true press flags (also consumable).
        public bool InteractPressed { get { return _interactQueued; } }
        public bool PausePressed { get { return _pauseQueued; } }
        public bool MapPressed { get { return _mapQueued; } }
        public bool RecenterPressed { get { return _recenterQueued; } }

        private bool _interactQueued;
        private bool _pauseQueued;
        private bool _mapQueued;
        private bool _recenterQueued;

        private void Update()
        {
            // One-shot keyboard actions are queued even while driving input is
            // disabled (pause menu must still be closable with Esc/P).
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F)) _interactQueued = true;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) _pauseQueued = true;
            if (Input.GetKeyDown(KeyCode.M)) _mapQueued = true;
            if (Input.GetKeyDown(KeyCode.C)) _recenterQueued = true;

            if (_recenterQueued && cameraRig != null)
            {
                cameraRig.Recenter();
                _recenterQueued = false;
            }

            float targetSteer = 0f;
            float targetThrottle = 0f;
            bool brake = false;

            if (inputEnabled)
            {
                float sensitivity = SteeringSensitivity();
                targetSteer = Mathf.Clamp(
                    Input.GetAxisRaw("Horizontal") + touchSteer, -1f, 1f) * sensitivity;
                targetSteer = Mathf.Clamp(targetSteer, -1f, 1f);
                targetThrottle = Mathf.Clamp(
                    Input.GetAxisRaw("Vertical") + touchThrottle, -1f, 1f);
                brake = Input.GetKey(KeyCode.Space) || touchBrake;
            }

            float dt = Time.unscaledDeltaTime;
            Steering = Mathf.MoveTowards(Steering, targetSteer, steerSmoothing * dt);
            Throttle = Mathf.MoveTowards(Throttle, targetThrottle, throttleSmoothing * dt);
            // Snap tiny residuals so the vehicle fully stops steering.
            if (targetSteer == 0f && Mathf.Abs(Steering) < 0.01f) Steering = 0f;
            if (targetThrottle == 0f && Mathf.Abs(Throttle) < 0.01f) Throttle = 0f;
            Braking = brake;

            if (vehicle != null)
                vehicle.SetInputs(Throttle, Steering, Braking);
        }

        private float SteeringSensitivity()
        {
            SaveService svc = save != null ? save : SaveService.Instance;
            if (svc != null && svc.Data != null)
                return Mathf.Clamp(svc.Data.steeringSensitivity, 0.3f, 2f);
            return 1f;
        }

        // ---- Consume pattern -------------------------------------------------

        public bool ConsumeInteract()
        {
            bool value = _interactQueued;
            _interactQueued = false;
            return value;
        }

        public bool ConsumePause()
        {
            bool value = _pauseQueued;
            _pauseQueued = false;
            return value;
        }

        public bool ConsumeMap()
        {
            bool value = _mapQueued;
            _mapQueued = false;
            return value;
        }

        public bool ConsumeRecenter()
        {
            bool value = _recenterQueued;
            _recenterQueued = false;
            return value;
        }

        // ---- HUD button entry points (public, builder/runtime wireable) ------

        public void SetTouchSteer(float value) { touchSteer = Mathf.Clamp(value, -1f, 1f); }
        public void SetTouchThrottle(float value) { touchThrottle = Mathf.Clamp(value, -1f, 1f); }
        public void SetTouchBrake(bool value) { touchBrake = value; }
        public void PressInteract() { _interactQueued = true; }
        public void PressPause() { _pauseQueued = true; }
        public void PressMap() { _mapQueued = true; }
        public void PressRecenter() { _recenterQueued = true; }

        /// <summary>Clears all touch state (e.g. when a modal screen opens).</summary>
        public void ClearTouch()
        {
            touchSteer = 0f;
            touchThrottle = 0f;
            touchBrake = false;
        }

        private void OnDisable()
        {
            ClearTouch();
            Steering = 0f;
            Throttle = 0f;
            Braking = false;
            if (vehicle != null) vehicle.SetInputs(0f, 0f, false);
        }
    }
}
