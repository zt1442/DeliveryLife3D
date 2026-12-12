using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>One-time missions with progress.</summary>
    public class MissionsScreen : ScreenPanel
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
            SetText(titleText, "Missions");
            UiList.Clear(listRoot);
            int done = 0;
            int rows = 0;
            for (int i = 0; i < AchievementService.Missions.Count; i++)
            {
                MissionDefinition mission = AchievementService.Missions[i];
                bool complete = achievements != null &&
                    achievements.IsMissionComplete(mission.id);
                int progress = achievements != null
                    ? Mathf.Min(achievements.MetricValue(mission.metric), mission.threshold)
                    : 0;
                if (complete) done++;
                MissionDefinition captured = mission;
                UiList.AddRow(rowPrefab, listRoot,
                    mission.title,
                    mission.description + " - " + progress + "/" + mission.threshold,
                    complete ? "Done" : Money(mission.rewardCash),
                    complete ? "Done" : "Reward",
                    delegate { Notify(captured.title + ": " + captured.description); },
                    !complete);
                rows++;
            }
            SetText(summaryText, done + " / " + AchievementService.Missions.Count +
                " missions complete");
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(rows == 0);
                SetText(emptyText, "No missions");
            }
        }

        public void OnAchievementsClicked() { Click(); Go(ScreenId.Achievements); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
