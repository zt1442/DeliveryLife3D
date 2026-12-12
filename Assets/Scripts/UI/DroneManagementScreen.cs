using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Dispatch the delivery drone on autonomous jobs.</summary>
    public class DroneManagementScreen : ScreenPanel
    {
        public Text titleText;
        public Text statusText;
        public Text batteryText;
        public Slider batterySlider;
        public Text timeText;
        public Text payoutText;
        public Button dispatchButton;

        private float _timer;

        public override void Refresh()
        {
            BusinessService business = Business;
            SetText(titleText, "Drone Management");
            SetText(statusText, HeadquartersScreen.DroneStatusLine(business));
            float battery = business != null ? business.DroneBattery : 0f;
            SetText(batteryText, "Battery: " + Mathf.RoundToInt(battery) + "%");
            if (batterySlider != null)
            {
                batterySlider.minValue = 0f;
                batterySlider.maxValue = 100f;
                batterySlider.value = battery;
            }
            SetText(timeText, business != null && business.DroneBusy
                ? "Returns in " + FormatClock(business.DroneTimeRemaining)
                : "Job time: " + FormatClock(business != null ? business.droneJobSeconds : 60f));
            SetText(payoutText, "Payout per job: " +
                Money(business != null ? business.droneJobPayout : 150) +
                " (battery cost " +
                Mathf.RoundToInt(business != null ? business.droneBatteryCost : 25f) + "%)");
            if (dispatchButton != null)
                dispatchButton.interactable = business != null && business.DroneReady;
        }

        private void Update()
        {
            if (!IsVisible) return;
            _timer += Time.unscaledDeltaTime;
            if (_timer < 0.25f) return;
            _timer = 0f;
            Refresh();
        }

        public void OnDispatchClicked()
        {
            Click();
            BusinessService business = Business;
            if (business != null) business.TryDispatchDrone();
            Refresh();
        }

        public void OnVehicleShopClicked() { Click(); Go(ScreenId.VehicleShop); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
