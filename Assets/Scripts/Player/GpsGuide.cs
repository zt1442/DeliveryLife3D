using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// GPS guidance: a 3D arrow floating above the player pointing at the
    /// current order target, a ground-projected route line (straight guide
    /// with points every ~10 m), and a pulsing destination marker beam.
    /// Target/route/marker refresh at 10 Hz; the arrow follows smoothly every
    /// frame. All buffers are preallocated — no per-frame allocations.
    /// The arrow model is assumed to point along +Z.
    /// </summary>
    public class GpsGuide : MonoBehaviour
    {
        [Header("Builder-wired references")]
        public Transform player;
        public OrderManager orders;
        public Transform arrow;
        public LineRenderer routeLine;
        public GameObject destinationMarker;

        [Header("Tuning")]
        public float arrowHeight = 3.2f;
        public float arrowBobAmplitude = 0.15f;
        public float routeHeight = 0.15f;
        public float routePointSpacing = 10f;
        public int maxRoutePoints = 32;
        public float hideWithinMeters = 2f;
        public float updateInterval = 0.1f; // 10 Hz

        public bool HasTarget { get { return _target != null; } }
        public float DistanceMeters { get; private set; }
        public Transform CurrentTarget { get { return _target; } }

        private Transform _target;
        private Vector3 _targetPosition;
        private float _timer;
        private Vector3 _markerBaseScale = Vector3.one;
        private bool _markerScaleCached;

        private void Awake()
        {
            if (routeLine != null)
            {
                routeLine.useWorldSpace = true;
                routeLine.positionCount = 0;
            }
            SetVisible(false);
        }

        /// <summary>Forces an immediate target/route refresh.</summary>
        public void RefreshNow()
        {
            _timer = 0f;
            Refresh();
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _timer = updateInterval;
                Refresh();
            }

            if (_target == null || player == null) return;

            // Arrow follows the player smoothly and points at the target.
            if (arrow != null && arrow.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(Time.time * 3f) * arrowBobAmplitude;
                arrow.position = player.position + new Vector3(0f, arrowHeight + bob, 0f);
                Vector3 toTarget = _targetPosition - player.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    Quaternion desired = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                    arrow.rotation = Quaternion.Slerp(
                        arrow.rotation, desired, 1f - Mathf.Exp(-10f * Time.deltaTime));
                }
            }

            // Destination marker pulse.
            if (destinationMarker != null && destinationMarker.activeSelf && _markerScaleCached)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.12f;
                destinationMarker.transform.localScale = new Vector3(
                    _markerBaseScale.x * pulse, _markerBaseScale.y, _markerBaseScale.z * pulse);
            }
        }

        private void Refresh()
        {
            _target = orders != null ? orders.CurrentTarget : null;
            if (_target == null || player == null)
            {
                DistanceMeters = 0f;
                SetVisible(false);
                return;
            }

            _targetPosition = _target.position;
            Vector3 from = player.position;
            Vector3 delta = _targetPosition - from;
            delta.y = 0f;
            DistanceMeters = delta.magnitude;

            if (DistanceMeters < hideWithinMeters)
            {
                SetVisible(false);
                return;
            }

            SetVisible(true);
            UpdateRoute(from, _targetPosition, DistanceMeters);

            if (destinationMarker != null)
            {
                if (!_markerScaleCached)
                {
                    _markerBaseScale = destinationMarker.transform.localScale;
                    _markerScaleCached = true;
                }
                destinationMarker.transform.position =
                    new Vector3(_targetPosition.x, 0f, _targetPosition.z);
            }
        }

        private void UpdateRoute(Vector3 from, Vector3 to, float distance)
        {
            if (routeLine == null) return;
            int points = Mathf.Clamp(
                Mathf.CeilToInt(distance / Mathf.Max(1f, routePointSpacing)) + 1,
                2, Mathf.Max(2, maxRoutePoints));
            routeLine.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float t = points > 1 ? (float)i / (points - 1) : 0f;
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y = routeHeight;
                routeLine.SetPosition(i, p);
            }
        }

        private void SetVisible(bool visible)
        {
            if (arrow != null && arrow.gameObject.activeSelf != visible)
                arrow.gameObject.SetActive(visible);
            if (routeLine != null)
            {
                if (routeLine.gameObject.activeSelf != visible)
                    routeLine.gameObject.SetActive(visible);
                if (!visible) routeLine.positionCount = 0;
            }
            if (destinationMarker != null && destinationMarker.activeSelf != visible)
                destinationMarker.SetActive(visible);
        }
    }
}
