using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// Authors every asset + the Game scene for Delivery Life 3D.
    /// Idempotent: authored folders are wiped and regenerated each run.
    /// Split across partial files: .Prefabs.cs, .City.cs, .Ui.cs.
    /// </summary>
    public static partial class SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Game.unity";
        const string MatDir = "Assets/Materials";
        const string PrefabDir = "Assets/Prefabs";
        const string SoDir = "Assets/ScriptableObjects";
        public const int MinimapLayer = 8;

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();

        static GameConfig gameConfig;
        static List<VehicleConfig> vehicleConfigs = new List<VehicleConfig>();
        static List<DistrictConfig> districtConfigs = new List<DistrictConfig>();

        // Wired during scene build, consumed by UI builder / services wiring.
        static InputReader inputReader;
        static VehicleController vehicleController;

        [MenuItem("Delivery Life/Build All")]
        public static void BuildAll()
        {
            try
            {
                Debug.Log("[SceneBuilder] BuildAll started");
                EnsureFolders();
                // Merge/measure steps need CPU mesh data; shipped
                // scene gets non-readable meshes (see Optimize).
                SetImportedMeshReadability(true);
                ApplyTextureImportSettings();
                // Start from an empty scene so deleting authored assets is safe.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                WipeAuthoredAssets();
                SetupTagsLayers();
                BuildMaterials();
                BuildConfigs();
                BuildPrefabs();
                BuildScene();
                SetupProjectSettings();
                SetGeneratedMeshesNonReadable();
                SetImportedMeshReadability(false);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                int objects = UnityEngine.Object.FindObjectsByType<GameObject>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                Debug.Log("[SceneBuilder] BUILD ALL DONE objects=" + objects +
                          " materials=" + Mats.Count + " prefabs=" + Prefabs.Count);
            }
            catch (Exception e)
            {
                Debug.LogError("[SceneBuilder] FAILED: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        static void EnsureFolders()
        {
            string[] dirs = { MatDir, PrefabDir, SoDir, "Assets/Scenes", "Assets/Settings" };
            foreach (string d in dirs)
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                    AssetDatabase.CreateFolder(parent, Path.GetFileName(d));
                }
        }

        static void WipeAuthoredAssets()
        {
            string[] dirs = { MatDir, PrefabDir, SoDir };
            foreach (string dir in dirs)
            {
                string[] guids = AssetDatabase.FindAssets("", new[] { dir });
                foreach (string g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (!string.IsNullOrEmpty(p) && !AssetDatabase.IsValidFolder(p))
                        AssetDatabase.DeleteAsset(p);
                }
            }
            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
            string rt = "Assets/Settings/MinimapRT.renderTexture";
            if (File.Exists(rt)) AssetDatabase.DeleteAsset(rt);
            AssetDatabase.Refresh();
            Mats.Clear(); Prefabs.Clear();
            vehicleConfigs = new List<VehicleConfig>();
            districtConfigs = new List<DistrictConfig>();
        }

        static void SetupTagsLayers()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var layers = so.FindProperty("layers");
            if (layers != null && layers.arraySize > MinimapLayer)
                layers.GetArrayElementAtIndex(MinimapLayer).stringValue = "Minimap";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------ materials
        static Material Mat(string name, string hex, float alpha = 1f, bool emissive = false)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = name };
            Color c = Palette.Hex(hex); c.a = alpha;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f); // matte
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 1.6f);
            }
            if (alpha < 1f)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            AssetDatabase.CreateAsset(m, MatDir + "/" + name + ".mat");
            Mats[name] = m;
            return m;
        }

        static void BuildMaterials()
        {
            Mat("Primary", "#2478ED"); Mat("Success", "#24B878"); Mat("Gold", "#FFC344");
            Mat("Warning", "#EF5350"); Mat("Navy", "#192B45"); Mat("SoftWhite", "#F4F7FC");
            Mat("Asphalt", "#3A4048"); Mat("AsphaltDark", "#2E333B");
            Mat("Sidewalk", "#B9C0CC"); Mat("Curb", "#98A2B3");
            Mat("Grass", "#58B368"); Mat("GrassDark", "#3F9455"); Mat("ParkPath", "#D8C9A3");
            Mat("White", "#FFFFFF"); Mat("Black", "#1B1E24"); Mat("Gray", "#7A8494");
            Mat("DarkGray", "#4A5260"); Mat("Glass", "#7FC4E8"); Mat("GlassDark", "#2E5F7A");
            Mat("Wood", "#A9713F"); Mat("WoodDark", "#7C4F2A");
            Mat("RoofRed", "#C0392B"); Mat("RoofBlue", "#2E5F8A"); Mat("RoofGray", "#5D6878");
            Mat("Trunk", "#6B4A2F"); Mat("Leaf", "#2E9E5B"); Mat("LeafDark", "#1F7A44");
            Mat("LeafLight", "#57C785"); Mat("Skin", "#F2C49B"); Mat("SkinDark", "#B97A4E");
            Mat("Cream", "#F6E7C8"); Mat("Peach", "#F5B98A"); Mat("Mint", "#A8DFC9");
            Mat("SkyBlue", "#9CC8F0"); Mat("Lavender", "#C4B5E8"); Mat("Coral", "#F28B82");
            Mat("Sand", "#E8D5A8"); Mat("Brick", "#B5654D"); Mat("Teal", "#2AA8A0");
            Mat("CarRed", "#D63A2F"); Mat("CarBlue", "#2478ED"); Mat("CarGreen", "#24B878");
            Mat("CarYellow", "#FFC344"); Mat("CarPurple", "#7C4DBD"); Mat("CarWhite", "#F4F7FC");
            Mat("Tire", "#22262D"); Mat("Chrome", "#C9D2DE");
            Mat("LampRed", "#FF2620", 1f, true); Mat("LampAmber", "#FFA61A", 1f, true);
            Mat("LampGreen", "#26E65A", 1f, true); Mat("LampWarm", "#FFE9A8", 1f, true);
            Mat("MarkerGold", "#FFC344", 0.35f, true);
            Mat("MarkerGreen", "#24B878", 0.35f, true);
            Mat("BeamBlue", "#2478ED", 0.30f, true);
            Mat("PizzaBox", "#E8D5A8"); Mat("BurgerBun", "#E0A458");
            Mat("HotDogRed", "#C0392B"); Mat("PackageBrown", "#B98A5A");
            Mat("UniformBlue", "#2478ED"); Mat("BagRed", "#E03A2F");
            Mat("HelmetWhite", "#FFFFFF"); Mat("PantsNavy", "#22344F");
            Mat("RoadLine", "#F7E9A0"); Mat("Crosswalk", "#FFFFFF");
            Mat("Parking", "#565E6B");
        }

        static Material M(string name) { return Mats[name]; }

        // ------------------------------------------------------------ configs
        static void BuildConfigs()
        {
            gameConfig = ScriptableObject.CreateInstance<GameConfig>();
            gameConfig.baseReward = 120; gameConfig.onTimeBonus = 25; gameConfig.cleanBonus = 20;
            gameConfig.xpPerDelivery = 50;
            gameConfig.redLightFine = 20; gameConfig.speedingFine = 15; gameConfig.wrongWayFine = 25;
            gameConfig.sidewalkFine = 15; gameConfig.collisionFine = 30; gameConfig.parkingFine = 10;
            gameConfig.speedLimitKmh = 30f; gameConfig.deadlineBuffer = 1.6f;
            gameConfig.pickupSeconds = 2f; gameConfig.passiveIncomeCapHours = 8f;
            gameConfig.employeeIncomePerHour = 90; gameConfig.employeeSalaryPerHour = 35;
            AssetDatabase.CreateAsset(gameConfig, SoDir + "/GameConfig.asset");

            // type, name, price, level, maxSpeed, accel, brake, turn,
            // capacity, energy, paint, grip, reverse, wheelR, lock,
            // wheelbase, coast, throttleCurve
            AddVehicle(VehicleType.Bicycle, "Bicycle", 0, 1, 7f, 4f, 8f, 95f, 1f, 100f, "#2478ED",
                9f, 3f, 0.34f, 34f, 1.08f, 1.4f, 1.12f);
            AddVehicle(VehicleType.EBike, "E-Bike", 1500, 2, 9.5f, 5.5f, 9f, 95f, 1f, 120f, "#24B878",
                9.5f, 3f, 0.34f, 34f, 1.1f, 1.2f, 1.08f);
            AddVehicle(VehicleType.Scooter, "Scooter", 4000, 3, 12f, 6.5f, 10f, 85f, 2f, 140f, "#FFC344",
                10f, 3.5f, 0.28f, 30f, 1.25f, 1.6f, 1.1f);
            AddVehicle(VehicleType.Motorcycle, "Motorcycle", 8500, 4, 16f, 9f, 12f, 80f, 2f, 160f, "#EF5350",
                10.5f, 3.5f, 0.32f, 28f, 1.4f, 1.8f, 1.15f);
            AddVehicle(VehicleType.Car, "Car", 18000, 5, 18f, 7f, 12f, 62f, 3f, 220f, "#2AA8A0",
                11f, 4f, 0.33f, 32f, 2.6f, 2.0f, 1.1f);
            AddVehicle(VehicleType.Van, "Van", 35000, 6, 16f, 5.5f, 11f, 50f, 5f, 300f, "#F4F7FC",
                10f, 4f, 0.36f, 30f, 3.2f, 2.2f, 1.12f);
            AddVehicle(VehicleType.Drone, "Drone", 60000, 7, 15f, 8f, 10f, 120f, 1f, 90f, "#7C4DBD",
                6f, 6f, 0.15f, 45f, 0.6f, 3f, 1f);

            AddDistrict("neighborhood", "Neighborhood", 1, 0, true);
            AddDistrict("food", "Food District", 2, 3000, false);
            AddDistrict("downtown", "Downtown", 4, 8000, false);
            AddDistrict("industrial", "Industrial", 5, 12000, false);
            AddDistrict("luxury", "Luxury District", 6, 15000, false);
            AddDistrict("technology", "Technology District", 8, 25000, false);
        }

        static void AddVehicle(VehicleType type, string display, int price, int level,
            float speed, float accel, float brake, float turn, float capacity, float energy, string paint,
            float grip, float reverse, float wheelRadius, float lockDeg,
            float wheelbase, float coast, float throttleCurve)
        {
            var c = ScriptableObject.CreateInstance<VehicleConfig>();
            c.type = type; c.displayName = display; c.price = price; c.requiredLevel = level;
            c.maxSpeed = speed; c.acceleration = accel; c.brakeForce = brake; c.turnSpeed = turn;
            c.capacity = capacity; c.energyCapacity = energy; c.paintColor = Palette.Hex(paint);
            c.grip = grip; c.maxReverseSpeed = reverse; c.wheelRadius = wheelRadius;
            c.steeringLockDeg = lockDeg; c.wheelbase = wheelbase;
            c.coastDeceleration = coast; c.throttleCurve = throttleCurve;
            AssetDatabase.CreateAsset(c, SoDir + "/Vehicle_" + type + ".asset");
            vehicleConfigs.Add(c);
        }

        static void AddDistrict(string id, string display, int level, int cost, bool byDefault)
        {
            var d = ScriptableObject.CreateInstance<DistrictConfig>();
            d.districtId = id; d.displayName = display; d.requiredLevel = level;
            d.unlockCost = cost; d.unlockedByDefault = byDefault;
            AssetDatabase.CreateAsset(d, SoDir + "/District_" + id + ".asset");
            districtConfigs.Add(d);
        }

        // Static minimap texture is drawn in SceneBuilder.Optimize
        // (BuildStaticMinimap); the old per-frame MinimapRT camera is gone.

        // ------------------------------------------------------------ project settings
        static void SetupProjectSettings()
        {
            PlayerSettings.companyName = "Giggle Galaxy";
            PlayerSettings.productName = "Delivery Life 3D";
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            // Orientation + WebGL size have no public setters in Unity 6: serialized fields.
            var psAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (psAssets.Length > 0)
            {
                var ps = new SerializedObject(psAssets[0]);
                SetInt(ps, "defaultScreenOrientation", 4); // LandscapeLeft
                SetInt(ps, "defaultScreenWidthWeb", 1280);
                SetInt(ps, "defaultScreenHeightWeb", 720);
                // Legacy Input only (InputSystem package removed v1.1);
                // WASD/arrows/gamepad axes come from InputManager.
                SetInt(ps, "activeInputHandler", 0);
                // Sane WASM memory: 64 MB initial, geometric growth,
                // 1024 MB cap (was 32 MB initial / 2048 MB cap).
                SetInt(ps, "webGLInitialMemorySize", 64);
                SetInt(ps, "webGLMaximumMemorySize", 1024);
                SetInt(ps, "webGLMemorySize", 64);
                // Strip unused mesh components (UV3/4, tangents where unused).
                var stripMesh = ps.FindProperty("stripUnusedMeshComponents");
                if (stripMesh != null) stripMesh.boolValue = true;
                ps.ApplyModifiedPropertiesWithoutUndo();
            }
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.gigglegalaxy.deliverylife3d");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.gigglegalaxy.deliverylife3d");
            // v1.1.0 reconstruction vertical slice.
            PlayerSettings.bundleVersion = "1.1.0";
            PlayerSettings.Android.bundleVersionCode = 3;
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.template = "PROJECT:DeliveryLife";
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = true;
                PlayerSettings.SetManagedStrippingLevel(
                    UnityEditor.Build.NamedBuildTarget.WebGL,
                    ManagedStrippingLevel.Medium);
                PlayerSettings.SetManagedStrippingLevel(
                    UnityEditor.Build.NamedBuildTarget.Android,
                    ManagedStrippingLevel.Medium);
            }
            catch (Exception e) { Debug.LogWarning("[SceneBuilder] WebGL settings: " + e.Message); }

            // URP asset (Mobile) as the global pipeline.
            var urp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if (urp != null) GraphicsSettings.defaultRenderPipeline = urp;
            // Reconstruction v1.1 quality presets: authored base values
            // per RP asset (Mobile = Low/Medium base, PC = High base);
            // GameBootstrap.ApplyPipelinePreset applies the exact
            // Low/Medium/High table to a runtime clone at startup.
            ConfigureRpAsset("Assets/Settings/Mobile_RPAsset.asset",
                renderScale: 0.85f, shadowDistance: 65f, cascades: 2,
                shadowRes: 2048, msaa: 2, hdr: true, soft: true);
            ConfigureRpAsset("Assets/Settings/PC_RPAsset.asset",
                renderScale: 1f, shadowDistance: 110f, cascades: 4,
                shadowRes: 2048, msaa: 4, hdr: true, soft: true);

            SetupQualityLevels();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }

        static void ConfigureRpAsset(string path, float renderScale,
            float shadowDistance, int cascades, int shadowRes, int msaa,
            bool hdr, bool soft)
        {
            var rp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(path);
            if (rp == null) return;
            var so = new SerializedObject(rp);
            void SetF(string n, float v)
            { var p = so.FindProperty(n); if (p != null) p.floatValue = v; }
            void SetI(string n, int v)
            { var p = so.FindProperty(n); if (p != null) p.intValue = v; }
            void SetB(string n, bool v)
            { var p = so.FindProperty(n); if (p != null) p.boolValue = v; }
            SetF("m_RenderScale", renderScale);
            SetF("m_ShadowDistance", shadowDistance);
            SetI("m_ShadowCascadeCount", cascades);
            SetI("m_MainLightShadowmapResolution", shadowRes);
            SetI("m_AdditionalLightsShadowmapResolution", 512);
            SetI("m_MSAA", msaa);
            SetB("m_SupportsHDR", hdr);
            SetB("m_SoftShadowsSupported", soft);
            SetB("m_SupportsCameraDepthTexture", false);
            SetB("m_SupportsCameraOpaqueTexture", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);
        }

        static void SetInt(SerializedObject so, string prop, int value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.intValue = value;
        }

        static void SetupQualityLevels()
        {
            try
            {
                var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
                if (assets.Length == 0) return;
                var so = new SerializedObject(assets[0]);
                var levels = so.FindProperty("m_QualitySettings");
                if (levels == null) return;
                while (levels.arraySize < 3)
                    levels.InsertArrayElementAtIndex(levels.arraySize - 1);
                string[] names = { "Low", "Medium", "High" };
                var mobile = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
                var pc = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
                for (int i = 0; i < 3 && i < levels.arraySize; i++)
                {
                    var el = levels.GetArrayElementAtIndex(i);
                    var nameProp = el.FindPropertyRelative("name");
                    if (nameProp != null) nameProp.stringValue = names[i];
                    var excl = el.FindPropertyRelative("excludedTargetPlatforms");
                    if (excl != null) excl.arraySize = 0;
                    var pipe = el.FindPropertyRelative("customRenderPipeline");
                    if (pipe != null)
                        pipe.objectReferenceValue = (i == 2 && pc != null) ? pc : mobile;
                    var shadowDist = el.FindPropertyRelative("shadowDistance");
                    if (shadowDist != null)
                        shadowDist.floatValue = i == 0 ? 35f : i == 1 ? 65f : 110f;
                    var lodBias = el.FindPropertyRelative("lodBias");
                    if (lodBias != null)
                        lodBias.floatValue = i == 0 ? 0.7f : i == 1 ? 1.1f : 1.6f;
                }
                var current = so.FindProperty("m_CurrentQuality");
                if (current != null) current.intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[SceneBuilder] Quality levels: " + string.Join(",", QualitySettings.names));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SceneBuilder] Quality setup skipped: " + e.Message);
            }
        }

        // ------------------------------------------------------------ primitive helpers
        static GameObject Empty(Transform parent, string name, Vector3 pos = default(Vector3))
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go;
        }

        static GameObject Prim(Transform parent, string name, PrimitiveType type, Material mat,
            Vector3 pos, Vector3 scale, Vector3 euler = default(Vector3), bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            if (!collider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            return go;
        }

        static GameObject Box(Transform p, string n, Material m, Vector3 pos, Vector3 size,
            float rotY = 0f, bool collider = false)
        {
            return Prim(p, n, PrimitiveType.Cube, m, pos, size, new Vector3(0f, rotY, 0f), collider);
        }

        static GameObject Cyl(Transform p, string n, Material m, Vector3 pos, float radius, float height,
            Vector3 euler = default(Vector3), bool collider = false)
        {
            return Prim(p, n, PrimitiveType.Cylinder, m, pos,
                new Vector3(radius * 2f, height * 0.5f, radius * 2f), euler, collider);
        }

        static GameObject Sph(Transform p, string n, Material m, Vector3 pos, Vector3 scale)
        {
            return Prim(p, n, PrimitiveType.Sphere, m, pos, scale);
        }

        static GameObject Caps(Transform p, string n, Material m, Vector3 pos, float radius, float height,
            Vector3 euler = default(Vector3))
        {
            return Prim(p, n, PrimitiveType.Capsule, m, pos,
                new Vector3(radius * 2f, height * 0.5f, radius * 2f), euler);
        }

        static void SetStatic(GameObject go, bool recursive = true)
        {
            var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic |
                        StaticEditorFlags.OccluderStatic | StaticEditorFlags.ReflectionProbeStatic;
            if (recursive)
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            else
                GameObjectUtility.SetStaticEditorFlags(go, flags);
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            string path = PrefabDir + "/" + name + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Prefabs[name] = prefab;
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject InstantiatePrefab(string name, Transform parent, Vector3 pos, float rotY = 0f)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs[name]);
            inst.name = name;
            if (parent != null) inst.transform.SetParent(parent, false);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            return inst;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindDeep(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        static void AddLod(GameObject root, GameObject lod0, GameObject lod1)
        {
            var group = root.AddComponent<LODGroup>();
            var lods = new[]
            {
                // 0.12/0.04: at 0.30 mid-distance trees/buildings showed as
                // plain silhouette slabs in verification screenshots.
                new LOD(0.12f, lod0.GetComponentsInChildren<Renderer>(true)),
                new LOD(0.04f, lod1.GetComponentsInChildren<Renderer>(true)),
                new LOD(0.0f, new Renderer[0])
            };
            group.SetLODs(lods);
            group.RecalculateBounds();
        }
    }
}
