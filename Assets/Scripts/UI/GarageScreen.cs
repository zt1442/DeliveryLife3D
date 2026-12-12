using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Garage: select among owned vehicles.</summary>
    public class GarageScreen : ScreenPanel
    {
        public Text titleText;
        public Text cashText;
        public Text selectedVehicleText;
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
            SetText(titleText, "Garage");
            SetText(cashText, Money(data != null ? data.cash : 0));
            SetText(selectedVehicleText,
                "Current: " + (data != null ? data.selectedVehicle : "Bicycle"));
            UiList.Clear(listRoot);

            List<VehicleConfig> configs = ResolveVehicleConfigs(vehicleConfigs);
            int rows = 0;
            if (configs != null)
            {
                for (int i = 0; i < configs.Count; i++)
                {
                    VehicleConfig config = configs[i];
                    if (config == null) continue;
                    bool owned = economy != null
                        ? economy.OwnsVehicle(config.type)
                        : data != null && data.ownedVehicles.Contains(config.type.ToString());
                    if (!owned) continue;
                    bool selected = data != null &&
                        data.selectedVehicle == config.type.ToString();
                    VehicleConfig captured = config;
                    UiList.AddRow(rowPrefab, listRoot,
                        VehicleDisplayName(config),
                        StatsLine(config),
                        selected ? "Selected" : string.Empty,
                        selected ? "Selected" : "Select",
                        delegate { OnSelectVehicle(captured); },
                        !selected);
                    rows++;
                }
            }
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(rows == 0);
                SetText(emptyText, "No vehicles owned yet");
            }
        }

        internal static string StatsLine(VehicleConfig config)
        {
            return "Top speed " + Mathf.RoundToInt(config.maxSpeed * 3.6f) +
                   " km/h - Capacity " + Mathf.RoundToInt(config.capacity) +
                   " - Energy " + Mathf.RoundToInt(config.energyCapacity);
        }

        private void OnSelectVehicle(VehicleConfig config)
        {
            Click();
            if (Bootstrap != null) Bootstrap.SelectVehicle(config.type);
            else
            {
                SaveService save = Save;
                if (save != null && save.Data != null)
                {
                    save.Data.selectedVehicle = config.type.ToString();
                    save.Save();
                }
            }
            Notify(VehicleDisplayName(config) + " selected");
            Refresh();
        }

        public void OnVehicleShopClicked() { Click(); Go(ScreenId.VehicleShop); }
        public void OnUpgradesClicked() { Click(); Go(ScreenId.Upgrades); }
        public void OnCustomizationClicked() { Click(); Go(ScreenId.Customization); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
