using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// One delivery job. Plain data; OrderManager owns its lifecycle and
    /// EconomyService settles it exactly once by <see cref="id"/>.
    /// </summary>
    [Serializable]
    public class Order
    {
        public string id;
        public FoodType food;
        public string restaurantName;
        public string customerName;

        public Transform pickupPoint;
        public Transform dropoffPoint;
        public DeliveryPoint pickupDeliveryPoint;
        public DeliveryPoint dropoffDeliveryPoint;

        public float distanceMeters;
        public float deadlineSeconds;
        public float timeRemaining;
        public OrderState state;
        public int baseReward;

        /// <summary>Snapshot of the tracker's list, taken at settle time.</summary>
        public List<ViolationRecord> violations = new List<ViolationRecord>();

        public bool IsActive
        {
            get
            {
                return state == OrderState.Accepted ||
                       state == OrderState.TravelingToPickup ||
                       state == OrderState.Collected ||
                       state == OrderState.TravelingToCustomer;
            }
        }

        public bool IsPickupPhase
        {
            get { return state == OrderState.Accepted || state == OrderState.TravelingToPickup; }
        }

        public bool IsCustomerPhase
        {
            get { return state == OrderState.Collected || state == OrderState.TravelingToCustomer; }
        }

        public float ElapsedSeconds
        {
            get { return Mathf.Max(0f, deadlineSeconds - timeRemaining); }
        }
    }

}
