using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Failed / expired / cancelled order summary.</summary>
    public class FailureScreen : ScreenPanel
    {
        public Text titleText;
        public Text orderText;
        public Text reasonText;
        public Text finesText;
        public Text payoutText;
        public Text xpText;
        public Text hintText;

        public override void Refresh()
        {
            OrderManager orders = Orders;
            Order order = orders != null ? orders.LastFailedOrder : null;
            SettlementResult settlement = orders != null ? orders.LastSettlement : null;

            SetText(titleText, "Delivery Failed");
            SetText(orderText, OrderSummary(order));
            SetText(reasonText, order != null && order.timeRemaining <= 0f
                ? "Time expired - the customer cancelled."
                : "The order was cancelled.");
            SetText(finesText, SuccessScreen.ItemizedFines(
                order != null ? order.violations : null));
            SetText(payoutText, "Payout " + Money(
                settlement != null ? settlement.netPayout : 0));
            SetText(xpText, "+0 XP");
            SetText(hintText, "Accept the next order on your phone and ride again.");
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
