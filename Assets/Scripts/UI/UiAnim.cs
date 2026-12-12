using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DeliveryLife
{
    /// <summary>
    /// Shared UI motion helpers (polished vertical slice). All animation is
    /// unscaled-time so pause/menu transitions run while gameplay time is
    /// frozen. Reduced motion (SaveData.reducedMotion, Settings toggle)
    /// collapses every animation to an instant/fade-only state.
    /// Components here are authored onto the hierarchy by SceneBuilder.Ui;
    /// nothing in this file generates UI at runtime.
    /// </summary>
    public static class UiMotion
    {
        public static bool ReducedMotion
        {
            get
            {
                SaveService save = SaveService.Instance;
                if (save != null && save.Data != null) return save.Data.reducedMotion;
                GameBootstrap boot = GameBootstrap.Instance;
                return boot != null && boot.save != null && boot.save.Data != null &&
                       boot.save.Data.reducedMotion;
            }
        }

        public static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        public static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c = 1.70158f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }

        public static float EaseInOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }

}
