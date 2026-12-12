using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Notification history (newest first).</summary>
    public class NotificationsScreen : ScreenPanel
    {
        public Text titleText;
        public Transform listRoot;
        public GameObject rowPrefab;
        public Text emptyText;

        private void OnEnable()
        {
            GameEvents.Notification += OnNotification;
        }

        private void OnDisable()
        {
            GameEvents.Notification -= OnNotification;
        }

        private void OnNotification(string message)
        {
            if (IsVisible) Refresh();
        }

        public override void Refresh()
        {
            SetText(titleText, "Notifications");
            UiList.Clear(listRoot);
            IReadOnlyList<string> history = UIManager.Instance != null
                ? UIManager.Instance.NotificationHistory
                : null;
            int rows = 0;
            if (history != null)
            {
                for (int i = history.Count - 1; i >= 0; i--)
                {
                    UiList.AddRow(rowPrefab, listRoot, history[i],
                        string.Empty, string.Empty, null, null);
                    rows++;
                }
            }
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(rows == 0);
                SetText(emptyText, "No notifications yet");
            }
        }

        public void OnClearClicked()
        {
            Click();
            if (UIManager.Instance != null) UIManager.Instance.ClearNotifications();
            Refresh();
        }

        public void OnCloseClicked() { Click(); GoBack(); }
    }
}
