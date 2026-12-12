using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Paged tutorial. Finishing (or skipping) marks tutorialDone
    /// and enters gameplay, unless re-opened from the menu after completion,
    /// in which case it returns to the previous screen.</summary>
    public class TutorialScreen : ScreenPanel
    {
        public Text titleText;
        public Text bodyText;
        public Text pageText;
        public Text nextButtonText;
        public Button previousButton;

        private static readonly string[] PageTitles =
        {
            "Welcome, Courier!",
            "Accept an Order",
            "Ride to Pickup",
            "Deliver on Time",
            "Drive Clean",
            "Grow Your Business"
        };

        private static readonly string[] PageBodies =
        {
            "You deliver food and parcels around the city. Earn cash, " +
            "level up, buy better vehicles and build a delivery business.",
            "New orders appear on your phone. Tap the phone button (or the " +
            "offer banner) to view the reward, distance and deadline, then Accept.",
            "Follow the GPS arrow and minimap to the restaurant. Stop inside " +
            "the pickup zone and tap Interact (E) to collect the package.",
            "Ride to the customer before the timer runs out and hand over " +
            "the package. On-time deliveries earn a bonus.",
            "Red lights, speeding, sidewalk riding and collisions add fines " +
            "to your settlement. A clean delivery earns an extra bonus.",
            "Spend earnings in the Garage and Vehicle Shop, hire employees " +
            "at Headquarters, and unlock new districts as you level up."
        };

        private int _page;
        private bool _returnToPrevious;

        public override void OnShow()
        {
            _page = 0;
            SaveData data = Data;
            _returnToPrevious = data != null && data.tutorialDone;
            base.OnShow();
        }

        public override void Refresh()
        {
            _page = Mathf.Clamp(_page, 0, PageTitles.Length - 1);
            SetText(titleText, PageTitles[_page]);
            SetText(bodyText, PageBodies[_page]);
            SetText(pageText, (_page + 1) + " / " + PageTitles.Length);
            SetText(nextButtonText,
                _page >= PageTitles.Length - 1 ? "Start Delivering" : "Next");
            if (previousButton != null)
                previousButton.interactable = _page > 0;
        }

        public void OnNextClicked()
        {
            Click();
            if (_page < PageTitles.Length - 1)
            {
                _page++;
                Refresh();
            }
            else
            {
                Finish();
            }
        }

        public void OnPreviousClicked()
        {
            Click();
            if (_page > 0)
            {
                _page--;
                Refresh();
            }
        }

        public void OnSkipClicked()
        {
            Click();
            Finish();
        }

        private void Finish()
        {
            SaveService save = Save;
            if (save != null && save.Data != null && !save.Data.tutorialDone)
            {
                save.Data.tutorialDone = true;
                save.Save();
            }
            if (_returnToPrevious)
            {
                GoBack();
            }
            else if (Bootstrap != null)
            {
                Bootstrap.StartGameplay();
            }
            else
            {
                Go(ScreenId.Hud);
            }
        }
    }
}
