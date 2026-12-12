using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Shared player-identification helpers for the zone components
    /// (StopLineZone, SidewalkZone, ParkingZone, LaneZone, SpeedMonitor,
    /// CollisionReporter — each in its own file for Unity serialization).
    /// Player identification: tag "Player" on the player root.
    /// </summary>
    internal static class ZonePlayer
    {
        public static bool IsPlayer(Collider other)
        {
            if (other == null) return false;
            if (other.CompareTag("Player")) return true;
            Transform parent = other.transform.parent;
            while (parent != null)
            {
                if (parent.CompareTag("Player")) return true;
                parent = parent.parent;
            }
            return false;
        }

        public static float SpeedMs(Collider other)
        {
            if (other == null) return 0f;
            var vehicle = other.GetComponentInParent<VehicleController>();
            if (vehicle != null) return Mathf.Abs(vehicle.SpeedMs);
            var rb = other.GetComponentInParent<Rigidbody>();
            if (rb == null) return 0f;
            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            return v.magnitude;
        }

        public static ViolationTracker ResolveTracker(ViolationTracker wired)
        {
            if (wired != null) return wired;
            if (ViolationTracker.Instance != null) return ViolationTracker.Instance;
            return Object.FindFirstObjectByType<ViolationTracker>();
        }
    }
}
