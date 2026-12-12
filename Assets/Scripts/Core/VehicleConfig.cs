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
        public float turnSpeed = 90f;     // deg/s
        public float capacity = 1f;       // simultaneous orders

        [Header("Energy / looks")]
        public float energyCapacity = 100f;
        public Color paintColor = Palette.Primary;
    }
}
