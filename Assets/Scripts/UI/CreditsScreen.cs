using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Static credits.</summary>
    public class CreditsScreen : ScreenPanel
    {
        public Text titleText;
        public Text bodyText;
        public Text versionText;

        public override void Refresh()
        {
            SetText(titleText, "Credits");
            SetText(bodyText,
                "Delivery Life 3D\n\n" +
                "Game design, city, vehicles and systems:\nDelivery Life Team\n\n" +
                "Built with Unity.\n" +
                "Thanks to every courier who keeps the city fed.");
            SetText(versionText, "Version " + Application.version);
        }

        public void OnBackClicked() { Click(); GoBack(); }
    }
}
