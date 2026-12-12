using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// ENVIRONMENT DETAILING pass (Harry: denser, richer neighbourhood).
    /// Free CC0 Kenney models (see docs/ASSET_CREDITS.md) are imported from
    /// Assets/ThirdParty/Kenney and wrapped as authored prefabs with shared
    /// colormap materials, box colliders and LOD silhouettes; everything
    /// else is authored MeshFactory geometry merged by material. All of it
    /// is placed by the Editor builder (no runtime generation); the only
    /// runtime piece is AmbientLife drifting the authored clouds/birds.
    /// If a Kenney FBX fails to import, its prefab falls back to an authored
    /// silhouette so BuildAll never breaks and placements stay valid.
    /// </summary>
    public static partial class SceneBuilder
    {
        const string KenneyDir = "Assets/ThirdParty/Kenney/";
        static int _kenneyFallbacks;

        // ---------------------------------------------------------- materials
        static void BuildEnvironmentMaterials()
        {
            ArtMat("SageWall", "#9DBE9C", 0.12f);
            ArtMat("ButterWall", "#F2D38A", 0.12f);
            ArtMat("RoseWall", "#E8A7B8", 0.12f);
            ArtMat("SlateWall", "#7E93A8", 0.14f);
            ArtMat("TerracottaWall", "#C97B5A", 0.12f);
            ArtMat("AsphaltPatch", "#2F353D", 0.06f);
            ArtMat("ConcreteLight", "#CDD3DC", 0.1f);
            ArtMat("ConcreteDark", "#8B95A5", 0.1f);
            ArtMat("CurbYellow", "#F2C230", 0.12f);
            ArtMat("CurbRed", "#C63B31", 0.12f);
            ArtMat("Tactile", "#E8B93C", 0.15f);
            ArtMat("CanvasRed", "#D84A3A", 0.14f);
            ArtMat("CanvasTeal", "#1F9E94", 0.14f);
            ArtMat("CanvasYellow", "#F2B93C", 0.14f);
            ArtMat("BillboardBlue", "#2E7FD9", 0.25f, 0.28f);
            ArtMat("BillboardPink", "#E85D9E", 0.25f, 0.28f);
            ArtMat("BillboardTeal", "#1FB6A6", 0.25f, 0.28f);
            ArtMat("CloudWhite", "#FFFFFF", 0.05f, 0.32f);
            ArtMat("SolarPanel", "#22406E", 0.6f, 0f, 0.3f);
            ArtMat("Rust", "#9A5B3C", 0.2f);
            ArtMat("MetalGreen", "#2E7D5B", 0.3f, 0f, 0.25f);
            ArtMat("BirdBlue", "#3A7BD5", 0.2f);
            ArtMat("HillGreen", "#4E9E63", 0.05f);
            ArtMat("HillGreenDark", "#3C8452", 0.05f);
        }

        /// <summary>Shared matte material using a Kenney pack colormap.</summary>
        static Material KenneyMat(string pack)
        {
            string name = "Kenney" + pack;
            Material existing;
            if (Mats.TryGetValue(name, out existing)) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = name };
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(
                KenneyDir + pack + "/Textures/colormap.png");
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            else Debug.LogWarning("[SceneBuilder] Kenney colormap missing: " + pack);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
            AssetDatabase.CreateAsset(m, MatDir + "/" + name + ".mat");
            Mats[name] = m;
            return m;
        }

        static Material NatureMat(string sourceName)
        {
            switch (sourceName)
            {
                case "leafsGreen": return M("Leaf");
                case "leafsDark": return M("LeafDark");
                case "woodBark": return M("Trunk");
                case "woodBarkDark": return M("WoodDark");
                case "woodInner": return M("Sand");
                case "wood": return M("Wood");
                case "grass": return M("LeafDark");
                case "dirt": return M("ConcreteDark");
                case "colorRed": return M("Warning");
                case "colorYellow": return M("Gold");
                default: return M("SoftWhite");
            }
        }

        // ---------------------------------------------------------- Kenney prefabs
        /// <summary>
        /// Wraps one Kenney FBX as an authored prefab. targetHeight is the
        /// desired height in neighbourhood metres: FBX import units differ
        /// wildly per pack (Suburban/Commercial/Car import ~100x, Roads
        /// ~10x, Nature already metres but oversized), so the raw renderer
        /// bounds are measured and the model is normalized to targetHeight,
        /// centred on x/z with its base at y=0. Shared pack material,
        /// optional box collider from renderer bounds, optional LOD1 box.
        /// </summary>
        static void KenneyPrefab(string name, string pack, string model, float targetHeight,
            bool collider, string lodMat)
        {
            var root = Empty(null, name);
            Transform holder = root.transform;
            GameObject lod0 = null, lod1 = null;
            if (lodMat != null)
            {
                lod0 = Empty(root.transform, "LOD0");
                lod1 = Empty(root.transform, "LOD1");
                holder = lod0.transform;
            }

            string path = KenneyDir + pack + "/" + model + ".fbx";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Bounds bounds = new Bounds(new Vector3(0f, 1.5f, 0f), new Vector3(3f, 3f, 3f));
            if (asset == null)
            {
                _kenneyFallbacks++;
                Debug.LogWarning("[SceneBuilder] Kenney model failed to load, " +
                                 "authored fallback used: " + path);
                RBox(holder, "FallbackBody", M(lodMat ?? "Cream"),
                    new Vector3(0f, 1.5f, 0f), new Vector3(3f, 3f, 3f), 0.18f);
                Geo(holder, "FallbackRoof", MeshFactory.RoofPrism(3.6f, 3.6f, 1.1f),
                    M("RoofTerracotta"), new Vector3(0f, 3f, 0f));
                bounds = new Bounds(new Vector3(0f, 2f, 0f), new Vector3(3.6f, 4.1f, 3.6f));
            }
            else
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                inst.name = model;
                inst.transform.SetParent(holder, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                bool rawFirst = true;
                Bounds raw = new Bounds();
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (rawFirst) { raw = r.bounds; rawFirst = false; }
                    else raw.Encapsulate(r.bounds);
                }
                float scale = raw.size.y > 0.001f
                    ? targetHeight / raw.size.y : 1f;
                inst.transform.localScale = Vector3.one * scale;
                inst.transform.localPosition = new Vector3(
                    -raw.center.x * scale, -raw.min.y * scale,
                    -raw.center.z * scale);
                Debug.Log("[SceneBuilder] Kenney " + name + " raw=" + raw.size
                    + " scale=" + scale.ToString("0.0000")
                    + " -> height " + targetHeight + "m");
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = pack == "Nature"
                            ? NatureMat(mats[i] != null ? mats[i].name : "")
                            : KenneyMat(pack);
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);
                bool first = true;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (first) { bounds = r.bounds; first = false; }
                    else bounds.Encapsulate(r.bounds);
                }
            }

            if (collider)
            {
                var col = root.AddComponent<BoxCollider>();
                Vector3 size = bounds.size;
                size.x = Mathf.Max(size.x, 0.3f);
                size.y = Mathf.Max(size.y, 0.3f);
                size.z = Mathf.Max(size.z, 0.3f);
                col.center = bounds.center;
                col.size = size;
            }
            if (lodMat != null)
            {
                RBox(lod1.transform, "Silhouette", M(lodMat), bounds.center,
                    bounds.size, 0.25f);
                AddLod(root, lod0, lod1);
            }
            SetStatic(root);
            SavePrefab(root, name);
        }

        static void BuildKenneyPrefabs()
        {
            _kenneyFallbacks = 0;
            // Suburban houses. Numbers below are TARGET HEIGHTS in metres
            // (see KenneyPrefab normalization; FBX units vary per pack).
            KenneyPrefab("KenneyHouseA", "Suburban", "building-type-a", 5.5f, true, "Cream");
            KenneyPrefab("KenneyHouseB", "Suburban", "building-type-b", 5.8f, true, "Peach");
            KenneyPrefab("KenneyHouseD", "Suburban", "building-type-d", 6.0f, true, "Mint");
            KenneyPrefab("KenneyHouseF", "Suburban", "building-type-f", 5.8f, true, "SkyBlue");
            KenneyPrefab("KenneyHouseH", "Suburban", "building-type-h", 5.0f, true, "Sand");
            KenneyPrefab("KenneyHouseK", "Suburban", "building-type-k", 6.0f, true, "RoseWall");
            KenneyPrefab("KenneyHouseT", "Suburban", "building-type-t", 5.8f, true, "ButterWall");
            KenneyPrefab("KenneyFence", "Suburban", "fence", 1.1f, false, null);
            KenneyPrefab("KenneyFenceLow", "Suburban", "fence-low", 0.55f, false, null);
            KenneyPrefab("KenneyPlanter", "Suburban", "planter", 0.7f, true, null);
            KenneyPrefab("KenneyTreeLarge", "Suburban", "tree-large", 6.5f, true, "Leaf");
            KenneyPrefab("KenneyTreeSmall", "Suburban", "tree-small", 5.0f, true, "Leaf");
            KenneyPrefab("StonePath", "Suburban", "path-stones-messy", 0.08f, false, null);
            // Commercial blocks + towers + skyline low-detail.
            KenneyPrefab("KenneyShopA", "Commercial", "building-a", 9.0f, true, "Cream");
            KenneyPrefab("KenneyShopC", "Commercial", "building-c", 7.5f, true, "Peach");
            KenneyPrefab("KenneyShopE", "Commercial", "building-e", 7.0f, true, "Mint");
            KenneyPrefab("KenneyBlockF", "Commercial", "building-f", 13.0f, true, "SkyBlue");
            KenneyPrefab("KenneyBlockI", "Commercial", "building-i", 12.0f, true, "Sand");
            KenneyPrefab("KenneyBlockL", "Commercial", "building-l", 15.0f, true, "Lavender");
            KenneyPrefab("KenneyBlockM", "Commercial", "building-m", 18.0f, true, "SlateWall");
            KenneyPrefab("KenneyTowerB", "Commercial", "building-skyscraper-b", 24.0f, true, "SkyBlue");
            KenneyPrefab("KenneyTowerD", "Commercial", "building-skyscraper-d", 26.0f, true, "Lavender");
            KenneyPrefab("SkylineA", "Commercial", "low-detail-building-a", 26.0f, false, "SlateWall");
            KenneyPrefab("SkylineC", "Commercial", "low-detail-building-c", 28.0f, false, "SkyBlue");
            KenneyPrefab("SkylineF", "Commercial", "low-detail-building-f", 24.0f, false, "Cream");
            KenneyPrefab("SkylineH", "Commercial", "low-detail-building-h", 27.0f, false, "Lavender");
            KenneyPrefab("SkylineWide", "Commercial", "low-detail-building-wide-a", 16.0f, false, "Sand");
            KenneyPrefab("Parasol", "Commercial", "detail-parasol-a", 2.6f, false, null);
            // Roads props.
            KenneyPrefab("TrafficCone", "Roads", "construction-cone", 0.65f, false, null);
            KenneyPrefab("RoadBarrier", "Roads", "construction-barrier", 1.0f, true, null);
            KenneyPrefab("ConstructionFence", "Roads", "construction-fence", 1.8f, true, null);
            KenneyPrefab("WorkLight", "Roads", "construction-light", 2.4f, false, null);
            KenneyPrefab("Dumpster", "Roads", "dumpster", 1.5f, true, "MetalGreen");
            KenneyPrefab("StreetSign", "Roads", "road-sign-street", 2.8f, false, null);
            KenneyPrefab("StopSign", "Roads", "road-sign-stop", 2.8f, false, null);
            KenneyPrefab("PowerPole", "Roads", "electricity-pole", 8.5f, true, null);
            // Parked cars only (traffic keeps the authored NPC cars/contracts).
            KenneyPrefab("ParkedSedan", "Car", "sedan", 1.5f, true, "CarBlue");
            KenneyPrefab("ParkedSuv", "Car", "suv", 1.7f, true, "CarRed");
            KenneyPrefab("ParkedTaxi", "Car", "taxi", 1.6f, true, "CarYellow");
            KenneyPrefab("ParkedVan", "Car", "van", 1.9f, true, "CarWhite");
            KenneyPrefab("ParkedDelivery", "Car", "delivery", 2.1f, true, "CarGreen");
            KenneyPrefab("ConeFlat", "Car", "cone", 0.6f, false, null);
            // Nature.
            KenneyPrefab("NatureOak", "Nature", "tree_oak", 6.0f, true, "Leaf");
            KenneyPrefab("NaturePine", "Nature", "tree_pineTallA", 7.5f, true, "LeafDark");
            KenneyPrefab("NaturePalm", "Nature", "tree_palm", 6.5f, true, "Leaf");
            KenneyPrefab("NatureConeTree", "Nature", "tree_cone", 5.5f, true, "Leaf");
            KenneyPrefab("NatureBush", "Nature", "plant_bushLarge", 1.1f, false, null);
            KenneyPrefab("NatureRock", "Nature", "rock_largeA", 0.9f, true, null);
            KenneyPrefab("FlowerRed", "Nature", "flower_redA", 0.55f, false, null);
            KenneyPrefab("FlowerYellow", "Nature", "flower_yellowA", 0.5f, false, null);
            KenneyPrefab("GrassTuft", "Nature", "grass_large", 0.55f, false, null);
            KenneyPrefab("Mushrooms", "Nature", "mushroom_redGroup", 0.5f, false, null);
            KenneyPrefab("TreeStump", "Nature", "stump_round", 0.6f, true, null);
            Debug.Log("[SceneBuilder] Kenney prefabs built, fallbacks=" + _kenneyFallbacks);
        }

        // ---------------------------------------------------------- facade detail
        /// <summary>
        /// Extra merged facade/roof detail for every BuildingShell building:
        /// AC units with fan discs, shutters, window awnings, drainpipes,
        /// wall mailbox + plaque, front shrubs, roof solar panels, antenna,
        /// satellite dish and a front roof railing on balcony blocks.
        /// </summary>
        static void AddFacadeDetail(MergeSet merge, float w, float h, float d,
            int floors, int cols, int seed, bool balconies)
        {
            float fz = d * 0.5f;
            string[] shutterMats = { "Teal", "Warning", "Primary", "Success", "CanvasYellow" };
            string shutter = shutterMats[Mathf.Abs(seed) % shutterMats.Length];
            string awning = shutterMats[Mathf.Abs(seed + 2) % shutterMats.Length];

            // Drainpipes down both front corners.
            for (int s = -1; s <= 1; s += 2)
            {
                merge.AddBox("ChromeDark", new Vector3(s * (w * 0.5f - 0.35f), h * 0.5f, fz + 0.14f),
                    new Vector3(0.14f, h - 0.6f, 0.14f), 0.05f);
                merge.AddBox("ChromeDark", new Vector3(s * (w * 0.5f - 0.35f), 0.35f, fz + 0.3f),
                    new Vector3(0.14f, 0.14f, 0.45f), 0.05f, new Vector3(24f, 0f, 0f));
            }

            for (int f = 0; f < floors; f++)
            {
                float y = WindowY(h, floors, f);
                if (y > h - 0.9f) continue;
                for (int c = 0; c < cols; c++)
                {
                    float x = WindowX(w, cols, c);
                    int hash = Hash3(seed + 101, f, c);
                    // AC unit under some upper windows.
                    if (f >= 1 && (hash & 3) == 0)
                    {
                        merge.AddBox("Chrome", new Vector3(x + 0.42f, y - 1.02f, fz + 0.24f),
                            new Vector3(0.74f, 0.52f, 0.34f), 0.06f);
                        merge.Add("DarkGray", MeshFactory.Disc(0.19f, 16),
                            new Vector3(x + 0.42f, y - 1.02f, fz + 0.42f));
                        merge.AddBox("ChromeDark", new Vector3(x + 0.42f, y - 1.34f, fz + 0.14f),
                            new Vector3(0.6f, 0.08f, 0.2f), 0.03f);
                    }
                    // Shutters on some windows (not where balconies sit).
                    if (!balconies && (hash & 7) == 3)
                    {
                        for (int s = -1; s <= 1; s += 2)
                            merge.AddBox(shutter, new Vector3(x + s * 0.72f, y, fz + 0.1f),
                                new Vector3(0.34f, 1.3f, 0.07f), 0.03f);
                    }
                    // Small sloped awning over some ground-floor windows.
                    if (f == 0 && floors > 1 && (hash & 3) == 2 && Mathf.Abs(x) > 1.3f)
                    {
                        merge.AddBox(awning, new Vector3(x, y + 0.88f, fz + 0.38f),
                            new Vector3(1.45f, 0.09f, 0.85f), 0.04f, new Vector3(18f, 0f, 0f));
                        merge.AddBox("AwningCream", new Vector3(x, y + 0.88f, fz + 0.38f),
                            new Vector3(0.42f, 0.1f, 0.87f), 0.04f, new Vector3(18f, 0f, 0f));
                    }
                }
            }

            // Wall mailbox + number plaque beside the entrance.
            merge.AddBox("MetalGreen", new Vector3(1.55f, 1.35f, fz + 0.18f),
                new Vector3(0.52f, 0.62f, 0.24f), 0.06f);
            merge.AddBox("Gold", new Vector3(1.55f, 1.52f, fz + 0.32f),
                new Vector3(0.36f, 0.07f, 0.04f), 0.02f);
            merge.AddBox("Navy", new Vector3(-1.55f, 2.05f, fz + 0.12f),
                new Vector3(0.58f, 0.42f, 0.08f), 0.04f);
            merge.AddBox("SoftWhite", new Vector3(-1.55f, 2.05f, fz + 0.17f),
                new Vector3(0.34f, 0.2f, 0.04f), 0.05f);

            // Front corner shrubs with flower dots (tall blocks only;
            // houses already get AddGarden).
            if (h >= 9f)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * (w * 0.5f - 1.1f);
                    merge.Add("Leaf", MeshFactory.Ellipsoid(0.85f, 0.62f, 0.7f, 12, 9),
                        new Vector3(x, 0.62f, fz + 0.75f));
                    merge.Add("LeafLight", MeshFactory.Ellipsoid(0.55f, 0.42f, 0.5f, 10, 8),
                        new Vector3(x - s * 0.55f, 0.48f, fz + 0.95f));
                    for (int k = 0; k < 4; k++)
                        merge.Add(k % 2 == 0 ? "FlowerPink" : "FlowerYellow",
                            MeshFactory.Ellipsoid(0.1f, 0.1f, 0.1f, 8, 6),
                            new Vector3(x - 0.45f + k * 0.3f, 1.12f, fz + 1.05f));
                }
            }

            // Roof: solar panels, antenna, satellite dish, front railing.
            if (h >= 8f)
            {
                for (int i = 0; i < 2; i++)
                {
                    float x = -w * 0.22f + i * w * 0.3f;
                    merge.AddBox("SolarPanel", new Vector3(x, h + 0.95f, -d * 0.18f),
                        new Vector3(2.3f, 0.1f, 1.5f), 0.04f, new Vector3(-24f, 0f, 0f));
                    merge.AddBox("ChromeDark", new Vector3(x, h + 0.68f, -d * 0.18f),
                        new Vector3(0.12f, 0.55f, 0.12f), 0.04f);
                }
            }
            if ((seed & 1) == 0)
            {
                float ax = w * 0.36f, az = d * 0.28f;
                merge.Add("ChromeDark", MeshFactory.TaperedY("antenna" + seed, 0.035f, 0.02f, 2.6f, 8),
                    new Vector3(ax, h + 0.45f, az));
                for (int i = 0; i < 3; i++)
                    merge.AddBox("ChromeDark", new Vector3(ax, h + 2.15f + i * 0.42f, az),
                        new Vector3(1.15f - i * 0.28f, 0.05f, 0.05f), 0.02f);
            }
            else
            {
                float dx = -w * 0.36f, dz = d * 0.24f;
                merge.Add("SoftWhite", MeshFactory.Ellipsoid(0.62f, 0.62f, 0.2f, 16, 12),
                    new Vector3(dx, h + 1.25f, dz), new Vector3(-38f, 24f, 0f));
                merge.AddBox("ChromeDark", new Vector3(dx, h + 0.75f, dz),
                    new Vector3(0.1f, 0.9f, 0.1f), 0.04f);
            }
            if (balconies)
            {
                merge.AddBox("ChromeDark", new Vector3(0f, h + 1.28f, fz - 0.15f),
                    new Vector3(w - 0.7f, 0.07f, 0.07f), 0.03f);
                int posts = Mathf.Max(4, Mathf.RoundToInt(w / 1.1f));
                for (int i = 0; i <= posts; i++)
                {
                    float x = -w * 0.5f + 0.35f + i * (w - 0.7f) / posts;
                    merge.AddBox("ChromeDark", new Vector3(x, h + 0.92f, fz - 0.15f),
                        new Vector3(0.06f, 0.78f, 0.06f), 0.02f);
                }
            }
        }

        // ---------------------------------------------------------- authored env prefabs
        static void BuildEnvironmentPrefabs()
        {
            // BuildEnvironmentMaterials runs earlier in BuildPrefabs
            // (BuildingShell facade detail depends on those materials).
            BuildKenneyPrefabs();
            BuildEnvBuildingVariants();
            BuildEnvPropPrefabs();
            Debug.Log("[SceneBuilder] Environment prefabs built: " + Prefabs.Count);
        }

        static void BuildEnvBuildingVariants()
        {
            SavePrefab(BuildingShell("ApartmentCoral", "Coral", 10f, 14f, 9f, 5, 4,
                "RoofTerracotta", 103, true), "ApartmentCoral");
            SavePrefab(BuildingShell("ApartmentSage", "SageWall", 10f, 18f, 9f, 6, 4,
                "RoofGray", 107, true), "ApartmentSage");
            SavePrefab(BuildingShell("OfficeSlate", "SlateWall", 12f, 16f, 10f, 5, 5,
                "RoofBlue", 109), "OfficeSlate");

            var butter = BuildingShell("HouseButter", "ButterWall", 7f, 4.4f, 6f, 1, 3,
                "RoofTerracotta", 113);
            var bl = butter.transform.Find("LOD0");
            Geo(bl, "RoofPrism", MeshFactory.RoofPrism(8.2f, 7.2f, 2.1f),
                M("RoofTerracotta"), new Vector3(0f, 4.75f, 0f));
            AddGarden(bl, "HouseButter", 3.4f);
            SavePrefab(butter, "HouseButter");

            var rose = BuildingShell("HouseRose", "RoseWall", 7.5f, 5f, 6.5f, 2, 3,
                "RoofGray", 127);
            var rl = rose.transform.Find("LOD0");
            Geo(rl, "RoofPrism", MeshFactory.RoofPrism(8.7f, 7.7f, 2.2f),
                M("SlateWall"), new Vector3(0f, 5.35f, 0f));
            AddGarden(rl, "HouseRose", 3.65f);
            SavePrefab(rose, "HouseRose");

            var shop2 = BuildingShell("ShopBakery", "TerracottaWall", 9f, 5.5f, 7f, 1, 4,
                "CanvasYellow", 131);
            var sl = shop2.transform.Find("LOD0");
            AddGlassFront(sl, "ShopBakery", 7.6f, 3.56f);
            AddAwning(sl, "ShopBakery", "CanvasRed", new Vector3(0f, 3.75f, 4.35f), 8.4f, 1.9f);
            AddSign(sl, "ShopBakery", "SignBoard", "CanvasRed",
                new Vector3(0f, 5.0f, 3.62f), 6.4f, 1.0f);
            SavePrefab(shop2, "ShopBakery");
        }

        static GameObject EnvRoot(string name, bool collider, Vector3 colCenter, Vector3 colSize)
        {
            var root = Empty(null, name);
            if (collider)
            {
                var col = root.AddComponent<BoxCollider>();
                col.center = colCenter;
                col.size = colSize;
            }
            return root;
        }

        static void FinishEnvPrefab(GameObject root, string name)
        {
            SetStatic(root);
            SavePrefab(root, name);
        }

        static void BuildEnvPropPrefabs()
        {
            // Bus stop: posts, curved-look roof, glass back/side, bench,
            // ad panel and route sign. Front faces +Z (road).
            {
                var root = EnvRoot("BusStop", true, new Vector3(0f, 1.3f, 0f),
                    new Vector3(4.4f, 2.6f, 1.7f));
                var m = new MergeSet();
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Add("MetalGreen", MeshFactory.TaperedY("buspost" + s, 0.07f, 0.07f, 2.6f, 10),
                        new Vector3(s * 2.0f, 0f, -0.65f));
                    m.Add("MetalGreen", MeshFactory.TaperedY("buspostf" + s, 0.07f, 0.07f, 2.6f, 10),
                        new Vector3(s * 2.0f, 0f, 0.65f));
                }
                m.AddBox("MetalGreen", new Vector3(0f, 2.72f, 0f),
                    new Vector3(4.7f, 0.16f, 1.9f), 0.07f, new Vector3(5f, 0f, 0f));
                m.AddBox("CanvasTeal", new Vector3(0f, 2.86f, 0f),
                    new Vector3(4.7f, 0.12f, 1.9f), 0.06f, new Vector3(5f, 0f, 0f));
                m.AddBox("WindowCool", new Vector3(-0.75f, 1.45f, -0.68f),
                    new Vector3(2.4f, 1.9f, 0.07f), 0.03f);
                m.AddBox("WindowCool", new Vector3(-2.02f, 1.45f, 0f),
                    new Vector3(0.07f, 1.9f, 1.3f), 0.03f);
                m.AddBox("BillboardPink", new Vector3(1.45f, 1.45f, -0.68f),
                    new Vector3(1.15f, 1.9f, 0.09f), 0.04f);
                m.Add("Gold", MeshFactory.Disc(0.34f, 20), new Vector3(1.45f, 1.85f, -0.61f));
                m.AddBox("SoftWhite", new Vector3(1.45f, 1.05f, -0.61f),
                    new Vector3(0.8f, 0.16f, 0.04f), 0.06f);
                for (int i = 0; i < 3; i++)
                    m.AddBox("Wood", new Vector3(-0.55f, 0.58f, -0.42f + i * 0.2f),
                        new Vector3(2.9f, 0.08f, 0.17f), 0.04f);
                m.AddBox("DarkGray", new Vector3(0f, 0.06f, 0f),
                    new Vector3(4.5f, 0.12f, 1.7f), 0.05f);
                m.Build(root.transform, "BusStop_detail");
                var sign = Empty(root.transform, "RouteSign", new Vector3(2.55f, 0f, 0.55f));
                Geo(sign.transform, "Pole", MeshFactory.TaperedY("buspole", 0.05f, 0.05f, 3.1f, 10),
                    M("ChromeDark"), Vector3.zero);
                RBox(sign.transform, "Sign", M("Primary"), new Vector3(0f, 2.95f, 0f),
                    new Vector3(0.72f, 0.72f, 0.1f), 0.14f);
                Geo(sign.transform, "BusIcon", MeshFactory.Disc(0.2f, 18), M("SoftWhite"),
                    new Vector3(0f, 2.95f, 0.07f));
                FinishEnvPrefab(root, "BusStop");
            }

            // Billboards (two colour variants).
            BuildBillboard("Billboard", "BillboardBlue", "Gold");
            BuildBillboard("BillboardPink", "BillboardPink", "SoftWhite");

            // Market stall: counter, produce crates, striped canopy, lanterns.
            {
                var root = EnvRoot("MarketStall", true, new Vector3(0f, 1.2f, 0f),
                    new Vector3(3.4f, 2.4f, 2.0f));
                var m = new MergeSet();
                m.AddBox("Wood", new Vector3(0f, 0.55f, 0.45f),
                    new Vector3(3.2f, 1.1f, 0.9f), 0.06f);
                m.AddBox("WoodDark", new Vector3(0f, 1.14f, 0.45f),
                    new Vector3(3.4f, 0.1f, 1.05f), 0.04f);
                string[] produce = { "ShoeAccent", "LeafLight", "Warning", "Gold" };
                for (int i = 0; i < 4; i++)
                {
                    float x = -1.2f + i * 0.8f;
                    m.AddBox("WoodDark", new Vector3(x, 1.32f, 0.45f),
                        new Vector3(0.68f, 0.26f, 0.62f), 0.04f);
                    for (int k = 0; k < 4; k++)
                        m.Add(produce[i], MeshFactory.Ellipsoid(0.13f, 0.13f, 0.13f, 10, 8),
                            new Vector3(x - 0.16f + (k % 2) * 0.32f, 1.54f,
                                0.32f + (k / 2) * 0.28f));
                }
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        m.Add("WoodDark", MeshFactory.TaperedY("stallpost" + sx + sz,
                            0.06f, 0.06f, 2.7f, 10), new Vector3(sx * 1.6f, 0f, sz * 0.85f));
                for (int i = 0; i < 6; i++)
                {
                    float x = -1.55f + i * 0.62f;
                    m.AddBox(i % 2 == 0 ? "CanvasRed" : "AwningCream",
                        new Vector3(x, 2.92f, 0f), new Vector3(0.64f, 0.09f, 2.3f),
                        0.04f, new Vector3(13f, 0f, 0f));
                }
                for (int i = -1; i <= 1; i++)
                    m.Add("LampWarm", MeshFactory.Ellipsoid(0.11f, 0.14f, 0.11f, 10, 8),
                        new Vector3(i * 1.1f, 2.42f, 0.95f));
                m.AddBox("SignBoard", new Vector3(0f, 2.52f, 0.98f),
                    new Vector3(1.9f, 0.42f, 0.07f), 0.06f);
                m.AddBox("CanvasRed", new Vector3(0f, 2.52f, 1.03f),
                    new Vector3(1.35f, 0.18f, 0.04f), 0.07f);
                m.Build(root.transform, "MarketStall_detail");
                FinishEnvPrefab(root, "MarketStall");
            }

            // Bike rack with three parked bicycles (simplified, merged).
            {
                var root = EnvRoot("BikeRack", true, new Vector3(0f, 0.6f, 0f),
                    new Vector3(3.2f, 1.2f, 1.6f));
                var m = new MergeSet();
                for (int i = 0; i < 4; i++)
                {
                    float x = -1.35f + i * 0.9f;
                    m.Add("ChromeDark", MeshFactory.Tube("rackrail" + i, new[]
                    {
                        new Vector3(x, 0f, -0.45f), new Vector3(x, 0.78f, -0.45f),
                        new Vector3(x, 0.78f, 0.45f), new Vector3(x, 0f, 0.45f),
                    }, 0.04f, 0.04f, 8, false), Vector3.zero);
                }
                string[] bikeMats = { "CarRed", "Teal", "Gold" };
                for (int b = 0; b < 3; b++)
                {
                    float x = -0.9f + b * 0.9f;
                    float zoff = (b % 2 == 0 ? 0.12f : -0.12f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        m.Add("GripBlack", MeshFactory.TorusX(0.33f, 0.045f, 20, 8),
                            new Vector3(x, 0.35f, zoff + s * 0.52f), new Vector3(0f, 90f, 0f));
                        m.Add("Chrome", MeshFactory.TorusX(0.29f, 0.02f, 20, 6),
                            new Vector3(x, 0.35f, zoff + s * 0.52f), new Vector3(0f, 90f, 0f));
                    }
                    m.Add(bikeMats[b], MeshFactory.Tube("parkedbike" + b, new[]
                    {
                        new Vector3(x, 0.35f, zoff - 0.52f), new Vector3(x, 0.82f, zoff - 0.18f),
                        new Vector3(x, 0.88f, zoff + 0.38f), new Vector3(x, 0.35f, zoff + 0.52f),
                    }, 0.035f, 0.035f, 8, false), Vector3.zero);
                    m.AddBox("SeatBrown", new Vector3(x, 0.92f, zoff - 0.22f),
                        new Vector3(0.16f, 0.07f, 0.3f), 0.03f);
                    m.AddBox("GripBlack", new Vector3(x, 1.0f, zoff + 0.42f),
                        new Vector3(0.52f, 0.06f, 0.06f), 0.03f);
                }
                m.Build(root.transform, "BikeRack_detail");
                FinishEnvPrefab(root, "BikeRack");
            }

            // Hedge row segment.
            {
                var root = EnvRoot("HedgeRow", true, new Vector3(0f, 0.55f, 0f),
                    new Vector3(3.8f, 1.1f, 1.0f));
                var m = new MergeSet();
                m.AddBox("SoilDark", new Vector3(0f, 0.12f, 0f),
                    new Vector3(3.8f, 0.24f, 0.95f), 0.08f);
                for (int i = 0; i < 4; i++)
                {
                    float x = -1.42f + i * 0.95f;
                    m.Add(i % 2 == 0 ? "Hedge" : "LeafDark",
                        MeshFactory.Ellipsoid(0.58f, 0.52f, 0.5f, 14, 10),
                        new Vector3(x, 0.68f, 0f));
                    m.Add("LeafLight", MeshFactory.Ellipsoid(0.36f, 0.3f, 0.34f, 10, 8),
                        new Vector3(x + 0.25f, 1.02f, 0.12f));
                    m.Add(i % 2 == 0 ? "FlowerPink" : "FlowerYellow",
                        MeshFactory.Ellipsoid(0.09f, 0.09f, 0.09f, 8, 6),
                        new Vector3(x - 0.2f, 0.95f, 0.42f));
                }
                m.Build(root.transform, "HedgeRow_detail");
                FinishEnvPrefab(root, "HedgeRow");
            }

            // Bollard with reflective band.
            {
                var root = EnvRoot("Bollard", true, new Vector3(0f, 0.45f, 0f),
                    new Vector3(0.36f, 0.9f, 0.36f));
                Geo(root.transform, "Post", MeshFactory.Lathe("bollard", new[]
                {
                    new Vector2(0.19f, 0f), new Vector2(0.16f, 0.12f),
                    new Vector2(0.15f, 0.72f), new Vector2(0.11f, 0.88f),
                    new Vector2(0.001f, 0.94f),
                }, 14), M("MetalGreen"), Vector3.zero);
                Geo(root.transform, "Band", MeshFactory.TaperedY("bollardband",
                    0.165f, 0.165f, 0.14f, 14), M("Reflective"), new Vector3(0f, 0.58f, 0f));
                FinishEnvPrefab(root, "Bollard");
            }

            // Vending machine.
            {
                var root = EnvRoot("VendingMachine", true, new Vector3(0f, 1.0f, 0f),
                    new Vector3(1.15f, 2.0f, 0.8f));
                var m = new MergeSet();
                m.AddBox("CarRed", new Vector3(0f, 1.0f, 0f),
                    new Vector3(1.15f, 2.0f, 0.8f), 0.09f);
                m.AddBox("WindowCool", new Vector3(-0.18f, 1.28f, 0.42f),
                    new Vector3(0.66f, 1.15f, 0.06f), 0.03f);
                string[] cans = { "Gold", "Teal", "FlowerPink", "Success" };
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                        m.AddBox(cans[(r + c) % 4],
                            new Vector3(-0.38f + c * 0.2f, 0.92f + r * 0.36f, 0.46f),
                            new Vector3(0.13f, 0.24f, 0.04f), 0.04f);
                m.AddBox("GripBlack", new Vector3(-0.18f, 0.38f, 0.42f),
                    new Vector3(0.66f, 0.34f, 0.06f), 0.04f);
                m.AddBox("SoftWhite", new Vector3(0.38f, 1.62f, 0.42f),
                    new Vector3(0.3f, 0.42f, 0.05f), 0.03f);
                m.AddBox("LampWarm", new Vector3(0f, 1.92f, 0.42f),
                    new Vector3(0.95f, 0.14f, 0.05f), 0.05f);
                m.Build(root.transform, "VendingMachine_detail");
                FinishEnvPrefab(root, "VendingMachine");
            }

            // Phone booth.
            {
                var root = EnvRoot("PhoneBooth", true, new Vector3(0f, 1.35f, 0f),
                    new Vector3(1.05f, 2.7f, 1.05f));
                var m = new MergeSet();
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        m.AddBox("Warning", new Vector3(sx * 0.46f, 1.25f, sz * 0.46f),
                            new Vector3(0.13f, 2.5f, 0.13f), 0.04f);
                m.AddBox("WindowCool", new Vector3(0f, 1.45f, 0.47f),
                    new Vector3(0.8f, 1.7f, 0.05f), 0.02f);
                m.AddBox("WindowCool", new Vector3(0f, 1.45f, -0.47f),
                    new Vector3(0.8f, 1.7f, 0.05f), 0.02f);
                m.AddBox("WindowCool", new Vector3(0.47f, 1.45f, 0f),
                    new Vector3(0.05f, 1.7f, 0.8f), 0.02f);
                m.AddBox("Warning", new Vector3(0f, 0.3f, 0f),
                    new Vector3(1.0f, 0.6f, 1.0f), 0.06f);
                m.AddBox("SignBoard", new Vector3(0f, 2.42f, 0.5f),
                    new Vector3(0.86f, 0.3f, 0.06f), 0.04f);
                m.AddBox("Primary", new Vector3(0f, 2.42f, 0.54f),
                    new Vector3(0.55f, 0.14f, 0.04f), 0.06f);
                m.Add("RoofRed", MeshFactory.Pyramid(1.35f, 1.35f, 0.5f),
                    new Vector3(0f, 2.58f, 0f));
                m.Build(root.transform, "PhoneBooth_detail");
                FinishEnvPrefab(root, "PhoneBooth");
            }

            // Newspaper box + street clock.
            {
                var root = EnvRoot("NewspaperBox", true, new Vector3(0f, 0.55f, 0f),
                    new Vector3(0.62f, 1.1f, 0.55f));
                var m = new MergeSet();
                m.AddBox("Primary", new Vector3(0f, 0.62f, 0f),
                    new Vector3(0.62f, 0.95f, 0.55f), 0.07f);
                m.AddBox("SignBoard", new Vector3(0f, 0.82f, 0.29f),
                    new Vector3(0.46f, 0.5f, 0.04f), 0.03f);
                m.AddBox("Navy", new Vector3(0f, 0.94f, 0.32f),
                    new Vector3(0.36f, 0.12f, 0.03f), 0.04f);
                m.AddBox("ConcreteDark", new Vector3(0f, 0.62f, 0.32f),
                    new Vector3(0.36f, 0.06f, 0.03f), 0.02f);
                m.AddBox("DarkGray", new Vector3(0f, 0.08f, 0f),
                    new Vector3(0.5f, 0.16f, 0.45f), 0.04f);
                m.Build(root.transform, "NewspaperBox_detail");
                FinishEnvPrefab(root, "NewspaperBox");
            }
            {
                var root = EnvRoot("StreetClock", true, new Vector3(0f, 1.9f, 0f),
                    new Vector3(0.9f, 3.8f, 0.4f));
                Geo(root.transform, "Pole", MeshFactory.TaperedY("clockpole",
                    0.09f, 0.06f, 3.1f, 12), M("MetalGreen"), Vector3.zero);
                Geo(root.transform, "Base", MeshFactory.Lathe("clockbase", new[]
                {
                    new Vector2(0.34f, 0f), new Vector2(0.26f, 0.2f),
                    new Vector2(0.14f, 0.5f),
                }, 14), M("MetalGreen"), Vector3.zero);
                var m = new MergeSet();
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Add("SoftWhite", MeshFactory.Disc(0.44f, 26),
                        new Vector3(0f, 3.45f, s * 0.1f), s > 0 ? Vector3.zero : new Vector3(0f, 180f, 0f));
                    m.Add("Gold", MeshFactory.Ring(0.42f, 0.5f, 26),
                        new Vector3(0f, 3.45f, s * 0.1f), s > 0 ? Vector3.zero : new Vector3(0f, 180f, 0f));
                    m.AddBox("Navy", new Vector3(0f, 3.58f, s * 0.13f),
                        new Vector3(0.06f, 0.3f, 0.03f), 0.02f);
                    m.AddBox("Navy", new Vector3(0.11f, 3.45f, s * 0.13f),
                        new Vector3(0.24f, 0.06f, 0.03f), 0.02f);
                }
                m.Add("Gold", MeshFactory.Ellipsoid(0.11f, 0.11f, 0.11f, 12, 10),
                    new Vector3(0f, 4.08f, 0f));
                m.Build(root.transform, "StreetClock_detail");
                FinishEnvPrefab(root, "StreetClock");
            }

            // Picnic table, gazebo, slide, swing set (park).
            {
                var root = EnvRoot("PicnicTable", true, new Vector3(0f, 0.5f, 0f),
                    new Vector3(2.2f, 1.0f, 1.9f));
                var m = new MergeSet();
                for (int i = 0; i < 3; i++)
                    m.AddBox("Wood", new Vector3(0f, 0.78f, -0.32f + i * 0.32f),
                        new Vector3(2.2f, 0.09f, 0.28f), 0.04f);
                for (int s = -1; s <= 1; s += 2)
                {
                    m.AddBox("Wood", new Vector3(0f, 0.46f, s * 0.78f),
                        new Vector3(2.2f, 0.09f, 0.34f), 0.04f);
                    m.AddBox("WoodDark", new Vector3(s * 0.85f, 0.38f, 0f),
                        new Vector3(0.14f, 0.82f, 1.7f), 0.04f, new Vector3(0f, 0f, s * 18f));
                }
                m.Build(root.transform, "PicnicTable_detail");
                FinishEnvPrefab(root, "PicnicTable");
            }
            {
                var root = EnvRoot("Gazebo", true, new Vector3(0f, 1.8f, 0f),
                    new Vector3(5.4f, 3.6f, 5.4f));
                var m = new MergeSet();
                m.Add("PathStone", MeshFactory.TaperedY("gazebodeck", 2.9f, 3.0f, 0.28f, 8),
                    Vector3.zero);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f;
                    Vector3 p = new Vector3(Mathf.Sin(a) * 2.45f, 0f, Mathf.Cos(a) * 2.45f);
                    m.Add("SoftWhite", MeshFactory.TaperedY("gazebopost" + i, 0.11f, 0.11f, 2.7f, 10),
                        p + new Vector3(0f, 0.28f, 0f));
                    float a2 = (i + 1) / 6f * Mathf.PI * 2f;
                    Vector3 q = new Vector3(Mathf.Sin(a2) * 2.45f, 0f, Mathf.Cos(a2) * 2.45f);
                    if (i != 0) // entrance gap
                    {
                        Vector3 mid = (p + q) * 0.5f;
                        float ang = Mathf.Atan2(q.x - p.x, q.z - p.z) * Mathf.Rad2Deg;
                        m.AddBox("SoftWhite", mid + new Vector3(0f, 1.05f, 0f),
                            new Vector3(0.08f, 0.09f, 2.45f), 0.03f, new Vector3(0f, ang, 0f));
                        m.AddBox("SoftWhite", mid + new Vector3(0f, 0.62f, 0f),
                            new Vector3(0.07f, 0.78f, 2.45f), 0.03f, new Vector3(0f, ang, 0f));
                    }
                }
                m.Add("RoofTerracotta", MeshFactory.Pyramid(6.4f, 6.4f, 1.7f),
                    new Vector3(0f, 3.05f, 0f));
                m.Add("Gold", MeshFactory.Ellipsoid(0.2f, 0.26f, 0.2f, 12, 10),
                    new Vector3(0f, 4.9f, 0f));
                m.AddBox("Wood", new Vector3(0f, 0.62f, -1.5f),
                    new Vector3(2.4f, 0.1f, 0.55f), 0.04f);
                m.Build(root.transform, "Gazebo_detail");
                FinishEnvPrefab(root, "Gazebo");
            }
            {
                var root = EnvRoot("PlaygroundSlide", true, new Vector3(0f, 1.0f, 0f),
                    new Vector3(1.4f, 2.0f, 4.2f));
                var m = new MergeSet();
                m.AddBox("CanvasYellow", new Vector3(0f, 1.05f, 0.75f),
                    new Vector3(0.85f, 0.12f, 3.1f), 0.05f, new Vector3(27f, 0f, 0f));
                for (int s = -1; s <= 1; s += 2)
                    m.AddBox("Warning", new Vector3(s * 0.48f, 1.18f, 0.75f),
                        new Vector3(0.09f, 0.3f, 3.1f), 0.04f, new Vector3(27f, 0f, 0f));
                m.AddBox("Primary", new Vector3(0f, 1.78f, -1.15f),
                    new Vector3(1.15f, 0.14f, 1.15f), 0.05f);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        m.Add("ChromeDark", MeshFactory.TaperedY("slideleg" + sx + sz,
                            0.05f, 0.05f, 1.78f, 8),
                            new Vector3(sx * 0.48f, 0f, -1.15f + sz * 0.48f));
                for (int i = 0; i < 4; i++)
                    m.AddBox("Chrome", new Vector3(0f, 0.42f + i * 0.42f, -1.95f),
                        new Vector3(0.85f, 0.07f, 0.16f), 0.03f);
                m.Add("CanvasTeal", MeshFactory.Pyramid(1.7f, 1.7f, 0.75f),
                    new Vector3(0f, 2.55f, -1.15f));
                m.Build(root.transform, "PlaygroundSlide_detail");
                FinishEnvPrefab(root, "PlaygroundSlide");
            }
            {
                var root = EnvRoot("SwingSet", true, new Vector3(0f, 1.3f, 0f),
                    new Vector3(4.4f, 2.6f, 1.8f));
                var m = new MergeSet();
                m.AddBox("MetalGreen", new Vector3(0f, 2.55f, 0f),
                    new Vector3(4.5f, 0.14f, 0.14f), 0.05f);
                for (int s = -1; s <= 1; s += 2)
                    for (int z = -1; z <= 1; z += 2)
                        m.Add("MetalGreen", MeshFactory.Tube("swingleg" + s + z, new[]
                        {
                            new Vector3(s * 2.05f, 2.55f, 0f),
                            new Vector3(s * 2.25f, 0f, z * 0.85f),
                        }, 0.055f, 0.055f, 8, false), Vector3.zero);
                for (int i = 0; i < 2; i++)
                {
                    float x = -1.05f + i * 2.1f;
                    float tilt = i == 0 ? 7f : -5f;
                    for (int s = -1; s <= 1; s += 2)
                        m.Add("ChromeDark", MeshFactory.Tube("swingchain" + i + s, new[]
                        {
                            new Vector3(x + s * 0.32f, 2.5f, 0f),
                            new Vector3(x + s * 0.32f, 0.72f, tilt * 0.045f),
                        }, 0.022f, 0.022f, 6, false), Vector3.zero);
                    m.AddBox(i == 0 ? "Warning" : "Primary",
                        new Vector3(x, 0.66f, tilt * 0.045f),
                        new Vector3(0.85f, 0.09f, 0.42f), 0.04f, new Vector3(tilt, 0f, 0f));
                }
                m.Build(root.transform, "SwingSet_detail");
                FinishEnvPrefab(root, "SwingSet");
            }

            // Cloud (not static, no shadow; drifted by AmbientLife).
            {
                var root = Empty(null, "Cloud");
                var m = new MergeSet();
                m.Add("CloudWhite", MeshFactory.Ellipsoid(3.4f, 1.05f, 1.7f, 16, 12),
                    Vector3.zero);
                m.Add("CloudWhite", MeshFactory.Ellipsoid(2.1f, 1.35f, 1.5f, 16, 12),
                    new Vector3(-1.7f, 0.55f, 0.2f));
                m.Add("CloudWhite", MeshFactory.Ellipsoid(2.4f, 1.2f, 1.55f, 16, 12),
                    new Vector3(1.8f, 0.42f, -0.15f));
                m.Add("CloudWhite", MeshFactory.Ellipsoid(1.5f, 0.85f, 1.2f, 14, 10),
                    new Vector3(0.35f, 0.95f, 0.45f));
                m.Build(root.transform, "Cloud_detail", false);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    r.receiveShadows = false;
                SavePrefab(root, "Cloud");
            }

            // Bird with WingL/WingR flap pivots (not static).
            {
                var root = Empty(null, "Bird");
                Ell(root.transform, "Body", M("BirdBlue"), Vector3.zero,
                    new Vector3(0.17f, 0.15f, 0.34f));
                Ell(root.transform, "Belly", M("SoftWhite"), new Vector3(0f, -0.07f, 0.06f),
                    new Vector3(0.13f, 0.1f, 0.26f));
                Ell(root.transform, "Head", M("BirdBlue"), new Vector3(0f, 0.12f, 0.34f),
                    new Vector3(0.14f, 0.14f, 0.14f));
                Geo(root.transform, "Beak", MeshFactory.Pyramid(0.11f, 0.24f, 0.09f),
                    M("Gold"), new Vector3(0f, 0.1f, 0.52f), new Vector3(90f, 0f, 0f));
                RBox(root.transform, "Tail", M("BirdBlue"), new Vector3(0f, 0.05f, -0.42f),
                    new Vector3(0.26f, 0.05f, 0.3f), 0.02f, new Vector3(-14f, 0f, 0f));
                for (int s = -1; s <= 1; s += 2)
                {
                    var wing = Empty(root.transform, s < 0 ? "WingL" : "WingR",
                        new Vector3(s * 0.14f, 0.1f, 0f));
                    Ell(wing.transform, "WingMesh", M("BirdBlue"),
                        new Vector3(s * 0.42f, 0f, -0.04f),
                        new Vector3(0.46f, 0.045f, 0.2f));
                }
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                SavePrefab(root, "Bird");
            }
        }

        static void BuildBillboard(string name, string panelMat, string accentMat)
        {
            var root = EnvRoot(name, true, new Vector3(0f, 2.6f, 0f),
                new Vector3(5.6f, 5.2f, 0.8f));
            var m = new MergeSet();
            for (int s = -1; s <= 1; s += 2)
                m.Add("ChromeDark", MeshFactory.TaperedY(name + "pole" + s, 0.14f, 0.11f, 3.4f, 12),
                    new Vector3(s * 1.9f, 0f, -0.25f));
            m.AddBox("DarkGray", new Vector3(0f, 4.55f, -0.12f),
                new Vector3(6.0f, 3.0f, 0.24f), 0.1f);
            m.AddBox(panelMat, new Vector3(0f, 4.55f, 0.04f),
                new Vector3(5.65f, 2.68f, 0.14f), 0.08f);
            m.Add(accentMat, MeshFactory.Disc(0.72f, 26), new Vector3(-1.85f, 4.85f, 0.14f));
            m.Add("SoftWhite", MeshFactory.Disc(0.42f, 22), new Vector3(-1.85f, 4.85f, 0.17f));
            float[] bars = { 2.5f, 1.8f, 2.15f };
            for (int i = 0; i < bars.Length; i++)
                m.AddBox("SoftWhite", new Vector3(-0.55f + bars[i] * 0.5f, 5.25f - i * 0.62f, 0.14f),
                    new Vector3(bars[i], 0.34f, 0.06f), 0.15f);
            for (int i = -2; i <= 2; i++)
                m.Add("LampWarm", MeshFactory.Ellipsoid(0.11f, 0.11f, 0.11f, 10, 8),
                    new Vector3(i * 1.25f, 6.22f, 0.15f));
            m.Build(root.transform, name + "_detail");
            FinishEnvPrefab(root, name);
        }

        // ---------------------------------------------------------- city detailing
        static readonly Vector2[] EnvDeliverySpots =
        {
            new Vector2(-7f, -28.5f), new Vector2(51f, 59.5f),
            new Vector2(-28.5f, -44f), new Vector2(15.5f, -44f),
            new Vector2(28.5f, 0f), new Vector2(-15.5f, 15.5f),
            new Vector2(-59.5f, 28.5f), new Vector2(59.5f, -15.5f),
            new Vector2(-44f, -72.5f), new Vector2(44f, 72.5f),
            new Vector2(72.5f, 44f), new Vector2(-72.5f, -44f),
        };

        static bool NearDeliveryPoint(Vector3 pos, float radius)
        {
            foreach (Vector2 s in EnvDeliverySpots)
            {
                float dx = pos.x - s.x, dz = pos.z - s.y;
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }

        static bool NearCrossing(float t, float margin)
        {
            foreach (float c in Avenues) if (Mathf.Abs(t - c) < margin) return true;
            return false;
        }

        static GameObject PlaceEnv(Transform parent, string prefab, Vector3 pos,
            float rotY, bool tall = false, bool makeStatic = true)
        {
            if (tall && InSpawnClearance(pos)) return null;
            if (!Prefabs.ContainsKey(prefab))
            {
                Debug.LogWarning("[SceneBuilder] Env prefab missing: " + prefab);
                return null;
            }
            var inst = InstantiatePrefab(prefab, parent, pos, rotY);
            if (makeStatic) SetStatic(inst);
            return inst;
        }

        static void BuildEnvironmentDetailing(Transform city)
        {
            var root = Empty(city, "EnvironmentDetailing");
            BuildRoadSurfaceDetail(root.transform);
            BuildSidewalkDetail(root.transform);
            BuildStreetFurniture(root.transform);
            BuildBlockDetailing(root.transform);
            BuildParkDetailing(root.transform);
            BuildSkylineAndSky(root.transform);
            Debug.Log("[SceneBuilder] Environment detailing placed");
        }

        /// <summary>
        /// Merged road-surface detail citywide: asphalt patches, cracks,
        /// drain grates, extra manholes, painted curbs, stop bars, turn
        /// arrows, tactile paving and corner bollards. One draw call per
        /// material; flat decals sit 2-4cm above the asphalt (no z-fight,
        /// no colliders, lanes stay drivable).
        /// </summary>
        static void BuildRoadSurfaceDetail(Transform root)
        {
            var m = new MergeSet();
            int seed = 0;
            foreach (float a in Avenues)
            {
                for (float t = -86f; t <= 86f; t += 11f)
                {
                    seed++;
                    if (NearCrossing(t, 9f)) continue;
                    float jitter = ((Hash3(seed, 3, 7) & 7) - 3.5f) * 0.7f;
                    float laneOff = (seed % 2 == 0 ? 3.4f : -3.4f);
                    // Asphalt repair patches, NS + EW avenues.
                    m.AddBox("AsphaltPatch", new Vector3(a + laneOff, 0.085f, t + jitter),
                        new Vector3(2.1f, 0.03f, 3.3f), 0.12f,
                        new Vector3(0f, (seed % 5 - 2) * 4f, 0f));
                    m.AddBox("AsphaltPatch", new Vector3(t - jitter, 0.095f, a - laneOff),
                        new Vector3(3.3f, 0.03f, 2.1f), 0.12f,
                        new Vector3(0f, (seed % 3 - 1) * 5f, 0f));
                    // Cracks.
                    m.AddBox("GripBlack", new Vector3(a - laneOff * 0.5f, 0.09f, t + 4.5f),
                        new Vector3(0.09f, 0.02f, 2.6f), 0.03f,
                        new Vector3(0f, 18f + (seed % 4) * 14f, 0f));
                    m.AddBox("GripBlack", new Vector3(t + 4.5f, 0.1f, a + laneOff * 0.5f),
                        new Vector3(2.6f, 0.02f, 0.09f), 0.03f,
                        new Vector3(0f, -12f - (seed % 4) * 11f, 0f));
                    // Drain grates at both curbs.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        m.AddBox("GripBlack", new Vector3(a + s * 4.62f, 0.085f, t + 7f),
                            new Vector3(0.55f, 0.03f, 1.25f), 0.04f);
                        m.AddBox("GripBlack", new Vector3(t + 7f, 0.095f, a + s * 4.62f),
                            new Vector3(1.25f, 0.03f, 0.55f), 0.04f);
                        for (int g = -1; g <= 1; g++)
                        {
                            m.AddBox("ChromeDark", new Vector3(a + s * 4.62f, 0.1f, t + 7f + g * 0.38f),
                                new Vector3(0.45f, 0.02f, 0.09f), 0.02f);
                            m.AddBox("ChromeDark", new Vector3(t + 7f + g * 0.38f, 0.11f, a + s * 4.62f),
                                new Vector3(0.09f, 0.02f, 0.45f), 0.02f);
                        }
                    }
                    // Extra manholes offset from the slice-dressing row.
                    if (seed % 2 == 0)
                    {
                        m.Add("DarkGray", MeshFactory.Disc(0.52f, 20),
                            new Vector3(a + 1.3f, 0.088f, t + 5.5f), new Vector3(-90f, 0f, 0f));
                        m.Add("ChromeDark", MeshFactory.Ring(0.36f, 0.48f, 20),
                            new Vector3(a + 1.3f, 0.098f, t + 5.5f), new Vector3(-90f, 0f, 0f));
                        m.Add("DarkGray", MeshFactory.Disc(0.52f, 20),
                            new Vector3(t + 5.5f, 0.098f, a - 1.3f), new Vector3(-90f, 0f, 0f));
                    }
                }
            }

            // Painted curbs, stop bars, turn arrows, tactile paving, bollards.
            foreach (float x in Avenues)
                foreach (float z in Avenues)
                {
                    string curbMat = ((int)(x + z) % 44 == 0) ? "CurbRed" : "CurbYellow";
                    for (int s = -1; s <= 1; s += 2)
                    {
                        m.AddBox(curbMat, new Vector3(x + s * 4.82f, 0.09f, z - 9.5f),
                            new Vector3(0.34f, 0.035f, 6.5f), 0.05f);
                        m.AddBox(curbMat, new Vector3(x + s * 4.82f, 0.09f, z + 9.5f),
                            new Vector3(0.34f, 0.035f, 6.5f), 0.05f);
                        m.AddBox(curbMat, new Vector3(x - 9.5f, 0.1f, z + s * 4.82f),
                            new Vector3(6.5f, 0.035f, 0.34f), 0.05f);
                        m.AddBox(curbMat, new Vector3(x + 9.5f, 0.1f, z + s * 4.82f),
                            new Vector3(6.5f, 0.035f, 0.34f), 0.05f);
                    }
                    // Stop bars on each entry lane.
                    m.AddBox("Crosswalk", new Vector3(x + 2.5f, 0.09f, z - 7.6f),
                        new Vector3(4.4f, 0.03f, 0.55f), 0.05f);
                    m.AddBox("Crosswalk", new Vector3(x - 2.5f, 0.09f, z + 7.6f),
                        new Vector3(4.4f, 0.03f, 0.55f), 0.05f);
                    m.AddBox("Crosswalk", new Vector3(x - 7.6f, 0.1f, z - 2.5f),
                        new Vector3(0.55f, 0.03f, 4.4f), 0.05f);
                    m.AddBox("Crosswalk", new Vector3(x + 7.6f, 0.1f, z + 2.5f),
                        new Vector3(0.55f, 0.03f, 4.4f), 0.05f);
                    // Straight-ahead lane arrows before the junction.
                    AddRoadArrow(m, new Vector3(x + 2.5f, 0.09f, z - 12.5f), 0f);
                    AddRoadArrow(m, new Vector3(x - 2.5f, 0.09f, z + 12.5f), 180f);
                    AddRoadArrow(m, new Vector3(x - 12.5f, 0.1f, z - 2.5f), 90f);
                    AddRoadArrow(m, new Vector3(x + 12.5f, 0.1f, z + 2.5f), -90f);
                    // Tactile paving dots + corner bollards.
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = new Vector3(x + sx * 6.4f, 0f, z + sz * 6.4f);
                            for (int i = 0; i < 3; i++)
                                for (int j = 0; j < 3; j++)
                                    m.Add("Tactile", MeshFactory.Disc(0.09f, 10),
                                        corner + new Vector3((i - 1) * 0.34f, 0.2f, (j - 1) * 0.34f),
                                        new Vector3(-90f, 0f, 0f));
                            if (!InSpawnClearance(corner))
                            {
                                m.Add("MetalGreen", MeshFactory.Lathe("cornerbollard", new[]
                                {
                                    new Vector2(0.19f, 0f), new Vector2(0.15f, 0.15f),
                                    new Vector2(0.14f, 0.72f), new Vector2(0.001f, 0.92f),
                                }, 12), corner + new Vector3(sx * 1.15f, 0.18f, sz * 1.15f));
                                m.Add("Reflective", MeshFactory.TaperedY("cornerbollardband",
                                    0.155f, 0.155f, 0.13f, 12),
                                    corner + new Vector3(sx * 1.15f, 0.72f, sz * 1.15f));
                            }
                        }
                }
            m.Build(root, "Env_roadsurface", false);
        }

        static void AddRoadArrow(MergeSet m, Vector3 pos, float rotY)
        {
            m.Add("Crosswalk", MeshFactory.Extrude("roadarrow", new[]
            {
                new Vector2(-0.28f, -1.5f), new Vector2(0.28f, -1.5f),
                new Vector2(0.28f, 0.35f), new Vector2(0.85f, 0.35f),
                new Vector2(0f, 1.55f), new Vector2(-0.85f, 0.35f),
                new Vector2(-0.28f, 0.35f),
            }, 0.03f), pos, new Vector3(90f, rotY, 0f));
        }

        /// <summary>
        /// Sidewalk paving detail: expansion joints, alternating outer
        /// paving bands and coloured corner pads, merged citywide.
        /// </summary>
        static void BuildSidewalkDetail(Transform root)
        {
            var m = new MergeSet();
            float[] segCenters = { -83f, -44f, 0f, 44f, 83f };
            float[] segLengths = { 24f, 34f, 34f, 34f, 24f };
            int seed = 0;
            foreach (float a in Avenues)
                for (int sIdx = 0; sIdx < segCenters.Length; sIdx++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        seed++;
                        float off = side * 6.5f;
                        string band = seed % 3 == 0 ? "BrickLight"
                            : seed % 3 == 1 ? "ConcreteLight" : "PathStone";
                        // Outer paving band along the building edge.
                        m.AddBox(band, new Vector3(a + side * 7.72f, 0.195f, segCenters[sIdx]),
                            new Vector3(0.55f, 0.03f, segLengths[sIdx]), 0.04f);
                        m.AddBox(band, new Vector3(segCenters[sIdx], 0.195f, a + side * 7.72f),
                            new Vector3(segLengths[sIdx], 0.03f, 0.55f), 0.04f);
                        // Expansion joints across the walk.
                        for (float t = segCenters[sIdx] - segLengths[sIdx] * 0.5f + 2.2f;
                             t < segCenters[sIdx] + segLengths[sIdx] * 0.5f; t += 4.4f)
                        {
                            m.AddBox("ConcreteDark", new Vector3(a + off, 0.192f, t),
                                new Vector3(3f, 0.025f, 0.12f), 0.02f);
                            m.AddBox("ConcreteDark", new Vector3(t, 0.192f, a + off),
                                new Vector3(0.12f, 0.025f, 3f), 0.02f);
                        }
                    }
            m.Build(root, "Env_sidewalks", false);
        }

        /// <summary>
        /// Dense street furniture on every avenue sidewalk outer edge
        /// (pedestrian route centre stays clear), plus construction
        /// clusters, power poles with sagging wires, and parked Kenney
        /// cars in the lots / block driveways.
        /// </summary>
        static void BuildStreetFurniture(Transform root)
        {
            string[] cycle =
            {
                "BusStop", "Bench", "Planter", "BikeRack", "Hydrant", "FlowerBed",
                "MarketStall", "TrashBin", "HedgeRow", "StreetSign", "KenneyFenceLow",
                "VendingMachine", "Bollard", "Billboard", "NewspaperBox", "KenneyPlanter",
                "PhoneBooth", "StreetClock", "Dumpster", "Parasol", "BillboardPink",
                "NatureBush", "FlowerRed", "GrassTuft",
            };
            string[] tall = { "BusStop", "MarketStall", "Billboard", "BillboardPink",
                              "PhoneBooth", "StreetClock" };
            string[] trees = { "NatureOak", "KenneyTreeLarge", "NaturePine",
                               "Tree", "NatureConeTree", "KenneyTreeSmall", "TreePine" };
            int placed = 0;
            for (int ai = 0; ai < Avenues.Length; ai++)
            {
                float a = Avenues[ai];
                for (int side = -1; side <= 1; side += 2)
                {
                    int idx = ai * 7 + (side > 0 ? 3 : 0);
                    for (float t = -84f + (side > 0 ? 6.8f : 0f); t <= 84f; t += 13.6f)
                    {
                        idx++;
                        if (NearCrossing(t, 11.5f)) continue;
                        string prefab = cycle[Mathf.Abs(Hash3(ai, side, idx)) % cycle.Length];
                        bool isTall = System.Array.IndexOf(tall, prefab) >= 0;
                        // NS avenue sidewalk.
                        Vector3 posNS = new Vector3(a + side * 7.45f, 0.18f, t);
                        if (!NearDeliveryPoint(posNS, 4.2f) &&
                            PlaceEnv(root, prefab, posNS, side > 0 ? -90f : 90f, isTall) != null)
                            placed++;
                        // EW avenue sidewalk (different pick).
                        string prefab2 = cycle[Mathf.Abs(Hash3(idx, ai, side)) % cycle.Length];
                        bool isTall2 = System.Array.IndexOf(tall, prefab2) >= 0;
                        Vector3 posEW = new Vector3(t, 0.18f, a + side * 7.45f);
                        if (!NearDeliveryPoint(posEW, 4.2f) &&
                            PlaceEnv(root, prefab2, posEW, side > 0 ? 180f : 0f, isTall2) != null)
                            placed++;
                        // Street tree between furniture slots.
                        if (idx % 2 == 0)
                        {
                            string tree = trees[Mathf.Abs(Hash3(idx, 11, ai)) % trees.Length];
                            Vector3 treeNS = new Vector3(a + side * 7.55f, 0.18f, t + 6.8f);
                            if (!NearCrossing(t + 6.8f, 10f) && !NearDeliveryPoint(treeNS, 3.5f))
                                PlaceEnv(root, tree, treeNS, idx * 37f, true);
                            Vector3 treeEW = new Vector3(t + 6.8f, 0.18f, a - side * 7.55f);
                            if (!NearCrossing(t + 6.8f, 10f) && !NearDeliveryPoint(treeEW, 3.5f))
                                PlaceEnv(root, tree, treeEW, idx * -29f, true);
                        }
                    }
                }
            }

            // Construction clusters: cones + barrier + fence + work light.
            Vector3[] clusters =
            {
                new Vector3(-29.2f, 0.18f, 38f), new Vector3(59.2f, 0.18f, -38f),
                new Vector3(-38f, 0.18f, -59.2f), new Vector3(38f, 0.18f, 72.8f),
            };
            foreach (Vector3 c in clusters)
            {
                PlaceEnv(root, "ConstructionFence", c, 90f);
                PlaceEnv(root, "RoadBarrier", c + new Vector3(0f, 0f, 3.4f), 90f);
                PlaceEnv(root, "WorkLight", c + new Vector3(0.6f, 0f, -3.2f), -90f);
                PlaceEnv(root, "Dumpster", c + new Vector3(0.4f, 0f, 6.2f), 90f);
                for (int i = 0; i < 4; i++)
                    PlaceEnv(root, i % 2 == 0 ? "TrafficCone" : "ConeFlat",
                        c + new Vector3(-0.9f, 0f, -4.5f + i * 2.6f), i * 40f);
            }

            // Power poles + sagging wires along the west and north avenues.
            BuildPowerLine(root, true, -74.6f);
            BuildPowerLine(root, false, 74.6f);

            // Extra parked cars in both lots (centre row) + speed bumps.
            string[] parked = { "ParkedSedan", "ParkedTaxi", "ParkedSuv",
                                "ParkedVan", "ParkedDelivery" };
            foreach (Vector3 lot in new[] { new Vector3(-44f, 0f, -44f), new Vector3(44f, 0f, -44f) })
            {
                for (int i = 0; i < 3; i++)
                    PlaceEnv(root, parked[(i + (lot.x > 0 ? 2 : 0)) % parked.Length],
                        lot + new Vector3(-7f + i * 7f, 0.14f, 0f), i % 2 == 0 ? 90f : -90f);
                var bump = new MergeSet();
                for (int i = 0; i < 6; i++)
                    bump.AddBox(i % 2 == 0 ? "CurbYellow" : "GripBlack",
                        lot + new Vector3(-10f + i * 1.05f, 0.2f, 11.5f),
                        new Vector3(1.05f, 0.14f, 0.7f), 0.06f);
                bump.Build(root, "Env_speedbump_" + (lot.x > 0 ? "E" : "W"), false);
                PlaceEnv(root, "TrafficCone", lot + new Vector3(11f, 0.14f, 11f), 20f);
                PlaceEnv(root, "BikeRack", lot + new Vector3(11f, 0.14f, -11f), 180f);
            }
            Debug.Log("[SceneBuilder] Street furniture placed: " + placed);
        }

        static void BuildPowerLine(Transform root, bool vertical, float fixedCoord)
        {
            var wires = new MergeSet();
            Vector3 prevTop = Vector3.zero;
            bool first = true;
            for (float t = -80f; t <= 80f; t += 26.7f)
            {
                Vector3 pos = vertical
                    ? new Vector3(fixedCoord, 0.18f, t)
                    : new Vector3(t, 0.18f, fixedCoord);
                PlaceEnv(root, "PowerPole", pos, vertical ? 90f : 0f, true);
                Vector3 top = pos + new Vector3(0f, 7.9f, 0f);
                if (!first)
                {
                    for (int w = -1; w <= 1; w += 2)
                    {
                        Vector3 off = vertical
                            ? new Vector3(w * 1.9f, 0f, 0f)
                            : new Vector3(0f, 0f, w * 1.9f);
                        Vector3 a = prevTop + off, b = top + off;
                        var pts = new Vector3[7];
                        for (int i = 0; i < 7; i++)
                        {
                            float u = i / 6f;
                            pts[i] = Vector3.Lerp(a, b, u) -
                                     new Vector3(0f, Mathf.Sin(u * Mathf.PI) * 1.15f, 0f);
                        }
                        wires.Add("GripBlack",
                            MeshFactory.Tube("powerwire_" + (vertical ? "V" : "H") + t + "_" + w,
                                pts, 0.035f, 0.035f, 6, false), Vector3.zero);
                    }
                }
                prevTop = top;
                first = false;
            }
            wires.Build(root, "Env_powerwires_" + (vertical ? "V" : "H"), false);
        }

        /// <summary>
        /// Per-block dressing: hedge/fence frontage, corner flower beds and
        /// nature trees, market stall / billboard / dumpster / parked car
        /// on a deterministic subset of blocks.
        /// </summary>
        static void BuildBlockDetailing(Transform root)
        {
            float[,] intervals = { { -95f, -74f }, { -58f, -30f }, { -14f, 14f },
                                   { 30f, 58f }, { 74f, 95f } };
            string[] cornerTrees = { "NatureOak", "NaturePalm", "KenneyTreeLarge",
                                     "NatureConeTree", "NaturePine" };
            string[] parked = { "ParkedSedan", "ParkedSuv", "ParkedTaxi", "ParkedVan" };
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 5; j++)
                {
                    if ((i == 2 && j == 3) || (i == 1 && j == 1) || (i == 3 && j == 1))
                        continue; // park + parking lots handled elsewhere
                    float x0 = intervals[i, 0], x1 = intervals[i, 1];
                    float z0 = intervals[j, 0], z1 = intervals[j, 1];
                    float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
                    int hash = Mathf.Abs(Hash3(i, j, 77));

                    // Hedge / low-fence frontage along the south edge.
                    for (int k = 0; k < 3; k++)
                    {
                        float x = cx - 8.4f + k * 8.4f;
                        if (x < x0 + 2.4f || x > x1 - 2.4f) continue;
                        string front = (hash + k) % 3 == 0 ? "KenneyFenceLow" : "HedgeRow";
                        Vector3 pos = new Vector3(x, 0.12f, z0 + 1.15f);
                        if (!NearDeliveryPoint(pos, 4f))
                            PlaceEnv(root, front, pos, 0f);
                    }
                    // Corner flower bed + nature tree.
                    Vector3 bedPos = new Vector3(x0 + 2.6f, 0.12f, z1 - 2.2f);
                    PlaceEnv(root, hash % 2 == 0 ? "FlowerBed" : "KenneyPlanter",
                        bedPos, 90f);
                    Vector3 treePos = new Vector3(x1 - 2.6f, 0.12f, z0 + 2.6f);
                    PlaceEnv(root, cornerTrees[hash % cornerTrees.Length],
                        treePos, hash % 360, true);
                    // Scattered nature accents.
                    PlaceEnv(root, "NatureBush",
                        new Vector3(x0 + 2.2f, 0.12f, cz), hash % 180);
                    PlaceEnv(root, hash % 2 == 0 ? "FlowerYellow" : "GrassTuft",
                        new Vector3(x1 - 2.0f, 0.12f, cz + 3f), hash % 90);
                    PlaceEnv(root, "StonePath",
                        new Vector3(cx, 0.14f, z0 + 2.6f), (hash % 4) * 90f);

                    // One feature per block on a rotating subset.
                    switch (hash % 5)
                    {
                        case 0:
                            PlaceEnv(root, "MarketStall",
                                new Vector3(cx, 0.12f, z1 - 2.4f), 180f, true);
                            break;
                        case 1:
                            PlaceEnv(root, hash % 2 == 0 ? "Billboard" : "BillboardPink",
                                new Vector3(x0 + 3.4f, 0.12f, cz), -90f, true);
                            break;
                        case 2:
                            PlaceEnv(root, parked[hash % parked.Length],
                                new Vector3(cx + 6f, 0.12f, z1 - 2.8f), 90f);
                            PlaceEnv(root, "TrafficCone",
                                new Vector3(cx + 3.6f, 0.12f, z1 - 2.8f), 30f);
                            break;
                        case 3:
                            PlaceEnv(root, "Dumpster",
                                new Vector3(x1 - 2.8f, 0.12f, z1 - 2.6f), 180f);
                            PlaceEnv(root, "BikeRack",
                                new Vector3(cx - 6f, 0.12f, z1 - 2.4f), 180f);
                            break;
                        default:
                            PlaceEnv(root, "BusStop",
                                new Vector3(cx, 0.12f, z1 - 2.2f), 180f, true);
                            break;
                    }
                }
        }

        /// <summary>
        /// Park enrichment around the existing fountain (block centre
        /// 0,44): gazebo, playground, picnic tables, nature planting,
        /// parasols, market stall at the south entrance, fountain ducks.
        /// Paths (x=0 / z=44 cross) and fountain radius stay clear.
        /// </summary>
        static void BuildParkDetailing(Transform root)
        {
            PlaceEnv(root, "Gazebo", new Vector3(-8f, 0.12f, 48.5f), 35f, true); // clear of park tree (-9.5,53.5)
            PlaceEnv(root, "PlaygroundSlide", new Vector3(7f, 0.12f, 50.5f), -35f, true); // clear of park tree (9.5,53.5)
            PlaceEnv(root, "SwingSet", new Vector3(9f, 0.12f, 36.5f), 90f, true);
            PlaceEnv(root, "PicnicTable", new Vector3(-8.5f, 0.12f, 36.5f), 20f);
            PlaceEnv(root, "PicnicTable", new Vector3(-4.5f, 0.12f, 54f), -15f);
            PlaceEnv(root, "Parasol", new Vector3(-8.5f, 0.12f, 36.5f), 0f);
            PlaceEnv(root, "MarketStall", new Vector3(5.5f, 0.12f, 32.8f), 180f, true);
            PlaceEnv(root, "BikeRack", new Vector3(-5.5f, 0.12f, 32.8f), 180f);
            PlaceEnv(root, "StreetClock", new Vector3(2.6f, 0.12f, 40.5f), 0f, true);
            PlaceEnv(root, "NaturePalm", new Vector3(-11f, 0.12f, 44f), 40f, true);
            PlaceEnv(root, "NaturePalm", new Vector3(11f, 0.12f, 44f), -60f, true);
            PlaceEnv(root, "NatureOak", new Vector3(-11f, 0.12f, 55f), 15f, true);
            PlaceEnv(root, "NatureOak", new Vector3(11.5f, 0.12f, 33f), 80f, true);

            // Planting ring: rocks, bushes, flowers, grass, mushrooms, stump.
            string[] accents = { "NatureRock", "NatureBush", "FlowerRed", "GrassTuft",
                                 "FlowerYellow", "Mushrooms", "TreeStump", "NatureBush" };
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                float r = 6.2f + (i % 3) * 2.6f;
                Vector3 pos = new Vector3(Mathf.Sin(a) * r, 0.12f, 44f + Mathf.Cos(a) * r);
                if (Mathf.Abs(pos.x) < 2.4f || Mathf.Abs(pos.z - 44f) < 2.4f) continue;
                PlaceEnv(root, accents[i % accents.Length], pos, i * 47f);
            }
            // Hedge segments framing the south entrance.
            PlaceEnv(root, "HedgeRow", new Vector3(-7.5f, 0.12f, 31.2f), 0f);
            PlaceEnv(root, "HedgeRow", new Vector3(9.5f, 0.12f, 31.2f), 0f);
            PlaceEnv(root, "KenneyFence", new Vector3(-11.5f, 0.12f, 38f), 90f);
            PlaceEnv(root, "KenneyFence", new Vector3(11.5f, 0.12f, 50f), 90f);

            // Ducks on the fountain rim (authored Bird prefab, static).
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.2f + 0.6f;
                Vector3 pos = new Vector3(Mathf.Sin(a) * 2.6f, 0.95f, 44f + Mathf.Cos(a) * 2.6f);
                var duck = PlaceEnv(root, "Bird", pos, a * Mathf.Rad2Deg + 90f);
                if (duck != null) duck.transform.localScale = Vector3.one * 0.85f;
            }
        }

        /// <summary>
        /// Distant skyline ring + hills outside the boundary hedge, drifting
        /// clouds, circling bird flocks and cheap ambient particles
        /// (fountain sparkle, park leaves, spawn-avenue pollen).
        /// </summary>
        static void BuildSkylineAndSky(Transform root)
        {
            string[] skyline = { "SkylineA", "SkylineC", "SkylineF", "SkylineH",
                                 "SkylineWide", "KenneyTowerB", "KenneyTowerD" };
            for (int i = 0; i < 42; i++)
            {
                float a = i / 42f * Mathf.PI * 2f;
                float r = 126f + (i % 4) * 11f;
                Vector3 pos = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                float rotY = Mathf.Atan2(-pos.x, -pos.z) * Mathf.Rad2Deg;
                PlaceEnv(root, skyline[i % skyline.Length], pos, rotY + (i % 3 - 1) * 14f);
            }
            // Rolling hills behind the skyline.
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + 0.35f;
                float r = 178f + (i % 3) * 14f;
                Vector3 pos = new Vector3(Mathf.Sin(a) * r, -5f, Mathf.Cos(a) * r);
                var hill = Ell(root, "Hill", M(i % 2 == 0 ? "HillGreen" : "HillGreenDark"),
                    pos, new Vector3(38f + (i % 3) * 9f, 13f + (i % 2) * 4f, 30f));
                var hr = hill.GetComponent<Renderer>();
                hr.shadowCastingMode = ShadowCastingMode.Off;
                hr.receiveShadows = false;
                SetStatic(hill);
            }

            // Clouds + bird flocks, wired to one AmbientLife component.
            var ambient = Empty(root, "AmbientLife");
            var life = ambient.AddComponent<AmbientLife>();
            var cloudList = new List<Transform>();
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + (i % 3) * 0.22f;
                float r = 42f + (i % 5) * 22f;
                Vector3 pos = new Vector3(Mathf.Sin(a) * r, 56f + (i % 4) * 8f,
                    Mathf.Cos(a) * r);
                var cloud = InstantiatePrefab("Cloud", ambient.transform, pos, i * 27f);
                cloud.transform.localScale = Vector3.one * (1.7f + (i % 4) * 0.55f);
                cloudList.Add(cloud.transform);
            }
            life.clouds = cloudList.ToArray();

            var flockList = new List<Transform>();
            var wingL = new List<Transform>();
            var wingR = new List<Transform>();
            Vector3[] flockCentres =
            {
                new Vector3(0f, 34f, -18f), new Vector3(-38f, 39f, 28f),
                new Vector3(44f, 36f, 54f),
            };
            for (int f = 0; f < flockCentres.Length; f++)
            {
                var flock = Empty(ambient.transform, "BirdFlock" + f, flockCentres[f]);
                for (int b = 0; b < 5; b++)
                {
                    Vector3 offset = new Vector3((b - 2) * 1.7f,
                        (b % 2) * 0.55f, -Mathf.Abs(b - 2) * 1.5f);
                    var bird = InstantiatePrefab("Bird", flock.transform, offset, 0f);
                    bird.transform.localScale = Vector3.one * 1.15f;
                    Transform wl = FindDeep(bird.transform, "WingL");
                    Transform wr = FindDeep(bird.transform, "WingR");
                    if (wl != null) wingL.Add(wl);
                    if (wr != null) wingR.Add(wr);
                }
                flockList.Add(flock.transform);
            }
            life.birdFlocks = flockList.ToArray();
            life.wingL = wingL.ToArray();
            life.wingR = wingR.ToArray();

            // Ambient particles (authored, looping, tiny budgets).
            MakeAmbientParticles(root, "FountainSparkle", new Vector3(0f, 3.1f, 44f),
                new Color(0.65f, 0.88f, 1f, 0.85f), 0.09f, 16f, 1.15f, 0.4f,
                new Vector3(1.6f, 0.6f, 1.6f), 1.7f);
            MakeAmbientParticles(root, "ParkLeaves", new Vector3(0f, 5.5f, 44f),
                new Color(0.45f, 0.8f, 0.4f, 0.9f), 0.15f, 7f, 6f, 0.1f,
                new Vector3(23f, 5f, 23f), 0.45f);
            MakeAmbientParticles(root, "ParkPetals", new Vector3(-6f, 4f, 50f),
                new Color(0.98f, 0.62f, 0.78f, 0.9f), 0.11f, 5f, 5.5f, 0.08f,
                new Vector3(14f, 4f, 14f), 0.4f);
            MakeAmbientParticles(root, "SpawnPollen", new Vector3(22f, 3.2f, -44f),
                new Color(1f, 0.92f, 0.62f, 0.75f), 0.07f, 6f, 5f, 0.02f,
                new Vector3(15f, 3.5f, 34f), 0.35f);
        }

        static void MakeAmbientParticles(Transform parent, string name, Vector3 pos,
            Color color, float size, float rate, float lifetime, float gravity,
            Vector3 boxSize, float speed)
        {
            var go = Empty(parent, name, pos);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 4f;
            main.loop = true;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = color;
            main.maxParticles = 140;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Material mat;
            if (!Mats.TryGetValue("EnvParticle", out mat))
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
                mat = new Material(shader) { name = "EnvParticle" };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                AssetDatabase.CreateAsset(mat, MatDir + "/EnvParticle.mat");
                Mats["EnvParticle"] = mat;
            }
            renderer.sharedMaterial = mat;
        }
    }
}
