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
            // Keep each field within its generic layout row: a long
            // multi-line body overflowed its row background and was
            // obscured by the next row (env_credits.jpg verification).
            // Full pack list: docs/ASSET_CREDITS.md.
            SetText(bodyText,
                "Delivery Life Team\n" +
                "Models: Kenney + KayKit, CC0. Font: Poppins, OFL.");
            SetText(versionText,
                "Version " + Application.version + " - Built with Unity");
        }

        public void OnBackClicked() { Click(); GoBack(); }
    }
}
