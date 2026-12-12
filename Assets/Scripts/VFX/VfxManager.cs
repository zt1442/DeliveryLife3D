using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Pooled, capped particle effects (polished vertical slice).
    /// Builder-authored prefabs: confetti, coins, warning, dust, sparkle,
    /// pickupRing. Named effects compose/tint those pools:
    ///   pickup      ring burst + sparkle          (PlayPickup)
    ///   delivery    confetti + stars              (PlayDelivery)
    ///   coins       coin burst + CoinFlyRequested event for the HUD
    ///               counter animation             (PlayCoinFly)
    ///   violation   red flash ring + warning + ViolationIconPopRequested
    ///   speedDust / speedLines  wheel dust while driving fast
    ///   beaconPulse gold ring at the destination  (PlayBeaconPulse)
    ///   levelUp     golden glow + confetti        (PlayLevelUp)
    ///   buttonSparkle / UiSparkleRequested for UI buttons
    /// Particle caps: maxActiveEffects concurrent systems and
    /// maxParticlesPerEffect per burst (manual Emit for burst prefabs so
    /// counts are exact). Reduced motion: no confetti, half counts, no
    /// speed lines. No allocations after pool warm-up.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        public static VfxManager Instance { get; private set; }

        [Header("Builder-wired effect prefabs")]
        public ParticleSystem confetti;
        public ParticleSystem coins;
        public ParticleSystem warning;
        public ParticleSystem dust;
        public ParticleSystem sparkle;
        public ParticleSystem pickupRing;

        [Header("Tuning")]
        public Transform poolParent;
        public int prewarmPerEffect = 2;
        public bool reducedMotion;
        public SaveService save;

        [Header("Caps / driving effects")]
        public int maxActiveEffects = 24;
        public int maxParticlesPerEffect = 120;
        public float wheelDustMinSpeedMs = 4f;
        public float speedLineMinSpeedMs = 9f;
        public float wheelEffectInterval = 0.22f;

        [SerializeField] private VehicleController vehicle;

        /// <summary>HUD hook: animate <paramref name="count"/> coins from a
        /// world position to the cash counter.</summary>
        public event Action<Vector3, int> CoinFlyRequested;
        /// <summary>HUD hook: pop the violation icon (type, fine).</summary>
        public event Action<ViolationType, int> ViolationIconPopRequested;
        /// <summary>UI hook: sparkle at a screen position (button feedback).</summary>
        public event Action<Vector2> UiSparkleRequested;

        public int ActiveEffectCount { get { return _active.Count; } }
        public bool IsReducedMotionActive { get { return IsReducedMotion(); } }

        private class ActiveFx
        {
            public string Name;
            public ParticleSystem System;
            public float Remaining;
        }

        private readonly Dictionary<string, ObjectPool<ParticleSystem>> _pools =
            new Dictionary<string, ObjectPool<ParticleSystem>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Color> _prefabColors =
            new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _prefabBursts =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ActiveFx> _active = new List<ActiveFx>(24);
        private readonly Stack<ActiveFx> _entryPool = new Stack<ActiveFx>();
        private float _wheelTimer;
        private int _lastKnownLevel = -1;
        private bool _subscribed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (poolParent == null) poolParent = transform;
            Prewarm("confetti", confetti);
            Prewarm("coins", coins);
            Prewarm("warning", warning);
            Prewarm("dust", dust);
            Prewarm("sparkle", sparkle);
            Prewarm("pickupRing", pickupRing);
            Subscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (Instance == this) Instance = null;
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OrderCompleted += OnOrderCompleted;
            GameEvents.ViolationRecorded += OnViolationRecorded;
            GameEvents.XpChanged += OnXpChanged;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OrderCompleted -= OnOrderCompleted;
            GameEvents.ViolationRecorded -= OnViolationRecorded;
            GameEvents.XpChanged -= OnXpChanged;
        }

        // Event-only reactions (particles for these are already triggered
        // by GameBootstrap, so nothing double-plays).
        private void OnOrderCompleted(Order order)
        {
            int payout = 0;
            OrderManager orders = OrderManager.Instance;
            if (orders != null && orders.LastSettlement != null)
                payout = orders.LastSettlement.netPayout;
            Vector3 pos = PlayerPosition() + Vector3.up * 1.2f;
            if (CoinFlyRequested != null)
                CoinFlyRequested(pos, Mathf.Clamp(payout / 10, 4, 18));
        }

        private void OnViolationRecorded(ViolationRecord record)
        {
            if (record != null && ViolationIconPopRequested != null)
                ViolationIconPopRequested(record.type, record.fine);
        }

        private void OnXpChanged(int xp, int level)
        {
            if (_lastKnownLevel > 0 && level > _lastKnownLevel)
                PlayLevelUp(PlayerPosition() + Vector3.up * 1f);
            _lastKnownLevel = level;
        }

        private Vector3 PlayerPosition()
        {
            VehicleController v = ResolveVehicle();
            return v != null ? v.transform.position : transform.position;
        }

        private VehicleController ResolveVehicle()
        {
            if (vehicle == null) vehicle = FindFirstObjectByType<VehicleController>();
            return vehicle;
        }

        private void Prewarm(string name, ParticleSystem prefab)
        {
            if (prefab == null) return;
            _pools[name] = new ObjectPool<ParticleSystem>(
                prefab, poolParent, Mathf.Max(0, prewarmPerEffect));
            CachePrefabData(name, prefab);
        }

        private void CachePrefabData(string name, ParticleSystem prefab)
        {
            ParticleSystem.MainModule main = prefab.main;
            _prefabColors[name] = main.startColor.color;
            int burst = 24;
            ParticleSystem.EmissionModule emission = prefab.emission;
            if (emission.burstCount > 0)
                burst = Mathf.Max(1, (int)emission.GetBurst(0).count.constantMax);
            _prefabBursts[name] = burst;
        }

        private ParticleSystem PrefabFor(string key)
        {
            if (Eq(key, "confetti")) return confetti;
            if (Eq(key, "coins")) return coins;
            if (Eq(key, "warning")) return warning;
            if (Eq(key, "dust")) return dust;
            if (Eq(key, "sparkle")) return sparkle;
            if (Eq(key, "pickupRing")) return pickupRing;
            return null;
        }

        private static bool Eq(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private bool IsReducedMotion()
        {
            if (reducedMotion) return true;
            SaveService svc = save != null ? save : SaveService.Instance;
            return svc != null && svc.Data != null && svc.Data.reducedMotion;
        }

        /// <summary>Canonical pool key for an effect name/alias, or null.</summary>
        public static string CanonicalKey(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (Eq(name, "confetti") || Eq(name, "success") || Eq(name, "delivery")) return "confetti";
            if (Eq(name, "coins") || Eq(name, "cash") || Eq(name, "coinFly")) return "coins";
            if (Eq(name, "warning") || Eq(name, "violation")) return "warning";
            if (Eq(name, "dust") || Eq(name, "speedDust") || Eq(name, "wheelDust")) return "dust";
            if (Eq(name, "sparkle") || Eq(name, "levelup") || Eq(name, "stars")
                || Eq(name, "buttonSparkle") || Eq(name, "speedLines")) return "sparkle";
            if (Eq(name, "pickupRing") || Eq(name, "pickup") || Eq(name, "ring")
                || Eq(name, "beaconPulse") || Eq(name, "violationRing")) return "pickupRing";
            return null;
        }

        public bool HasEffect(string name)
        {
            string key = CanonicalKey(name);
            return key != null && PrefabFor(key) != null;
        }

        // ------------------------------------------------------- composites
        public void PlayPickup(Vector3 position)
        {
            Play("pickupRing", position, Quaternion.identity, 1.15f, Palette.Success, true);
            Play("sparkle", position + Vector3.up * 0.8f, Quaternion.identity, 0.8f,
                Palette.Gold, true);
        }

        public void PlayDelivery(Vector3 position)
        {
            Play("confetti", position + Vector3.up * 1.4f);
            Play("sparkle", position + Vector3.up * 1.8f, Quaternion.identity, 1.2f,
                Palette.Gold, true); // stars
            PlayCoinFly(position + Vector3.up * 1f, 12);
        }

        public void PlayCoinFly(Vector3 position, int coinCount)
        {
            Play("coins", position);
            if (CoinFlyRequested != null)
                CoinFlyRequested(position, IsReducedMotion()
                    ? Mathf.Min(coinCount, 4) : Mathf.Clamp(coinCount, 1, 24));
        }

        public void PlayViolation(Vector3 position, ViolationType type, int fine)
        {
            // Red flash ring on the ground + warning burst above the courier.
            Play("pickupRing", position, Quaternion.identity, 1.3f, Palette.Warning, true);
            Play("warning", position + Vector3.up * 2f);
            if (ViolationIconPopRequested != null)
                ViolationIconPopRequested(type, fine);
        }

        public void PlayBeaconPulse(Vector3 position)
        {
            Play("pickupRing", position + Vector3.up * 0.15f, Quaternion.identity,
                1.5f, Palette.Gold, true);
        }

        public void PlayLevelUp(Vector3 position)
        {
            Play("sparkle", position, Quaternion.identity, 1.8f, Palette.Gold, true);
            Play("pickupRing", position - Vector3.up * 0.8f, Quaternion.identity,
                1.6f, Palette.Gold, true);
            if (!IsReducedMotion()) Play("confetti", position + Vector3.up * 0.6f);
        }

        /// <summary>World-space button/showroom sparkle.</summary>
        public void PlayButtonSparkle(Vector3 worldPosition)
        {
            Play("sparkle", worldPosition, Quaternion.identity, 0.55f, Palette.Gold, true);
        }

        /// <summary>Screen-space UI sparkle request (HUD/UI renders it).</summary>
        public void PlayUiSparkle(Vector2 screenPosition)
        {
            if (UiSparkleRequested != null) UiSparkleRequested(screenPosition);
        }

        // ------------------------------------------------------------ core
        public void Play(string name, Vector3 position)
        {
            Play(name, position, Quaternion.identity, 1f, Color.white, false);
        }

        public void Play(string name, Vector3 position, Quaternion rotation)
        {
            Play(name, position, rotation, 1f, Color.white, false);
        }

        public void Play(string name, Vector3 position, Quaternion rotation,
            float scale, Color tint, bool useTint)
        {
            string key = CanonicalKey(name);
            if (key == null) return;
            bool reduced = IsReducedMotion();
            if (reduced && key == "confetti") return;
            if (_active.Count >= Mathf.Max(1, maxActiveEffects)) return; // cap

            ParticleSystem prefab = PrefabFor(key);
            if (prefab == null) return;

            ObjectPool<ParticleSystem> pool;
            if (!_pools.TryGetValue(key, out pool))
            {
                pool = new ObjectPool<ParticleSystem>(prefab, poolParent, 1);
                _pools[key] = pool;
                CachePrefabData(key, prefab);
            }

            ParticleSystem system = pool.Get();
            if (system == null) return;
            system.transform.SetPositionAndRotation(position, rotation);
            float s = Mathf.Clamp(scale, 0.2f, 3f);
            system.transform.localScale = new Vector3(s, s, s);
            system.gameObject.SetActive(true);

            ParticleSystem.MainModule main = system.main;
            main.maxParticles = Mathf.Max(8, maxParticlesPerEffect);
            Color original;
            if (!_prefabColors.TryGetValue(key, out original)) original = Color.white;
            main.startColor = useTint ? tint : original;

            system.Clear(true);
            ParticleSystem.EmissionModule emission = system.emission;
            bool burstOnly = !main.loop && emission.rateOverTime.constantMax <= 0.01f
                && emission.burstCount > 0;
            if (burstOnly)
            {
                int count;
                if (!_prefabBursts.TryGetValue(key, out count)) count = 24;
                count = Mathf.Min(count, maxParticlesPerEffect);
                if (reduced) count = Mathf.Max(4, count / 2);
                // Play with emission off (so the authored burst does not
                // also fire), then Emit the exact capped count. Emission
                // stays off on this pooled instance; the next Play of a
                // burst effect takes this same path.
                emission.enabled = false;
                system.Play(true);
                system.Emit(count);
            }
            else
            {
                emission.enabled = true;
                system.Play(true);
            }

            ActiveFx entry = _entryPool.Count > 0 ? _entryPool.Pop() : new ActiveFx();
            entry.Name = key;
            entry.System = system;
            entry.Remaining = LifetimeOf(system);
            _active.Add(entry);
        }

        private static float LifetimeOf(ParticleSystem system)
        {
            ParticleSystem.MainModule main = system.main;
            float lifetime = main.startLifetime.constantMax;
            float duration = main.loop ? 1.5f : main.duration;
            return Mathf.Max(0.25f, duration + lifetime + 0.1f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdateWheelEffects(dt);
            if (_active.Count == 0) return;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveFx entry = _active[i];
                entry.Remaining -= dt;
                bool finished = entry.Remaining <= 0f
                    || entry.System == null
                    || !entry.System.IsAlive(true);
                if (!finished) continue;
                _active.RemoveAt(i);
                ReleaseEntry(entry);
            }
        }

        /// <summary>Wheel dust at speed; sparkle speed-lines when fast.</summary>
        private void UpdateWheelEffects(float dt)
        {
            _wheelTimer -= dt;
            if (_wheelTimer > 0f) return;
            _wheelTimer = Mathf.Max(0.05f, wheelEffectInterval);
            VehicleController v = ResolveVehicle();
            if (v == null || !v.HasVehicle || v.IsDrone) return;
            float speed = v.SpeedMs;
            if (speed < wheelDustMinSpeedMs) return;

            Vector3 back = -v.transform.forward;
            Vector3 ground = v.transform.position + back * 0.9f + Vector3.up * 0.15f;
            Play("dust", ground, Quaternion.LookRotation(back, Vector3.up),
                0.7f, Color.white, false);
            if (!IsReducedMotion() && speed >= speedLineMinSpeedMs)
            {
                Vector3 side = v.transform.right;
                Play("sparkle", v.transform.position + side * 0.8f + Vector3.up * 0.7f,
                    Quaternion.LookRotation(back, Vector3.up), 0.5f,
                    new Color(0.85f, 0.93f, 1f, 0.8f), true);
                Play("sparkle", v.transform.position - side * 0.8f + Vector3.up * 0.7f,
                    Quaternion.LookRotation(back, Vector3.up), 0.5f,
                    new Color(0.85f, 0.93f, 1f, 0.8f), true);
            }
        }

        private void ReleaseEntry(ActiveFx entry)
        {
            if (entry.System != null)
            {
                entry.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ObjectPool<ParticleSystem> pool;
                if (_pools.TryGetValue(entry.Name, out pool))
                    pool.Release(entry.System);
                else
                    entry.System.gameObject.SetActive(false);
            }
            entry.System = null;
            entry.Name = null;
            _entryPool.Push(entry);
        }

        /// <summary>Stops and recycles every active effect (scene resets).</summary>
        public void StopAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--) ReleaseEntry(_active[i]);
            _active.Clear();
        }
    }
}
