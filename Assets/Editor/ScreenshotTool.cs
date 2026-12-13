using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// Screenshot + gameplay-recording capture (edit mode; PlayMode
    /// recorder also provided). INTEGRATION ENTRY POINTS (exact):
    ///
    ///   -executeMethod DeliveryLife.EditorTools.ScreenshotTool.Capture
    ///       Feature set -> Screenshots/*.jpg (menu, hud, character
    ///       close-up, bicycle, restaurant, customer, traffic, GPS route,
    ///       pickup, handover, success, failure, garage, settings, plus
    ///       legacy city_overview/gameplay/intersection at new framing).
    ///   -executeMethod DeliveryLife.EditorTools.ScreenshotTool.CaptureAllScreens
    ///       All 34 screens -> Screenshots/screens/screen_*.jpg and
    ///       Screenshots/contact_sheet_34.jpg.
    ///   -executeMethod DeliveryLife.EditorTools.ScreenshotTool.CaptureRecordingFrames
    ///       Scripted delivery-drive frame sequence (12 fps JPGs) ->
    ///       Screenshots/recording/frame_%04d.jpg + assemble_recording.sh
    ///       (+ .bat) + RECORDING_README.md with the ffmpeg command.
    ///   Menu "Delivery Life/Record Gameplay (Play Mode)": enters Play
    ///       mode, auto-drives along the GPS route to the restaurant,
    ///       ScreenCapture frames incl. HUD, then exits Play mode.
    ///
    /// Edit-mode notes (honest limits): the overlay canvas is temporarily
    /// switched to ScreenSpaceCamera so UI renders into the capture, then
    /// restored; panel Refresh() is called best-effort (runtime-populated
    /// list rows may be empty); the edit-mode recording moves the player
    /// along the route polyline (no physics/animation simulation) — use
    /// the PlayMode recorder for true gameplay footage. Headless/batch
    /// rendering requires a graphics device; if RenderTexture creation
    /// fails the tool throws and exits 1 in batchmode.
    /// </summary>
    public static class ScreenshotTool
    {
        private const int ShotWidth = 1280;
        private const int ShotHeight = 720;

        // ---------------------------------------------------------- feature set
        [MenuItem("Delivery Life/Capture Screenshots")]
        public static void Capture()
        {
            RunGuarded(CaptureFeatureSet);
        }

        [MenuItem("Delivery Life/Capture All 34 Screens")]
        public static void CaptureAllScreens()
        {
            RunGuarded(CaptureScreens);
        }

        [MenuItem("Delivery Life/Capture Recording Frames")]
        public static void CaptureRecordingFrames()
        {
            RunGuarded(CaptureRecording);
        }

        private static void RunGuarded(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogError("[ScreenshotTool] FAILED: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        private class SceneRefs
        {
            public Camera Cam;
            public CameraRig Rig;
            public GameObject Player;
            public GpsGuide Gps;
            public UIManager Ui;
            public DeliveryPoint Restaurant;
            public DeliveryPoint BurgerRestaurant;
            public DeliveryPoint Customer;
            public string Dir;
        }

        private static SceneRefs OpenScene()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            var refs = new SceneRefs();
            refs.Dir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
            Directory.CreateDirectory(refs.Dir);
            refs.Rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>();
            refs.Cam = refs.Rig != null ? refs.Rig.GetComponent<Camera>() : Camera.main;
            if (refs.Cam == null) throw new Exception("No main camera in scene");
            refs.Player = GameObject.FindWithTag("Player");
            refs.Gps = UnityEngine.Object.FindFirstObjectByType<GpsGuide>();
            refs.Ui = UnityEngine.Object.FindFirstObjectByType<UIManager>();
            foreach (var point in UnityEngine.Object.FindObjectsByType<DeliveryPoint>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                // Prefer the hero slice points the cameras below are framed
                // for (Pizza Palace facade faces +Z onto the z=-22 avenue;
                // Maria's house faces +X onto the x=22 avenue); find order
                // is unspecified, so match by name with first-found fallback.
                if (point.isRestaurant &&
                    (refs.Restaurant == null || point.pointName == "Pizza Palace"))
                    refs.Restaurant = point;
                if (point.isRestaurant && point.pointName != "Pizza Palace"
                    && refs.BurgerRestaurant == null)
                    refs.BurgerRestaurant = point;
                if (!point.isRestaurant &&
                    (refs.Customer == null || point.pointName == "Maria"))
                    refs.Customer = point;
            }
            // Edit mode never runs CourierAnimator.Update, so apply the
            // static ride pose (hands on grips) once for all captures.
            var courier = UnityEngine.Object.FindFirstObjectByType<CourierAnimator>();
            if (courier != null) courier.ApplyRidePosePreview();
            return refs;
        }

        private static void CaptureFeatureSet()
        {
            SceneRefs r = OpenScene();
            Vector3 playerPos = r.Player != null ? r.Player.transform.position : Vector3.zero;
            float playerYaw = r.Player != null ? r.Player.transform.eulerAngles.y : 0f;
            Vector3 forward = r.Player != null ? r.Player.transform.forward : Vector3.forward;
            Vector3 right = r.Player != null ? r.Player.transform.right : Vector3.right;
            Vector3 gameplayCam = r.Rig != null
                ? r.Rig.ComputeDesiredPosition(playerPos, playerYaw)
                : playerPos + new Vector3(0f, 6.4f, -8.6f);
            Vector3 gameplayLook = playerPos + Vector3.up * 1.15f + forward * 3f;

            var canvas = new CanvasCapture(r.Cam);
            Vector3 savedPlayerPos = playerPos;
            Quaternion savedPlayerRot = r.Player != null
                ? r.Player.transform.rotation : Quaternion.identity;
            try
            {
                // Legacy names, new polished framing.
                canvas.ShowOnly(null);
                Shot(r, "city_overview.jpg", new Vector3(-34f, 40f, -56f),
                    new Vector3(12f, 0f, 12f), 55f);
                Shot(r, "gameplay.jpg", gameplayCam, gameplayLook, 60f);
                Shot(r, "intersection.jpg", new Vector3(42f, 18f, -44f),
                    new Vector3(22f, 1f, -22f), 52f);
                Shot(r, "traffic.jpg", new Vector3(36f, 10f, -38f),
                    new Vector3(22f, 1f, -22f), 50f);

                // Character / vehicle close-ups.
                Shot(r, "character_closeup.jpg",
                    playerPos + forward * 3.4f + right * 1.7f + Vector3.up * 1.8f,
                    playerPos + Vector3.up * 1.1f, 42f);
                Shot(r, "bicycle.jpg",
                    playerPos + right * 4.6f + Vector3.up * 1.5f,
                    playerPos + Vector3.up * 0.8f, 45f);

                // Menu showcase orbit + main menu UI.
                canvas.ShowOnly(Panel(r, ScreenId.MainMenu));
                Vector3 menuCam = playerPos + new Vector3(
                    Mathf.Sin(0.6f) * 9f, 3.4f, -Mathf.Cos(0.6f) * 9f);
                Shot(r, "menu.jpg", menuCam, playerPos + Vector3.up * 1.1f, 46f);

                // HUD over gameplay framing.
                canvas.ShowOnly(Panel(r, ScreenId.Hud));
                Shot(r, "hud.jpg", gameplayCam, gameplayLook, 60f);

                // Restaurant / customer / pickup / handover. Cameras sit in
                // the street in front of each facade (the old offsets put
                // the restaurant camera inside the neighbouring house and
                // the pickup camera behind the rooftops):
                //  Pizza Palace: building centre (-7,-37), facade z=-33
                //    facing +Z, sign y=5.05, awning z=-32.05, point
                //    (-7,-28.5) on the sidewalk, avenue z=-22.
                //  Maria: house centre (7,-37), facade/porch facing +X
                //    (porch x=10.3..12.4, fence x=13.9), point (15.5,-44)
                //    on the sidewalk, avenue x=22.
                if (r.Restaurant != null)
                {
                    Vector3 p = r.Restaurant.InteractPosition;
                    canvas.ShowOnly(null);
                    // In the avenue, elevated 5m, looking at sign/awning.
                    Shot(r, "restaurant.jpg", p + new Vector3(7.5f, 4.8f, 7.5f),
                        p + new Vector3(0f, 2.6f, -4.3f), 50f);
                    // Courier on the sidewalk facing the entrance (-Z).
                    TeleportPlayer(r, p + new Vector3(0f, 0f, -1.5f), 180f);
                    ShowGpsTarget(r, p);
                    canvas.ShowOnly(Panel(r, ScreenId.Pickup));
                    Shot(r, "pickup.jpg", p + new Vector3(6f, 4.2f, 8f),
                        p + new Vector3(-1f, 1.4f, -2f), 50f);
                }
                if (r.Customer != null)
                {
                    Vector3 p = r.Customer.InteractPosition;
                    TeleportPlayer(r, savedPlayerPos, playerYaw);
                    canvas.ShowOnly(null);
                    // In the avenue east of the house, looking at the porch.
                    Shot(r, "customer.jpg", p + new Vector3(8.5f, 4.6f, 6.5f),
                        p + new Vector3(-4.7f, 2.2f, 7f), 50f);
                    TeleportPlayer(r, p + new Vector3(2.5f, 0f, 0f), -90f);
                    ShowGpsTarget(r, p);
                    canvas.ShowOnly(Panel(r, ScreenId.Handover));
                    // Street SE of the point; courier + house facade in frame.
                    Shot(r, "handover.jpg", p + new Vector3(7.5f, 4.6f, -7.5f),
                        p + new Vector3(-2f, 1.6f, 3f), 50f);
                }
                TeleportPlayer(r, savedPlayerPos, playerYaw);

                // GPS road route from player to restaurant.
                if (r.Gps != null && r.Restaurant != null)
                {
                    r.Gps.EnsureGraph();
                    bool road = r.Gps.ComputeRoute(playerPos,
                        r.Restaurant.InteractPosition, false);
                    ShowGpsTarget(r, r.Restaurant.InteractPosition);
                    if (r.Gps.arrow != null)
                    {
                        r.Gps.arrow.gameObject.SetActive(true);
                        r.Gps.arrow.position = playerPos + Vector3.up * 3.2f;
                    }
                    canvas.ShowOnly(Panel(r, ScreenId.Hud));
                    Vector3 routeCam = playerPos + new Vector3(0f, 13f, -15f);
                    Vector3 routeLook = playerPos + forward * 10f;
                    Shot(r, "gps_route.jpg", routeCam, routeLook, 55f);
                    Debug.Log("[ScreenshotTool] GPS route road=" + road
                        + " length=" + r.Gps.RouteLengthMeters.ToString("0")
                        + "m points=" + r.Gps.RoutePoints.Count);
                    HideGps(r);
                }

                // Burger restaurant + neighbourhood wide (v1.1).
                if (r.BurgerRestaurant != null)
                {
                    Vector3 p = r.BurgerRestaurant.InteractPosition;
                    canvas.ShowOnly(null);
                    Shot(r, "restaurant_burger.jpg",
                        p + new Vector3(7.5f, 4.8f, 7.5f),
                        p + new Vector3(0f, 2.6f, -4.3f), 50f);
                    Debug.Log("[ScreenshotTool] burger point " + p
                        + " name=" + r.BurgerRestaurant.pointName);
                }
                canvas.ShowOnly(null);
                Shot(r, "neighborhood_wide.jpg", new Vector3(-52f, 34f, -72f),
                    new Vector3(10f, 0f, 6f), 55f);

                // Result / garage / settings screens over city backdrop.
                canvas.ShowOnly(Panel(r, ScreenId.Success));
                Shot(r, "success.jpg", gameplayCam, gameplayLook, 52f);
                canvas.ShowOnly(Panel(r, ScreenId.Failure));
                Shot(r, "failure.jpg", gameplayCam, gameplayLook, 52f);
                canvas.ShowOnly(Panel(r, ScreenId.Garage));
                Vector3 garageCam = playerPos + new Vector3(
                    Mathf.Sin(-0.7f) * 6.5f, 2.3f, -Mathf.Cos(-0.7f) * 6.5f);
                Shot(r, "garage.jpg", garageCam, playerPos + Vector3.up * 1.1f, 46f);
                canvas.ShowOnly(Panel(r, ScreenId.Settings));
                Shot(r, "settings.jpg", menuCam, playerPos + Vector3.up * 1.1f, 46f);
            }
            finally
            {
                TeleportPlayer(r, savedPlayerPos, savedPlayerRot.eulerAngles.y);
                HideGps(r);
                canvas.Restore();
            }
            Debug.Log("[ScreenshotTool] Feature set captured to " + r.Dir);
        }

        private static ScreenPanel Panel(SceneRefs r, ScreenId id)
        {
            if (r.Ui == null || r.Ui.screens == null) return null;
            foreach (var screen in r.Ui.screens)
                if (screen != null && screen.id == id) return screen;
            return null;
        }

        private static void TeleportPlayer(SceneRefs r, Vector3 pos, float yaw)
        {
            if (r.Player == null) return;
            r.Player.transform.position = new Vector3(pos.x, r.Player.transform.position.y, pos.z);
            r.Player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static void ShowGpsTarget(SceneRefs r, Vector3 target)
        {
            if (r.Gps == null) return;
            if (r.Gps.destinationMarker != null)
            {
                r.Gps.destinationMarker.SetActive(true);
                r.Gps.destinationMarker.transform.position =
                    new Vector3(target.x, 0f, target.z);
            }
            if (r.Gps.routeLine != null) r.Gps.routeLine.gameObject.SetActive(true);
        }

        private static void HideGps(SceneRefs r)
        {
            if (r.Gps == null) return;
            r.Gps.ClearRoute();
            if (r.Gps.arrow != null) r.Gps.arrow.gameObject.SetActive(false);
            if (r.Gps.routeLine != null) r.Gps.routeLine.gameObject.SetActive(false);
            if (r.Gps.destinationMarker != null) r.Gps.destinationMarker.SetActive(false);
        }

        // ---------------------------------------------------------- 34 screens
        private static void CaptureScreens()
        {
            SceneRefs r = OpenScene();
            if (r.Ui == null || r.Ui.screens == null)
                throw new Exception("UIManager/screens missing");
            string screensDir = Path.Combine(r.Dir, "screens");
            Directory.CreateDirectory(screensDir);
            Vector3 playerPos = r.Player != null ? r.Player.transform.position : Vector3.zero;
            Vector3 camPos = playerPos + new Vector3(
                Mathf.Sin(0.6f) * 9f, 3.4f, -Mathf.Cos(0.6f) * 9f);
            Vector3 look = playerPos + Vector3.up * 1.1f;

            const int thumbW = 480, thumbH = 270, cols = 6;
            int rows = Mathf.CeilToInt(r.Ui.screens.Count / (float)cols);
            var sheet = new Texture2D(cols * thumbW, rows * thumbH, TextureFormat.RGB24, false);
            var canvas = new CanvasCapture(r.Cam);
            try
            {
                int index = 0;
                foreach (ScreenId id in Enum.GetValues(typeof(ScreenId)))
                {
                    ScreenPanel panel = Panel(r, id);
                    canvas.ShowOnly(panel);
                    if (panel != null)
                    {
                        try { panel.Refresh(); }
                        catch (Exception e)
                        {
                            Debug.LogWarning("[ScreenshotTool] Refresh " + id + ": " + e.Message);
                        }
                    }
                    Texture2D tex = RenderToTexture(r.Cam, camPos, look, 46f, 960, 540);
                    string name = "screen_" + ((int)id + 1).ToString("00") + "_" + id + ".jpg";
                    File.WriteAllBytes(Path.Combine(screensDir, name), tex.EncodeToJPG(88));
                    // Downscale into the contact sheet (nearest, top row first).
                    int col = index % cols;
                    int row = index / cols;
                    for (int y = 0; y < thumbH; y++)
                    {
                        int srcY = y * tex.height / thumbH;
                        int dstY = sheet.height - (row + 1) * thumbH + y;
                        for (int x = 0; x < thumbW; x++)
                        {
                            int srcX = x * tex.width / thumbW;
                            sheet.SetPixel(col * thumbW + x, dstY, tex.GetPixel(srcX, srcY));
                        }
                    }
                    UnityEngine.Object.DestroyImmediate(tex);
                    index++;
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(r.Dir, "contact_sheet_34.jpg"),
                    sheet.EncodeToJPG(88));
                Debug.Log("[ScreenshotTool] " + index + " screens + contact sheet to " + r.Dir);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sheet);
                canvas.Restore();
            }
        }

        // ---------------------------------------------------------- recording
        private static void CaptureRecording()
        {
            SceneRefs r = OpenScene();
            if (r.Gps == null || r.Restaurant == null || r.Player == null)
                throw new Exception("Recording needs GpsGuide, restaurant and player");
            string recDir = Path.Combine(r.Dir, "recording");
            Directory.CreateDirectory(recDir);
            foreach (string old in Directory.GetFiles(recDir, "frame_*.jpg"))
                File.Delete(old);

            Vector3 start = r.Player.transform.position;
            Quaternion savedRot = r.Player.transform.rotation;
            r.Gps.EnsureGraph();
            bool road = r.Gps.ComputeRoute(start, r.Restaurant.InteractPosition, false);
            var points = new List<Vector3>(r.Gps.RoutePoints);
            if (points.Count < 2) throw new Exception("No GPS route for recording");
            ShowGpsTarget(r, r.Restaurant.InteractPosition);

            float length = r.Gps.RouteLengthMeters;
            const int fps = 12;
            float duration = Mathf.Clamp(length / 6f, 6f, 14f);
            int frames = Mathf.RoundToInt(duration * fps);
            var canvas = new CanvasCapture(r.Cam);
            try
            {
                canvas.ShowOnly(Panel(r, ScreenId.Hud));
                for (int frame = 0; frame < frames; frame++)
                {
                    float t = frames > 1 ? frame / (float)(frames - 1) : 0f;
                    Vector3 pos, dir;
                    SamplePolyline(points, t * length, out pos, out dir);
                    pos.y = start.y;
                    r.Player.transform.position = pos;
                    if (dir.sqrMagnitude > 0.001f)
                        r.Player.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    if (r.Gps.arrow != null)
                    {
                        r.Gps.arrow.gameObject.SetActive(true);
                        r.Gps.arrow.position = pos + Vector3.up * 3.2f;
                        if (dir.sqrMagnitude > 0.001f)
                            r.Gps.arrow.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    }
                    float yaw = r.Player.transform.eulerAngles.y;
                    Vector3 camPos = r.Rig != null
                        ? r.Rig.ComputeDesiredPosition(pos, yaw)
                        : pos + new Vector3(0f, 6.4f, -8.6f);
                    Vector3 look = pos + Vector3.up * 1.15f + dir * 3f;
                    Texture2D tex = RenderToTexture(r.Cam, camPos, look, 52f, 960, 540);
                    File.WriteAllBytes(Path.Combine(recDir,
                        "frame_" + frame.ToString("0000") + ".jpg"), tex.EncodeToJPG(85));
                    UnityEngine.Object.DestroyImmediate(tex);
                }
            }
            finally
            {
                r.Player.transform.position = start;
                r.Player.transform.rotation = savedRot;
                HideGps(r);
                canvas.Restore();
            }

            WriteFfmpegScripts(recDir, fps, frames, road, length,
                "Edit-mode scripted drive: player pose follows the GPS route "
                + "polyline; physics/courier animation are not simulated. "
                + "For true gameplay footage use the PlayMode recorder.");
            Debug.Log("[ScreenshotTool] Recording " + frames + " frames @ " + fps
                + "fps (road=" + road + ", " + length.ToString("0") + "m) to " + recDir);
        }

        private static void SamplePolyline(List<Vector3> points, float distance,
            out Vector3 pos, out Vector3 dir)
        {
            float remaining = distance;
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 a = points[i - 1];
                Vector3 b = points[i];
                float seg = Vector3.Distance(
                    new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z));
                if (remaining <= seg || i == points.Count - 1)
                {
                    float t = seg > 0.001f ? Mathf.Clamp01(remaining / seg) : 0f;
                    pos = Vector3.Lerp(a, b, t);
                    dir = b - a; dir.y = 0f;
                    if (dir.sqrMagnitude > 0.001f) dir.Normalize();
                    return;
                }
                remaining -= seg;
            }
            pos = points[points.Count - 1];
            dir = Vector3.forward;
        }

        private static void WriteFfmpegScripts(string recDir, int fps, int frames,
            bool roadRoute, float lengthMeters, string note)
        {
            string sh = "#!/bin/sh\n"
                + "# Assemble Delivery Life 3D gameplay recording (requires ffmpeg)\n"
                + "set -e\ncd \"$(dirname \"$0\")\"\n"
                + "ffmpeg -y -framerate " + fps + " -i frame_%04d.jpg "
                + "-c:v libx264 -pix_fmt yuv420p -r 30 gameplay_recording.mp4\n"
                + "echo \"Wrote gameplay_recording.mp4\"\n";
            File.WriteAllText(Path.Combine(recDir, "assemble_recording.sh"), sh);
            string bat = "@echo off\r\n"
                + "rem Assemble Delivery Life 3D gameplay recording (requires ffmpeg)\r\n"
                + "cd /d %~dp0\r\n"
                + "ffmpeg -y -framerate " + fps + " -i frame_%%04d.jpg "
                + "-c:v libx264 -pix_fmt yuv420p -r 30 gameplay_recording.mp4\r\n";
            File.WriteAllText(Path.Combine(recDir, "assemble_recording.bat"), bat);
            var readme = new StringBuilder();
            readme.AppendLine("# Gameplay recording");
            readme.AppendLine();
            readme.AppendLine("- Frames: " + frames + " JPGs at " + fps + " fps (960x540)");
            readme.AppendLine("- Route: " + (roadRoute ? "road (A* lane graph)" : "straight fallback")
                + ", " + lengthMeters.ToString("0") + " m, player -> restaurant");
            readme.AppendLine("- Assemble: `sh assemble_recording.sh` (or the .bat on Windows)");
            readme.AppendLine("- Equivalent ffmpeg command:");
            readme.AppendLine("  ffmpeg -y -framerate " + fps + " -i frame_%04d.jpg "
                + "-c:v libx264 -pix_fmt yuv420p -r 30 gameplay_recording.mp4");
            readme.AppendLine("- Note: " + note);
            File.WriteAllText(Path.Combine(recDir, "RECORDING_README.md"), readme.ToString());
        }

        // ------------------------------------------------- PlayMode recording
        private static bool _recordingPlay;
        private static string _playRecDir;
        private static int _playFrame;
        private static double _playNextCapture;
        private static double _playDeadline;
        private static VehicleController _playVehicle;
        private static GpsGuide _playGps;
        private static Vector3 _playTarget;

        [MenuItem("Delivery Life/Record Gameplay (Play Mode)")]
        public static void RecordGameplayPlayMode()
        {
            if (_recordingPlay) { StopPlayRecording(); return; }
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            _playRecDir = Path.Combine(Directory.GetCurrentDirectory(),
                "Screenshots", "recording_playmode");
            Directory.CreateDirectory(_playRecDir);
            foreach (string old in Directory.GetFiles(_playRecDir, "frame_*.jpg"))
                File.Delete(old);
            _playFrame = 0;
            _recordingPlay = true;
            EditorApplication.update += PlayRecordingTick;
            EditorApplication.isPlaying = true;
            Debug.Log("[ScreenshotTool] PlayMode recording started; auto-drive "
                + "to restaurant, frames -> " + _playRecDir);
        }

        private static void PlayRecordingTick()
        {
            if (!_recordingPlay) return;
            if (!EditorApplication.isPlaying) return;
            if (_playVehicle == null)
            {
                _playVehicle = UnityEngine.Object.FindFirstObjectByType<VehicleController>();
                _playGps = UnityEngine.Object.FindFirstObjectByType<GpsGuide>();
                DeliveryPoint restaurant = null;
                foreach (var point in UnityEngine.Object.FindObjectsByType<DeliveryPoint>(
                             FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (point.isRestaurant) { restaurant = point; break; }
                if (_playVehicle == null || restaurant == null)
                {
                    Debug.LogError("[ScreenshotTool] PlayMode recording: vehicle/restaurant missing");
                    StopPlayRecording();
                    return;
                }
                _playTarget = restaurant.InteractPosition;
                _playDeadline = EditorApplication.timeSinceStartup + 60.0;
                _playNextCapture = 0.0;
                if (_playGps != null)
                {
                    _playGps.EnsureGraph();
                    _playGps.ComputeRoute(_playVehicle.transform.position, _playTarget, false);
                }
            }

            // Auto-drive toward the next GPS waypoint.
            Vector3 pos = _playVehicle.transform.position;
            Vector3 aim = _playGps != null && _playGps.HasNextWaypoint
                ? _playGps.NextWaypoint : _playTarget;
            // Recompute occasionally so NextWaypoint tracks progress.
            if (_playFrame % 24 == 0 && _playGps != null)
                _playGps.ComputeRoute(pos, _playTarget, false);
            Vector3 toAim = aim - pos; toAim.y = 0f;
            float desiredYaw = Mathf.Atan2(toAim.x, toAim.z) * Mathf.Rad2Deg;
            float yawError = Mathf.DeltaAngle(_playVehicle.transform.eulerAngles.y, desiredYaw);
            float distance = Vector3.Distance(
                new Vector3(pos.x, 0f, pos.z), new Vector3(_playTarget.x, 0f, _playTarget.z));
            _playVehicle.SetInputs(distance < 3f ? 0f : 0.85f,
                Mathf.Clamp(yawError / 45f, -1f, 1f), distance < 3f);

            double now = EditorApplication.timeSinceStartup;
            if (now >= _playNextCapture)
            {
                _playNextCapture = now + 1.0 / 12.0;
                string path = Path.Combine(_playRecDir,
                    "frame_" + _playFrame.ToString("0000") + ".jpg");
                ScreenCapture.CaptureScreenshot(path, 1);
                _playFrame++;
            }
            if (distance < 3f || now > _playDeadline)
            {
                Debug.Log("[ScreenshotTool] PlayMode recording done: " + _playFrame
                    + " frames, final distance " + distance.ToString("0.0") + "m");
                WriteFfmpegScripts(_playRecDir, 12, _playFrame, true, 0f,
                    "PlayMode auto-drive capture (ScreenCapture, includes HUD). "
                    + "Frame size = Game view size at capture time.");
                StopPlayRecording();
            }
        }

        private static void StopPlayRecording()
        {
            EditorApplication.update -= PlayRecordingTick;
            _recordingPlay = false;
            _playVehicle = null;
            _playGps = null;
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        }

        // ------------------------------------------------------------ helpers
        private static void Shot(SceneRefs r, string fileName, Vector3 pos,
            Vector3 lookAt, float fov)
        {
            Texture2D tex = RenderToTexture(r.Cam, pos, lookAt, fov, ShotWidth, ShotHeight);
            string path = Path.Combine(r.Dir, fileName);
            File.WriteAllBytes(path, tex.EncodeToJPG(88));
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[ScreenshotTool] " + path);
        }

        private static Camera _minimapCam;
        private static GpsGuide _gpsCache;

        // The HUD/menu minimap RawImage samples MinimapRT, which only the
        // minimap camera (child of player, targetTexture=MinimapRT) fills;
        // in edit mode nothing renders it, so it captured black. Render it
        // explicitly before every capture, after making sure any computed
        // GPS ribbon/marker is active so the route shows on the minimap
        // and in the main view.
        private static void PrepareCapture(Camera mainCam)
        {
            if (_gpsCache == null)
                _gpsCache = UnityEngine.Object.FindFirstObjectByType<GpsGuide>();
            if (_gpsCache != null && _gpsCache.routeLine != null &&
                _gpsCache.routeLine.positionCount > 1)
            {
                if (!_gpsCache.routeLine.gameObject.activeSelf)
                    _gpsCache.routeLine.gameObject.SetActive(true);
                _gpsCache.routeLine.enabled = true;
            }
            if (_minimapCam == null)
            {
                foreach (var candidate in UnityEngine.Object.FindObjectsByType<Camera>(
                             FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (candidate == mainCam || candidate.targetTexture == null)
                        continue;
                    if (candidate.name.Contains("Minimap") || _minimapCam == null)
                        _minimapCam = candidate;
                    if (candidate.name.Contains("Minimap")) break;
                }
            }
            Canvas.ForceUpdateCanvases();
            if (_minimapCam != null) _minimapCam.Render();
        }

        private static Texture2D RenderToTexture(Camera cam, Vector3 pos,
            Vector3 lookAt, float fov, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            Vector3 prevPos = cam.transform.position;
            Quaternion prevRot = cam.transform.rotation;
            float prevFov = cam.fieldOfView;
            try
            {
                cam.transform.position = pos;
                cam.transform.LookAt(lookAt);
                cam.fieldOfView = fov;
                PrepareCapture(cam);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                return tex;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                cam.transform.position = prevPos;
                cam.transform.rotation = prevRot;
                cam.fieldOfView = prevFov;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        /// <summary>
        /// Temporarily converts the overlay canvas to ScreenSpaceCamera so
        /// UI renders into captures; restores mode + panel visibility.
        /// </summary>
        private class CanvasCapture
        {
            private readonly List<Canvas> _canvases = new List<Canvas>();
            private readonly List<RenderMode> _prevModes = new List<RenderMode>();
            private readonly List<Camera> _prevCameras = new List<Camera>();
            private readonly List<float> _prevPlaneDistances = new List<float>();
            private readonly List<ScreenPanel> _panels = new List<ScreenPanel>();
            private readonly List<bool> _wasActive = new List<bool>();
            private readonly List<float> _wasAlpha = new List<float>();

            public CanvasCapture(Camera cam)
            {
                // Static screens canvas + dynamic HUD canvas (v1.1).
                foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(
                             FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    _canvases.Add(canvas);
                    _prevModes.Add(canvas.renderMode);
                    _prevCameras.Add(canvas.worldCamera);
                    _prevPlaneDistances.Add(canvas.planeDistance);
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = cam;
                    canvas.planeDistance = 5f;
                }
                var ui = UnityEngine.Object.FindFirstObjectByType<UIManager>();
                if (ui != null && ui.screens != null)
                {
                    foreach (var panel in ui.screens)
                    {
                        if (panel == null) continue;
                        _panels.Add(panel);
                        _wasActive.Add(panel.gameObject.activeSelf);
                        CanvasGroup group = panel.group != null
                            ? panel.group : panel.GetComponent<CanvasGroup>();
                        _wasAlpha.Add(group != null ? group.alpha : 1f);
                    }
                }
            }

            public void ShowOnly(ScreenPanel chosen)
            {
                foreach (var panel in _panels)
                {
                    bool show = panel == chosen;
                    if (panel.gameObject.activeSelf != show)
                        panel.gameObject.SetActive(show);
                    CanvasGroup group = panel.group != null
                        ? panel.group : panel.GetComponent<CanvasGroup>();
                    if (group != null)
                    {
                        group.alpha = show ? 1f : 0f;
                        group.blocksRaycasts = false;
                        group.interactable = false;
                    }
                }
                Canvas.ForceUpdateCanvases();
            }

            public void Restore()
            {
                for (int i = 0; i < _panels.Count; i++)
                {
                    ScreenPanel panel = _panels[i];
                    if (panel == null) continue;
                    if (panel.gameObject.activeSelf != _wasActive[i])
                        panel.gameObject.SetActive(_wasActive[i]);
                    CanvasGroup group = panel.group != null
                        ? panel.group : panel.GetComponent<CanvasGroup>();
                    if (group != null) group.alpha = _wasAlpha[i];
                }
                for (int i = 0; i < _canvases.Count; i++)
                {
                    if (_canvases[i] == null) continue;
                    _canvases[i].renderMode = _prevModes[i];
                    _canvases[i].worldCamera = _prevCameras[i];
                    _canvases[i].planeDistance = _prevPlaneDistances[i];
                }
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
