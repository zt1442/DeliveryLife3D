using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeliveryLife.EditorTools
{
    /// <summary>Verification captures: env close-ups + joystick-sim recording.
    /// Edit-mode simulation, labelled as such; not device footage.</summary>
    public static class VerifyCaptureTool
    {
        static Camera _cam; static string _dir;
        static Canvas _canvas; static RenderMode _prevMode; static Camera _prevCam; static float _prevPlane;
        static List<ScreenPanel> _panels = new List<ScreenPanel>();

        public static void CaptureEnv()
        {
            try { Run(); }
            catch (Exception e) { Debug.LogError("[VerifyCapture] FAILED " + e); if (Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        public static void MeasureKenney()
        {
            string[] paths = {
                "Assets/ThirdParty/Kenney/Suburban/building-type-a.fbx",
                "Assets/ThirdParty/Kenney/Commercial/building-a.fbx",
                "Assets/ThirdParty/Kenney/Commercial/low-detail-building-a.fbx",
                "Assets/ThirdParty/Kenney/Roads/construction-cone.fbx",
                "Assets/ThirdParty/Kenney/Roads/electricity-pole.fbx",
                "Assets/ThirdParty/Kenney/Car/sedan.fbx",
                "Assets/ThirdParty/Kenney/Nature/tree_oak.fbx",
                "Assets/ThirdParty/Kenney/Nature/flower_redA.fbx",
                "Assets/Prefabs/KenneyHouseA.prefab",
                "Assets/Prefabs/ParkedSedan.prefab",
                "Assets/Prefabs/SkylineA.prefab",
            };
            var all = new List<string>(paths);
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/ThirdParty/Kenney" }))
                all.Add(AssetDatabase.GUIDToAssetPath(guid));
            foreach (var path in all)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) { Debug.Log("[Measure] MISSING " + path); continue; }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                inst.transform.position = Vector3.zero;
                bool first = true; Bounds b = new Bounds();
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                Debug.Log("[Measure] " + path + " size=" + b.size + " center=" + b.center + " min=" + b.min + " max=" + b.max + " rootScale=" + inst.transform.localScale);
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        public static void ProbeBusStop()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            Vector3 c = new Vector3(-9.2f, 0f, -58.55f);
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Vector3 p = t.position;
                if (Mathf.Abs(p.x - c.x) > 9f || Mathf.Abs(p.z - c.z) > 9f) continue;
                if (t.parent != null && t.parent.name != "EnvironmentDetail" && !t.name.Contains("BusStop")) continue;
                Debug.Log("[Probe] " + t.name + " pos=" + p + " parent=" + (t.parent != null ? t.parent.name : "-"));
            }
            // Largest renderers near the bus stop
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Vector3 p = r.bounds.center;
                if (Mathf.Abs(p.x - c.x) > 9f || Mathf.Abs(p.z - c.z) > 9f) continue;
                if (r.bounds.size.y < 1.4f) continue;
                Debug.Log("[ProbeR] " + r.gameObject.name + " size=" + r.bounds.size + " center=" + p + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
            }
        }

        static void Open()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            _dir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
            Directory.CreateDirectory(_dir);
            var rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>();
            _cam = rig != null ? rig.GetComponent<Camera>() : Camera.main;
            var courier = UnityEngine.Object.FindFirstObjectByType<CourierAnimator>();
            if (courier != null) courier.ApplyRidePosePreview();
            _canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (_canvas != null)
            {
                _prevMode = _canvas.renderMode; _prevCam = _canvas.worldCamera; _prevPlane = _canvas.planeDistance;
                _canvas.renderMode = RenderMode.ScreenSpaceCamera; _canvas.worldCamera = _cam; _canvas.planeDistance = 5f;
                var ui = UnityEngine.Object.FindFirstObjectByType<UIManager>();
                if (ui != null && ui.screens != null) _panels.AddRange(ui.screens);
            }
        }
        static void Restore()
        {
            if (_canvas != null) { _canvas.renderMode = _prevMode; _canvas.worldCamera = _prevCam; _canvas.planeDistance = _prevPlane; }
        }
        static void ShowOnly(ScreenId? id)
        {
            foreach (var p in _panels)
            {
                if (p == null) continue;
                bool show = id.HasValue && p.id == id.Value;
                p.gameObject.SetActive(show);
                var g = p.group != null ? p.group : p.GetComponent<CanvasGroup>();
                if (g != null) g.alpha = show ? 1f : 0f;
                if (show) { try { p.Refresh(); } catch { } }
            }
            Canvas.ForceUpdateCanvases();
        }
        static Texture2D Render(Vector3 pos, Vector3 look, float fov, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevT = _cam.targetTexture; var prevP = _cam.transform.position;
            var prevR = _cam.transform.rotation; float prevF = _cam.fieldOfView;
            try
            {
                _cam.transform.position = pos; _cam.transform.LookAt(look); _cam.fieldOfView = fov;
                Canvas.ForceUpdateCanvases();
                // minimap RT fill
                foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (c != _cam && c.targetTexture != null) c.Render();
                _cam.targetTexture = rt; _cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                return tex;
            }
            finally
            {
                _cam.targetTexture = prevT; _cam.transform.position = prevP;
                _cam.transform.rotation = prevR; _cam.fieldOfView = prevF;
                RenderTexture.active = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            }
        }
        static void Shot(string name, Vector3 pos, Vector3 look, float fov = 50f)
        {
            var tex = Render(pos, look, fov, 900, 506);
            File.WriteAllBytes(Path.Combine(_dir, name), tex.EncodeToJPG(88));
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[VerifyCapture] " + name + " cam=" + pos + " look=" + look);
        }
        static Transform FindNamed(string contains, Vector3 near)
        {
            Transform best = null; float bestD = float.MaxValue;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!t.name.Contains(contains)) continue;
                float d = Vector3.Distance(t.position, near);
                if (d < bestD) { bestD = d; best = t; }
            }
            if (best != null) Debug.Log("[VerifyCapture] find " + contains + " -> " + best.name + " at " + best.position);
            return best;
        }
        static void FrameNamed(string file, string contains, Vector3 near, Vector3 camOffset, Vector3 lookOffset, float fov = 50f)
        {
            var t = FindNamed(contains, near);
            if (t == null) { Debug.LogWarning("[VerifyCapture] NOT FOUND " + contains); return; }
            Shot(file, t.position + camOffset, t.position + lookOffset, fov);
        }

        static void Run()
        {
            Open();
            var player = GameObject.FindWithTag("Player");
            Vector3 pp = player.transform.position;
            try
            {
                ShowOnly(ScreenId.MainMenu);
                Shot("env_menu.jpg", pp + new Vector3(5.1f, 3.4f, -7.4f), pp + Vector3.up * 1.1f, 46f);
                ShowOnly(ScreenId.Hud);
                Shot("env_hud.jpg", pp + new Vector3(0f, 6.4f, -8.6f), pp + Vector3.up * 1.15f + Vector3.forward * 3f, 52f);
                ShowOnly(null);
                // character / bicycle
                Shot("env_character_bicycle.jpg", pp + new Vector3(3.2f, 1.7f, 3.4f), pp + Vector3.up * 1.0f, 42f);
                // street props along spawn avenue looking north
                Shot("env_street_props.jpg", new Vector3(22f, 4.5f, -52f), new Vector3(22f, 1.2f, -28f), 52f);
                Shot("env_street_props2.jpg", new Vector3(14f, 3.5f, -22f), new Vector3(30f, 1.5f, -22f), 52f);
                // named props
                FrameNamed("env_bus_stop.jpg", "BusStop", pp, new Vector3(6f, 3.2f, -7f), new Vector3(0f, 1.2f, 0f));
                FrameNamed("env_market_stall.jpg", "MarketStall", new Vector3(0f,0f,33f), new Vector3(6f, 3.4f, -6f), new Vector3(0f, 1.2f, 0f));
                FrameNamed("env_kenney_house.jpg", "KenneyHouse", pp, new Vector3(10f, 5f, 10f), new Vector3(0f, 2f, 0f));
                FrameNamed("env_kenney_block.jpg", "KenneyBlock", new Vector3(0f,0f,0f), new Vector3(14f, 7f, 14f), new Vector3(0f, 3f, 0f));
                FrameNamed("env_parked_cars.jpg", "Parked", pp, new Vector3(7f, 3.5f, 7f), new Vector3(0f, 0.8f, 0f));
                // park: fountain ~(0,44), gazebo (-8.5,52.5)
                Shot("env_park.jpg", new Vector3(10f, 6f, 30f), new Vector3(-4f, 1.5f, 48f), 52f);
                Shot("env_park_gazebo.jpg", new Vector3(-1f, 3.5f, 42f), new Vector3(-8f, 1.8f, 48.5f), 48f);
                // skyline / clouds: high looking north-east, and low angle sky
                Shot("env_skyline_clouds.jpg", new Vector3(0f, 18f, -40f), new Vector3(30f, 14f, 90f), 55f);
                Shot("env_skyline.jpg", new Vector3(-50f, 35f, -60f), new Vector3(20f, 4f, 30f), 55f);
                // credits screen proof
                ShowOnly(ScreenId.Credits);
                Shot("env_credits.jpg", pp + new Vector3(5.1f, 3.4f, -7.4f), pp + Vector3.up * 1.1f, 46f);
                ShowOnly(null);

                JoystickRecording(player);
            }
            finally { Restore(); }
            Debug.Log("[VerifyCapture] DONE");
        }

        static void JoystickRecording(GameObject player)
        {
            string recDir = Path.Combine(_dir, "recording_joystick_simulation");
            Directory.CreateDirectory(recDir);
            foreach (var old in Directory.GetFiles(recDir, "frame_*.jpg")) File.Delete(old);
            var vehicle = player.GetComponent<VehicleController>();
            var reader = player.GetComponent<InputReader>();
            var stick = UnityEngine.Object.FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
            if (vehicle == null || reader == null || stick == null)
                throw new Exception("joystick recording refs missing vehicle=" + (vehicle!=null) + " reader=" + (reader!=null) + " stick=" + (stick!=null));
            stick.input = reader; stick.controlsSteer = true; stick.controlsThrottle = true;
            reader.inputEnabled = true;
            // Edit mode never ran Awake/Start, so apply the bicycle config
            // explicitly (otherwise EffectiveMaxSpeed=0, travelled=0).
            vehicle.SetVehicle(VehicleType.Bicycle);
            var fixedUpdate = typeof(VehicleController).GetMethod("FixedUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
            Vector3 start = player.transform.position; Quaternion startRot = player.transform.rotation;
            // start centred on avenue x=22 heading north (+Z)
            Vector3 pos = new Vector3(22f, start.y, -50f); float yaw = 0f;
            player.transform.position = pos; player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            const int fps = 12; const float duration = 10f;
            int frames = (int)(fps * duration);
            float dt = 1f / fps;
            ShowOnly(ScreenId.Hud);
            float travelled = 0f;
            try
            {
                for (int f = 0; f < frames; f++)
                {
                    float t = f * dt;
                    Vector2 v;
                    if (t < 3f) v = new Vector2(0f, 1f);            // push up: pedal
                    else if (t < 5f) v = new Vector2(0.22f, 1f);    // up-right steer (gentle: stay on avenue, sim has no collision)
                    else if (t < 7f) v = new Vector2(-0.22f, 1f);   // up-left steer back
                    else if (t < 8.5f) v = new Vector2(0f, 1f);
                    else v = new Vector2(0f, -1f);                  // pull down: brake/reverse
                    stick.ApplyVector(v);
                    // substep physics at 50Hz
                    int sub = 4; float sdt = dt / sub;
                    for (int s = 0; s < sub; s++)
                    {
                        reader.StepInput(sdt, 0f, 0f, false);
                        fixedUpdate.Invoke(vehicle, null);
                        yaw += vehicle.YawRateDegPerSec * sdt;
                        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                        Vector3 delta = fwd * vehicle.ForwardSpeedMs * sdt;
                        pos += delta; travelled += delta.magnitude;
                    }
                    player.transform.position = pos;
                    player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    Vector3 back = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 6.4f, -8.6f);
                    Vector3 fwd2 = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    var tex = Render(pos + back, pos + Vector3.up * 1.15f + fwd2 * 3f, 52f, 896, 504);
                    File.WriteAllBytes(Path.Combine(recDir, "frame_" + f.ToString("0000") + ".jpg"), tex.EncodeToJPG(85));
                    UnityEngine.Object.DestroyImmediate(tex);
                }
            }
            finally
            {
                stick.ApplyVector(Vector2.zero);
                player.transform.position = start; player.transform.rotation = startRot;
                ShowOnly(null);
            }
            File.WriteAllText(Path.Combine(recDir, "RECORDING_README.md"),
                "# Joystick gameplay recording (SIMULATION)\n\n" +
                "Edit-mode simulation, NOT device/PlayMode footage. The real input path is driven: " +
                "VirtualJoystick.ApplyVector -> InputReader.StepInput -> VehicleController.FixedUpdate; " +
                "the player transform is integrated from ForwardSpeedMs/YawRateDegPerSec.\n\n" +
                "- Sequence: 0-3s stick up (pedal), 3-5s up-right, 5-7s up-left, 7-8.5s up, 8.5-10s stick down (brake/reverse)\n" +
                "- Frames: " + frames + " JPGs at " + fps + " fps, 896x504, HUD shown\n" +
                "- Travelled (sim): " + travelled.ToString("0.0") + " m, final yaw " + yaw.ToString("0") + " deg\n" +
                "- Assemble: ffmpeg -y -framerate 12 -i frame_%04d.jpg -c:v libx264 -pix_fmt yuv420p -r 30 gameplay_joystick_simulation.mp4\n");
            Debug.Log("[VerifyCapture] joystick recording frames=" + frames + " travelled=" + travelled.ToString("0.0") + "m finalYaw=" + yaw.ToString("0") + " endPos=" + pos);
        }
    }
}
