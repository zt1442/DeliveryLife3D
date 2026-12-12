using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Global economy / rules tuning. Defaults are the GDD v0.2 numbers;
    /// SceneBuilder authors one asset from these defaults.
    /// </summary>
    [CreateAssetMenu(menuName = "Delivery Life/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("Settlement")]
        public int baseReward = 120;
        public int onTimeBonus = 25;
        public int cleanBonus = 20;
        public int xpPerDelivery = 50;

        [Header("Fines")]
        public int redLightFine = 20;
        public int speedingFine = 15;
        public int wrongWayFine = 25;
        public int sidewalkFine = 15;
        public int collisionFine = 30;
        public int parkingFine = 10;

        [Header("Driving / orders")]
        public float speedLimitKmh = 30f;
        public float deadlineBuffer = 1.6f;
        public float pickupSeconds = 2f;

        [Header("Business / passive income")]
        public float passiveIncomeCapHours = 8f;
        public int employeeIncomePerHour = 90;
        public int employeeSalaryPerHour = 35;

        public int FineFor(ViolationType type)
        {
            switch (type)
            {
                case ViolationType.RedLight: return redLightFine;
                case ViolationType.Speeding: return speedingFine;
                case ViolationType.WrongWay: return wrongWayFine;
                case ViolationType.Sidewalk: return sidewalkFine;
                case ViolationType.Collision: return collisionFine;
                case ViolationType.IllegalParking: return parkingFine;
                default: return 0;
            }
        }
    }
}
