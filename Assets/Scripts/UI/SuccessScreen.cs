using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Itemized settlement after a completed delivery.</summary>
    public class SuccessScreen : ScreenPanel
    {
        public Text titleText;
        public Text orderText;
        public Text baseRewardText;
        public Text onTimeBonusText;
        public Text cleanBonusText;
        public Text finesText;
        public Text totalFinesText;
        public Text netPayoutText;
        public Text xpText;
        public Text cashText;
        public Text hintText;

        public override void Refresh()
        {
            OrderManager orders = Orders;
            SettlementResult settlement = orders != null ? orders.LastSettlement : null;
            Order order = orders != null ? orders.LastCompletedOrder : null;
            SaveData data = Data;

            SetText(titleText, "Delivery Complete!");
            SetText(orderText, OrderSummary(order));
            if (settlement == null)
            {
                SetText(baseRewardText, string.Empty);
                SetText(onTimeBonusText, string.Empty);
                SetText(cleanBonusText, string.Empty);
                SetText(finesText, string.Empty);
                SetText(totalFinesText, string.Empty);
                SetText(netPayoutText, Money(0));
                SetText(xpText, "+0 XP");
            }
            else
            {
                SetText(baseRewardText, "Base reward  " + SignedMoney(settlement.baseReward));
                SetText(onTimeBonusText, settlement.onTimeBonus > 0
                    ? "On-time bonus  " + SignedMoney(settlement.onTimeBonus)
                    : "On-time bonus  " + Money(0));
                SetText(cleanBonusText, settlement.cleanBonus > 0
                    ? "Clean delivery bonus  " + SignedMoney(settlement.cleanBonus)
                    : "Clean delivery bonus  " + Money(0));
                SetText(finesText, ItemizedFines(settlement.fines));
                SetText(totalFinesText, settlement.totalFines > 0
                    ? "Traffic fines  " + SignedMoney(-settlement.totalFines)
                    : "Traffic fines  " + Money(0));
                SetText(netPayoutText, "You earned " + Money(settlement.netPayout));
                SetText(xpText, "+" + settlement.xp + " XP");
            }
            SetText(cashText, "Cash: " + Money(data != null ? data.cash : 0));
            SetText(hintText, "New orders arrive on your phone.");
        }

        internal static string ItemizedFines(List<ViolationRecord> fines)
        {
            if (fines == null || fines.Count == 0)
                return "No violations - clean ride!";
            string text = string.Empty;
            for (int i = 0; i < fines.Count; i++)
            {
                if (fines[i] == null) continue;
                if (text.Length > 0) text += "\n";
                text += ViolationLabel(fines[i].type) + "  " +
                        SignedMoney(-fines[i].fine);
            }
            return text;
        }

        public void OnContinueClicked()
        {
            Click();
            UIManager ui = UIManager.Instance;
            if (ui != null && ui.PendingLevelUp > 0)
            {
                LevelUpScreen.PendingLevel = ui.ConsumePendingLevelUp();
                ui.ReplaceTop(ScreenId.LevelUp);
                return;
            }
            GoBack();
        }

        public void OnOrdersClicked()
        {
            Click();
            Go(ScreenId.Hud);
            Go(ScreenId.Phone);
        }
    }
}
