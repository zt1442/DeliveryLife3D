using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Main menu hub: play, and entry points to every meta screen.</summary>
    public class MainMenuScreen : ScreenPanel
    {
        public Text titleText;
        public Text playerNameText;
        public Text cashText;
        public Text levelText;
        public Text xpText;
        public Slider xpSlider;
        public Text vehicleText;
        public Text reputationText;
        public Text playButtonText;

        [Header("Polish (builder sets)")]
        public Text versionText;
        [Tooltip("Authored backdrop (gradient+skyline). Live-city camera work " +
                 "can disable this root when the city is framed behind the menu.")]
        public GameObject backdropRoot;
        [Tooltip("Framed showcase area for courier/vehicle; camera work can " +
                 "align the 3D courier to this rect.")]
        public RectTransform courierShowcaseRoot;

        public override void Refresh()
        {
            SaveData data = Data;
            SetText(titleText, "Delivery Life 3D");
            SetText(versionText, "v" + Application.version);
            if (data == null)
            {
                SetText(playerNameText, "Courier");
                SetText(cashText, Money(0));
                SetText(levelText, "Level 1");
                SetText(xpText, "0 XP");
                SetText(vehicleText, "Bicycle");
                SetText(reputationText, "Reputation 0");
                SetText(playButtonText, "Play");
                return;
            }
            SetText(playerNameText, data.playerName);
            SetText(cashText, Money(data.cash));
            SetText(levelText, "Level " + data.level);
            int xpInLevel = data.xp % EconomyService.XpPerLevel;
            SetText(xpText, xpInLevel + " / " + EconomyService.XpPerLevel + " XP");
            if (xpSlider != null)
            {
                xpSlider.minValue = 0f;
                xpSlider.maxValue = EconomyService.XpPerLevel;
                xpSlider.value = xpInLevel;
            }
            SetText(vehicleText, data.selectedVehicle);
            SetText(reputationText, "Reputation " + data.reputation);
            SetText(playButtonText, data.totalDeliveries > 0 ? "Continue" : "Play");
        }

        public void OnPlayClicked()
        {
            Click();
            SaveData data = Data;
            if (data != null && !data.tutorialDone)
            {
                Go(ScreenId.Tutorial);
                return;
            }
            if (Bootstrap != null) Bootstrap.StartGameplay();
            else Go(ScreenId.Hud);
        }

        public void OnNewGameClicked() { Click(); Go(ScreenId.NewGame); }
        public void OnGarageClicked() { Click(); Go(ScreenId.Garage); }
        public void OnVehicleShopClicked() { Click(); Go(ScreenId.VehicleShop); }
        public void OnUpgradesClicked() { Click(); Go(ScreenId.Upgrades); }
        public void OnCustomizationClicked() { Click(); Go(ScreenId.Customization); }
        public void OnProfileClicked() { Click(); Go(ScreenId.Profile); }
        public void OnMissionsClicked() { Click(); Go(ScreenId.Missions); }
        public void OnAchievementsClicked() { Click(); Go(ScreenId.Achievements); }
        public void OnHeadquartersClicked() { Click(); Go(ScreenId.Headquarters); }
        public void OnCityMapClicked() { Click(); Go(ScreenId.CityMap); }
        public void OnNotificationsClicked() { Click(); Go(ScreenId.Notifications); }
        public void OnSettingsClicked() { Click(); Go(ScreenId.Settings); }
        public void OnHelpClicked() { Click(); Go(ScreenId.Help); }
        public void OnCreditsClicked() { Click(); Go(ScreenId.Credits); }
        public void OnTutorialClicked() { Click(); Go(ScreenId.Tutorial); }
    }
}
