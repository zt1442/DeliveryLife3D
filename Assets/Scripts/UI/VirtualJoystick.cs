using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>
    /// Floating-origin virtual joystick. Builder authors a background
    /// RectTransform (raycast target Image) with a handle child; drag writes
    /// InputReader.touchSteer (x) and touchThrottle (y) when the matching
    /// control flags are on. Value is the normalized -1..1 output.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour,
        IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("Builder sets")]
        public RectTransform background;
        public RectTransform handle;
        public InputReader input;
        public float radius = 80f;
        public float deadZone = 0.12f;
        public bool controlsSteer = true;
        public bool controlsThrottle = true;

        public Vector2 Value { get; private set; }

        private Vector2 _handleHome;
        private bool _dragging;
        private bool _returning;

        private void Awake()
        {
            if (background == null) background = transform as RectTransform;
            if (handle != null) _handleHome = handle.anchoredPosition;
            ResolveInput();
        }

        private void OnDisable()
        {
            ResetStick();
        }

        private InputReader ResolveInput()
        {
            if (input == null && GameBootstrap.Instance != null)
                input = GameBootstrap.Instance.input;
            if (input == null) input = FindFirstObjectByType<InputReader>();
            return input;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _dragging = true;
            _returning = false;
            if (handle != null && !UiMotion.ReducedMotion)
                handle.localScale = Vector3.one * 1.1f;
            UpdateStick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_dragging) UpdateStick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ResetStick();
        }

        private void UpdateStick(PointerEventData eventData)
        {
            if (background == null) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    background, eventData.position, eventData.pressEventCamera, out local))
                return;

            Vector2 offset = local - _handleHome;
            float maxRadius = Mathf.Max(1f, radius);
            if (offset.magnitude > maxRadius)
                offset = offset.normalized * maxRadius;

            Vector2 normalized = offset / maxRadius;
            if (normalized.magnitude < deadZone) normalized = Vector2.zero;
            Value = normalized;

            if (handle != null) handle.anchoredPosition = _handleHome + offset;
            WriteInput();
        }

        private void ResetStick()
        {
            _dragging = false;
            Value = Vector2.zero;
            if (handle != null)
            {
                handle.localScale = Vector3.one;
                if (UiMotion.ReducedMotion || !gameObject.activeInHierarchy)
                    handle.anchoredPosition = _handleHome;
                else
                    _returning = true; // spring back in Update
            }
            WriteInput();
        }

        private void Update()
        {
            if (!_returning || handle == null) return;
            handle.anchoredPosition = Vector2.Lerp(handle.anchoredPosition,
                _handleHome, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            if ((handle.anchoredPosition - _handleHome).sqrMagnitude < 1f)
            {
                handle.anchoredPosition = _handleHome;
                _returning = false;
            }
        }

        private void WriteInput()
        {
            InputReader reader = ResolveInput();
            if (reader == null) return;
            if (controlsSteer) reader.SetTouchSteer(Value.x);
            if (controlsThrottle) reader.SetTouchThrottle(Value.y);
        }
    }
}
