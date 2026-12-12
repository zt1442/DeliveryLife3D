using System;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Shown at boot when the save was recovered from backup.</summary>
    public class SaveRecoveryScreen : ScreenPanel
    {
        public Text titleText;
        public Text bodyText;
        public Text progressText;

        public override void Refresh()
        {
            SaveData data = Data;
            SetText(titleText, "Save Recovered");
            SetText(bodyText,
                "Your main save file was damaged, so we restored your " +
                "backup save. Your progress below is safe.");
            SetText(progressText, data != null
                ? data.playerName + " - Level " + data.level + ", " +
                  Money(data.cash) + ", " + data.totalDeliveries + " deliveries"
                : "No progress found in the backup.");
        }

        public void OnContinueClicked()
        {
            Click();
            if (Bootstrap != null && Bootstrap.PendingPassiveIncome > 0)
                Go(ScreenId.PassiveEarnings);
            else
                Go(ScreenId.MainMenu);
        }

        public void OnResetSaveClicked()
        {
            Click();
            UIManager.Confirm("Start fresh instead?",
                "This erases the recovered progress and starts a new game.",
                "Erase & Start Fresh", "Keep Recovered Save",
                delegate
                {
                    SaveService save = Save;
                    if (save != null) save.ResetAll();
                    if (Bootstrap != null)
                    {
                        Bootstrap.ApplySettings();
                        Bootstrap.SelectVehicle(VehicleType.Bicycle);
                    }
                    Go(ScreenId.Tutorial);
                }, null);
        }
    }
}
