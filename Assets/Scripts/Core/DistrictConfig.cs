using UnityEngine;

namespace DeliveryLife
{
    /// <summary>One unlockable city district. Builder authors 6 assets.</summary>
    [CreateAssetMenu(menuName = "Delivery Life/District Config", fileName = "DistrictConfig")]
    public class DistrictConfig : ScriptableObject
    {
        public string districtId = "neighborhood";
        public string displayName = "Neighborhood";
        public int requiredLevel = 1;
        public int unlockCost;
        public bool unlockedByDefault;
    }
}
