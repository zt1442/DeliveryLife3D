using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Lane-direction trigger covering a road segment. While the player is
    /// inside it continuously refreshes SpeedMonitor.currentLaneDirection.
    /// </summary>
    public class LaneZone : MonoBehaviour
    {
        public Vector3 direction = Vector3.forward;

        private Collider cachedCollider;
        private SpeedMonitor cachedMonitor;

        private void OnTriggerStay(Collider other)
        {
            if (!ZonePlayer.IsPlayer(other)) return;
            if (cachedCollider != other || cachedMonitor == null)
            {
                cachedCollider = other;
                cachedMonitor = other.GetComponentInParent<SpeedMonitor>();
            }
            if (cachedMonitor != null)
                cachedMonitor.SetLaneDirection(direction);
        }

        private void OnTriggerExit(Collider other)
        {
            if (cachedCollider == other)
            {
                cachedCollider = null;
                cachedMonitor = null;
            }
        }
    }
}
