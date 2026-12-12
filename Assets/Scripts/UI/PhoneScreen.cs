using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Phone: offered + active order rows.</summary>
    public class PhoneScreen : ScreenPanel
    {
        public Text titleText;
        public Text cashText;
        public Text statusText;
        public Transform listRoot;
        public GameObject rowPrefab;
        public Text emptyText;

        private void OnEnable()
        {
            GameEvents.OrderOffered += OnOrdersChanged;
            GameEvents.OrderAccepted += OnOrdersChanged;
            GameEvents.OrderPickedUp += OnOrdersChanged;
            GameEvents.OrderCompleted += OnOrdersChanged;
            GameEvents.OrderFailed += OnOrdersChanged;
        }

        private void OnDisable()
        {
            GameEvents.OrderOffered -= OnOrdersChanged;
            GameEvents.OrderAccepted -= OnOrdersChanged;
            GameEvents.OrderPickedUp -= OnOrdersChanged;
            GameEvents.OrderCompleted -= OnOrdersChanged;
            GameEvents.OrderFailed -= OnOrdersChanged;
        }

        private void OnOrdersChanged(Order order)
        {
            if (IsVisible) Refresh();
        }

        public override void Refresh()
        {
            SaveData data = Data;
            SetText(titleText, "Orders");
            SetText(cashText, Money(data != null ? data.cash : 0));
            UiList.Clear(listRoot);

            OrderManager orders = Orders;
            Order current = orders != null ? orders.Current : null;
            Order offered = orders != null ? orders.Offered : null;
            int rows = 0;

            if (current != null && current.IsActive)
            {
                Order captured = current;
                UiList.AddRow(rowPrefab, listRoot,
                    "Active: " + current.food,
                    current.IsPickupPhase
                        ? "Pick up at " + current.restaurantName
                        : "Deliver to " + current.customerName,
                    FormatClock(current.timeRemaining),
                    "Details",
                    delegate { OpenDetails(captured); });
                rows++;
            }
            if (offered != null)
            {
                Order captured = offered;
                UiList.AddRow(rowPrefab, listRoot,
                    offered.food + " - " + Money(offered.baseReward),
                    offered.restaurantName + " to " + offered.customerName +
                    " - " + FormatDistance(offered.distanceMeters),
                    FormatClock(offered.deadlineSeconds),
                    "View",
                    delegate { OpenDetails(captured); });
                rows++;
            }

            SetText(statusText, current != null && current.IsActive
                ? "Finish your active delivery to take another order."
                : offered != null
                    ? "A restaurant is waiting for a courier."
                    : "No offers right now. New orders arrive automatically.");
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(rows == 0);
                SetText(emptyText, "No orders yet");
            }
        }

        private void OpenDetails(Order order)
        {
            Click();
            OrderDetailsScreen.SelectedOrder = order;
            Go(ScreenId.OrderDetails);
        }

        public void OnRefreshClicked()
        {
            Click();
            OrderManager orders = Orders;
            if (orders != null && orders.Offered == null && !orders.HasActiveOrder)
                orders.GenerateOffer();
            Refresh();
        }

        public void OnNotificationsClicked() { Click(); Go(ScreenId.Notifications); }
        public void OnCloseClicked() { Click(); GoBack(); }
    }
}
