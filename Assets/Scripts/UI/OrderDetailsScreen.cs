using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Order details for the offered or active order. The order to
    /// show is passed via the static SelectedOrder (set by Phone/HUD rows).</summary>
    public class OrderDetailsScreen : ScreenPanel
    {
        public static Order SelectedOrder;

        public Text titleText;
        public Text foodText;
        public Text restaurantText;
        public Text customerText;
        public Text distanceText;
        public Text deadlineText;
        public Text rewardText;
        public Text stateText;
        public Text violationsText;
        public Text hintText;
        public Button acceptButton;
        public Button declineButton;
        public Button cancelButton;

        private Order ResolveOrder()
        {
            OrderManager orders = Orders;
            if (SelectedOrder != null) return SelectedOrder;
            if (orders == null) return null;
            return orders.Offered != null ? orders.Offered : orders.Current;
        }

        public override void Refresh()
        {
            Order order = ResolveOrder();
            OrderManager orders = Orders;
            SetText(titleText, "Order Details");
            if (order == null)
            {
                SetText(foodText, "No order selected");
                SetText(restaurantText, string.Empty);
                SetText(customerText, string.Empty);
                SetText(distanceText, string.Empty);
                SetText(deadlineText, string.Empty);
                SetText(rewardText, string.Empty);
                SetText(stateText, string.Empty);
                SetText(violationsText, string.Empty);
                SetText(hintText, "Open your phone when a new order arrives.");
                SetButtons(false, false, false);
                return;
            }

            bool isOffered = orders != null && orders.Offered == order;
            bool isActive = order.IsActive;
            SetText(foodText, order.food.ToString());
            SetText(restaurantText, "Pickup: " + order.restaurantName);
            SetText(customerText, "Customer: " + order.customerName);
            SetText(distanceText, "Distance: " + FormatDistance(order.distanceMeters));
            SetText(deadlineText, isActive
                ? "Time left: " + FormatClock(order.timeRemaining)
                : "Deadline: " + FormatClock(order.deadlineSeconds));
            SetText(rewardText, "Base reward: " + Money(order.baseReward) +
                " (+ bonuses, - fines)");
            SetText(stateText, "Status: " + StateLabel(order.state));
            int fines = 0;
            if (order.violations != null)
                for (int i = 0; i < order.violations.Count; i++)
                    if (order.violations[i] != null) fines += order.violations[i].fine;
            SetText(violationsText, isActive
                ? "Fines so far: " + Money(fines)
                : "Clean delivery bonus applies with no violations.");
            SetText(hintText, isOffered
                ? "Accept to start the timer."
                : isActive
                    ? "Follow the GPS arrow to your target."
                    : string.Empty);
            SetButtons(isOffered, isOffered, isActive);
        }

        private void SetButtons(bool accept, bool decline, bool cancel)
        {
            if (acceptButton != null) acceptButton.gameObject.SetActive(accept);
            if (declineButton != null) declineButton.gameObject.SetActive(decline);
            if (cancelButton != null) cancelButton.gameObject.SetActive(cancel);
        }

        private static string StateLabel(OrderState state)
        {
            switch (state)
            {
                case OrderState.Available: return "Available";
                case OrderState.Accepted: return "Accepted";
                case OrderState.TravelingToPickup: return "Going to pickup";
                case OrderState.Collected: return "Collected";
                case OrderState.TravelingToCustomer: return "Delivering";
                case OrderState.Completed: return "Completed";
                case OrderState.Failed: return "Failed";
                case OrderState.Cancelled: return "Cancelled";
                default: return state.ToString();
            }
        }

        public void OnAcceptClicked()
        {
            Click();
            OrderManager orders = Orders;
            if (orders != null) orders.AcceptOffer();
            SelectedOrder = null;
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseScreen(ScreenId.Phone);
                UIManager.Instance.CloseScreen(ScreenId.OrderDetails);
            }
            Go(ScreenId.Hud);
        }

        public void OnDeclineClicked()
        {
            Click();
            OrderManager orders = Orders;
            if (orders != null) orders.DeclineOffer();
            SelectedOrder = null;
            GoBack();
        }

        public void OnCancelClicked()
        {
            Click();
            UIManager.Confirm("Cancel this order?",
                "Cancelling settles the order as failed with no payout.",
                "Cancel Order", "Keep Delivering",
                delegate
                {
                    OrderManager orders = Orders;
                    if (orders != null) orders.CancelCurrent();
                    SelectedOrder = null;
                }, null);
        }

        public void OnCloseClicked() { Click(); GoBack(); }
    }
}
