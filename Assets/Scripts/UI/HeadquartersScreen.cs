using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Headquarters hub: business level, team, drone, passive income.</summary>
    public class HeadquartersScreen : ScreenPanel
    {
        public Text titleText;
        public Text businessLevelText;
        public Text employeesText;
        public Text incomeText;
        public Text cashText;
        public Text passiveText;
        public Text droneStatusText;

        public override void Refresh()
        {
            SaveData data = Data;
            EconomyService economy = Economy;
            BusinessService business = Business;
            GameConfig config = Bootstrap != null ? Bootstrap.config : null;
            int employees = data != null ? data.employees : 0;
            int cap = economy != null ? economy.EmployeeCap : 2;
            int netPerHour = config != null
                ? Mathf.Max(0, config.employeeIncomePerHour - config.employeeSalaryPerHour)
                : 55;

            SetText(titleText, "Headquarters");
            SetText(businessLevelText,
                "Business level " + (data != null ? data.businessLevel : 0));
            SetText(employeesText, "Employees: " + employees + " / " + cap);
            SetText(incomeText, "Team profit: " +
                Money(employees * netPerHour) + " / hour while away");
            SetText(cashText, Money(data != null ? data.cash : 0));
            SetText(passiveText, employees > 0
                ? "Passive income accrues for up to " +
                  (config != null ? config.passiveIncomeCapHours : 8f) + " hours."
                : "Hire employees to earn passive income while away.");
            SetText(droneStatusText, DroneStatusLine(business));
        }

        internal static string DroneStatusLine(BusinessService business)
        {
            if (business == null || !business.OwnsDrone)
                return "Drone: not owned (buy in Vehicle Shop)";
            if (business.DroneBusy)
                return "Drone: delivering - " +
                       Mathf.CeilToInt(business.DroneTimeRemaining) + "s left";
            return "Drone: ready - battery " +
                   Mathf.RoundToInt(business.DroneBattery) + "%";
        }

        public void OnEmployeesClicked() { Click(); Go(ScreenId.Employees); }
        public void OnBusinessUpgradesClicked() { Click(); Go(ScreenId.BusinessUpgrades); }
        public void OnDroneClicked() { Click(); Go(ScreenId.DroneManagement); }

        public void OnCollectPassiveClicked()
        {
            Click();
            BusinessService business = Business;
            int amount = business != null ? business.CollectPassiveIncome() : 0;
            if (amount <= 0) Notify("No passive income to collect yet");
            Refresh();
        }

        public void OnBackClicked() { Click(); GoBack(); }
    }
}
