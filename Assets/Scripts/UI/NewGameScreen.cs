using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>New game: optional courier name, confirmed save reset.</summary>
    public class NewGameScreen : ScreenPanel
    {
        public Text titleText;
        public Text warningText;
        public Text currentProgressText;
        public InputField nameInput;

        public override void Refresh()
        {
            SaveData data = Data;
            SetText(titleText, "New Game");
            SetText(warningText,
                "Starting a new game erases your cash, vehicles, upgrades " +
                "and business. This cannot be undone.");
            if (data != null)
            {
                SetText(currentProgressText,
                    "Current: " + data.playerName + " - Level " + data.level +
                    ", " + Money(data.cash) + ", " +
                    data.totalDeliveries + " deliveries");
                if (nameInput != null && string.IsNullOrEmpty(nameInput.text))
                    nameInput.text = data.playerName;
            }
            else
            {
                SetText(currentProgressText, "No saved progress yet.");
            }
        }

        public void OnStartNewGameClicked()
        {
            Click();
            string chosenName = nameInput != null ? nameInput.text.Trim() : string.Empty;
            UIManager.Confirm("Start a new game?",
                "All current progress will be erased.",
                "Erase & Start", "Keep Progress",
                delegate
                {
                    SaveService save = Save;
                    if (save != null)
                    {
                        save.ResetAll();
                        if (!string.IsNullOrEmpty(chosenName) && save.Data != null)
                            save.Data.playerName = chosenName;
                        if (save.Data != null) save.Data.tutorialDone = false;
                        save.Save();
                    }
                    if (Bootstrap != null) Bootstrap.SelectVehicle(VehicleType.Bicycle);
                    if (UIManager.Instance != null)
                        UIManager.Instance.ClearNotifications();
                    Go(ScreenId.Tutorial);
                }, null);
        }

        public void OnContinueClicked() { Click(); GoBack(); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
