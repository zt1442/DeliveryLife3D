using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Offline/passive earnings summary. At boot the amount was
    /// already collected by GameBootstrap (PendingPassiveIncome); the Collect
    /// button gathers anything accrued since.</summary>
    public class PassiveEarningsScreen : ScreenPanel
    {
        public Text titleText;
        public Text amountText;
        public Text employeesText;
        public Text rateText;
        public Text hintText;

        private int _collectedThisVisit;

        public override void OnShow()
        {
            _collectedThisVisit = 0;
            base.OnShow();
        }

        public override void Refresh()
        {
            SaveData data = Data;
            GameConfig config = Bootstrap != null ? Bootstrap.config : null;
            int bootAmount = Bootstrap != null ? Bootstrap.PendingPassiveIncome : 0;
            int employees = data != null ? data.employees : 0;
            int netPerHour = config != null
                ? Mathf.Max(0, config.employeeIncomePerHour - config.employeeSalaryPerHour)
                : 55;

            SetText(titleText, "While You Were Away");
            SetText(amountText, "Your team earned " +
                Money(bootAmount + _collectedThisVisit));
            SetText(employeesText, "Employees: " + employees);
            SetText(rateText, "Profit rate: " +
                Money(employees * netPerHour) + " / hour (cap " +
                (config != null ? config.passiveIncomeCapHours : 8f) + " hours)");
            SetText(hintText, employees > 0
                ? "Passive income is added to your cash automatically."
                : "Hire employees at Headquarters to earn while away.");
        }

        public void OnCollectClicked()
        {
            Click();
            BusinessService business = Business;
            int amount = business != null ? business.CollectPassiveIncome() : 0;
            _collectedThisVisit += amount;
            if (amount <= 0) Notify("No passive income to collect yet");
            Refresh();
        }

        public void OnContinueClicked()
        {
            Click();
            UIManager ui = UIManager.Instance;
            bool fromBoot = ui == null ||
                (!ui.Contains(ScreenId.MainMenu) && !ui.Contains(ScreenId.Hud));
            if (fromBoot) Go(ScreenId.MainMenu);
            else GoBack();
        }

        public void OnHeadquartersClicked() { Click(); Go(ScreenId.Headquarters); }
    }
}
