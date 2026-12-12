using System;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Procedural courier animation over simple authored pivots
    /// (Body / Head / ArmL / ArmR / LegL / LegR / EyelidL / EyelidR).
    /// No Animator clips: bob, lean, pedal leg swing, arm poses, timed
    /// pickup/handover/celebrate gestures and eyelid blinking are all driven
    /// in code. Every pivot is optional — missing pivots are skipped, so a
    /// partial rig still works. Pivots left unwired are found by name under
    /// this transform in Awake.
    /// Expansion path: replace Play()/Update poses with Animator clips later;
    /// the public API (Play, SetRiding, SetRideLean) stays the same.
    /// </summary>
    public class CourierAnimator : MonoBehaviour
    {
        [Header("Builder-wired pivots (found by name if left empty)")]
        public Transform body;
        public Transform head;
        public Transform armL;
        public Transform armR;
        public Transform legL;
        public Transform legR;
        public Transform eyelidL;
        public Transform eyelidR;

        [Header("Tuning")]
        public bool reducedMotion;
        public float bobAmplitude = 0.045f;
        public float pedalFrequency = 7f;
        public float leanDegrees = 14f;

        public string CurrentState { get { return _state; } }
        public bool IsRiding { get { return _riding; } }

        private string _state = "Idle";
        private float _stateTimer;
        private bool _riding = true;
        private float _lean;          // -1..1 steering lean input
        private float _speedNorm;     // 0..1
        private float _phase;
        private float _blinkTimer = 2.5f;
        private float _blinkPhase;    // 0 open .. 1 closed progress while blinking
        private bool _blinking;

        // Cached base poses so animation is additive over the authored rig.
        private Vector3 _bodyBasePos;
        private Quaternion _bodyBaseRot, _headBaseRot, _armLBaseRot, _armRBaseRot,
            _legLBaseRot, _legRBaseRot;
        private Vector3 _eyelidLBaseScale, _eyelidRBaseScale;

        private void Awake()
        {
            body = Resolve(body, "Body");
            head = Resolve(head, "Head");
            armL = Resolve(armL, "ArmL");
            armR = Resolve(armR, "ArmR");
            legL = Resolve(legL, "LegL");
            legR = Resolve(legR, "LegR");
            eyelidL = Resolve(eyelidL, "EyelidL");
            eyelidR = Resolve(eyelidR, "EyelidR");

            if (body != null) { _bodyBasePos = body.localPosition; _bodyBaseRot = body.localRotation; }
            if (head != null) _headBaseRot = head.localRotation;
            if (armL != null) _armLBaseRot = armL.localRotation;
            if (armR != null) _armRBaseRot = armR.localRotation;
            if (legL != null) _legLBaseRot = legL.localRotation;
            if (legR != null) _legRBaseRot = legR.localRotation;
            if (eyelidL != null) _eyelidLBaseScale = eyelidL.localScale;
            if (eyelidR != null) _eyelidRBaseScale = eyelidR.localScale;
        }

        private Transform Resolve(Transform wired, string pivotName)
        {
            if (wired != null) return wired;
            // Iterative DFS by exact name (runs once in Awake).
            Transform[] stack = new Transform[64];
            int count = 0;
            stack[count++] = transform;
            while (count > 0)
            {
                Transform node = stack[--count];
                if (node != transform && node.name == pivotName) return node;
                for (int i = 0; i < node.childCount && count < stack.Length; i++)
                    stack[count++] = node.GetChild(i);
            }
            return null;
        }

        /// <summary>
        /// Plays a state: Idle, Ride (persistent), Pickup, Handover,
        /// Celebrate (timed, then returns to Ride/Idle).
        /// </summary>
        public void Play(string state)
        {
            if (string.IsNullOrEmpty(state)) return;
            if (Eq(state, "Pickup")) { _state = "Pickup"; _stateTimer = 1.2f; }
            else if (Eq(state, "Handover")) { _state = "Handover"; _stateTimer = 1.2f; }
            else if (Eq(state, "Celebrate")) { _state = "Celebrate"; _stateTimer = 1.6f; }
            else if (Eq(state, "Ride")) { _state = "Ride"; _riding = true; _stateTimer = 0f; }
            else if (Eq(state, "Idle")) { _state = "Idle"; _riding = false; _stateTimer = 0f; }
        }

        private static bool Eq(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public void SetRiding(bool riding)
        {
            _riding = riding;
            if (_stateTimer <= 0f) _state = riding ? "Ride" : "Idle";
        }

        /// <summary>Called by VehicleController each physics step.</summary>
        public void SetRideLean(float steer, float speedNormalized)
        {
            _lean = Mathf.Clamp(steer, -1f, 1f);
            _speedNorm = Mathf.Clamp01(speedNormalized);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float motionScale = reducedMotion ? 0.3f : 1f;

            if (_stateTimer > 0f)
            {
                _stateTimer -= dt;
                if (_stateTimer <= 0f) _state = _riding ? "Ride" : "Idle";
            }

            bool timed = _state == "Pickup" || _state == "Handover" || _state == "Celebrate";
            float gestureT = 0f;
            if (timed)
            {
                float duration = _state == "Celebrate" ? 1.6f : 1.2f;
                gestureT = 1f - Mathf.Clamp01(_stateTimer / duration);
            }
            // Smooth in/out envelope for gestures: 0 -> 1 -> 0.
            float envelope = Mathf.Sin(gestureT * Mathf.PI);

            float pedalRate = _riding ? pedalFrequency * (0.35f + _speedNorm) : 1.6f;
            _phase += dt * pedalRate;
            float sin = Mathf.Sin(_phase);
            float cos = Mathf.Cos(_phase);

            // ---- Body: bob + steering lean + gesture dip/hop ----
            if (body != null)
            {
                float bob = (_riding ? Mathf.Abs(sin) : sin * 0.4f) * bobAmplitude * motionScale;
                float hop = _state == "Celebrate" ? Mathf.Abs(Mathf.Sin(gestureT * Mathf.PI * 3f)) * 0.16f * motionScale : 0f;
                float dip = (_state == "Pickup" || _state == "Handover") ? -envelope * 0.08f : 0f;
                body.localPosition = _bodyBasePos + new Vector3(0f, bob + hop + dip, 0f);

                float leanZ = -_lean * leanDegrees * (0.3f + 0.7f * _speedNorm) * motionScale;
                float pitchX = _riding ? 6f + _speedNorm * 8f : 0f;
                if (_state == "Pickup" || _state == "Handover") pitchX += envelope * 22f;
                body.localRotation = _bodyBaseRot * Quaternion.Euler(pitchX, 0f, leanZ);
            }

            // ---- Head: counter-lean, look into turns, nod on gestures ----
            if (head != null)
            {
                float yaw = _lean * 18f * motionScale;
                float nod = (_state == "Pickup" || _state == "Handover")
                    ? envelope * 14f
                    : sin * 2f * motionScale;
                head.localRotation = _headBaseRot * Quaternion.Euler(nod, yaw, _lean * leanDegrees * 0.4f);
            }

            // ---- Arms ----
            float armSwingL, armSwingR, armRaiseL, armRaiseR;
            if (_state == "Celebrate")
            {
                armRaiseL = -150f * envelope;
                armRaiseR = -150f * envelope;
                armSwingL = Mathf.Sin(_phase * 2.2f) * 18f * envelope;
                armSwingR = -armSwingL;
            }
            else if (_state == "Pickup" || _state == "Handover")
            {
                // Both arms reach forward/down to take or give the package.
                armRaiseL = -65f * envelope;
                armRaiseR = -65f * envelope;
                armSwingL = 0f;
                armSwingR = 0f;
            }
            else if (_riding)
            {
                // Hands on handlebar/wheel: forward reach, tiny vibration.
                armRaiseL = -52f;
                armRaiseR = -52f;
                armSwingL = sin * 2.5f * _speedNorm * motionScale;
                armSwingR = cos * 2.5f * _speedNorm * motionScale;
            }
            else
            {
                armRaiseL = 0f;
                armRaiseR = 0f;
                armSwingL = sin * 7f * motionScale;
                armSwingR = -sin * 7f * motionScale;
            }
            if (armL != null)
                armL.localRotation = _armLBaseRot * Quaternion.Euler(armRaiseL + armSwingL, 0f, 6f);
            if (armR != null)
                armR.localRotation = _armRBaseRot * Quaternion.Euler(armRaiseR + armSwingR, 0f, -6f);

            // ---- Legs: pedal swing while riding, still otherwise ----
            float legSwing = _riding && !timed ? sin * 34f * (0.4f + 0.6f * _speedNorm) * motionScale : 0f;
            float legBend = _state == "Celebrate" ? envelope * 18f : 0f;
            if (legL != null)
                legL.localRotation = _legLBaseRot * Quaternion.Euler(legSwing - legBend, 0f, 0f);
            if (legR != null)
                legR.localRotation = _legRBaseRot * Quaternion.Euler(-legSwing - legBend, 0f, 0f);

            UpdateBlink(dt);
        }

        private void UpdateBlink(float dt)
        {
            if (eyelidL == null && eyelidR == null) return;
            float lidScaleY = 1f;
            if (_blinking)
            {
                _blinkPhase += dt / 0.14f;
                if (_blinkPhase >= 1f)
                {
                    _blinking = false;
                    _blinkPhase = 0f;
                    _blinkTimer = UnityEngine.Random.Range(2.2f, 4.6f);
                }
                else
                {
                    lidScaleY = 1f - Mathf.Sin(_blinkPhase * Mathf.PI) * 0.9f;
                }
            }
            else
            {
                _blinkTimer -= dt;
                if (_blinkTimer <= 0f) _blinking = true;
            }
            if (eyelidL != null)
                eyelidL.localScale = new Vector3(
                    _eyelidLBaseScale.x, _eyelidLBaseScale.y * lidScaleY, _eyelidLBaseScale.z);
            if (eyelidR != null)
                eyelidR.localScale = new Vector3(
                    _eyelidRBaseScale.x, _eyelidRBaseScale.y * lidScaleY, _eyelidRBaseScale.z);
        }
    }
}
