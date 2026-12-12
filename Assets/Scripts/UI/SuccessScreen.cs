using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Itemized settlement after a completed delivery.</summary>
    public class SuccessScreen : ScreenPanel
    {
        public Text titleText;
        public Text orderText;
        public Text baseRewardText;
        public Text onTimeBonusText;
        public Text cleanBonusText;
        public Text finesText;
        public Text totalFinesText;
        public Text netPayoutText;
        public Text xpText;
        public Text cashText;
        public Text hintText;

        [Header("Polish (builder sets)")]
        public Image star1;
        public Image star2;
        public Image star3;

        private Coroutine _celebration;

        public override void Refresh()
        {
            OrderManager orders = Orders;
            SettlementResult settlement = orders != null ? orders.LastSettlement : null;
            Order order = orders != null ? orders.LastCompletedOrder : null;
            SaveData data = Data;

            SetText(titleText, "Delivery Complete!");
            SetText(orderText, OrderSummary(order));
            if (settlement == null)
            {
                SetText(baseRewardText, string.Empty);
                SetText(onTimeBonusText, string.Empty);
                SetText(cleanBonusText, string.Empty);
                SetText(finesText, string.Empty);
                SetText(totalFinesText, string.Empty);
                SetText(netPayoutText, Money(0));
                SetText(xpText, "+0 XP");
            }
            else
            {
                SetText(baseRewardText, "Base reward  " + SignedMoney(settlement.baseReward));
                SetText(onTimeBonusText, settlement.onTimeBonus > 0
                    ? "On-time bonus  " + SignedMoney(settlement.onTimeBonus)
                    : "On-time bonus  " + Money(0));
                SetText(cleanBonusText, settlement.cleanBonus > 0
                    ? "Clean delivery bonus  " + SignedMoney(settlement.cleanBonus)
                    : "Clean delivery bonus  " + Money(0));
                SetText(finesText, ItemizedFines(settlement.fines));
                SetText(totalFinesText, settlement.totalFines > 0
                    ? "Traffic fines  " + SignedMoney(-settlement.totalFines)
                    : "Traffic fines  " + Money(0));
                SetText(netPayoutText, "You earned " + Money(settlement.netPayout));
                SetText(xpText, "+" + settlement.xp + " XP");
            }
            SetText(cashText, "Cash: " + Money(data != null ? data.cash : 0));
            SetText(hintText, "New orders arrive on your phone.");
            PlayCelebration(settlement);
        }

        /// <summary>Stars pop in staggered; net payout counts up.
        /// Rating: 1 base +1 on-time +1 clean (no fines).</summary>
        private void PlayCelebration(SettlementResult settlement)
        {
            int stars = 1;
            if (settlement != null && settlement.onTime) stars++;
            if (settlement != null && settlement.cleanBonus > 0) stars++;
            int payout = settlement != null ? settlement.netPayout : 0;
            if (_celebration != null) StopCoroutine(_celebration);
            if (!gameObject.activeInHierarchy || UiMotion.ReducedMotion)
            {
                ApplyStars(stars, 1f);
                SetText(netPayoutText, "You earned " + Money(payout));
                return;
            }
            _celebration = StartCoroutine(CelebrationRoutine(stars, payout));
        }

        private void ApplyStars(int earned, float pop)
        {
            Image[] all = { star1, star2, star3 };
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                bool lit = i < earned;
                all[i].color = lit ? Palette.Gold : new Color(0.78f, 0.82f, 0.88f, 0.55f);
                float scale = lit ? pop : 0.82f;
                all[i].rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private IEnumerator CelebrationRoutine(int stars, int payout)
        {
            ApplyStars(0, 0.6f);
            float elapsed = 0f;
            const float duration = 0.9f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                int lit = Mathf.Clamp(Mathf.FloorToInt(elapsed / 0.22f), 0, stars);
                float pop = UiMotion.EaseOutBack(Mathf.Clamp01(
                    (elapsed - 0.22f * Mathf.Max(0, lit - 1)) / 0.3f));
                ApplyStars(lit, Mathf.Max(0.6f, pop));
                int shown = Mathf.RoundToInt(payout *
                    UiMotion.EaseOutCubic(elapsed / duration));
                SetText(netPayoutText, "You earned " + Money(shown));
                yield return null;
            }
            ApplyStars(stars, 1f);
            SetText(netPayoutText, "You earned " + Money(payout));
            _celebration = null;
        }

        internal static string ItemizedFines(List<ViolationRecord> fines)
        {
            if (fines == null || fines.Count == 0)
                return "No violations - clean ride!";
            string text = string.Empty;
            for (int i = 0; i < fines.Count; i++)
            {
                if (fines[i] == null) continue;
                if (text.Length > 0) text += "\n";
                text += ViolationLabel(fines[i].type) + "  " +
                        SignedMoney(-fines[i].fine);
            }
            return text;
        }

        public void OnContinueClicked()
        {
            Click();
            UIManager ui = UIManager.Instance;
            if (ui != null && ui.PendingLevelUp > 0)
            {
                LevelUpScreen.PendingLevel = ui.ConsumePendingLevelUp();
                ui.ReplaceTop(ScreenId.LevelUp);
                return;
            }
            GoBack();
        }

        public void OnOrdersClicked()
        {
            Click();
            Go(ScreenId.Hud);
            Go(ScreenId.Phone);
        }
    }
}
