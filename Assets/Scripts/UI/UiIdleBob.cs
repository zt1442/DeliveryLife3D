using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DeliveryLife
{
    /// <summary>Slow idle bob/pulse for authored accents (logo emblem,
    /// play button glow, success stars). Amplitude 0 = scale pulse only.</summary>
    public class UiIdleBob : MonoBehaviour
    {
        public float bobAmplitude = 6f;
        public float bobSpeed = 1.6f;
        public float pulseScale = 0.03f;
        public float phase;

        private RectTransform _rt;
        private Vector2 _homePos;
        private Vector3 _homeScale;
        private bool _captured;

        private void Awake() { Capture(); }

        private void Capture()
        {
            if (_captured) return;
            _rt = transform as RectTransform;
            if (_rt != null) _homePos = _rt.anchoredPosition;
            _homeScale = transform.localScale;
            _captured = true;
        }

        private void OnEnable() { Capture(); }

        private void OnDisable()
        {
            if (!_captured) return;
            if (_rt != null) _rt.anchoredPosition = _homePos;
            transform.localScale = _homeScale;
        }

        private void Update()
        {
            if (UiMotion.ReducedMotion) return;
            float t = Time.unscaledTime * bobSpeed + phase;
            float s = Mathf.Sin(t);
            if (_rt != null && bobAmplitude > 0f)
                _rt.anchoredPosition = _homePos + new Vector2(0f, s * bobAmplitude);
            if (pulseScale > 0f)
                transform.localScale = _homeScale * (1f + s * pulseScale);
        }
    }

}
