using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Vehicle shop: buy new vehicles (level + cash gated).</summary>
    public class VehicleShopScreen : ScreenPanel
    {
        public Text titleText;
        public Text cashText;
        public Text levelText;
        public Transform listRoot;
        public GameObject rowPrefab;
        public Text emptyText;
        public List<VehicleConfig> vehicleConfigs = new List<VehicleConfig>();

        public override void OnShow()
        {
            base.OnShow();
            GameBootstrap b = Bootstrap;
            if (b != null && b.cameraRig != null) b.cameraRig.SetGarageOrbit(null);
            if (b != null && b.audioManager != null) b.audioManager.SetMusicState("garage");
        }

        public override void OnHide()
        {
            GameBootstrap b = Bootstrap;
            if (b != null && b.cameraRig != null) b.cameraRig.SetMenuShowcase(null);
            if (b != null && b.audioManager != null) b.audioManager.SetMusicState("menu");
        }

        public override void Refresh()
        {
            SaveData data = Data;
            EconomyService economy = Economy;
            SetText(titleText, "Vehicle Shop");
            SetText(cashText, Money(data != null ? data.cash : 0));
            SetText(levelText, "Level " + (data != null ? data.level : 1));
            UiList.Clear(listRoot);

            List<VehicleConfig> configs = ResolveVehicleConfigs(vehicleConfigs);
            int rows = 0;
            if (configs != null)
            {
                for (int i = 0; i < configs.Count; i++)
                {
                    VehicleConfig config = configs[i];
                    if (config == null) continue;
                    bool owned = economy != null && economy.OwnsVehicle(config.type);
                    bool levelLocked = data != null && data.level < config.requiredLevel;
                    bool affordable = data != null && data.cash >= config.price;
                    string action = owned ? "Owned"
                        : levelLocked ? "Level " + config.requiredLevel
                        : "Buy";
                    VehicleConfig captured = config;
                    UiList.AddRow(rowPrefab, listRoot,
                        VehicleDisplayName(config),
                        GarageScreen.StatsLine(config) +
                        (levelLocked
                            ? " - Requires level " + config.requiredLevel
                            : string.Empty),
                        owned ? "Owned" : Money(config.price),
                        action,
                        delegate { OnBuyVehicle(captured); },
                        !owned && !levelLocked && affordable);
                    rows++;
                }
            }
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(rows == 0);
                SetText(emptyText, "No vehicles for sale");
            }
        }

        private void OnBuyVehicle(VehicleConfig config)
        {
            Click();
            EconomyService economy = Economy;
            if (economy == null) return;
            UIManager.Confirm("Buy " + VehicleDisplayName(config) + "?",
                "Price: " + Money(config.price) + "\n" +
                GarageScreen.StatsLine(config),
                "Buy", "Not Yet",
                delegate
                {
                    if (economy.TryBuyVehicle(config))
                    {
                        if (Bootstrap != null) Bootstrap.SelectVehicle(config.type);
                        AchievementService achievements = Achievements;
                        if (achievements != null) achievements.CheckAll();
                    }
                    Refresh();
                }, null);
        }

        public void OnGarageClicked() { Click(); Go(ScreenId.Garage); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
