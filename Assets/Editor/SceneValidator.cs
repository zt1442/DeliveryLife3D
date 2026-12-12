using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife.EditorTools
{
    public static class SceneValidator
    {
        static int passed, failed;
        static readonly List<string> failures = new List<string>();

        static void Check(bool ok, string name)
        {
            if (ok) { passed++; Debug.Log("[Validator] PASS " + name); }
            else { failed++; failures.Add(name); Debug.LogError("[Validator] FAIL " + name); }
        }

        [MenuItem("Delivery Life/Validate Scene")]
        public static void Validate()
        {
            passed = 0; failed = 0; failures.Clear();
            try
            {
                var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneBuilder.ScenePath);
                Check(sceneAsset != null, "scene asset exists");
                if (sceneAsset == null) { Finish(); return; }
                EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);

                // Services present exactly once.
                Check(Count<SaveService>() == 1, "SaveService present");
                Check(Count<EconomyService>() == 1, "EconomyService present");
                Check(Count<OrderManager>() == 1, "OrderManager present");
                Check(Count<ViolationTracker>() == 1, "ViolationTracker present");
                Check(Count<TrafficManager>() == 1, "TrafficManager present");
                Check(Count<AudioManager>() == 1, "AudioManager present");
                Check(Count<VfxManager>() == 1, "VfxManager present");
                Check(Count<BusinessService>() == 1, "BusinessService present");
                Check(Count<AchievementService>() == 1, "AchievementService present");
                Check(Count<GameBootstrap>() == 1, "GameBootstrap present");
                Check(Count<PerformanceMonitor>() == 1, "PerformanceMonitor present");
                Check(Count<UIManager>() == 1, "UIManager present");
                Check(Count<GpsGuide>() == 1, "GpsGuide present");
                Check(Count<CameraRig>() == 1, "CameraRig present");

                // No null public object refs on key components (mixer optional per contract).
                var keyComponents = new List<Component>();
                keyComponents.AddRange(FindAll<GameBootstrap>());
                keyComponents.AddRange(FindAll<EconomyService>());
                keyComponents.AddRange(FindAll<OrderManager>());
                keyComponents.AddRange(FindAll<ViolationTracker>());
                keyComponents.AddRange(FindAll<TrafficManager>());
                keyComponents.AddRange(FindAll<VfxManager>());
                keyComponents.AddRange(FindAll<BusinessService>());
                keyComponents.AddRange(FindAll<AchievementService>());
                keyComponents.AddRange(FindAll<PerformanceMonitor>());
                keyComponents.AddRange(FindAll<GpsGuide>());
                keyComponents.AddRange(FindAll<CameraRig>());
                keyComponents.AddRange(FindAll<VehicleController>());
                keyComponents.AddRange(FindAll<InputReader>());
                keyComponents.AddRange(FindAll<SpeedMonitor>());
                keyComponents.AddRange(FindAll<CollisionReporter>());
                keyComponents.AddRange(FindAll<CourierAnimator>());
                int nullRefs = 0;
                foreach (var comp in keyComponents)
                    nullRefs += CountNullRefs(comp, null);
                Check(nullRefs == 0, "key components fully wired (null refs=" + nullRefs + ")");

                var audio = FindAll<AudioManager>()[0];
                Check(audio.vehicle != null && audio.save != null,
                    "AudioManager wired (mixer optional)");

                // UI: 34 screens, unique ids, all fields assigned, persistent listeners.
                var ui = FindAll<UIManager>()[0];
                Check(ui.screens != null && ui.screens.Count == 34,
                    "34 screens in UIManager (found " + (ui.screens == null ? 0 : ui.screens.Count) + ")");
                var ids = new HashSet<ScreenId>();
                int nullUiFields = 0;
                foreach (var screen in ui.screens)
                {
                    if (screen == null) { nullUiFields++; continue; }
                    ids.Add(screen.id);
                    nullUiFields += CountNullRefs(screen, null);
                }
                Check(ids.Count == 34, "screen ids unique (" + ids.Count + ")");
                Check(nullUiFields == 0, "all screen fields assigned (null=" + nullUiFields + ")");

                int persistent = 0;
                foreach (var button in FindAll<Button>())
                    persistent += button.onClick.GetPersistentEventCount();
                foreach (var slider in FindAll<Slider>())
                    persistent += slider.onValueChanged.GetPersistentEventCount();
                foreach (var toggle in FindAll<Toggle>())
                    persistent += toggle.onValueChanged.GetPersistentEventCount();
                Check(persistent >= 90, "persistent UI listeners (" + persistent + ")");

                var canvas = FindAll<Canvas>();
                Check(canvas.Length == 1, "one Canvas");
                var scaler = canvas.Length > 0 ? canvas[0].GetComponent<CanvasScaler>() : null;
                Check(scaler != null && scaler.referenceResolution == new Vector2(1920f, 1080f),
                    "canvas scaler 1920x1080 landscape");

                // PanelFor relies on Awake-built lookup (not run in edit mode).
                var huds = FindAll<HudController>();
                var hud = huds.Length > 0 ? huds[0] : null;
                Check(hud != null && hud.minimapImage != null && hud.minimapImage.texture != null,
                    "minimap RenderTexture assigned to HUD");
                var miniCams = 0;
                foreach (var cam in FindAll<Camera>())
                    if (cam.targetTexture != null) miniCams++;
                Check(miniCams >= 1, "minimap camera with RenderTexture");

                // City content.
                var points = FindAll<DeliveryPoint>();
                int restaurants = 0, customers = 0;
                foreach (var p in points) { if (p.isRestaurant) restaurants++; else customers++; }
                Check(points.Length >= 12, "delivery points >= 12 (" + points.Length + ")");
                Check(restaurants >= 2 && customers >= 10,
                    "2 restaurants + 10 customers (" + restaurants + "/" + customers + ")");

                var signals = FindAll<TrafficLightController>();
                Check(signals.Length >= 8, "signals >= 8 (" + signals.Length + ")");
                int badLamps = 0;
                foreach (var s in signals)
                    if (s.nsLamps.Count < 3 || s.ewLamps.Count < 3) badLamps++;
                Check(badLamps == 0, "all signals have NS+EW lamp triples");

                var nodes = FindAll<LaneNode>();
                int unlinked = 0, stopNodes = 0;
                foreach (var n in nodes)
                {
                    if (n.next == null || n.next.Count == 0) unlinked++;
                    if (n.isStopLine) { stopNodes++; if (n.light == null) unlinked++; }
                }
                Check(nodes.Length > 50, "lane nodes > 50 (" + nodes.Length + ")");
                Check(unlinked == 0, "all lane nodes linked, stop-lines wired (bad=" + unlinked + ")");
                Check(stopNodes >= 32, "stop-line nodes (" + stopNodes + ")");

                Check(FindAll<StopLineZone>().Length >= 32, "stop-line zones (" +
                      FindAll<StopLineZone>().Length + ")");
                Check(FindAll<SidewalkZone>().Length >= 16, "sidewalk zones (" +
                      FindAll<SidewalkZone>().Length + ")");
                Check(FindAll<ParkingZone>().Length >= 1, "parking zones (" +
                      FindAll<ParkingZone>().Length + ")");
                Check(FindAll<LaneZone>().Length >= 32, "lane zones (" +
                      FindAll<LaneZone>().Length + ")");

                var player = GameObject.FindWithTag("Player");
                Check(player != null, "player tagged Player");
                Check(player != null && player.GetComponent<Rigidbody>() != null &&
                      player.GetComponent<CapsuleCollider>() != null,
                    "player Rigidbody + CapsuleCollider");
                var visualRoot = player != null ? player.transform.Find("VisualRoot") : null;
                Check(visualRoot != null && visualRoot.childCount == 7,
                    "7 vehicle visuals under VisualRoot");
                Check(player != null && player.GetComponentInChildren<CourierAnimator>(true) != null,
                    "courier present");

                // Configs / GDD prices.
                var vehicleGuids = AssetDatabase.FindAssets("t:VehicleConfig",
                    new[] { "Assets/ScriptableObjects" });
                Check(vehicleGuids.Length == 7, "7 VehicleConfigs (" + vehicleGuids.Length + ")");
                var expected = new Dictionary<VehicleType, int>
                {
                    { VehicleType.Bicycle, 0 }, { VehicleType.EBike, 1500 },
                    { VehicleType.Scooter, 4000 }, { VehicleType.Motorcycle, 8500 },
                    { VehicleType.Car, 18000 }, { VehicleType.Van, 35000 },
                    { VehicleType.Drone, 60000 }
                };
                int priceErrors = 0;
                foreach (string g in vehicleGuids)
                {
                    var cfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>(
                        AssetDatabase.GUIDToAssetPath(g));
                    if (cfg == null || !expected.ContainsKey(cfg.type) ||
                        expected[cfg.type] != cfg.price) priceErrors++;
                }
                Check(priceErrors == 0, "vehicle prices match GDD");

                var districtGuids = AssetDatabase.FindAssets("t:DistrictConfig",
                    new[] { "Assets/ScriptableObjects" });
                Check(districtGuids.Length == 6, "6 DistrictConfigs (" + districtGuids.Length + ")");
                var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(
                    "Assets/ScriptableObjects/GameConfig.asset");
                Check(gameCfg != null && gameCfg.baseReward == 120 && gameCfg.onTimeBonus == 25 &&
                      gameCfg.cleanBonus == 20 && gameCfg.redLightFine == 20,
                    "GameConfig GDD numbers");

                int prefabCount = AssetDatabase.FindAssets("t:Prefab",
                    new[] { "Assets/Prefabs" }).Length;
                Check(prefabCount >= 30, "prefabs authored (" + prefabCount + ")");
                int matCount = AssetDatabase.FindAssets("t:Material",
                    new[] { "Assets/Materials" }).Length;
                Check(matCount >= 30, "materials authored (" + matCount + ")");

                bool inBuild = false;
                foreach (var s in EditorBuildSettings.scenes)
                    if (s.path == SceneBuilder.ScenePath && s.enabled) inBuild = true;
                Check(inBuild, "Game scene in EditorBuildSettings");

                int missingScripts = 0;
                foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(
                             FindObjectsInactive.Include, FindObjectsSortMode.None))
                    foreach (var comp in go.GetComponents<Component>())
                        if (comp == null) missingScripts++;
                Check(missingScripts == 0, "no missing scripts (" + missingScripts + ")");

                int totalObjects = UnityEngine.Object.FindObjectsByType<GameObject>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                Debug.Log("[Validator] scene objects=" + totalObjects +
                          " signals=" + signals.Length + " laneNodes=" + nodes.Length +
                          " deliveryPoints=" + points.Length);
            }
            catch (Exception e)
            {
                failed++;
                failures.Add("exception: " + e.Message);
                Debug.LogError("[Validator] EXCEPTION " + e);
            }
            Finish();
        }

        static void Finish()
        {
            Debug.Log("[Validator] VALIDATOR " + (failed == 0 ? "PASS" : "FAIL") +
                      " " + passed + "/" + (passed + failed));
            if (failures.Count > 0)
                Debug.LogError("[Validator] failures: " + string.Join("; ", failures));
            if (Application.isBatchMode) EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        static T[] FindAll<T>() where T : Component
        {
            return UnityEngine.Object.FindObjectsByType<T>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        static int Count<T>() where T : Component { return FindAll<T>().Length; }

        static int CountNullRefs(Component comp, HashSet<string> skip)
        {
            int nulls = 0;
            foreach (var f in comp.GetType().GetFields(
                         BindingFlags.Public | BindingFlags.Instance))
            {
                if (skip != null && skip.Contains(f.Name)) continue;
                if (!typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType) &&
                    !f.FieldType.IsGenericType) continue;
                object value = f.GetValue(comp);
                if (value == null)
                {
                    nulls++;
                    Debug.LogError("[Validator] null ref " + comp.GetType().Name + "." + f.Name);
                }
                else if (value is System.Collections.ICollection col && col.Count == 0 &&
                         f.Name != "CurrentOrderViolations")
                {
                    // Empty wired lists count as unwired (except runtime violation list).
                    if (f.Name == "screens" || f.Name == "restaurants" || f.Name == "customers" ||
                        f.Name == "spawnNodes" || f.Name == "sidewalkRoutes" ||
                        f.Name == "vehicles" || f.Name == "vehicleConfigs" ||
                        f.Name == "districtConfigs" || f.Name == "nsLamps" || f.Name == "ewLamps")
                    {
                        nulls++;
                        Debug.LogError("[Validator] empty list " + comp.GetType().Name + "." + f.Name);
                    }
                }
            }
            return nulls;
        }
    }
}
