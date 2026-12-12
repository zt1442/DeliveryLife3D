using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>
    /// Press-and-hold touch button. Builder sets <see cref="action"/> per
    /// button; the component writes the InputReader BUTTON channel only
    /// (never the joystick channel, so releasing Gas cannot cancel a held
    /// joystick). Only the pointer that pressed the button can release
    /// it. Actions:
    ///   hold:  Throttle, Reverse, Brake, SteerLeft, SteerRight
    ///   tap:   Interact, Pause, Map, Recenter, Horn, Bell
    /// Requires an Image (raycast target) on the same GameObject and an
    /// EventSystem in the scene.
    /// </summary>
    public class TouchButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [Header("Builder sets")]
        public string action = "Throttle";
        public InputReader input;
        public Image buttonImage;
        public Color normalColor = new Color(1f, 1f, 1f, 0.85f);
        public Color pressedColor = new Color(0.14f, 0.47f, 0.93f, 0.95f);

        public bool IsPressed { get; private set; }

        private int _activePointerId;

        private void Awake()
        {
            if (buttonImage == null) buttonImage = GetComponent<Image>();
            ResolveInput();
            ApplyColor();
        }

        private void OnDisable()
        {
            if (IsPressed) Release();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && IsPressed) Release();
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
            if (IsPressed) return; // another pointer already holds it
            IsPressed = true;
            _activePointerId = eventData.pointerId;
            ApplyColor();
            InputReader reader = ResolveInput();
            switch (action)
            {
                case "Throttle": if (reader != null) reader.SetTouchThrottle(1f); break;
                case "Reverse": if (reader != null) reader.SetTouchThrottle(-1f); break;
                case "Brake": if (reader != null) reader.SetTouchBrake(true); break;
                case "SteerLeft": if (reader != null) reader.SetTouchSteer(-1f); break;
                case "SteerRight": if (reader != null) reader.SetTouchSteer(1f); break;
                case "Interact": if (reader != null) reader.PressInteract(); break;
                case "Pause": if (reader != null) reader.PressPause(); break;
                case "Map": if (reader != null) reader.PressMap(); break;
                case "Recenter": if (reader != null) reader.PressRecenter(); break;
                case "Horn":
                    if (AudioManager.Instance != null) AudioManager.Instance.Play("Horn");
                    break;
                case "Bell":
                    if (AudioManager.Instance != null) AudioManager.Instance.Play("Bell");
                    break;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (IsPressed && eventData.pointerId == _activePointerId)
                Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (IsPressed && eventData.pointerId == _activePointerId)
                Release();
        }

        private void Release()
        {
            IsPressed = false;
            ApplyColor();
            InputReader reader = input;
            if (reader == null) return;
            switch (action)
            {
                case "Throttle":
                case "Reverse":
                    reader.SetTouchThrottle(0f);
                    break;
                case "Brake":
                    reader.SetTouchBrake(false);
                    break;
                case "SteerLeft":
                case "SteerRight":
                    reader.SetTouchSteer(0f);
                    break;
            }
        }

        private void ApplyColor()
        {
            if (buttonImage != null)
                buttonImage.color = IsPressed ? pressedColor : normalColor;
        }
    }
}
