using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>District unlock purchase. PendingDistrict is set by the
    /// CityMap district rows.</summary>
    public class DistrictUnlockScreen : ScreenPanel
    {
        public static DistrictConfig PendingDistrict;

        public Text titleText;
        public Text districtNameText;
        public Text descriptionText;
        public Text costText;
        public Text requiredLevelText;
        public Text cashText;
        public Text statusText;
        public Button unlockButton;
        public List<DistrictConfig> districtConfigs = new List<DistrictConfig>();

        private DistrictConfig ResolveDistrict()
        {
            if (PendingDistrict != null) return PendingDistrict;
            EconomyService economy = Economy;
            if (districtConfigs != null)
            {
                for (int i = 0; i < districtConfigs.Count; i++)
                {
                    DistrictConfig district = districtConfigs[i];
                    if (district != null &&
                        (economy == null || !economy.OwnsDistrict(district)))
                        return district;
                }
            }
            return null;
        }

        public override void Refresh()
        {
            DistrictConfig district = ResolveDistrict();
            SaveData data = Data;
            EconomyService economy = Economy;
            SetText(titleText, "Unlock District");
            SetText(cashText, "Cash: " + Money(data != null ? data.cash : 0));
            if (district == null)
            {
                SetText(districtNameText, "All districts unlocked");
                SetText(descriptionText, "The whole city is open to you.");
                SetText(costText, string.Empty);
                SetText(requiredLevelText, string.Empty);
                SetText(statusText, string.Empty);
                if (unlockButton != null) unlockButton.interactable = false;
                return;
            }

            bool unlocked = economy != null && economy.OwnsDistrict(district);
            bool levelOk = data != null && data.level >= district.requiredLevel;
            bool affordable = data != null && data.cash >= district.unlockCost;
            SetText(districtNameText, district.displayName);
            SetText(descriptionText,
                "Unlock " + district.displayName + " for new restaurants, " +
                "customers and delivery routes.");
            SetText(costText, "Cost: " + Money(district.unlockCost));
            SetText(requiredLevelText,
                "Requires level " + district.requiredLevel +
                " (you are level " + (data != null ? data.level : 1) + ")");
            SetText(statusText, unlocked
                ? "Already unlocked."
                : !levelOk
                    ? "Level up to unlock this district."
                    : !affordable
                        ? "Not enough cash yet - keep delivering."
                        : "Ready to unlock!");
            if (unlockButton != null)
                unlockButton.interactable = !unlocked && levelOk && affordable;
        }

        public void OnUnlockClicked()
        {
            Click();
            DistrictConfig district = ResolveDistrict();
            EconomyService economy = Economy;
            if (district == null || economy == null) return;
            if (economy.TryUnlockDistrict(district))
            {
                PendingDistrict = null;
                GoBack();
            }
            else
            {
                Refresh();
            }
        }

        public void OnCityMapClicked() { Click(); Go(ScreenId.CityMap); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
