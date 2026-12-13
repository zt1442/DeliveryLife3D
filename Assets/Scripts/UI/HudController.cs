using System.Collections;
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

        [Header("Polish (builder sets)")]
        public Slider packageConditionSlider;
        public Image packageConditionFill;
        public Image timerPillImage;
        public Sprite timerPillNormalSprite;
        public Sprite timerPillWarningSprite;
        public RectTransform cashChip;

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
        private int _targetCash;
        private float _displayedCash;
        private bool _cashInit;
        private float _timerSeconds = -1f;
        private readonly Dictionary<GameObject, Vector2> _toastHomes =
            new Dictionary<GameObject, Vector2>();
        // VFX event hooks (coin fly / violation pop / minimap route dots)
        private VfxManager _vfxHooked;
        private readonly List<Image> _routeDots = new List<Image>();
        private readonly Vector2[] _routeBuffer = new Vector2[256];
        private int _routeVersionSeen = -1;
        private Sprite _dotSprite;
        private Sprite _coinSprite;

        protected override void Awake()
        {
            base.Awake();
            CacheControlHomes();
            ApplyTouchControlsVisibility();
            HideToast(violationToast);
            HideToast(notificationToast);
            if (interactPrompt != null) interactPrompt.SetActive(false);
            if (offerBanner != null) offerBanner.SetActive(false);
        }

        /// <summary>
        /// Desktop (keyboard/mouse) hides the touch joystick + pedals;
        /// touch devices keep them. Editor keeps them visible so the
        /// real-pointer Play mode test can drag the stick.
        /// </summary>
        private void ApplyTouchControlsVisibility()
        {
            if (touchControlsRoot == null) return;
            bool showTouch = Application.isMobilePlatform
                || Input.touchSupported
                || Application.isEditor;
            touchControlsRoot.SetActive(showTouch);
        }

        /// <summary>
        /// Static-map minimap (reconstruction v1.1): the map is a
        /// builder-authored 512px texture of the whole 190 m
        /// neighbourhood; the RawImage uvRect follows the player with a
        /// 110 m span, north-up. Replaces the per-frame minimap camera
        /// that re-rendered the whole city into a 512x512 RT.
        /// </summary>
        public void RefreshStaticMinimap()
        {
            if (minimapImage == null || minimapImage.texture == null) return;
            VehicleController resolved = ResolveVehicle();
            if (resolved == null) return;
            const float worldSize = 190f;
            const float span = 110f;
            Vector3 p = resolved.transform.position;
            float u = (p.x + worldSize * 0.5f) / worldSize;
            float v = (p.z + worldSize * 0.5f) / worldSize;
            float s = span / worldSize;
            minimapImage.uvRect = new Rect(u - s * 0.5f, v - s * 0.5f, s, s);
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

        private void OnCashChanged(int cash)
        {
            bool increased = _cashInit && cash > _targetCash;
            _targetCash = cash;
            if (!_cashInit) { _displayedCash = cash; _cashInit = true; }
            SetText(cashText, Money(Mathf.RoundToInt(_displayedCash)));
            if (increased && cashChip != null && !UiMotion.ReducedMotion &&
                gameObject.activeInHierarchy)
                StartCoroutine(PopRoutine(cashChip));
        }

        private IEnumerator PopRoutine(RectTransform target)
        {
            float elapsed = 0f;
            while (elapsed < 0.32f)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = elapsed / 0.32f;
                float scale = 1f + 0.14f * Mathf.Sin(t * Mathf.PI);
                target.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }
            target.localScale = Vector3.one;
        }

        private void OnXpChanged(int xp, int level) { RefreshXp(xp, level); }

        private void OnTimerTick(float secondsRemaining)
        {
            _timerSeconds = secondsRemaining;
            SetText(timerText, FormatClock(secondsRemaining));
            bool urgent = secondsRemaining <= 15f && secondsRemaining > 0f;
            if (timerText != null)
                timerText.color = urgent ? Color.white : Palette.SoftWhite;
            if (timerPillImage != null)
            {
                Sprite sprite = urgent ? timerPillWarningSprite : timerPillNormalSprite;
                if (sprite != null) timerPillImage.sprite = sprite;
            }
            if (!urgent && timerPillImage != null)
                timerPillImage.rectTransform.localScale = Vector3.one;
        }

        private void OnNotification(string message)
        {
            SetText(notificationToastText, message);
            ShowToast(notificationToast);
            _notificationToastUntil = Time.unscaledTime + 3.5f;
        }

        private void OnViolationRecorded(ViolationRecord record)
        {
            if (record == null) return;
            SetText(violationToastText,
                ViolationLabel(record.type) + "  " + SignedMoney(-record.fine));
            ShowToast(violationToast);
            RefreshPackageCondition();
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
                _targetCash = data.cash;
                _displayedCash = data.cash;
                _cashInit = true;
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
                _timerSeconds = -1f;
                if (timerText != null) timerText.color = Palette.SoftWhite;
                if (timerPillImage != null)
                {
                    if (timerPillNormalSprite != null)
                        timerPillImage.sprite = timerPillNormalSprite;
                    timerPillImage.rectTransform.localScale = Vector3.one;
                }
                RefreshPackageCondition();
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
            RefreshPackageCondition();
        }

        private void RefreshDistance()
        {
            OrderManager orders = Orders;
            float distance = -1f;
            GameBootstrap b = Bootstrap;
            if (b != null && b.gps != null && b.gps.DistanceMeters > 0f)
                distance = b.gps.DistanceMeters;
            else if (orders != null)
                distance = orders.DistanceToTarget;
            SetText(distanceText, distance >= 0f ? FormatDistance(distance) : string.Empty);
        }

        private void RefreshOfferBanner()
        {
            OrderManager orders = Orders;
            Order offered = orders != null ? orders.Offered : null;
            bool show = offered != null && !(orders != null && orders.HasActiveOrder);
            if (offerBanner != null && show && !offerBanner.activeSelf)
                ShowToast(offerBanner);
            else if (offerBanner != null && !show)
                offerBanner.SetActive(false);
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
            // Homes are anchored to opposite corners, so anchors must swap
            // with positions or the clusters land off-screen.
            Vector2 leftAnchor = leftHanded ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
            Vector2 rightAnchor = leftHanded ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
            leftControls.anchorMin = leftAnchor;
            leftControls.anchorMax = leftAnchor;
            rightControls.anchorMin = rightAnchor;
            rightControls.anchorMax = rightAnchor;
            leftControls.anchoredPosition = leftHanded ? _rightHome : _leftHome;
            rightControls.anchoredPosition = leftHanded ? _leftHome : _rightHome;
        }

        // ------------------------------------------------------ per-frame

        private void Update()
        {
            if (!IsVisible) return;
            HookVfxEvents();
            RefreshStaticMinimap();
            RefreshMinimapRoute();

            if (violationToast != null && violationToast.activeSelf &&
                Time.unscaledTime >= _violationToastUntil)
                violationToast.SetActive(false);
            if (notificationToast != null && notificationToast.activeSelf &&
                Time.unscaledTime >= _notificationToastUntil)
                notificationToast.SetActive(false);

            if (_cashInit && Mathf.Abs(_displayedCash - _targetCash) > 0.5f)
            {
                _displayedCash = UiMotion.ReducedMotion
                    ? _targetCash
                    : Mathf.Lerp(_displayedCash, _targetCash,
                        1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
                if (Mathf.Abs(_displayedCash - _targetCash) <= 0.5f)
                    _displayedCash = _targetCash;
                SetText(cashText, Money(Mathf.RoundToInt(_displayedCash)));
            }
            if (_timerSeconds > 0f && _timerSeconds <= 15f &&
                timerPillImage != null && !UiMotion.ReducedMotion)
            {
                float pulse = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 7f);
                timerPillImage.rectTransform.localScale =
                    new Vector3(pulse, pulse, 1f);
            }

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

        /// <summary>Slide+fade a toast in from above its home position.</summary>
        private void ShowToast(GameObject toast)
        {
            if (toast == null) return;
            toast.SetActive(true);
            RectTransform rt = toast.transform as RectTransform;
            if (rt == null || UiMotion.ReducedMotion || !gameObject.activeInHierarchy)
                return;
            Vector2 home;
            if (!_toastHomes.TryGetValue(toast, out home))
            {
                home = rt.anchoredPosition;
                _toastHomes[toast] = home;
            }
            StartCoroutine(ToastRoutine(rt, home,
                toast.GetComponent<CanvasGroup>()));
        }

        private IEnumerator ToastRoutine(RectTransform rt, Vector2 home,
            CanvasGroup group)
        {
            float elapsed = 0f;
            const float duration = 0.3f;
            while (elapsed < duration && rt != null && rt.gameObject.activeSelf)
            {
                elapsed += Time.unscaledDeltaTime;
                float e = UiMotion.EaseOutBack(elapsed / duration);
                rt.anchoredPosition = home + new Vector2(0f, 56f * (1f - e));
                if (group != null) group.alpha = Mathf.Clamp01(elapsed / duration);
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = home;
            if (group != null) group.alpha = 1f;
        }

        /// <summary>Package condition is derived (no condition field in the
        /// order model): 100% minus 15 per violation while carrying.</summary>
        private void RefreshPackageCondition()
        {
            OrderManager orders = Orders;
            Order current = orders != null ? orders.Current : null;
            bool carrying = current != null && current.IsActive &&
                            !current.IsPickupPhase;
            int violations = current != null && current.violations != null
                ? current.violations.Count : 0;
            float condition = carrying
                ? Mathf.Clamp(100f - 15f * violations, 10f, 100f) : 100f;
            if (packageConditionSlider != null)
            {
                packageConditionSlider.minValue = 0f;
                packageConditionSlider.maxValue = 100f;
                packageConditionSlider.value = condition;
            }
            if (packageConditionFill != null)
                packageConditionFill.color = !carrying
                    ? new Color(0.62f, 0.68f, 0.76f)
                    : condition > 60f ? Palette.Success
                    : condition > 30f ? Palette.Gold : Palette.Warning;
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
            if (_cashInit && Mathf.Abs(_displayedCash - _targetCash) > 0.5f)
            {
                _displayedCash = UiMotion.ReducedMotion
                    ? _targetCash
                    : Mathf.Lerp(_displayedCash, _targetCash,
                        1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
                if (Mathf.Abs(_displayedCash - _targetCash) <= 0.5f)
                    _displayedCash = _targetCash;
                SetText(cashText, Money(Mathf.RoundToInt(_displayedCash)));
            }
            if (_timerSeconds > 0f && _timerSeconds <= 15f &&
                timerPillImage != null && !UiMotion.ReducedMotion)
            {
                float pulse = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 7f);
                timerPillImage.rectTransform.localScale =
                    new Vector3(pulse, pulse, 1f);
            }

            InputReader reader = ResolveInput();
            if (reader != null) reader.PressInteract();
            else TryInteract();
        }

        public void OnRecenterClicked()
        {
            Click();
            if (_cashInit && Mathf.Abs(_displayedCash - _targetCash) > 0.5f)
            {
                _displayedCash = UiMotion.ReducedMotion
                    ? _targetCash
                    : Mathf.Lerp(_displayedCash, _targetCash,
                        1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
                if (Mathf.Abs(_displayedCash - _targetCash) <= 0.5f)
                    _displayedCash = _targetCash;
                SetText(cashText, Money(Mathf.RoundToInt(_displayedCash)));
            }
            if (_timerSeconds > 0f && _timerSeconds <= 15f &&
                timerPillImage != null && !UiMotion.ReducedMotion)
            {
                float pulse = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 7f);
                timerPillImage.rectTransform.localScale =
                    new Vector3(pulse, pulse, 1f);
            }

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
        // ------------------------------------------------------ VFX hooks

        private void HookVfxEvents()
        {
            if (_vfxHooked != null) return;
            GameBootstrap b = Bootstrap;
            VfxManager vfx = b != null ? b.vfx : VfxManager.Instance;
            if (vfx == null) return;
            _vfxHooked = vfx;
            vfx.CoinFlyRequested += OnCoinFlyRequested;
            vfx.ViolationIconPopRequested += OnViolationIconPop;
            vfx.UiSparkleRequested += OnUiSparkle;
        }

        private void OnCoinFlyRequested(Vector3 worldPos, int count)
        {
            if (cashChip == null || UiMotion.ReducedMotion) return;
            StartCoroutine(CoinFlyRoutine(Mathf.Clamp(count, 1, 18)));
        }

        private System.Collections.IEnumerator CoinFlyRoutine(int count)
        {
            RectTransform parent = cashChip.parent as RectTransform;
            if (parent == null) yield break;
            Vector2 target = cashChip.anchoredPosition;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("CoinFly", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(parent, false);
                var img = go.GetComponent<Image>();
                img.sprite = CoinSprite();
                img.raycastTarget = false;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(34f, 34f);
                Vector2 start = target + new Vector2(
                    Random.Range(-260f, 260f), Random.Range(-320f, -140f));
                rt.anchoredPosition = start;
                StartCoroutine(CoinFlyOne(rt, start, target));
                yield return new WaitForSecondsRealtime(0.045f);
            }
        }

        private System.Collections.IEnumerator CoinFlyOne(
            RectTransform rt, Vector2 start, Vector2 target)
        {
            float t = 0f;
            while (t < 1f && rt != null)
            {
                t += Time.unscaledDeltaTime / 0.55f;
                float e = t * t;
                Vector2 p = Vector2.Lerp(start, target, e);
                p.y += Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 60f;
                rt.anchoredPosition = p;
                float sc = 1f - 0.45f * Mathf.Clamp01(t);
                rt.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
            if (cashChip != null && !UiMotion.ReducedMotion)
                StartCoroutine(ChipPop());
        }

        private System.Collections.IEnumerator ChipPop()
        {
            float t = 0f;
            while (t < 1f && cashChip != null)
            {
                t += Time.unscaledDeltaTime / 0.22f;
                float sc = 1f + 0.12f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                cashChip.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            if (cashChip != null) cashChip.localScale = Vector3.one;
        }

        private void OnViolationIconPop(ViolationType type, int fine)
        {
            if (violationToast == null || UiMotion.ReducedMotion) return;
            StartCoroutine(ToastPop());
        }

        private System.Collections.IEnumerator ToastPop()
        {
            var rt = violationToast.transform as RectTransform;
            if (rt == null) yield break;
            float t = 0f;
            while (t < 1f && rt != null)
            {
                t += Time.unscaledDeltaTime / 0.3f;
                float sc = 0.7f + 0.3f * Mathf.Clamp01(t) +
                    0.08f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                rt.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        private void OnUiSparkle(Vector2 screenPos)
        {
            // Sparkle burst at the cash chip as a lightweight UI accent.
            if (cashChip != null && !UiMotion.ReducedMotion)
                StartCoroutine(ChipPop());
        }

        private Sprite CoinSprite()
        {
            if (_coinSprite != null) return _coinSprite;
            _coinSprite = Resources.Load<Sprite>("UI/coin");
            if (_coinSprite == null) _coinSprite = DotSprite();
            return _coinSprite;
        }

        private Sprite DotSprite()
        {
            if (_dotSprite != null) return _dotSprite;
            var tex = new Texture2D(16, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y),
                        new Vector2(7.5f, 7.5f)) / 7.5f;
                    tex.SetPixel(x, y, d <= 1f ? Color.white
                        : new Color(1f, 1f, 1f, 0f));
                }
            tex.Apply();
            _dotSprite = Sprite.Create(tex, new Rect(0, 0, 16, 16),
                new Vector2(0.5f, 0.5f));
            return _dotSprite;
        }

        /// <summary>Route polyline as pooled dots on the heading-up
        /// minimap (ortho span 110 m). Refreshed when RouteVersion
        /// changes; positions follow the player each frame.</summary>
        private void RefreshMinimapRoute()
        {
            GameBootstrap b = Bootstrap;
            if (b == null || b.gps == null || minimapImage == null) return;
            VehicleController resolved = ResolveVehicle();
            if (resolved == null) return;
            int count = b.gps.CopyRoutePointsXZ(_routeBuffer);
            Rect rect = minimapImage.rectTransform.rect;
            float scale = rect.width / 110f;
            Vector3 playerPos = resolved.transform.position;
            int shown = 0;
            for (int i = 0; i < count; i += 2)
            {
                // North-up static map: world +X = map right, +Z = up.
                Vector2 offset = _routeBuffer[i] -
                    new Vector2(playerPos.x, playerPos.z);
                if (offset.magnitude > 54f) continue;
                Image dot = RouteDot(shown++);
                dot.rectTransform.anchoredPosition = offset * scale;
                dot.gameObject.SetActive(true);
            }
            for (int i = shown; i < _routeDots.Count; i++)
                _routeDots[i].gameObject.SetActive(false);
            _routeVersionSeen = b.gps.RouteVersion;
        }

        private Image RouteDot(int index)
        {
            while (_routeDots.Count <= index)
            {
                var go = new GameObject("RouteDot", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(minimapImage.rectTransform, false);
                var img = go.GetComponent<Image>();
                img.sprite = DotSprite();
                img.color = new Color(0.14f, 0.47f, 0.93f, 0.95f);
                img.raycastTarget = false;
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(9f, 9f);
                _routeDots.Add(img);
            }
            return _routeDots[index];
        }

    }
}
