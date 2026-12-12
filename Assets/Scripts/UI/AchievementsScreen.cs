using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Achievements with progress.</summary>
    public class AchievementsScreen : ScreenPanel
    {
        public Text titleText;
        public Text summaryText;
        public Transform listRoot;
        public GameObject rowPrefab;
        public Text emptyText;

        public override void Refresh()
        {
            AchievementService achievements = Achievements;
            if (achievements != null) achievements.CheckAll();
            SetText(titleText, "Achievements");
            UiList.Clear(listRoot);
            int done = 0;
            int rows = 0;
            for (int i = 0; i < AchievementService.Definitions.Count; i++)
            {
                AchievementDefinition definition = AchievementService.Definitions[i];
                bool unlocked = achievements != null &&
                    achievements.IsUnlocked(definition.id);
                int progress = achievements != null
                    ? Mathf.Min(achievements.MetricValue(definition.metric), definition.threshold)
                    : 0;
                if (unlocked) done++;
                AchievementDefinition captured = definition;
                UiList.AddRow(rowPrefab, listRoot,
                    definition.title,
                    definition.description + " - " + progress + "/" + definition.threshold,
                    unlocked ? "Unlocked" : Money(definition.rewardCash),
                    unlocked ? "Done" : "Reward",
                    delegate { Notify(captured.title + ": " + captured.description); },
                    !unlocked);
                rows++;
            }
            SetText(summaryText, done + " / " + AchievementService.Definitions.Count +
                " achievements unlocked");
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(rows == 0);
                SetText(emptyText, "No achievements");
            }
        }

        public void OnMissionsClicked() { Click(); Go(ScreenId.Missions); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
