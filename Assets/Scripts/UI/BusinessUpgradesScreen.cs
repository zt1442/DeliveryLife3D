using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Upgrade the business to raise the employee cap.</summary>
    public class BusinessUpgradesScreen : ScreenPanel
    {
        public Text titleText;
        public Text levelText;
        public Text nextLevelText;
        public Text costText;
        public Text capText;
        public Text nextCapText;
        public Text cashText;
        public Button upgradeButton;

        public override void Refresh()
        {
            SaveData data = Data;
            EconomyService economy = Economy;
            int level = data != null ? data.businessLevel : 0;
            int cost = economy != null ? economy.BusinessUpgradeCost : 5000 * level;
            int cap = economy != null ? economy.EmployeeCap : 2 + 2 * level;

            SetText(titleText, "Business Upgrades");
            SetText(levelText, "Business level " + level);
            SetText(nextLevelText, "Next level: " + (level + 1));
            SetText(costText, "Upgrade cost: " + Money(cost));
            SetText(capText, "Employee capacity: " + cap);
            SetText(nextCapText, "Capacity after upgrade: " + (cap + 2));
            SetText(cashText, Money(data != null ? data.cash : 0));
            if (upgradeButton != null)
                upgradeButton.interactable = data != null && data.cash >= cost;
        }

        public void OnUpgradeClicked()
        {
            Click();
            BusinessService business = Business;
            if (business != null) business.TryUpgradeBusiness();
            else if (Economy != null) Economy.TryUpgradeBusiness();
            AchievementService achievements = Achievements;
            if (achievements != null) achievements.CheckAll();
            Refresh();
        }

        public void OnEmployeesClicked() { Click(); Go(ScreenId.Employees); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
