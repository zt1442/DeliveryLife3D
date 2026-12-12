using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    public enum VehicleType
    {
        Bicycle,
        EBike,
        Scooter,
        Motorcycle,
        Car,
        Van,
        Drone
    }

    public enum ViolationType
    {
        RedLight,
        Speeding,
        WrongWay,
        Sidewalk,
        Collision,
        IllegalParking
    }

    public enum OrderState
    {
        Available,
        Accepted,
        TravelingToPickup,
        Collected,
        TravelingToCustomer,
        Completed,
        Failed,
        Cancelled
    }

    public enum FoodType
    {
        Pizza,
        Burger,
        HotDog,
        Coffee,
        Groceries,
        Parcel
    }

    /// <summary>
    /// Central, allocation-free event bus. Subscribers are responsible for
    /// unsubscribing (typically in OnDisable) so stale listeners never fire.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<Order> OrderOffered;
        public static event Action<Order> OrderAccepted;
        public static event Action<Order> OrderPickedUp;
        public static event Action<Order> OrderCompleted;
        public static event Action<Order> OrderFailed;
        public static event Action<ViolationRecord> ViolationRecorded;
        public static event Action<int> CashChanged;
        public static event Action<int, int> XpChanged;
        public static event Action<string> Notification;
        public static event Action<float> TimerTick;
        public static event Action<VehicleType> VehicleChanged;
        public static event Action<bool> PausedChanged;

        public static void RaiseOrderOffered(Order order)
        {
            Action<Order> handler = OrderOffered;
            if (handler != null) handler(order);
        }

        public static void RaiseOrderAccepted(Order order)
        {
            Action<Order> handler = OrderAccepted;
            if (handler != null) handler(order);
        }

        public static void RaiseOrderPickedUp(Order order)
        {
            Action<Order> handler = OrderPickedUp;
            if (handler != null) handler(order);
        }

        public static void RaiseOrderCompleted(Order order)
        {
            Action<Order> handler = OrderCompleted;
            if (handler != null) handler(order);
        }

        public static void RaiseOrderFailed(Order order)
        {
            Action<Order> handler = OrderFailed;
            if (handler != null) handler(order);
        }

        public static void RaiseViolationRecorded(ViolationRecord record)
        {
            Action<ViolationRecord> handler = ViolationRecorded;
            if (handler != null) handler(record);
        }

        public static void RaiseCashChanged(int cash)
        {
            Action<int> handler = CashChanged;
            if (handler != null) handler(cash);
        }

        public static void RaiseXpChanged(int xp, int level)
        {
            Action<int, int> handler = XpChanged;
            if (handler != null) handler(xp, level);
        }

        public static void RaiseNotification(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            Action<string> handler = Notification;
            if (handler != null) handler(message);
        }

        public static void RaiseTimerTick(float secondsRemaining)
        {
            Action<float> handler = TimerTick;
            if (handler != null) handler(secondsRemaining);
        }

        public static void RaiseVehicleChanged(VehicleType vehicle)
        {
            Action<VehicleType> handler = VehicleChanged;
            if (handler != null) handler(vehicle);
        }

        public static void RaisePausedChanged(bool paused)
        {
            Action<bool> handler = PausedChanged;
            if (handler != null) handler(paused);
        }

        /// <summary>Drops every subscriber. Used by tests and scene teardown.</summary>
        public static void ClearAll()
        {
            OrderOffered = null;
            OrderAccepted = null;
            OrderPickedUp = null;
            OrderCompleted = null;
            OrderFailed = null;
            ViolationRecorded = null;
            CashChanged = null;
            XpChanged = null;
            Notification = null;
            TimerTick = null;
            VehicleChanged = null;
            PausedChanged = null;
        }
    }

    /// <summary>Shared brand palette (GDD). Colors are parsed once at startup.</summary>
    public static class Palette
    {
        public static readonly Color Primary = Hex("#2478ED");
        public static readonly Color Success = Hex("#24B878");
        public static readonly Color Gold = Hex("#FFC344");
        public static readonly Color Warning = Hex("#EF5350");
        public static readonly Color Navy = Hex("#192B45");
        public static readonly Color SoftWhite = Hex("#F4F7FC");

        /// <summary>
        /// Parses "#RGB", "#RRGGBB" or "#RRGGBBAA" (the leading '#' is optional).
        /// Returns magenta for invalid input so authoring mistakes are visible.
        /// </summary>
        public static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.magenta;
            string s = hex.Trim();
            if (s.Length > 0 && s[0] == '#') s = s.Substring(1);

            if (s.Length == 3)
            {
                int r = HexDigit(s[0]);
                int g = HexDigit(s[1]);
                int b = HexDigit(s[2]);
                if (r < 0 || g < 0 || b < 0) return Color.magenta;
                return new Color((r * 17) / 255f, (g * 17) / 255f, (b * 17) / 255f, 1f);
            }

            if (s.Length == 6 || s.Length == 8)
            {
                int r = HexByte(s, 0);
                int g = HexByte(s, 2);
                int b = HexByte(s, 4);
                int a = s.Length == 8 ? HexByte(s, 6) : 255;
                if (r < 0 || g < 0 || b < 0 || a < 0) return Color.magenta;
                return new Color(r / 255f, g / 255f, b / 255f, a / 255f);
            }

            return Color.magenta;
        }

        private static int HexDigit(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private static int HexByte(string s, int index)
        {
            int hi = HexDigit(s[index]);
            int lo = HexDigit(s[index + 1]);
            if (hi < 0 || lo < 0) return -1;
            return hi * 16 + lo;
        }
    }

    /// <summary>
    /// Simple component pool. After prewarm, Get/Release perform no managed
    /// allocations (stack + hash set are reused). Released objects are
    /// deactivated and reparented under the pool parent.
    /// </summary>
    public class ObjectPool<T> where T : Component
    {
        private readonly T prefab;
        private readonly Transform parent;
        private readonly Stack<T> available = new Stack<T>();
        private readonly HashSet<T> pooled = new HashSet<T>();
        private readonly List<T> all = new List<T>();

        public int CountAll { get { return all.Count; } }
        public int CountAvailable { get { return available.Count; } }
        public int CountActive { get { return all.Count - available.Count; } }

        public ObjectPool(T prefab, Transform parent, int prewarm)
        {
            this.prefab = prefab;
            this.parent = parent;
            if (prefab == null) return;
            for (int i = 0; i < prewarm; i++)
            {
                T item = Create();
                item.gameObject.SetActive(false);
                available.Push(item);
                pooled.Add(item);
            }
        }

        public T Get()
        {
            if (prefab == null) return null;
            T item;
            while (available.Count > 0)
            {
                item = available.Pop();
                pooled.Remove(item);
                if (item != null)
                {
                    item.gameObject.SetActive(true);
                    return item;
                }
                // Destroyed externally: drop it from bookkeeping and continue.
                all.Remove(item);
            }
            item = Create();
            item.gameObject.SetActive(true);
            return item;
        }

        public void Release(T item)
        {
            if (item == null) return;
            if (pooled.Contains(item)) return; // double-release guard
            item.gameObject.SetActive(false);
            if (parent != null && item.transform.parent != parent)
                item.transform.SetParent(parent, false);
            available.Push(item);
            pooled.Add(item);
            if (!all.Contains(item)) all.Add(item);
        }

        public void ReleaseAll()
        {
            for (int i = 0; i < all.Count; i++)
            {
                T item = all[i];
                if (item != null && !pooled.Contains(item))
                    Release(item);
            }
        }

        private T Create()
        {
            T item = parent != null
                ? UnityEngine.Object.Instantiate(prefab, parent)
                : UnityEngine.Object.Instantiate(prefab);
            all.Add(item);
            return item;
        }
    }
}
