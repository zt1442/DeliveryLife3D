using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// One-off evaluation probe for staged third-party assets
    /// (reconstruction): bounds, renderer/clip counts, mesh readability
    /// for Kenney Mini / Quaternius characters, Food/Furniture props,
    /// KayKit bits, and Poppins font loading. Writes Logs/asset_probe.txt.
    /// </summary>
    public static class AssetProbe
    {
        static readonly List<string> lines = new List<string>();

        [MenuItem("Delivery Life/Probe Staged Assets")]
        public static void Run()
        {
            lines.Clear();
            try
            {
                string[] models =
                {
                    "Assets/ThirdParty/Kenney/MiniCharacters/character-male-a.fbx",
                    "Assets/ThirdParty/Kenney/MiniCharacters/character-female-a.fbx",
                    "Assets/ThirdParty/Kenney/MiniCharacters/character-worker.fbx",
                    "Assets/ThirdParty/Quaternius/UltimateAnimatedCharacter/Casual_Male.fbx",
                    "Assets/ThirdParty/Quaternius/UltimateAnimatedCharacter/Casual_Female.fbx",
                    "Assets/ThirdParty/Quaternius/UltimateAnimatedCharacter/Worker_Male.fbx",
                    "Assets/ThirdParty/Kenney/FoodKit/pizza.fbx",
                    "Assets/ThirdParty/Kenney/FoodKit/pizza-box.fbx",
                    "Assets/ThirdParty/Kenney/FoodKit/burger.fbx",
                    "Assets/ThirdParty/Kenney/FoodKit/fries.fbx",
                    "Assets/ThirdParty/Kenney/FoodKit/soda.fbx",
                    "Assets/ThirdParty/Kenney/FurnitureKit/chair.fbx",
                    "Assets/ThirdParty/Kenney/FurnitureKit/tableRound.fbx",
                    "Assets/ThirdParty/Kenney/FurnitureKit/kitchenBar.fbx",
                    "Assets/ThirdParty/Kenney/FurnitureKit/pottedPlant.fbx",
                    "Assets/ThirdParty/KayKit/CityBuilderBits/bench.obj",
                    "Assets/ThirdParty/KayKit/CityBuilderBits/bush.obj",
                    "Assets/ThirdParty/KayKit/CityBuilderBits/streetlight.obj",
                    "Assets/ThirdParty/KayKit/CityBuilderBits/building_A_withoutBase.obj",
                };
                foreach (string path in models) ProbeModel(path);

                string[] fonts =
                {
                    "Assets/ThirdParty/GoogleFonts/Poppins/Poppins-Regular.ttf",
                    "Assets/ThirdParty/GoogleFonts/Poppins/Poppins-SemiBold.ttf",
                    "Assets/ThirdParty/GoogleFonts/Poppins/Poppins-Bold.ttf",
                    "Assets/ThirdParty/GoogleFonts/Poppins/Poppins-ExtraBold.ttf",
                };
                foreach (string path in fonts)
                {
                    var font = AssetDatabase.LoadAssetAtPath<Font>(path);
                    lines.Add("FONT " + path + " loaded=" + (font != null)
                        + (font != null ? " name=" + font.name + " dynamic=" + font.dynamic : ""));
                }

                // Mesh readability sample (combine feasibility).
                var meshGuids = AssetDatabase.FindAssets("t:Mesh",
                    new[] { "Assets/ThirdParty/Kenney/Suburban" });
                int readable = 0, total = 0;
                foreach (string g in meshGuids)
                {
                    var m = AssetDatabase.LoadAssetAtPath<Mesh>(
                        AssetDatabase.GUIDToAssetPath(g));
                    if (m == null) continue;
                    total++;
                    if (m.isReadable) readable++;
                }
                lines.Add("Kenney Suburban meshes readable " + readable + "/" + total);
            }
            catch (Exception e)
            {
                lines.Add("EXCEPTION " + e);
            }
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, "asset_probe.txt"), lines.ToArray());
            foreach (string l in lines) Debug.Log("[AssetProbe] " + l);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void ProbeModel(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                lines.Add("MODEL MISSING " + path);
                return;
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.transform.position = Vector3.zero;
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            int skinned = 0, tris = 0;
            bool first = true;
            Bounds bounds = new Bounds();
            var matNames = new List<string>();
            foreach (var r in renderers)
            {
                if (r is SkinnedMeshRenderer) skinned++;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
                foreach (var m in r.sharedMaterials)
                    if (m != null && !matNames.Contains(m.name)) matNames.Add(m.name);
                Mesh mesh = null;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) mesh = smr.sharedMesh;
                if (mesh != null)
                    for (int s = 0; s < mesh.subMeshCount; s++)
                        tris += (int)mesh.GetIndexCount(s) / 3;
            }
            var animator = inst.GetComponentInChildren<Animator>(true);
            var clips = AssetDatabase.LoadAllAssetsAtPath(path);
            var clipNames = new List<string>();
            foreach (var o in clips)
            {
                var clip = o as AnimationClip;
                if (clip != null && !clip.name.StartsWith("__preview"))
                    clipNames.Add(clip.name + "(" + clip.length.ToString("F2") + "s)");
            }
            lines.Add("MODEL " + path
                + " renderers=" + renderers.Length + " skinned=" + skinned
                + " tris=" + tris
                + " boundsSize=" + bounds.size.ToString("F2")
                + " boundsMinY=" + bounds.min.y.ToString("F2")
                + " animator=" + (animator != null)
                + " avatar=" + (animator != null && animator.avatar != null)
                + " human=" + (animator != null && animator.avatar != null && animator.avatar.isHuman)
                + " mats=[" + string.Join(",", matNames.ToArray()) + "]"
                + " clips=" + clipNames.Count
                + " [" + string.Join(", ", clipNames.ToArray()) + "]");
            UnityEngine.Object.DestroyImmediate(inst);
        }
    }
}
