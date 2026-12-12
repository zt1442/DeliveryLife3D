using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Stop-line trigger at a signalized approach. Leaving the zone while the
    /// approach light is red and moving faster than 1 m/s records RedLight.
    /// approachIndex: 0 = north-south, 1 = east-west.
    /// </summary>
    public class StopLineZone : MonoBehaviour
    {
        public TrafficLightController light;
        public int approachIndex;
        public ViolationTracker tracker;
        public float minSpeedMs = 1f;

        private void OnTriggerExit(Collider other)
        {
            if (light == null) return;
            if (!ZonePlayer.IsPlayer(other)) return;
            if (ZonePlayer.SpeedMs(other) <= minSpeedMs) return;
            if (!light.IsRedForApproach(approachIndex)) return;
            ViolationTracker resolved = ZonePlayer.ResolveTracker(tracker);
            if (resolved != null) resolved.Record(ViolationType.RedLight);
        }
    }
}
