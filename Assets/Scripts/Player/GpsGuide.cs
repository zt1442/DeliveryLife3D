using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Road-based GPS guidance. Routes are pathfound with A* over the
    /// authored LaneNode graph (208 nodes, right-hand traffic) from the
    /// player to the current order target — not a straight line through
    /// buildings. Rendering: glowing route ribbon (LineRenderer, pulsing
    /// via MaterialPropertyBlock, scrolling dashes when the material has
    /// a texture), pooled marching chevrons cloned from the authored
    /// GpsArrow, a destination beacon (light pillar + bouncing pin orb +
    /// pulsing ground ring from the DestinationMarker children), and the
    /// floating arrow now points at the next route waypoint.
    ///
    /// Data for HUD/minimap: DistanceMeters (remaining road distance),
    /// StraightDistanceMeters, RoutePoints, CopyRoutePointsXZ,
    /// RouteVersion (increments on recompute), NextWaypoint,
    /// HasRoadRoute / IsFallbackRoute, DeviationMeters, RerouteCount.
    /// Reroutes on deviation (&gt;14 m from the polyline), target change,
    /// or every few seconds while driving; pathfinding is throttled and
    /// all buffers are reused. If the graph is missing/unreachable the
    /// guide falls back to a straight densified line + arrow.
    /// </summary>
    public class GpsGuide : MonoBehaviour
    {
        [Header("Builder-wired references")]
        public Transform player;
        public OrderManager orders;
        public Transform arrow;
        public LineRenderer routeLine;
        public GameObject destinationMarker;

        [Header("Lane graph (empty = auto-discover once)")]
        public List<LaneNode> laneNodes = new List<LaneNode>();
        public bool autoDiscoverLaneNodes = true;

        [Header("Tuning")]
        public float arrowHeight = 3.2f;
        public float arrowBobAmplitude = 0.15f;
        public float routeHeight = 0.32f;   // clear of road markings / z-fight
        public float routePointSpacing = 6f;   // chevron / fallback spacing
        public int maxRoutePoints = 256;
        public float hideWithinMeters = 2f;
        public float updateInterval = 0.1f;    // 10 Hz refresh
        public float routeRefreshInterval = 2.5f;
        public float minRerouteInterval = 0.75f;
        public float deviationThresholdMeters = 14f;
        public int maxChevrons = 20;
        public float routeLineWidth = 0.8f; // bold ribbon, readable at speed
        public bool reducedMotion;

        [SerializeField] private SaveService save;

        public event Action RouteUpdated;
        public event Action Rerouted;

        public bool HasTarget { get { return _target != null; } }
        public Transform CurrentTarget { get { return _target; } }
        /// <summary>Remaining road distance to target (HUD readout).</summary>
        public float DistanceMeters { get; private set; }
        public float StraightDistanceMeters { get; private set; }
        public float RouteLengthMeters { get; private set; }
        public bool HasRoadRoute { get; private set; }
        public bool IsFallbackRoute { get; private set; }
        public float DeviationMeters { get; private set; }
        public int RerouteCount { get; private set; }
        public int RouteVersion { get; private set; }
        public int GraphNodeCount { get { return laneNodes != null ? laneNodes.Count : 0; } }
        public IReadOnlyList<Vector3> RoutePoints { get { return _routePoints; } }
        public Vector3 NextWaypoint { get; private set; }
        public bool HasNextWaypoint { get; private set; }

        private Transform _target;
        private Vector3 _targetPosition;
        private Vector3 _routeFrom;
        private Vector3 _routeTo;
        private float _timer;
        private float _routeAge = 999f;
        private float _sinceReroute = 999f;
        private bool _graphReady;
        private bool _visible;

        private readonly List<Vector3> _routePoints = new List<Vector3>(128);
        private readonly List<LaneNode> _pathNodes = new List<LaneNode>(128);

        // A* scratch (reused, no per-search allocation after warm-up).
        private readonly Dictionary<LaneNode, float> _gScore = new Dictionary<LaneNode, float>();
        private readonly Dictionary<LaneNode, float> _fScore = new Dictionary<LaneNode, float>();
        private readonly Dictionary<LaneNode, LaneNode> _cameFrom =
            new Dictionary<LaneNode, LaneNode>();
        private readonly HashSet<LaneNode> _closed = new HashSet<LaneNode>();
        private readonly List<LaneNode> _open = new List<LaneNode>(256);
        private readonly LaneNode[] _startCandidates = new LaneNode[8];
        private readonly LaneNode[] _goalCandidates = new LaneNode[8];
        private readonly float[] _candidateDist = new float[8];

        // Chevrons + beacon animation.
        private readonly List<Transform> _chevrons = new List<Transform>();
        private Transform _beam, _ring, _orb;
        private Vector3 _beamBaseScale, _ringBaseScale, _orbBasePos, _markerBaseScale;
        private bool _beaconCached;
        private MaterialPropertyBlock _lineBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        private void Awake()
        {
            // Migrate pre-polish serialized tuning.
            if (maxRoutePoints <= 32) maxRoutePoints = 256;
            if (Mathf.Approximately(routePointSpacing, 10f)) routePointSpacing = 6f;
            MigrateRibbonTuning();
            if (routeLine != null)
            {
                routeLine.useWorldSpace = true;
                routeLine.positionCount = 0;
                routeLine.startWidth = routeLineWidth;
                routeLine.endWidth = routeLineWidth;
                routeLine.numCapVertices = 4;
                routeLine.numCornerVertices = 4;
                routeLine.textureMode = LineTextureMode.Tile;
            }
            _lineBlock = new MaterialPropertyBlock();
            SetVisible(false);
        }

        // Scenes serialized before the ribbon widening carry width 0.55 /
        // height 0.18 (builder-authored line width was 0.4); lift them to
        // the readable minimum. Called from Awake and ComputeRoute (the
        // latter also covers edit-mode tools, where Awake never runs).
        private void MigrateRibbonTuning()
        {
            if (routeLineWidth < 0.8f) routeLineWidth = 0.8f;
            if (routeHeight < 0.32f) routeHeight = 0.32f;
        }

        /// <summary>Forces an immediate target/route refresh.</summary>
        public void RefreshNow()
        {
            _timer = 0f;
            _routeAge = routeRefreshInterval; // force repath
            Refresh();
        }

        /// <summary>Forces a repath from the player to the current target.</summary>
        public void ForceReroute()
        {
            if (player == null || _target == null) return;
            ComputeRoute(player.position, _targetPosition, true);
        }

        public void ClearRoute()
        {
            _routePoints.Clear();
            RouteLengthMeters = 0f;
            HasRoadRoute = false;
            IsFallbackRoute = false;
            HasNextWaypoint = false;
            if (routeLine != null) routeLine.positionCount = 0;
            SetChevronsVisible(false);
        }

        /// <summary>
        /// Copies route points as XZ pairs for minimap drawing.
        /// Returns the number written (clamped to buffer length).
        /// </summary>
        public int CopyRoutePointsXZ(Vector2[] buffer)
        {
            if (buffer == null) return 0;
            int count = Mathf.Min(buffer.Length, _routePoints.Count);
            for (int i = 0; i < count; i++)
                buffer[i] = new Vector2(_routePoints[i].x, _routePoints[i].z);
            return count;
        }

        /// <summary>Ensures the lane graph is populated. Returns node count.</summary>
        public int EnsureGraph()
        {
            if (_graphReady) return GraphNodeCount;
            if (laneNodes == null) laneNodes = new List<LaneNode>();
            laneNodes.RemoveAll(n => n == null);
            if (laneNodes.Count == 0 && autoDiscoverLaneNodes)
            {
                LaneNode[] found = FindObjectsByType<LaneNode>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < found.Length; i++) laneNodes.Add(found[i]);
            }
            _graphReady = true;
            return laneNodes.Count;
        }

        /// <summary>
        /// A* over the lane graph. Multi-source: the 8 nearest nodes to
        /// <paramref name="from"/> seed the search and the 8 nearest to
        /// <paramref name="to"/> are goals, so short access legs at both
        /// ends are priced in. Fills <paramref name="outPoints"/> with
        /// from -> road nodes -> to at route height. Returns false when
        /// no road route exists (caller falls back to a straight line).
        /// </summary>
        public bool TryFindRoute(Vector3 from, Vector3 to, List<Vector3> outPoints,
            out float lengthMeters)
        {
            lengthMeters = 0f;
            if (outPoints == null) return false;
            outPoints.Clear();
            EnsureGraph();
            if (laneNodes.Count == 0) return false;

            int startCount = NearestCandidates(from, _startCandidates);
            int goalCount = NearestCandidates(to, _goalCandidates);
            if (startCount == 0 || goalCount == 0) return false;

            _gScore.Clear(); _fScore.Clear(); _cameFrom.Clear();
            _closed.Clear(); _open.Clear();

            for (int i = 0; i < startCount; i++)
            {
                LaneNode node = _startCandidates[i];
                float g = HorizontalDistance(from, node.transform.position);
                float existing;
                if (_gScore.TryGetValue(node, out existing) && existing <= g) continue;
                _gScore[node] = g;
                _fScore[node] = g + HorizontalDistance(node.transform.position, to);
                _cameFrom[node] = null;
                if (!_open.Contains(node)) _open.Add(node);
            }

            LaneNode bestGoal = null;
            float bestTotal = float.MaxValue;
            int guard = 0;
            while (_open.Count > 0 && guard++ < 4096)
            {
                // Pop lowest f (208 nodes: linear scan is fine + alloc-free).
                int bestIndex = 0;
                float bestF = float.MaxValue;
                for (int i = 0; i < _open.Count; i++)
                {
                    float f;
                    if (!_fScore.TryGetValue(_open[i], out f)) f = float.MaxValue;
                    if (f < bestF) { bestF = f; bestIndex = i; }
                }
                if (bestF >= bestTotal) break; // cannot improve the goal
                LaneNode current = _open[bestIndex];
                _open.RemoveAt(bestIndex);
                if (!_closed.Add(current)) continue;

                float currentG = _gScore[current];
                if (IsGoalCandidate(current, goalCount))
                {
                    float total = currentG + HorizontalDistance(current.transform.position, to);
                    if (total < bestTotal) { bestTotal = total; bestGoal = current; }
                }

                if (current.next == null) continue;
                for (int i = 0; i < current.next.Count; i++)
                {
                    LaneNode next = current.next[i];
                    if (next == null || _closed.Contains(next)) continue;
                    float tentative = currentG + HorizontalDistance(
                        current.transform.position, next.transform.position);
                    float known;
                    if (_gScore.TryGetValue(next, out known) && tentative >= known) continue;
                    _gScore[next] = tentative;
                    _fScore[next] = tentative + HorizontalDistance(next.transform.position, to);
                    _cameFrom[next] = current;
                    if (!_open.Contains(next)) _open.Add(next);
                }
            }

            if (bestGoal == null) return false;

            _pathNodes.Clear();
            LaneNode cursor = bestGoal;
            int safety = 0;
            while (cursor != null && safety++ < 1024)
            {
                _pathNodes.Add(cursor);
                LaneNode parent;
                cursor = _cameFrom.TryGetValue(cursor, out parent) ? parent : null;
            }
            _pathNodes.Reverse();

            outPoints.Add(AtRouteHeight(from));
            for (int i = 0; i < _pathNodes.Count; i++)
            {
                Vector3 p = AtRouteHeight(_pathNodes[i].transform.position);
                if ((p - outPoints[outPoints.Count - 1]).sqrMagnitude > 0.25f)
                    outPoints.Add(p);
            }
            Vector3 end = AtRouteHeight(to);
            if ((end - outPoints[outPoints.Count - 1]).sqrMagnitude > 0.25f)
                outPoints.Add(end);
            else
                outPoints[outPoints.Count - 1] = end;

            lengthMeters = PolylineLength(outPoints);
            return outPoints.Count >= 2;
        }

        /// <summary>
        /// Computes + renders the route from/to (road route, else straight
        /// fallback). Used by Refresh and by editor tools/harness.
        /// </summary>
        public bool ComputeRoute(Vector3 from, Vector3 to, bool countAsReroute)
        {
            MigrateRibbonTuning();
            float length;
            bool road = TryFindRoute(from, to, _routePoints, out length);
            if (!road)
            {
                BuildStraightFallback(from, to);
                length = PolylineLength(_routePoints);
            }
            HasRoadRoute = road;
            IsFallbackRoute = !road;
            RouteLengthMeters = length;
            _routeFrom = from;
            _routeTo = to;
            _routeAge = 0f;
            _sinceReroute = 0f;
            RouteVersion++;
            RenderRouteLine();
            UpdateNextWaypoint(from);
            if (countAsReroute)
            {
                RerouteCount++;
                if (Rerouted != null) Rerouted();
            }
            if (RouteUpdated != null) RouteUpdated();
            return road;
        }

        private void BuildStraightFallback(Vector3 from, Vector3 to)
        {
            _routePoints.Clear();
            float distance = HorizontalDistance(from, to);
            int points = Mathf.Clamp(
                Mathf.CeilToInt(distance / Mathf.Max(1f, routePointSpacing)) + 1,
                2, Mathf.Max(2, maxRoutePoints));
            for (int i = 0; i < points; i++)
            {
                float t = points > 1 ? (float)i / (points - 1) : 0f;
                _routePoints.Add(AtRouteHeight(Vector3.Lerp(from, to, t)));
            }
        }

        private void RenderRouteLine()
        {
            if (routeLine == null) return;
            // Enforce ribbon width/corners here too: edit-mode captures
            // never ran Awake, so the builder-authored 0.4m width would
            // otherwise survive. Rounded corners keep the ribbon from
            // cutting/sharpening at junctions; chevrons are unchanged
            // (they ride at routeHeight + 0.06).
            routeLine.startWidth = routeLineWidth;
            routeLine.endWidth = routeLineWidth;
            routeLine.numCornerVertices = 8;
            routeLine.numCapVertices = 4;
            int count = Mathf.Min(_routePoints.Count, Mathf.Max(2, maxRoutePoints));
            routeLine.positionCount = count;
            for (int i = 0; i < count; i++) routeLine.SetPosition(i, _routePoints[i]);
        }

        private int NearestCandidates(Vector3 point, LaneNode[] buffer)
        {
            int filled = 0;
            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] = null;
                _candidateDist[i] = float.MaxValue;
            }
            for (int i = 0; i < laneNodes.Count; i++)
            {
                LaneNode node = laneNodes[i];
                if (node == null) continue;
                float d = HorizontalDistance(point, node.transform.position);
                // Insertion into the small sorted candidate buffer.
                int slot = -1;
                for (int s = 0; s < buffer.Length; s++)
                    if (d < _candidateDist[s]) { slot = s; break; }
                if (slot < 0) continue;
                for (int s = buffer.Length - 1; s > slot; s--)
                {
                    buffer[s] = buffer[s - 1];
                    _candidateDist[s] = _candidateDist[s - 1];
                }
                buffer[slot] = node;
                _candidateDist[slot] = d;
                if (filled < buffer.Length) filled++;
            }
            int count = 0;
            while (count < buffer.Length && buffer[count] != null) count++;
            return count;
        }

        private bool IsGoalCandidate(LaneNode node, int goalCount)
        {
            for (int i = 0; i < goalCount; i++)
                if (_goalCandidates[i] == node) return true;
            return false;
        }

        private Vector3 AtRouteHeight(Vector3 p)
        {
            return new Vector3(p.x, routeHeight, p.z);
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float PolylineLength(List<Vector3> points)
        {
            float total = 0f;
            for (int i = 1; i < points.Count; i++)
                total += HorizontalDistance(points[i - 1], points[i]);
            return total;
        }

        /// <summary>Distance from point to route polyline + remaining length.</summary>
        private void MeasureProgress(Vector3 point, out float deviation, out float remaining)
        {
            deviation = float.MaxValue;
            remaining = RouteLengthMeters;
            if (_routePoints.Count < 2)
            {
                deviation = 0f;
                return;
            }
            float alongBefore = 0f;
            float bestAlong = 0f;
            for (int i = 1; i < _routePoints.Count; i++)
            {
                Vector3 a = _routePoints[i - 1];
                Vector3 b = _routePoints[i];
                float segLen = HorizontalDistance(a, b);
                Vector3 ab = b - a; ab.y = 0f;
                Vector3 ap = point - a; ap.y = 0f;
                float t = segLen > 0.001f
                    ? Mathf.Clamp01(Vector3.Dot(ap, ab) / (segLen * segLen))
                    : 0f;
                Vector3 closest = a + ab * t;
                float d = HorizontalDistance(point, closest);
                if (d < deviation)
                {
                    deviation = d;
                    bestAlong = alongBefore + segLen * t;
                }
                alongBefore += segLen;
            }
            remaining = Mathf.Max(0f, RouteLengthMeters - bestAlong);
        }

        private void UpdateNextWaypoint(Vector3 from)
        {
            HasNextWaypoint = false;
            for (int i = 0; i < _routePoints.Count; i++)
            {
                if (HorizontalDistance(from, _routePoints[i]) > 4f)
                {
                    NextWaypoint = _routePoints[i];
                    HasNextWaypoint = true;
                    return;
                }
            }
            if (_routePoints.Count > 0)
            {
                NextWaypoint = _routePoints[_routePoints.Count - 1];
                HasNextWaypoint = true;
            }
        }

        private bool IsReducedMotion()
        {
            if (reducedMotion) return true;
            SaveService svc = save != null ? save : SaveService.Instance;
            return svc != null && svc.Data != null && svc.Data.reducedMotion;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _timer -= dt;
            _routeAge += dt;
            _sinceReroute += dt;
            if (_timer <= 0f)
            {
                _timer = updateInterval;
                Refresh();
            }
            if (_target == null || player == null || !_visible) return;

            bool reduced = IsReducedMotion();

            // Arrow above player, pointing at the next road waypoint.
            if (arrow != null && arrow.gameObject.activeSelf)
            {
                float bob = reduced ? 0f : Mathf.Sin(Time.time * 3f) * arrowBobAmplitude;
                arrow.position = player.position + new Vector3(0f, arrowHeight + bob, 0f);
                Vector3 aim = HasNextWaypoint ? NextWaypoint : _targetPosition;
                Vector3 toAim = aim - player.position;
                toAim.y = 0f;
                if (toAim.sqrMagnitude > 0.01f)
                {
                    arrow.rotation = Quaternion.Slerp(arrow.rotation,
                        Quaternion.LookRotation(toAim.normalized, Vector3.up),
                        1f - Mathf.Exp(-10f * dt));
                }
            }

            AnimateRouteLine(reduced);
            AnimateChevrons(reduced);
            AnimateBeacon(reduced);
        }

        private void AnimateRouteLine(bool reduced)
        {
            if (routeLine == null || !routeLine.gameObject.activeSelf) return;
            if (_lineBlock == null) _lineBlock = new MaterialPropertyBlock();
            float pulse = reduced ? 0.85f : 0.78f + 0.22f * Mathf.Sin(Time.time * 5f);
            Color glow = new Color(1f * pulse, 0.78f * pulse, 0.18f * pulse, 1f);
            _lineBlock.SetColor(BaseColorId, glow);
            _lineBlock.SetColor(ColorId, glow);
            // Scrolling dashes when the authored material carries a texture.
            float scroll = reduced ? 0f : -Time.time * 0.9f;
            _lineBlock.SetVector(BaseMapStId, new Vector4(1f, 1f, scroll, 0f));
            routeLine.SetPropertyBlock(_lineBlock);
        }

        private void EnsureChevrons()
        {
            if (_chevrons.Count > 0 || arrow == null) return;
            for (int i = 0; i < Mathf.Max(0, maxChevrons); i++)
            {
                GameObject clone = Instantiate(arrow.gameObject, transform);
                clone.name = "GpsChevron" + i;
                clone.SetActive(false);
                _chevrons.Add(clone.transform);
            }
        }

        private void SetChevronsVisible(bool visible)
        {
            for (int i = 0; i < _chevrons.Count; i++)
                if (_chevrons[i] != null && _chevrons[i].gameObject.activeSelf != visible)
                    _chevrons[i].gameObject.SetActive(visible);
        }

        /// <summary>Marching chevrons along the route polyline (pooled).</summary>
        private void AnimateChevrons(bool reduced)
        {
            if (_routePoints.Count < 2 || player == null) { SetChevronsVisible(false); return; }
            EnsureChevrons();
            if (_chevrons.Count == 0) return;

            float spacing = Mathf.Max(3f, routePointSpacing);
            float march = reduced ? 0f : (Time.time * 2.2f) % spacing;
            int used = 0;
            float distanceAlong = 0f;
            float nextAt = spacing * 0.5f + march;

            for (int i = 1; i < _routePoints.Count && used < _chevrons.Count; i++)
            {
                Vector3 a = _routePoints[i - 1];
                Vector3 b = _routePoints[i];
                float segLen = HorizontalDistance(a, b);
                while (nextAt <= distanceAlong + segLen && used < _chevrons.Count)
                {
                    float t = segLen > 0.001f ? (nextAt - distanceAlong) / segLen : 0f;
                    Vector3 pos = Vector3.Lerp(a, b, t);
                    pos.y = routeHeight + 0.06f;
                    // Only show chevrons in the player's vicinity (readability).
                    if (HorizontalDistance(player.position, pos) < 70f)
                    {
                        Transform chevron = _chevrons[used++];
                        Vector3 dir = b - a; dir.y = 0f;
                        chevron.position = pos;
                        if (dir.sqrMagnitude > 0.001f)
                            chevron.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        float s = reduced ? 1.35f : 1.35f + 0.18f * Mathf.Sin(Time.time * 5f - nextAt);
                        chevron.localScale = new Vector3(s, s, s);
                        if (!chevron.gameObject.activeSelf) chevron.gameObject.SetActive(true);
                    }
                    nextAt += spacing;
                }
                distanceAlong += segLen;
            }
            for (int i = used; i < _chevrons.Count; i++)
                if (_chevrons[i].gameObject.activeSelf) _chevrons[i].gameObject.SetActive(false);
        }

        private void CacheBeacon()
        {
            if (_beaconCached || destinationMarker == null) return;
            Transform root = destinationMarker.transform;
            _beam = root.Find("Beam");
            _ring = root.Find("Ring");
            _orb = root.Find("Orb");
            _markerBaseScale = root.localScale;
            if (_beam != null) _beamBaseScale = _beam.localScale;
            if (_ring != null) _ringBaseScale = _ring.localScale;
            if (_orb != null) _orbBasePos = _orb.localPosition;
            _beaconCached = true;
        }

        /// <summary>Light pillar pulse + bouncing pin + expanding ring.</summary>
        private void AnimateBeacon(bool reduced)
        {
            if (destinationMarker == null || !destinationMarker.activeSelf) return;
            CacheBeacon();
            float t = Time.time;
            if (_orb != null)
            {
                float bounce = reduced ? 0f : Mathf.Abs(Mathf.Sin(t * 3.2f)) * 0.55f;
                _orb.localPosition = _orbBasePos + Vector3.up * bounce;
            }
            if (_ring != null)
            {
                float pulse = reduced ? 1f : 1f + Mathf.Sin(t * 4f) * 0.16f;
                _ring.localScale = new Vector3(
                    _ringBaseScale.x * pulse, _ringBaseScale.y, _ringBaseScale.z * pulse);
            }
            if (_beam != null)
            {
                float pulse = reduced ? 1f : 1f + Mathf.Sin(t * 2.4f) * 0.08f;
                _beam.localScale = new Vector3(
                    _beamBaseScale.x * pulse, _beamBaseScale.y, _beamBaseScale.z * pulse);
            }
            if (_beam == null && _ring == null && _orb == null)
            {
                float pulse = reduced ? 1f : 1f + Mathf.Sin(t * 4f) * 0.12f;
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
                StraightDistanceMeters = 0f;
                DeviationMeters = 0f;
                ClearRoute();
                SetVisible(false);
                return;
            }

            _targetPosition = _target.position;
            StraightDistanceMeters = HorizontalDistance(player.position, _targetPosition);

            if (StraightDistanceMeters < hideWithinMeters)
            {
                DistanceMeters = StraightDistanceMeters;
                SetVisible(false);
                return;
            }
            SetVisible(true);

            float deviation, remaining;
            MeasureProgress(player.position, out deviation, out remaining);
            DeviationMeters = _routePoints.Count >= 2 ? deviation : 0f;

            bool targetMoved = HorizontalDistance(_routeTo, _targetPosition) > 2f;
            bool deviated = _routePoints.Count >= 2
                && deviation > deviationThresholdMeters
                && _sinceReroute >= minRerouteInterval;
            bool stale = _routeAge >= routeRefreshInterval
                && _sinceReroute >= minRerouteInterval;
            if (_routePoints.Count < 2 || targetMoved || deviated || stale)
            {
                ComputeRoute(player.position, _targetPosition, deviated);
                remaining = RouteLengthMeters;
            }

            DistanceMeters = remaining;
            UpdateNextWaypoint(player.position);

            if (destinationMarker != null)
            {
                CacheBeacon();
                destinationMarker.transform.position =
                    new Vector3(_targetPosition.x, 0f, _targetPosition.z);
            }
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;
            if (arrow != null && arrow.gameObject.activeSelf != visible)
                arrow.gameObject.SetActive(visible);
            if (routeLine != null && routeLine.gameObject.activeSelf != visible)
                routeLine.gameObject.SetActive(visible);
            if (destinationMarker != null && destinationMarker.activeSelf != visible)
                destinationMarker.SetActive(visible);
            if (!visible) SetChevronsVisible(false);
        }
    }
}
