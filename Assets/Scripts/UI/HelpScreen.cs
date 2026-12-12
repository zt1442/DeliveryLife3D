using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>How-to-play and controls reference.</summary>
    public class HelpScreen : ScreenPanel
    {
        public Text titleText;
        public Text bodyText;
        public Text controlsText;

        public override void Refresh()
        {
            SetText(titleText, "Help");
            SetText(bodyText,
                "Accept orders on your phone, pick up the package at the " +
                "restaurant, and deliver it to the customer before the " +
                "deadline.\n\n" +
                "Settlement = base reward + on-time bonus + clean bonus " +
                "- traffic fines. Level up to unlock vehicles and districts, " +
                "then hire employees for passive income.");
            SetText(controlsText,
                "Touch: joystick or steer buttons, throttle / reverse / brake, " +
                "Interact button at pickup and customer.\n" +
                "Keyboard: W A S D / arrows to ride, Space brake, E interact, " +
                "M map, C recenter camera, Esc / P pause.");
        }

        public void OnTutorialClicked() { Click(); Go(ScreenId.Tutorial); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
