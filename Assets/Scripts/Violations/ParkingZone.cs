using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// No-parking trigger. Stopping inside for over 4s while an order is
    /// active and away from the current target records IllegalParking once
    /// per entry.
    /// </summary>
    public class ParkingZone : MonoBehaviour
    {
        public ViolationTracker tracker;
        public OrderManager orders;
        public float stoppedSpeedMs = 0.5f;
        public float graceSeconds = 4f;
        public float targetExemptRadius = 6f;

        private float stoppedTime;
        private bool recordedThisEntry;

        private void OnTriggerStay(Collider other)
        {
            if (Time.timeScale <= 0f || recordedThisEntry) return;
            if (!ZonePlayer.IsPlayer(other)) return;

            OrderManager manager = orders != null ? orders : OrderManager.Instance;
            bool orderActive = manager != null
                ? manager.HasActiveOrder
                : (ZonePlayer.ResolveTracker(tracker) != null &&
                   ZonePlayer.ResolveTracker(tracker).Tracking);
            if (!orderActive)
            {
                stoppedTime = 0f;
                return;
            }

            // Stopping at the pickup/customer point is legal.
            if (manager != null && manager.CurrentTarget != null)
            {
                Vector3 playerPos = other.transform.position;
                Vector3 targetPos = manager.CurrentTarget.position;
                float dx = playerPos.x - targetPos.x;
                float dz = playerPos.z - targetPos.z;
                if (dx * dx + dz * dz <= targetExemptRadius * targetExemptRadius)
                {
                    stoppedTime = 0f;
                    return;
                }
            }

            if (ZonePlayer.SpeedMs(other) < stoppedSpeedMs)
            {
                stoppedTime += Time.fixedDeltaTime;
                if (stoppedTime >= graceSeconds)
                {
                    recordedThisEntry = true;
                    stoppedTime = 0f;
                    ViolationTracker resolved = ZonePlayer.ResolveTracker(tracker);
                    if (resolved != null) resolved.Record(ViolationType.IllegalParking);
                }
            }
            else
            {
                stoppedTime = 0f;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (!ZonePlayer.IsPlayer(other)) return;
            stoppedTime = 0f;
            recordedThisEntry = false;
        }
    }
}
