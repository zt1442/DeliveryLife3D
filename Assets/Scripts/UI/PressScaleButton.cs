using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DeliveryLife
{
    /// <summary>
    /// Authored press feedback: scales the button to 0.92 while pressed and
    /// springs back on release. Builder adds this to every Button and to
    /// HUD touch buttons. Works alongside Button/TouchButton pointer
    /// handlers (EventSystem delivers to all handlers on the object).
    /// </summary>
    public class PressScaleButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressedScale = 0.92f;
        public float speed = 14f;

        private Vector3 _home = Vector3.one;
        private float _target = 1f;
        private float _current = 1f;
        private bool _captured;

        private void Awake() { Capture(); }

        private void Capture()
        {
            if (_captured) return;
            _home = transform.localScale;
            _captured = true;
        }

        private void OnEnable()
        {
            Capture();
            _target = 1f;
            _current = 1f;
            transform.localScale = _home;
        }

        private void OnDisable()
        {
            _target = 1f;
            _current = 1f;
            if (_captured) transform.localScale = _home;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!UiMotion.ReducedMotion) _target = pressedScale;
        }

        public void OnPointerUp(PointerEventData eventData) { _target = 1f; }
        public void OnPointerExit(PointerEventData eventData) { _target = 1f; }

        private void Update()
        {
            if (Mathf.Approximately(_current, _target)) return;
            _current = Mathf.Lerp(_current, _target,
                1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
            if (Mathf.Abs(_current - _target) < 0.001f) _current = _target;
            transform.localScale = _home * _current;
        }
    }

}
