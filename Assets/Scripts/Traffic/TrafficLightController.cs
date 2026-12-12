using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Coordinated two-approach traffic signal. Phases are mutually exclusive
    /// by construction: North-South and East-West can never be green/amber at
    /// the same time, and every change passes through an all-red clearance.
    /// Cycle: NS green (8s) -> NS amber (2s) -> all red (1s) -> EW green (8s)
    /// -> EW amber (2s) -> all red (1s). Intersections coordinate via
    /// <see cref="phaseOffset"/> (e.g. half-cycle offset on alternating
    /// junctions creates a green wave).
    ///
    /// Lamps: nsLamps / ewLamps hold renderers in repeating R, A, G order
    /// (one triple per signal head on that approach). Lamp colours are applied
    /// with a cached MaterialPropertyBlock — no material clones, and lamps are
    /// only refreshed on phase change.
    ///
    /// Approach indices: 0 = North-South, 1 = East-West.
    /// PedestriansCanCrossNS means a pedestrian travelling north/south (i.e.
    /// crossing the east-west roadway) may cross; that is safe while EW
    /// traffic faces red, i.e. during the NS green phase. Vice versa for EW.
    /// </summary>
    public class TrafficLightController : MonoBehaviour
    {
        public enum Phase
        {
            NorthSouthGreen,
            NorthSouthAmber,
            AllRed1,
            EastWestGreen,
            EastWestAmber,
            AllRed2
        }

        [Header("Builder-wired lamp renderers (repeating R, A, G triples)")]
        public List<Renderer> nsLamps = new List<Renderer>();
        public List<Renderer> ewLamps = new List<Renderer>();

        [Header("Timings (seconds)")]
        public float greenSeconds = 8f;
        public float amberSeconds = 2f;
        public float allRedSeconds = 1f;
        public float phaseOffset = 0f;
        public bool autoCycle = true;

        [Header("Lamp colours")]
        public Color redOn = new Color(1f, 0.15f, 0.12f);
        public Color amberOn = new Color(1f, 0.65f, 0.1f);
        public Color greenOn = new Color(0.15f, 0.9f, 0.35f);
        public Color redOff = new Color(0.25f, 0.05f, 0.05f);
        public Color amberOff = new Color(0.28f, 0.18f, 0.04f);
        public Color greenOff = new Color(0.04f, 0.22f, 0.09f);

        public Phase CurrentPhase { get; private set; }
        public float PhaseTimeRemaining { get { return Mathf.Max(0f, _phaseDuration - _phaseTimer); } }
        public float CycleDuration { get { return 2f * (greenSeconds + amberSeconds + allRedSeconds); } }

        public bool PedestriansCanCrossNS { get { return CurrentPhase == Phase.NorthSouthGreen; } }
        public bool PedestriansCanCrossEW { get { return CurrentPhase == Phase.EastWestGreen; } }

        private float _phaseTimer;
        private float _phaseDuration;
        private MaterialPropertyBlock _block;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            CurrentPhase = Phase.NorthSouthGreen;
            _phaseDuration = DurationFor(CurrentPhase);
            _phaseTimer = 0f;
            // Apply coordination offset by fast-forwarding the cycle.
            float offset = Mathf.Repeat(phaseOffset, Mathf.Max(0.01f, CycleDuration));
            while (offset > 0f)
            {
                float remaining = _phaseDuration - _phaseTimer;
                if (offset < remaining)
                {
                    _phaseTimer += offset;
                    offset = 0f;
                }
                else
                {
                    offset -= remaining;
                    AdvancePhase();
                }
            }
            RefreshLamps();
        }

        private void Update()
        {
            if (!autoCycle) return;
            _phaseTimer += Time.deltaTime;
            while (_phaseTimer >= _phaseDuration)
            {
                _phaseTimer -= _phaseDuration;
                AdvancePhase();
            }
        }

        public float DurationFor(Phase phase)
        {
            switch (phase)
            {
                case Phase.NorthSouthGreen:
                case Phase.EastWestGreen: return Mathf.Max(0.1f, greenSeconds);
                case Phase.NorthSouthAmber:
                case Phase.EastWestAmber: return Mathf.Max(0.1f, amberSeconds);
                default: return Mathf.Max(0.1f, allRedSeconds);
            }
        }

        /// <summary>Moves to the next phase and refreshes lamps. Used by the
        /// cycle, by coordination offsets, and by QA harness checks.</summary>
        public void AdvancePhase()
        {
            CurrentPhase = (Phase)(((int)CurrentPhase + 1) % 6);
            _phaseDuration = DurationFor(CurrentPhase);
            RefreshLamps();
        }

        /// <summary>Forces a phase (tests / scripted events).</summary>
        public void SetPhase(Phase phase)
        {
            CurrentPhase = phase;
            _phaseTimer = 0f;
            _phaseDuration = DurationFor(phase);
            RefreshLamps();
        }

        /// <summary>True only on a strict red for the approach (amber is not red,
        /// so crossing on amber is not a red-light violation).</summary>
        public bool IsRedForApproach(int approach)
        {
            if (approach == 0)
            {
                return CurrentPhase == Phase.AllRed1
                    || CurrentPhase == Phase.EastWestGreen
                    || CurrentPhase == Phase.EastWestAmber
                    || CurrentPhase == Phase.AllRed2;
            }
            return CurrentPhase == Phase.AllRed2
                || CurrentPhase == Phase.NorthSouthGreen
                || CurrentPhase == Phase.NorthSouthAmber
                || CurrentPhase == Phase.AllRed1;
        }

        public bool IsGreenForApproach(int approach)
        {
            return approach == 0
                ? CurrentPhase == Phase.NorthSouthGreen
                : CurrentPhase == Phase.EastWestGreen;
        }

        public bool IsAmberForApproach(int approach)
        {
            return approach == 0
                ? CurrentPhase == Phase.NorthSouthAmber
                : CurrentPhase == Phase.EastWestAmber;
        }

        /// <summary>Vehicles may proceed only on green (amber = stop if able).</summary>
        public bool CanProceed(int approach)
        {
            return IsGreenForApproach(approach);
        }

        private void RefreshLamps()
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            ApplyLamps(nsLamps, IsGreenForApproach(0), IsAmberForApproach(0));
            ApplyLamps(ewLamps, IsGreenForApproach(1), IsAmberForApproach(1));
        }

        private void ApplyLamps(List<Renderer> lamps, bool green, bool amber)
        {
            if (lamps == null) return;
            bool red = !green && !amber;
            for (int i = 0; i < lamps.Count; i++)
            {
                Renderer lamp = lamps[i];
                if (lamp == null) continue;
                Color color;
                switch (i % 3)
                {
                    case 0: color = red ? redOn : redOff; break;
                    case 1: color = amber ? amberOn : amberOff; break;
                    default: color = green ? greenOn : greenOff; break;
                }
                _block.Clear();
                _block.SetColor("_BaseColor", color);
                _block.SetColor("_Color", color);
                _block.SetColor("_EmissionColor", color);
                lamp.SetPropertyBlock(_block);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            greenSeconds = Mathf.Max(0.1f, greenSeconds);
            amberSeconds = Mathf.Max(0.1f, amberSeconds);
            allRedSeconds = Mathf.Max(0.1f, allRedSeconds);
        }
#endif
    }
}
