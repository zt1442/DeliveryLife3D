using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DeliveryLife.EditorTools
{
    public static partial class SceneBuilder
    {
        static Font uiFont;
        static Font UiFont
        {
            get
            {
                if (uiFont == null)
                {
                    uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return uiFont;
            }
        }

        static readonly Color ColPrimary = Palette.Primary;
        static readonly Color ColSuccess = Palette.Success;
        static readonly Color ColGold = Palette.Gold;
        static readonly Color ColWarning = Palette.Warning;
        static readonly Color ColNavy = Palette.Navy;
        static readonly Color ColSoft = Palette.SoftWhite;

        // ---------------------------------------------------------- row prefab
        static void BuildRowPrefab()
        {
            var root = new GameObject("UiRow", typeof(RectTransform));
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(900f, 72f);
            var img = root.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.92f);
            var layout = root.AddComponent<LayoutElement>();
            layout.preferredHeight = 72f;
            layout.minHeight = 72f;

            var title = MakeText(root.transform, "TitleText", "Title", 30, ColNavy, true,
                TextAnchor.MiddleLeft);
            Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 12f), new Vector2(460f, 40f));
            var sub = MakeText(root.transform, "SubtitleText", "Subtitle", 22,
                new Color(0.35f, 0.4f, 0.48f), false, TextAnchor.MiddleLeft);
            Place(sub.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, -18f), new Vector2(460f, 32f));
            var value = MakeText(root.transform, "ValueText", "$0", 28, ColPrimary, true,
                TextAnchor.MiddleRight);
            Place(value.rectTransform, new Vector2(1f, 0.5f), new Vector2(-230f, 0f), new Vector2(200f, 44f));
            var button = MakeButton(root.transform, "ActionButton", "Action", ColPrimary);
            Place(button.GetComponent<RectTransform>(), new Vector2(1f, 0.5f),
                new Vector2(-105f, 0f), new Vector2(180f, 52f));
            SavePrefab(root, "UiRow");
        }

        // ---------------------------------------------------------- UI helpers
        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt, float pad = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad);
        }

        static Text MakeText(Transform parent, string name, string content, int size,
            Color color, bool bold, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = UiFont;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static Image MakeImage(Transform parent, string name, Color color, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        static Button MakeButton(Transform parent, string name, string label, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            var button = go.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.18f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.18f);
            colors.disabledColor = new Color(0.6f, 0.63f, 0.68f, 0.7f);
            button.colors = colors;
            var text = MakeText(go.transform, "Text", label, 28, Color.white, true);
            Stretch(text.rectTransform, 6f);
            return button;
        }

        static Slider MakeSlider(Transform parent, string name, float min, float max,
            float value, bool interactable)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var bg = MakeImage(go.transform, "Background", new Color(0.82f, 0.86f, 0.92f));
            Stretch(bg.rectTransform);
            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            Stretch(fillArea.GetComponent<RectTransform>(), 4f);
            var fill = MakeImage(fillArea.transform, "Fill", ColPrimary);
            Stretch(fill.rectTransform);
            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            Stretch(handleArea.GetComponent<RectTransform>(), 10f);
            var handle = MakeImage(handleArea.transform, "Handle", ColNavy, true);
            Place(handle.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(28f, 36f));
            var slider = go.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min; slider.maxValue = max; slider.value = value;
            slider.interactable = interactable;
            return slider;
        }

        static Toggle MakeToggle(Transform parent, string name, string label, bool isOn)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var box = MakeImage(go.transform, "Background", Color.white, true);
            Place(box.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(40f, 40f));
            var check = MakeImage(box.transform, "Checkmark", ColSuccess);
            Stretch(check.rectTransform, 7f);
            var text = MakeText(go.transform, "Label", label, 27, ColNavy, true, TextAnchor.MiddleLeft);
            Place(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(210f, 0f), new Vector2(330f, 44f));
            var toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = check;
            toggle.isOn = isOn;
            return toggle;
        }

        static InputField MakeInput(Transform parent, string name, string placeholder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Color.white;
            var text = MakeText(go.transform, "Text", "", 28, ColNavy, false, TextAnchor.MiddleLeft);
            Stretch(text.rectTransform, 12f);
            var ph = MakeText(go.transform, "Placeholder", placeholder, 28,
                new Color(0.55f, 0.6f, 0.68f), false, TextAnchor.MiddleLeft);
            Stretch(ph.rectTransform, 12f);
            var input = go.AddComponent<InputField>();
            input.targetGraphic = img;
            input.textComponent = text;
            input.placeholder = ph;
            input.text = "";
            return input;
        }

        static string Prettify(string name)
        {
            string s = name;
            if (s.StartsWith("On")) s = s.Substring(2);
            if (s.EndsWith("Clicked")) s = s.Substring(0, s.Length - 7);
            if (s.EndsWith("Text")) s = s.Substring(0, s.Length - 4);
            if (s.EndsWith("Button")) s = s.Substring(0, s.Length - 6);
            var chars = new List<char>();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1])) chars.Add(' ');
                chars.Add(i == 0 ? char.ToUpper(s[i]) : s[i]);
            }
            return new string(chars.ToArray());
        }

        // ---------------------------------------------------------- screens table
        struct ScreenDef
        {
            public ScreenId id; public Type type; public string title; public bool modal;
            public ScreenDef(ScreenId id, Type type, string title, bool modal = false)
            { this.id = id; this.type = type; this.title = title; this.modal = modal; }
        }

        static ScreenDef[] ScreenDefs()
        {
            return new[]
            {
                new ScreenDef(ScreenId.Splash, typeof(SplashScreen), "Delivery Life 3D"),
                new ScreenDef(ScreenId.Loading, typeof(LoadingScreen), "Delivery Life 3D"),
                new ScreenDef(ScreenId.MainMenu, typeof(MainMenuScreen), "Delivery Life 3D"),
                new ScreenDef(ScreenId.NewGame, typeof(NewGameScreen), "New Game"),
                new ScreenDef(ScreenId.Tutorial, typeof(TutorialScreen), "Tutorial"),
                new ScreenDef(ScreenId.Hud, typeof(HudController), "HUD"),
                new ScreenDef(ScreenId.Phone, typeof(PhoneScreen), "Orders"),
                new ScreenDef(ScreenId.OrderDetails, typeof(OrderDetailsScreen), "Order Details", true),
                new ScreenDef(ScreenId.Pickup, typeof(PickupScreen), "Pickup", true),
                new ScreenDef(ScreenId.Handover, typeof(HandoverScreen), "Handover", true),
                new ScreenDef(ScreenId.Success, typeof(SuccessScreen), "Delivery Complete!", true),
                new ScreenDef(ScreenId.Failure, typeof(FailureScreen), "Delivery Failed", true),
                new ScreenDef(ScreenId.CityMap, typeof(CityMapScreen), "City Map"),
                new ScreenDef(ScreenId.Garage, typeof(GarageScreen), "Garage"),
                new ScreenDef(ScreenId.VehicleShop, typeof(VehicleShopScreen), "Vehicle Shop"),
                new ScreenDef(ScreenId.Upgrades, typeof(UpgradesScreen), "Upgrades"),
                new ScreenDef(ScreenId.Customization, typeof(CustomizationScreen), "Customization"),
                new ScreenDef(ScreenId.Profile, typeof(ProfileScreen), "Profile"),
                new ScreenDef(ScreenId.Missions, typeof(MissionsScreen), "Missions"),
                new ScreenDef(ScreenId.Achievements, typeof(AchievementsScreen), "Achievements"),
                new ScreenDef(ScreenId.LevelUp, typeof(LevelUpScreen), "Level Up!", true),
                new ScreenDef(ScreenId.DistrictUnlock, typeof(DistrictUnlockScreen), "Unlock District"),
                new ScreenDef(ScreenId.Headquarters, typeof(HeadquartersScreen), "Headquarters"),
                new ScreenDef(ScreenId.Employees, typeof(EmployeesScreen), "Employees"),
                new ScreenDef(ScreenId.BusinessUpgrades, typeof(BusinessUpgradesScreen), "Business Upgrades"),
                new ScreenDef(ScreenId.DroneManagement, typeof(DroneManagementScreen), "Drone Management"),
                new ScreenDef(ScreenId.PassiveEarnings, typeof(PassiveEarningsScreen), "While You Were Away", true),
                new ScreenDef(ScreenId.Notifications, typeof(NotificationsScreen), "Notifications"),
                new ScreenDef(ScreenId.Pause, typeof(PauseScreen), "Paused", true),
                new ScreenDef(ScreenId.Settings, typeof(SettingsScreen), "Settings"),
                new ScreenDef(ScreenId.Help, typeof(HelpScreen), "Help"),
                new ScreenDef(ScreenId.Confirmation, typeof(ConfirmationScreen), "Are you sure?", true),
                new ScreenDef(ScreenId.SaveRecovery, typeof(SaveRecoveryScreen), "Save Recovered", true),
                new ScreenDef(ScreenId.Credits, typeof(CreditsScreen), "Credits"),
            };
        }

        static UIManager BuildUi()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var managerGo = new GameObject("UIManager");
            var manager = managerGo.AddComponent<UIManager>();
            manager.screens = new List<ScreenPanel>();

            foreach (var def in ScreenDefs())
            {
                var panel = def.id == ScreenId.Hud
                    ? BuildHud(canvasGo.transform, def)
                    : BuildScreen(canvasGo.transform, def);
                manager.screens.Add(panel);
            }
            Debug.Log("[SceneBuilder] UI screens built: " + manager.screens.Count);
            return manager;
        }

        static ScreenPanel CreateScreenRoot(Transform canvas, ScreenDef def, bool transparent)
        {
            var go = new GameObject("Screen_" + def.id, typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            Stretch(go.GetComponent<RectTransform>());
            var bg = go.AddComponent<Image>();
            bg.color = transparent
                ? new Color(0f, 0f, 0f, 0f)
                : new Color(ColNavy.r, ColNavy.g, ColNavy.b, def.modal ? 0.62f : 0.88f);
            bg.raycastTarget = !transparent;
            var group = go.AddComponent<CanvasGroup>();
            var panel = (ScreenPanel)go.AddComponent(def.type);
            panel.id = def.id;
            panel.group = group;
            panel.isModal = def.modal;
            return panel;
        }

        // Generic screen: panel + title + reflected fields + handler buttons.
        static ScreenPanel BuildScreen(Transform canvas, ScreenDef def)
        {
            var panel = CreateScreenRoot(canvas, def, false);
            bool big = def.id == ScreenId.MainMenu || def.id == ScreenId.Settings ||
                       def.id == ScreenId.Profile;
            float panelW = big ? 1500f : 1100f;
            float panelH = big ? 920f : 760f;
            var panelImg = MakeImage(panel.transform, "Panel",
                new Color(ColSoft.r, ColSoft.g, ColSoft.b, 0.98f), true);
            Place(panelImg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(panelW, panelH));
            var header = MakeImage(panelImg.transform, "Header", ColPrimary);
            Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -55f),
                new Vector2(panelW, 110f));
            var accent = MakeImage(panelImg.transform, "Accent", ColGold);
            Place(accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -116f),
                new Vector2(panelW, 12f));

            var fields = panel.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
            var content = new List<RectTransform>();
            var fieldButtons = new Dictionary<string, Button>();
            var controls = new Dictionary<string, Component>();
            Transform listRoot = null;
            RectTransform emptyTextRt = null;

            // Title first (in header).
            foreach (var f in fields)
            {
                if (f.Name != "titleText") continue;
                var t = MakeText(header.transform, "TitleText", def.title, 52, Color.white, true);
                Stretch(t.rectTransform, 10f);
                f.SetValue(panel, t);
            }

            // Pass 1: non-text fields that need containers / assignments.
            foreach (var f in fields)
            {
                if (f.Name == "id" || f.Name == "group" || f.Name == "isModal" ||
                    f.Name == "titleText") continue;
                Type ft = f.FieldType;
                if (ft == typeof(List<VehicleConfig>))
                    f.SetValue(panel, new List<VehicleConfig>(vehicleConfigs));
                else if (ft == typeof(List<DistrictConfig>))
                    f.SetValue(panel, new List<DistrictConfig>(districtConfigs));
                else if (ft == typeof(GameObject) && f.Name == "rowPrefab")
                    f.SetValue(panel, Prefabs["UiRow"]);
                else if (ft == typeof(Transform) && f.Name == "listRoot")
                {
                    listRoot = MakeScrollList(panelImg.transform);
                    f.SetValue(panel, listRoot);
                }
                else if (ft == typeof(Button))
                {
                    var b = MakeButton(panelImg.transform, Prettify(f.Name) + "Button",
                        Prettify(f.Name), ButtonColor(f.Name));
                    f.SetValue(panel, b);
                    fieldButtons[f.Name] = b;
                }
            }

            // Pass 2: visible content fields in declaration order.
            foreach (var f in fields)
            {
                if (f.Name == "id" || f.Name == "group" || f.Name == "isModal" ||
                    f.Name == "titleText") continue;
                Type ft = f.FieldType;
                if (ft == typeof(Text))
                {
                    bool bigText = f.Name.Contains("body") || f.Name.Contains("unlocks") ||
                                   f.Name.Contains("warning") || f.Name.Contains("controls");
                    var t = MakeText(panelImg.transform, Prettify(f.Name), Prettify(f.Name),
                        bigText ? 27 : 30, ColNavy, f.Name.Contains("netPayout") ||
                        f.Name.Contains("amount"), TextAnchor.MiddleCenter);
                    t.rectTransform.sizeDelta = new Vector2(panelW * 0.44f, bigText ? 150f : 46f);
                    f.SetValue(panel, t);
                    content.Add(t.rectTransform);
                    if (f.Name == "emptyText") emptyTextRt = t.rectTransform;
                }
                else if (ft == typeof(Slider))
                {
                    float min = 0f, max = 1f, val = 0.8f; bool interact = true;
                    if (f.Name == "xpSlider") { max = 500f; val = 0f; interact = false; }
                    else if (f.Name == "progressSlider") { val = 0f; interact = false; }
                    else if (f.Name == "batterySlider") { max = 100f; val = 100f; interact = false; }
                    else if (f.Name == "steeringSlider") { min = 0.3f; max = 2f; val = 1f; }
                    var row = MakeLabeledRow(panelImg.transform, Prettify(f.Name.Replace("Slider", "")));
                    var slider = MakeSlider(row, f.Name, min, max, val, interact);
                    Place(slider.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                        new Vector2(70f, 0f), new Vector2(panelW * 0.30f, 34f));
                    f.SetValue(panel, slider);
                    controls[f.Name] = slider;
                    content.Add(row.GetComponent<RectTransform>());
                }
                else if (ft == typeof(Toggle))
                {
                    var toggle = MakeToggle(panelImg.transform, f.Name,
                        Prettify(f.Name.Replace("Toggle", "")), f.Name == "vibrationToggle");
                    toggle.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 48f);
                    f.SetValue(panel, toggle);
                    controls[f.Name] = toggle;
                    content.Add(toggle.GetComponent<RectTransform>());
                }
                else if (ft == typeof(InputField))
                {
                    var input = MakeInput(panelImg.transform, f.Name, "Courier name");
                    input.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 58f);
                    f.SetValue(panel, input);
                    content.Add(input.GetComponent<RectTransform>());
                }
                else if (ft == typeof(RawImage))
                {
                    var go = new GameObject(f.Name, typeof(RectTransform));
                    go.transform.SetParent(panelImg.transform, false);
                    var raw = go.AddComponent<RawImage>();
                    raw.texture = minimapRT;
                    raw.raycastTarget = false;
                    raw.rectTransform.sizeDelta = new Vector2(520f, 340f);
                    f.SetValue(panel, raw);
                    content.Add(raw.rectTransform);
                }
                else if (ft == typeof(Image))
                {
                    var img = MakeImage(panelImg.transform, f.Name, ColPrimary);
                    img.rectTransform.sizeDelta = new Vector2(300f, 180f);
                    f.SetValue(panel, img);
                    content.Add(img.rectTransform);
                }
            }

            // Handler buttons (reuse field buttons where they match).
            var buttons = new List<Button>(fieldButtons.Values);
            var methods = panel.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance);
            foreach (var m in methods)
            {
                if (!m.Name.StartsWith("On") || m.ReturnType != typeof(void)) continue;
                if (m.DeclaringType == typeof(ScreenPanel) || m.DeclaringType == typeof(object) ||
                    m.DeclaringType == typeof(MonoBehaviour) || m.DeclaringType == typeof(Component))
                    continue;
                var ps = m.GetParameters();
                if (ps.Length == 0 && m.Name.EndsWith("Clicked"))
                {
                    Button button = FindFieldButton(fieldButtons, m.Name);
                    if (button == null)
                    {
                        button = MakeButton(panelImg.transform, Prettify(m.Name) + "Button",
                            ButtonLabel(m.Name), ButtonColor(m.Name));
                        buttons.Add(button);
                    }
                    else
                    {
                        var label = button.GetComponentInChildren<Text>();
                        if (label != null && string.IsNullOrEmpty(label.text))
                            label.text = ButtonLabel(m.Name);
                    }
                    var action = (UnityAction)Delegate.CreateDelegate(typeof(UnityAction), panel, m);
                    UnityEventTools.AddPersistentListener(button.onClick, action);
                }
                else if (ps.Length == 1 && m.Name.EndsWith("Changed"))
                {
                    WireChanged(panel, m, controls);
                }
            }

            LayoutScreen(panelImg.rectTransform, panelW, panelH, content, buttons,
                listRoot, emptyTextRt);
            return panel;
        }

        static Transform MakeLabeledRow(Transform parent, string label)
        {
            var go = new GameObject(label + "Row", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(640f, 52f);
            var text = MakeText(go.transform, "Label", label, 27, ColNavy, true, TextAnchor.MiddleLeft);
            Place(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f, 0f),
                new Vector2(220f, 44f));
            return go.transform;
        }

        static Transform MakeScrollList(Transform parent)
        {
            var scrollGo = new GameObject("ScrollView", typeof(RectTransform));
            scrollGo.transform.SetParent(parent, false);
            var bg = scrollGo.AddComponent<Image>();
            bg.color = new Color(0.9f, 0.93f, 0.97f, 0.9f);
            var viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(scrollGo.transform, false);
            Stretch(viewport.GetComponent<RectTransform>());
            var vimg = viewport.AddComponent<Image>();
            vimg.color = new Color(1f, 1f, 1f, 0.01f);
            viewport.AddComponent<Mask>().showMaskGraphic = false;
            var content = new GameObject("ListRoot", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var crt = content.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f); crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = new Vector2(8f, 0f); crt.offsetMax = new Vector2(-8f, 0f);
            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = crt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return content.transform;
        }

        static Button FindFieldButton(Dictionary<string, Button> fieldButtons, string method)
        {
            string handler = method.Substring(2, method.Length - 2 - 7); // strip On/Clicked
            foreach (var kv in fieldButtons)
            {
                string fieldBase = kv.Key.Replace("Button", "");
                if (string.Equals(fieldBase, handler, StringComparison.OrdinalIgnoreCase) ||
                    handler.StartsWith(fieldBase, StringComparison.OrdinalIgnoreCase) ||
                    fieldBase.StartsWith(handler, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
            return null;
        }

        static void WireChanged(ScreenPanel panel, MethodInfo method,
            Dictionary<string, Component> controls)
        {
            // OnMusicVolumeChanged -> musicSlider, OnVibrationChanged -> vibrationToggle...
            string core = method.Name.Substring(2, method.Name.Length - 2 - 7);
            Component control = null;
            foreach (var kv in controls)
            {
                string fieldCore = kv.Key.Replace("Slider", "").Replace("Toggle", "");
                if (core.StartsWith(fieldCore, StringComparison.OrdinalIgnoreCase) ||
                    fieldCore.StartsWith(core, StringComparison.OrdinalIgnoreCase) ||
                    core.IndexOf(fieldCore, StringComparison.OrdinalIgnoreCase) >= 0)
                { control = kv.Value; break; }
            }
            if (control == null)
            {
                Debug.LogWarning("[SceneBuilder] No control for " + panel.GetType().Name +
                                 "." + method.Name);
                return;
            }
            var paramType = method.GetParameters()[0].ParameterType;
            if (paramType == typeof(float) && control is Slider)
            {
                var action = (UnityAction<float>)Delegate.CreateDelegate(
                    typeof(UnityAction<float>), panel, method);
                UnityEventTools.AddPersistentListener(((Slider)control).onValueChanged, action);
            }
            else if (paramType == typeof(bool) && control is Toggle)
            {
                var action = (UnityAction<bool>)Delegate.CreateDelegate(
                    typeof(UnityAction<bool>), panel, method);
                UnityEventTools.AddPersistentListener(((Toggle)control).onValueChanged, action);
            }
        }

        static Color ButtonColor(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("back") || n.Contains("close") || n.Contains("cancel") ||
                n.Contains("decline") || n.Contains("quit") || n.Contains("reset"))
                return new Color(0.45f, 0.5f, 0.58f);
            if (n.Contains("play") || n.Contains("accept") || n.Contains("confirm") ||
                n.Contains("continue") || n.Contains("start") || n.Contains("collect") ||
                n.Contains("unlock") || n.Contains("hire") || n.Contains("upgrade") ||
                n.Contains("dispatch"))
                return ColSuccess;
            return ColPrimary;
        }

        static string ButtonLabel(string method)
        {
            string label = Prettify(method);
            if (label == "Splash Tap") return "Tap to Start";
            if (label == "Cycle Quality") return "Graphics Quality";
            return label;
        }

        static void LayoutScreen(RectTransform panel, float panelW, float panelH,
            List<RectTransform> content, List<Button> buttons, Transform listRoot,
            RectTransform emptyText)
        {
            float top = panelH * 0.5f - 150f;
            int cols = buttons.Count > 6 ? 4 : buttons.Count > 3 ? 3 :
                       buttons.Count > 1 ? 2 : 1;
            if (buttons.Count > 12) cols = 5;
            int rows = buttons.Count == 0 ? 0 : Mathf.CeilToInt(buttons.Count / (float)cols);
            float btnH = 64f, btnGap = 14f;
            float btnAreaH = rows == 0 ? 0f : rows * (btnH + btnGap) + 26f;
            float bottom = -panelH * 0.5f + btnAreaH;
            float btnW = Mathf.Min(340f, (panelW - 80f - (cols - 1) * btnGap) / cols);
            for (int i = 0; i < buttons.Count; i++)
            {
                int col = i % cols, row = i / cols;
                float x = (col - (cols - 1) * 0.5f) * (btnW + btnGap);
                float y = -panelH * 0.5f + 26f + btnH * 0.5f + (rows - 1 - row) * (btnH + btnGap);
                Place(buttons[i].GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                    new Vector2(x, y), new Vector2(btnW, btnH));
            }

            float contentTop = top;
            float contentBottom = bottom + 16f;
            if (listRoot != null)
            {
                var scrollRt = listRoot.parent.parent.GetComponent<RectTransform>();
                float listH = Mathf.Max(180f, (contentTop - contentBottom) * 0.58f);
                Place(scrollRt, new Vector2(0.5f, 0.5f),
                    new Vector2(0f, contentBottom + listH * 0.5f),
                    new Vector2(panelW - 90f, listH));
                if (emptyText != null)
                {
                    Place(emptyText, new Vector2(0.5f, 0.5f),
                        new Vector2(0f, contentBottom + listH * 0.5f),
                        new Vector2(500f, 46f));
                    content.Remove(emptyText);
                }
                contentBottom = contentBottom + listH + 14f;
            }

            int contentCols = content.Count > 5 ? 2 : 1;
            int contentRows = Mathf.Max(1, Mathf.CeilToInt(content.Count / (float)contentCols));
            float availH = Mathf.Max(60f, contentTop - contentBottom);
            float rowH = Mathf.Min(58f, availH / contentRows);
            for (int i = 0; i < content.Count; i++)
            {
                int col = i % contentCols, row = i / contentCols;
                float x = contentCols == 1 ? 0f : (col == 0 ? -panelW * 0.25f : panelW * 0.25f);
                float y = contentTop - rowH * (row + 0.5f);
                var rt = content[i];
                Vector2 size = rt.sizeDelta;
                if (size.y > rowH && content.Count > 4) size.y = Mathf.Max(rowH, size.y * 0.6f);
                Place(rt, new Vector2(0.5f, 0.5f), new Vector2(x, y), size);
            }
        }

        // ---------------------------------------------------------- HUD (custom)
        static ScreenPanel BuildHud(Transform canvas, ScreenDef def)
        {
            var panel = (HudController)CreateScreenRoot(canvas, def, true);
            panel.input = inputReader;
            panel.vehicle = vehicleController;

            // Top-left status card.
            var card = MakeImage(panel.transform, "StatusCard",
                new Color(ColNavy.r, ColNavy.g, ColNavy.b, 0.78f));
            Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(230f, -105f),
                new Vector2(420f, 180f));
            panel.cashText = HudText(card.transform, "CashText", "$0", 40, ColGold,
                new Vector2(-95f, 58f), new Vector2(210f, 52f), TextAnchor.MiddleLeft);
            panel.levelText = HudText(card.transform, "LevelText", "Level 1", 30, Color.white,
                new Vector2(115f, 58f), new Vector2(190f, 44f), TextAnchor.MiddleRight);
            panel.xpSlider = MakeSlider(card.transform, "XpSlider", 0f, 500f, 0f, false);
            Place(panel.xpSlider.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 14f), new Vector2(380f, 26f));
            panel.xpText = HudText(card.transform, "XpText", "0 / 500 XP", 24, Color.white,
                new Vector2(-95f, -28f), new Vector2(210f, 36f), TextAnchor.MiddleLeft);
            panel.vehicleText = HudText(card.transform, "VehicleText", "Bicycle", 26, ColGold,
                new Vector2(115f, -28f), new Vector2(190f, 36f), TextAnchor.MiddleRight);
            panel.packageText = HudText(card.transform, "PackageText", "No package", 24, Color.white,
                new Vector2(0f, -66f), new Vector2(380f, 36f), TextAnchor.MiddleLeft);

            // Top-centre objective card.
            var obj = MakeImage(panel.transform, "ObjectiveCard",
                new Color(ColNavy.r, ColNavy.g, ColNavy.b, 0.78f));
            Place(obj.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -85f),
                new Vector2(680f, 140f));
            panel.timerText = HudText(obj.transform, "TimerText", "--:--", 46, Color.white,
                new Vector2(-235f, 0f), new Vector2(190f, 90f), TextAnchor.MiddleCenter);
            panel.objectiveText = HudText(obj.transform, "ObjectiveText", "Waiting for orders...",
                29, Color.white, new Vector2(95f, 26f), new Vector2(460f, 64f), TextAnchor.MiddleLeft);
            panel.distanceText = HudText(obj.transform, "DistanceText", "", 26, ColGold,
                new Vector2(95f, -34f), new Vector2(460f, 40f), TextAnchor.MiddleLeft);

            // Top-right minimap + arrow.
            var mapFrame = MakeImage(panel.transform, "MinimapFrame",
                new Color(ColNavy.r, ColNavy.g, ColNavy.b, 0.85f));
            Place(mapFrame.rectTransform, new Vector2(1f, 1f), new Vector2(-165f, -165f),
                new Vector2(300f, 300f));
            var rawGo = new GameObject("MinimapImage", typeof(RectTransform));
            rawGo.transform.SetParent(mapFrame.transform, false);
            panel.minimapImage = rawGo.AddComponent<RawImage>();
            panel.minimapImage.texture = minimapRT;
            panel.minimapImage.raycastTarget = false;
            Stretch(panel.minimapImage.rectTransform, 10f);
            var arrowImg = MakeImage(mapFrame.transform, "MinimapPlayerArrow", ColGold);
            Place(arrowImg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(26f, 38f));
            panel.minimapPlayerArrow = arrowImg.rectTransform;

            // Icon buttons under minimap.
            HudButton(panel, "Pause", new Vector2(1f, 1f), new Vector2(-420f, -70f), panel.OnPauseClicked);
            HudButton(panel, "Phone", new Vector2(1f, 1f), new Vector2(-420f, -150f), panel.OnPhoneClicked);
            HudButton(panel, "Map", new Vector2(1f, 1f), new Vector2(-420f, -230f), panel.OnMapClicked);
            HudButton(panel, "Alerts", new Vector2(1f, 1f), new Vector2(-420f, -310f), panel.OnNotificationsClicked);
            HudButton(panel, "Camera", new Vector2(1f, 1f), new Vector2(-420f, -390f), panel.OnRecenterClicked);

            // Speed bottom-centre.
            var speedCard = MakeImage(panel.transform, "SpeedCard",
                new Color(ColNavy.r, ColNavy.g, ColNavy.b, 0.78f));
            Place(speedCard.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 80f),
                new Vector2(340f, 120f));
            panel.speedText = HudText(speedCard.transform, "SpeedText", "0 km/h", 44, Color.white,
                new Vector2(0f, 22f), new Vector2(320f, 56f), TextAnchor.MiddleCenter);
            panel.speedLimitText = HudText(speedCard.transform, "SpeedLimitText", "Limit 30 km/h",
                24, ColGold, new Vector2(0f, -32f), new Vector2(320f, 36f), TextAnchor.MiddleCenter);

            // Toasts + prompts.
            panel.violationToast = Toast(panel.transform, "ViolationToast", ColWarning,
                new Vector2(0.5f, 1f), new Vector2(0f, -205f), out panel.violationToastText);
            panel.notificationToast = Toast(panel.transform, "NotificationToast", ColPrimary,
                new Vector2(0.5f, 1f), new Vector2(0f, -275f), out panel.notificationToastText);
            panel.interactPrompt = Toast(panel.transform, "InteractPrompt", ColSuccess,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -190f), out panel.interactPromptText);

            // Offer banner.
            var banner = MakeImage(panel.transform, "OfferBanner",
                new Color(ColNavy.r, ColNavy.g, ColNavy.b, 0.92f), true);
            Place(banner.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 250f),
                new Vector2(860f, 170f));
            panel.offerBanner = banner.gameObject;
            panel.offerBannerText = HudText(banner.transform, "OfferBannerText", "New order",
                30, Color.white, new Vector2(0f, 42f), new Vector2(820f, 70f), TextAnchor.MiddleCenter);
            BannerButton(banner.transform, "Accept", -270f, ColSuccess, panel.OnAcceptOfferClicked);
            BannerButton(banner.transform, "View", 0f, ColPrimary, panel.OnViewOfferClicked);
            BannerButton(banner.transform, "Decline", 270f, ColWarning, panel.OnDeclineOfferClicked);

            // Touch controls.
            var touchRoot = new GameObject("TouchControls", typeof(RectTransform));
            touchRoot.transform.SetParent(panel.transform, false);
            Stretch(touchRoot.GetComponent<RectTransform>());
            panel.touchControlsRoot = touchRoot;

            var left = new GameObject("LeftControls", typeof(RectTransform));
            left.transform.SetParent(touchRoot.transform, false);
            Place(left.GetComponent<RectTransform>(), new Vector2(0f, 0f),
                new Vector2(210f, 210f), new Vector2(380f, 380f));
            panel.leftControls = left.GetComponent<RectTransform>();

            var joyBg = MakeImage(left.transform, "Joystick", new Color(1f, 1f, 1f, 0.28f), true);
            Place(joyBg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 300f));
            var joyHandle = MakeImage(joyBg.transform, "Handle",
                new Color(ColPrimary.r, ColPrimary.g, ColPrimary.b, 0.9f), true);
            Place(joyHandle.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f));
            var joystick = joyBg.gameObject.AddComponent<VirtualJoystick>();
            joystick.background = joyBg.rectTransform;
            joystick.handle = joyHandle.rectTransform;
            joystick.input = inputReader;
            joystick.radius = 95f;
            joystick.deadZone = 0.12f;
            joystick.controlsSteer = true;
            joystick.controlsThrottle = true;
            panel.joystick = joystick;

            var right = new GameObject("RightControls", typeof(RectTransform));
            right.transform.SetParent(touchRoot.transform, false);
            Place(right.GetComponent<RectTransform>(), new Vector2(1f, 0f),
                new Vector2(-230f, 220f), new Vector2(420f, 420f));
            panel.rightControls = right.GetComponent<RectTransform>();

            TouchBtn(right.transform, "Gas", "Throttle", new Vector2(110f, 130f), 150f, ColSuccess);
            TouchBtn(right.transform, "Reverse", "Reverse", new Vector2(110f, -40f), 130f, ColGold);
            TouchBtn(right.transform, "Brake", "Brake", new Vector2(-95f, -40f), 130f, ColWarning);
            TouchBtn(right.transform, "Horn", "Horn", new Vector2(-95f, 130f), 110f, ColPrimary);

            // Interact authored button (persistent listener).
            var interact = MakeButton(panel.transform, "InteractButton", "Interact", ColSuccess);
            Place(interact.GetComponent<RectTransform>(), new Vector2(1f, 0f),
                new Vector2(-230f, 480f), new Vector2(280f, 84f));
            UnityEventTools.AddPersistentListener(interact.onClick,
                new UnityAction(panel.OnInteractClicked));

            panel.violationToast.SetActive(false);
            panel.notificationToast.SetActive(false);
            panel.interactPrompt.SetActive(false);
            panel.offerBanner.SetActive(false);
            return panel;
        }

        static Text HudText(Transform parent, string name, string content, int size, Color color,
            Vector2 pos, Vector2 sizeDelta, TextAnchor align)
        {
            var t = MakeText(parent, name, content, size, color, true, align);
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), pos, sizeDelta);
            return t;
        }

        static void HudButton(HudController panel, string label, Vector2 anchor, Vector2 pos,
            UnityAction handler)
        {
            var b = MakeButton(panel.transform, label + "Button", label, ColPrimary);
            Place(b.GetComponent<RectTransform>(), anchor, pos, new Vector2(150f, 64f));
            UnityEventTools.AddPersistentListener(b.onClick, handler);
        }

        static void BannerButton(Transform parent, string label, float x, Color color,
            UnityAction handler)
        {
            var b = MakeButton(parent, label + "Button", label, color);
            Place(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(x, -42f), new Vector2(240f, 64f));
            UnityEventTools.AddPersistentListener(b.onClick, handler);
        }

        static GameObject Toast(Transform parent, string name, Color color, Vector2 anchor,
            Vector2 pos, out Text text)
        {
            var img = MakeImage(parent, name, new Color(color.r, color.g, color.b, 0.92f));
            Place(img.rectTransform, anchor, pos, new Vector2(720f, 62f));
            text = MakeText(img.transform, name + "Text", "", 28, Color.white, true);
            Stretch(text.rectTransform, 10f);
            return img.gameObject;
        }

        static void TouchBtn(Transform parent, string label, string action, Vector2 pos,
            float size, Color color)
        {
            var img = MakeImage(parent, label + "TouchButton",
                new Color(color.r, color.g, color.b, 0.88f), true);
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            var text = MakeText(img.transform, "Text", label, 28, Color.white, true);
            Stretch(text.rectTransform, 6f);
            var touch = img.gameObject.AddComponent<TouchButton>();
            touch.action = action;
            touch.input = inputReader;
            touch.buttonImage = img;
            touch.normalColor = img.color;
            touch.pressedColor = Color.Lerp(color, Color.white, 0.35f);
        }
    }
}
