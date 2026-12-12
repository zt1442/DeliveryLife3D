using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// One waypoint in the NPC lane graph (right-hand traffic loops authored
    /// by the SceneBuilder). NPC cars drive node to node, choosing a random
    /// successor at branches. Stop-line nodes reference their signal and
    /// approach so cars can obey red/amber.
    /// </summary>
    public class LaneNode : MonoBehaviour
    {
        [Header("Builder-wired graph")]
        public List<LaneNode> next = new List<LaneNode>();
        public bool isStopLine;
        public new TrafficLightController light; // 'new': name mandated by CONTRACTS.md
        public int approachIndex; // 0 = NS, 1 = EW
        public float speedLimit = 8f;

        public Vector3 Position { get { return transform.position; } }
        public bool HasNext { get { return next != null && next.Count > 0; } }

        /// <summary>Random successor, or null at a dead end.</summary>
        public LaneNode ChooseNext()
        {
            if (!HasNext) return null;
            if (next.Count == 1) return next[0];
            return next[Random.Range(0, next.Count)];
        }

        /// <summary>Strict red at this stop line (false for non-stop nodes).</summary>
        public bool IsRed()
        {
            return isStopLine && light != null && light.IsRedForApproach(approachIndex);
        }

        /// <summary>Whether an NPC may pass this node right now. Non-stop nodes
        /// and unwired signals always allow passage; amber means stop.</summary>
        public bool CanProceed()
        {
            if (!isStopLine || light == null) return true;
            return light.CanProceed(approachIndex);
        }

        public bool IsAmber()
        {
            return isStopLine && light != null && light.IsAmberForApproach(approachIndex);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = isStopLine ? Color.red : new Color(0.2f, 0.7f, 1f);
            Gizmos.DrawSphere(transform.position + Vector3.up * 0.3f, 0.28f);
            if (next == null) return;
            Gizmos.color = new Color(0.2f, 0.7f, 1f, 0.7f);
            for (int i = 0; i < next.Count; i++)
            {
                if (next[i] == null) continue;
                Vector3 from = transform.position + Vector3.up * 0.3f;
                Vector3 to = next[i].transform.position + Vector3.up * 0.3f;
                Gizmos.DrawLine(from, to);
                Vector3 dir = (to - from).normalized;
                Gizmos.DrawSphere(to - dir * 0.8f, 0.16f);
            }
        }
#endif
    }
}
