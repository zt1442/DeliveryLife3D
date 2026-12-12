using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Lives on the player. Sustained speeding (over the limit for 2s) and
    /// sustained wrong-way driving (velocity against the lane direction for
    /// 2s) record violations. Update allocates nothing.
    /// </summary>
    public class SpeedMonitor : MonoBehaviour
    {
        public GameConfig config;
        public ViolationTracker tracker;
        public VehicleController vehicle;
        public Rigidbody rb;

        /// <summary>Legal travel direction of the current lane (set by LaneZone).</summary>
        public Vector3 currentLaneDirection;
        public bool hasLaneDirection;

        public float speedingGraceSeconds = 2f;
        public float wrongWayGraceSeconds = 2f;
        public float wrongWayDotThreshold = -0.7f;
        public float wrongWayMinSpeedMs = 2f;

        private float speedingTime;
        private float wrongWayTime;
        private float laneAge;

        private void Awake()
        {
            if (vehicle == null) vehicle = GetComponentInParent<VehicleController>();
            if (rb == null) rb = GetComponentInParent<Rigidbody>();
        }

        public void SetLaneDirection(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            currentLaneDirection = direction.normalized;
            hasLaneDirection = true;
            laneAge = 0f;
        }

        public float SpeedLimitKmh
        {
            get { return config != null ? config.speedLimitKmh : 30f; }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float speedMs = CurrentSpeedMs();
            float speedKmh = speedMs * 3.6f;

            if (speedKmh > SpeedLimitKmh)
            {
                speedingTime += dt;
                if (speedingTime >= speedingGraceSeconds)
                {
                    speedingTime = 0f;
                    Record(ViolationType.Speeding);
                }
            }
            else
            {
                speedingTime = 0f;
            }

            if (hasLaneDirection)
            {
                laneAge += dt;
                if (laneAge > 1f)
                {
                    hasLaneDirection = false;
                    wrongWayTime = 0f;
                }
            }

            if (hasLaneDirection && speedMs > wrongWayMinSpeedMs)
            {
                Vector3 velocity = CurrentVelocity();
                velocity.y = 0f;
                if (velocity.sqrMagnitude > 0.01f)
                {
                    float dot = Vector3.Dot(velocity.normalized, currentLaneDirection);
                    if (dot < wrongWayDotThreshold)
                    {
                        wrongWayTime += dt;
                        if (wrongWayTime >= wrongWayGraceSeconds)
                        {
                            wrongWayTime = 0f;
                            Record(ViolationType.WrongWay);
                        }
                        return;
                    }
                }
            }
            wrongWayTime = 0f;
        }

        private void Record(ViolationType type)
        {
            ViolationTracker resolved = ZonePlayer.ResolveTracker(tracker);
            if (resolved != null) resolved.Record(type);
        }

        private float CurrentSpeedMs()
        {
            if (vehicle != null) return Mathf.Abs(vehicle.SpeedMs);
            Vector3 v = CurrentVelocity();
            v.y = 0f;
            return v.magnitude;
        }

        private Vector3 CurrentVelocity()
        {
            if (rb != null) return rb.linearVelocity;
            if (vehicle != null)
                return vehicle.transform.forward * vehicle.ForwardSpeedMs;
            return Vector3.zero;
        }
    }
}
