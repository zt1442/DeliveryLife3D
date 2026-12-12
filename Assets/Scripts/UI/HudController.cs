using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>
    /// Gameplay HUD overlay: cash/XP, order timer + objective, speed,
    /// minimap, toasts, offer banner, interact prompt and touch controls.
    /// Subscribes to GameEvents in OnEnable (panel active == in gameplay).
    /// Visual only: GameBootstrap plays all event audio/VFX, so the HUD
    /// never plays cues for order/violation events.
    /// </summary>
    public class HudController : ScreenPanel
    {
        [Header("Status")]
        public Text cashText;
        public Text levelText;
        public Text xpText;
        public Slider xpSlider;
        public Text vehicleText;

        [Header("Order")]
        public Text timerText;
        public Text objectiveText;
        public Text distanceText;
        public Text packageText;

        [Header("Speed / minimap")]
        public Text speedText;
        public Text speedLimitText;
        public RawImage minimapImage;
        public RectTransform minimapPlayerArrow;

        [Header("Toasts / prompts (root + text)")]
        public GameObject violationToast;
        public Text violationToastText;
        public GameObject notificationToast;
        public Text notificationToastText;
        public GameObject interactPrompt;
        public Text interactPromptText;
        public GameObject offerBanner;
        public Text offerBannerText;

        [Header("Touch controls")]
        public GameObject touchControlsRoot;
        public VirtualJoystick joystick;
        public RectTransform leftControls;
        public RectTransform rightControls;
        public InputReader input;
        public VehicleController vehicle;

        private float _violationToastUntil;
        private float _notificationToastUntil;
        private float _refreshTimer;
        private Vector2 _leftHome;
        private Vector2 _rightHome;
        private bool _homesCached;
        private bool _leftHandedApplied;

        protected override void Awake()
        {
            base.Awake();
            CacheControlHomes();
            HideToast(violationToast);
            HideToast(notificationToast);
            if (interactPrompt != null) interactPrompt.SetActive(false);
            if (offerBanner != null) offerBanner.SetActive(false);
        }

        private void CacheControlHomes()
        {
            if (_homesCached) return;
            if (leftControls != null) _leftHome = leftControls.anchoredPosition;
            if (rightControls != null) _rightHome = rightControls.anchoredPosition;
            _homesCached = leftControls != null && rightControls != null;
        }

        private void OnEnable()
        {
            GameEvents.CashChanged += OnCashChanged;
            GameEvents.XpChanged += OnXpChanged;
            GameEvents.TimerTick += OnTimerTick;
            GameEvents.Notification += OnNotification;
            GameEvents.ViolationRecorded += OnViolationRecorded;
            GameEvents.OrderOffered += OnOrderOffered;
            GameEvents.OrderAccepted += OnOrderStateChanged;
            GameEvents.OrderPickedUp += OnOrderStateChanged;
            GameEvents.OrderCompleted += OnOrderCompleted;
            GameEvents.OrderFailed += OnOrderFailed;
            GameEvents.VehicleChanged += OnVehicleChanged;
        }

        private void OnDisable()
        {
            GameEvents.CashChanged -= OnCashChanged;
            GameEvents.XpChanged -= OnXpChanged;
            GameEvents.TimerTick -= OnTimerTick;
            GameEvents.Notification -= OnNotification;
            GameEvents.ViolationRecorded -= OnViolationRecorded;
            GameEvents.OrderOffered -= OnOrderOffered;
            GameEvents.OrderAccepted -= OnOrderStateChanged;
            GameEvents.OrderPickedUp -= OnOrderStateChanged;
            GameEvents.OrderCompleted -= OnOrderCompleted;
            GameEvents.OrderFailed -= OnOrderFailed;
            GameEvents.VehicleChanged -= OnVehicleChanged;
        }

        // ------------------------------------------------------ events

        private void OnCashChanged(int cash) { SetText(cashText, Money(cash)); }

        private void OnXpChanged(int xp, int level) { RefreshXp(xp, level); }

        private void OnTimerTick(float secondsRemaining)
        {
            SetText(timerText, FormatClock(secondsRemaining));
            if (timerText != null)
                timerText.color = secondsRemaining <= 15f
                    ? Palette.Warning
                    : Palette.SoftWhite;
        }

        private void OnNotification(string message)
        {
            SetText(notificationToastText, message);
            if (notificationToast != null) notificationToast.SetActive(true);
            _notificationToastUntil = Time.unscaledTime + 3.5f;
        }

        private void OnViolationRecorded(ViolationRecord record)
        {
            if (record == null) return;
            SetText(violationToastText,
                ViolationLabel(record.type) + "  " + SignedMoney(-record.fine));
            if (violationToast != null) violationToast.SetActive(true);
            _violationToastUntil = Time.unscaledTime + 3f;
        }

        private void OnOrderOffered(Order order) { RefreshOfferBanner(); }

        private void OnOrderStateChanged(Order order)
        {
            RefreshObjective();
            RefreshOfferBanner();
        }

        private void OnOrderCompleted(Order order)
        {
            RefreshObjective();
            RefreshOfferBanner();
            Go(ScreenId.Success);
        }

        private void OnOrderFailed(Order order)
        {
            RefreshObjective();
            RefreshOfferBanner();
            Go(ScreenId.Failure);
        }

        private void OnVehicleChanged(VehicleType type)
        {
            SetText(vehicleText, type.ToString());
        }

        // ------------------------------------------------------ refresh

        public override void Refresh()
        {
            SaveData data = Data;
            if (data != null)
            {
                SetText(cashText, Money(data.cash));
                RefreshXp(data.xp, data.level);
                SetText(vehicleText, data.selectedVehicle);
                ApplyHandedness(data.leftHanded);
            }
            GameConfig config = Bootstrap != null ? Bootstrap.config : null;
            SetText(speedLimitText,
                "Limit " + Mathf.RoundToInt(config != null ? config.speedLimitKmh : 30f) + " km/h");
            if (touchControlsRoot != null) touchControlsRoot.SetActive(true);
            RefreshObjective();
            RefreshOfferBanner();
            RefreshSpeed();
        }

        private void RefreshXp(int xp, int level)
        {
            SetText(levelText, "Level " + level);
            int xpInLevel = xp % EconomyService.XpPerLevel;
            SetText(xpText, xpInLevel + " / " + EconomyService.XpPerLevel + " XP");
            if (xpSlider != null)
            {
                xpSlider.minValue = 0f;
                xpSlider.maxValue = EconomyService.XpPerLevel;
                xpSlider.value = xpInLevel;
            }
        }

        private void RefreshObjective()
        {
            OrderManager orders = Orders;
            Order current = orders != null ? orders.Current : null;
            if (current == null || !current.IsActive)
            {
                SetText(objectiveText, orders != null && orders.Offered != null
                    ? "New order on your phone"
                    : "Waiting for orders...");
                SetText(distanceText, string.Empty);
                SetText(packageText, "No package");
                SetText(timerText, "--:--");
                if (timerText != null) timerText.color = Palette.SoftWhite;
                return;
            }
            if (current.IsPickupPhase)
            {
                SetText(objectiveText,
                    "Pick up " + current.food + " at " + current.restaurantName);
                SetText(packageText, "Package: not collected");
            }
            else
            {
                SetText(objectiveText, "Deliver to " + current.customerName);
                SetText(packageText, "Carrying: " + current.food);
            }
            OnTimerTick(current.timeRemaining);
            RefreshDistance();
        }

        private void RefreshDistance()
        {
            OrderManager orders = Orders;
            float distance = orders != null ? orders.DistanceToTarget : -1f;
            SetText(distanceText, distance >= 0f ? FormatDistance(distance) : string.Empty);
        }

        private void RefreshOfferBanner()
        {
            OrderManager orders = Orders;
            Order offered = orders != null ? orders.Offered : null;
            bool show = offered != null && !(orders != null && orders.HasActiveOrder);
            if (offerBanner != null) offerBanner.SetActive(show);
            if (show)
            {
                SetText(offerBannerText,
                    "New order: " + offered.food + " from " + offered.restaurantName +
                    " - " + Money(offered.baseReward) + " - " +
                    FormatDistance(offered.distanceMeters));
            }
        }

        private void RefreshSpeed()
        {
            VehicleController resolved = ResolveVehicle();
            float kmh = resolved != null ? resolved.SpeedKmh : 0f;
            SetText(speedText, Mathf.RoundToInt(kmh) + " km/h");
            if (minimapPlayerArrow != null && resolved != null)
            {
                float yaw = resolved.transform.eulerAngles.y;
                minimapPlayerArrow.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            }
        }

        private VehicleController ResolveVehicle()
        {
            if (vehicle == null && Bootstrap != null) vehicle = Bootstrap.vehicle;
            return vehicle;
        }

        private InputReader ResolveInput()
        {
            if (input == null && Bootstrap != null) input = Bootstrap.input;
            return input;
        }

        private void ApplyHandedness(bool leftHanded)
        {
            CacheControlHomes();
            if (!_homesCached || leftHanded == _leftHandedApplied) return;
            _leftHandedApplied = leftHanded;
            leftControls.anchoredPosition = leftHanded ? _rightHome : _leftHome;
            rightControls.anchoredPosition = leftHanded ? _leftHome : _rightHome;
        }

        // ------------------------------------------------------ per-frame

        private void Update()
        {
            if (!IsVisible) return;

            if (violationToast != null && violationToast.activeSelf &&
                Time.unscaledTime >= _violationToastUntil)
                violationToast.SetActive(false);
            if (notificationToast != null && notificationToast.activeSelf &&
                Time.unscaledTime >= _notificationToastUntil)
                notificationToast.SetActive(false);

            InputReader reader = ResolveInput();
            if (reader != null && reader.ConsumeInteract())
                TryInteract();

            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 0.1f)
            {
                _refreshTimer = 0f;
                RefreshSpeed();
                RefreshDistance();
                RefreshInteractPrompt();
            }
        }

        private bool NearTargetStopped()
        {
            OrderManager orders = Orders;
            if (orders == null || !orders.HasActiveOrder) return false;
            float distance = orders.DistanceToTarget;
            if (distance < 0f || distance > OrderManager.InteractRadius) return false;
            VehicleController resolved = ResolveVehicle();
            return resolved == null || resolved.IsStopped;
        }

        private void RefreshInteractPrompt()
        {
            OrderManager orders = Orders;
            bool show = NearTargetStopped();
            if (interactPrompt != null) interactPrompt.SetActive(show);
            if (show && orders != null && orders.Current != null)
            {
                SetText(interactPromptText, orders.Current.IsPickupPhase
                    ? "Tap Interact to pick up"
                    : "Tap Interact to hand over");
            }
        }

        private void TryInteract()
        {
            OrderManager orders = Orders;
            if (orders == null || !orders.HasActiveOrder || orders.Current == null)
                return;
            if (!NearTargetStopped())
            {
                float distance = orders.DistanceToTarget;
                OnNotification(distance > OrderManager.InteractRadius
                    ? "Too far - get closer to the marker"
                    : "Stop your vehicle first");
                return;
            }
            Go(orders.Current.IsPickupPhase ? ScreenId.Pickup : ScreenId.Handover);
        }

        private static void HideToast(GameObject toast)
        {
            if (toast != null) toast.SetActive(false);
        }

        // ------------------------------------------------------ buttons

        public void OnPauseClicked()
        {
            Click();
            if (Bootstrap != null) Bootstrap.PauseGame();
            else Go(ScreenId.Pause);
        }

        public void OnPhoneClicked() { Click(); Go(ScreenId.Phone); }
        public void OnMapClicked() { Click(); Go(ScreenId.CityMap); }
        public void OnNotificationsClicked() { Click(); Go(ScreenId.Notifications); }

        public void OnInteractClicked()
        {
            InputReader reader = ResolveInput();
            if (reader != null) reader.PressInteract();
            else TryInteract();
        }

        public void OnRecenterClicked()
        {
            Click();
            InputReader reader = ResolveInput();
            if (reader != null) reader.PressRecenter();
            else if (Bootstrap != null && Bootstrap.cameraRig != null)
                Bootstrap.cameraRig.Recenter();
        }

        public void OnAcceptOfferClicked()
        {
            Click();
            OrderManager orders = Orders;
            if (orders != null) orders.AcceptOffer();
            RefreshObjective();
            RefreshOfferBanner();
        }

        public void OnDeclineOfferClicked()
        {
            Click();
            OrderManager orders = Orders;
            if (orders != null) orders.DeclineOffer();
            RefreshObjective();
            RefreshOfferBanner();
        }

        public void OnViewOfferClicked()
        {
            Click();
            OrderManager orders = Orders;
            OrderDetailsScreen.SelectedOrder = orders != null ? orders.Offered : null;
            Go(ScreenId.OrderDetails);
        }
    }
}
