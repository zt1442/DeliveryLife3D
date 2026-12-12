using System;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>
    /// Settings: volume sliders (0..1), steering sensitivity (0.3..2),
    /// accessibility toggles and graphics quality. Builder wires slider
    /// onValueChanged / toggle onValueChanged persistent listeners to the
    /// On*Changed(float/bool) handlers below. Every change writes SaveData,
    /// applies live (AudioManager volumes / GameBootstrap settings+quality)
    /// and persists via SaveService.
    /// </summary>
    public class SettingsScreen : ScreenPanel
    {
        [Header("Volume sliders 0..1 + value labels")]
        public Slider musicSlider;
        public Text musicValueText;
        public Slider sfxSlider;
        public Text sfxValueText;
        public Slider vehicleSlider;
        public Text vehicleValueText;
        public Slider environmentSlider;
        public Text environmentValueText;
        public Slider voiceSlider;
        public Text voiceValueText;

        [Header("Steering slider 0.3..2 + value label")]
        public Slider steeringSlider;
        public Text steeringValueText;

        [Header("Toggles")]
        public Toggle vibrationToggle;
        public Toggle reducedMotionToggle;
        public Toggle leftHandedToggle;

        [Header("Graphics")]
        public Text titleText;
        public Text qualityText;
        public Text hintText;

        [Header("Polish (builder sets): toggle track sprites")]
        public Sprite toggleOnSprite;
        public Sprite toggleOffSprite;

        private bool _loading;

        public override void Refresh()
        {
            SaveData data = Data;
            SetText(titleText, "Settings");
            SetText(hintText, "Changes apply and save immediately.");
            if (data == null) return;

            _loading = true;
            SetSlider(musicSlider, data.musicVolume, 0f, 1f);
            SetSlider(sfxSlider, data.sfxVolume, 0f, 1f);
            SetSlider(vehicleSlider, data.vehicleVolume, 0f, 1f);
            SetSlider(environmentSlider, data.environmentVolume, 0f, 1f);
            SetSlider(voiceSlider, data.voiceVolume, 0f, 1f);
            SetSlider(steeringSlider, data.steeringSensitivity, 0.3f, 2f);
            if (vibrationToggle != null) vibrationToggle.isOn = data.vibration;
            if (reducedMotionToggle != null) reducedMotionToggle.isOn = data.reducedMotion;
            if (leftHandedToggle != null) leftHandedToggle.isOn = data.leftHanded;
            _loading = false;
            ApplyToggleVisuals();

            RefreshValueLabels(data);
            SetText(qualityText, "Graphics: " + QualityLabel(data.graphicsQuality));
        }

        private static void SetSlider(Slider slider, float value, float min, float max)
        {
            if (slider == null) return;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = Mathf.Clamp(value, min, max);
        }

        private void RefreshValueLabels(SaveData data)
        {
            SetText(musicValueText, Percent(data.musicVolume));
            SetText(sfxValueText, Percent(data.sfxVolume));
            SetText(vehicleValueText, Percent(data.vehicleVolume));
            SetText(environmentValueText, Percent(data.environmentVolume));
            SetText(voiceValueText, Percent(data.voiceVolume));
            SetText(steeringValueText, data.steeringSensitivity.ToString("0.0") + "x");
        }

        private static string Percent(float value)
        {
            return Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
        }

        private static string QualityLabel(int quality)
        {
            switch (Mathf.Clamp(quality, 0, 2))
            {
                case 0: return "Low";
                case 2: return "High";
                default: return "Medium";
            }
        }

        /// <summary>Write + apply + persist after any control change.</summary>
        /// <summary>Swap track sprite + slide knob for each toggle.
        /// Builder authors track as targetGraphic, knob as Background/Knob child.</summary>
        private void ApplyToggleVisuals()
        {
            ApplyToggleVisual(vibrationToggle);
            ApplyToggleVisual(reducedMotionToggle);
            ApplyToggleVisual(leftHandedToggle);
        }

        private void ApplyToggleVisual(Toggle toggle)
        {
            if (toggle == null) return;
            Image track = toggle.targetGraphic as Image;
            if (track != null)
            {
                Sprite sprite = toggle.isOn ? toggleOnSprite : toggleOffSprite;
                if (sprite != null) { track.sprite = sprite; track.color = Color.white; }
            }
            Transform knobTransform = toggle.transform.Find("Background/Knob");
            if (knobTransform != null)
            {
                RectTransform knob = knobTransform as RectTransform;
                if (knob != null)
                    knob.anchoredPosition = new Vector2(toggle.isOn ? 24f : -24f, 0f);
            }
        }

        private void ApplyAndSave()
        {
            ApplyToggleVisuals();
            SaveData data = Data;
            if (data == null) return;
            RefreshValueLabels(data);
            SetText(qualityText, "Graphics: " + QualityLabel(data.graphicsQuality));
            if (Bootstrap != null)
            {
                Bootstrap.SaveSettings();
            }
            else
            {
                if (AudioManager.Instance != null)
                    AudioManager.Instance.SetVolumes(data);
                SaveService save = Save;
                if (save != null) save.Save();
            }
        }

        // -------------------------------------------------- slider handlers
        // Builder: Slider.onValueChanged -> these (dynamic float).

        public void OnMusicVolumeChanged(float value)
        {
            if (_loading || Data == null) return;
            Data.musicVolume = Mathf.Clamp01(value);
            ApplyAndSave();
        }

        public void OnSfxVolumeChanged(float value)
        {
            if (_loading || Data == null) return;
            Data.sfxVolume = Mathf.Clamp01(value);
            ApplyAndSave();
        }

        public void OnVehicleVolumeChanged(float value)
        {
            if (_loading || Data == null) return;
            Data.vehicleVolume = Mathf.Clamp01(value);
            ApplyAndSave();
        }

        public void OnEnvironmentVolumeChanged(float value)
        {
            if (_loading || Data == null) return;
            Data.environmentVolume = Mathf.Clamp01(value);
            ApplyAndSave();
        }

        public void OnVoiceVolumeChanged(float value)
        {
            if (_loading || Data == null) return;
            Data.voiceVolume = Mathf.Clamp01(value);
            ApplyAndSave();
        }

        public void OnSteeringSensitivityChanged(float value)
        {
            if (_loading || Data == null) return;
            Data.steeringSensitivity = Mathf.Clamp(value, 0.3f, 2f);
            ApplyAndSave();
        }

        // -------------------------------------------------- toggle handlers
        // Builder: Toggle.onValueChanged -> these (dynamic bool).

        public void OnVibrationChanged(bool value)
        {
            if (_loading || Data == null) return;
            Data.vibration = value;
            ApplyAndSave();
        }

        public void OnReducedMotionChanged(bool value)
        {
            if (_loading || Data == null) return;
            Data.reducedMotion = value;
            ApplyAndSave();
        }

        public void OnLeftHandedChanged(bool value)
        {
            if (_loading || Data == null) return;
            Data.leftHanded = value;
            ApplyAndSave();
        }

        // -------------------------------------------------- buttons

        public void OnCycleQualityClicked()
        {
            Click();
            SaveData data = Data;
            if (data == null) return;
            int next = (Mathf.Clamp(data.graphicsQuality, 0, 2) + 1) % 3;
            if (Bootstrap != null)
            {
                Bootstrap.SetQuality(next);
            }
            else
            {
                data.graphicsQuality = next;
                SaveService save = Save;
                if (save != null) save.Save();
            }
            SetText(qualityText, "Graphics: " + QualityLabel(next));
            Notify("Graphics quality: " + QualityLabel(next));
        }

        public void OnResetSaveClicked()
        {
            Click();
            UIManager.Confirm("Reset all progress?",
                "Cash, vehicles, upgrades, employees and achievements " +
                "will be erased. Settings return to defaults.",
                "Erase Everything", "Keep Progress",
                delegate
                {
                    SaveService save = Save;
                    if (save != null) save.ResetAll();
                    if (Bootstrap != null)
                    {
                        Bootstrap.ApplySettings();
                        Bootstrap.SelectVehicle(VehicleType.Bicycle);
                        Bootstrap.ReturnToMainMenu();
                    }
                    else
                    {
                        Go(ScreenId.MainMenu);
                    }
                    if (UIManager.Instance != null)
                        UIManager.Instance.ClearNotifications();
                }, null);
        }

        public void OnBackClicked() { Click(); GoBack(); }
    }
}
