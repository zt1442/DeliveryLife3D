using System;
using System.Text;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Rolling FPS monitor. Samples unscaled frame time over a half-second
    /// window (plus an exponential average), and — when autoQuality is on —
    /// drops one graphics quality level via GameBootstrap if FPS stays below
    /// <see cref="lowFpsThreshold"/> for a sustained period. Quality is never
    /// raised automatically (avoids oscillation); the player can raise it in
    /// Settings. No per-frame allocations; the debug overlay reuses one
    /// StringBuilder and refreshes twice a second.
    /// </summary>
    public class PerformanceMonitor : MonoBehaviour
    {
        [Header("Builder-wired")]
        public GameBootstrap bootstrap;

        [Header("Auto quality")]
        public bool autoQuality = true;
        public float lowFpsThreshold = 24f;
        public float sustainedSeconds = 4f;
        public float dropCooldownSeconds = 12f;
        public int currentQuality = 1;
        public int minQuality = 0;

        [Header("Debug")]
        public bool showDebug;

        public float Fps { get; private set; }
        public float AverageFps { get; private set; }
        public float AverageFrameMs { get { return AverageFps > 0.01f ? 1000f / AverageFps : 0f; } }

        /// <summary>Raised with the new quality level after an auto-drop.</summary>
        public event Action<int> QualityDropped;

        private float _windowTime;
        private int _windowFrames;
        private float _lowTimer;
        private float _cooldown;
        private readonly StringBuilder _debugText = new StringBuilder(96);
        private float _debugTimer;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            _windowTime += dt;
            _windowFrames++;
            float instantFps = 1f / dt;
            AverageFps = AverageFps <= 0.01f
                ? instantFps
                : Mathf.Lerp(AverageFps, instantFps, 0.05f);

            if (_windowTime >= 0.5f)
            {
                Fps = _windowFrames / _windowTime;
                _windowTime = 0f;
                _windowFrames = 0;
                EvaluateAutoQuality();
            }

            if (_cooldown > 0f) _cooldown -= dt;
            if (showDebug) _debugTimer -= dt;
        }

        private void EvaluateAutoQuality()
        {
            if (!autoQuality) return;
            if (_cooldown > 0f) { _lowTimer = 0f; return; }

            if (Fps < lowFpsThreshold && currentQuality > minQuality)
            {
                _lowTimer += 0.5f;
                if (_lowTimer >= sustainedSeconds)
                {
                    _lowTimer = 0f;
                    _cooldown = dropCooldownSeconds;
                    int newQuality = Mathf.Max(minQuality, currentQuality - 1);
                    currentQuality = newQuality;
                    if (bootstrap != null) bootstrap.ApplyQuality(newQuality);
                    Action<int> handler = QualityDropped;
                    if (handler != null) handler(newQuality);
                    GameEvents.RaiseNotification("Graphics quality adjusted for smoother play");
                }
            }
            else
            {
                _lowTimer = 0f;
            }
        }

        /// <summary>Syncs the monitor after a manual quality change.</summary>
        public void NotifyQualityChanged(int quality)
        {
            currentQuality = Mathf.Clamp(quality, 0, 2);
            _lowTimer = 0f;
            _cooldown = dropCooldownSeconds;
        }

        public void ResetStats()
        {
            Fps = 0f;
            AverageFps = 0f;
            _windowTime = 0f;
            _windowFrames = 0;
            _lowTimer = 0f;
        }

        private void OnGUI()
        {
            if (!showDebug) return;
            if (_debugTimer <= 0f)
            {
                _debugTimer = 0.5f;
                _debugText.Length = 0;
                _debugText.Append("FPS ").Append(Fps.ToString("0"))
                    .Append("  avg ").Append(AverageFps.ToString("0"))
                    .Append("  ").Append(AverageFrameMs.ToString("0.0")).Append(" ms")
                    .Append("  Q").Append(currentQuality);
            }
            GUI.Label(new Rect(10f, 10f, 360f, 24f), _debugText.ToString());
        }
    }
}
