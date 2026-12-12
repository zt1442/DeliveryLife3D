using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Handover confirmation at the customer. Success routes to
    /// the Success screen via the HUD's OrderCompleted handler.</summary>
    public class HandoverScreen : ScreenPanel
    {
        public Text titleText;
        public Text orderText;
        public Text customerText;
        public Text hintText;
        public Button confirmButton;

        public override void Refresh()
        {
            OrderManager orders = Orders;
            Order current = orders != null ? orders.Current : null;
            SetText(titleText, "Handover");
            if (current == null)
            {
                SetText(orderText, "No active order");
                SetText(customerText, string.Empty);
                SetText(hintText, "Nothing to hand over right now.");
                if (confirmButton != null) confirmButton.interactable = false;
                return;
            }
            SetText(orderText, current.food + " from " + current.restaurantName);
            SetText(customerText, "Customer: " + current.customerName);
            SetText(hintText, "Time left: " + FormatClock(current.timeRemaining) +
                ". Hand over to settle your payment.");
            if (confirmButton != null) confirmButton.interactable = true;
        }

        public void OnConfirmHandoverClicked()
        {
            Click();
            OrderManager orders = Orders;
            if (orders != null && orders.TryHandover())
            {
                // Success screen is already showing (event); drop this panel
                // from the stack so Continue returns to the HUD.
                if (UIManager.Instance != null)
                    UIManager.Instance.CloseScreen(ScreenId.Handover);
            }
            else
            {
                SetText(hintText,
                    "Can't hand over yet - stop next to the customer.");
            }
        }

        public void OnCloseClicked() { Click(); GoBack(); }
    }
}
