using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Owns NPC car / pedestrian pools and population. Spawns traffic on lane
    /// nodes / sidewalk routes at a believable distance from the player
    /// (never on top of them), despawns far or finished agents back to the
    /// pools, and scales population with graphics quality. All lists are
    /// preallocated; spawn/despawn checks run on timers, not every frame.
    /// </summary>
    public class TrafficManager : MonoBehaviour
    {
        [Header("Builder-wired prefabs & routes")]
        public NpcCar npcCarPrefab;
        public Pedestrian pedestrianPrefab;
        [Tooltip("Optional pedestrian visual variants (Kenney Mini); " +
                 "pool round-robins them for variety.")]
        public List<Pedestrian> pedestrianVariants = new List<Pedestrian>();
        public List<LaneNode> spawnNodes = new List<LaneNode>();
        public List<Transform> sidewalkRoutes = new List<Transform>(); // parents; children = waypoints
        public Transform player;

        [Header("Population")]
        public int maxCars = 10;
        public int maxPeds = 14;
        public bool autoStart = true;
        public float spawnInterval = 1.2f;
        public float minSpawnDistance = 35f;
        public float maxSpawnDistance = 110f;
        public float despawnDistance = 135f;

        public int ActiveCarCount { get { return _activeCars.Count; } }
        public int ActivePedCount { get { return _activePeds.Count; } }
        public bool IsRunning { get { return _running; } }
        public int EffectiveMaxCars { get { return _effectiveMaxCars; } }
        public int EffectiveMaxPeds { get { return _effectiveMaxPeds; } }

        private ObjectPool<NpcCar> _carPool;
        private ObjectPool<Pedestrian> _pedPool;
        private readonly List<ObjectPool<Pedestrian>> _pedVariantPools =
            new List<ObjectPool<Pedestrian>>();
        private int _pedVariantCursor;
        private readonly List<NpcCar> _activeCars = new List<NpcCar>(16);
        private readonly List<Pedestrian> _activePeds = new List<Pedestrian>(24);
        private readonly List<List<Transform>> _routes = new List<List<Transform>>();
        private int _baseMaxCars;
        private int _baseMaxPeds;
        private int _effectiveMaxCars;
        private int _effectiveMaxPeds;
        private bool _running;
        private float _spawnTimer;
        private float _despawnTimer;

        private static readonly Color[] CarColors =
        {
            new Color(0.85f, 0.25f, 0.22f), // red
            new Color(0.16f, 0.42f, 0.85f), // blue
            new Color(0.92f, 0.92f, 0.94f), // white
            new Color(0.98f, 0.72f, 0.18f), // taxi yellow
            new Color(0.25f, 0.72f, 0.45f), // green
            new Color(0.45f, 0.47f, 0.52f), // grey
        };

        private void Awake()
        {
            _baseMaxCars = Mathf.Max(0, maxCars);
            _baseMaxPeds = Mathf.Max(0, maxPeds);
            _effectiveMaxCars = _baseMaxCars;
            _effectiveMaxPeds = _baseMaxPeds;

            if (npcCarPrefab != null)
                _carPool = new ObjectPool<NpcCar>(npcCarPrefab, transform, _baseMaxCars + 4);
            if (pedestrianPrefab != null)
                _pedPool = new ObjectPool<Pedestrian>(pedestrianPrefab, transform, _baseMaxPeds + 4);
            if (pedestrianVariants != null)
            {
                foreach (var variant in pedestrianVariants)
                {
                    if (variant == null || variant == pedestrianPrefab) continue;
                    _pedVariantPools.Add(new ObjectPool<Pedestrian>(
                        variant, transform, _baseMaxPeds + 4));
                }
            }

            BuildRoutes();
        }

        private void BuildRoutes()
        {
            _routes.Clear();
            if (sidewalkRoutes == null) return;
            for (int i = 0; i < sidewalkRoutes.Count; i++)
            {
                Transform parent = sidewalkRoutes[i];
                if (parent == null || parent.childCount < 2) continue;
                List<Transform> points = new List<Transform>(parent.childCount);
                for (int c = 0; c < parent.childCount; c++)
                    points.Add(parent.GetChild(c));
                _routes.Add(points);
            }
        }

        private void Start()
        {
            if (autoStart) StartTraffic();
        }

        public void StartTraffic()
        {
            _running = true;
            _spawnTimer = 0f;
        }

        public void StopTraffic()
        {
            _running = false;
            ClearAll();
        }

        /// <summary>Quality scaling: Low halves population, High adds headroom.</summary>
        public void ApplyQuality(int quality)
        {
            int q = Mathf.Clamp(quality, 0, 2);
            if (q == 0)
            {
                _effectiveMaxCars = Mathf.CeilToInt(_baseMaxCars * 0.5f);
                _effectiveMaxPeds = Mathf.CeilToInt(_baseMaxPeds * 0.5f);
            }
            else if (q == 1)
            {
                _effectiveMaxCars = _baseMaxCars;
                _effectiveMaxPeds = _baseMaxPeds;
            }
            else
            {
                _effectiveMaxCars = _baseMaxCars + 4;
                _effectiveMaxPeds = _baseMaxPeds + 6;
            }
            TrimExcess();
        }

        private void Update()
        {
            if (!_running) return;
            float dt = Time.deltaTime;

            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = spawnInterval;
                if (_activeCars.Count < _effectiveMaxCars) TrySpawnCar();
                if (_activePeds.Count < _effectiveMaxPeds) TrySpawnPedestrian();
            }

            _despawnTimer -= dt;
            if (_despawnTimer <= 0f)
            {
                _despawnTimer = 1f;
                DespawnFarAgents();
            }
        }

        private bool InSpawnBand(Vector3 position)
        {
            if (player == null) return true;
            Vector3 delta = position - player.position;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;
            return sqr >= minSpawnDistance * minSpawnDistance
                && sqr <= maxSpawnDistance * maxSpawnDistance;
        }

        private void TrySpawnCar()
        {
            if (_carPool == null || spawnNodes == null || spawnNodes.Count == 0) return;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                LaneNode node = spawnNodes[Random.Range(0, spawnNodes.Count)];
                if (node == null || !node.HasNext) continue;
                if (!InSpawnBand(node.Position)) continue;
                if (CarNear(node.Position, 9f)) continue;

                NpcCar car = _carPool.Get();
                if (car == null) return;
                car.SetPlayer(player);
                car.SetColor(CarColors[Random.Range(0, CarColors.Length)]);
                car.Activate(node);
                if (car.IsActive) _activeCars.Add(car);
                else _carPool.Release(car);
                return;
            }
        }

        private bool CarNear(Vector3 position, float radius)
        {
            float sqrRadius = radius * radius;
            for (int i = 0; i < _activeCars.Count; i++)
            {
                Vector3 delta = _activeCars[i].transform.position - position;
                delta.y = 0f;
                if (delta.sqrMagnitude < sqrRadius) return true;
            }
            return false;
        }

        private void TrySpawnPedestrian()
        {
            if (_pedPool == null || _routes.Count == 0) return;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                List<Transform> route = _routes[Random.Range(0, _routes.Count)];
                int start = Random.Range(0, route.Count);
                if (route[start] == null) continue;
                if (!InSpawnBand(route[start].position)) continue;

                Pedestrian ped = GetPedestrian();
                if (ped == null) return;
                ped.SetPlayer(player);
                ped.Activate(route, start);
                if (ped.IsActive) _activePeds.Add(ped);
                else ReleasePedestrian(ped);
                return;
            }
        }

        private Pedestrian GetPedestrian()
        {
            int poolCount = 1 + _pedVariantPools.Count;
            int pick = _pedVariantCursor++ % poolCount;
            if (pick == 0 || _pedVariantPools.Count == 0)
            {
                Pedestrian ped = _pedPool != null ? _pedPool.Get() : null;
                if (ped != null) ped.poolIndex = -1;
                return ped;
            }
            Pedestrian variant = _pedVariantPools[pick - 1].Get();
            if (variant != null) variant.poolIndex = pick - 1;
            return variant;
        }

        private void ReleasePedestrian(Pedestrian ped)
        {
            if (ped == null) return;
            if (ped.poolIndex >= 0 && ped.poolIndex < _pedVariantPools.Count)
                _pedVariantPools[ped.poolIndex].Release(ped);
            else if (_pedPool != null)
                _pedPool.Release(ped);
        }

        private void DespawnFarAgents()
        {
            float despawnSqr = despawnDistance * despawnDistance;
            for (int i = _activeCars.Count - 1; i >= 0; i--)
            {
                NpcCar car = _activeCars[i];
                if (car == null || !car.IsActive || IsFar(car.transform.position, despawnSqr))
                {
                    _activeCars.RemoveAt(i);
                    if (car != null && _carPool != null)
                    {
                        car.Deactivate();
                        _carPool.Release(car);
                    }
                }
            }
            for (int i = _activePeds.Count - 1; i >= 0; i--)
            {
                Pedestrian ped = _activePeds[i];
                if (ped == null || !ped.IsActive || IsFar(ped.transform.position, despawnSqr))
                {
                    _activePeds.RemoveAt(i);
                    if (ped != null)
                    {
                        ped.Deactivate();
                        ReleasePedestrian(ped);
                    }
                }
            }
        }

        private bool IsFar(Vector3 position, float despawnSqr)
        {
            if (player == null) return false;
            Vector3 delta = position - player.position;
            delta.y = 0f;
            return delta.sqrMagnitude > despawnSqr;
        }

        private void TrimExcess()
        {
            // Release farthest agents first when quality drops population.
            while (_activeCars.Count > _effectiveMaxCars && _activeCars.Count > 0)
            {
                int index = FarthestCarIndex();
                NpcCar car = _activeCars[index];
                _activeCars.RemoveAt(index);
                if (car != null && _carPool != null)
                {
                    car.Deactivate();
                    _carPool.Release(car);
                }
            }
            while (_activePeds.Count > _effectiveMaxPeds && _activePeds.Count > 0)
            {
                int index = _activePeds.Count - 1;
                Pedestrian ped = _activePeds[index];
                _activePeds.RemoveAt(index);
                if (ped != null)
                {
                    ped.Deactivate();
                    ReleasePedestrian(ped);
                }
            }
        }

        private int FarthestCarIndex()
        {
            if (player == null) return _activeCars.Count - 1;
            int best = 0;
            float bestSqr = -1f;
            for (int i = 0; i < _activeCars.Count; i++)
            {
                Vector3 delta = _activeCars[i].transform.position - player.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > bestSqr)
                {
                    bestSqr = delta.sqrMagnitude;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Returns every active agent to its pool.</summary>
        public void ClearAll()
        {
            for (int i = 0; i < _activeCars.Count; i++)
            {
                if (_activeCars[i] == null) continue;
                _activeCars[i].Deactivate();
                if (_carPool != null) _carPool.Release(_activeCars[i]);
            }
            _activeCars.Clear();
            for (int i = 0; i < _activePeds.Count; i++)
            {
                if (_activePeds[i] == null) continue;
                _activePeds[i].Deactivate();
                ReleasePedestrian(_activePeds[i]);
            }
            _activePeds.Clear();
        }
    }
}
