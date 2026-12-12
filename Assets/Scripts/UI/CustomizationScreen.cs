using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Courier/vehicle customization (free cosmetic choices).</summary>
    public class CustomizationScreen : ScreenPanel
    {
        public Text titleText;
        public Text cashText;
        public Text outfitText;
        public Text helmetText;
        public Text bagText;
        public Text paintText;
        public Image previewImage;
        public Text hintText;

        private static readonly string[] Outfits =
            { "Default", "Sporty", "Rain Gear", "Formal", "Neon" };
        private static readonly string[] Helmets =
            { "None", "Cap", "Full Face", "Retro", "Aero" };
        private static readonly string[] Bags =
            { "Red", "Blue", "Green", "Black", "Orange" };
        private static readonly string[] Paints =
            { "Blue", "Red", "Green", "Gold", "White", "Black", "Purple" };

        public override void Refresh()
        {
            SaveData data = Data;
            SetText(titleText, "Customization");
            SetText(cashText, Money(data != null ? data.cash : 0));
            SetText(outfitText, "Outfit: " + (data != null ? data.outfit : "Default"));
            SetText(helmetText, "Helmet: " + (data != null ? data.helmet : "None"));
            SetText(bagText, "Delivery bag: " + (data != null ? data.bag : "Red"));
            SetText(paintText, "Vehicle paint: " + (data != null ? data.paint : "Blue"));
            if (previewImage != null)
                previewImage.color = PaintColor(data != null ? data.paint : "Blue");
            SetText(hintText, "Tap Change to cycle each option. Cosmetics are free.");
        }

        private static Color PaintColor(string paint)
        {
            switch (paint)
            {
                case "Red": return Palette.Warning;
                case "Green": return Palette.Success;
                case "Gold": return Palette.Gold;
                case "White": return Palette.SoftWhite;
                case "Black": return new Color(0.08f, 0.08f, 0.1f);
                case "Purple": return new Color(0.55f, 0.3f, 0.85f);
                default: return Palette.Primary;
            }
        }

        private string Cycle(string[] options, string current)
        {
            int index = System.Array.IndexOf(options, current);
            return options[(index + 1) % options.Length];
        }

        private void ApplyChoice(System.Action<SaveData> apply)
        {
            Click();
            SaveService save = Save;
            if (save != null && save.Data != null)
            {
                apply(save.Data);
                save.Save();
            }
            Refresh();
        }

        public void OnCycleOutfitClicked()
        {
            ApplyChoice(delegate (SaveData data) { data.outfit = Cycle(Outfits, data.outfit); });
        }

        public void OnCycleHelmetClicked()
        {
            ApplyChoice(delegate (SaveData data) { data.helmet = Cycle(Helmets, data.helmet); });
        }

        public void OnCycleBagClicked()
        {
            ApplyChoice(delegate (SaveData data) { data.bag = Cycle(Bags, data.bag); });
        }

        public void OnCyclePaintClicked()
        {
            ApplyChoice(delegate (SaveData data) { data.paint = Cycle(Paints, data.paint); });
        }

        public void OnGarageClicked() { Click(); Go(ScreenId.Garage); }
        public void OnBackClicked() { Click(); GoBack(); }
    }
}
