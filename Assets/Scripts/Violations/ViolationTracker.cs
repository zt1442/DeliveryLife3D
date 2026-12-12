using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Records per-order traffic violations with per-type dedup cooldowns
    /// (5s, collision 3s). Fines are itemized per mission, so records are
    /// only stored while <see cref="Tracking"/> is true (OrderManager turns
    /// it on at accept, off at settle). Outside an order the player still
    /// gets a warning notification, but no fine is stored.
    /// </summary>
    public class ViolationTracker : MonoBehaviour
    {
        public static ViolationTracker Instance { get; private set; }

        public GameConfig config;

        public List<ViolationRecord> CurrentOrderViolations = new List<ViolationRecord>();

        /// <summary>
        /// Defaults true so headless logic tests can Record() directly;
        /// OrderManager.Awake switches it off until the first order, and
        /// BeginOrder() clears any stale records.
        /// </summary>
        public bool Tracking = true;

        public const float DefaultCooldownSeconds = 5f;
        public const float CollisionCooldownSeconds = 3f;

        // Last-recorded time per ViolationType (index = enum value).
        private readonly float[] lastRecordedAt = new float[6];
        private readonly bool[] hasRecorded = new bool[6];

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static float CooldownFor(ViolationType type)
        {
            return type == ViolationType.Collision
                ? CollisionCooldownSeconds
                : DefaultCooldownSeconds;
        }

        public static string DisplayName(ViolationType type)
        {
            switch (type)
            {
                case ViolationType.RedLight: return "Red light";
                case ViolationType.Speeding: return "Speeding";
                case ViolationType.WrongWay: return "Wrong way";
                case ViolationType.Sidewalk: return "Sidewalk riding";
                case ViolationType.Collision: return "Collision";
                case ViolationType.IllegalParking: return "Illegal parking";
                default: return type.ToString();
            }
        }

        /// <summary>Starts a fresh violation sheet for a newly accepted order.</summary>
        public void BeginOrder()
        {
            Clear();
            Tracking = true;
        }

        public void Clear()
        {
            if (CurrentOrderViolations == null)
                CurrentOrderViolations = new List<ViolationRecord>();
            else
                CurrentOrderViolations.Clear();
            for (int i = 0; i < hasRecorded.Length; i++)
                hasRecorded[i] = false;
        }

        /// <summary>
        /// Records a violation unless the same type fired inside its cooldown.
        /// Returns true when a record was stored.
        /// </summary>
        public bool Record(ViolationType type)
        {
            int index = (int)type;
            float now = Time.time;
            if (index >= 0 && index < hasRecorded.Length && hasRecorded[index] &&
                now - lastRecordedAt[index] < CooldownFor(type))
                return false;

            if (index >= 0 && index < hasRecorded.Length)
            {
                hasRecorded[index] = true;
                lastRecordedAt[index] = now;
            }

            int fine = config != null
                ? config.FineFor(type)
                : SettlementCalculator.DefaultFineFor(type);

            if (!Tracking)
            {
                GameEvents.RaiseNotification("Warning: " + DisplayName(type));
                return false;
            }

            if (CurrentOrderViolations == null)
                CurrentOrderViolations = new List<ViolationRecord>();
            var record = new ViolationRecord(type, fine, now);
            CurrentOrderViolations.Add(record);
            GameEvents.RaiseViolationRecorded(record);
            GameEvents.RaiseNotification(DisplayName(type) + " fine: -$" + fine);
            return true;
        }

        /// <summary>Total fines on the current order sheet.</summary>
        public int CurrentTotalFines
        {
            get
            {
                if (CurrentOrderViolations == null) return 0;
                int total = 0;
                for (int i = 0; i < CurrentOrderViolations.Count; i++)
                {
                    ViolationRecord record = CurrentOrderViolations[i];
                    if (record != null) total += record.fine;
                }
                return total;
            }
        }
    }
}
