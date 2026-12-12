using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    public enum AchievementMetric
    {
        Deliveries,
        CleanDeliveries,
        Earnings,
        Level,
        VehiclesOwned,
        Employees,
        BusinessLevel,
        Reputation
    }

    /// <summary>Static achievement definition (threshold on a lifetime stat).</summary>
    public class AchievementDefinition
    {
        public string id;
        public string title;
        public string description;
        public AchievementMetric metric;
        public int threshold;
        public int rewardCash;

        public AchievementDefinition(
            string id, string title, string description,
            AchievementMetric metric, int threshold, int rewardCash)
        {
            this.id = id;
            this.title = title;
            this.description = description;
            this.metric = metric;
            this.threshold = threshold;
            this.rewardCash = rewardCash;
        }
    }

    /// <summary>Static one-time mission definition (same stat thresholds).</summary>
    public class MissionDefinition
    {
        public string id;
        public string title;
        public string description;
        public AchievementMetric metric;
        public int threshold;
        public int rewardCash;

        public MissionDefinition(
            string id, string title, string description,
            AchievementMetric metric, int threshold, int rewardCash)
        {
            this.id = id;
            this.title = title;
            this.description = description;
            this.metric = metric;
            this.threshold = threshold;
            this.rewardCash = rewardCash;
        }
    }

    /// <summary>
    /// Checks lifetime stats against the static achievement/mission tables,
    /// grants each reward exactly once (ids stored in the save), and saves.
    /// Runs automatically after completed orders and level-ups; UI may also
    /// call CheckAll() when opening the Achievements/Missions screens.
    /// </summary>
    public class AchievementService : MonoBehaviour
    {
        public EconomyService economy;
        public SaveService save;

        public static readonly List<AchievementDefinition> Definitions =
            new List<AchievementDefinition>
            {
                new AchievementDefinition("first_delivery", "First Delivery",
                    "Complete your first delivery", AchievementMetric.Deliveries, 1, 50),
                new AchievementDefinition("deliveries_10", "Getting Rolling",
                    "Complete 10 deliveries", AchievementMetric.Deliveries, 10, 100),
                new AchievementDefinition("deliveries_25", "Reliable Courier",
                    "Complete 25 deliveries", AchievementMetric.Deliveries, 25, 250),
                new AchievementDefinition("deliveries_50", "Delivery Pro",
                    "Complete 50 deliveries", AchievementMetric.Deliveries, 50, 500),
                new AchievementDefinition("deliveries_100", "City Legend",
                    "Complete 100 deliveries", AchievementMetric.Deliveries, 100, 1000),
                new AchievementDefinition("clean_10", "Clean Rider",
                    "Finish 10 deliveries with no violations",
                    AchievementMetric.CleanDeliveries, 10, 200),
                new AchievementDefinition("clean_25", "Model Citizen",
                    "Finish 25 deliveries with no violations",
                    AchievementMetric.CleanDeliveries, 25, 500),
                new AchievementDefinition("earnings_1000", "First Grand",
                    "Earn $1,000 in total", AchievementMetric.Earnings, 1000, 100),
                new AchievementDefinition("earnings_5000", "Money Maker",
                    "Earn $5,000 in total", AchievementMetric.Earnings, 5000, 300),
                new AchievementDefinition("earnings_20000", "Delivery Tycoon",
                    "Earn $20,000 in total", AchievementMetric.Earnings, 20000, 1000),
                new AchievementDefinition("level_5", "Rising Star",
                    "Reach level 5", AchievementMetric.Level, 5, 200),
                new AchievementDefinition("level_10", "Veteran",
                    "Reach level 10", AchievementMetric.Level, 10, 500),
                new AchievementDefinition("fleet_3", "Fleet Builder",
                    "Own 3 vehicles", AchievementMetric.VehiclesOwned, 3, 300),
                new AchievementDefinition("team_2", "Team Player",
                    "Hire 2 employees", AchievementMetric.Employees, 2, 300)
            };

        public static readonly List<MissionDefinition> Missions =
            new List<MissionDefinition>
            {
                new MissionDefinition("mission_warmup", "Warm-Up",
                    "Complete 3 deliveries", AchievementMetric.Deliveries, 3, 75),
                new MissionDefinition("mission_spotless", "Spotless Shift",
                    "Finish 5 deliveries with no violations",
                    AchievementMetric.CleanDeliveries, 5, 150),
                new MissionDefinition("mission_savings", "Savings Goal",
                    "Earn $2,500 in total", AchievementMetric.Earnings, 2500, 200),
                new MissionDefinition("mission_garage", "Garage Goals",
                    "Own 2 vehicles", AchievementMetric.VehiclesOwned, 2, 200),
                new MissionDefinition("mission_boss", "Be Your Own Boss",
                    "Hire your first employee", AchievementMetric.Employees, 1, 250),
                new MissionDefinition("mission_hq", "Headquarters",
                    "Reach business level 1", AchievementMetric.BusinessLevel, 1, 250),
                new MissionDefinition("mission_reputation", "Five Stars",
                    "Reach 20 reputation", AchievementMetric.Reputation, 20, 300)
            };

        private void Awake()
        {
            ResolveRefs();
        }

        private void OnEnable()
        {
            GameEvents.OrderCompleted += OnOrderCompleted;
            GameEvents.XpChanged += OnXpChanged;
        }

        private void OnDisable()
        {
            GameEvents.OrderCompleted -= OnOrderCompleted;
            GameEvents.XpChanged -= OnXpChanged;
        }

        private void OnOrderCompleted(Order order)
        {
            CheckAll();
        }

        private void OnXpChanged(int xp, int level)
        {
            CheckAll();
        }

        private void ResolveRefs()
        {
            if (economy == null) economy = EconomyService.Instance;
            if (save == null)
                save = economy != null && economy.save != null
                    ? economy.save
                    : SaveService.Instance;
        }

        private SaveData Data
        {
            get
            {
                ResolveRefs();
                if (save != null) return save.Data;
                if (economy != null) return economy.Data;
                return null;
            }
        }

        public int MetricValue(AchievementMetric metric)
        {
            SaveData data = Data;
            if (data == null) return 0;
            switch (metric)
            {
                case AchievementMetric.Deliveries: return data.totalDeliveries;
                case AchievementMetric.CleanDeliveries: return data.cleanDeliveries;
                case AchievementMetric.Earnings: return data.totalEarnings;
                case AchievementMetric.Level: return data.level;
                case AchievementMetric.VehiclesOwned: return data.ownedVehicles.Count;
                case AchievementMetric.Employees: return data.employees;
                case AchievementMetric.BusinessLevel: return data.businessLevel;
                case AchievementMetric.Reputation: return data.reputation;
                default: return 0;
            }
        }

        public bool IsUnlocked(string achievementId)
        {
            SaveData data = Data;
            return data != null && data.achievements.Contains(achievementId);
        }

        public bool IsMissionComplete(string missionId)
        {
            SaveData data = Data;
            return data != null && data.completedMissions.Contains(missionId);
        }

        /// <summary>Grants any newly-earned achievements/missions. Returns count.</summary>
        public int CheckAll()
        {
            SaveData data = Data;
            if (data == null) return 0;

            int granted = 0;
            int rewardTotal = 0;

            for (int i = 0; i < Definitions.Count; i++)
            {
                AchievementDefinition def = Definitions[i];
                if (data.achievements.Contains(def.id)) continue;
                if (MetricValue(def.metric) < def.threshold) continue;
                // Mark before paying so re-entrant events cannot double-grant.
                data.achievements.Add(def.id);
                rewardTotal += def.rewardCash;
                granted++;
                GameEvents.RaiseNotification(
                    "Achievement unlocked: " + def.title + " (+$" + def.rewardCash + ")");
            }

            for (int i = 0; i < Missions.Count; i++)
            {
                MissionDefinition def = Missions[i];
                if (data.completedMissions.Contains(def.id)) continue;
                if (MetricValue(def.metric) < def.threshold) continue;
                data.completedMissions.Add(def.id);
                rewardTotal += def.rewardCash;
                granted++;
                GameEvents.RaiseNotification(
                    "Mission complete: " + def.title + " (+$" + def.rewardCash + ")");
            }

            if (granted > 0)
            {
                if (economy != null)
                    economy.AddCash(rewardTotal);
                else
                    data.cash += rewardTotal;
                if (save != null) save.Save();
            }
            return granted;
        }
    }
}
