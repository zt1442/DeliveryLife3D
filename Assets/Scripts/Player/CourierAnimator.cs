using System;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Procedural courier animation over authored bone pivots:
    /// Body (hips) / Spine / Head, ArmL/R + ElbowL/R, LegL/R + KneeL/R +
    /// AnkleL/R, EyelidL/R, plus optional Helmet / Hair / Bag groups.
    /// Segmented rigid parts are parented to the pivots (no skinning), so
    /// every pose is a pivot rotation and the rig stays cheap and robust.
    ///
    /// States: Idle (breathing, weight sway, look-around, blink), Walk,
    /// Ride (circular pedal legs, torso lean, hands on bars), Brake (timed
    /// or inferred from deceleration), Pickup (bend + two-hand reach),
    /// Handover (bow + one-hand reach), Celebrate (arms up, hops).
    /// Poses are computed as targets each frame and exponentially damped,
    /// so state changes never snap. Every pivot is optional — missing
    /// pivots are skipped; unwired pivots are found by name in Awake.
    /// The helmet is shown while riding and hidden otherwise (hair shows).
    /// Public API is unchanged from the previous version (Play, SetRiding,
    /// SetRideLean) plus the new Walk/Brake states.
    /// </summary>
    public class CourierAnimator : MonoBehaviour
    {
        [Header("Builder-wired pivots (found by name if left empty)")]
        public Transform body;
        public Transform spine;
        public Transform head;
        public Transform armL;
        public Transform armR;
        public Transform elbowL;
        public Transform elbowR;
        public Transform legL;
        public Transform legR;
        public Transform kneeL;
        public Transform kneeR;
        public Transform ankleL;
        public Transform ankleR;
        public Transform eyelidL;
        public Transform eyelidR;
        public Transform helmet;
        public Transform hair;
        public Transform bag;

        [Header("Tuning")]
        public bool reducedMotion;
        public float bobAmplitude = 0.045f;
        public float pedalFrequency = 7f;
        public float leanDegrees = 14f;

        public string CurrentState { get { return _state; } }
        public bool IsRiding { get { return _riding; } }

        private string _state = "Idle";
        private float _stateTimer;
        private float _stateDuration;
        private bool _riding = true;
        private float _lean;          // -1..1 steering lean input
        private float _speedNorm;     // 0..1
        private float _prevSpeedNorm;
        private float _brakeLean;     // 0..1 inferred braking
        private float _phase;         // pedal / stride phase (radians)
        private float _time;          // idle/breath clock
        private float _blinkTimer = 2.5f;
        private float _blinkPhase;
        private bool _blinking;
        private Transform _crankA;    // optional bicycle crank (sibling vehicle)
        private Transform _crankB;
        private Transform _visualRoot;
        private Vector3 _baseLocalPos;
        private float _vehiclePollTimer;

        // Cached base poses so animation is additive over the authored rig.
        private Vector3 _bodyBasePos;
        private Quaternion _bodyBase, _spineBase, _headBase, _armLBase, _armRBase,
            _elbowLBase, _elbowRBase, _legLBase, _legRBase, _kneeLBase, _kneeRBase,
            _ankleLBase, _ankleRBase, _bagBase;
        private Vector3 _eyelidLBaseScale, _eyelidRBaseScale;

        private struct Pose
        {
            public float bodyPitch, bodyRoll, bodyYaw, bob, shiftZ;
            public float spinePitch;
            public float headPitch, headYaw, headRoll;
            public float armL, armR, spreadL, spreadR, elbowL, elbowR;
            public float legL, legR, kneeL, kneeR, ankleL, ankleR;
            public float bagPitch, bagRoll;

            public static Pose Lerp(Pose a, Pose b, float t)
            {
                Pose p;
                p.bodyPitch = Mathf.Lerp(a.bodyPitch, b.bodyPitch, t);
                p.bodyRoll = Mathf.Lerp(a.bodyRoll, b.bodyRoll, t);
                p.bodyYaw = Mathf.Lerp(a.bodyYaw, b.bodyYaw, t);
                p.bob = Mathf.Lerp(a.bob, b.bob, t);
                p.shiftZ = Mathf.Lerp(a.shiftZ, b.shiftZ, t);
                p.spinePitch = Mathf.Lerp(a.spinePitch, b.spinePitch, t);
                p.headPitch = Mathf.Lerp(a.headPitch, b.headPitch, t);
                p.headYaw = Mathf.Lerp(a.headYaw, b.headYaw, t);
                p.headRoll = Mathf.Lerp(a.headRoll, b.headRoll, t);
                p.armL = Mathf.Lerp(a.armL, b.armL, t);
                p.armR = Mathf.Lerp(a.armR, b.armR, t);
                p.spreadL = Mathf.Lerp(a.spreadL, b.spreadL, t);
                p.spreadR = Mathf.Lerp(a.spreadR, b.spreadR, t);
                p.elbowL = Mathf.Lerp(a.elbowL, b.elbowL, t);
                p.elbowR = Mathf.Lerp(a.elbowR, b.elbowR, t);
                p.legL = Mathf.Lerp(a.legL, b.legL, t);
                p.legR = Mathf.Lerp(a.legR, b.legR, t);
                p.kneeL = Mathf.Lerp(a.kneeL, b.kneeL, t);
                p.kneeR = Mathf.Lerp(a.kneeR, b.kneeR, t);
                p.ankleL = Mathf.Lerp(a.ankleL, b.ankleL, t);
                p.ankleR = Mathf.Lerp(a.ankleR, b.ankleR, t);
                p.bagPitch = Mathf.Lerp(a.bagPitch, b.bagPitch, t);
                p.bagRoll = Mathf.Lerp(a.bagRoll, b.bagRoll, t);
                return p;
            }
        }

        private Pose _pose;
        private bool _poseInit;

        private bool _basesCaptured;

        private void Awake()
        {
            ResolvePivots();
            CaptureBases();
            _baseLocalPos = transform.localPosition;
            FindCranks();
            ApplyHelmet();
        }

        private void ResolvePivots()
        {
            body = Resolve(body, "Body");
            spine = Resolve(spine, "Spine");
            head = Resolve(head, "Head");
            armL = Resolve(armL, "ArmL");
            armR = Resolve(armR, "ArmR");
            elbowL = Resolve(elbowL, "ElbowL");
            elbowR = Resolve(elbowR, "ElbowR");
            legL = Resolve(legL, "LegL");
            legR = Resolve(legR, "LegR");
            kneeL = Resolve(kneeL, "KneeL");
            kneeR = Resolve(kneeR, "KneeR");
            ankleL = Resolve(ankleL, "AnkleL");
            ankleR = Resolve(ankleR, "AnkleR");
            eyelidL = Resolve(eyelidL, "EyelidL");
            eyelidR = Resolve(eyelidR, "EyelidR");
            helmet = Resolve(helmet, "Helmet");
            hair = Resolve(hair, "Hair");
            bag = Resolve(bag, "Bag");
        }

        // Captures the authored (identity-rotation) pivot bases once, so
        // poses stay additive and re-applying a pose never drifts.
        private void CaptureBases()
        {
            if (_basesCaptured) return;
            _basesCaptured = true;
            if (body != null) { _bodyBasePos = body.localPosition; _bodyBase = body.localRotation; }
            if (spine != null) _spineBase = spine.localRotation;
            if (head != null) _headBase = head.localRotation;
            if (armL != null) _armLBase = armL.localRotation;
            if (armR != null) _armRBase = armR.localRotation;
            if (elbowL != null) _elbowLBase = elbowL.localRotation;
            if (elbowR != null) _elbowRBase = elbowR.localRotation;
            if (legL != null) _legLBase = legL.localRotation;
            if (legR != null) _legRBase = legR.localRotation;
            if (kneeL != null) _kneeLBase = kneeL.localRotation;
            if (kneeR != null) _kneeRBase = kneeR.localRotation;
            if (ankleL != null) _ankleLBase = ankleL.localRotation;
            if (ankleR != null) _ankleRBase = ankleR.localRotation;
            if (bag != null) _bagBase = bag.localRotation;
            if (eyelidL != null) _eyelidLBaseScale = eyelidL.localScale;
            if (eyelidR != null) _eyelidRBaseScale = eyelidR.localScale;
        }

        /// <summary>
        /// Applies the static ride pose immediately (hands on grips, feet
        /// mid-pedal-stroke). For edit-mode tools/screenshots, where Update
        /// never runs and the authored T-pose-ish rig would otherwise show
        /// arms hanging beside the thighs. Safe to call repeatedly: bases
        /// are captured once from the authored rig.
        /// </summary>
        public void ApplyRidePosePreview()
        {
            ResolvePivots();
            CaptureBases();
            if (_visualRoot == null) FindCranks();
            _riding = true;
            _state = "Ride";
            _speedNorm = 0f;
            _lean = 0f;
            _brakeLean = 0f;
            _phase = 0.7f; // legs split mid-stroke, left pedal low/front
            Pose target = new Pose();
            target.spreadL = 7f; target.spreadR = 7f;
            target.elbowL = -9f; target.elbowR = -9f;
            target.kneeL = 2f; target.kneeR = 2f;
            target = RideTarget(target, Mathf.Sin(_phase), Mathf.Cos(_phase), 1f);
            _pose = target;
            _poseInit = true;
            ApplyPose(_pose);
            float crankAngle = _phase * Mathf.Rad2Deg + 90f;
            if (_crankA != null) _crankA.localRotation = Quaternion.Euler(crankAngle, 0f, 0f);
            if (_crankB != null) _crankB.localRotation = Quaternion.Euler(crankAngle, 0f, 0f);
            ApplyHelmet();
        }

        private Transform Resolve(Transform wired, string pivotName)
        {
            if (wired != null) return wired;
            Transform[] stack = new Transform[256];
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

        // Optional: spin the bicycle/e-bike crank in sync with the pedal
        // phase. The courier is a sibling of VisualRoot under the player;
        // everything is null-guarded so a different hierarchy just skips it.
        private void FindCranks()
        {
            Transform parent = transform.parent;
            if (parent == null) return;
            Transform visualRoot = parent.Find("VisualRoot");
            _visualRoot = visualRoot;
            if (visualRoot == null) return;
            Transform bike = visualRoot.Find("Bicycle");
            if (bike != null) _crankA = bike.Find("Crank");
            Transform ebike = visualRoot.Find("EBike");
            if (ebike != null) _crankB = ebike.Find("Crank");
        }

        private void ApplyHelmet()
        {
            if (helmet != null) helmet.gameObject.SetActive(_riding);
            if (hair != null) hair.gameObject.SetActive(!_riding);
        }

        /// <summary>
        /// Plays a state: Idle, Walk, Ride (persistent), Brake, Pickup,
        /// Handover, Celebrate (timed, then returns to Ride/Idle).
        /// </summary>
        public void Play(string state)
        {
            if (string.IsNullOrEmpty(state)) return;
            if (Eq(state, "Pickup")) StartTimed("Pickup", 1.3f);
            else if (Eq(state, "Handover")) StartTimed("Handover", 1.3f);
            else if (Eq(state, "Celebrate")) StartTimed("Celebrate", 1.8f);
            else if (Eq(state, "Brake")) StartTimed("Brake", 0.9f);
            else if (Eq(state, "Walk")) { _state = "Walk"; _riding = false; _stateTimer = 0f; ApplyHelmet(); }
            else if (Eq(state, "Ride")) { _state = "Ride"; _riding = true; _stateTimer = 0f; ApplyHelmet(); }
            else if (Eq(state, "Idle")) { _state = "Idle"; _riding = false; _stateTimer = 0f; ApplyHelmet(); }
        }

        private void StartTimed(string state, float duration)
        {
            _state = state;
            _stateDuration = duration;
            _stateTimer = duration;
        }

        private static bool Eq(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public void SetRiding(bool riding)
        {
            _riding = riding;
            if (_stateTimer <= 0f) _state = riding ? "Ride" : "Idle";
            ApplyHelmet();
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
            float motion = reducedMotion ? 0.3f : 1f;
            _time += dt;

            if (_stateTimer > 0f)
            {
                _stateTimer -= dt;
                if (_stateTimer <= 0f) _state = _riding ? "Ride" : "Idle";
            }
            bool timed = _state == "Pickup" || _state == "Handover" ||
                         _state == "Celebrate" || _state == "Brake";
            float gestureT = timed && _stateDuration > 0f
                ? 1f - Mathf.Clamp01(_stateTimer / _stateDuration) : 0f;
            // Eased in/out envelope: smoothstep of a sine hump.
            float env = Mathf.Sin(gestureT * Mathf.PI);
            env = env * env * (3f - 2f * env);

            // Inferred braking: speed dropping fast while riding.
            float decel = dt > 0f ? (_prevSpeedNorm - _speedNorm) / dt : 0f;
            _prevSpeedNorm = _speedNorm;
            float brakeTarget = (_riding && decel > 0.55f && _speedNorm > 0.04f)
                ? Mathf.Clamp01((decel - 0.55f) * 1.4f) : 0f;
            if (_state == "Brake") brakeTarget = Mathf.Max(brakeTarget, env);
            _brakeLean += (brakeTarget - _brakeLean) * (1f - Mathf.Exp(-7f * dt));

            // Phase advance per locomotion state.
            if (_state == "Ride" || (_riding && timed))
                _phase += dt * pedalFrequency * (0.30f + _speedNorm) * motion;
            else if (_state == "Walk")
                _phase += dt * 5.4f * motion;
            else
                _phase += dt * 1.6f;
            float sin = Mathf.Sin(_phase);
            float cos = Mathf.Cos(_phase);
            float breath = Mathf.Sin(_time * 1.7f);

            Pose target = new Pose();
            // Neutral standing defaults (slight elbow bend, arms a touch out).
            target.spreadL = 7f; target.spreadR = 7f;
            target.elbowL = -9f; target.elbowR = -9f;
            target.kneeL = 2f; target.kneeR = 2f;

            if (_state == "Celebrate")
            {
                float hop = Mathf.Abs(Mathf.Sin(gestureT * Mathf.PI * 3f));
                target.bob = hop * 0.15f * motion * env;
                target.bodyPitch = -6f * env;
                target.spinePitch = -8f * env;
                target.headPitch = -14f * env;
                target.headRoll = Mathf.Sin(_phase * 2.2f) * 7f * env * motion;
                target.armL = -158f * env;
                target.armR = -158f * env;
                target.spreadL = 7f + 20f * env;
                target.spreadR = 7f + 20f * env;
                target.elbowL = -12f * env + Mathf.Sin(_phase * 2.2f) * 16f * env;
                target.elbowR = -12f * env - Mathf.Sin(_phase * 2.2f) * 16f * env;
                target.kneeL = 4f + (1f - hop) * 26f * env;
                target.kneeR = 4f + (1f - hop) * 26f * env;
                target.legL = -10f * env;
                target.legR = -10f * env;
                target.ankleL = 14f * hop * env;
                target.ankleR = 14f * hop * env;
                target.bagPitch = Mathf.Sin(gestureT * Mathf.PI * 6f) * 7f * env;
            }
            else if (_state == "Pickup" || _state == "Handover")
            {
                bool pickup = _state == "Pickup";
                target.bodyPitch = (pickup ? 20f : 12f) * env;
                target.spinePitch = (pickup ? 16f : 10f) * env;
                target.bob = -0.07f * env;
                target.shiftZ = 0.05f * env;
                target.headPitch = 16f * env;
                target.kneeL = 4f + 14f * env;
                target.kneeR = 4f + 14f * env;
                target.legL = -7f * env;
                target.legR = -7f * env;
                if (pickup)
                {
                    // Two-hand reach down/forward to lift the package.
                    target.armL = -58f * env;
                    target.armR = -58f * env;
                    target.elbowL = -14f * env - 4f;
                    target.elbowR = -14f * env - 4f;
                    target.spreadL = 7f - 4f * env;
                    target.spreadR = 7f - 4f * env;
                }
                else
                {
                    // One-hand handover reach, other hand steadies the strap.
                    target.armR = -74f * env;
                    target.elbowR = -8f * env - 4f;
                    target.armL = -22f * env;
                    target.elbowL = -52f * env - 6f;
                    target.bodyYaw = -7f * env;
                    target.headYaw = 6f * env;
                }
                target.bagPitch = 9f * env;
            }
            else if (_riding)
            {
                target = RideTarget(target, sin, cos, motion);
            }
            else if (_state == "Walk")
            {
                float swing = 27f * motion;
                target.legL = -swing * sin;
                target.legR = swing * sin;
                // Knee bends while that leg swings through forward.
                target.kneeL = 4f + Mathf.Max(0f, -cos) * 42f * motion;
                target.kneeR = 4f + Mathf.Max(0f, cos) * 42f * motion;
                target.ankleL = Mathf.Clamp(-(target.legL + target.kneeL) * 0.55f, -18f, 24f);
                target.ankleR = Mathf.Clamp(-(target.legR + target.kneeR) * 0.55f, -18f, 24f);
                target.armL = swing * 0.62f * sin;
                target.armR = -swing * 0.62f * sin;
                target.elbowL = -14f - Mathf.Max(0f, sin) * 10f;
                target.elbowR = -14f - Mathf.Max(0f, -sin) * 10f;
                target.bob = Mathf.Abs(Mathf.Sin(_phase)) * 0.035f * motion;
                target.bodyPitch = 4f;
                target.spinePitch = 2f + breath * 0.8f;
                target.bodyRoll = sin * 3.2f * motion;
                target.bodyYaw = sin * 4.5f * motion;
                target.headYaw = Mathf.Sin(_time * 0.45f) * 9f * motion;
                target.headPitch = -2f + Mathf.Sin(_phase * 2f) * 1.6f * motion;
                target.bagRoll = -sin * 4f * motion;
            }
            else // Idle
            {
                target.bob = breath * 0.008f * motion;
                target.bodyRoll = Mathf.Sin(_time * 0.5f) * 1.6f * motion;
                target.bodyYaw = Mathf.Sin(_time * 0.32f) * 2.5f * motion;
                target.spinePitch = 1.5f + breath * 1.6f * motion;
                target.headYaw = (Mathf.Sin(_time * 0.42f) * 13f +
                                  Mathf.Sin(_time * 0.17f) * 7f) * motion;
                target.headPitch = -1f + Mathf.Sin(_time * 0.6f) * 2.4f * motion;
                target.headRoll = Mathf.Sin(_time * 0.5f + 1f) * 2.2f * motion;
                target.armL = Mathf.Sin(_time * 0.5f) * 2.6f * motion;
                target.armR = -Mathf.Sin(_time * 0.5f) * 2.6f * motion;
                target.elbowL = -11f + breath * 2f;
                target.elbowR = -11f + breath * 2f;
                target.kneeL = 3f;
                target.kneeR = 3f;
            }

            // Damp toward target: fast for phase-driven legs, gentler for
            // torso/arms so transitions read as eased, never snapped.
            if (!_poseInit) { _pose = target; _poseInit = true; }
            float rate = timed ? 13f : 9f;
            float t = 1f - Mathf.Exp(-rate * dt);
            Pose damped = Pose.Lerp(_pose, target, t);
            float legT = 1f - Mathf.Exp(-24f * dt);
            damped.legL = Mathf.Lerp(_pose.legL, target.legL, legT);
            damped.legR = Mathf.Lerp(_pose.legR, target.legR, legT);
            damped.kneeL = Mathf.Lerp(_pose.kneeL, target.kneeL, legT);
            damped.kneeR = Mathf.Lerp(_pose.kneeR, target.kneeR, legT);
            damped.ankleL = Mathf.Lerp(_pose.ankleL, target.ankleL, legT);
            damped.ankleR = Mathf.Lerp(_pose.ankleR, target.ankleR, legT);
            _pose = damped;
            ApplyPose(_pose);

            if (_riding)
            {
                float crankAngle = _phase * Mathf.Rad2Deg + 90f; // left pedal up at phase 270deg (foot top)
                if (_crankA != null) _crankA.localRotation = Quaternion.Euler(crankAngle, 0f, 0f);
                if (_crankB != null) _crankB.localRotation = Quaternion.Euler(crankAngle, 0f, 0f);
            }

            // Seated height per vehicle: the car cabin roof is below standing
            // head height, so sink the courier into the seat when it is active.
            _vehiclePollTimer -= dt;
            if (_visualRoot != null && _vehiclePollTimer <= 0f)
            {
                _vehiclePollTimer = 0.25f;
                Transform car = _visualRoot.Find("Car");
                float sink = (car != null && car.gameObject.activeSelf) ? -0.42f : 0f;
                transform.localPosition = _baseLocalPos + new Vector3(0f, sink, 0f);
            }

            UpdateBlink(dt);
        }

        // Seated ride pose, solved against the authored bicycle geometry
        // (player-local): saddle (0,1.0,-0.33), grips (+-0.28,1.09,0.37),
        // bottom bracket (0,0.3,-0.08) with 0.175m cranks; courier anchor
        // (0,0.08,-0.28), shoulder pivots at spine-local (+-0.215,0.42,0),
        // upper arm 0.29m, forearm-to-hand-pivot 0.27m, thigh 0.40m,
        // shin 0.38m. At rest (33deg torso lean, +0.04 shift) the shoulder
        // sits at (+-0.215,1.42,0.04): upper arm near-vertical, forearm
        // near-horizontal puts the hand pivot at (+-0.28,1.13,0.33), palm
        // wrapping the grip. The old pose (arm -40/elbow -30, spread 11)
        // left the hands ~0.25m behind the grips at thigh height.
        private Pose RideTarget(Pose target, float sin, float cos, float motion)
        {
            // Pedal legs: centres put the average ankle over the bottom
            // bracket (sole ~pedal height); extremes reach near-full
            // extension at the bottom and a deep bend at the top.
            float amp = (0.45f + 0.55f * _speedNorm) * motion;
            target.legL = -52f + 22f * sin * amp;
            target.legR = -52f - 22f * sin * amp;
            target.kneeL = 68f - 30f * sin * amp;
            target.kneeR = 68f + 30f * sin * amp;
            target.ankleL = -(target.legL + target.kneeL) * 0.72f;
            target.ankleR = -(target.legR + target.kneeR) * 0.72f;
            // Torso lean grows with speed; brake pitches further forward.
            target.bodyPitch = 20f + _speedNorm * 7f + _brakeLean * 11f;
            target.spinePitch = 13f + _speedNorm * 4f + _brakeLean * 5f;
            target.shiftZ = 0.04f - 0.035f * _brakeLean;
            target.bob = -0.02f + Mathf.Abs(sin) * bobAmplitude
                * (0.4f + 0.6f * _speedNorm) * motion;
            target.bodyRoll = -_lean * leanDegrees * (0.3f + 0.7f * _speedNorm) * motion;
            target.bodyYaw = _lean * 5f * motion;
            // Head up, looking into the turn, countering body roll.
            target.headPitch = -(target.bodyPitch + target.spinePitch) * 0.72f + _brakeLean * 6f;
            target.headYaw = _lean * 17f * motion;
            target.headRoll = _lean * leanDegrees * 0.45f * motion;
            // Hands on grips: arm pitch compensates the extra torso lean
            // with speed/braking so the upper arm stays near-vertical, and
            // the elbows fold deeper under braking instead of the hands
            // diving below the bars. Spread 7 lands the hands at grip
            // width (x=+-0.28) from the +-0.215 shoulders.
            float vib = _speedNorm * motion;
            float leanExtra = _speedNorm * 11f + _brakeLean * 16f;
            target.armL = -36f - leanExtra * 0.85f + sin * 2.2f * vib;
            target.armR = -36f - leanExtra * 0.85f + cos * 2.2f * vib;
            target.elbowL = -86f - _brakeLean * 18f;
            target.elbowR = -86f - _brakeLean * 18f;
            target.spreadL = 7f;
            target.spreadR = 7f;
            target.bagRoll = -target.bodyRoll * 0.35f;
            target.bagPitch = sin * 2.5f * vib;
            return target;
        }

        private void ApplyPose(Pose p)
        {
            if (body != null)
            {
                body.localPosition = _bodyBasePos + new Vector3(0f, p.bob, p.shiftZ);
                body.localRotation = _bodyBase * Quaternion.Euler(p.bodyPitch, p.bodyYaw, p.bodyRoll);
            }
            if (spine != null)
                spine.localRotation = _spineBase * Quaternion.Euler(p.spinePitch, 0f, 0f);
            if (head != null)
                head.localRotation = _headBase * Quaternion.Euler(p.headPitch, p.headYaw, p.headRoll);
            if (armL != null)
                armL.localRotation = _armLBase * Quaternion.Euler(p.armL, 0f, p.spreadL);
            if (armR != null)
                armR.localRotation = _armRBase * Quaternion.Euler(p.armR, 0f, -p.spreadR);
            if (elbowL != null)
                elbowL.localRotation = _elbowLBase * Quaternion.Euler(p.elbowL, 0f, 0f);
            if (elbowR != null)
                elbowR.localRotation = _elbowRBase * Quaternion.Euler(p.elbowR, 0f, 0f);
            if (legL != null)
                legL.localRotation = _legLBase * Quaternion.Euler(p.legL, 0f, 0f);
            if (legR != null)
                legR.localRotation = _legRBase * Quaternion.Euler(p.legR, 0f, 0f);
            if (kneeL != null)
                kneeL.localRotation = _kneeLBase * Quaternion.Euler(p.kneeL, 0f, 0f);
            if (kneeR != null)
                kneeR.localRotation = _kneeRBase * Quaternion.Euler(p.kneeR, 0f, 0f);
            if (ankleL != null)
                ankleL.localRotation = _ankleLBase * Quaternion.Euler(p.ankleL, 0f, 0f);
            if (ankleR != null)
                ankleR.localRotation = _ankleRBase * Quaternion.Euler(p.ankleR, 0f, 0f);
            if (bag != null)
                bag.localRotation = _bagBase * Quaternion.Euler(p.bagPitch, 0f, p.bagRoll);
        }

        private void UpdateBlink(float dt)
        {
            if (eyelidL == null && eyelidR == null) return;
            // Lid pivot sits at the top edge of the eye with the lid mesh
            // below it, so scaling Y up sweeps the lid down over the eye.
            float lidScaleY = 1f;
            if (_blinking)
            {
                _blinkPhase += dt / 0.15f;
                if (_blinkPhase >= 1f)
                {
                    _blinking = false;
                    _blinkPhase = 0f;
                    _blinkTimer = UnityEngine.Random.Range(2.2f, 4.6f);
                }
                else
                {
                    lidScaleY = 1f + Mathf.Sin(_blinkPhase * Mathf.PI) * 1.9f;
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
