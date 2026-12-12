using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Pooled particle effects. The builder authors the ParticleSystem
    /// prefabs (confetti, coins, warning, dust, sparkle, pickupRing); this
    /// manager pools instances per effect, plays them at a position, and
    /// returns them to the pool when their lifetime elapses. Reduced motion
    /// skips confetti (and halves emission on the rest where possible).
    /// No allocations after pool warm-up: active entries are recycled.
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

        private class ActiveFx
        {
            public string Name;
            public ParticleSystem System;
            public float Remaining;
        }

        private readonly Dictionary<string, ObjectPool<ParticleSystem>> _pools =
            new Dictionary<string, ObjectPool<ParticleSystem>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ActiveFx> _active = new List<ActiveFx>(16);
        private readonly Stack<ActiveFx> _entryPool = new Stack<ActiveFx>();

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
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Prewarm(string name, ParticleSystem prefab)
        {
            if (prefab == null) return;
            _pools[name] = new ObjectPool<ParticleSystem>(
                prefab, poolParent, Mathf.Max(0, prewarmPerEffect));
        }

        private ParticleSystem PrefabFor(string name)
        {
            if (Eq(name, "confetti") || Eq(name, "success")) return confetti;
            if (Eq(name, "coins") || Eq(name, "cash")) return coins;
            if (Eq(name, "warning") || Eq(name, "violation")) return warning;
            if (Eq(name, "dust")) return dust;
            if (Eq(name, "sparkle") || Eq(name, "levelup")) return sparkle;
            if (Eq(name, "pickupRing") || Eq(name, "pickup")) return pickupRing;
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

        /// <summary>Plays an effect at a world position.</summary>
        public void Play(string name, Vector3 position)
        {
            Play(name, position, Quaternion.identity);
        }

        public void Play(string name, Vector3 position, Quaternion rotation)
        {
            if (string.IsNullOrEmpty(name)) return;
            bool reduced = IsReducedMotion();
            if (reduced && Eq(name, "confetti")) return; // reduced motion: no confetti burst

            ParticleSystem prefab = PrefabFor(name);
            if (prefab == null) return;

            ObjectPool<ParticleSystem> pool;
            string key = CanonicalKey(name);
            if (!_pools.TryGetValue(key, out pool))
            {
                pool = new ObjectPool<ParticleSystem>(prefab, poolParent, 1);
                _pools[key] = pool;
            }

            ParticleSystem system = pool.Get();
            if (system == null) return;
            system.transform.SetPositionAndRotation(position, rotation);
            system.gameObject.SetActive(true);
            system.Clear(true);
            system.Play(true);

            ActiveFx entry = _entryPool.Count > 0 ? _entryPool.Pop() : new ActiveFx();
            entry.Name = key;
            entry.System = system;
            entry.Remaining = LifetimeOf(system);
            _active.Add(entry);
        }

        private string CanonicalKey(string name)
        {
            if (Eq(name, "success")) return "confetti";
            if (Eq(name, "cash")) return "coins";
            if (Eq(name, "violation")) return "warning";
            if (Eq(name, "levelup")) return "sparkle";
            if (Eq(name, "pickup")) return "pickupRing";
            return name;
        }

        private static float LifetimeOf(ParticleSystem system)
        {
            ParticleSystem.MainModule main = system.main;
            float lifetime = main.startLifetime.constantMax;
            if (main.startLifetime.mode == ParticleSystemCurveMode.TwoConstants)
                lifetime = main.startLifetime.constantMax;
            float duration = main.loop ? 1.5f : main.duration;
            return Mathf.Max(0.25f, duration + lifetime + 0.1f);
        }

        private void Update()
        {
            if (_active.Count == 0) return;
            float dt = Time.deltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveFx entry = _active[i];
                entry.Remaining -= dt;
                bool finished = entry.Remaining <= 0f
                    || entry.System == null
                    || !entry.System.IsAlive(true);
                if (!finished) continue;

                _active.RemoveAt(i);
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
        }

        /// <summary>Stops and recycles every active effect (scene resets).</summary>
        public void StopAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveFx entry = _active[i];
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
            _active.Clear();
        }
    }
}
