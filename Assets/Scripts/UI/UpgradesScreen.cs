using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Per-vehicle stat upgrades (handling/braking/energy/storage/
    /// durability, matching VehicleController's upgrade keys).</summary>
    public class UpgradesScreen : ScreenPanel
    {
        public Text titleText;
        public Text cashText;
        public Text vehicleText;
        public Transform listRoot;
        public GameObject rowPrefab;
        public Text emptyText;
        public List<VehicleConfig> vehicleConfigs = new List<VehicleConfig>();

        private static readonly string[] Stats =
            { "handling", "braking", "energy", "storage", "durability" };
        private static readonly string[] StatLabels =
            { "Handling", "Braking", "Energy", "Storage", "Durability" };
        private static readonly string[] StatDescriptions =
        {
            "Turn faster and tighter",
            "Stop in a shorter distance",
            "Higher top speed",
            "Carry more at once",
            "Take less damage from bumps"
        };

        private VehicleType _vehicle;
        private bool _vehicleInitialized;

        public override void OnShow()
        {
            SaveData data = Data;
            VehicleType parsed;
            _vehicle = data != null &&
                System.Enum.TryParse(data.selectedVehicle, out parsed)
                ? parsed
                : VehicleType.Bicycle;
            _vehicleInitialized = true;
            base.OnShow();
        }

        public override void Refresh()
        {
            if (!_vehicleInitialized)
            {
                _vehicle = VehicleType.Bicycle;
                _vehicleInitialized = true;
            }
            SaveData data = Data;
            EconomyService economy = Economy;
            SetText(titleText, "Upgrades");
            SetText(cashText, Money(data != null ? data.cash : 0));
            SetText(vehicleText, _vehicle.ToString());
            UiList.Clear(listRoot);

            bool owned = economy != null && economy.OwnsVehicle(_vehicle);
            int rows = 0;
            for (int i = 0; i < Stats.Length; i++)
            {
                string stat = Stats[i];
                int level = economy != null ? economy.UpgradeLevel(_vehicle, stat) : 0;
                int cost = economy != null ? economy.UpgradeCost(_vehicle, stat) : -1;
                bool maxed = level >= EconomyService.MaxUpgradeLevel;
                string pips = string.Empty;
                for (int p = 0; p < EconomyService.MaxUpgradeLevel; p++)
                    pips += p < level ? "*" : "-";
                UiList.AddRow(rowPrefab, listRoot,
                    StatLabels[i] + "  Lv " + level + "/" + EconomyService.MaxUpgradeLevel,
                    StatDescriptions[i] + "  [" + pips + "]",
                    maxed ? "MAX" : Money(Mathf.Max(0, cost)),
                    maxed ? "MAX" : "Upgrade",
                    delegate { OnBuyUpgrade(stat); },
                    owned && !maxed && data != null && cost >= 0 && data.cash >= cost);
                rows++;
            }
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(!owned);
                SetText(emptyText, owned
                    ? string.Empty
                    : "You don't own the " + _vehicle + " yet");
            }
        }

        private void OnBuyUpgrade(string stat)
        {
            Click();
            EconomyService economy = Economy;
            if (economy != null && economy.TryBuyUpgrade(_vehicle, stat))
            {
                SaveData data = Data;
                if (Bootstrap != null && data != null &&
                    data.selectedVehicle == _vehicle.ToString())
                    Bootstrap.SelectVehicle(_vehicle);
            }
            Refresh();
        }

        public void OnPreviousVehicleClicked()
        {
            Click();
            CycleVehicle(-1);
        }

        public void OnNextVehicleClicked()
        {
            Click();
            CycleVehicle(1);
        }

        private void CycleVehicle(int direction)
        {
            List<VehicleConfig> configs = ResolveVehicleConfigs(vehicleConfigs);
            EconomyService economy = Economy;
            if (configs == null || configs.Count == 0)
            {
                int count = System.Enum.GetValues(typeof(VehicleType)).Length;
                _vehicle = (VehicleType)(((int)_vehicle + direction + count) % count);
                Refresh();
                return;
            }
            int currentIndex = 0;
            for (int i = 0; i < configs.Count; i++)
                if (configs[i] != null && configs[i].type == _vehicle) currentIndex = i;
            for (int step = 1; step <= configs.Count; step++)
            {
                int index = (currentIndex + direction * step) % configs.Count;
                if (index < 0) index += configs.Count;
                VehicleConfig candidate = configs[index];
                if (candidate == null) continue;
                if (economy != null && !economy.OwnsVehicle(candidate.type)) continue;
                _vehicle = candidate.type;
                break;
            }
            Refresh();
        }

        public void OnGarageClicked() { Click(); Go(ScreenId.Garage); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
