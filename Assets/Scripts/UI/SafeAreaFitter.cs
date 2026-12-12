using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DeliveryLife
{
    /// <summary>
    /// Keeps its RectTransform inside Screen.safeArea (notch / rounded
    /// corners). Builder authors one SafeArea root per screen; all screen
    /// content hangs under it. Re-applies when the safe area changes
    /// (rotation / foldable resize).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rt;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreen;

        private void Awake()
        {
            _rt = GetComponent<RectTransform>();
            Apply(true);
        }

        private void Update() { Apply(false); }

        private void Apply(bool force)
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            Rect safe = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (!force && safe == _lastSafeArea && screen == _lastScreen) return;
            _lastSafeArea = safe;
            _lastScreen = screen;
            if (screen.x <= 0 || screen.y <= 0) return;
            Vector2 min = safe.position;
            Vector2 max = safe.position + safe.size;
            min.x /= screen.x; min.y /= screen.y;
            max.x /= screen.x; max.y /= screen.y;
            _rt.anchorMin = min;
            _rt.anchorMax = max;
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }
    }

}
