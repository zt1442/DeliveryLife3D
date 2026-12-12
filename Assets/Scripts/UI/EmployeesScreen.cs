using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Hire employees for passive income.</summary>
    public class EmployeesScreen : ScreenPanel
    {
        public Text titleText;
        public Text employeesText;
        public Text capText;
        public Text hireCostText;
        public Text payrollText;
        public Text incomeText;
        public Text netText;
        public Text cashText;
        public Button hireButton;

        public override void Refresh()
        {
            SaveData data = Data;
            EconomyService economy = Economy;
            GameConfig config = Bootstrap != null ? Bootstrap.config : null;
            int employees = data != null ? data.employees : 0;
            int cap = economy != null ? economy.EmployeeCap : 2;
            int income = config != null ? config.employeeIncomePerHour : 90;
            int salary = config != null ? config.employeeSalaryPerHour : 35;

            SetText(titleText, "Employees");
            SetText(employeesText, "Employees: " + employees);
            SetText(capText, "Team capacity: " + cap +
                " (business level " + (data != null ? data.businessLevel : 0) + ")");
            SetText(hireCostText, "Hire cost: " + Money(EconomyService.HireEmployeeCost));
            SetText(payrollText, "Salary: " + Money(salary) + " / employee / hour");
            SetText(incomeText, "Income: " + Money(income) + " / employee / hour");
            SetText(netText, "Net profit: " + Money(employees * Mathf.Max(0, income - salary)) +
                " / hour while away");
            SetText(cashText, Money(data != null ? data.cash : 0));
            if (hireButton != null)
            {
                hireButton.interactable = employees < cap && data != null &&
                    data.cash >= EconomyService.HireEmployeeCost;
            }
        }

        public void OnHireClicked()
        {
            Click();
            BusinessService business = Business;
            if (business != null) business.TryHireEmployee();
            else if (Economy != null) Economy.TryHireEmployee();
            AchievementService achievements = Achievements;
            if (achievements != null) achievements.CheckAll();
            Refresh();
        }

        public void OnBusinessUpgradesClicked() { Click(); Go(ScreenId.BusinessUpgrades); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
