using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Player profile + lifetime stats + rename.</summary>
    public class ProfileScreen : ScreenPanel
    {
        public Text titleText;
        public Text nameText;
        public InputField nameInput;
        public Text levelText;
        public Text xpText;
        public Slider xpSlider;
        public Text cashText;
        public Text reputationText;
        public Text deliveriesText;
        public Text cleanText;
        public Text earningsText;
        public Text finesText;
        public Text bestTimeText;
        public Text vehicleText;
        public Text districtText;

        public override void Refresh()
        {
            SaveData data = Data;
            SetText(titleText, "Profile");
            if (data == null) return;
            SetText(nameText, data.playerName);
            if (nameInput != null) nameInput.text = data.playerName;
            SetText(levelText, "Level " + data.level);
            int xpInLevel = data.xp % EconomyService.XpPerLevel;
            SetText(xpText, xpInLevel + " / " + EconomyService.XpPerLevel + " XP" +
                " (" + data.xp + " total)");
            if (xpSlider != null)
            {
                xpSlider.minValue = 0f;
                xpSlider.maxValue = EconomyService.XpPerLevel;
                xpSlider.value = xpInLevel;
            }
            SetText(cashText, "Cash: " + Money(data.cash));
            SetText(reputationText, "Reputation: " + data.reputation);
            SetText(deliveriesText, "Deliveries: " + data.totalDeliveries);
            SetText(cleanText, "Clean deliveries: " + data.cleanDeliveries);
            SetText(earningsText, "Lifetime earnings: " + Money(data.totalEarnings));
            SetText(finesText, "Lifetime fines: " + Money(data.totalFines));
            SetText(bestTimeText, data.bestDeliverySeconds > 0f
                ? "Best delivery: " + FormatClock(data.bestDeliverySeconds)
                : "Best delivery: --");
            SetText(vehicleText, "Vehicle: " + data.selectedVehicle +
                " (" + data.ownedVehicles.Count + " owned)");
            SetText(districtText, "Districts unlocked: " + data.unlockedDistricts.Count);
        }

        public void OnSaveNameClicked()
        {
            Click();
            if (nameInput == null) return;
            string chosen = nameInput.text.Trim();
            if (string.IsNullOrEmpty(chosen))
            {
                Notify("Name can't be empty");
                return;
            }
            SaveService save = Save;
            if (save != null && save.Data != null)
            {
                save.Data.playerName = chosen;
                save.Save();
                Notify("Name updated to " + chosen);
            }
            Refresh();
        }

        public void OnMissionsClicked() { Click(); Go(ScreenId.Missions); }
        public void OnAchievementsClicked() { Click(); Go(ScreenId.Achievements); }
        public void OnCustomizationClicked() { Click(); Go(ScreenId.Customization); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
