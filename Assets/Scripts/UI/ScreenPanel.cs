using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>
    /// Base class for every screen. Builder-wired public fields live on the
    /// subclasses; this base owns visibility (GameObject active + CanvasGroup)
    /// and shared service accessors / formatting helpers. Subclasses override
    /// Refresh() to pull dynamic values from services; Refresh runs on every
    /// OnShow. All service accessors null-guard so screens are safe in the
    /// headless harness and before GameBootstrap has wired everything.
    /// </summary>
    public class ScreenPanel : MonoBehaviour
    {
        [Header("Identity (builder sets)")]
        public ScreenId id;
        public CanvasGroup group;
        [Tooltip("Informational; UIManager.IsModalScreen(id) is authoritative.")]
        public bool isModal;

        public bool IsVisible { get; private set; }

        protected virtual void Awake()
        {
            if (group == null) group = GetComponent<CanvasGroup>();
        }

        // ------------------------------------------------------ lifecycle
        // Called by UIManager only. Do not call directly from screens.

        public void SetVisible(bool visible, bool interactable)
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (visible)
            {
                if (!gameObject.activeSelf) gameObject.SetActive(true);
                IsVisible = true;
                ApplyGroup(interactable);
                OnShow();
            }
            else
            {
                if (IsVisible) OnHide();
                IsVisible = false;
                ApplyGroup(false);
                if (gameObject.activeSelf) gameObject.SetActive(false);
            }
        }

        /// <summary>Updates raycast/interactable state without show/hide.</summary>
        public void SetInteractable(bool interactable)
        {
            if (IsVisible) ApplyGroup(interactable);
        }

        private void ApplyGroup(bool interactable)
        {
            if (group == null) return;
            group.alpha = IsVisible ? 1f : 0f;
            group.interactable = IsVisible && interactable;
            group.blocksRaycasts = IsVisible && interactable;
        }

        public virtual void OnShow() { Refresh(); }
        public virtual void OnHide() { }

        /// <summary>Re-read services and update dynamic fields.</summary>
        public virtual void Refresh() { }

        // ------------------------------------------------------ services

        protected GameBootstrap Bootstrap
        {
            get { return GameBootstrap.Instance; }
        }

        protected SaveService Save
        {
            get
            {
                if (Bootstrap != null && Bootstrap.save != null) return Bootstrap.save;
                return SaveService.Instance;
            }
        }

        protected SaveData Data
        {
            get
            {
                SaveService save = Save;
                if (save != null && save.Data != null) return save.Data;
                EconomyService economy = Economy;
                return economy != null ? economy.Data : null;
            }
        }

        protected EconomyService Economy
        {
            get
            {
                if (Bootstrap != null && Bootstrap.economy != null) return Bootstrap.economy;
                return EconomyService.Instance;
            }
        }

        protected OrderManager Orders
        {
            get
            {
                if (Bootstrap != null && Bootstrap.orders != null) return Bootstrap.orders;
                return OrderManager.Instance;
            }
        }

        protected BusinessService Business
        {
            get
            {
                if (Bootstrap != null && Bootstrap.business != null) return Bootstrap.business;
                return FindFirstObjectByType<BusinessService>();
            }
        }

        protected AchievementService Achievements
        {
            get
            {
                if (Bootstrap != null && Bootstrap.achievements != null) return Bootstrap.achievements;
                return FindFirstObjectByType<AchievementService>();
            }
        }

        /// <summary>Vehicle configs: screen field first, else the player's list.</summary>
        protected List<VehicleConfig> ResolveVehicleConfigs(List<VehicleConfig> field)
        {
            if (field != null && field.Count > 0) return field;
            if (Bootstrap != null && Bootstrap.vehicle != null &&
                Bootstrap.vehicle.vehicles != null)
                return Bootstrap.vehicle.vehicles;
            return field;
        }

        // ------------------------------------------------------ navigation

        protected void Go(ScreenId screen)
        {
            if (UIManager.Instance != null) UIManager.Instance.Show(screen);
        }

        protected void GoBack()
        {
            if (UIManager.Instance != null) UIManager.Instance.Back();
        }

        /// <summary>Button click cue. UI never plays event cues (order,
        /// violation, success...) — GameBootstrap owns those.</summary>
        protected void Click()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.Play("Click");
        }

        protected void Notify(string message)
        {
            GameEvents.RaiseNotification(message);
        }

        // ------------------------------------------------------ formatting

        protected static void SetText(Text text, string value)
        {
            if (text != null) text.text = value ?? string.Empty;
        }

        protected static string Money(int amount)
        {
            return (amount < 0 ? "-$" : "$") + Mathf.Abs(amount).ToString("N0");
        }

        protected static string SignedMoney(int amount)
        {
            return (amount >= 0 ? "+" : "-") + Money(Mathf.Abs(amount));
        }

        /// <summary>Seconds -> "1:05" (or "0:07").</summary>
        protected static string FormatClock(float seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (total / 60) + ":" + (total % 60).ToString("00");
        }

        protected static string FormatDistance(float meters)
        {
            if (meters < 0f) return "-- m";
            if (meters >= 1000f) return (meters / 1000f).ToString("0.0") + " km";
            return Mathf.RoundToInt(meters) + " m";
        }

        protected static string VehicleDisplayName(VehicleConfig config)
        {
            if (config == null) return "Vehicle";
            return string.IsNullOrEmpty(config.displayName)
                ? config.type.ToString()
                : config.displayName;
        }

        protected static string ViolationLabel(ViolationType type)
        {
            switch (type)
            {
                case ViolationType.RedLight: return "Ran a red light";
                case ViolationType.Speeding: return "Speeding";
                case ViolationType.WrongWay: return "Wrong way";
                case ViolationType.Sidewalk: return "Riding on sidewalk";
                case ViolationType.Collision: return "Collision";
                case ViolationType.IllegalParking: return "Illegal parking";
                default: return type.ToString();
            }
        }

        protected static string OrderSummary(Order order)
        {
            if (order == null) return "No order";
            return order.food + " from " + order.restaurantName +
                   " to " + order.customerName;
        }
    }
}
