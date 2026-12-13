using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// ART POLISH (Workstream B): hero prefabs rebuilt from shaped geometry
    /// (MeshFactory lathe/tube/rounded-box/torus/extrude + merged static
    /// detail) instead of raw primitives. Contracts kept stable:
    ///  - prefab names unchanged (plus new CustomerHouse/TreePine/Planter/
    ///    FlowerBed/Bush),
    ///  - courier/pedestrian pivots Body/Head/ArmL/ArmR/LegL/LegR/EyelidL/R
    ///    (new sub-pivots Spine/Elbow/Knee/Ankle/Helmet/Hair/Bag added),
    ///  - vehicle wheels named Wheel* (WheelF* steered), paint-tinted
    ///    renderers named Body*, traffic lamps LampR/LampA/LampG.
    /// </summary>
    public static partial class SceneBuilder
    {
        static void BuildPrefabs()
        {
            MeshFactory.ResetForBuild();
            BuildArtMaterials();
            BuildEnvironmentMaterials(); // ENVIRONMENT: facade detail needs these
            BuildBuildingPrefabs();
            BuildPropPrefabs();
            BuildEnvironmentPrefabs(); // ENVIRONMENT: Kenney CC0 + authored props
            BuildCharacterPrefabs();
            BuildVehiclePrefabs();
            BuildPackageAndMarkerPrefabs();
            BuildVfxPrefabs();
            BuildRowPrefab();
            Debug.Log("[SceneBuilder] Prefabs built: " + Prefabs.Count);
        }

        // ---------------------------------------------------------- art materials
        // Extra palette for the polish pass. Registered into the same Mats
        // dictionary SceneBuilder.BuildMaterials fills, so M("...") works.
        static Material ArtMat(string name, string hex, float smoothness = 0.14f,
            float emissive = 0f, float metallic = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = name };
            Color c = Palette.Hex(hex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (emissive > 0f)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * emissive);
            }
            UnityEditor.AssetDatabase.CreateAsset(m, MatDir + "/" + name + ".mat");
            Mats[name] = m;
            return m;
        }

        static void BuildArtMaterials()
        {
            ArtMat("HairBrown", "#4A3226", 0.25f);
            ArtMat("HairBlack", "#2B2320", 0.25f);
            ArtMat("HairBlond", "#D9A85C", 0.25f);
            ArtMat("IrisBrown", "#5A3A22", 0.35f);
            ArtMat("Cheek", "#F49B8A", 0.1f);
            ArtMat("Lip", "#C65B4E", 0.2f);
            ArtMat("UniformDark", "#1B4F9E", 0.18f);
            ArtMat("Reflective", "#EAF4FF", 0.4f, 0.55f);
            ArtMat("ShoeAccent", "#FF7847", 0.3f);
            ArtMat("WindowWarm", "#FFD98A", 0.25f, 0.85f);
            ArtMat("WindowCool", "#9FD4EE", 0.55f, 0.12f);
            ArtMat("InteriorGlow", "#FFC98A", 0.1f, 1.1f);
            ArtMat("AwningCream", "#FFF3E0", 0.12f);
            ArtMat("Water", "#4FB3D9", 0.65f, 0.08f);
            ArtMat("ChromeDark", "#8A96A6", 0.55f, 0f, 0.35f);
            ArtMat("GripBlack", "#2A2E36", 0.35f);
            ArtMat("SeatBrown", "#8A5A38", 0.3f);
            ArtMat("DoorTeal", "#1F8A80", 0.25f);
            ArtMat("FlowerPink", "#F2789F", 0.15f);
            ArtMat("FlowerYellow", "#FFD94D", 0.15f);
            ArtMat("FlowerPurple", "#9B7EDE", 0.15f);
            ArtMat("Hedge", "#2F8F57", 0.08f);
            ArtMat("PathStone", "#CFC8B8", 0.1f);
            ArtMat("RoofTerracotta", "#C96F4A", 0.15f);
            ArtMat("BrickLight", "#D08A6A", 0.12f);
            ArtMat("MirrorGlass", "#BFE3F2", 0.85f, 0f, 0.2f);
            ArtMat("SignBoard", "#FFF8EC", 0.2f);
            ArtMat("SoilDark", "#5A4230", 0.05f);
            ArtMat("BikeLane", "#2E9E7B", 0.1f);
        }

        // ---------------------------------------------------------- geometry helpers
        /// <summary>Mesh part from MeshFactory geometry (no collider by default).</summary>
        static GameObject Geo(Transform parent, string name, Mesh mesh, Material mat,
            Vector3 pos, Vector3 euler = default(Vector3), Vector3 scale = default(Vector3),
            bool collider = false, bool castShadow = true)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale == default(Vector3) ? Vector3.one : scale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collider)
            {
                var col = go.AddComponent<BoxCollider>();
                col.size = mesh.bounds.size;
                col.center = mesh.bounds.center;
            }
            return go;
        }

        static GameObject RBox(Transform p, string n, Material m, Vector3 pos, Vector3 size,
            float radius = 0.06f, Vector3 euler = default(Vector3), bool collider = false)
        {
            int seg = radius > 0.14f ? 4 : 3;
            return Geo(p, n, MeshFactory.RoundedBox(size.x, size.y, size.z, radius, seg),
                m, pos, euler, default(Vector3), collider);
        }

        static GameObject Ell(Transform p, string n, Material m, Vector3 pos, Vector3 radii,
            Vector3 euler = default(Vector3))
        {
            return Geo(p, n, MeshFactory.Ellipsoid(radii.x, radii.y, radii.z), m, pos, euler);
        }

        static GameObject TubeGeo(Transform p, string n, Material m, string key,
            Vector3[] points, float r0, float r1, int seg = 10)
        {
            return Geo(p, n, MeshFactory.Tube(key, points, r0, r1, seg), m, Vector3.zero);
        }

        /// <summary>
        /// Collects many small parts grouped by material and bakes each group
        /// into a single merged mesh (one draw call per material). This is
        /// what keeps window grids / spokes / fences cheap.
        /// </summary>
        class MergeSet
        {
            readonly Dictionary<string, List<MeshFactory.Part>> _byMat =
                new Dictionary<string, List<MeshFactory.Part>>();

            public void Add(string mat, Mesh mesh, Vector3 pos,
                Vector3 euler = default(Vector3), Vector3 scale = default(Vector3))
            {
                List<MeshFactory.Part> list;
                if (!_byMat.TryGetValue(mat, out list))
                {
                    list = new List<MeshFactory.Part>();
                    _byMat[mat] = list;
                }
                list.Add(new MeshFactory.Part(mesh, pos, Quaternion.Euler(euler),
                    scale == default(Vector3) ? Vector3.one : scale));
            }

            public void AddBox(string mat, Vector3 pos, Vector3 size, float radius = 0.03f,
                Vector3 euler = default(Vector3))
            {
                Add(mat, MeshFactory.RoundedBox(size.x, size.y, size.z, radius, 2), pos, euler);
            }

            public void Build(Transform parent, string keyPrefix, bool castShadow = true)
            {
                foreach (var kv in _byMat)
                {
                    if (kv.Value.Count == 0) continue;
                    Geo(parent, "Merged_" + kv.Key,
                        MeshFactory.Combine(keyPrefix + "_" + kv.Key, kv.Value),
                        M(kv.Key), Vector3.zero, default(Vector3), default(Vector3),
                        false, castShadow);
                }
            }
        }

        static int Hash3(int a, int b, int c)
        {
            int h = a * 374761393 + b * 668265263 + c * 2147483647;
            h = (h ^ (h >> 13)) * 1274126177;
            return h ^ (h >> 16);
        }

        // ---------------------------------------------------------- buildings
        /// <summary>
        /// Stylized rounded building: beveled body, plinth, parapet + inset
        /// roof with AC/vents, framed window grid (merged, some warm-lit),
        /// door with canopy + lanterns. LOD1 is body/roof/dark window planes.
        /// </summary>
        static GameObject BuildingShell(string name, string bodyMat, float w, float h, float d,
            int floors, int cols, string roofMat, int seed = 0, bool balconies = false)
        {
            var root = Empty(null, name);
            var lod0 = Empty(root.transform, "LOD0");
            var lod1 = Empty(root.transform, "LOD1");
            Transform l0 = lod0.transform;

            RBox(l0, "Body", M(bodyMat), new Vector3(0f, h * 0.5f, 0f),
                new Vector3(w, h, d), 0.32f, default(Vector3), true);
            // Plinth + cornice bands.
            RBox(l0, "Plinth", M("Gray"), new Vector3(0f, 0.32f, 0f),
                new Vector3(w + 0.24f, 0.64f, d + 0.24f), 0.1f);
            RBox(l0, "Cornice", M("SoftWhite"), new Vector3(0f, h - 0.18f, 0f),
                new Vector3(w + 0.3f, 0.36f, d + 0.3f), 0.12f);
            // Parapet + inset roof.
            RBox(l0, "Parapet", M(roofMat), new Vector3(0f, h + 0.22f, 0f),
                new Vector3(w + 0.44f, 0.5f, d + 0.44f), 0.16f);
            RBox(l0, "RoofDeck", M("RoofGray"), new Vector3(0f, h + 0.42f, 0f),
                new Vector3(w - 0.5f, 0.16f, d - 0.5f), 0.06f);

            var merge = new MergeSet();
            // Roof clutter: AC boxes, vent pipes, water tank on tall blocks.
            int acCount = h > 12f ? 3 : 1;
            for (int i = 0; i < acCount; i++)
            {
                float ax = -w * 0.28f + i * w * 0.28f;
                float az = (Hash3(seed, i, 7) % 2 == 0 ? -1f : 1f) * d * 0.22f;
                merge.AddBox("ChromeDark", new Vector3(ax, h + 0.85f, az),
                    new Vector3(1.3f, 0.75f, 1.0f), 0.08f);
                merge.Add("DarkGray", MeshFactory.TaperedY("vent" + seed + "_" + i, 0.16f, 0.2f, 0.7f, 10),
                    new Vector3(ax + 1.1f, h + 0.5f, az));
            }
            if (h > 18f)
            {
                merge.Add("Wood", MeshFactory.TaperedY("tank" + seed, 1.15f, 1.25f, 2.0f, 14),
                    new Vector3(w * 0.3f, h + 0.9f, -d * 0.25f));
                merge.Add(roofMat, MeshFactory.Pyramid(2.9f, 2.9f, 1.0f),
                    new Vector3(w * 0.3f, h + 2.9f, -d * 0.25f));
            }

            // Window grid front/back (+ sides on larger blocks), merged.
            AddWindowWall(merge, w, h, d, floors, cols, seed, 1);
            AddWindowWall(merge, w, h, d, floors, cols, seed + 31, -1);
            if (w >= 10f && h >= 12f)
            {
                AddWindowSide(merge, w, h, d, floors, 3, seed + 57, 1);
                AddWindowSide(merge, w, h, d, floors, 3, seed + 83, -1);
            }
            if (balconies)
                AddBalconies(merge, w, h, d, floors, cols);

            // Entrance: frame, door, knob, canopy, lanterns, step, mat.
            float fz = d * 0.5f;
            merge.AddBox("SoftWhite", new Vector3(0f, 1.35f, fz + 0.06f),
                new Vector3(1.7f, 2.7f, 0.16f), 0.06f);
            merge.AddBox("DoorTeal", new Vector3(0f, 1.28f, fz + 0.13f),
                new Vector3(1.3f, 2.45f, 0.12f), 0.05f);
            merge.AddBox("WindowWarm", new Vector3(0f, 1.95f, fz + 0.2f),
                new Vector3(0.7f, 0.8f, 0.05f), 0.03f);
            merge.Add("Gold", MeshFactory.Ellipsoid(0.07f, 0.07f, 0.07f, 10, 8),
                new Vector3(0.45f, 1.25f, fz + 0.24f));
            merge.AddBox("PathStone", new Vector3(0f, 0.1f, fz + 0.75f),
                new Vector3(2.4f, 0.2f, 1.5f), 0.06f);
            merge.AddBox("Warning", new Vector3(0f, 0.22f, fz + 0.55f),
                new Vector3(1.5f, 0.05f, 0.8f), 0.02f);
            for (int s = -1; s <= 1; s += 2)
            {
                merge.Add("LampWarm", MeshFactory.Ellipsoid(0.13f, 0.16f, 0.13f, 10, 8),
                    new Vector3(s * 1.35f, 2.5f, fz + 0.22f));
                merge.AddBox("DarkGray", new Vector3(s * 1.35f, 2.72f, fz + 0.14f),
                    new Vector3(0.34f, 0.08f, 0.3f), 0.03f);
            }
            RBox(l0, "Canopy", M(roofMat), new Vector3(0f, 2.95f, fz + 0.55f),
                new Vector3(2.6f, 0.16f, 1.3f), 0.07f, new Vector3(10f, 0f, 0f));
            // ENVIRONMENT: AC/shutters/awnings/drainpipes/roof clutter.
            AddFacadeDetail(merge, w, h, d, floors, cols, seed, balconies);
            merge.Build(l0, name + "_detail");

            // LOD1: silhouette + dark window planes.
            RBox(lod1.transform, "Body", M(bodyMat), new Vector3(0f, h * 0.5f, 0f),
                new Vector3(w, h, d), 0.32f, default(Vector3), true);
            RBox(lod1.transform, "Parapet", M(roofMat), new Vector3(0f, h + 0.22f, 0f),
                new Vector3(w + 0.44f, 0.5f, d + 0.44f), 0.16f);
            var lodMerge = new MergeSet();
            for (int f = 0; f < floors; f++)
            {
                float y = WindowY(h, floors, f);
                for (int c = 0; c < cols; c++)
                {
                    float x = WindowX(w, cols, c);
                    lodMerge.AddBox("GlassDark", new Vector3(x, y, d * 0.5f + 0.04f),
                        new Vector3(0.95f, 1.2f, 0.08f), 0.03f);
                    lodMerge.AddBox("GlassDark", new Vector3(x, y, -d * 0.5f - 0.04f),
                        new Vector3(0.95f, 1.2f, 0.08f), 0.03f);
                }
            }
            lodMerge.Build(lod1.transform, name + "_lod1", false);

            AddLod(root, lod0, lod1);
            SetStatic(root);
            return root;
        }

        static float WindowY(float h, int floors, int f)
        {
            float top = h - 1.5f;
            float bottom = floors == 1 ? Mathf.Min(2.9f, h * 0.55f) : 3.1f;
            if (floors == 1) return bottom;
            return bottom + f * (top - bottom) / (floors - 1);
        }

        static float WindowX(float w, int cols, int c)
        {
            return cols == 1 ? 0f : -w * 0.36f + c * (w * 0.72f / (cols - 1));
        }

        static void AddWindowWall(MergeSet merge, float w, float h, float d,
            int floors, int cols, int seed, int side)
        {
            float z = side * (d * 0.5f + 0.05f);
            for (int f = 0; f < floors; f++)
            {
                float y = WindowY(h, floors, f);
                if (y > h - 0.9f) continue;
                for (int c = 0; c < cols; c++)
                {
                    float x = WindowX(w, cols, c);
                    if (side > 0 && f == 0 && Mathf.Abs(x) < 1.3f && floors > 1) continue; // door
                    bool warm = (Hash3(seed, f, c) & 3) == 0;
                    merge.AddBox("SoftWhite", new Vector3(x, y, z),
                        new Vector3(1.06f, 1.32f, 0.12f), 0.05f);
                    merge.AddBox(warm ? "WindowWarm" : "WindowCool",
                        new Vector3(x, y, z + side * 0.05f),
                        new Vector3(0.9f, 1.16f, 0.08f), 0.04f);
                    merge.AddBox("SoftWhite", new Vector3(x, y, z + side * 0.1f),
                        new Vector3(0.07f, 1.16f, 0.04f), 0.02f);
                    merge.AddBox("SoftWhite", new Vector3(x, y - 0.72f, z + side * 0.08f),
                        new Vector3(1.2f, 0.12f, 0.24f), 0.04f);
                    // Flower box on some ground-floor windows.
                    if (f == 0 && (Hash3(seed, c, 99) & 1) == 0)
                    {
                        merge.AddBox("WoodDark", new Vector3(x, y - 0.92f, z + side * 0.16f),
                            new Vector3(1.1f, 0.24f, 0.3f), 0.05f);
                        for (int k = -1; k <= 1; k++)
                            merge.Add(k == 0 ? "FlowerPink" : "LeafLight",
                                MeshFactory.Ellipsoid(0.14f, 0.12f, 0.14f, 8, 6),
                                new Vector3(x + k * 0.34f, y - 0.74f, z + side * 0.16f));
                    }
                }
            }
        }

        static void AddWindowSide(MergeSet merge, float w, float h, float d,
            int floors, int cols, int seed, int side)
        {
            float x = side * (w * 0.5f + 0.05f);
            for (int f = 0; f < floors; f++)
            {
                float y = WindowY(h, floors, f);
                if (y > h - 0.9f) continue;
                for (int c = 0; c < cols; c++)
                {
                    float z = cols == 1 ? 0f : -d * 0.32f + c * (d * 0.64f / (cols - 1));
                    bool warm = (Hash3(seed, f, c) & 3) == 1;
                    merge.AddBox("SoftWhite", new Vector3(x, y, z),
                        new Vector3(0.12f, 1.32f, 1.06f), 0.05f);
                    merge.AddBox(warm ? "WindowWarm" : "WindowCool",
                        new Vector3(x + side * 0.05f, y, z),
                        new Vector3(0.08f, 1.16f, 0.9f), 0.04f);
                }
            }
        }

        static void AddBalconies(MergeSet merge, float w, float h, float d, int floors, int cols)
        {
            float fz = d * 0.5f;
            for (int f = 1; f < floors; f++)
            {
                float y = WindowY(h, floors, f) - 0.85f;
                for (int c = 0; c < cols; c += 2)
                {
                    float x = WindowX(w, cols, c);
                    merge.AddBox("SoftWhite", new Vector3(x, y, fz + 0.55f),
                        new Vector3(1.9f, 0.14f, 1.1f), 0.05f);
                    merge.AddBox("ChromeDark", new Vector3(x, y + 0.55f, fz + 1.05f),
                        new Vector3(1.9f, 0.08f, 0.08f), 0.03f);
                    for (int k = -3; k <= 3; k++)
                        merge.AddBox("ChromeDark", new Vector3(x + k * 0.28f, y + 0.3f, fz + 1.05f),
                            new Vector3(0.05f, 0.55f, 0.05f), 0.02f);
                    merge.Add("Leaf", MeshFactory.Ellipsoid(0.3f, 0.24f, 0.3f, 10, 8),
                        new Vector3(x + 0.6f, y + 0.3f, fz + 0.8f));
                }
            }
        }

        /// <summary>Striped sloped awning with scalloped edge (merged).</summary>
        static void AddAwning(Transform parent, string key, string stripeMat,
            Vector3 centre, float width, float depth)
        {
            var merge = new MergeSet();
            int slats = Mathf.Max(4, Mathf.RoundToInt(width / 0.85f));
            float slatW = width / slats;
            for (int i = 0; i < slats; i++)
            {
                float x = -width * 0.5f + slatW * (i + 0.5f);
                merge.AddBox(i % 2 == 0 ? stripeMat : "AwningCream",
                    new Vector3(x, 0f, 0f), new Vector3(slatW + 0.02f, 0.1f, depth), 0.04f);
                merge.Add(i % 2 == 0 ? stripeMat : "AwningCream",
                    MeshFactory.Ellipsoid(slatW * 0.5f, 0.16f, 0.1f, 10, 8),
                    new Vector3(x, -0.1f, depth * 0.5f));
            }
            var holder = Empty(parent, "Awning", centre);
            holder.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);
            merge.Build(holder.transform, key + "_awning");
        }

        /// <summary>Sign board with trim, icon disc and lettering bars.</summary>
        static void AddSign(Transform parent, string key, string boardMat, string trimMat,
            Vector3 pos, float width, float height)
        {
            var merge = new MergeSet();
            merge.AddBox(boardMat, Vector3.zero, new Vector3(width, height, 0.18f), 0.09f);
            merge.AddBox(trimMat, new Vector3(0f, height * 0.5f - 0.09f, 0.08f),
                new Vector3(width - 0.2f, 0.12f, 0.08f), 0.04f);
            merge.AddBox(trimMat, new Vector3(0f, -height * 0.5f + 0.09f, 0.08f),
                new Vector3(width - 0.2f, 0.12f, 0.08f), 0.04f);
            // Lettering suggestion: rounded bars of varied length.
            float[] bars = { 0.34f, 0.2f, 0.28f, 0.16f, 0.3f };
            float x = -width * 0.5f + 1.15f;
            for (int i = 0; i < bars.Length; i++)
            {
                float bw = bars[i] * width * 0.42f;
                if (x + bw > width * 0.5f - 0.3f) break;
                merge.AddBox(trimMat, new Vector3(x + bw * 0.5f, 0f, 0.11f),
                    new Vector3(bw, height * 0.34f, 0.06f), 0.08f);
                x += bw + 0.28f;
            }
            var holder = Empty(parent, "Sign", pos);
            merge.Build(holder.transform, key + "_sign");
        }

        static void BuildBuildingPrefabs()
        {
            // House: pitched terracotta roof, chimney, dormer, garden.
            var house = BuildingShell("House", "Cream", 7f, 4.2f, 6f, 1, 3, "RoofRed", 11);
            var hl = house.transform.Find("LOD0");
            Geo(hl, "RoofPrism", MeshFactory.RoofPrism(8.2f, 7.2f, 2.2f),
                M("RoofTerracotta"), new Vector3(0f, 4.55f, 0f));
            RBox(hl, "RidgeBeam", M("RoofRed"), new Vector3(0f, 6.78f, 0f),
                new Vector3(0.35f, 0.22f, 7.3f), 0.09f);
            RBox(hl, "Chimney", M("Brick"), new Vector3(2.2f, 6.1f, -1.2f),
                new Vector3(0.85f, 1.9f, 0.85f), 0.1f);
            RBox(hl, "ChimneyCap", M("PathStone"), new Vector3(2.2f, 7.1f, -1.2f),
                new Vector3(1.05f, 0.18f, 1.05f), 0.06f);
            // Dormer with warm window.
            RBox(hl, "Dormer", M("Cream"), new Vector3(-1.8f, 5.15f, 2.35f),
                new Vector3(1.3f, 1.3f, 1.1f), 0.1f);
            Geo(hl, "DormerRoof", MeshFactory.RoofPrism(1.7f, 1.5f, 0.65f),
                M("RoofTerracotta"), new Vector3(-1.8f, 5.8f, 2.35f));
            RBox(hl, "DormerWindow", M("WindowWarm"), new Vector3(-1.8f, 5.2f, 2.95f),
                new Vector3(0.8f, 0.9f, 0.1f), 0.05f);
            AddGarden(hl, "House", 3.4f);
            SavePrefab(house, "House");

            var houseBlue = BuildingShell("HouseBlue", "SkyBlue", 7f, 4.6f, 6f, 2, 3, "RoofBlue", 23);
            var hbl = houseBlue.transform.Find("LOD0");
            Geo(hbl, "RoofPrism", MeshFactory.RoofPrism(8.2f, 7.2f, 2.0f),
                M("RoofBlue"), new Vector3(0f, 4.95f, 0f));
            RBox(hbl, "RidgeBeam", M("Navy"), new Vector3(0f, 6.98f, 0f),
                new Vector3(0.35f, 0.22f, 7.3f), 0.09f);
            AddGarden(hbl, "HouseBlue", 3.4f);
            SavePrefab(houseBlue, "HouseBlue");

            SavePrefab(BuildingShell("Apartment", "Peach", 10f, 16f, 9f, 5, 4, "RoofGray", 37, true), "Apartment");
            SavePrefab(BuildingShell("ApartmentMint", "Mint", 10f, 20f, 9f, 6, 4, "RoofGray", 41, true), "ApartmentMint");
            SavePrefab(BuildingShell("TowerLavender", "Lavender", 11f, 26f, 10f, 8, 4, "RoofBlue", 43, true), "TowerLavender");
            SavePrefab(BuildingShell("OfficeBlock", "Sand", 12f, 13f, 10f, 4, 5, "RoofGray", 47), "OfficeBlock");

            SavePrefab(BuildShop(), "Shop");
            SavePrefab(Restaurant("RestaurantPizza", "Coral", "RoofRed", "Gold", true), "RestaurantPizza");
            SavePrefab(Restaurant("RestaurantBurger", "Gold", "WoodDark", "Warning", false), "RestaurantBurger");
            SavePrefab(BuildCustomerHouse(), "CustomerHouse");

            // Garage: wide, roller door with slats, sign, tyre stack, cones.
            var garage = BuildingShell("Garage", "Gray", 12f, 5f, 9f, 1, 4, "DarkGray", 53);
            var gl = garage.transform.Find("LOD0");
            var gm = new MergeSet();
            gm.AddBox("Chrome", new Vector3(-2f, 1.95f, 4.56f), new Vector3(5f, 3.9f, 0.14f), 0.05f);
            for (int i = 0; i < 6; i++)
                gm.AddBox("ChromeDark", new Vector3(-2f, 0.55f + i * 0.62f, 4.66f),
                    new Vector3(5f, 0.12f, 0.06f), 0.03f);
            gm.AddBox("WindowCool", new Vector3(-2f, 3.35f, 4.66f), new Vector3(4.2f, 0.55f, 0.06f), 0.03f);
            for (int i = 0; i < 3; i++)
                gm.Add("Tire", MeshFactory.TorusX(0.34f, 0.15f, 20, 10),
                    new Vector3(4.6f, 0.32f + i * 0.3f, 5.1f), new Vector3(0f, 0f, 90f));
            for (int i = 0; i < 2; i++)
            {
                gm.Add("ShoeAccent", MeshFactory.TaperedY("cone" + i, 0.3f, 0.06f, 0.75f, 12),
                    new Vector3(-5.2f + i * 1.4f, 0f, 5.6f));
                gm.Add("SoftWhite", MeshFactory.TaperedY("coneband" + i, 0.21f, 0.15f, 0.18f, 12),
                    new Vector3(-5.2f + i * 1.4f, 0.3f, 5.6f));
            }
            gm.Build(gl, "Garage_detail");
            AddSign(gl, "Garage", "Primary", "SoftWhite", new Vector3(0f, 4.55f, 4.62f), 7f, 0.95f);
            SavePrefab(garage, "Garage");

            // HQ: glass tower + gold crown + helipad + entrance canopy.
            var hq = BuildingShell("Headquarters", "Navy", 12f, 24f, 11f, 8, 5, "Gold", 59);
            var ql = hq.transform.Find("LOD0");
            var qm = new MergeSet();
            qm.AddBox("Glass", new Vector3(0f, 13f, 5.56f), new Vector3(10f, 19f, 0.12f), 0.05f);
            for (int i = 0; i < 9; i++)
                qm.AddBox("Chrome", new Vector3(0f, 4.6f + i * 2.1f, 5.64f),
                    new Vector3(10f, 0.14f, 0.06f), 0.03f);
            for (int i = -2; i <= 2; i++)
                qm.AddBox("Chrome", new Vector3(i * 2f, 13f, 5.64f),
                    new Vector3(0.14f, 19f, 0.06f), 0.03f);
            qm.Build(ql, "HQ_glass");
            AddSign(ql, "Headquarters", "Gold", "Navy", new Vector3(0f, 3.4f, 5.7f), 8f, 1.2f);
            Geo(ql, "Helipad", MeshFactory.TaperedY("helipad", 3.4f, 3.4f, 0.18f, 28),
                M("DarkGray"), new Vector3(0f, 24.5f, 0f));
            Geo(ql, "HelipadRing", MeshFactory.Ring(2.2f, 2.7f, 36),
                M("Gold"), new Vector3(0f, 24.7f, 0f), new Vector3(-90f, 0f, 0f));
            RBox(ql, "HelipadH", M("SoftWhite"), new Vector3(0f, 24.7f, 0f),
                new Vector3(0.35f, 0.05f, 1.6f), 0.02f);
            SavePrefab(hq, "Headquarters");
        }

        static void AddGarden(Transform l0, string key, float frontZ)
        {
            var merge = new MergeSet();
            for (int s = -1; s <= 1; s += 2)
            {
                merge.Add("Leaf", MeshFactory.Ellipsoid(0.75f, 0.6f, 0.75f, 14, 10),
                    new Vector3(s * 3.0f, 0.55f, frontZ + 0.4f));
                merge.Add("LeafLight", MeshFactory.Ellipsoid(0.5f, 0.42f, 0.5f, 12, 9),
                    new Vector3(s * 2.45f, 0.42f, frontZ + 0.85f));
                merge.AddBox("SoilDark", new Vector3(s * 2.7f, 0.1f, frontZ + 0.55f),
                    new Vector3(1.9f, 0.2f, 1.1f), 0.06f);
                string[] flowers = { "FlowerPink", "FlowerYellow", "FlowerPurple" };
                for (int i = 0; i < 5; i++)
                    merge.Add(flowers[(i + (s > 0 ? 1 : 0)) % 3],
                        MeshFactory.Ellipsoid(0.11f, 0.11f, 0.11f, 8, 6),
                        new Vector3(s * 2.7f - 0.7f + i * 0.35f, 0.34f, frontZ + 0.95f));
            }
            // Stepping stones to the door.
            for (int i = 0; i < 3; i++)
                merge.Add("PathStone", MeshFactory.TaperedY("stone" + key + i, 0.42f, 0.46f, 0.09f, 12),
                    new Vector3((i % 2 == 0 ? -0.18f : 0.18f), 0.02f, frontZ + 1.3f + i * 0.75f));
            merge.Build(l0, key + "_garden");
        }

        static GameObject BuildShop()
        {
            var shop = BuildingShell("Shop", "SoftWhite", 9f, 5.5f, 7f, 1, 4, "Teal", 61);
            var sl = shop.transform.Find("LOD0");
            AddGlassFront(sl, "Shop", 7.6f, 3.56f);
            AddAwning(sl, "Shop", "Teal", new Vector3(0f, 3.75f, 4.35f), 8.4f, 1.9f);
            AddSign(sl, "Shop", "Teal", "SoftWhite", new Vector3(0f, 5.0f, 3.62f), 6.4f, 1.0f);
            // Crates with produce outside.
            var merge = new MergeSet();
            for (int i = 0; i < 3; i++)
            {
                float x = -3.2f + i * 1.15f;
                merge.AddBox("Wood", new Vector3(x, 0.32f, 4.6f), new Vector3(1.0f, 0.55f, 0.8f), 0.05f);
                string[] produce = { "ShoeAccent", "LeafLight", "Warning" };
                for (int k = 0; k < 4; k++)
                    merge.Add(produce[i], MeshFactory.Ellipsoid(0.17f, 0.17f, 0.17f, 10, 8),
                        new Vector3(x - 0.28f + (k % 2) * 0.5f, 0.72f, 4.45f + (k / 2) * 0.34f));
            }
            merge.Build(sl, "Shop_crates");
            return shop;
        }

        /// <summary>Glowing shop/restaurant glass front with mullions + door.</summary>
        static void AddGlassFront(Transform l0, string key, float width, float z)
        {
            var merge = new MergeSet();
            merge.AddBox("InteriorGlow", new Vector3(0f, 1.7f, z - 0.12f),
                new Vector3(width, 3.0f, 0.1f), 0.04f);
            merge.AddBox("WindowCool", new Vector3(0f, 1.7f, z),
                new Vector3(width, 3.0f, 0.08f), 0.04f);
            int panes = Mathf.Max(3, Mathf.RoundToInt(width / 1.6f));
            for (int i = 0; i <= panes; i++)
            {
                float x = -width * 0.5f + i * (width / panes);
                merge.AddBox("DarkGray", new Vector3(x, 1.7f, z + 0.06f),
                    new Vector3(0.12f, 3.1f, 0.1f), 0.03f);
            }
            merge.AddBox("DarkGray", new Vector3(0f, 3.28f, z + 0.06f),
                new Vector3(width + 0.15f, 0.16f, 0.12f), 0.04f);
            merge.AddBox("DarkGray", new Vector3(0f, 0.14f, z + 0.06f),
                new Vector3(width + 0.15f, 0.28f, 0.12f), 0.04f);
            // Interior silhouettes: counter + hanging lamps read through glass.
            merge.AddBox("WoodDark", new Vector3(-width * 0.22f, 0.75f, z - 0.05f),
                new Vector3(width * 0.4f, 0.9f, 0.06f), 0.03f);
            for (int i = -1; i <= 1; i++)
                merge.Add("LampWarm", MeshFactory.Ellipsoid(0.17f, 0.2f, 0.17f, 10, 8),
                    new Vector3(i * width * 0.28f, 2.75f, z - 0.02f));
            merge.Build(l0, key + "_glassfront", false);
        }

        /// <summary>
        /// Hero restaurant: big readable sign with food icon, striped awning,
        /// glowing entrance, menu boards, outdoor tables, string lights and a
        /// marked pickup zone. Must read instantly as the pickup point.
        /// </summary>
        static GameObject Restaurant(string name, string body, string roof, string sign, bool pizza)
        {
            var root = BuildingShell(name, body, 10f, 5.5f, 8f, 1, 4, roof, pizza ? 67 : 71);
            var l = root.transform.Find("LOD0");
            AddGlassFront(l, name, 8.4f, 4.06f);
            AddAwning(l, name, sign, new Vector3(0f, 3.85f, 4.95f), 9.2f, 2.1f);
            AddSign(l, name, "SignBoard", sign, new Vector3(0f, 5.05f, 4.14f), 7.6f, 1.25f);
            AddFoodIcon(l, name, pizza, new Vector3(-3.05f, 5.05f, 4.32f), 0.52f);

            var merge = new MergeSet();
            // Roof pole sign with glowing ball + icon.
            merge.Add("DarkGray", MeshFactory.TaperedY(name + "_pole", 0.09f, 0.09f, 2.6f, 10),
                new Vector3(4.1f, 5.6f, 3.4f));
            merge.Add("LampWarm", MeshFactory.Ellipsoid(0.62f, 0.62f, 0.62f, 16, 12),
                new Vector3(4.1f, 8.55f, 3.4f));
            // String lights across the front (catenary-ish sag, emissive bulbs).
            for (int s = 0; s < 2; s++)
            {
                float zBase = 5.9f;
                float x0 = -4.4f + s * 4.4f, x1 = x0 + 4.4f;
                var pts = new Vector3[7];
                for (int i = 0; i < 7; i++)
                {
                    float t = i / 6f;
                    pts[i] = new Vector3(Mathf.Lerp(x0, x1, t),
                        3.55f - Mathf.Sin(t * Mathf.PI) * 0.45f, zBase);
                    if (i > 0 && i < 6)
                        merge.Add(i % 2 == 0 ? "LampWarm" : sign,
                            MeshFactory.Ellipsoid(0.09f, 0.11f, 0.09f, 8, 6),
                            pts[i] + new Vector3(0f, -0.13f, 0f));
                }
                merge.Add("GripBlack", MeshFactory.Tube(name + "_string" + s, pts, 0.018f, 0.018f, 6, false),
                    Vector3.zero);
            }
            // Menu A-boards flanking the door.
            for (int s = -1; s <= 1; s += 2)
            {
                merge.AddBox("WoodDark", new Vector3(s * 2.6f, 0.62f, 5.15f),
                    new Vector3(0.95f, 1.3f, 0.08f), 0.03f, new Vector3(-14f, s * -12f, 0f));
                merge.AddBox("SignBoard", new Vector3(s * 2.6f, 0.66f, 5.22f),
                    new Vector3(0.78f, 1.05f, 0.05f), 0.02f, new Vector3(-14f, s * -12f, 0f));
                for (int r = 0; r < 3; r++)
                    merge.AddBox(sign, new Vector3(s * 2.6f, 0.95f - r * 0.3f, 5.27f),
                        new Vector3(0.55f - r * 0.1f, 0.09f, 0.03f), 0.03f,
                        new Vector3(-14f, s * -12f, 0f));
            }
            // Planters with flowers along the front.
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                float x = i * 2.05f;
                merge.AddBox("WoodDark", new Vector3(x, 0.3f, 4.85f),
                    new Vector3(1.5f, 0.55f, 0.6f), 0.06f);
                merge.Add("Leaf", MeshFactory.Ellipsoid(0.65f, 0.32f, 0.3f, 12, 9),
                    new Vector3(x, 0.68f, 4.85f));
                for (int k = -1; k <= 1; k++)
                    merge.Add(k == 0 ? "FlowerYellow" : "FlowerPink",
                        MeshFactory.Ellipsoid(0.11f, 0.11f, 0.11f, 8, 6),
                        new Vector3(x + k * 0.42f, 0.92f, 4.95f));
            }
            merge.Build(l, name + "_front");

            // Outdoor tables with umbrellas + chairs.
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 3.1f;
                var t = Empty(l, "OutdoorTable", new Vector3(x, 0f, 6.9f));
                Geo(t.transform, "TableTop", MeshFactory.TaperedY(name + "_table", 0.68f, 0.72f, 0.09f, 18),
                    M("SoftWhite"), new Vector3(0f, 0.72f, 0f));
                Geo(t.transform, "TableLeg", MeshFactory.TaperedY(name + "_tableleg", 0.07f, 0.07f, 0.72f, 10),
                    M("DarkGray"), Vector3.zero);
                Geo(t.transform, "UmbrellaPole", MeshFactory.TaperedY(name + "_pole2", 0.04f, 0.04f, 1.9f, 8),
                    M("WoodDark"), new Vector3(0f, 0.6f, 0f));
                Geo(t.transform, "Umbrella",
                    MeshFactory.Lathe(name + "_umbrella", new[]
                    {
                        new Vector2(1.25f, 0f), new Vector2(1.05f, 0.22f),
                        new Vector2(0.55f, 0.48f), new Vector2(0.06f, 0.66f),
                    }, 14),
                    M(sign), new Vector3(0f, 2.05f, 0f));
                for (int s = -1; s <= 1; s += 2)
                {
                    RBox(t.transform, "ChairSeat", M("Wood"), new Vector3(s * 1.05f, 0.48f, 0f),
                        new Vector3(0.55f, 0.09f, 0.55f), 0.04f);
                    RBox(t.transform, "ChairBack", M("Wood"), new Vector3(s * 1.32f, 0.85f, 0f),
                        new Vector3(0.09f, 0.75f, 0.55f), 0.04f);
                }
            }

            // Pickup zone: painted ring + post sign with bag icon.
            Geo(l, "PickupRing", MeshFactory.Ring(1.15f, 1.5f, 36), M("Gold"),
                new Vector3(3.4f, 0.06f, 6.6f), new Vector3(-90f, 0f, 0f),
                default(Vector3), false, false);
            var post = Empty(l, "PickupPost", new Vector3(4.9f, 0f, 6.6f));
            Geo(post.transform, "Post", MeshFactory.TaperedY(name + "_pickpost", 0.06f, 0.06f, 2.1f, 10),
                M("DarkGray"), Vector3.zero);
            RBox(post.transform, "PickupSign", M("BagRed"), new Vector3(0f, 2.35f, 0f),
                new Vector3(0.95f, 0.95f, 0.14f), 0.18f);
            RBox(post.transform, "PickupBagIcon", M("SoftWhite"), new Vector3(0f, 2.3f, 0.1f),
                new Vector3(0.5f, 0.55f, 0.06f), 0.08f);
            var handlePts = new Vector3[7];
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Deg2Rad * (i * 30f);
                handlePts[i] = new Vector3(Mathf.Cos(a) * 0.16f,
                    2.56f + Mathf.Sin(a) * 0.16f, 0.1f);
            }
            TubeGeo(post.transform, "PickupBagHandle", M("SoftWhite"),
                name + "_pickhandle", handlePts, 0.035f, 0.035f, 8);
            // Reconstruction v1.1: Food/Furniture/KayKit dressing.
            AddRestaurantProps(l, pizza);
            return root;
        }

        static void AddFoodIcon(Transform parent, string key, bool pizza, Vector3 pos, float scale)
        {
            var icon = Empty(parent, "FoodIcon", pos);
            if (pizza)
            {
                Geo(icon.transform, "PizzaBase", MeshFactory.Disc(scale, 24), M("BurgerBun"),
                    Vector3.zero);
                Geo(icon.transform, "PizzaCheese", MeshFactory.Disc(scale * 0.82f, 24), M("Gold"),
                    new Vector3(0f, 0f, 0.03f));
                var merge = new MergeSet();
                Vector2[] dots = { new Vector2(-0.4f, 0.35f), new Vector2(0.35f, 0.45f),
                                   new Vector2(0.05f, -0.1f), new Vector2(-0.45f, -0.45f),
                                   new Vector2(0.5f, -0.4f) };
                foreach (Vector2 d in dots)
                    merge.Add("HotDogRed", MeshFactory.Disc(scale * 0.17f, 12),
                        new Vector3(d.x * scale, d.y * scale, 0.06f));
                merge.Build(icon.transform, key + "_pizzaicon", false);
            }
            else
            {
                Ell(icon.transform, "BunTop", M("BurgerBun"), new Vector3(0f, scale * 0.32f, 0f),
                    new Vector3(scale * 0.95f, scale * 0.5f, scale * 0.3f));
                RBox(icon.transform, "Lettuce", M("LeafLight"), new Vector3(0f, scale * 0.02f, 0f),
                    new Vector3(scale * 2.0f, scale * 0.22f, scale * 0.5f), scale * 0.1f);
                RBox(icon.transform, "Patty", M("WoodDark"), new Vector3(0f, -scale * 0.28f, 0f),
                    new Vector3(scale * 1.85f, scale * 0.3f, scale * 0.5f), scale * 0.12f);
                RBox(icon.transform, "BunBottom", M("BurgerBun"), new Vector3(0f, -scale * 0.62f, 0f),
                    new Vector3(scale * 1.8f, scale * 0.32f, scale * 0.5f), scale * 0.14f);
            }
        }

        /// <summary>
        /// Hero customer house: porch, wreath door, mailbox, picket fence,
        /// garden and parcel by the door — reads instantly as a destination.
        /// </summary>
        static GameObject BuildCustomerHouse()
        {
            var root = BuildingShell("CustomerHouse", "Mint", 7.5f, 4.4f, 6.5f, 1, 3, "RoofRed", 73);
            var l = root.transform.Find("LOD0");
            Geo(l, "RoofPrism", MeshFactory.RoofPrism(8.7f, 7.7f, 2.3f),
                M("RoofTerracotta"), new Vector3(0f, 4.75f, 0f));
            RBox(l, "RidgeBeam", M("RoofRed"), new Vector3(0f, 7.08f, 0f),
                new Vector3(0.35f, 0.22f, 7.8f), 0.09f);
            RBox(l, "Chimney", M("BrickLight"), new Vector3(-2.4f, 6.3f, -1.0f),
                new Vector3(0.85f, 1.9f, 0.85f), 0.1f);

            float fz = 3.25f;
            // Porch: deck, posts, roof, railing.
            var merge = new MergeSet();
            merge.AddBox("Wood", new Vector3(0f, 0.22f, fz + 1.05f),
                new Vector3(4.6f, 0.3f, 2.2f), 0.07f);
            for (int s = -1; s <= 1; s += 2)
            {
                merge.Add("SoftWhite", MeshFactory.TaperedY("porchpost" + s, 0.11f, 0.11f, 2.7f, 10),
                    new Vector3(s * 2.05f, 0.35f, fz + 1.95f));
                merge.AddBox("SoftWhite", new Vector3(s * 2.05f, 1.05f, fz + 1.0f),
                    new Vector3(0.09f, 0.09f, 1.9f), 0.03f);
                for (int k = 0; k < 5; k++)
                    merge.AddBox("SoftWhite", new Vector3(s * 2.05f, 0.68f, fz + 0.3f + k * 0.42f),
                        new Vector3(0.06f, 0.7f, 0.06f), 0.02f);
            }
            // Wreath on the door + house-number plaque.
            merge.Add("LeafDark", MeshFactory.TorusX(0.3f, 0.1f, 20, 10),
                new Vector3(0f, 1.85f, fz + 0.28f), new Vector3(0f, 90f, 0f));
            merge.Add("Warning", MeshFactory.Ellipsoid(0.09f, 0.09f, 0.09f, 8, 6),
                new Vector3(0f, 1.52f, fz + 0.32f));
            merge.AddBox("Navy", new Vector3(1.25f, 2.1f, fz + 0.16f),
                new Vector3(0.55f, 0.4f, 0.07f), 0.04f);
            merge.AddBox("SoftWhite", new Vector3(1.25f, 2.1f, fz + 0.21f),
                new Vector3(0.3f, 0.18f, 0.04f), 0.05f);
            // Parcel waiting by the door.
            merge.AddBox("PackageBrown", new Vector3(-1.35f, 0.62f, fz + 0.75f),
                new Vector3(0.62f, 0.55f, 0.62f), 0.06f, new Vector3(0f, 18f, 0f));
            merge.AddBox("Gold", new Vector3(-1.35f, 0.92f, fz + 0.75f),
                new Vector3(0.64f, 0.06f, 0.18f), 0.02f, new Vector3(0f, 18f, 0f));
            merge.Build(l, "CustomerHouse_porch");
            RBox(l, "PorchRoof", M("RoofTerracotta"), new Vector3(0f, 3.25f, fz + 1.05f),
                new Vector3(5.0f, 0.18f, 2.6f), 0.08f, new Vector3(9f, 0f, 0f));
            // Porch swing bench.
            RBox(l, "PorchBenchSeat", M("Wood"), new Vector3(-1.45f, 0.85f, fz + 0.75f),
                new Vector3(1.5f, 0.12f, 0.55f), 0.05f);
            RBox(l, "PorchBenchBack", M("Wood"), new Vector3(-1.45f, 1.25f, fz + 0.5f),
                new Vector3(1.5f, 0.7f, 0.1f), 0.05f);

            // Mailbox on post with flag + letters.
            var mail = Empty(l, "Mailbox", new Vector3(3.1f, 0f, fz + 3.1f));
            Geo(mail.transform, "MailPost", MeshFactory.TaperedY("mailpost", 0.07f, 0.07f, 1.05f, 10),
                M("WoodDark"), Vector3.zero);
            RBox(mail.transform, "MailBox", M("Warning"), new Vector3(0f, 1.28f, 0f),
                new Vector3(0.42f, 0.42f, 0.85f), 0.16f);
            RBox(mail.transform, "MailDoor", M("RoofRed"), new Vector3(0f, 1.28f, 0.45f),
                new Vector3(0.38f, 0.38f, 0.07f), 0.14f);
            RBox(mail.transform, "MailFlag", M("Gold"), new Vector3(0.26f, 1.55f, 0.3f),
                new Vector3(0.06f, 0.42f, 0.2f), 0.03f);
            RBox(mail.transform, "Letter", M("SoftWhite"), new Vector3(0.05f, 1.52f, 0.18f),
                new Vector3(0.3f, 0.04f, 0.42f), 0.02f, new Vector3(-18f, 12f, 0f));

            // Picket fence across the front garden with a gate gap.
            var fence = new MergeSet();
            for (int i = -14; i <= 14; i++)
            {
                float x = i * 0.42f;
                if (Mathf.Abs(x) < 0.85f) continue; // gate gap
                fence.AddBox("SoftWhite", new Vector3(x, 0.5f, fz + 3.6f),
                    new Vector3(0.17f, 1.0f, 0.07f), 0.05f);
                fence.Add("SoftWhite", MeshFactory.Pyramid(0.2f, 0.1f, 0.18f),
                    new Vector3(x, 1.0f, fz + 3.6f));
            }
            for (int s = -1; s <= 1; s += 2)
                fence.AddBox("SoftWhite", new Vector3(s * 3.55f, 0.62f, fz + 3.58f),
                    new Vector3(5.0f, 0.1f, 0.06f), 0.03f);
            fence.Build(l, "CustomerHouse_fence");
            AddGarden(l, "CustomerHouse", fz + 0.3f);
            return root;
        }

        // ---------------------------------------------------------- props
        static void BuildPropPrefabs()
        {
            SavePrefab(BuildTree("Tree", false), "Tree");
            SavePrefab(BuildTree("TreePine", true), "TreePine");

            // Street lamp: lathe base, curved arm tube, lantern with warm core.
            var lamp = Empty(null, "StreetLamp");
            Geo(lamp.transform, "Base", MeshFactory.Lathe("lampbase", new[]
            {
                new Vector2(0.34f, 0f), new Vector2(0.3f, 0.18f), new Vector2(0.16f, 0.45f),
                new Vector2(0.11f, 0.8f),
            }, 14), M("DarkGray"), Vector3.zero, default(Vector3), default(Vector3), true);
            Geo(lamp.transform, "Pole", MeshFactory.TaperedY("lamppole", 0.085f, 0.06f, 4.4f, 10),
                M("DarkGray"), new Vector3(0f, 0.7f, 0f));
            TubeGeo(lamp.transform, "Arm", M("DarkGray"), "lamparm", new[]
            {
                new Vector3(0f, 5.05f, 0f), new Vector3(0f, 5.32f, 0.55f),
                new Vector3(0f, 5.38f, 1.25f), new Vector3(0f, 5.28f, 1.6f),
            }, 0.055f, 0.045f, 8);
            Geo(lamp.transform, "LanternCap", MeshFactory.Lathe("lampcap", new[]
            {
                new Vector2(0.34f, 0f), new Vector2(0.2f, 0.16f), new Vector2(0.05f, 0.3f),
            }, 14), M("DarkGray"), new Vector3(0f, 5.12f, 1.6f));
            Ell(lamp.transform, "LampHead", M("LampWarm"), new Vector3(0f, 4.98f, 1.6f),
                new Vector3(0.24f, 0.2f, 0.24f));
            SetStatic(lamp);
            SavePrefab(lamp, "StreetLamp");

            // Bench: wooden slats on cast-iron sides.
            var bench = Empty(null, "Bench");
            var bm = new MergeSet();
            for (int i = 0; i < 3; i++)
                bm.AddBox("Wood", new Vector3(0f, 0.55f, -0.2f + i * 0.22f),
                    new Vector3(2.1f, 0.09f, 0.19f), 0.04f);
            for (int i = 0; i < 2; i++)
                bm.AddBox("Wood", new Vector3(0f, 0.92f + i * 0.3f, -0.36f - i * 0.05f),
                    new Vector3(2.1f, 0.2f, 0.08f), 0.04f, new Vector3(-10f, 0f, 0f));
            bm.Build(bench.transform, "Bench_slats");
            for (int s = -1; s <= 1; s += 2)
                Geo(bench.transform, "BenchSide", MeshFactory.Extrude("benchside", new[]
                {
                    new Vector2(-0.42f, 0f), new Vector2(0.42f, 0f), new Vector2(0.4f, 0.52f),
                    new Vector2(0.1f, 0.62f), new Vector2(-0.28f, 1.28f), new Vector2(-0.46f, 1.28f),
                    new Vector2(-0.38f, 0.55f),
                }, 0.1f), M("DarkGray"), new Vector3(s * 0.95f, 0f, 0f), new Vector3(0f, -90f, 0f));
            SetStatic(bench);
            SavePrefab(bench, "Bench");

            // Sign post: rounded board with arrow tip + stripe.
            var sign = Empty(null, "SignPost");
            Geo(sign.transform, "Pole", MeshFactory.TaperedY("signpole", 0.07f, 0.055f, 3f, 10),
                M("ChromeDark"), Vector3.zero, default(Vector3), default(Vector3), true);
            Geo(sign.transform, "Board", MeshFactory.Extrude("signboard", new[]
            {
                new Vector2(-0.95f, -0.42f), new Vector2(0.62f, -0.42f), new Vector2(1.05f, 0f),
                new Vector2(0.62f, 0.42f), new Vector2(-0.95f, 0.42f),
            }, 0.1f), M("Primary"), new Vector3(0f, 2.7f, 0f));
            RBox(sign.transform, "BoardStripe", M("SoftWhite"), new Vector3(-0.18f, 2.7f, 0.07f),
                new Vector3(1.25f, 0.3f, 0.04f), 0.1f);
            Ell(sign.transform, "PoleBall", M("Gold"), new Vector3(0f, 3.08f, 0f),
                new Vector3(0.11f, 0.11f, 0.11f));
            SetStatic(sign);
            SavePrefab(sign, "SignPost");

            // Traffic light: hooded lamps (LampR/A/G contract for controller).
            var tl = Empty(null, "TrafficLight");
            Geo(tl.transform, "Base", MeshFactory.Lathe("tlbase", new[]
            {
                new Vector2(0.36f, 0f), new Vector2(0.3f, 0.2f), new Vector2(0.15f, 0.5f),
            }, 14), M("DarkGray"), Vector3.zero, default(Vector3), default(Vector3), true);
            Geo(tl.transform, "Pole", MeshFactory.TaperedY("tlpole", 0.09f, 0.07f, 4.2f, 10),
                M("DarkGray"), new Vector3(0f, 0.4f, 0f));
            RBox(tl.transform, "Head", M("GripBlack"), new Vector3(0f, 4.15f, 0.16f),
                new Vector3(0.58f, 1.55f, 0.42f), 0.12f);
            string[] lampNames = { "LampR", "LampA", "LampG" };
            string[] lampMats = { "LampRed", "LampAmber", "LampGreen" };
            for (int i = 0; i < 3; i++)
            {
                float y = 4.62f - i * 0.47f;
                Ell(tl.transform, lampNames[i], M(lampMats[i]), new Vector3(0f, y, 0.4f),
                    new Vector3(0.16f, 0.16f, 0.1f));
                var hoodPts = new Vector3[7];
                for (int k = 0; k < 7; k++)
                {
                    float a = Mathf.Deg2Rad * (k * 30f);
                    hoodPts[k] = new Vector3(Mathf.Cos(a) * 0.2f,
                        y + 0.03f + Mathf.Sin(a) * 0.2f, 0.46f);
                }
                TubeGeo(tl.transform, "Hood", M("GripBlack"), "tlhood" + i,
                    hoodPts, 0.04f, 0.04f, 8);
            }
            SetStatic(tl);
            SavePrefab(tl, "TrafficLight");

            // Hydrant: lathe body, side caps, top nut.
            var hydrant = Empty(null, "Hydrant");
            Geo(hydrant.transform, "Body", MeshFactory.Lathe("hydrant", new[]
            {
                new Vector2(0.3f, 0f), new Vector2(0.26f, 0.1f), new Vector2(0.21f, 0.35f),
                new Vector2(0.21f, 0.62f), new Vector2(0.15f, 0.78f), new Vector2(0.001f, 0.9f),
            }, 16), M("Warning"), Vector3.zero, default(Vector3), default(Vector3), true);
            for (int s = -1; s <= 1; s += 2)
            {
                Geo(hydrant.transform, "SideCap", MeshFactory.TaperedY("hydcap", 0.11f, 0.13f, 0.16f, 12),
                    M("Gold"), new Vector3(s * 0.24f, 0.5f, 0f), new Vector3(0f, 0f, s * -90f));
            }
            Ell(hydrant.transform, "TopNut", M("Gold"), new Vector3(0f, 0.92f, 0f),
                new Vector3(0.1f, 0.09f, 0.1f));
            SetStatic(hydrant);
            SavePrefab(hydrant, "Hydrant");

            // Trash bin: tapered lathe with rim + slots.
            var bin = Empty(null, "TrashBin");
            Geo(bin.transform, "Body", MeshFactory.Lathe("binbody", new[]
            {
                new Vector2(0.3f, 0f), new Vector2(0.36f, 0.12f), new Vector2(0.4f, 0.85f),
                new Vector2(0.44f, 0.95f),
            }, 18), M("Teal"), Vector3.zero, default(Vector3), default(Vector3), true);
            Geo(bin.transform, "Lid", MeshFactory.Lathe("binlid", new[]
            {
                new Vector2(0.46f, 0f), new Vector2(0.42f, 0.12f), new Vector2(0.2f, 0.24f),
                new Vector2(0.001f, 0.28f),
            }, 18), M("DarkGray"), new Vector3(0f, 0.95f, 0f));
            RBox(bin.transform, "Slot", M("GripBlack"), new Vector3(0f, 0.78f, 0.4f),
                new Vector3(0.42f, 0.14f, 0.08f), 0.05f);
            SetStatic(bin);
            SavePrefab(bin, "TrashBin");

            // Planter + flower bed + bush (slice dressing).
            var planter = Empty(null, "Planter");
            RBox(planter.transform, "Pot", M("BrickLight"), new Vector3(0f, 0.35f, 0f),
                new Vector3(1.3f, 0.7f, 1.3f), 0.12f, default(Vector3), true);
            RBox(planter.transform, "PotRim", M("RoofTerracotta"), new Vector3(0f, 0.72f, 0f),
                new Vector3(1.45f, 0.16f, 1.45f), 0.07f);
            Ell(planter.transform, "Shrub", M("Leaf"), new Vector3(0f, 1.15f, 0f),
                new Vector3(0.62f, 0.5f, 0.62f));
            Ell(planter.transform, "ShrubTop", M("LeafLight"), new Vector3(0.25f, 1.45f, 0.15f),
                new Vector3(0.4f, 0.34f, 0.4f));
            var pm = new MergeSet();
            string[] fl = { "FlowerPink", "FlowerYellow", "FlowerPurple" };
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f;
                pm.Add(fl[i % 3], MeshFactory.Ellipsoid(0.1f, 0.1f, 0.1f, 8, 6),
                    new Vector3(Mathf.Sin(a) * 0.5f, 1.32f + (i % 2) * 0.18f, Mathf.Cos(a) * 0.5f));
            }
            pm.Build(planter.transform, "Planter_flowers");
            SetStatic(planter);
            SavePrefab(planter, "Planter");

            var bed = Empty(null, "FlowerBed");
            RBox(bed.transform, "Soil", M("SoilDark"), new Vector3(0f, 0.14f, 0f),
                new Vector3(2.6f, 0.28f, 1.1f), 0.1f, default(Vector3), true);
            var fm = new MergeSet();
            for (int i = 0; i < 9; i++)
            {
                float x = -1.1f + i * 0.275f;
                fm.Add(i % 2 == 0 ? "Leaf" : "LeafLight",
                    MeshFactory.Ellipsoid(0.2f, 0.16f, 0.2f, 10, 8),
                    new Vector3(x, 0.38f, (i % 3 - 1) * 0.28f));
                fm.Add(fl[i % 3], MeshFactory.Ellipsoid(0.09f, 0.09f, 0.09f, 8, 6),
                    new Vector3(x + 0.08f, 0.55f, (i % 3 - 1) * 0.28f));
            }
            fm.Build(bed.transform, "FlowerBed_detail");
            SetStatic(bed);
            SavePrefab(bed, "FlowerBed");

            var bush = Empty(null, "Bush");
            Ell(bush.transform, "Canopy", M("Leaf"), new Vector3(0f, 0.55f, 0f),
                new Vector3(0.8f, 0.6f, 0.8f));
            Ell(bush.transform, "CanopySide", M("LeafDark"), new Vector3(0.55f, 0.42f, 0.25f),
                new Vector3(0.55f, 0.45f, 0.55f));
            Ell(bush.transform, "CanopyTop", M("LeafLight"), new Vector3(-0.2f, 0.95f, -0.1f),
                new Vector3(0.5f, 0.4f, 0.5f));
            SetStatic(bush);
            SavePrefab(bush, "Bush");
        }

        static GameObject BuildTree(string name, bool pine)
        {
            var tree = Empty(null, name);
            var t0 = Empty(tree.transform, "LOD0");
            var t1 = Empty(tree.transform, "LOD1");
            // Tapered trunk with root flare.
            var trunkProfile = new[]
            {
                new Vector2(0.42f, 0f), new Vector2(0.3f, 0.25f), new Vector2(0.22f, 1.0f),
                new Vector2(0.17f, 1.9f), new Vector2(0.12f, 2.5f),
            };
            Geo(t0.transform, "Trunk", MeshFactory.Lathe(name + "_trunk", trunkProfile, 14),
                M("Trunk"), Vector3.zero, default(Vector3), default(Vector3), true);
            Geo(t1.transform, "Trunk", MeshFactory.Lathe(name + "_trunk", trunkProfile, 14),
                M("Trunk"), Vector3.zero, default(Vector3), default(Vector3), true);
            if (pine)
            {
                var merge = new MergeSet();
                float[] tiers = { 1.55f, 1.25f, 0.92f, 0.58f };
                for (int i = 0; i < tiers.Length; i++)
                    merge.Add(i % 2 == 0 ? "LeafDark" : "Leaf",
                        MeshFactory.Lathe(name + "_tier" + i, new[]
                        {
                            new Vector2(tiers[i], 0f), new Vector2(tiers[i] * 0.82f, 0.5f),
                            new Vector2(tiers[i] * 0.4f, 1.05f), new Vector2(0.05f, 1.35f),
                        }, 16),
                        new Vector3(0f, 1.7f + i * 1.05f, 0f));
                merge.Build(t0.transform, name + "_tiers");
                Ell(t1.transform, "Canopy", M("LeafDark"), new Vector3(0f, 3.6f, 0f),
                    new Vector3(1.35f, 2.3f, 1.35f));
            }
            else
            {
                // Branches (merged tubes) + layered shaped canopy.
                var merge = new MergeSet();
                Vector3[] branchEnds =
                {
                    new Vector3(0.9f, 3.1f, 0.3f), new Vector3(-0.85f, 3.2f, -0.35f),
                    new Vector3(0.25f, 3.5f, -0.8f), new Vector3(-0.3f, 3.4f, 0.85f),
                };
                for (int i = 0; i < branchEnds.Length; i++)
                    merge.Add("Trunk", MeshFactory.Tube(name + "_branch" + i, new[]
                    {
                        new Vector3(0f, 2.1f, 0f),
                        branchEnds[i] * 0.55f + new Vector3(0f, 1.15f, 0f),
                        branchEnds[i],
                    }, 0.11f, 0.05f, 8), Vector3.zero);
                // Fruit dots.
                for (int i = 0; i < 10; i++)
                {
                    float a = i * 2.4f;
                    merge.Add("ShoeAccent", MeshFactory.Ellipsoid(0.09f, 0.09f, 0.09f, 8, 6),
                        new Vector3(Mathf.Sin(a) * 1.25f, 3.1f + (i % 3) * 0.45f, Mathf.Cos(a) * 1.25f));
                }
                merge.Build(t0.transform, name + "_branches");
                Ell(t0.transform, "Canopy", M("Leaf"), new Vector3(0f, 3.85f, 0f),
                    new Vector3(1.45f, 1.25f, 1.45f));
                Ell(t0.transform, "Canopy", M("LeafLight"), new Vector3(0.95f, 3.25f, 0.45f),
                    new Vector3(0.95f, 0.8f, 0.95f));
                Ell(t0.transform, "Canopy", M("LeafDark"), new Vector3(-0.95f, 3.35f, -0.4f),
                    new Vector3(0.9f, 0.78f, 0.9f));
                Ell(t0.transform, "Canopy", M("LeafLight"), new Vector3(0.15f, 4.55f, -0.35f),
                    new Vector3(0.85f, 0.72f, 0.85f));
                Ell(t0.transform, "Canopy", M("Leaf"), new Vector3(-0.35f, 3.1f, 0.9f),
                    new Vector3(0.8f, 0.68f, 0.8f));
                Ell(t1.transform, "Canopy", M("Leaf"), new Vector3(0f, 3.7f, 0f),
                    new Vector3(1.4f, 1.3f, 1.4f));
                Ell(t1.transform, "Canopy", M("LeafDark"), new Vector3(0.7f, 3.1f, 0.3f),
                    new Vector3(0.9f, 0.75f, 0.9f));
            }
            AddLod(tree, t0, t1);
            SetStatic(tree);
            return tree;
        }

        // ---------------------------------------------------------- characters
        /// <summary>
        /// Stylized adult character (~1.78m) from shaped parts on a bone
        /// hierarchy: Body(hips) > Spine > Head / ArmL,R > Elbow > Hand,
        /// LegL,R > Knee > Ankle > Shoe. Segmented rigid parts parented to
        /// bones (no skinning) — reliable with procedural pivot animation.
        /// Courier adds uniform jacket, helmet, layered hair and red bag.
        /// </summary>
        static GameObject Person(string name, string shirt, string pants, string skin,
            string hairMat, bool courier)
        {
            var root = Empty(null, name);
            var body = Empty(root.transform, "Body", new Vector3(0f, 0.92f, 0f));
            var spine = Empty(body.transform, "Spine", new Vector3(0f, 0.1f, 0f));

            // Pelvis / shorts / trousers top.
            RBox(body.transform, "Pelvis", M(pants), new Vector3(0f, 0.03f, 0f),
                new Vector3(0.35f, 0.26f, 0.25f), 0.1f);
            RBox(body.transform, "Belt", M(courier ? "UniformDark" : "GripBlack"),
                new Vector3(0f, 0.15f, 0f), new Vector3(0.36f, 0.09f, 0.26f), 0.04f);
            if (courier)
                RBox(body.transform, "Buckle", M("Gold"), new Vector3(0f, 0.15f, 0.14f),
                    new Vector3(0.11f, 0.07f, 0.03f), 0.02f);

            // Torso: lathe jacket/shirt profile, flattened front-back.
            Geo(spine.transform, "Torso", MeshFactory.Lathe(name + "_torso", new[]
            {
                new Vector2(0.001f, -0.08f), new Vector2(0.155f, -0.06f),
                new Vector2(0.168f, 0.08f), new Vector2(0.178f, 0.24f),
                new Vector2(0.188f, 0.37f), new Vector2(0.165f, 0.46f),
                new Vector2(0.1f, 0.515f), new Vector2(0.001f, 0.53f),
            }, 20), M(shirt), Vector3.zero, default(Vector3), new Vector3(1.06f, 1f, 0.8f));
            if (courier)
            {
                // Collar, zipper, reflective chest stripe, logo, pockets.
                Geo(spine.transform, "Collar", MeshFactory.TorusX(0.105f, 0.045f, 18, 10),
                    M("UniformDark"), new Vector3(0f, 0.5f, 0f),
                    new Vector3(0f, 0f, 90f), new Vector3(1f, 1f, 1f));
                RBox(spine.transform, "Zipper", M("UniformDark"), new Vector3(0f, 0.24f, 0.142f),
                    new Vector3(0.04f, 0.44f, 0.025f), 0.01f, new Vector3(-4f, 0f, 0f));
                RBox(spine.transform, "ZipperPull", M("Gold"), new Vector3(0f, 0.42f, 0.155f),
                    new Vector3(0.035f, 0.07f, 0.02f), 0.01f);
                RBox(spine.transform, "ChestStripe", M("Reflective"), new Vector3(0f, 0.33f, 0.128f),
                    new Vector3(0.3f, 0.055f, 0.05f), 0.02f, new Vector3(-6f, 0f, 0f));
                RBox(spine.transform, "BackStripe", M("Reflective"), new Vector3(0f, 0.33f, -0.128f),
                    new Vector3(0.3f, 0.055f, 0.05f), 0.02f, new Vector3(6f, 0f, 0f));
                Geo(spine.transform, "LogoDisc", MeshFactory.Disc(0.052f, 16), M("SoftWhite"),
                    new Vector3(-0.1f, 0.43f, 0.132f), new Vector3(-8f, -14f, 0f));
                Geo(spine.transform, "LogoBolt", MeshFactory.Disc(0.03f, 12), M("BagRed"),
                    new Vector3(-0.1f, 0.43f, 0.138f), new Vector3(-8f, -14f, 0f));
                for (int s = -1; s <= 1; s += 2)
                    RBox(spine.transform, "Pocket", M("UniformDark"),
                        new Vector3(s * 0.11f, 0.05f, 0.125f),
                        new Vector3(0.13f, 0.11f, 0.04f), 0.02f, new Vector3(-4f, s * 10f, 0f));
            }
            // Neck.
            Geo(spine.transform, "Neck", MeshFactory.TaperedY(name + "_neck", 0.055f, 0.05f, 0.14f, 12),
                M(skin), new Vector3(0f, 0.46f, 0f));

            BuildHead(spine.transform, name, skin, hairMat, courier);
            if (courier) BuildBag(spine.transform);

            BuildArm(spine.transform, "ArmL", -1, shirt, skin, courier);
            BuildArm(spine.transform, "ArmR", 1, shirt, skin, courier);
            BuildLeg(root.transform, "LegL", -1, pants, skin, courier);
            BuildLeg(root.transform, "LegR", 1, pants, skin, courier);
            return root;
        }

        static void BuildHead(Transform spine, string name, string skin, string hairMat, bool courier)
        {
            var head = Empty(spine, "Head", new Vector3(0f, 0.5f, 0f));
            Transform hd = head.transform;
            // Shaped head: lathe profile (chin -> cheeks -> forehead), flattened.
            Geo(hd, "Face", MeshFactory.Lathe(name + "_head", new[]
            {
                new Vector2(0.001f, -0.035f), new Vector2(0.062f, -0.025f),
                new Vector2(0.092f, 0.025f), new Vector2(0.108f, 0.085f),
                new Vector2(0.114f, 0.135f), new Vector2(0.107f, 0.19f),
                new Vector2(0.084f, 0.235f), new Vector2(0.042f, 0.26f),
                new Vector2(0.001f, 0.27f),
            }, 22), M(skin), Vector3.zero, default(Vector3), new Vector3(1f, 1f, 0.94f));
            // Ears.
            for (int s = -1; s <= 1; s += 2)
                Ell(hd, "Ear", M(skin), new Vector3(s * 0.112f, 0.115f, 0f),
                    new Vector3(0.028f, 0.045f, 0.035f));
            // Eyes: white + iris + pupil + highlight; eyelid pivots for blink.
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                float ex = s * 0.046f;
                Ell(hd, "Eye" + side, M("SoftWhite"), new Vector3(ex, 0.135f, 0.096f),
                    new Vector3(0.026f, 0.031f, 0.02f));
                Ell(hd, "Iris" + side, M("IrisBrown"), new Vector3(ex, 0.135f, 0.112f),
                    new Vector3(0.015f, 0.018f, 0.01f));
                Ell(hd, "Pupil" + side, M("Black"), new Vector3(ex, 0.135f, 0.12f),
                    new Vector3(0.008f, 0.01f, 0.006f));
                Ell(hd, "Glint" + side, M("SoftWhite"), new Vector3(ex + 0.006f, 0.146f, 0.126f),
                    new Vector3(0.0045f, 0.0045f, 0.003f));
                // Brow: small swept tube arc.
                TubeGeo(hd, "Brow" + side, M(hairMat), name + "_brow" + side, new[]
                {
                    new Vector3(ex - s * 0.032f, 0.178f, 0.098f),
                    new Vector3(ex, 0.19f, 0.106f),
                    new Vector3(ex + s * 0.032f, 0.18f, 0.096f),
                }, 0.008f, 0.006f, 6);
                // Eyelid: pivot at top edge of eye, lid mesh hangs below it;
                // animator scales pivot Y up to sweep the lid closed.
                var lid = Empty(hd, "Eyelid" + side, new Vector3(ex, 0.168f, 0.1f));
                Ell(lid.transform, "Lid", M(skin), new Vector3(0f, -0.014f, 0.004f),
                    new Vector3(0.03f, 0.02f, 0.018f));
            }
            // Nose + smile + cheeks.
            Ell(hd, "Nose", M(skin), new Vector3(0f, 0.098f, 0.112f),
                new Vector3(0.02f, 0.03f, 0.028f));
            var smilePts = new Vector3[7];
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Deg2Rad * (205f + i * 21.6f);
                smilePts[i] = new Vector3(Mathf.Cos(a) * 0.036f,
                    0.078f + Mathf.Sin(a) * 0.032f, 0.1f);
            }
            TubeGeo(hd, "Smile", M("Lip"), name + "_smile", smilePts, 0.0075f, 0.0075f, 7);
            for (int s = -1; s <= 1; s += 2)
                Ell(hd, "Cheek", M("Cheek"), new Vector3(s * 0.07f, 0.082f, 0.082f),
                    new Vector3(0.03f, 0.02f, 0.014f));

            // Layered hair: cap + fringe swoops + side/back volume.
            var hair = Empty(hd, "Hair");
            Ell(hair.transform, "HairCap", M(hairMat), new Vector3(0f, 0.185f, -0.02f),
                new Vector3(0.124f, 0.105f, 0.128f));
            Ell(hair.transform, "HairBack", M(hairMat), new Vector3(0f, 0.1f, -0.078f),
                new Vector3(0.117f, 0.13f, 0.072f));
            for (int i = -1; i <= 1; i++)
                Ell(hair.transform, "Fringe", M(hairMat),
                    new Vector3(i * 0.062f, 0.212f - Mathf.Abs(i) * 0.012f, 0.082f),
                    new Vector3(0.052f, 0.04f, 0.045f), new Vector3(18f, i * -16f, i * 10f));
            for (int s = -1; s <= 1; s += 2)
                Ell(hair.transform, "SideTuft", M(hairMat), new Vector3(s * 0.112f, 0.14f, 0.01f),
                    new Vector3(0.035f, 0.075f, 0.06f));

            if (courier)
            {
                // Helmet: shell + brim + stripe + vents + visor + chin strap.
                var helmet = Empty(hd, "Helmet");
                Geo(helmet.transform, "HelmetShell", MeshFactory.Lathe(name + "_helmet", new[]
                {
                    new Vector2(0.146f, 0f), new Vector2(0.15f, 0.045f),
                    new Vector2(0.138f, 0.105f), new Vector2(0.108f, 0.155f),
                    new Vector2(0.062f, 0.19f), new Vector2(0.001f, 0.205f),
                }, 24), M("HelmetWhite"), new Vector3(0f, 0.118f, -0.008f),
                    default(Vector3), new Vector3(1f, 1f, 1.07f));
                Geo(helmet.transform, "HelmetBrim", MeshFactory.TorusX(0.147f, 0.02f, 26, 10),
                    M("Primary"), new Vector3(0f, 0.122f, -0.008f),
                    new Vector3(0f, 0f, 90f), new Vector3(1f, 1f, 1.07f));
                Geo(helmet.transform, "HelmetStripe", MeshFactory.TorusX(0.163f, 0.021f, 20, 8, 150f),
                    M("BagRed"), new Vector3(0f, 0.125f, -0.008f),
                    new Vector3(-75f, 0f, 0f), new Vector3(2.4f, 1f, 1f));
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 0; i < 2; i++)
                        RBox(helmet.transform, "Vent", M("GripBlack"),
                            new Vector3(s * (0.085f + i * 0.045f), 0.235f - i * 0.035f, 0.045f - i * 0.07f),
                            new Vector3(0.035f, 0.018f, 0.09f), 0.008f,
                            new Vector3(0f, s * 24f, s * -28f));
                Ell(helmet.transform, "Visor", M("GlassDark"), new Vector3(0f, 0.15f, 0.145f),
                    new Vector3(0.095f, 0.014f, 0.055f), new Vector3(12f, 0f, 0f));
                // Fringe peeking out under the helmet.
                Ell(helmet.transform, "FringePeek", M(hairMat), new Vector3(0f, 0.185f, 0.095f),
                    new Vector3(0.075f, 0.032f, 0.035f), new Vector3(20f, 0f, 0f));
                for (int s = -1; s <= 1; s += 2)
                    TubeGeo(helmet.transform, "Strap", M("GripBlack"), name + "_strap" + s, new[]
                    {
                        new Vector3(s * 0.135f, 0.13f, 0.01f),
                        new Vector3(s * 0.115f, 0.02f, 0.03f),
                        new Vector3(s * 0.045f, -0.045f, 0.055f),
                    }, 0.013f, 0.013f, 6);
                RBox(helmet.transform, "Buckle", M("ChromeDark"), new Vector3(0.05f, -0.045f, 0.055f),
                    new Vector3(0.035f, 0.03f, 0.02f), 0.008f);
            }
        }

        static void BuildBag(Transform spine)
        {
            // Shoulder straps (on spine so bag sway does not detach them).
            for (int s = -1; s <= 1; s += 2)
                TubeGeo(spine, "BagStrap", M("UniformDark"), "bagstrap" + s, new[]
                {
                    new Vector3(s * 0.13f, 0.46f, -0.17f),
                    new Vector3(s * 0.165f, 0.52f, -0.02f),
                    new Vector3(s * 0.155f, 0.4f, 0.125f),
                    new Vector3(s * 0.13f, 0.16f, 0.145f),
                }, 0.03f, 0.03f, 8);

            var bag = Empty(spine, "Bag", new Vector3(0f, 0.27f, -0.215f));
            Transform b = bag.transform;
            RBox(b, "BagBody", M("BagRed"), Vector3.zero,
                new Vector3(0.37f, 0.47f, 0.21f), 0.07f);
            RBox(b, "BagFlap", M("RoofRed"), new Vector3(0f, 0.17f, -0.1f),
                new Vector3(0.38f, 0.16f, 0.06f), 0.03f, new Vector3(-8f, 0f, 0f));
            RBox(b, "BagPocket", M("RoofRed"), new Vector3(0f, -0.08f, -0.12f),
                new Vector3(0.27f, 0.27f, 0.07f), 0.04f);
            Geo(b, "BagLogo", MeshFactory.Disc(0.075f, 20), M("SoftWhite"),
                new Vector3(0f, 0.02f, -0.16f), new Vector3(0f, 180f, 0f));
            RBox(b, "BagBolt", M("Gold"), new Vector3(0f, 0.02f, -0.168f),
                new Vector3(0.045f, 0.1f, 0.015f), 0.01f, new Vector3(0f, 0f, 24f));
            RBox(b, "BagStripe", M("Reflective"), new Vector3(0f, -0.2f, -0.108f),
                new Vector3(0.37f, 0.05f, 0.02f), 0.01f);
            for (int s = -1; s <= 1; s += 2)
                RBox(b, "BagSidePocket", M("RoofRed"), new Vector3(s * 0.2f, -0.1f, 0f),
                    new Vector3(0.07f, 0.2f, 0.15f), 0.03f);
            TubeGeo(b, "BagHandle", M("GripBlack"), "baghandle", new[]
            {
                new Vector3(-0.09f, 0.24f, 0f), new Vector3(0f, 0.33f, 0f),
                new Vector3(0.09f, 0.24f, 0f),
            }, 0.022f, 0.022f, 8);
        }

        static void BuildArm(Transform spine, string name, int side, string shirt,
            string skin, bool courier)
        {
            var arm = Empty(spine, name, new Vector3(side * 0.215f, 0.42f, 0f));
            Transform a = arm.transform;
            Ell(a, "ShoulderPad", M(shirt), new Vector3(side * 0.02f, 0.01f, 0f),
                new Vector3(0.085f, 0.09f, 0.085f));
            TubeGeo(a, "UpperArm", M(shirt), "upperarm" + name, new[]
            {
                new Vector3(0f, 0.02f, 0f), new Vector3(side * 0.012f, -0.15f, 0f),
                new Vector3(side * 0.02f, -0.29f, 0f),
            }, 0.064f, 0.052f, 12);
            if (courier)
                Geo(a, "SleeveStripe", MeshFactory.TorusX(0.058f, 0.014f, 16, 8),
                    M("Reflective"), new Vector3(side * 0.016f, -0.22f, 0f),
                    new Vector3(0f, 0f, 90f));

            var elbow = Empty(a, side < 0 ? "ElbowL" : "ElbowR",
                new Vector3(side * 0.02f, -0.29f, 0f));
            Transform e = elbow.transform;
            Ell(e, "ElbowBall", M(shirt), Vector3.zero, new Vector3(0.052f, 0.052f, 0.052f));
            TubeGeo(e, "Forearm", M(courier ? shirt : skin), "forearm" + name, new[]
            {
                Vector3.zero, new Vector3(0f, -0.14f, 0.005f), new Vector3(0f, -0.26f, 0.01f),
            }, 0.05f, 0.04f, 12);
            if (courier)
                Geo(e, "Cuff", MeshFactory.TorusX(0.045f, 0.016f, 16, 8), M("UniformDark"),
                    new Vector3(0f, -0.24f, 0.01f), new Vector3(0f, 0f, 90f));

            // Hand: palm + thumb + four slightly curled fingers (merged).
            var hand = Empty(e, side < 0 ? "HandL" : "HandR", new Vector3(0f, -0.27f, 0.01f));
            Transform hd = hand.transform;
            RBox(hd, "Palm", M(skin), new Vector3(0f, -0.045f, 0f),
                new Vector3(0.075f, 0.095f, 0.038f), 0.028f);
            var fingers = new MergeSet();
            for (int i = 0; i < 4; i++)
            {
                float fx = -0.027f + i * 0.018f;
                float len = 0.062f - Mathf.Abs(i - 1.5f) * 0.008f;
                fingers.Add(skin, MeshFactory.Tube("finger" + name + i, new[]
                {
                    new Vector3(fx, -0.085f, 0.004f),
                    new Vector3(fx, -0.085f - len * 0.6f, 0.012f),
                    new Vector3(fx, -0.085f - len, 0.03f),
                }, 0.0095f, 0.008f, 7), Vector3.zero);
            }
            fingers.Add(skin, MeshFactory.Tube("thumb" + name, new[]
            {
                new Vector3(-side * 0.035f, -0.035f, 0.012f),
                new Vector3(-side * 0.052f, -0.075f, 0.028f),
                new Vector3(-side * 0.045f, -0.11f, 0.042f),
            }, 0.011f, 0.009f, 7), Vector3.zero);
            fingers.Build(hd, "Hand_" + name);
        }

        static void BuildLeg(Transform root, string name, int side, string pants,
            string skin, bool courier)
        {
            var leg = Empty(root, name, new Vector3(side * 0.11f, 0.92f, 0f));
            Transform l = leg.transform;
            if (courier)
            {
                // Dark shorts over upper thigh + reflective hem, skin below.
                TubeGeo(l, "ShortsLeg", M(pants), "shorts" + name, new[]
                {
                    new Vector3(0f, 0.04f, 0f), new Vector3(0f, -0.16f, 0.005f),
                    new Vector3(0f, -0.28f, 0.008f),
                }, 0.092f, 0.078f, 14);
                Geo(l, "ShortsHem", MeshFactory.TorusX(0.08f, 0.015f, 18, 8), M("Reflective"),
                    new Vector3(0f, -0.275f, 0.008f), new Vector3(0f, 0f, 90f));
                TubeGeo(l, "Thigh", M(skin), "thigh" + name, new[]
                {
                    new Vector3(0f, -0.26f, 0.008f), new Vector3(0f, -0.4f, 0.01f),
                }, 0.068f, 0.058f, 12);
            }
            else
            {
                TubeGeo(l, "Thigh", M(pants), "thigh" + name, new[]
                {
                    new Vector3(0f, 0.04f, 0f), new Vector3(0f, -0.2f, 0.005f),
                    new Vector3(0f, -0.4f, 0.01f),
                }, 0.088f, 0.064f, 14);
            }

            var knee = Empty(l, side < 0 ? "KneeL" : "KneeR", new Vector3(0f, -0.4f, 0.01f));
            Transform k = knee.transform;
            Ell(k, "KneeBall", M(courier ? skin : pants), Vector3.zero,
                new Vector3(0.058f, 0.058f, 0.058f));
            TubeGeo(k, "Shin", M(courier ? skin : pants), "shin" + name, new[]
            {
                Vector3.zero, new Vector3(0f, -0.19f, -0.008f), new Vector3(0f, -0.38f, 0f),
            }, 0.056f, 0.04f, 12);
            if (courier)
                TubeGeo(k, "Sock", M("SoftWhite"), "sock" + name, new[]
                {
                    new Vector3(0f, -0.31f, -0.002f), new Vector3(0f, -0.39f, 0f),
                }, 0.046f, 0.044f, 12);

            var ankle = Empty(k, side < 0 ? "AnkleL" : "AnkleR", new Vector3(0f, -0.38f, 0f));
            Transform an = ankle.transform;
            // Sneaker: sole, shaped upper, toe cap, accent stripe, laces.
            RBox(an, "Sole", M("SoftWhite"), new Vector3(0f, -0.105f, 0.045f),
                new Vector3(0.1f, 0.04f, 0.28f), 0.018f);
            RBox(an, "SoleStripe", M("ShoeAccent"), new Vector3(0f, -0.088f, 0.045f),
                new Vector3(0.105f, 0.018f, 0.285f), 0.008f);
            Ell(an, "ShoeUpper", M(courier ? "UniformBlue" : "GripBlack"),
                new Vector3(0f, -0.055f, 0.035f), new Vector3(0.052f, 0.048f, 0.125f));
            Ell(an, "ToeCap", M("SoftWhite"), new Vector3(0f, -0.075f, 0.145f),
                new Vector3(0.05f, 0.036f, 0.055f));
            RBox(an, "HeelCounter", M(courier ? "UniformDark" : "DarkGray"),
                new Vector3(0f, -0.05f, -0.085f), new Vector3(0.09f, 0.09f, 0.05f), 0.03f);
            RBox(an, "Tongue", M(courier ? "ShoeAccent" : "DarkGray"),
                new Vector3(0f, -0.015f, 0.045f), new Vector3(0.055f, 0.07f, 0.03f), 0.02f,
                new Vector3(-24f, 0f, 0f));
            var laces = new MergeSet();
            for (int i = 0; i < 3; i++)
                laces.AddBox("SoftWhite", new Vector3(0f, -0.028f - i * 0.012f, 0.075f + i * 0.035f),
                    new Vector3(0.062f, 0.012f, 0.02f), 0.005f, new Vector3(-18f, 0f, 0f));
            laces.Build(an, "Shoe_" + name, false);
        }

        static void BuildCharacterPrefabs()
        {
            var courier = Person("Courier", "UniformBlue", "PantsNavy", "Skin", "HairBrown", true);
            var anim = courier.AddComponent<CourierAnimator>();
            WireCourier(anim, courier.transform);
            SavePrefab(courier, "Courier");

            // Reconstruction v1.1: Kenney Mini animated pedestrians
            // (4 variants) replace the segmented authored pedestrian.
            BuildPedestrianPrefabs();
        }

        public static void WireCourier(CourierAnimator anim, Transform root)
        {
            anim.body = FindDeep(root, "Body");
            anim.spine = FindDeep(root, "Spine");
            anim.head = FindDeep(root, "Head");
            anim.armL = FindDeep(root, "ArmL");
            anim.armR = FindDeep(root, "ArmR");
            anim.elbowL = FindDeep(root, "ElbowL");
            anim.elbowR = FindDeep(root, "ElbowR");
            anim.legL = FindDeep(root, "LegL");
            anim.legR = FindDeep(root, "LegR");
            anim.kneeL = FindDeep(root, "KneeL");
            anim.kneeR = FindDeep(root, "KneeR");
            anim.ankleL = FindDeep(root, "AnkleL");
            anim.ankleR = FindDeep(root, "AnkleR");
            anim.eyelidL = FindDeep(root, "EyelidL");
            anim.eyelidR = FindDeep(root, "EyelidR");
            anim.helmet = FindDeep(root, "Helmet");
            anim.hair = FindDeep(root, "Hair");
            anim.bag = FindDeep(root, "Bag");
        }

        // ---------------------------------------------------------- vehicles
        /// <summary>
        /// Spoked bicycle wheel inside a Wheel* pivot (spins about X,
        /// steered about Y by VehicleController): torus tyre + rim, merged
        /// spokes, hub. Geometry lies in the YZ plane, axle along X.
        /// </summary>
        static GameObject SpokedWheel(Transform parent, string name, Vector3 pos,
            float radius, float tyreTube, int spokes, string key)
        {
            var pivot = Empty(parent, name, pos);
            Geo(pivot.transform, "Tire", MeshFactory.TorusX(radius - tyreTube, tyreTube, 32, 12),
                M("Tire"), Vector3.zero);
            Geo(pivot.transform, "Rim", MeshFactory.TorusX(radius - tyreTube * 2.1f, 0.016f, 32, 8),
                M("Chrome"), Vector3.zero);
            var merge = new MergeSet();
            float rimR = radius - tyreTube * 2.1f;
            for (int i = 0; i < spokes; i++)
            {
                float a = i / (float)spokes * Mathf.PI * 2f;
                float a2 = a + 0.35f; // cross-lacing hint
                merge.Add("ChromeDark", MeshFactory.TubeBetween(key + "_spoke" + i,
                    new Vector3((i % 2 == 0 ? 0.035f : -0.035f), 0f, 0f),
                    new Vector3(0f, Mathf.Cos(a2) * rimR, Mathf.Sin(a2) * rimR),
                    0.006f, 0.006f, 5), Vector3.zero);
            }
            merge.Build(pivot.transform, key + "_spokes", false);
            Geo(pivot.transform, "Hub", MeshFactory.TaperedY(key + "_hub", 0.045f, 0.045f, 0.11f, 12),
                M("ChromeDark"), new Vector3(-0.055f, 0f, 0f), new Vector3(0f, 0f, -90f));
            return pivot;
        }

        /// <summary>Car-style wheel: torus tyre, hub disc, five merged spokes.</summary>
        static GameObject CarWheel(Transform parent, string name, Vector3 pos,
            float radius, float width, string key)
        {
            var pivot = Empty(parent, name, pos);
            Geo(pivot.transform, "Tire", MeshFactory.TorusX(radius - width * 0.42f, width * 0.42f, 30, 12),
                M("Tire"), Vector3.zero);
            Geo(pivot.transform, "HubDisc", MeshFactory.TaperedY(key + "_disc", radius * 0.52f, radius * 0.52f, width * 0.7f, 20),
                M("ChromeDark"), new Vector3(-width * 0.35f, 0f, 0f), new Vector3(0f, 0f, -90f));
            var merge = new MergeSet();
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f;
                merge.AddBox("Chrome",
                    new Vector3(0f, Mathf.Cos(a) * radius * 0.3f, Mathf.Sin(a) * radius * 0.3f),
                    new Vector3(width * 0.78f, radius * 0.62f, radius * 0.2f), 0.03f,
                    new Vector3(-a * Mathf.Rad2Deg, 0f, 0f));
            }
            merge.Add("Gold", MeshFactory.TaperedY(key + "_cap", radius * 0.16f, radius * 0.16f, width * 0.85f, 14),
                new Vector3(-width * 0.42f, 0f, 0f), new Vector3(0f, 0f, -90f));
            merge.Build(pivot.transform, key + "_wheel", false);
            return pivot;
        }

        /// <summary>
        /// Bicycle / e-bike: full tube frame, fork, swept handlebar with
        /// grips + bell, saddle, rotating crank + pedals (CourierAnimator
        /// syncs it to the pedal phase), chain hint, mudguards, rear rack,
        /// kickstand. Paint-tinted parts are named Body*.
        /// </summary>
        static GameObject BicycleLike(string name, string paint, bool electric, bool deliveryBox)
        {
            var root = Empty(null, name);
            Transform r = root.transform;
            float tyre = electric ? 0.055f : 0.042f;
            SpokedWheel(r, "WheelF", new Vector3(0f, 0.34f, 0.72f), 0.34f, tyre, 14, name + "F");
            SpokedWheel(r, "WheelR", new Vector3(0f, 0.34f, -0.72f), 0.34f, tyre, 14, name + "R");

            Vector3 bb = new Vector3(0f, 0.3f, -0.08f);          // bottom bracket
            Vector3 seatTop = new Vector3(0f, 0.9f, -0.3f);
            Vector3 headTop = new Vector3(0f, 1.0f, 0.5f);
            Vector3 headBot = new Vector3(0f, 0.84f, 0.58f);
            var frame = new MergeSet();
            float ft = electric ? 0.045f : 0.034f; // frame tube radius
            frame.Add(paint, MeshFactory.Tube(name + "_downtube",
                new[] { headBot, new Vector3(0f, 0.55f, 0.28f), bb }, ft, ft, 12), Vector3.zero);
            frame.Add(paint, MeshFactory.Tube(name + "_toptube",
                new[] { headTop, new Vector3(0f, 0.97f, 0.08f), seatTop + new Vector3(0f, -0.04f, 0.03f) },
                ft * 0.92f, ft * 0.92f, 12), Vector3.zero);
            frame.Add(paint, MeshFactory.Tube(name + "_seattube",
                new[] { bb, seatTop }, ft * 0.92f, ft * 0.85f, 12), Vector3.zero);
            frame.Add(paint, MeshFactory.Tube(name + "_headtube",
                new[] { headBot, headTop }, ft * 1.15f, ft * 1.15f, 12), Vector3.zero);
            for (int s = -1; s <= 1; s += 2)
            {
                frame.Add(paint, MeshFactory.Tube(name + "_chainstay" + s, new[]
                {
                    bb + new Vector3(s * 0.05f, 0f, 0f),
                    new Vector3(s * 0.055f, 0.34f, -0.72f),
                }, 0.02f, 0.016f, 8), Vector3.zero);
                frame.Add(paint, MeshFactory.Tube(name + "_seatstay" + s, new[]
                {
                    seatTop + new Vector3(s * 0.04f, -0.06f, -0.02f),
                    new Vector3(s * 0.055f, 0.34f, -0.72f),
                }, 0.018f, 0.015f, 8), Vector3.zero);
                frame.Add(paint, MeshFactory.Tube(name + "_fork" + s, new[]
                {
                    headBot + new Vector3(s * 0.045f, 0.04f, -0.01f),
                    new Vector3(s * 0.055f, 0.34f, 0.72f),
                }, 0.024f, 0.017f, 8), Vector3.zero);
            }
            frame.Build(r, name + "_frame");
            // Rename merged frame so paint tinting (Body*) applies.
            var frameGo = r.Find("Merged_" + paint);
            if (frameGo != null) frameGo.name = "BodyFrame";

            // Stem + swept handlebar + grips + bell + brake levers.
            TubeGeo(r, "Stem", M("ChromeDark"), name + "_stem",
                new[] { headTop, new Vector3(0f, 1.1f, 0.44f) }, 0.032f, 0.03f, 10);
            TubeGeo(r, "Handlebar", M("Chrome"), name + "_bar", new[]
            {
                new Vector3(-0.3f, 1.09f, 0.36f), new Vector3(-0.2f, 1.12f, 0.43f),
                new Vector3(0f, 1.12f, 0.45f),
                new Vector3(0.2f, 1.12f, 0.43f), new Vector3(0.3f, 1.09f, 0.36f),
            }, 0.021f, 0.021f, 10);
            for (int s = -1; s <= 1; s += 2)
            {
                TubeGeo(r, "Grip", M("GripBlack"), name + "_grip" + s, new[]
                {
                    new Vector3(s * 0.24f, 1.105f, 0.395f),
                    new Vector3(s * 0.315f, 1.085f, 0.345f),
                }, 0.032f, 0.034f, 10);
                RBox(r, "BrakeLever", M("ChromeDark"), new Vector3(s * 0.21f, 1.03f, 0.47f),
                    new Vector3(0.025f, 0.13f, 0.04f), 0.01f, new Vector3(28f, 0f, s * 8f));
                Ell(r, "Mirror", M("MirrorGlass"), new Vector3(s * 0.34f, 1.3f, 0.4f),
                    new Vector3(0.055f, 0.07f, 0.02f), new Vector3(0f, s * -18f, 0f));
                TubeGeo(r, "MirrorStalk", M("DarkGray"), name + "_mirstalk" + s, new[]
                {
                    new Vector3(s * 0.26f, 1.1f, 0.4f), new Vector3(s * 0.33f, 1.26f, 0.4f),
                }, 0.012f, 0.012f, 6);
            }
            Ell(r, "Bell", M("Gold"), new Vector3(0.13f, 1.15f, 0.45f),
                new Vector3(0.04f, 0.03f, 0.04f));
            // Headlamp + rear reflector.
            Ell(r, "Headlight", M("LampWarm"), new Vector3(0f, 0.92f, 0.66f),
                new Vector3(0.055f, 0.055f, 0.045f));
            RBox(r, "Reflector", M("LampRed"), new Vector3(0f, 0.72f, -0.98f),
                new Vector3(0.12f, 0.07f, 0.04f), 0.02f);

            // Saddle on seat post.
            TubeGeo(r, "SeatPost", M("ChromeDark"), name + "_seatpost",
                new[] { seatTop, new Vector3(0f, 0.97f, -0.32f) }, 0.026f, 0.026f, 10);
            Ell(r, "Seat", M("SeatBrown"), new Vector3(0f, 1.0f, -0.33f),
                new Vector3(0.11f, 0.045f, 0.17f));
            Ell(r, "SeatNose", M("SeatBrown"), new Vector3(0f, 0.99f, -0.16f),
                new Vector3(0.05f, 0.035f, 0.09f));

            // Crank (rotated by CourierAnimator), chainring, chain hint.
            var crank = Empty(r, "Crank", bb);
            Geo(crank.transform, "Chainring", MeshFactory.TorusX(0.105f, 0.014f, 24, 8),
                M("ChromeDark"), new Vector3(0.055f, 0f, 0f));
            RBox(crank.transform, "CrankArmL", M("ChromeDark"), new Vector3(-0.07f, 0.085f, 0f),
                new Vector3(0.03f, 0.19f, 0.045f), 0.012f);
            RBox(crank.transform, "CrankArmR", M("ChromeDark"), new Vector3(0.07f, -0.085f, 0f),
                new Vector3(0.03f, 0.19f, 0.045f), 0.012f);
            RBox(crank.transform, "PedalL", M("GripBlack"), new Vector3(-0.12f, 0.175f, 0f),
                new Vector3(0.11f, 0.03f, 0.13f), 0.012f);
            RBox(crank.transform, "PedalR", M("GripBlack"), new Vector3(0.12f, -0.175f, 0f),
                new Vector3(0.11f, 0.03f, 0.13f), 0.012f);
            var chain = new MergeSet();
            chain.Add("GripBlack", MeshFactory.Tube(name + "_chainTop", new[]
            {
                new Vector3(0.055f, 0.4f, -0.1f), new Vector3(0.055f, 0.39f, -0.7f),
            }, 0.012f, 0.012f, 6, false), Vector3.zero);
            chain.Add("GripBlack", MeshFactory.Tube(name + "_chainBot", new[]
            {
                new Vector3(0.055f, 0.2f, -0.06f), new Vector3(0.055f, 0.3f, -0.7f),
            }, 0.012f, 0.012f, 6, false), Vector3.zero);
            chain.Build(r, name + "_chain", false);

            // Mudguards (torus arcs over wheels, static) + stays.
            Geo(r, "MudguardF", MeshFactory.TorusX(0.385f, 0.028f, 26, 8, 130f), M(paint),
                new Vector3(0f, 0.34f, 0.72f), new Vector3(-50f, 0f, 0f),
                new Vector3(2.1f, 1f, 1f));
            Geo(r, "MudguardR", MeshFactory.TorusX(0.385f, 0.028f, 26, 8, 150f), M(paint),
                new Vector3(0f, 0.34f, -0.72f), new Vector3(-90f, 0f, 0f),
                new Vector3(2.1f, 1f, 1f));

            // Rear rack + optional delivery box on its mount.
            var rack = new MergeSet();
            for (int i = 0; i < 4; i++)
                rack.AddBox("ChromeDark", new Vector3(0f, 0.76f, -0.58f - i * 0.13f),
                    new Vector3(0.34f, 0.03f, 0.07f), 0.012f);
            for (int s = -1; s <= 1; s += 2)
                rack.Add("ChromeDark", MeshFactory.Tube(name + "_rackleg" + s, new[]
                {
                    new Vector3(s * 0.15f, 0.76f, -0.62f),
                    new Vector3(s * 0.06f, 0.36f, -0.72f),
                }, 0.016f, 0.016f, 8), Vector3.zero);
            rack.Build(r, name + "_rack", false);
            if (deliveryBox) AddDeliveryBox(r, new Vector3(0f, 1.06f, -0.8f), 0.58f);
            if (electric)
            {
                RBox(r, "Battery", M("GripBlack"), new Vector3(0f, 0.52f, 0.16f),
                    new Vector3(0.17f, 0.24f, 0.62f), 0.06f, new Vector3(38f, 0f, 0f));
                RBox(r, "BatteryStripe", M("Success"), new Vector3(0f, 0.56f, 0.2f),
                    new Vector3(0.18f, 0.07f, 0.5f), 0.03f, new Vector3(38f, 0f, 0f));
                Geo(r, "MotorHub", MeshFactory.TaperedY(name + "_motor", 0.11f, 0.11f, 0.14f, 16),
                    M("DarkGray"), new Vector3(-0.07f, 0.34f, -0.72f), new Vector3(0f, 0f, -90f));
            }
            // Reconstruction v1.1 detail: front delivery basket
            // (merged slats), frame water bottle, spoke reflectors.
            var basket = new MergeSet();
            for (int i = 0; i < 5; i++)
            {
                float bx = -0.16f + i * 0.08f;
                basket.AddBox("WoodDark", new Vector3(bx, 0.86f, 0.86f),
                    new Vector3(0.035f, 0.3f, 0.03f), 0.01f);
                basket.AddBox("WoodDark", new Vector3(bx, 0.86f, 0.58f),
                    new Vector3(0.035f, 0.3f, 0.03f), 0.01f);
            }
            for (int i = 0; i < 3; i++)
            {
                float by = 0.74f + i * 0.12f;
                basket.AddBox("Wood", new Vector3(0f, by, 0.86f),
                    new Vector3(0.4f, 0.045f, 0.03f), 0.01f);
                basket.AddBox("Wood", new Vector3(0f, by, 0.58f),
                    new Vector3(0.4f, 0.045f, 0.03f), 0.01f);
                basket.AddBox("Wood", new Vector3(-0.19f, by, 0.72f),
                    new Vector3(0.03f, 0.045f, 0.3f), 0.01f);
                basket.AddBox("Wood", new Vector3(0.19f, by, 0.72f),
                    new Vector3(0.03f, 0.045f, 0.3f), 0.01f);
            }
            basket.AddBox("WoodDark", new Vector3(0f, 0.7f, 0.72f),
                new Vector3(0.4f, 0.04f, 0.3f), 0.01f);
            basket.Build(r, name + "_basket", false);
            Geo(r, "Bottle", MeshFactory.TaperedY(name + "_bottle", 0.04f, 0.045f, 0.24f, 12),
                M("Teal"), new Vector3(0f, 0.62f, -0.02f), new Vector3(18f, 0f, 0f));
            RBox(r, "BottleCap", M("Gold"), new Vector3(0f, 0.75f, -0.06f),
                new Vector3(0.05f, 0.04f, 0.05f), 0.015f);
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(r, "SpokeReflectorF", M("LampAmber"),
                    new Vector3(s * 0.07f, 0.52f, 0.72f),
                    new Vector3(0.03f, 0.09f, 0.05f), 0.01f);
                RBox(r, "SpokeReflectorR", M("LampRed"),
                    new Vector3(s * 0.07f, 0.52f, -0.72f),
                    new Vector3(0.03f, 0.09f, 0.05f), 0.01f);
            }
            // Kickstand.
            TubeGeo(r, "Kickstand", M("ChromeDark"), name + "_stand", new[]
            {
                new Vector3(-0.06f, 0.32f, -0.42f), new Vector3(-0.24f, 0.02f, -0.52f),
            }, 0.018f, 0.014f, 8);
            return root;
        }

        static void AddDeliveryBox(Transform parent, Vector3 pos, float size)
        {
            var box = Empty(parent, "DeliveryBox", pos);
            RBox(box.transform, "BoxBody", M("BagRed"), Vector3.zero,
                new Vector3(size, size * 0.86f, size * 0.9f), 0.07f);
            RBox(box.transform, "BoxLid", M("RoofRed"), new Vector3(0f, size * 0.46f, 0f),
                new Vector3(size * 1.04f, size * 0.14f, size * 0.94f), 0.05f);
            RBox(box.transform, "BoxStripe", M("Reflective"), new Vector3(0f, -size * 0.28f, -size * 0.46f),
                new Vector3(size * 0.9f, size * 0.1f, 0.03f), 0.01f);
            Geo(box.transform, "BoxLogo", MeshFactory.Disc(size * 0.2f, 20), M("SoftWhite"),
                new Vector3(0f, size * 0.08f, -size * 0.462f), new Vector3(0f, 180f, 0f));
            RBox(box.transform, "BoxBolt", M("Gold"), new Vector3(0f, size * 0.08f, -size * 0.475f),
                new Vector3(size * 0.11f, size * 0.26f, 0.02f), 0.01f, new Vector3(0f, 0f, 24f));
        }

        /// <summary>Scooter / motorcycle: shaped bodywork over two wheels.</summary>
        static GameObject MotorTwoWheeler(string name, string paint, bool scooter)
        {
            var root = Empty(null, name);
            Transform r = root.transform;
            float wheelR = scooter ? 0.3f : 0.35f;
            float wheelZ = scooter ? 0.68f : 0.78f;
            CarWheel(r, "WheelF", new Vector3(0f, wheelR, wheelZ), wheelR, 0.13f, name + "F");
            CarWheel(r, "WheelR", new Vector3(0f, wheelR, -wheelZ), wheelR, 0.15f, name + "R");

            if (scooter)
            {
                // Leg shield (extruded curve profile), floorboard, rear body.
                Geo(r, "BodyShield", MeshFactory.Extrude(name + "_shield", new[]
                {
                    new Vector2(0.62f, 0.18f), new Vector2(0.78f, 0.55f),
                    new Vector2(0.72f, 0.98f), new Vector2(0.52f, 1.06f),
                    new Vector2(0.42f, 0.6f), new Vector2(0.4f, 0.2f),
                }, 0.44f), M(paint), Vector3.zero, new Vector3(0f, -90f, 0f));
                RBox(r, "BodyFloor", M("GripBlack"), new Vector3(0f, 0.24f, 0.05f),
                    new Vector3(0.46f, 0.09f, 0.85f), 0.04f);
                Ell(r, "BodyRear", M(paint), new Vector3(0f, 0.62f, -0.55f),
                    new Vector3(0.27f, 0.34f, 0.55f));
                RBox(r, "BodyStripe", M("SoftWhite"), new Vector3(0f, 0.78f, 0.72f),
                    new Vector3(0.2f, 0.5f, 0.06f), 0.03f, new Vector3(12f, 0f, 0f));
            }
            else
            {
                // Tank (lathe, stretched), engine, tail, exhaust sweep.
                Geo(r, "BodyTank", MeshFactory.Lathe(name + "_tank", new[]
                {
                    new Vector2(0.001f, -0.3f), new Vector2(0.16f, -0.22f),
                    new Vector2(0.21f, 0.02f), new Vector2(0.17f, 0.24f),
                    new Vector2(0.001f, 0.34f),
                }, 18), M(paint), new Vector3(0f, 0.86f, 0.12f),
                    new Vector3(90f, 0f, 0f), new Vector3(1f, 1f, 1f));
                RBox(r, "BodyEngine", M("DarkGray"), new Vector3(0f, 0.42f, -0.02f),
                    new Vector3(0.42f, 0.42f, 0.66f), 0.09f);
                Ell(r, "BodyTail", M(paint), new Vector3(0f, 0.82f, -0.62f),
                    new Vector3(0.2f, 0.17f, 0.42f), new Vector3(-8f, 0f, 0f));
                TubeGeo(r, "Exhaust", M("Chrome"), name + "_exhaust", new[]
                {
                    new Vector3(0.16f, 0.42f, 0.28f), new Vector3(0.24f, 0.3f, -0.1f),
                    new Vector3(0.25f, 0.42f, -0.62f), new Vector3(0.25f, 0.5f, -0.92f),
                }, 0.045f, 0.065f, 12);
                for (int s = -1; s <= 1; s += 2)
                    TubeGeo(r, "Fork", M("ChromeDark"), name + "_fork" + s, new[]
                    {
                        new Vector3(s * 0.07f, 1.02f, 0.56f),
                        new Vector3(s * 0.07f, wheelR, wheelZ),
                    }, 0.032f, 0.026f, 10);
            }
            // Seat, bars, mirrors, lights shared.
            Ell(r, "Seat", M("GripBlack"), new Vector3(0f, scooter ? 0.92f : 0.94f, -0.38f),
                new Vector3(0.19f, 0.09f, 0.42f));
            TubeGeo(r, "Handlebar", M("ChromeDark"), name + "_bar", new[]
            {
                new Vector3(-0.32f, 1.14f, 0.4f), new Vector3(-0.16f, 1.17f, 0.47f),
                new Vector3(0f, 1.17f, 0.49f),
                new Vector3(0.16f, 1.17f, 0.47f), new Vector3(0.32f, 1.14f, 0.4f),
            }, 0.024f, 0.024f, 10);
            for (int s = -1; s <= 1; s += 2)
            {
                TubeGeo(r, "Grip", M("GripBlack"), name + "_grip" + s, new[]
                {
                    new Vector3(s * 0.25f, 1.155f, 0.435f),
                    new Vector3(s * 0.34f, 1.135f, 0.39f),
                }, 0.036f, 0.038f, 10);
                Ell(r, "Mirror", M("MirrorGlass"), new Vector3(s * 0.38f, 1.38f, 0.44f),
                    new Vector3(0.07f, 0.09f, 0.025f), new Vector3(0f, s * -16f, 0f));
                TubeGeo(r, "MirrorStalk", M("DarkGray"), name + "_mirstalk" + s, new[]
                {
                    new Vector3(s * 0.28f, 1.15f, 0.43f), new Vector3(s * 0.37f, 1.34f, 0.44f),
                }, 0.013f, 0.013f, 6);
                Ell(r, "Indicator", M("LampAmber"), new Vector3(s * 0.24f, 0.98f, 0.68f),
                    new Vector3(0.05f, 0.04f, 0.04f));
            }
            Ell(r, "Headlight", M("LampWarm"), new Vector3(0f, 1.02f, 0.72f),
                new Vector3(0.11f, 0.11f, 0.08f));
            Geo(r, "HeadlightRim", MeshFactory.TorusX(0.115f, 0.02f, 20, 8), M("Chrome"),
                new Vector3(0f, 1.02f, 0.74f), new Vector3(0f, 90f, 0f));
            RBox(r, "TailLight", M("LampRed"), new Vector3(0f, 0.88f, -wheelZ - 0.18f),
                new Vector3(0.22f, 0.1f, 0.06f), 0.03f);
            Geo(r, "MudguardF", MeshFactory.TorusX(wheelR + 0.045f, 0.03f, 26, 8, 120f), M(paint),
                new Vector3(0f, wheelR, wheelZ), new Vector3(-35f, 0f, 0f),
                new Vector3(2.6f, 1f, 1f));
            if (scooter) AddDeliveryBox(r, new Vector3(0f, 1.12f, -0.92f), 0.56f);
            return root;
        }

        /// <summary>
        /// Car / van / NPC car: extruded side profile + rounded cabin,
        /// glasshouse, bumpers, lights, grille, mirrors, plates, wheel-arch
        /// trim. Paint-tinted renderers named Body*.
        /// </summary>
        static GameObject FourWheeler(string name, string paint, bool van)
        {
            var root = Empty(null, name);
            Transform r = root.transform;
            float len = van ? 4.6f : 3.9f;
            float wz = len * 0.34f;

            if (van)
            {
                Geo(r, "BodyProfile", MeshFactory.Extrude(name + "_profile", new[]
                {
                    new Vector2(-2.3f, 0.3f), new Vector2(-2.32f, 1.95f),
                    new Vector2(0.9f, 2.05f), new Vector2(1.55f, 1.5f),
                    new Vector2(2.15f, 0.95f), new Vector2(2.32f, 0.62f),
                    new Vector2(2.28f, 0.3f),
                }, 1.78f), M(paint), Vector3.zero, new Vector3(0f, -90f, 0f));
                RBox(r, "BodyStripe", M("Primary"), new Vector3(0f, 1.05f, -0.6f),
                    new Vector3(1.84f, 0.4f, 3.3f), 0.08f);
                RBox(r, "Windshield", M("GlassDark"), new Vector3(0f, 1.62f, 1.32f),
                    new Vector3(1.6f, 0.8f, 0.1f), 0.06f, new Vector3(38f, 0f, 0f));
                for (int s = -1; s <= 1; s += 2)
                {
                    RBox(r, "SideWindow", M("GlassDark"), new Vector3(s * 0.9f, 1.68f, 1.05f),
                        new Vector3(0.06f, 0.55f, 0.85f), 0.04f);
                    RBox(r, "RearDoorLine", M("ChromeDark"), new Vector3(s * 0.44f, 1.2f, -2.33f),
                        new Vector3(0.05f, 1.55f, 0.04f), 0.02f);
                    Geo(r, "SideLogo", MeshFactory.Disc(0.42f, 24), M("BagRed"),
                        new Vector3(s * 0.94f, 1.5f, -0.7f), new Vector3(0f, s * 90f, 0f));
                }
            }
            else
            {
                Geo(r, "BodyProfile", MeshFactory.Extrude(name + "_profile", new[]
                {
                    new Vector2(-1.95f, 0.3f), new Vector2(-1.98f, 0.68f),
                    new Vector2(-1.82f, 0.92f), new Vector2(-1.1f, 0.98f),
                    new Vector2(-0.72f, 1.42f), new Vector2(0.5f, 1.48f),
                    new Vector2(1.02f, 1.0f), new Vector2(1.72f, 0.94f),
                    new Vector2(1.98f, 0.7f), new Vector2(1.95f, 0.3f),
                }, 1.68f), M(paint), Vector3.zero, new Vector3(0f, -90f, 0f));
                RBox(r, "BodyLower", M(paint), new Vector3(0f, 0.5f, 0f),
                    new Vector3(1.8f, 0.55f, len - 0.15f), 0.18f);
                // Glasshouse + roof + pillars.
                RBox(r, "Glasshouse", M("GlassDark"), new Vector3(0f, 1.22f, -0.12f),
                    new Vector3(1.58f, 0.52f, 1.78f), 0.16f);
                RBox(r, "BodyRoof", M(paint), new Vector3(0f, 1.52f, -0.12f),
                    new Vector3(1.5f, 0.13f, 1.55f), 0.06f);
                var trim = new MergeSet();
                for (int s = -1; s <= 1; s += 2)
                {
                    trim.AddBox("Chrome", new Vector3(s * 0.91f, 0.72f, 0f),
                        new Vector3(0.04f, 0.09f, len - 0.7f), 0.03f);
                    for (int dI = 0; dI < 2; dI++)
                        trim.AddBox("ChromeDark", new Vector3(s * 0.92f, 0.98f, 0.45f - dI * 0.95f),
                            new Vector3(0.04f, 0.06f, 0.34f), 0.025f);
                }
                trim.Build(r, name + "_trim", false);
            }

            // Bumpers, grille, lights, plates, mirrors.
            float frontZ = len * 0.5f;
            RBox(r, "BumperF", M("DarkGray"), new Vector3(0f, 0.42f, frontZ + 0.04f),
                new Vector3(1.82f, 0.34f, 0.22f), 0.1f);
            RBox(r, "BumperR", M("DarkGray"), new Vector3(0f, 0.42f, -frontZ - 0.04f),
                new Vector3(1.82f, 0.34f, 0.22f), 0.1f);
            RBox(r, "Grille", M("GripBlack"), new Vector3(0f, 0.72f, frontZ + 0.06f),
                new Vector3(0.95f, 0.3f, 0.1f), 0.06f);
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(r, s < 0 ? "HeadlightL" : "HeadlightR", M("LampWarm"),
                    new Vector3(s * 0.64f, 0.78f, frontZ + 0.05f),
                    new Vector3(0.44f, 0.2f, 0.12f), 0.07f, new Vector3(0f, s * -8f, 0f));
                RBox(r, "TailLight", M("LampRed"), new Vector3(s * 0.64f, 0.82f, -frontZ - 0.05f),
                    new Vector3(0.44f, 0.18f, 0.1f), 0.06f);
                RBox(r, "Mirror", M(paint), new Vector3(s * 1.0f, 1.28f, van ? 1.25f : 0.72f),
                    new Vector3(0.12f, 0.24f, 0.34f), 0.05f);
                RBox(r, "MirrorGlass", M("MirrorGlass"), new Vector3(s * 1.0f, 1.28f, (van ? 1.25f : 0.72f) - 0.18f),
                    new Vector3(0.1f, 0.2f, 0.03f), 0.04f);
            }
            RBox(r, "PlateF", M("SoftWhite"), new Vector3(0f, 0.42f, frontZ + 0.17f),
                new Vector3(0.56f, 0.17f, 0.04f), 0.03f);
            RBox(r, "PlateR", M("SoftWhite"), new Vector3(0f, 0.55f, -frontZ - 0.17f),
                new Vector3(0.56f, 0.17f, 0.04f), 0.03f);

            CarWheel(r, "WheelFL", new Vector3(-0.86f, 0.36f, wz), 0.36f, 0.25f, name + "FL");
            CarWheel(r, "WheelFR", new Vector3(0.86f, 0.36f, wz), 0.36f, 0.25f, name + "FR");
            CarWheel(r, "WheelRL", new Vector3(-0.86f, 0.36f, -wz), 0.36f, 0.25f, name + "RL");
            CarWheel(r, "WheelRR", new Vector3(0.86f, 0.36f, -wz), 0.36f, 0.25f, name + "RR");
            // Wheel-arch trim.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Geo(r, "WheelArch", MeshFactory.TorusX(0.43f, 0.055f, 22, 8, 170f),
                        M("DarkGray"), new Vector3(sx * 0.9f, 0.36f, sz * wz),
                        new Vector3(-85f, 0f, 0f), new Vector3(0.7f, 1f, 1f));
            return root;
        }

        static void BuildVehiclePrefabs()
        {
            SavePrefab(BicycleLike("Bicycle", "Primary", false, false), "VehicleBicycle");
            SavePrefab(BicycleLike("EBike", "Success", true, true), "VehicleEBike");
            SavePrefab(MotorTwoWheeler("Scooter", "Gold", true), "VehicleScooter");
            SavePrefab(MotorTwoWheeler("Motorcycle", "Warning", false), "VehicleMotorcycle");
            SavePrefab(FourWheeler("Car", "Teal", false), "VehicleCar");
            SavePrefab(FourWheeler("Van", "SoftWhite", true), "VehicleVan");

            // Drone: rounded body, dome eye, arms, guarded rotors (Wheel*
            // pivots spin), package slung below, status lights.
            var drone = Empty(null, "Drone");
            RBox(drone.transform, "Body", M("CarPurple"), new Vector3(0f, 0.15f, 0f),
                new Vector3(0.85f, 0.34f, 0.95f), 0.15f);
            RBox(drone.transform, "BodyStripe", M("Gold"), new Vector3(0f, 0.15f, 0.1f),
                new Vector3(0.88f, 0.12f, 0.6f), 0.05f);
            Ell(drone.transform, "BodyDome", M("GlassDark"), new Vector3(0f, 0.36f, 0.08f),
                new Vector3(0.3f, 0.2f, 0.3f));
            Ell(drone.transform, "DroneEye", M("LampGreen"), new Vector3(0f, 0.12f, 0.5f),
                new Vector3(0.09f, 0.09f, 0.05f));
            RBox(drone.transform, "Package", M("PackageBrown"), new Vector3(0f, -0.34f, 0f),
                new Vector3(0.52f, 0.44f, 0.52f), 0.06f);
            RBox(drone.transform, "PackageTape", M("Gold"), new Vector3(0f, -0.11f, 0f),
                new Vector3(0.54f, 0.05f, 0.16f), 0.02f);
            string[] wn = { "WheelFL", "WheelFR", "WheelRL", "WheelRR" };
            Vector3[] wp =
            {
                new Vector3(-0.78f, 0.3f, 0.78f), new Vector3(0.78f, 0.3f, 0.78f),
                new Vector3(-0.78f, 0.3f, -0.78f), new Vector3(0.78f, 0.3f, -0.78f),
            };
            for (int i = 0; i < 4; i++)
            {
                TubeGeo(drone.transform, "Arm", M("DarkGray"), "dronearm" + i, new[]
                {
                    wp[i] * 0.35f + new Vector3(0f, 0.08f, 0f),
                    wp[i] + new Vector3(0f, -0.04f, 0f),
                }, 0.055f, 0.045f, 10);
                Geo(drone.transform, "RotorGuard", MeshFactory.TorusX(0.42f, 0.028f, 26, 8),
                    M("CarPurple"), wp[i] + new Vector3(0f, 0.1f, 0f),
                    new Vector3(0f, 0f, 90f));
                var rotor = Empty(drone.transform, wn[i], wp[i]);
                Geo(rotor.transform, "Motor", MeshFactory.TaperedY("dronemotor", 0.1f, 0.12f, 0.16f, 14),
                    M("GripBlack"), new Vector3(0f, -0.02f, 0f));
                var blades = new MergeSet();
                for (int bI = 0; bI < 3; bI++)
                    blades.AddBox("ChromeDark", new Vector3(0f, 0.12f, 0f),
                        new Vector3(0.82f, 0.025f, 0.11f), 0.01f,
                        new Vector3(0f, bI * 60f, 6f));
                blades.Build(rotor.transform, "Drone_blades" + i, false);
                Ell(drone.transform, "DroneLight", M(i < 2 ? "LampGreen" : "LampRed"),
                    wp[i] + new Vector3(0f, -0.12f, 0f), new Vector3(0.05f, 0.05f, 0.05f));
            }
            SavePrefab(drone, "VehicleDrone");

            // NPC cars: 4 colour variants + NpcCar component.
            string[] paints = { "CarRed", "CarBlue", "CarGreen", "CarYellow" };
            string[] names = { "NpcCarRed", "NpcCarBlue", "NpcCarGreen", "NpcCarYellow" };
            for (int i = 0; i < 4; i++)
            {
                var car = FourWheeler(names[i], paints[i], false);
                var npc = car.AddComponent<NpcCar>();
                npc.wheels.Clear();
                foreach (var t in car.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Wheel")) npc.wheels.Add(t);
                var col = car.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.8f, 0f);
                col.size = new Vector3(1.9f, 1.6f, 4.1f);
                col.isTrigger = true;
                SavePrefab(car, names[i]);
            }
        }

        // ---------------------------------------------------------- packages / markers
        static void BuildPackageAndMarkerPrefabs()
        {
            var pizza = Empty(null, "PackagePizza");
            RBox(pizza.transform, "Box", M("PizzaBox"), new Vector3(0f, 0.09f, 0f),
                new Vector3(0.64f, 0.18f, 0.64f), 0.05f);
            RBox(pizza.transform, "LidLine", M("Wood"), new Vector3(0f, 0.185f, 0f),
                new Vector3(0.6f, 0.03f, 0.6f), 0.01f);
            Geo(pizza.transform, "PizzaLogo", MeshFactory.Disc(0.2f, 22), M("Gold"),
                new Vector3(0f, 0.205f, 0f), new Vector3(-90f, 0f, 0f));
            var pm = new MergeSet();
            Vector2[] dots = { new Vector2(-0.08f, 0.07f), new Vector2(0.09f, 0.05f),
                               new Vector2(0f, -0.09f) };
            foreach (Vector2 d in dots)
                pm.Add("HotDogRed", MeshFactory.Disc(0.045f, 12),
                    new Vector3(d.x, 0.21f, d.y), new Vector3(-90f, 0f, 0f));
            pm.Build(pizza.transform, "PackagePizza_logo", false);
            SavePrefab(pizza, "PackagePizza");

            var burger = Empty(null, "PackageBurger");
            Geo(burger.transform, "BunBottom", MeshFactory.Lathe("burgerbunB", new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.24f, 0.01f), new Vector2(0.27f, 0.09f),
                new Vector2(0.24f, 0.15f),
            }, 20), M("BurgerBun"), Vector3.zero);
            Geo(burger.transform, "Patty", MeshFactory.TaperedY("burgerpatty", 0.29f, 0.29f, 0.1f, 20),
                M("WoodDark"), new Vector3(0f, 0.15f, 0f));
            Geo(burger.transform, "Cheese", MeshFactory.Extrude("burgercheese", new[]
            {
                new Vector2(-0.3f, -0.3f), new Vector2(0.3f, -0.3f),
                new Vector2(0.3f, 0.3f), new Vector2(-0.3f, 0.3f),
            }, 0.035f), M("Gold"), new Vector3(0f, 0.27f, 0f), new Vector3(90f, 24f, 0f));
            Geo(burger.transform, "Lettuce", MeshFactory.TorusX(0.27f, 0.05f, 22, 8),
                M("Leaf"), new Vector3(0f, 0.31f, 0f), new Vector3(0f, 0f, 90f),
                new Vector3(0.55f, 1f, 1f));
            Geo(burger.transform, "BunTop", MeshFactory.Lathe("burgerbunT", new[]
            {
                new Vector2(0.28f, 0f), new Vector2(0.27f, 0.1f), new Vector2(0.19f, 0.2f),
                new Vector2(0.001f, 0.26f),
            }, 20), M("BurgerBun"), new Vector3(0f, 0.33f, 0f));
            var seeds = new MergeSet();
            for (int i = 0; i < 8; i++)
            {
                float a = i * 2.39f;
                seeds.Add("AwningCream", MeshFactory.Ellipsoid(0.022f, 0.012f, 0.014f, 8, 6),
                    new Vector3(Mathf.Sin(a) * 0.15f, 0.55f - (i % 3) * 0.035f, Mathf.Cos(a) * 0.15f),
                    new Vector3(0f, a * Mathf.Rad2Deg, 0f));
            }
            seeds.Build(burger.transform, "PackageBurger_seeds", false);
            SavePrefab(burger, "PackageBurger");

            var hotdog = Empty(null, "PackageHotDog");
            TubeGeo(hotdog.transform, "Bun", M("BurgerBun"), "hotdogbun", new[]
            {
                new Vector3(0f, 0.15f, -0.36f), new Vector3(0f, 0.13f, 0f),
                new Vector3(0f, 0.15f, 0.36f),
            }, 0.17f, 0.17f, 14);
            TubeGeo(hotdog.transform, "Sausage", M("HotDogRed"), "hotdogsausage", new[]
            {
                new Vector3(0f, 0.27f, -0.42f), new Vector3(0f, 0.29f, 0f),
                new Vector3(0f, 0.27f, 0.42f),
            }, 0.1f, 0.1f, 14);
            TubeGeo(hotdog.transform, "Mustard", M("Gold"), "hotdogmustard", new[]
            {
                new Vector3(-0.05f, 0.36f, -0.36f), new Vector3(0.05f, 0.37f, -0.18f),
                new Vector3(-0.05f, 0.37f, 0f), new Vector3(0.05f, 0.37f, 0.18f),
                new Vector3(-0.04f, 0.36f, 0.36f),
            }, 0.022f, 0.022f, 7);
            SavePrefab(hotdog, "PackageHotDog");

            var parcel = Empty(null, "PackageParcel");
            RBox(parcel.transform, "Box", M("PackageBrown"), new Vector3(0f, 0.3f, 0f),
                new Vector3(0.62f, 0.6f, 0.62f), 0.06f);
            RBox(parcel.transform, "TapeTop", M("Gold"), new Vector3(0f, 0.61f, 0f),
                new Vector3(0.64f, 0.04f, 0.17f), 0.015f);
            RBox(parcel.transform, "TapeSide", M("Gold"), new Vector3(0f, 0.3f, 0.315f),
                new Vector3(0.17f, 0.6f, 0.03f), 0.015f);
            RBox(parcel.transform, "Label", M("SoftWhite"), new Vector3(0.14f, 0.42f, 0.32f),
                new Vector3(0.26f, 0.18f, 0.02f), 0.01f, new Vector3(0f, 0f, -4f));
            SavePrefab(parcel, "PackageParcel");

            // Destination marker: tapered beam + ground ring + orb + chevrons.
            var marker = Empty(null, "DestinationMarker");
            Geo(marker.transform, "Beam", MeshFactory.Lathe("markerbeam", new[]
            {
                new Vector2(1.25f, 0f), new Vector2(0.95f, 6f), new Vector2(0.55f, 13f),
            }, 22), M("MarkerGold"), Vector3.zero, default(Vector3), default(Vector3),
                false, false);
            Geo(marker.transform, "Ring", MeshFactory.Ring(1.35f, 1.75f, 40), M("MarkerGreen"),
                new Vector3(0f, 0.1f, 0f), new Vector3(-90f, 0f, 0f),
                default(Vector3), false, false);
            Ell(marker.transform, "Orb", M("Gold"), new Vector3(0f, 3.4f, 0f),
                new Vector3(0.42f, 0.42f, 0.42f));
            Geo(marker.transform, "OrbRing", MeshFactory.TorusX(0.62f, 0.05f, 26, 8),
                M("Reflective"), new Vector3(0f, 3.4f, 0f), new Vector3(24f, 0f, 90f));
            SavePrefab(marker, "DestinationMarker");

            // GPS arrow: extruded flat arrow pointing +Z.
            var arrow = Empty(null, "GpsArrow");
            Geo(arrow.transform, "ArrowBody", MeshFactory.Extrude("gpsarrow", new[]
            {
                new Vector2(-0.16f, -0.85f), new Vector2(0.16f, -0.85f),
                new Vector2(0.16f, 0.05f), new Vector2(0.46f, 0.05f),
                new Vector2(0f, 0.85f), new Vector2(-0.46f, 0.05f),
                new Vector2(-0.16f, 0.05f),
            }, 0.18f), M("Gold"), Vector3.zero, new Vector3(90f, 0f, 0f));
            Geo(arrow.transform, "ArrowTip", MeshFactory.Extrude("gpsarrowtip", new[]
            {
                new Vector2(-0.46f, 0.05f), new Vector2(0.46f, 0.05f), new Vector2(0f, 0.85f),
            }, 0.2f), M("Success"), Vector3.zero, new Vector3(90f, 0f, 0f));
            SavePrefab(arrow, "GpsArrow");
        }

        // ---------------------------------------------------------- VFX
        static GameObject ParticlePrefab(string name, Color color, float size, float speed,
            int count, float lifetime, ParticleSystemShapeType shape, bool gravity)
        {
            var root = Empty(null, name);
            var ps = root.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = color;
            main.maxParticles = Mathf.Max(count * 2, 64);
            main.gravityModifier = gravity ? 0.6f : 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shapeModule = ps.shape;
            shapeModule.shapeType = shape;
            shapeModule.radius = 0.6f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                var mat = new Material(shader) { name = name + "Mat" };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                UnityEditor.AssetDatabase.CreateAsset(mat, MatDir + "/" + name + "Mat.mat");
                renderer.sharedMaterial = mat;
            }
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return root;
        }

        static void BuildVfxPrefabs()
        {
            SavePrefab(ParticlePrefab("VfxConfetti", Palette.Gold, 0.16f, 5f, 90, 1.6f,
                ParticleSystemShapeType.Cone, true), "VfxConfetti");
            SavePrefab(ParticlePrefab("VfxCoins", new Color(1f, 0.8f, 0.2f), 0.2f, 3.5f, 40, 1.2f,
                ParticleSystemShapeType.Cone, true), "VfxCoins");
            SavePrefab(ParticlePrefab("VfxWarning", Palette.Warning, 0.22f, 2f, 26, 0.9f,
                ParticleSystemShapeType.Sphere, false), "VfxWarning");
            SavePrefab(ParticlePrefab("VfxDust", new Color(0.8f, 0.78f, 0.72f, 0.7f), 0.4f, 1.2f, 30, 1.1f,
                ParticleSystemShapeType.Sphere, false), "VfxDust");
            SavePrefab(ParticlePrefab("VfxSparkle", new Color(0.6f, 0.9f, 1f), 0.14f, 1.6f, 36, 1f,
                ParticleSystemShapeType.Sphere, false), "VfxSparkle");
            SavePrefab(ParticlePrefab("VfxPickupRing", Palette.Success, 0.24f, 2.6f, 48, 0.9f,
                ParticleSystemShapeType.Circle, false), "VfxPickupRing");
        }
    }
}
