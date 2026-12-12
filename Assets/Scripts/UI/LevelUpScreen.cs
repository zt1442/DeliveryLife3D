using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Level-up celebration + what the new level unlocks.
    /// PendingLevel is set by Success/Failure Continue (from UIManager).</summary>
    public class LevelUpScreen : ScreenPanel
    {
        public static int PendingLevel;

        public Text titleText;
        public Text levelText;
        public Text unlocksText;
        public Text xpText;
        public List<VehicleConfig> vehicleConfigs = new List<VehicleConfig>();
        public List<DistrictConfig> districtConfigs = new List<DistrictConfig>();

        public override void Refresh()
        {
            SaveData data = Data;
            int level = PendingLevel > 0
                ? PendingLevel
                : data != null ? data.level : 1;
            SetText(titleText, "Level Up!");
            SetText(levelText, "You reached level " + level);
            SetText(xpText, data != null
                ? data.xp + " total XP - next level at " +
                  (level * EconomyService.XpPerLevel) + " XP"
                : string.Empty);

            string unlocks = string.Empty;
            List<VehicleConfig> vehicles = ResolveVehicleConfigs(vehicleConfigs);
            if (vehicles != null)
            {
                for (int i = 0; i < vehicles.Count; i++)
                {
                    VehicleConfig config = vehicles[i];
                    if (config != null && config.requiredLevel == level)
                        unlocks += "\nVehicle available: " + VehicleDisplayName(config) +
                                   " (" + Money(config.price) + ")";
                }
            }
            if (districtConfigs != null)
            {
                for (int i = 0; i < districtConfigs.Count; i++)
                {
                    DistrictConfig district = districtConfigs[i];
                    if (district != null && district.requiredLevel == level)
                        unlocks += "\nDistrict available: " + district.displayName +
                                   " (" + Money(district.unlockCost) + ")";
                }
            }
            SetText(unlocksText, unlocks.Length > 0
                ? "New unlocks:" + unlocks
                : "Keep delivering to unlock new vehicles and districts.");
        }

        public void OnContinueClicked()
        {
            Click();
            PendingLevel = 0;
            GoBack();
        }

        public void OnVehicleShopClicked()
        {
            Click();
            PendingLevel = 0;
            if (UIManager.Instance != null)
                UIManager.Instance.ReplaceTop(ScreenId.VehicleShop);
        }

        public void OnCityMapClicked()
        {
            Click();
            PendingLevel = 0;
            if (UIManager.Instance != null)
                UIManager.Instance.ReplaceTop(ScreenId.CityMap);
        }
    }
}
