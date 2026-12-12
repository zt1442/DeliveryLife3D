using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Authored pickup / dropoff marker in the city. Builder places 2
    /// restaurants + 10 customers and wires them into OrderManager.
    /// </summary>
    public class DeliveryPoint : MonoBehaviour
    {
        public string pointName;
        public bool isRestaurant;
        public Transform interactPoint;
        public string districtId = "neighborhood";

        /// <summary>Interaction anchor (self when interactPoint is unwired).</summary>
        public Transform InteractPoint
        {
            get { return interactPoint != null ? interactPoint : transform; }
        }

        public Vector3 InteractPosition
        {
            get { return InteractPoint.position; }
        }

        private void Awake()
        {
            if (interactPoint == null) interactPoint = transform;
            if (string.IsNullOrEmpty(pointName)) pointName = gameObject.name;
        }
    }
}
