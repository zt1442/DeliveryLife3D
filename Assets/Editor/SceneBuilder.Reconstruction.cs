using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// Reconstruction v1.1 content integration:
    /// - Pedestrians: Kenney Mini Characters (CC0, 2 skinned renderers,
    ///   real idle/walk clips) replace the ~70-renderer authored
    ///   segmented pedestrian. Four variants pooled round-robin.
    ///   Courier stays authored: Mini has no pedal-cycle clip and no
    ///   helmet/bag, while the authored courier pedals in sync with
    ///   the crank (evaluation in docs/RECONSTRUCTION_V1_1.md).
    ///   Quaternius characters were rejected: 3.4 m import height,
    ///   6 materials / 6.5k tris, realistic proportions clash with the
    ///   Kenney city style.
    /// - Restaurants: Kenney Food Kit + Furniture Kit props and KayKit
    ///   City Builder Bits street props dress both storefronts.
    /// All models normalized by measured bounds (import units vary).
    /// </summary>
    public static partial class SceneBuilder
    {
        // ------------------------------------------ third-party placement
        /// <summary>
        /// Instantiates a staged FBX/OBJ under parent, scaled so its
        /// height (or max dimension) equals target metres, centred on
        /// x/z with base at local y=0, then offset by pos / rotY.
        /// Materials remapped to shared palette/colormap materials.
        /// Returns null (with warning) if the model fails to load.
        /// </summary>
        static GameObject PlaceThirdParty(Transform parent, string path,
            float target, bool byHeight, Vector3 pos, float rotY,
            string colormapPack)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogWarning("[SceneBuilder] third-party model missing: " + path);
                return null;
            }
            var holder = Empty(parent, System.IO.Path.GetFileNameWithoutExtension(path), pos);
            holder.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            // Keep the FBX root name: animation clip paths bind by
            // hierarchy name below the Animator root.
            inst.transform.SetParent(holder.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            bool first = true;
            Bounds raw = new Bounds();
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { raw = r.bounds; first = false; }
                else raw.Encapsulate(r.bounds);
            }
            // Bounds are world-space; convert centre offset to holder
            // local by measuring before holder transform is applied to
            // children positions (holder at pos, identity scale).
            float measure = byHeight
                ? raw.size.y
                : Mathf.Max(raw.size.x, Mathf.Max(raw.size.y, raw.size.z));
            float scale = measure > 0.001f ? target / measure : 1f;
            inst.transform.localScale = Vector3.one * scale;
            Vector3 localCenter = holder.transform.InverseTransformPoint(raw.center);
            float localMinY = holder.transform.InverseTransformPoint(
                new Vector3(raw.center.x, raw.min.y, raw.center.z)).y;
            inst.transform.localPosition = new Vector3(
                -localCenter.x * scale, -localMinY * scale, -localCenter.z * scale);

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = ThirdPartyMaterial(
                        mats[i] != null ? mats[i].name : "", colormapPack);
                r.sharedMaterials = mats;
                r.receiveShadows = true;
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            return holder;
        }

        static Material ThirdPartyMaterial(string sourceName, string colormapPack)
        {
            if (!string.IsNullOrEmpty(colormapPack))
                return KenneyMat(colormapPack);
            switch (sourceName)
            {
                case "wood": return M("Wood");
                case "woodDark": return M("WoodDark");
                case "metal": return M("Chrome");
                case "plant": return M("Leaf");
                case "citybits_texture": return KayKitMat();
                default: return M("SoftWhite");
            }
        }

        static Material KayKitMat()
        {
            Material existing;
            if (Mats.TryGetValue("KayKitCityBits", out existing)) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = "KayKitCityBits" };
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/ThirdParty/KayKit/CityBuilderBits/citybits_texture.png");
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
            AssetDatabase.CreateAsset(m, MatDir + "/KayKitCityBits.mat");
            Mats["KayKitCityBits"] = m;
            return m;
        }

        // ------------------------------------------ restaurant dressing
        /// <summary>
        /// Food/Furniture/KayKit dressing for both hero restaurants.
        /// Called from Restaurant() with the LOD0 root; props are static
        /// and chunk-merged by the Optimize pass where eligible.
        /// </summary>
        static void AddRestaurantProps(Transform lod0, bool pizza)
        {
            const string food = "Assets/ThirdParty/Kenney/FoodKit/";
            const string furn = "Assets/ThirdParty/Kenney/FurnitureKit/";
            const string kay = "Assets/ThirdParty/KayKit/CityBuilderBits/";

            // Interior counter visible through the glass front.
            PlaceThirdParty(lod0, furn + "kitchenBar.fbx", 1.15f, true,
                new Vector3(-1.6f, 0f, 2.6f), 0f, null);
            PlaceThirdParty(lod0, furn + "kitchenBar.fbx", 1.15f, true,
                new Vector3(0.4f, 0f, 2.6f), 0f, null);
            // Counter stools (furniture chairs) + potted plants.
            for (int i = 0; i < 3; i++)
                PlaceThirdParty(lod0, furn + "chair.fbx", 0.95f, true,
                    new Vector3(-2.2f + i * 1.4f, 0f, 3.6f), 180f, null);
            PlaceThirdParty(lod0, furn + "pottedPlant.fbx", 1.15f, true,
                new Vector3(-4.6f, 0f, 4.9f), 0f, null);
            PlaceThirdParty(lod0, furn + "pottedPlant.fbx", 1.15f, true,
                new Vector3(4.6f, 0f, 4.9f), 40f, null);

            // Food on the three authored outdoor tables (z=6.9, top y~0.78).
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 3.1f;
                if (pizza)
                {
                    PlaceThirdParty(lod0, food + "pizza.fbx", 0.58f, false,
                        new Vector3(x, 0.78f, 6.9f), i * 35f, "FoodKit");
                    PlaceThirdParty(lod0, food + "soda.fbx", 0.2f, true,
                        new Vector3(x + 0.42f, 0.78f, 6.62f), 0f, "FoodKit");
                    PlaceThirdParty(lod0, food + "cup-coffee.fbx", 0.16f, true,
                        new Vector3(x - 0.42f, 0.78f, 7.18f), 0f, "FoodKit");
                }
                else
                {
                    PlaceThirdParty(lod0, food + "burger.fbx", 0.34f, false,
                        new Vector3(x - 0.18f, 0.78f, 6.9f), i * 25f, "FoodKit");
                    PlaceThirdParty(lod0, food + "fries.fbx", 0.24f, true,
                        new Vector3(x + 0.3f, 0.78f, 6.72f), 15f, "FoodKit");
                    PlaceThirdParty(lod0, food + "soda.fbx", 0.2f, true,
                        new Vector3(x + 0.05f, 0.78f, 7.22f), 0f, "FoodKit");
                }
            }

            // Delivery staging by the door: stacked pizza boxes / bags.
            if (pizza)
            {
                for (int i = 0; i < 3; i++)
                    PlaceThirdParty(lod0, food + "pizza-box.fbx", 0.62f, false,
                        new Vector3(-3.9f, i * 0.34f, 5.7f), i * 12f, "FoodKit");
                PlaceThirdParty(lod0, food + "hot-dog.fbx", 0.4f, false,
                    new Vector3(2.6f, 1.2f, 2.6f), 20f, "FoodKit");
            }
            else
            {
                for (int i = 0; i < 3; i++)
                    PlaceThirdParty(lod0, food + "bag.fbx", 0.45f, true,
                        new Vector3(-3.9f + i * 0.55f, 0f, 5.7f), i * 20f, "FoodKit");
                PlaceThirdParty(lod0, food + "burger-cheese.fbx", 0.36f, false,
                    new Vector3(2.6f, 1.2f, 2.6f), -15f, "FoodKit");
            }

            // Extra round-table seating + KayKit street props.
            PlaceThirdParty(lod0, furn + "tableRound.fbx", 0.78f, true,
                new Vector3(pizza ? -6.4f : 6.4f, 0f, 7.4f), 0f, null);
            PlaceThirdParty(lod0, furn + "chair.fbx", 0.95f, true,
                new Vector3(pizza ? -7.3f : 7.3f, 0f, 7.4f), pizza ? 90f : -90f, null);
            PlaceThirdParty(lod0, kay + "bench.obj", 0.55f, true,
                new Vector3(pizza ? 6.6f : -6.6f, 0f, 5.4f), 0f, null);
            PlaceThirdParty(lod0, kay + "bush.obj", 0.85f, true,
                new Vector3(pizza ? 7.6f : -7.6f, 0f, 4.6f), 30f, null);
            PlaceThirdParty(lod0, kay + "firehydrant.obj", 0.75f, true,
                new Vector3(pizza ? -5.9f : 5.9f, 0f, 8.6f), 0f, null);
            PlaceThirdParty(lod0, kay + "streetlight.obj", 4.4f, true,
                new Vector3(pizza ? 8.4f : -8.4f, 0f, 8.8f), pizza ? 180f : 0f, null);
            PlaceThirdParty(lod0, kay + "dumpster.obj", 1.25f, true,
                new Vector3(pizza ? -7.8f : 7.8f, 0f, 1.8f), pizza ? 90f : -90f, null);
        }

        // ------------------------------------------ pedestrians (Kenney Mini)
        static AnimatorController BuildPedestrianAnimator()
        {
            const string path = "Assets/Settings/PedestrianAnimator.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null)
                AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Walking", AnimatorControllerParameterType.Bool);

            AnimationClip idle = null, walk = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(
                         "Assets/ThirdParty/Kenney/MiniCharacters/character-male-a.fbx"))
            {
                var clip = obj as AnimationClip;
                if (clip == null) continue;
                if (clip.name == "idle") idle = clip;
                if (clip.name == "walk") walk = clip;
            }
            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle");
            idleState.motion = idle;
            var walkState = machine.AddState("Walk");
            walkState.motion = walk;
            walkState.speed = 1.15f;
            machine.defaultState = idleState;
            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.18f;
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "Walking");
            var toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.18f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Walking");
            Debug.Log("[SceneBuilder] pedestrian animator idle="
                + (idle != null) + " walk=" + (walk != null));
            return controller;
        }

        /// <summary>
        /// Strips unused Mini Character clips at import (32 clips ->
        /// idle/walk only) so the other 30 never reach the build.
        /// </summary>
        static void StripMiniCharacterClips(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return;
            var keep = new List<ModelImporterClipAnimation>();
            foreach (var clip in importer.defaultClipAnimations)
            {
                if (clip.name != "idle" && clip.name != "walk") continue;
                clip.loopTime = true;
                keep.Add(clip);
            }
            if (keep.Count == 2
                && importer.clipAnimations.Length != 2)
            {
                importer.clipAnimations = keep.ToArray();
                importer.SaveAndReimport();
                Debug.Log("[SceneBuilder] stripped clips to idle/walk: " + path);
            }
        }

        static void BuildMiniPedestrian(string prefabName, string model,
            AnimatorController controller)
        {
            const string dir = "Assets/ThirdParty/Kenney/MiniCharacters/";
            StripMiniCharacterClips(dir + model);
            var root = Empty(null, prefabName);
            var holder = PlaceThirdParty(root.transform, dir + model,
                1.68f, true, Vector3.zero, 0f, "MiniCharacters");
            if (holder == null)
            {
                // Fallback: authored pedestrian keeps the game working.
                Debug.LogWarning("[SceneBuilder] Mini pedestrian fallback: " + model);
                Object.DestroyImmediate(root);
                var ped = Person(prefabName, "Coral", "DarkGray", "SkinDark",
                    "HairBlack", false);
                var fallback = ped.AddComponent<Pedestrian>();
                fallback.body = ped.transform.Find("Body");
                var fcap = ped.AddComponent<CapsuleCollider>();
                fcap.center = new Vector3(0f, 0.95f, 0f);
                fcap.radius = 0.35f; fcap.height = 1.9f; fcap.isTrigger = true;
                SavePrefab(ped, prefabName);
                return;
            }
            // Animator on the FBX root so clip paths bind.
            var modelRoot = holder.transform.childCount > 0
                ? holder.transform.GetChild(0).gameObject : holder;
            var animator = modelRoot.GetComponent<Animator>();
            if (animator == null) animator = modelRoot.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            var p = root.AddComponent<Pedestrian>();
            p.animator = animator;
            var cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.85f, 0f);
            cap.radius = 0.32f; cap.height = 1.7f; cap.isTrigger = true;
            SavePrefab(root, prefabName);
        }

        static void BuildPedestrianPrefabs()
        {
            var controller = BuildPedestrianAnimator();
            BuildMiniPedestrian("Pedestrian", "character-male-a.fbx", controller);
            BuildMiniPedestrian("PedestrianFemale", "character-female-a.fbx", controller);
            BuildMiniPedestrian("PedestrianMaleC", "character-male-c.fbx", controller);
            BuildMiniPedestrian("PedestrianWorker", "character-worker.fbx", controller);
        }
    }
}
