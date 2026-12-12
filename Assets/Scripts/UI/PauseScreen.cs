using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Pause menu. GameBootstrap owns timeScale/input pausing.</summary>
    public class PauseScreen : ScreenPanel
    {
        public Text titleText;
        public Text cashText;
        public Text levelText;
        public Text objectiveText;

        public override void Refresh()
        {
            SaveData data = Data;
            OrderManager orders = Orders;
            Order current = orders != null ? orders.Current : null;
            SetText(titleText, "Paused");
            SetText(cashText, Money(data != null ? data.cash : 0));
            SetText(levelText, "Level " + (data != null ? data.level : 1));
            SetText(objectiveText, current != null && current.IsActive
                ? OrderSummary(current) + " - " + FormatClock(current.timeRemaining)
                : "No active delivery");
        }

        public void OnResumeClicked()
        {
            Click();
            if (Bootstrap != null) Bootstrap.ResumeGame();
            else GoBack();
        }

        public void OnSettingsClicked() { Click(); Go(ScreenId.Settings); }
        public void OnHelpClicked() { Click(); Go(ScreenId.Help); }

        public void OnSaveClicked()
        {
            Click();
            SaveService save = Save;
            if (save != null) save.Save();
            Notify("Game saved");
            Refresh();
        }

        public void OnCancelOrderClicked()
        {
            Click();
            UIManager.Confirm("Cancel this order?",
                "Cancelling settles the order as failed with no payout.",
                "Cancel Order", "Keep Delivering",
                delegate
                {
                    if (Bootstrap != null) Bootstrap.SetPaused(false);
                    OrderManager orders = Orders;
                    if (orders != null) orders.CancelCurrent();
                    if (UIManager.Instance != null)
                        UIManager.Instance.CloseScreen(ScreenId.Pause);
                }, null);
        }

        public void OnMainMenuClicked()
        {
            Click();
            UIManager.Confirm("Return to main menu?",
                "Your progress is saved. An active order timer keeps " +
                "running while you are in the menu.",
                "Main Menu", "Stay",
                delegate
                {
                    SaveService save = Save;
                    if (save != null) save.Save();
                    if (Bootstrap != null) Bootstrap.ReturnToMainMenu();
                    else Go(ScreenId.MainMenu);
                }, null);
        }

        public void OnQuitClicked()
        {
            Click();
            UIManager.Confirm("Quit Delivery Life 3D?",
                "Your progress will be saved first.",
                "Quit", "Stay",
                delegate
                {
                    SaveService save = Save;
                    if (save != null) save.Save();
                    Application.Quit();
                }, null);
        }
    }
}
