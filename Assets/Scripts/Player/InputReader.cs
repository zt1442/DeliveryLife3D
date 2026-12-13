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
    /// Touch has TWO independent channels so controls can never clobber
    /// each other: the virtual joystick (joystickSteer/joystickThrottle,
    /// re-asserted every frame while held) and the press-and-hold buttons
    /// (touchSteer/touchThrottle/touchBrake). Previously both wrote the
    /// same fields on pointer events only, so releasing (or sliding off)
    /// the Gas button zeroed the throttle of a still-held joystick and
    /// the bicycle stopped responding to it. Arbitration in StepInput:
    /// joystick down (brake/reverse) wins over Gas, otherwise the larger
    /// forward throttle wins; steering takes the larger magnitude; the
    /// Brake button overrides throttle in the vehicle.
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

        [Header("Button touch state (written by TouchButton)")]
        public float touchSteer;
        public float touchThrottle;
        public bool touchBrake;

        [Header("Joystick touch state (written by VirtualJoystick)")]
        public float joystickSteer;
        public float joystickThrottle;

        [Header("Tuning")]
        public bool inputEnabled = true;
        public float steerSmoothing = 10f;
        public float throttleSmoothing = 14f;
        [Tooltip("Keyboard/gamepad axis dead zone (legacy Input axes " +
                 "include gamepad sticks; dead zone stops drift).")]
        public float axisDeadZone = 0.12f;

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
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F)
                || Input.GetKeyDown(KeyCode.JoystickButton0)) _interactQueued = true;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)
                || Input.GetKeyDown(KeyCode.JoystickButton7)) _pauseQueued = true;
            if (Input.GetKeyDown(KeyCode.M)
                || Input.GetKeyDown(KeyCode.JoystickButton3)) _mapQueued = true;
            if (Input.GetKeyDown(KeyCode.C)
                || Input.GetKeyDown(KeyCode.JoystickButton2)) _recenterQueued = true;

            if (_recenterQueued && cameraRig != null)
            {
                cameraRig.Recenter();
                _recenterQueued = false;
            }

            // Legacy axes merge WASD/arrows + gamepad left stick.
            // Gamepad triggers/buttons: RT/LT axes are not in the
            // default InputManager, so brake also maps to B / LB.
            StepInput(Time.unscaledDeltaTime,
                ApplyDeadZone(Input.GetAxisRaw("Horizontal")),
                ApplyDeadZone(Input.GetAxisRaw("Vertical")),
                Input.GetKey(KeyCode.Space)
                    || Input.GetKey(KeyCode.JoystickButton1)
                    || Input.GetKey(KeyCode.JoystickButton4));
        }

        /// <summary>
        /// One merge/smooth/write step. Update feeds it the legacy keyboard
        /// axes; the QA harness feeds zeros and drives the touch channels
        /// directly, so joystick behaviour is testable without Play mode.
        /// Joystick alone drives: push up = throttle + steer, push down =
        /// brake/reverse (wins over a held Gas button), left/right = steer.
        /// </summary>
        public void StepInput(float dt, float keyboardSteer,
            float keyboardThrottle, bool keyboardBrake)
        {
            float targetSteer = 0f;
            float targetThrottle = 0f;
            bool brake = false;

            if (inputEnabled)
            {
                // Steering: larger-magnitude touch channel wins.
                float touchSteerMerged =
                    Mathf.Abs(joystickSteer) >= Mathf.Abs(touchSteer)
                        ? joystickSteer : touchSteer;
                // Throttle: joystick pulled down is an explicit
                // brake/reverse and beats Gas; otherwise take the larger
                // forward demand so Gas still works with the stick held.
                float touchThrottleMerged;
                if (joystickThrottle < -0.01f)
                    touchThrottleMerged = joystickThrottle;
                else
                    touchThrottleMerged = Mathf.Max(joystickThrottle, touchThrottle);

                float sensitivity = SteeringSensitivity();
                targetSteer = Mathf.Clamp(
                    keyboardSteer + touchSteerMerged, -1f, 1f) * sensitivity;
                targetSteer = Mathf.Clamp(targetSteer, -1f, 1f);
                targetThrottle = Mathf.Clamp(
                    keyboardThrottle + touchThrottleMerged, -1f, 1f);
                brake = keyboardBrake || touchBrake;
            }

            Steering = Mathf.MoveTowards(Steering, targetSteer, steerSmoothing * dt);
            Throttle = Mathf.MoveTowards(Throttle, targetThrottle, throttleSmoothing * dt);
            // Snap tiny residuals so the vehicle fully stops steering.
            if (targetSteer == 0f && Mathf.Abs(Steering) < 0.01f) Steering = 0f;
            if (targetThrottle == 0f && Mathf.Abs(Throttle) < 0.01f) Throttle = 0f;
            Braking = brake;

            if (vehicle != null)
                vehicle.SetInputs(Throttle, Steering, Braking);
        }

        private float ApplyDeadZone(float value)
        {
            float dz = Mathf.Clamp(axisDeadZone, 0f, 0.5f);
            float mag = Mathf.Abs(value);
            if (mag <= dz) return 0f;
            return Mathf.Sign(value) * (mag - dz) / (1f - dz);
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

        // Joystick channel: separate from the buttons so a button release
        // can never zero a held stick (and vice versa).
        public void SetJoystickSteer(float value) { joystickSteer = Mathf.Clamp(value, -1f, 1f); }
        public void SetJoystickThrottle(float value) { joystickThrottle = Mathf.Clamp(value, -1f, 1f); }
        public void ClearJoystick()
        {
            joystickSteer = 0f;
            joystickThrottle = 0f;
        }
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
            ClearJoystick();
        }

        // Focus loss / tab switch: never leave throttle or steering
        // stuck on (pointer-cancel safety for touch + gamepad).
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) OnDisable();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) OnDisable();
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
