using UnityEngine;

namespace DeliveryLife
{
    /// <summary>One purchasable vehicle. Builder authors 7 assets (GDD prices).</summary>
    [CreateAssetMenu(menuName = "Delivery Life/Vehicle Config", fileName = "VehicleConfig")]
    public class VehicleConfig : ScriptableObject
    {
        public VehicleType type;
        public string displayName = "Bicycle";
        public int price;
        public int requiredLevel = 1;

        [Header("Handling")]
        public float maxSpeed = 7f;       // m/s
        public float acceleration = 4f;   // m/s^2
        public float brakeForce = 8f;     // m/s^2
        public float turnSpeed = 90f;     // deg/s cap
        public float capacity = 1f;       // simultaneous orders

        [Header("Handling detail (reconstruction v1.1)")]
        [Tooltip("Lateral grip damping rate (1/s). Higher = less slide.")]
        public float grip = 9f;
        [Tooltip("Reverse speed cap, m/s.")]
        public float maxReverseSpeed = 3f;
        [Tooltip("Wheel radius for spin visuals, m.")]
        public float wheelRadius = 0.32f;
        [Tooltip("Front wheel steering lock, degrees.")]
        public float steeringLockDeg = 32f;
        [Tooltip("Wheelbase for turning-radius yaw model, m.")]
        public float wheelbase = 1.1f;
        [Tooltip("Coast deceleration when throttle released, m/s^2.")]
        public float coastDeceleration = 1.6f;
        [Tooltip("Throttle response exponent (>1 = gentler low end).")]
        public float throttleCurve = 1.12f;

        [Header("Energy / looks")]
        public float energyCapacity = 100f;
        public Color paintColor = Palette.Primary;
    }
}
