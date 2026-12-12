using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>One recorded traffic violation with its itemized fine.</summary>
    [Serializable]
    public class ViolationRecord
    {
        public ViolationType type;
        public int fine;
        public float time;

        public ViolationRecord()
        {
        }

        public ViolationRecord(ViolationType type, int fine, float time)
        {
            this.type = type;
            this.fine = fine;
            this.time = time;
        }
    }

    /// <summary>Itemized payout for one settled order (Success/Failure screens).</summary>
    [Serializable]
    public class SettlementResult
    {
        public int baseReward;
        public int onTimeBonus;
        public int cleanBonus;
        public int totalFines;
        public int netPayout;
        public int xp;
        public bool failed;
        public bool onTime;
        public List<ViolationRecord> fines = new List<ViolationRecord>();

        public static SettlementResult Zero(bool failed, bool onTime)
        {
            return new SettlementResult
            {
                baseReward = 0,
                onTimeBonus = 0,
                cleanBonus = 0,
                totalFines = 0,
                netPayout = 0,
                xp = 0,
                failed = failed,
                onTime = onTime,
                fines = new List<ViolationRecord>()
            };
        }
    }

    /// <summary>
    /// Pure GDD settlement math:
    ///   payout = base 120 + on-time 25 + clean 20 - fines, floored at 0.
    ///   fines: red light 20, speeding 15, wrong way 25, sidewalk 15,
    ///          collision 30, illegal parking 10.
    ///   failed order =&gt; payout 0, XP 0. Success XP = 50 (config).
    /// A null config falls back to the GDD defaults so headless QA can call
    /// this without any authored assets.
    /// </summary>
    public static class SettlementCalculator
    {
        public const int DefaultBaseReward = 120;
        public const int DefaultOnTimeBonus = 25;
        public const int DefaultCleanBonus = 20;
        public const int DefaultXpPerDelivery = 50;

        public static int DefaultFineFor(ViolationType type)
        {
            switch (type)
            {
                case ViolationType.RedLight: return 20;
                case ViolationType.Speeding: return 15;
                case ViolationType.WrongWay: return 25;
                case ViolationType.Sidewalk: return 15;
                case ViolationType.Collision: return 30;
                case ViolationType.IllegalParking: return 10;
                default: return 0;
            }
        }

        public static SettlementResult Calculate(
            GameConfig cfg,
            IReadOnlyList<ViolationRecord> violations,
            bool onTime,
            bool failed)
        {
            if (failed)
                return SettlementResult.Zero(true, onTime);

            int count = violations != null ? violations.Count : 0;
            var result = new SettlementResult
            {
                baseReward = cfg != null ? cfg.baseReward : DefaultBaseReward,
                onTimeBonus = onTime ? (cfg != null ? cfg.onTimeBonus : DefaultOnTimeBonus) : 0,
                cleanBonus = count == 0 ? (cfg != null ? cfg.cleanBonus : DefaultCleanBonus) : 0,
                xp = cfg != null ? cfg.xpPerDelivery : DefaultXpPerDelivery,
                failed = false,
                onTime = onTime
            };

            int totalFines = 0;
            for (int i = 0; i < count; i++)
            {
                ViolationRecord record = violations[i];
                if (record == null) continue;
                // Records normally carry their fine from ViolationTracker; a
                // zero fine means "derive it from config / GDD defaults".
                int fine = record.fine > 0
                    ? record.fine
                    : (cfg != null ? cfg.FineFor(record.type) : DefaultFineFor(record.type));
                if (fine < 0) fine = 0;
                totalFines += fine;
                result.fines.Add(new ViolationRecord(record.type, fine, record.time));
            }

            result.totalFines = totalFines;
            int net = result.baseReward + result.onTimeBonus + result.cleanBonus - totalFines;
            result.netPayout = Mathf.Max(0, net);
            if (result.xp < 0) result.xp = 0;
            return result;
        }
    }
}
