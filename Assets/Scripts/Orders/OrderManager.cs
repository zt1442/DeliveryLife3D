using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Offer generation, order lifecycle, deadline timer and pickup/handover
    /// checks. Timer is pause-aware via <see cref="Paused"/> (GameBootstrap
    /// also zeroes Time.timeScale). Update performs no allocations: the timer
    /// tick event is throttled and all lists are reused.
    /// </summary>
    public class OrderManager : MonoBehaviour
    {
        public static OrderManager Instance { get; private set; }

        public GameConfig config;
        public List<DeliveryPoint> restaurants = new List<DeliveryPoint>();
        public List<DeliveryPoint> customers = new List<DeliveryPoint>();
        public ViolationTracker violations;
        public EconomyService economy;
        public float offerInterval = 6f;

        public Transform player;
        public VehicleController playerVehicle;

        /// <summary>When true the deadline timer and offer generation freeze.</summary>
        public bool Paused;

        /// <summary>Auto-generate a new offer whenever idle. UI may disable.</summary>
        public bool offersEnabled = true;

        public const float InteractRadius = 4f;
        public const float StoppedSpeedMs = 0.5f;

        public Order Current { get; set; }
        public Order Offered { get; set; }
        public Order LastCompletedOrder { get; private set; }
        public Order LastFailedOrder { get; private set; }
        public SettlementResult LastSettlement { get; private set; }

        public bool HasActiveOrder
        {
            get { return Current != null && Current.IsActive; }
        }

        /// <summary>GPS target: pickup before collection, customer after, else null.</summary>
        public Transform CurrentTarget
        {
            get
            {
                if (Current == null) return null;
                if (Current.IsPickupPhase) return Current.pickupPoint;
                if (Current.IsCustomerPhase) return Current.dropoffPoint;
                return null;
            }
        }

        public float DistanceToTarget
        {
            get
            {
                Transform target = CurrentTarget;
                Transform origin = PlayerTransform;
                if (target == null || origin == null) return -1f;
                return HorizontalDistance(origin.position, target.position);
            }
        }

        private Transform PlayerTransform
        {
            get
            {
                if (player != null) return player;
                if (playerVehicle != null) return playerVehicle.transform;
                return null;
            }
        }

        private float offerTimer = 2f;
        private float tickTimer;

        private static readonly string[] RestaurantFallbackNames =
        {
            "Pizza Palace", "Burger Barn", "Noodle House", "Taco Truck Stop"
        };

        private static readonly string[] CustomerFallbackNames =
        {
            "Alex", "Maria", "Chen", "Priya", "Omar", "Sofia",
            "Liam", "Nora", "Yusuf", "Emma", "Kenji", "Layla"
        };

        private void Awake()
        {
            Instance = this;
            ResolveRefs();
            // No order is active at boot, so zones must not record yet.
            if (violations != null) violations.Tracking = false;
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void ResolveRefs()
        {
            if (violations == null) violations = ViolationTracker.Instance;
            if (economy == null) economy = EconomyService.Instance;
        }

        private void Update()
        {
            if (Paused) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (HasActiveOrder)
            {
                // Transient states advance on the first tick after accept/pickup.
                if (Current.state == OrderState.Accepted)
                    Current.state = OrderState.TravelingToPickup;
                else if (Current.state == OrderState.Collected)
                    Current.state = OrderState.TravelingToCustomer;

                Current.timeRemaining -= dt;

                tickTimer += dt;
                if (tickTimer >= 0.25f)
                {
                    tickTimer = 0f;
                    GameEvents.RaiseTimerTick(Mathf.Max(0f, Current.timeRemaining));
                }

                if (Current.timeRemaining <= 0f)
                {
                    Current.timeRemaining = 0f;
                    FailCurrent("Time expired! The order was cancelled.");
                }
                return;
            }

            if (offersEnabled && Offered == null)
            {
                offerTimer -= dt;
                if (offerTimer <= 0f)
                {
                    // Reset first so a failed generation retries after the
                    // interval instead of every frame.
                    offerTimer = Mathf.Max(1f, offerInterval);
                    GenerateOffer();
                }
            }
        }

        // ------------------------------------------------------------- offers

        /// <summary>Deadline formula from the contracts, clamped to [60, 300]s.</summary>
        public static float ComputeDeadline(float distanceMeters, float buffer)
        {
            float deadline = distanceMeters / 6.5f * buffer + 30f;
            return Mathf.Clamp(deadline, 60f, 300f);
        }

        /// <summary>
        /// Creates a reachable offer: a real restaurant point and a distinct
        /// customer point, preferring pairs at least 15m apart. No-op when
        /// points are unwired or an offer/order already exists.
        /// </summary>
        public void GenerateOffer()
        {
            if (Offered != null || HasActiveOrder) return;
            if (restaurants == null || customers == null) return;
            if (restaurants.Count == 0 || customers.Count == 0) return;

            DeliveryPoint bestRestaurant = null;
            DeliveryPoint bestCustomer = null;
            float bestDistance = -1f;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                DeliveryPoint restaurant = restaurants[UnityEngine.Random.Range(0, restaurants.Count)];
                DeliveryPoint customer = customers[UnityEngine.Random.Range(0, customers.Count)];
                if (restaurant == null || customer == null) continue;
                if (restaurant.InteractPoint == customer.InteractPoint) continue;

                float distance = HorizontalDistance(
                    restaurant.InteractPosition, customer.InteractPosition);
                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    bestRestaurant = restaurant;
                    bestCustomer = customer;
                }
                if (distance >= 15f) break; // good enough; stop sampling
            }

            if (bestRestaurant == null || bestCustomer == null) return;

            float buffer = config != null ? config.deadlineBuffer : 1.6f;
            float deadline = ComputeDeadline(bestDistance, buffer);
            FoodType food = (FoodType)UnityEngine.Random.Range(
                0, Enum.GetValues(typeof(FoodType)).Length);

            Offered = new Order
            {
                id = Guid.NewGuid().ToString("N"),
                food = food,
                restaurantName = PointName(bestRestaurant, RestaurantFallbackNames),
                customerName = PointName(bestCustomer, CustomerFallbackNames),
                pickupPoint = bestRestaurant.InteractPoint,
                dropoffPoint = bestCustomer.InteractPoint,
                pickupDeliveryPoint = bestRestaurant,
                dropoffDeliveryPoint = bestCustomer,
                distanceMeters = bestDistance,
                deadlineSeconds = deadline,
                timeRemaining = deadline,
                state = OrderState.Available,
                baseReward = config != null ? config.baseReward : SettlementCalculator.DefaultBaseReward,
                violations = new List<ViolationRecord>()
            };

            GameEvents.RaiseOrderOffered(Offered);
            GameEvents.RaiseNotification(
                "New order: " + food + " from " + Offered.restaurantName);
        }

        public void AcceptOffer()
        {
            if (Offered == null || HasActiveOrder) return;
            ResolveRefs();
            Current = Offered;
            Offered = null;
            Current.state = OrderState.Accepted;
            Current.timeRemaining = Current.deadlineSeconds;
            tickTimer = 0f;
            if (violations != null) violations.BeginOrder();
            GameEvents.RaiseOrderAccepted(Current);
            GameEvents.RaiseTimerTick(Current.timeRemaining);
            GameEvents.RaiseNotification(
                "Pick up the " + Current.food + " at " + Current.restaurantName);
        }

        public void DeclineOffer()
        {
            if (Offered == null) return;
            Offered.state = OrderState.Cancelled;
            Offered = null;
            offerTimer = Mathf.Max(1f, offerInterval);
        }

        /// <summary>Player-cancelled order: settles as failed (pays 0, once).</summary>
        public void CancelCurrent()
        {
            if (!HasActiveOrder) return;
            FailCurrent("Order cancelled.");
        }

        // -------------------------------------------------------- interactions

        public bool TryPickup()
        {
            if (Current == null || !Current.IsPickupPhase) return false;
            if (!CanInteract(Current.pickupPoint)) return false;

            Current.state = OrderState.Collected;
            GameEvents.RaiseOrderPickedUp(Current);
            GameEvents.RaiseNotification("Deliver to " + Current.customerName);
            return true;
        }

        public bool TryHandover()
        {
            if (Current == null || !Current.IsCustomerPhase) return false;
            if (!CanInteract(Current.dropoffPoint)) return false;

            ResolveRefs();
            Order order = Current;
            SnapshotViolations(order);
            bool onTime = order.timeRemaining > 0f;
            order.state = OrderState.Completed;
            LastSettlement = economy != null
                ? economy.SettleOrder(order, onTime, false)
                : SettlementCalculator.Calculate(config, order.violations, onTime, false);
            LastCompletedOrder = order;
            Current = null;
            EndTracking();
            offerTimer = Mathf.Max(1f, offerInterval);
            GameEvents.RaiseOrderCompleted(order);
            GameEvents.RaiseNotification(
                "Delivered! You earned $" + LastSettlement.netPayout);
            return true;
        }

        /// <summary>Within InteractRadius (horizontal) and stopped.</summary>
        private bool CanInteract(Transform point)
        {
            Transform origin = PlayerTransform;
            if (point == null || origin == null) return false;
            if (HorizontalDistance(origin.position, point.position) > InteractRadius)
                return false;
            return PlayerSpeedMs() < StoppedSpeedMs;
        }

        private float PlayerSpeedMs()
        {
            if (playerVehicle != null) return Mathf.Abs(playerVehicle.SpeedMs);
            Transform origin = PlayerTransform;
            if (origin != null)
            {
                Rigidbody rb = origin.GetComponentInParent<Rigidbody>();
                if (rb != null)
                {
                    Vector3 v = rb.linearVelocity;
                    v.y = 0f;
                    return v.magnitude;
                }
            }
            return 0f;
        }

        // -------------------------------------------------------------- failure

        private void FailCurrent(string message)
        {
            if (Current == null) return;
            ResolveRefs();
            Order order = Current;
            SnapshotViolations(order);
            order.state = OrderState.Failed;
            LastSettlement = economy != null
                ? economy.SettleOrder(order, false, true)
                : SettlementResult.Zero(true, false);
            LastFailedOrder = order;
            Current = null;
            EndTracking();
            offerTimer = Mathf.Max(1f, offerInterval);
            GameEvents.RaiseOrderFailed(order);
            GameEvents.RaiseNotification(message);
        }

        private void SnapshotViolations(Order order)
        {
            if (order.violations == null)
                order.violations = new List<ViolationRecord>();
            else
                order.violations.Clear();

            if (violations != null && violations.CurrentOrderViolations != null)
            {
                List<ViolationRecord> source = violations.CurrentOrderViolations;
                for (int i = 0; i < source.Count; i++)
                    if (source[i] != null) order.violations.Add(source[i]);
            }
        }

        private void EndTracking()
        {
            if (violations != null)
            {
                violations.Tracking = false;
                violations.Clear();
            }
        }

        private static string PointName(DeliveryPoint point, string[] fallbacks)
        {
            if (point != null && !string.IsNullOrEmpty(point.pointName))
                return point.pointName;
            return fallbacks[UnityEngine.Random.Range(0, fallbacks.Length)];
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
