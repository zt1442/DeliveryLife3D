using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>
    /// Floating-origin virtual joystick. Builder authors a background
    /// RectTransform (raycast target Image) with a handle child; drag writes
    /// the InputReader joystick channel (x = steer, y = throttle) when the
    /// matching control flags are on, so the stick alone drives every
    /// vehicle: push up = pedal/throttle forward while steering, push
    /// down = brake/reverse, left/right = steer. Value is the normalized
    /// -1..1 output.
    ///
    /// The held value is re-asserted every frame (not only on drag
    /// events) and only the pointer that started the drag can move or
    /// release it, so a second touch (e.g. the Gas thumb) can neither
    /// steal nor cancel the stick.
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
        private int _activePointerId;

        /// <summary>True while a pointer holds the stick.</summary>
        public bool IsDragging { get { return _dragging; } }

        private void Awake()
        {
            if (background == null) background = transform as RectTransform;
            if (handle != null) _handleHome = handle.anchoredPosition;
            EnsureRaycastTargets();
            ResolveInput();
        }

        /// <summary>
        /// The stick only receives pointer events if its background/handle
        /// Images are raycast targets and no decorative child (handle icon)
        /// swallows the press first. Force that here so a rebuilt scene
        /// cannot silently break joystick input.
        /// </summary>
        private void EnsureRaycastTargets()
        {
            Image bg = GetComponent<Image>();
            if (bg != null) bg.raycastTarget = true;
            if (handle != null)
            {
                Image handleImage = handle.GetComponent<Image>();
                if (handleImage != null) handleImage.raycastTarget = true;
                Image[] children = handle.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < children.Length; i++)
                    if (children[i] != handleImage)
                        children[i].raycastTarget = false;
            }
        }

        private void OnDisable()
        {
            ResetStick();
        }

        // A PointerUp missed through focus loss must not leave the
        // per-frame re-assert driving the vehicle by itself.
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _dragging) ResetStick();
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
            if (_dragging) return; // another pointer already owns the stick
            _dragging = true;
            _activePointerId = eventData.pointerId;
            _returning = false;
            if (handle != null && !UiMotion.ReducedMotion)
                handle.localScale = Vector3.one * 1.1f;
            UpdateStick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_dragging && eventData.pointerId == _activePointerId)
                UpdateStick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_dragging && eventData.pointerId == _activePointerId)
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
            ApplyVector(normalized);
            if (handle != null) handle.anchoredPosition = _handleHome + offset;
        }

        /// <summary>
        /// Applies a normalized -1..1 stick vector and writes it to the
        /// InputReader joystick channel. UpdateStick funnels real drags
        /// through here; the QA harness calls it directly to simulate a
        /// held stick without Play mode.
        /// </summary>
        public void ApplyVector(Vector2 normalized)
        {
            Value = new Vector2(
                Mathf.Clamp(normalized.x, -1f, 1f),
                Mathf.Clamp(normalized.y, -1f, 1f));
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
            // Re-assert the held value every frame: input must survive
            // anything that clears touch state mid-hold (button releases,
            // pause) without waiting for the finger to move again.
            if (_dragging) WriteInput();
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
            if (controlsSteer) reader.SetJoystickSteer(Value.x);
            if (controlsThrottle) reader.SetJoystickThrottle(Value.y);
        }
    }
}
