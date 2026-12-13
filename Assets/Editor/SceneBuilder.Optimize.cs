using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// Reconstruction v1.1 performance pass, run at the end of BuildScene
    /// (authored scene in, optimized scene out — never hand-edit YAML):
    ///
    /// 1. Chunked static mesh merging: static city renderers (not under
    ///    an LODGroup, not animated/scripted markers) are combined by
    ///    44 m spatial chunk + material + shadow mode into one mesh per
    ///    group. Originals are disabled (colliders/scripts untouched).
    ///    Crosswalk/lane quads, sidewalks, fences, props etc. collapse
    ///    from thousands of draw calls to a few hundred. LODGroup
    ///    subtrees (buildings/trees) keep their LOD switching.
    /// 2. Shadow-caster budget: flat ground detail and small props
    ///    (&lt; 1 m) stop casting; merged groups inherit the budget.
    /// 3. Static minimap: a builder-drawn 512px map texture replaces the
    ///    per-frame minimap camera (second full city render).
    /// 4. UI raycast targets off decorative graphics.
    /// 5. Light probe grid for dynamic objects (baked lightmaps are
    ///    infeasible in this VM — see docs/RECONSTRUCTION_V1_1.md).
    /// 6. Texture import settings (colormap compression/mips) and mesh
    ///    Read/Write off for imported models + generated meshes, after
    ///    merging (merge needs CPU mesh data; BuildAll re-enables
    ///    importer readability at start).
    /// </summary>
    public static partial class SceneBuilder
    {
        const float ChunkSize = 44f;
        public const string MinimapTexturePath = "Assets/UI/minimap_static.png";

        static void OptimizeScene(Transform city)
        {
            int enabledBefore = CountEnabledRenderers();
            int castersBefore = CountShadowCasters();
            ApplyShadowBudget(city);
            int merged = MergeStaticChunks(city);
            merged += MergeLodGroups(city);
            BuildStaticMinimap();
            RemoveMinimapCamera();
            OptimizeUiRaycasts();
            BuildLightProbes(city);
            int enabledAfter = CountEnabledRenderers();
            int castersAfter = CountShadowCasters();
            Debug.Log("[SceneBuilder] OPTIMIZE mergedRenderers=" + merged
                + " enabledRenderers " + enabledBefore + "->" + enabledAfter
                + " shadowCasters " + castersBefore + "->" + castersAfter);
        }

        static int CountEnabledRenderers()
        {
            int n = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.enabled && r.gameObject.activeInHierarchy) n++;
            return n;
        }

        static int CountShadowCasters()
        {
            int n = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.enabled && r.gameObject.activeInHierarchy
                    && r.shadowCastingMode != ShadowCastingMode.Off) n++;
            return n;
        }

        // ------------------------------------------------ shadow budget
        static void ApplyShadowBudget(Transform city)
        {
            int turnedOff = 0;
            foreach (var r in city.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.shadowCastingMode == ShadowCastingMode.Off) continue;
                Vector3 size = r.bounds.size;
                float maxDim = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                // Flat ground detail (roads paint, sidewalks, rings) and
                // small props contribute nothing readable to a 35-110 m
                // shadow map but cost a full shadow draw each.
                if (size.y < 0.25f || maxDim < 1.0f)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    turnedOff++;
                }
            }
            Debug.Log("[SceneBuilder] shadow budget: casters off=" + turnedOff);
        }

        // ------------------------------------------------ chunk merging
        sealed class MergeGroup
        {
            public Material material;
            public ShadowCastingMode cast;
            public bool receive;
            public readonly List<CombineInstance> parts = new List<CombineInstance>();
            public readonly List<MeshRenderer> sources = new List<MeshRenderer>();
            public int vertexCount;
        }

        static int MergeStaticChunks(Transform city)
        {
            var groups = new Dictionary<string, MergeGroup>();
            int skippedLod = 0, skippedOther = 0, skippedUnreadable = 0;
            foreach (var r in city.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.gameObject.layer == MinimapLayer) { skippedOther++; continue; }
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) { skippedOther++; continue; }
                if (r.sharedMaterials.Length != 1 || r.sharedMaterial == null)
                { skippedOther++; continue; }
                if (r.sharedMaterial.renderQueue >= 3000) { skippedOther++; continue; }
                if (r.GetComponentInParent<LODGroup>() != null) { skippedLod++; continue; }
                if (r.GetComponentInParent<TrafficLightController>() != null
                    || r.GetComponentInParent<AmbientLife>() != null)
                { skippedOther++; continue; }
                string n = r.gameObject.name;
                if (n.StartsWith("Lamp", StringComparison.Ordinal)
                    || n.StartsWith("Minimap", StringComparison.Ordinal)
                    || n.StartsWith("Cloud", StringComparison.Ordinal)
                    || n.StartsWith("Bird", StringComparison.Ordinal)
                    || n == "Beam" || n == "Ring" || n == "Orb")
                { skippedOther++; continue; }
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) == 0)
                { skippedOther++; continue; }
                Mesh mesh = filter.sharedMesh;
                if (!mesh.isReadable) { skippedUnreadable++; continue; }
                Vector3 size = r.bounds.size;
                if (Mathf.Max(size.x, size.z) > 60f) { skippedOther++; continue; }
                Matrix4x4 m = r.transform.localToWorldMatrix;
                if (m.determinant < 0f) { skippedOther++; continue; } // mirrored

                int cx = Mathf.FloorToInt(r.bounds.center.x / ChunkSize);
                int cz = Mathf.FloorToInt(r.bounds.center.z / ChunkSize);
                string key = cx + "_" + cz + "_" + r.sharedMaterial.GetInstanceID()
                    + "_" + (int)r.shadowCastingMode + "_" + (r.receiveShadows ? 1 : 0);
                MergeGroup group;
                if (!groups.TryGetValue(key, out group))
                {
                    group = new MergeGroup
                    {
                        material = r.sharedMaterial,
                        cast = r.shadowCastingMode,
                        receive = r.receiveShadows,
                    };
                    groups[key] = group;
                }
                group.parts.Add(new CombineInstance
                {
                    mesh = mesh,
                    subMeshIndex = 0,
                    transform = m,
                });
                group.sources.Add(r);
                group.vertexCount += mesh.vertexCount;
            }

            var chunkRoot = Empty(city, "MergedChunks");
            int merged = 0, chunkMeshes = 0, index = 0;
            foreach (var pair in groups)
            {
                MergeGroup group = pair.Value;
                if (group.parts.Count < 2) continue; // no win merging one
                var combined = new Mesh
                {
                    name = "Chunk_" + pair.Key.Replace('-', 'n'),
                    indexFormat = group.vertexCount > 65000
                        ? IndexFormat.UInt32 : IndexFormat.UInt16,
                };
                combined.CombineMeshes(group.parts.ToArray(), true, true, false);
                combined.RecalculateBounds();
                string safeMat = group.material.name.Replace('/', '_')
                    .Replace(' ', '_');
                string assetName = "Chunk_" + index + "_" + safeMat;
                combined.name = assetName;
                AssetDatabase.CreateAsset(combined,
                    MeshFactory.MeshDir + "/" + assetName + ".asset");
                var go = Empty(chunkRoot.transform, assetName);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = combined;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = group.material;
                mr.shadowCastingMode = group.cast;
                mr.receiveShadows = group.receive;
                SetStatic(go, false);
                foreach (var source in group.sources) source.enabled = false;
                merged += group.sources.Count;
                chunkMeshes++;
                index++;
            }
            Debug.Log("[SceneBuilder] chunk merge: groups=" + groups.Count
                + " chunkMeshes=" + chunkMeshes + " merged=" + merged
                + " skippedLod=" + skippedLod + " skippedOther=" + skippedOther
                + " skippedUnreadable=" + skippedUnreadable);
            return merged;
        }

        // ------------------------------------------------ LOD merging
        /// <summary>
        /// Buildings/trees keep LOD switching, but each LOD level was
        /// authored from many small part renderers (LOD0 alone was the
        /// largest remaining renderer count). Merge each level's parts
        /// by material + shadow mode into one mesh per group, in
        /// LODGroup local space; originals disabled, colliders/scripts
        /// untouched. Same exclusions as chunk merging.
        /// </summary>
        static int MergeLodGroups(Transform city)
        {
            int merged = 0, meshes = 0, index = 0;
            foreach (var lodGroup in city.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = lodGroup.GetLODs();
                bool changed = false;
                for (int level = 0; level < lods.Length; level++)
                {
                    var groups = new Dictionary<string, MergeGroup>();
                    var keep = new List<Renderer>();
                    foreach (var r in lods[level].renderers)
                    {
                        if (r == null) continue;
                        var mr = r as MeshRenderer;
                        var filter = r.GetComponent<MeshFilter>();
                        string n = r.gameObject.name;
                        bool mergeable = mr != null && r.enabled
                            && r.gameObject.activeInHierarchy
                            && filter != null && filter.sharedMesh != null
                            && filter.sharedMesh.isReadable
                            && r.sharedMaterials.Length == 1
                            && r.sharedMaterial != null
                            && r.sharedMaterial.renderQueue < 3000
                            && r.GetComponentInParent<TrafficLightController>() == null
                            && r.GetComponentInParent<AmbientLife>() == null
                            && !n.StartsWith("Lamp", StringComparison.Ordinal)
                            && !n.StartsWith("Cloud", StringComparison.Ordinal)
                            && !n.StartsWith("Bird", StringComparison.Ordinal)
                            && n != "Beam" && n != "Ring" && n != "Orb"
                            && r.transform.localToWorldMatrix.determinant >= 0f;
                        if (!mergeable) { keep.Add(r); continue; }
                        string key = r.sharedMaterial.GetInstanceID()
                            + "_" + (int)r.shadowCastingMode
                            + "_" + (r.receiveShadows ? 1 : 0);
                        MergeGroup group;
                        if (!groups.TryGetValue(key, out group))
                        {
                            group = new MergeGroup
                            {
                                material = r.sharedMaterial,
                                cast = r.shadowCastingMode,
                                receive = r.receiveShadows,
                            };
                            groups[key] = group;
                        }
                        group.parts.Add(new CombineInstance
                        {
                            mesh = filter.sharedMesh,
                            subMeshIndex = 0,
                            transform = lodGroup.transform.worldToLocalMatrix
                                * r.transform.localToWorldMatrix,
                        });
                        group.sources.Add(mr);
                        group.vertexCount += filter.sharedMesh.vertexCount;
                    }
                    foreach (var pair in groups)
                    {
                        MergeGroup group = pair.Value;
                        if (group.parts.Count < 2)
                        {
                            keep.Add(group.sources[0]);
                            continue;
                        }
                        var combined = new Mesh
                        {
                            indexFormat = group.vertexCount > 65000
                                ? IndexFormat.UInt32 : IndexFormat.UInt16,
                        };
                        combined.CombineMeshes(group.parts.ToArray(), true, true, false);
                        combined.RecalculateBounds();
                        string safeMat = group.material.name.Replace('/', '_')
                            .Replace(' ', '_');
                        string assetName = "LodMerge_" + index + "_L" + level
                            + "_" + safeMat;
                        combined.name = assetName;
                        AssetDatabase.CreateAsset(combined,
                            MeshFactory.MeshDir + "/" + assetName + ".asset");
                        var go = Empty(lodGroup.transform, assetName);
                        var mf = go.AddComponent<MeshFilter>();
                        mf.sharedMesh = combined;
                        var mr2 = go.AddComponent<MeshRenderer>();
                        mr2.sharedMaterial = group.material;
                        mr2.shadowCastingMode = group.cast;
                        mr2.receiveShadows = group.receive;
                        SetStatic(go, false);
                        foreach (var source in group.sources) source.enabled = false;
                        keep.Add(mr2);
                        merged += group.sources.Count;
                        meshes++;
                        index++;
                        changed = true;
                    }
                    lods[level].renderers = keep.ToArray();
                }
                if (changed) lodGroup.SetLODs(lods);
            }
            Debug.Log("[SceneBuilder] lod merge: meshes=" + meshes
                + " merged=" + merged);
            return merged;
        }

        // ------------------------------------------------ static minimap
        /// <summary>
        /// Draws the neighbourhood map (grass, blocks, avenues,
        /// sidewalks, park, restaurant/customer markers) into a 512px
        /// texture from the same layout constants the city builder
        /// uses. HUD uvRect follows the player (110 m span, north-up).
        /// </summary>
        static void BuildStaticMinimap()
        {
            const int px = 512;
            const float world = 190f;
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false);
            Color grass = Palette.Hex("#58B368");
            Color block = Palette.Hex("#7CC98A");
            Color asphalt = Palette.Hex("#3A4048");
            Color sidewalk = Palette.Hex("#B9C0CC");
            Color park = Palette.Hex("#3F9455");
            Color water = Palette.Hex("#7FC4E8");
            var pixels = new Color[px * px];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = grass;
            tex.SetPixels(pixels);

            Func<float, int> toPx = w => Mathf.Clamp(
                Mathf.RoundToInt((w + world * 0.5f) / world * px), 0, px - 1);
            Action<float, float, float, float, Color> rect =
                (x0, z0, x1, z1, color) =>
                {
                    int ix0 = toPx(Mathf.Min(x0, x1)), ix1 = toPx(Mathf.Max(x0, x1));
                    int iz0 = toPx(Mathf.Min(z0, z1)), iz1 = toPx(Mathf.Max(z0, z1));
                    for (int y = iz0; y <= iz1; y++)
                        for (int x = ix0; x <= ix1; x++)
                            tex.SetPixel(x, y, color);
                };

            // Blocks between avenues.
            float[] edges = { -95f, -71f, -17f, 17f, 71f, 95f };
            for (int i = 0; i < edges.Length - 1; i++)
                for (int j = 0; j < edges.Length - 1; j++)
                    rect(edges[i] + 1f, edges[j] + 1f,
                         edges[i + 1] - 1f, edges[j + 1] - 1f, block);
            // Park block (centre-west) + fountain.
            rect(-16f, -16f, 16f, 16f, park);
            rect(-3f, -3f, 3f, 3f, water);
            // Sidewalks then avenues (10 m asphalt, 3 m walks at ±6.5).
            foreach (float a in Avenues)
            {
                rect(a - 8f, -95f, a + 8f, 95f, sidewalk);
                rect(-95f, a - 8f, 95f, a + 8f, sidewalk);
            }
            foreach (float a in Avenues)
            {
                rect(a - 5f, -95f, a + 5f, 95f, asphalt);
                rect(-95f, a - 5f, 95f, a + 5f, asphalt);
            }
            // Delivery markers: restaurants gold, customers white.
            foreach (var point in restaurantPoints)
            {
                Vector3 p = point.transform.position;
                rect(p.x - 2.2f, p.z - 2.2f, p.x + 2.2f, p.z + 2.2f,
                    Palette.Hex("#FFC344"));
            }
            foreach (var point in customerPoints)
            {
                Vector3 p = point.transform.position;
                rect(p.x - 1.4f, p.z - 1.4f, p.x + 1.4f, p.z + 1.4f,
                    Palette.Hex("#F4F7FC"));
            }
            tex.Apply(false, false);
            string dir = Path.GetDirectoryName(MinimapTexturePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(MinimapTexturePath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(MinimapTexturePath,
                ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(MinimapTexturePath)
                as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 512;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
            var mapTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MinimapTexturePath);
            int assigned = 0;
            if (mapTex != null)
            {
                foreach (var raw in UnityEngine.Object.FindObjectsByType<RawImage>(
                             FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (raw.texture != null) continue;
                    raw.texture = mapTex;
                    raw.uvRect = new Rect(0.25f, 0.25f, 0.5f, 0.5f);
                    assigned++;
                }
            }
            Debug.Log("[SceneBuilder] static minimap assigned to "
                + assigned + " RawImages (HUD + CityMap)");
        }

        static void RemoveMinimapCamera()
        {
            int removed = 0;
            foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cam.targetTexture == null) continue;
                Debug.Log("[SceneBuilder] removing minimap camera " + cam.name
                    + " (static map replaces per-frame city render)");
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
                removed++;
            }
            // Minimap-layer discs are now invisible to every camera.
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t != null && t.gameObject.layer == MinimapLayer)
                {
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
                    removed++;
                }
            }
            Debug.Log("[SceneBuilder] minimap camera/discs removed=" + removed);
        }

        // ------------------------------------------------ UI raycasts
        static void OptimizeUiRaycasts()
        {
            int turnedOff = 0;
            foreach (var graphic in UnityEngine.Object.FindObjectsByType<Graphic>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!graphic.raycastTarget) continue;
                // Keep raycasts only where a control needs them.
                // includeInactive=true is critical: most screens and the
                // offer banner are inactive at build time, and
                // GetComponentInParent without it returns null inside
                // inactive hierarchies — which silently disabled the
                // Accept button's raycast (found by RealDrag test).
                bool interactive =
                    graphic.GetComponentInParent<Button>(true) != null
                    || graphic.GetComponentInParent<Slider>(true) != null
                    || graphic.GetComponentInParent<Toggle>(true) != null
                    || graphic.GetComponentInParent<InputField>(true) != null
                    || graphic.GetComponentInParent<ScrollRect>(true) != null
                    || graphic.GetComponentInParent<VirtualJoystick>(true) != null
                    || graphic.GetComponentInParent<TouchButton>(true) != null
                    || graphic.gameObject.name.StartsWith("Screen_",
                        StringComparison.Ordinal);
                if (!interactive)
                {
                    graphic.raycastTarget = false;
                    turnedOff++;
                }
            }
            Debug.Log("[SceneBuilder] UI raycast targets off=" + turnedOff);
        }

        // ------------------------------------------------ light probes
        static void BuildLightProbes(Transform city)
        {
            var go = Empty(city, "LightProbes");
            var group = go.AddComponent<LightProbeGroup>();
            var positions = new List<Vector3>();
            for (float x = -88f; x <= 88f; x += 22f)
                for (float z = -88f; z <= 88f; z += 22f)
                {
                    positions.Add(new Vector3(x, 1.5f, z));
                    positions.Add(new Vector3(x, 6f, z));
                }
            group.probePositions = positions.ToArray();
            Debug.Log("[SceneBuilder] light probes=" + positions.Count);
        }

        // ------------------------------------------------ import settings
        /// <summary>
        /// Texture audit pass: colormap/atlas textures get mipmaps +
        /// platform compression + sane max size. UI sprites already
        /// ship mip-off at ≤512 (correct for UI) and are left alone.
        /// </summary>
        static void ApplyTextureImportSettings()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D",
                         new[] { "Assets/ThirdParty" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                bool dirty = false;
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
                if (importer.maxTextureSize > 1024)
                { importer.maxTextureSize = 1024; dirty = true; }
                if (importer.textureCompression
                    == TextureImporterCompression.Uncompressed)
                {
                    importer.textureCompression =
                        TextureImporterCompression.Compressed;
                    dirty = true;
                }
                if (dirty) { importer.SaveAndReimport(); changed++; }
            }
            Debug.Log("[SceneBuilder] texture import settings updated=" + changed);
        }

        /// <summary>
        /// Mesh Read/Write: imported models must be readable while the
        /// builder measures/combines them, then non-readable in the
        /// shipped scene (halves mesh memory: no CPU copy). BuildAll
        /// calls this with true at start, false at end. Generated
        /// MeshFactory/chunk .asset meshes get m_IsReadable=false via
        /// SerializedObject (regenerated every BuildAll).
        /// </summary>
        static void SetImportedMeshReadability(bool readable)
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Model",
                         new[] { "Assets/ThirdParty" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                if (importer.isReadable != readable)
                {
                    importer.isReadable = readable;
                    importer.SaveAndReimport();
                    changed++;
                }
            }
            Debug.Log("[SceneBuilder] model readability=" + readable
                + " reimported=" + changed);
        }

        static void SetGeneratedMeshesNonReadable()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh",
                         new[] { MeshFactory.MeshDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null || !mesh.isReadable) continue;
                var so = new SerializedObject(mesh);
                var prop = so.FindProperty("m_IsReadable");
                if (prop != null && prop.boolValue)
                {
                    prop.boolValue = false;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(mesh);
                    changed++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneBuilder] generated meshes non-readable=" + changed);
        }
    }
}
