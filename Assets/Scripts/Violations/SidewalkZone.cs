using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Sidewalk trigger. Riding faster than 2 m/s inside for over 1.5s
    /// records Sidewalk (tracker cooldown prevents spam while staying).
    /// </summary>
    public class SidewalkZone : MonoBehaviour
    {
        public ViolationTracker tracker;
        public float minSpeedMs = 2f;
        public float graceSeconds = 1.5f;

        private float fastTime;

        private void OnTriggerStay(Collider other)
        {
            if (Time.timeScale <= 0f) return;
            if (!ZonePlayer.IsPlayer(other)) return;
            if (ZonePlayer.SpeedMs(other) > minSpeedMs)
            {
                fastTime += Time.fixedDeltaTime;
                if (fastTime >= graceSeconds)
                {
                    fastTime = 0f;
                    ViolationTracker resolved = ZonePlayer.ResolveTracker(tracker);
                    if (resolved != null) resolved.Record(ViolationType.Sidewalk);
                }
            }
            else
            {
                fastTime = 0f;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (ZonePlayer.IsPlayer(other)) fastTime = 0f;
        }
    }
}
