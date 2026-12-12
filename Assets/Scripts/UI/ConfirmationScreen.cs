using System;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>
    /// Generic confirmation modal. Content + callbacks are set through
    /// UIManager.Confirm(...); callbacks run after the modal closes.
    /// </summary>
    public class ConfirmationScreen : ScreenPanel
    {
        public Text titleText;
        public Text bodyText;
        public Text confirmButtonText;
        public Text cancelButtonText;

        private Action _onConfirm;
        private Action _onCancel;

        public void SetContent(string title, string body,
            string confirmLabel, string cancelLabel,
            Action onConfirm, Action onCancel)
        {
            SetText(titleText, title);
            SetText(bodyText, body);
            SetText(confirmButtonText,
                string.IsNullOrEmpty(confirmLabel) ? "Confirm" : confirmLabel);
            SetText(cancelButtonText,
                string.IsNullOrEmpty(cancelLabel) ? "Cancel" : cancelLabel);
            _onConfirm = onConfirm;
            _onCancel = onCancel;
        }

        public override void Refresh()
        {
            // Content is set by UIManager.Confirm before Show; keep defaults
            // only when authored directly without a Confirm call.
            if (titleText != null && string.IsNullOrEmpty(titleText.text))
                SetText(titleText, "Are you sure?");
            if (confirmButtonText != null &&
                string.IsNullOrEmpty(confirmButtonText.text))
                SetText(confirmButtonText, "Confirm");
            if (cancelButtonText != null &&
                string.IsNullOrEmpty(cancelButtonText.text))
                SetText(cancelButtonText, "Cancel");
        }

        public override void OnHide()
        {
            _onConfirm = null;
            _onCancel = null;
        }

        public void OnConfirmClicked()
        {
            Click();
            Action callback = _onConfirm;
            _onConfirm = null;
            _onCancel = null;
            GoBack();
            if (callback != null) callback();
        }

        public void OnCancelClicked()
        {
            Click();
            Action callback = _onCancel;
            _onConfirm = null;
            _onCancel = null;
            GoBack();
            if (callback != null) callback();
        }
    }
}
