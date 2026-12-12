using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Pickup confirmation at the restaurant.</summary>
    public class PickupScreen : ScreenPanel
    {
        public Text titleText;
        public Text orderText;
        public Text restaurantText;
        public Text hintText;
        public Button confirmButton;

        public override void Refresh()
        {
            OrderManager orders = Orders;
            Order current = orders != null ? orders.Current : null;
            SetText(titleText, "Pickup");
            if (current == null)
            {
                SetText(orderText, "No active order");
                SetText(restaurantText, string.Empty);
                SetText(hintText, "Accept an order on your phone first.");
                if (confirmButton != null) confirmButton.interactable = false;
                return;
            }
            SetText(orderText, current.food + " for " + current.customerName);
            SetText(restaurantText, "From " + current.restaurantName);
            SetText(hintText, "Collect the package and deliver it before " +
                FormatClock(current.timeRemaining) + " runs out.");
            if (confirmButton != null) confirmButton.interactable = true;
        }

        public void OnConfirmPickupClicked()
        {
            Click();
            OrderManager orders = Orders;
            if (orders != null && orders.TryPickup())
            {
                GoBack();
            }
            else
            {
                SetText(hintText,
                    "Can't pick up yet - stop inside the pickup zone.");
            }
        }

        public void OnCloseClicked() { Click(); GoBack(); }
    }
}
