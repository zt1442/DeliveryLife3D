using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Loading screen with an animated progress bar. Progress is
    /// cosmetic (city is one scene); duration mirrors bootstrap timing.</summary>
    public class LoadingScreen : ScreenPanel
    {
        public Text titleText;
        public Text statusText;
        public Slider progressSlider;
        public Text progressText;

        private float _elapsed;

        public override void OnShow()
        {
            _elapsed = 0f;
            base.OnShow();
        }

        public override void Refresh()
        {
            SetText(titleText, "Delivery Life 3D");
            SetText(statusText, "Loading city, traffic and orders...");
            SetProgress(0f);
        }

        private void Update()
        {
            if (!IsVisible) return;
            float duration = Bootstrap != null
                ? Mathf.Max(0.1f, Bootstrap.loadingSeconds)
                : 0.8f;
            _elapsed += Time.unscaledDeltaTime;
            SetProgress(Mathf.Clamp01(_elapsed / duration));
        }

        private void SetProgress(float value)
        {
            if (progressSlider != null)
            {
                progressSlider.minValue = 0f;
                progressSlider.maxValue = 1f;
                progressSlider.value = value;
            }
            SetText(progressText, Mathf.RoundToInt(value * 100f) + "%");
        }
    }
}
