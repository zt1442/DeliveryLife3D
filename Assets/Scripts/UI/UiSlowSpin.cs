using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DeliveryLife
{
    /// <summary>Continuous slow rotation for authored backdrops
    /// (sunburst behind success / level-up). Pauses under reduced motion.</summary>
    public class UiSlowSpin : MonoBehaviour
    {
        public float degreesPerSecond = 12f;

        private void Update()
        {
            if (UiMotion.ReducedMotion) return;
            transform.Rotate(0f, 0f, degreesPerSecond * Time.unscaledDeltaTime);
        }
    }

}
