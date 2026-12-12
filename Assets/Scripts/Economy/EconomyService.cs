using System;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Cash / XP / purchases / settlement / passive income. All state lives in
    /// SaveData; this service is the only writer. Every method null-guards its
    /// refs so the QA harness can drive it with manually assigned fields (or
    /// even bare: an internal fallback SaveData is used when no SaveService
    /// is wired).
    /// </summary>
    public class EconomyService : MonoBehaviour
    {
        public static EconomyService Instance { get; private set; }

        public GameConfig config;
        public SaveService save;

        public const int MaxUpgradeLevel = 5;
        public const int HireEmployeeCost = 2000;
        public const int XpPerLevel = 500;

        private SaveData fallbackData;

        /// <summary>Live save data (fallback instance when save is unwired).</summary>
        public SaveData Data
        {
            get
            {
                if (save != null) return save.Data;
                if (fallbackData == null)
                {
                    fallbackData = new SaveData();
                    fallbackData.Sanitize();
                }
                return fallbackData;
            }
        }

        public int Cash { get { return Data.cash; } }
        public int Xp { get { return Data.xp; } }
        public int Level { get { return Data.level; } }

        /// <summary>Employee cap from business level: 2 + 2 per level.</summary>
        public int EmployeeCap { get { return 2 + 2 * Mathf.Max(0, Data.businessLevel); } }

        /// <summary>Next business upgrade cost: 5000 * current level.</summary>
        public int BusinessUpgradeCost { get { return 5000 * Mathf.Max(0, Data.businessLevel); } }

        private void Awake()
        {
            Instance = this;
            ResolveRefs();
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void ResolveRefs()
        {
            if (save == null) save = SaveService.Instance;
        }

        private void Persist()
        {
            if (save != null) save.Save();
        }

        // ---------------------------------------------------------- cash / xp

        public bool TrySpend(int amount)
        {
            if (amount < 0) return false;
            if (amount == 0) return true;
            SaveData data = Data;
            if (data.cash < amount)
            {
                GameEvents.RaiseNotification("Not enough cash");
                return false;
            }
            data.cash -= amount;
            GameEvents.RaiseCashChanged(data.cash);
            return true;
        }

        public void AddCash(int amount)
        {
            if (amount == 0) return;
            SaveData data = Data;
            data.cash = Mathf.Max(0, data.cash + amount);
            GameEvents.RaiseCashChanged(data.cash);
        }

        public void AddXp(int amount)
        {
            if (amount <= 0) return;
            SaveData data = Data;
            int oldLevel = data.level;
            data.xp += amount;
            data.level = 1 + data.xp / XpPerLevel;
            GameEvents.RaiseXpChanged(data.xp, data.level);
            if (data.level > oldLevel)
                GameEvents.RaiseNotification("Level up! You are now level " + data.level);
        }

        // ------------------------------------------------------------ vehicles

        public bool OwnsVehicle(VehicleType type)
        {
            return Data.ownedVehicles.Contains(type.ToString());
        }

        public bool TryBuyVehicle(VehicleConfig vehicle)
        {
            if (vehicle == null) return false;
            SaveData data = Data;
            if (OwnsVehicle(vehicle.type))
            {
                GameEvents.RaiseNotification("You already own the " + DisplayName(vehicle));
                return false;
            }
            if (data.level < vehicle.requiredLevel)
            {
                GameEvents.RaiseNotification(
                    "The " + DisplayName(vehicle) + " requires level " + vehicle.requiredLevel);
                return false;
            }
            if (!TrySpend(vehicle.price)) return false;
            data.ownedVehicles.Add(vehicle.type.ToString());
            Persist();
            GameEvents.RaiseNotification("Purchased " + DisplayName(vehicle) + "!");
            return true;
        }

        private static string DisplayName(VehicleConfig vehicle)
        {
            return string.IsNullOrEmpty(vehicle.displayName)
                ? vehicle.type.ToString()
                : vehicle.displayName;
        }

        // ------------------------------------------------------------ upgrades

        public int UpgradeLevel(VehicleType vehicle, string stat)
        {
            if (string.IsNullOrEmpty(stat)) return 0;
            SaveData data = Data;
            string vehicleName = vehicle.ToString();
            for (int i = 0; i < data.upgrades.Count; i++)
            {
                UpgradeEntry entry = data.upgrades[i];
                if (entry == null) continue;
                if (string.Equals(entry.vehicle, vehicleName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(entry.stat, stat, StringComparison.OrdinalIgnoreCase))
                    return Mathf.Clamp(entry.level, 0, MaxUpgradeLevel);
            }
            return 0;
        }

        /// <summary>200 * (level + 1); -1 when already at max level.</summary>
        public int UpgradeCost(VehicleType vehicle, string stat)
        {
            int level = UpgradeLevel(vehicle, stat);
            if (level >= MaxUpgradeLevel) return -1;
            return 200 * (level + 1);
        }

        public bool TryBuyUpgrade(VehicleType vehicle, string stat)
        {
            if (string.IsNullOrEmpty(stat)) return false;
            int level = UpgradeLevel(vehicle, stat);
            if (level >= MaxUpgradeLevel)
            {
                GameEvents.RaiseNotification("Upgrade already at max level");
                return false;
            }
            if (!TrySpend(200 * (level + 1))) return false;

            SaveData data = Data;
            string vehicleName = vehicle.ToString();
            UpgradeEntry found = null;
            for (int i = 0; i < data.upgrades.Count; i++)
            {
                UpgradeEntry entry = data.upgrades[i];
                if (entry == null) continue;
                if (string.Equals(entry.vehicle, vehicleName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(entry.stat, stat, StringComparison.OrdinalIgnoreCase))
                {
                    found = entry;
                    break;
                }
            }
            if (found == null)
            {
                found = new UpgradeEntry(vehicleName, stat, 0);
                data.upgrades.Add(found);
            }
            found.level = level + 1;
            Persist();
            GameEvents.RaiseNotification(
                vehicleName + " " + stat + " upgraded to level " + found.level);
            return true;
        }

        // ------------------------------------------------------------ districts

        public bool OwnsDistrict(DistrictConfig district)
        {
            if (district == null || string.IsNullOrEmpty(district.districtId)) return false;
            return Data.unlockedDistricts.Contains(district.districtId);
        }

        public bool TryUnlockDistrict(DistrictConfig district)
        {
            if (district == null || string.IsNullOrEmpty(district.districtId)) return false;
            SaveData data = Data;
            if (data.unlockedDistricts.Contains(district.districtId)) return true;
            if (data.level < district.requiredLevel)
            {
                GameEvents.RaiseNotification(
                    district.displayName + " requires level " + district.requiredLevel);
                return false;
            }
            if (!TrySpend(Mathf.Max(0, district.unlockCost))) return false;
            data.unlockedDistricts.Add(district.districtId);
            Persist();
            GameEvents.RaiseNotification("District unlocked: " + district.displayName);
            return true;
        }

        // ------------------------------------------------------------- business

        public bool TryHireEmployee()
        {
            SaveData data = Data;
            if (data.employees >= EmployeeCap)
            {
                GameEvents.RaiseNotification(
                    "Employee cap reached (" + EmployeeCap + "). Upgrade your business.");
                return false;
            }
            if (!TrySpend(HireEmployeeCost)) return false;
            data.employees++;
            Persist();
            GameEvents.RaiseNotification(
                "Employee hired (" + data.employees + "/" + EmployeeCap + ")");
            return true;
        }

        public bool TryUpgradeBusiness()
        {
            SaveData data = Data;
            int cost = BusinessUpgradeCost;
            if (!TrySpend(cost)) return false;
            data.businessLevel++;
            Persist();
            GameEvents.RaiseNotification("Business upgraded to level " + data.businessLevel);
            return true;
        }

        /// <summary>
        /// Collects employee profit accrued since lastSavedUnix:
        /// employees * (income - salary) per hour, capped at
        /// passiveIncomeCapHours (8h). Advances the anchor so the same
        /// period can never be collected twice. Returns cash granted.
        /// </summary>
        public int CollectPassiveIncome()
        {
            SaveData data = Data;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            if (data.lastSavedUnix <= 0)
            {
                data.lastSavedUnix = now;
                Persist();
                return 0;
            }

            long elapsedSeconds = now - data.lastSavedUnix;
            if (elapsedSeconds <= 0) return 0;

            float capHours = config != null ? config.passiveIncomeCapHours : 8f;
            if (capHours < 0f) capHours = 0f;
            float hours = Mathf.Min(elapsedSeconds / 3600f, capHours);

            int incomePerHour = config != null ? config.employeeIncomePerHour : 90;
            int salaryPerHour = config != null ? config.employeeSalaryPerHour : 35;
            int netPerEmployeeHour = Mathf.Max(0, incomePerHour - salaryPerHour);
            int amount = Mathf.FloorToInt(data.employees * netPerEmployeeHour * hours);

            // Advance the anchor even when amount is 0 (no employees yet),
            // so hiring later never grants retroactive income.
            data.lastSavedUnix = now;
            if (amount > 0)
            {
                AddCash(amount);
                GameEvents.RaiseNotification("Passive income collected: $" + amount);
            }
            Persist();
            return amount;
        }

        // ----------------------------------------------------------- settlement

        /// <summary>
        /// Settles one order exactly once (anti-duplicate via
        /// settledMissionIds). Applies cash, XP, reputation and lifetime
        /// stats, then saves. A repeat settle of the same order id pays 0.
        /// </summary>
        public SettlementResult SettleOrder(Order order, bool onTime, bool failed)
        {
            if (order == null) return SettlementResult.Zero(failed, onTime);

            SaveData data = Data;
            if (string.IsNullOrEmpty(order.id))
                order.id = Guid.NewGuid().ToString("N");

            if (data.settledMissionIds.Contains(order.id))
                return SettlementResult.Zero(failed, onTime);

            SettlementResult result =
                SettlementCalculator.Calculate(config, order.violations, onTime, failed);

            data.settledMissionIds.Add(order.id);

            if (!failed)
            {
                data.totalDeliveries++;
                data.totalEarnings += result.netPayout;
                data.totalFines += result.totalFines;
                bool clean = order.violations == null || order.violations.Count == 0;
                if (clean) data.cleanDeliveries++;
                data.reputation += clean ? 2 : 1;
                // completedMissions is reserved for mission-definition ids
                // (AchievementService); settledMissionIds tracks orders.

                float elapsed = order.deadlineSeconds - order.timeRemaining;
                if (elapsed > 0f &&
                    (data.bestDeliverySeconds <= 0f || elapsed < data.bestDeliverySeconds))
                    data.bestDeliverySeconds = elapsed;
            }
            else
            {
                data.reputation = Mathf.Max(0, data.reputation - 1);
            }

            if (result.netPayout > 0) AddCash(result.netPayout);
            if (result.xp > 0) AddXp(result.xp);
            Persist();
            return result;
        }
    }
}
