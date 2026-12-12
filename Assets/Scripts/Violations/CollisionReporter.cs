using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Lives on the player. A horizontal impact faster than 3 m/s records
    /// Collision (tracker applies the 3s collision cooldown). Pure vertical
    /// landings (drone touchdown) are ignored.
    /// </summary>
    public class CollisionReporter : MonoBehaviour
    {
        public ViolationTracker tracker;
        public VehicleController vehicle;
        public float minImpactSpeedMs = 3f;

        private void Awake()
        {
            if (vehicle == null) vehicle = GetComponentInParent<VehicleController>();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null) return;
            Vector3 relative = collision.relativeVelocity;
            relative.y = 0f;
            if (relative.magnitude <= minImpactSpeedMs) return;
            ViolationTracker resolved = ZonePlayer.ResolveTracker(tracker);
            if (resolved != null) resolved.Record(ViolationType.Collision);
        }
    }
}
