using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>All 34 screens, in contract order. Builder authors one
    /// ScreenPanel per value and wires it into UIManager.screens.</summary>
    public enum ScreenId
    {
        Splash, Loading, MainMenu, NewGame, Tutorial, Hud, Phone,
        OrderDetails, Pickup, Handover, Success, Failure, CityMap, Garage,
        VehicleShop, Upgrades, Customization, Profile, Missions,
        Achievements, LevelUp, DistrictUnlock, Headquarters, Employees,
        BusinessUpgrades, DroneManagement, PassiveEarnings, Notifications,
        Pause, Settings, Help, Confirmation, SaveRecovery, Credits
    }

    /// <summary>
    /// Runtime list-row helper. Rows are instances of a builder-authored row
    /// prefab (see docs/UI_HANDLERS.md "Row prefab"): children named
    /// TitleText / SubtitleText / ValueText (Text) and ActionButton (Button
    /// with a child Text). Runtime listeners on rows are allowed by contract.
    /// </summary>
    public static class UiList
    {
        public static void Clear(Transform listRoot)
        {
            if (listRoot == null) return;
            for (int i = listRoot.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(listRoot.GetChild(i).gameObject);
        }

        /// <summary>Adds one row. actionLabel null/empty hides the button;
        /// onAction may be null for display-only rows.</summary>
        public static GameObject AddRow(GameObject rowPrefab, Transform listRoot,
            string title, string subtitle, string value,
            string actionLabel, Action onAction, bool actionInteractable = true)
        {
            if (rowPrefab == null || listRoot == null) return null;
            GameObject row = UnityEngine.Object.Instantiate(rowPrefab, listRoot);
            row.SetActive(true);
            SetChildText(row.transform, "TitleText", title);
            SetChildText(row.transform, "SubtitleText", subtitle);
            SetChildText(row.transform, "ValueText", value);

            Transform buttonTransform = row.transform.Find("ActionButton");
            if (buttonTransform != null)
            {
                Button button = buttonTransform.GetComponent<Button>();
                bool showButton = !string.IsNullOrEmpty(actionLabel);
                buttonTransform.gameObject.SetActive(showButton);
                if (button != null && showButton)
                {
                    Text label = button.GetComponentInChildren<Text>(true);
                    if (label != null) label.text = actionLabel;
                    button.interactable = actionInteractable;
                    button.onClick.RemoveAllListeners();
                    if (onAction != null)
                    {
                        Action captured = onAction;
                        button.onClick.AddListener(delegate { captured(); });
                    }
                }
            }
            return row;
        }

        private static void SetChildText(Transform root, string childName, string value)
        {
            Transform child = root.Find(childName);
            if (child == null) return;
            Text text = child.GetComponent<Text>();
            if (text != null) text.text = value ?? string.Empty;
            child.gameObject.SetActive(!string.IsNullOrEmpty(value));
        }
    }

    /// <summary>
    /// Screen stack + modal manager. Base screens (Splash, Loading, MainMenu,
    /// Hud) replace the whole stack. Other screens push; modal screens keep
    /// the screen below visible but non-interactable, non-modal screens hide
    /// the screen below (except Hud, which stays visible under Phone/Map/etc).
    /// Also owns the notification history and pending level-up flag.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Builder-wired: one panel per ScreenId (34)")]
        public List<ScreenPanel> screens = new List<ScreenPanel>();

        private readonly Dictionary<ScreenId, ScreenPanel> _panels =
            new Dictionary<ScreenId, ScreenPanel>();
        private readonly List<ScreenId> _stack = new List<ScreenId>();
        private readonly List<string> _notificationHistory = new List<string>();

        public const int MaxNotificationHistory = 30;

        public bool HasCurrentScreen { get { return _stack.Count > 0; } }

        public ScreenId Current
        {
            get { return _stack.Count > 0 ? _stack[_stack.Count - 1] : ScreenId.MainMenu; }
        }

        public ScreenPanel CurrentPanel
        {
            get { return HasCurrentScreen ? PanelFor(Current) : null; }
        }

        public int StackDepth { get { return _stack.Count; } }

        public IReadOnlyList<string> NotificationHistory
        {
            get { return _notificationHistory; }
        }

        /// <summary>Level reached since last shown; Success/Failure Continue
        /// routes through the LevelUp screen when &gt; 0.</summary>
        public int PendingLevelUp { get; private set; }

        private int _lastKnownLevel;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _panels.Clear();
            if (screens != null)
            {
                for (int i = 0; i < screens.Count; i++)
                {
                    ScreenPanel panel = screens[i];
                    if (panel == null) continue;
                    if (!_panels.ContainsKey(panel.id)) _panels.Add(panel.id, panel);
                    else Debug.LogWarning("[UIManager] Duplicate screen panel: " + panel.id);
                }
            }

            // Start from a clean slate; GameBootstrap shows Splash in Start.
            foreach (KeyValuePair<ScreenId, ScreenPanel> pair in _panels)
                pair.Value.SetVisible(false, false);
            _stack.Clear();
        }

        private void Start()
        {
            SaveData data = SaveService.Instance != null ? SaveService.Instance.Data : null;
            _lastKnownLevel = data != null ? data.level : 1;
        }

        private void OnEnable()
        {
            GameEvents.Notification += OnNotification;
            GameEvents.XpChanged += OnXpChanged;
        }

        private void OnDisable()
        {
            GameEvents.Notification -= OnNotification;
            GameEvents.XpChanged -= OnXpChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnNotification(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            _notificationHistory.Add(message);
            while (_notificationHistory.Count > MaxNotificationHistory)
                _notificationHistory.RemoveAt(0);
        }

        private void OnXpChanged(int xp, int level)
        {
            if (_lastKnownLevel > 0 && level > _lastKnownLevel)
                PendingLevelUp = level;
            _lastKnownLevel = level;
        }

        public void ClearNotifications()
        {
            _notificationHistory.Clear();
        }

        public int ConsumePendingLevelUp()
        {
            int level = PendingLevelUp;
            PendingLevelUp = 0;
            return level;
        }

        // ------------------------------------------------------ queries

        public ScreenPanel PanelFor(ScreenId screen)
        {
            ScreenPanel panel;
            return _panels.TryGetValue(screen, out panel) ? panel : null;
        }

        public bool Contains(ScreenId screen)
        {
            return _stack.Contains(screen);
        }

        public static bool IsBaseScreen(ScreenId screen)
        {
            return screen == ScreenId.Splash || screen == ScreenId.Loading ||
                   screen == ScreenId.MainMenu || screen == ScreenId.Hud;
        }

        public static bool IsModalScreen(ScreenId screen)
        {
            switch (screen)
            {
                case ScreenId.Confirmation:
                case ScreenId.LevelUp:
                case ScreenId.Success:
                case ScreenId.Failure:
                case ScreenId.Pause:
                case ScreenId.PassiveEarnings:
                case ScreenId.SaveRecovery:
                case ScreenId.Pickup:
                case ScreenId.Handover:
                case ScreenId.OrderDetails:
                    return true;
                default:
                    return false;
            }
        }

        // ------------------------------------------------------ navigation

        public void Show(ScreenId screen)
        {
            ScreenPanel panel = PanelFor(screen);
            if (panel == null)
            {
                Debug.LogWarning("[UIManager] No panel authored for " + screen);
                return;
            }

            if (HasCurrentScreen && Current == screen)
            {
                panel.Refresh();
                return;
            }

            // A finished order supersedes transient order screens.
            if (screen == ScreenId.Success || screen == ScreenId.Failure)
            {
                CloseScreen(ScreenId.Pickup);
                CloseScreen(ScreenId.Handover);
                CloseScreen(ScreenId.OrderDetails);
                CloseScreen(ScreenId.Phone);
            }

            if (IsBaseScreen(screen))
            {
                for (int i = 0; i < _stack.Count; i++)
                {
                    ScreenPanel old = PanelFor(_stack[i]);
                    if (old != null && old != panel) old.SetVisible(false, false);
                }
                _stack.Clear();
                _stack.Add(screen);
                panel.SetVisible(true, true);
                return;
            }

            int existing = _stack.IndexOf(screen);
            if (existing >= 0)
            {
                // Pop back to the already-open screen.
                while (_stack.Count - 1 > existing)
                {
                    ScreenPanel top = PanelFor(_stack[_stack.Count - 1]);
                    _stack.RemoveAt(_stack.Count - 1);
                    if (top != null) top.SetVisible(false, false);
                }
                panel.SetVisible(true, true);
                UpdateUnderlyingInteractable();
                return;
            }

            ScreenId previous = HasCurrentScreen ? Current : screen;
            bool keepPreviousVisible = HasCurrentScreen &&
                (previous == ScreenId.Hud || IsModalScreen(screen) || panel.isModal);
            _stack.Add(screen);
            if (HasCurrentScreen && _stack.Count > 1 && !keepPreviousVisible)
            {
                ScreenPanel prevPanel = PanelFor(previous);
                if (prevPanel != null) prevPanel.SetVisible(false, false);
            }
            panel.SetVisible(true, true);
            UpdateUnderlyingInteractable();
        }

        public void Back()
        {
            if (_stack.Count <= 1) return;
            ScreenPanel top = PanelFor(Current);
            _stack.RemoveAt(_stack.Count - 1);
            if (top != null) top.SetVisible(false, false);

            ScreenPanel next = PanelFor(Current);
            if (next != null) next.SetVisible(true, true);
            UpdateUnderlyingInteractable();
        }

        /// <summary>Pops the current screen and pushes another in its place
        /// (e.g. LevelUp -> VehicleShop without returning to Hud first).</summary>
        public void ReplaceTop(ScreenId screen)
        {
            if (_stack.Count > 0 && !IsBaseScreen(Current))
            {
                ScreenPanel top = PanelFor(Current);
                _stack.RemoveAt(_stack.Count - 1);
                if (top != null) top.SetVisible(false, false);
            }
            Show(screen);
        }

        /// <summary>Removes a screen from anywhere in the stack. If it was
        /// the top, the screen below is shown/refreshed.</summary>
        public void CloseScreen(ScreenId screen)
        {
            int index = _stack.IndexOf(screen);
            if (index < 0) return;
            bool wasTop = index == _stack.Count - 1;
            _stack.RemoveAt(index);
            ScreenPanel panel = PanelFor(screen);
            if (panel != null) panel.SetVisible(false, false);
            if (wasTop && HasCurrentScreen)
            {
                ScreenPanel next = PanelFor(Current);
                if (next != null) next.SetVisible(true, true);
                UpdateUnderlyingInteractable();
            }
        }

        public void ShowHud() { Show(ScreenId.Hud); }
        public void ShowMainMenu() { Show(ScreenId.MainMenu); }

        private void UpdateUnderlyingInteractable()
        {
            for (int i = 0; i < _stack.Count - 1; i++)
            {
                ScreenPanel panel = PanelFor(_stack[i]);
                if (panel != null && panel.IsVisible) panel.SetInteractable(false);
            }
        }

        // ------------------------------------------------------ confirmation

        /// <summary>Shows the Confirmation modal. The callback runs after
        /// the modal has closed, so it may safely Show another screen.</summary>
        public static void Confirm(string title, string body, Action onConfirm)
        {
            Confirm(title, body, "Confirm", "Cancel", onConfirm, null);
        }

        public static void Confirm(string title, string body,
            string confirmLabel, string cancelLabel,
            Action onConfirm, Action onCancel)
        {
            if (Instance == null)
            {
                Debug.LogWarning("[UIManager] Confirm with no UIManager: " + title);
                return;
            }
            ConfirmationScreen panel =
                Instance.PanelFor(ScreenId.Confirmation) as ConfirmationScreen;
            if (panel == null)
            {
                Debug.LogWarning("[UIManager] No ConfirmationScreen authored.");
                return;
            }
            panel.SetContent(title, body, confirmLabel, cancelLabel, onConfirm, onCancel);
            Instance.Show(ScreenId.Confirmation);
        }
    }
}
