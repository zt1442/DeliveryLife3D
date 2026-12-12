using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Boot splash. GameBootstrap advances Splash -> Loading ->
    /// MainMenu automatically; the tap handler only skips once flow is done.</summary>
    public class SplashScreen : ScreenPanel
    {
        public Text titleText;
        public Text subtitleText;
        public Text versionText;
        public Text tapHintText;

        public override void Refresh()
        {
            SetText(titleText, "Delivery Life 3D");
            SetText(subtitleText, "Ride. Deliver. Build your business.");
            SetText(versionText, "Version " + Application.version);
            SetText(tapHintText, "Loading your city...");
        }

        public void OnSplashTapClicked()
        {
            if (Bootstrap != null && Bootstrap.FlowComplete)
            {
                Click();
                Go(ScreenId.MainMenu);
            }
        }
    }
}
