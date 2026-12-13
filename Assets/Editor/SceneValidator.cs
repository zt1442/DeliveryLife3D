using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// Scene validation. INTEGRATION ENTRY POINT (exact):
    ///   -executeMethod DeliveryLife.EditorTools.SceneValidator.Validate
    /// Exit code 0 = pass, 1 = fail (batchmode). Menu: "Delivery Life/
    /// Validate Scene". Polished-slice checks include UI sprite
    /// assignment, courier rig/animator, GPS components + beacon,
    /// camera framing, directional/ambient lighting, URP Volume with
    /// profile, and missing scripts/materials. NOTE: sprite-assignment
    /// and Volume checks will FAIL until SceneBuilder rebuilds the scene
    /// with the new UI sprites and a Global Volume — that is intentional.
    /// </summary>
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
                Check(canvas.Length == 2,
                    "two canvases (static screens + dynamic HUD, found "
                    + canvas.Length + ")");
                bool scalerOk = canvas.Length > 0;
                foreach (var c in canvas)
                {
                    var sc = c.GetComponent<CanvasScaler>();
                    if (sc == null
                        || sc.referenceResolution != new Vector2(1920f, 1080f))
                        scalerOk = false;
                }
                Check(scalerOk, "canvas scalers 1920x1080 landscape");

                // PanelFor relies on Awake-built lookup (not run in edit mode).
                var huds = FindAll<HudController>();
                var hud = huds.Length > 0 ? huds[0] : null;
                Check(hud != null && hud.minimapImage != null && hud.minimapImage.texture != null,
                    "static minimap texture assigned to HUD");
                var miniCams = 0;
                foreach (var cam in FindAll<Camera>())
                    if (cam.targetTexture != null) miniCams++;
                Check(miniCams == 0,
                    "no minimap camera (static map, RT cameras=" + miniCams + ")");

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

                // ---- Polished-slice additions ----
                // UI sprites: assets exist and are actually assigned.
                int spriteAssets = AssetDatabase.FindAssets("t:Sprite",
                    new[] { "Assets/UI/Sprites" }).Length;
                Check(spriteAssets >= 20, "UI sprite assets authored (" + spriteAssets + ")");
                var images = FindAll<Image>();
                int imagesWithSprite = 0, iconImages = 0, iconsWithSprite = 0;
                foreach (var image in images)
                {
                    if (image.sprite != null) imagesWithSprite++;
                    if (image.gameObject.name.IndexOf("Icon",
                            StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        iconImages++;
                        if (image.sprite != null) iconsWithSprite++;
                    }
                }
                float spriteRatio = images.Length > 0
                    ? imagesWithSprite / (float)images.Length : 0f;
                Check(images.Length == 0 || spriteRatio >= 0.5f,
                    "UI images use assigned sprites (" + imagesWithSprite + "/"
                    + images.Length + " = " + spriteRatio.ToString("0.00") + ")");
                Check(iconImages == 0 || iconsWithSprite == iconImages,
                    "icon images have sprites (" + iconsWithSprite + "/" + iconImages + ")");

                // Courier rig: procedural CourierAnimator bones, or Animator.
                var couriers = FindAll<CourierAnimator>();
                bool rigComplete = couriers.Length > 0
                    && couriers[0].body != null && couriers[0].head != null
                    && couriers[0].armL != null && couriers[0].armR != null
                    && couriers[0].legL != null && couriers[0].legR != null;
                var animators = FindAll<Animator>();
                int animatorControllers = 0;
                foreach (var animator in animators)
                    if (animator.runtimeAnimatorController != null) animatorControllers++;
                int skinned = FindAll<SkinnedMeshRenderer>().Length;
                Check(rigComplete || animatorControllers > 0,
                    "courier rig complete (procedural=" + rigComplete
                    + " animators=" + animators.Length
                    + " controllers=" + animatorControllers
                    + " skinned=" + skinned + ")");

                // GPS components fully wired for road routing.
                var gpsGuides = FindAll<GpsGuide>();
                var gps = gpsGuides.Length > 0 ? gpsGuides[0] : null;
                Check(gps != null && gps.player != null && gps.orders != null
                    && gps.arrow != null && gps.routeLine != null
                    && gps.destinationMarker != null,
                    "GPS components wired (player/orders/arrow/line/marker)");
                Check(gps != null && gps.routeLine != null
                    && gps.routeLine.sharedMaterial != null,
                    "GPS route line material assigned");
                Transform markerRoot = gps != null && gps.destinationMarker != null
                    ? gps.destinationMarker.transform : null;
                Check(markerRoot != null && markerRoot.Find("Beam") != null
                    && markerRoot.Find("Ring") != null && markerRoot.Find("Orb") != null,
                    "destination beacon Beam/Ring/Orb present");
                Check(nodes.Length >= 150,
                    "lane graph sized for GPS routing (" + nodes.Length + " nodes)");

                // Camera framing spec (courier large in frame).
                var rigs = FindAll<CameraRig>();
                string framingDetail = "no rig";
                bool framingOk = rigs.Length > 0
                    && rigs[0].IsFramingWithinSpec(out framingDetail);
                Check(framingOk, "camera framing spec (" + framingDetail + ")");

                // Lighting + post-processing volume.
                int directional = 0;
                foreach (var light in FindAll<Light>())
                    if (light.type == LightType.Directional && light.intensity > 0f)
                        directional++;
                Check(directional >= 1, "directional light present (" + directional + ")");
                Check(RenderSettings.skybox != null
                    || RenderSettings.ambientLight.maxColorComponent > 0.05f,
                    "ambient/skybox lighting present");
                int volumes = 0, volumesWithProfile = 0;
                foreach (var behaviour in FindAll<MonoBehaviour>())
                {
                    if (behaviour.GetType().Name != "Volume") continue;
                    volumes++;
                    var profileField = behaviour.GetType().GetField("sharedProfile")
                        ?? behaviour.GetType().GetField("profile");
                    if (profileField != null
                        && profileField.GetValue(behaviour) != null)
                        volumesWithProfile++;
                }
                Check(volumes >= 1 && volumesWithProfile >= 1,
                    "URP Volume with profile present (volumes=" + volumes
                    + " withProfile=" + volumesWithProfile + ")");

                // No missing materials on any renderer.
                int missingMaterials = 0, rendererCount = 0;
                foreach (var renderer in FindAll<Renderer>())
                {
                    rendererCount++;
                    if (renderer.sharedMaterial == null) missingMaterials++;
                }
                Check(missingMaterials == 0,
                    "no missing materials (" + missingMaterials + "/"
                    + rendererCount + " renderers)");

                // ---- Reconstruction v1.1 budgets ----
                // LOD1+ renderers are culled by their LODGroup at runtime
                // (only one LOD level ever draws), so the budget counts
                // non-LOD renderers + LOD0 renderers only. Raw enabled
                // count is reported for transparency.
                var lod0 = new System.Collections.Generic.HashSet<Renderer>();
                var lodAny = new System.Collections.Generic.HashSet<Renderer>();
                foreach (var group in FindAll<LODGroup>())
                {
                    var lods = group.GetLODs();
                    for (int i = 0; i < lods.Length; i++)
                        foreach (var r in lods[i].renderers)
                        {
                            if (r == null) continue;
                            lodAny.Add(r);
                            if (i == 0) lod0.Add(r);
                        }
                }
                int enabledRenderers = 0, rawEnabled = 0, shadowCasters = 0, mergedChunks = 0;
                foreach (var renderer in FindAll<Renderer>())
                {
                    if (renderer.enabled && renderer.gameObject.activeInHierarchy)
                    {
                        rawEnabled++;
                        if (lodAny.Contains(renderer) && !lod0.Contains(renderer))
                            continue;
                        enabledRenderers++;
                        if (renderer.shadowCastingMode
                            != UnityEngine.Rendering.ShadowCastingMode.Off)
                            shadowCasters++;
                    }
                    if (renderer.gameObject.name.StartsWith("Chunk_",
                            StringComparison.Ordinal))
                        mergedChunks++;
                }
                Check(mergedChunks >= 50,
                    "chunk-merged static meshes present (" + mergedChunks + ")");
                Check(enabledRenderers < 3800,
                    "enabled renderer budget <3800 LOD0/non-LOD (was 6013, now "
                    + enabledRenderers + ", raw enabled incl LOD1+ "
                    + rawEnabled + ")");
                Check(shadowCasters < 3500,
                    "shadow caster budget <3500 (was 5829, now "
                    + shadowCasters + ")");
                int poppins = 0, textCount = 0;
                foreach (var text in FindAll<Text>())
                {
                    textCount++;
                    if (text.font != null
                        && text.font.name.StartsWith("Poppins",
                            StringComparison.Ordinal))
                        poppins++;
                }
                Check(textCount > 0 && poppins == textCount,
                    "all UI text uses Poppins (" + poppins + "/" + textCount + ")");
                Check(Application.version == "1.1.0"
                    || PlayerSettings.bundleVersion == "1.1.0",
                    "version 1.1.0 (bundle=" + PlayerSettings.bundleVersion + ")");
                // Regression: OptimizeUiRaycasts once disabled raycasts
                // on buttons inside inactive screens (offer Accept).
                int deadButtons = 0, buttonCount = 0;
                foreach (var button in FindAll<Button>())
                {
                    buttonCount++;
                    var g = button.targetGraphic;
                    if (g == null || !g.raycastTarget) deadButtons++;
                }
                Check(deadButtons == 0,
                    "all buttons raycastable (" + (buttonCount - deadButtons)
                    + "/" + buttonCount + ")");
                var traffic = FindAll<TrafficManager>();
                Check(traffic.Length == 1
                    && traffic[0].pedestrianVariants != null
                    && traffic[0].pedestrianVariants.Count >= 3,
                    "pedestrian variants wired ("
                    + (traffic.Length > 0 && traffic[0].pedestrianVariants != null
                        ? traffic[0].pedestrianVariants.Count : 0) + ")");
                // Pedestrian prefabs are not in the scene; check the
                // controller asset + prefab animators instead.
                var pedController = AssetDatabase.LoadAssetAtPath<
                    UnityEditor.Animations.AnimatorController>(
                    "Assets/Settings/PedestrianAnimator.controller");
                Check(pedController != null,
                    "pedestrian AnimatorController authored");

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
