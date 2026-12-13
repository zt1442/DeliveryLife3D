using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// REAL input-path Play mode test (added after Harry reported twice
    /// that the bicycle does not move when he drags the joystick on his
    /// phone, while the edit-mode harness — which called
    /// VirtualJoystick.ApplyVector directly — passed).
    ///
    /// This test enters Play mode, follows the exact player flow
    /// (splash -> main menu -> Play tap -> tutorial skip if shown -> HUD)
    /// using GraphicRaycaster raycasts + ExecuteEvents pointer dispatch
    /// at real screen positions, then drags the joystick up and holds it,
    /// logging every link: raycast hits, joystick Value, InputReader
    /// channels, VehicleController throttle, rigidbody velocity and
    /// position delta. It also tests the Gas TouchButton alone and the
    /// stick-held + Gas press/release case, all through dispatched
    /// pointer events — never ApplyVector / StepInput directly.
    ///
    /// Entry point (batchmode, NO -quit; the test exits the Editor):
    ///   Unity -batchmode -projectPath &lt;project&gt;
    ///     -executeMethod DeliveryLife.EditorTools.RealDragPlayModeTest.Run
    /// Exit code 0 = bicycle moved under real drag, 1 = failure.
    /// Report: Logs/real_drag_test.txt, screenshot in Screenshots/.
    /// </summary>
    [InitializeOnLoad]
    public static class RealDragPlayModeTest
    {
        static readonly List<string> log = new List<string>();
        static int failures;
        static double phaseStart;
        static float phaseGameStart;
        static int phase;
        static Vector3 startPos;
        static Vector3 gasStartPos;
        static PointerEventData stickPed;
        static GameObject stickDragTarget;
        static PointerEventData gasPed;
        static GameObject gasTarget;
        static Vector2 stickCenterPx;
        static float stickRadiusPx;
        static bool screenshotTaken;
        static int cashBeforeOrder;
        static int routeVersionBeforePickup;
        static float lastTapGameTime = -10f;

        static void Log(string s)
        {
            log.Add(s);
            Debug.Log("[RealDrag] " + s);
        }

        static void Check(bool ok, string name)
        {
            if (!ok) failures++;
            Log((ok ? "PASS " : "FAIL ") + name);
        }

        // Entering Play mode reloads the domain and wipes statics +
        // event subscriptions, so the run is armed via SessionState
        // (survives reload) and picked up by this static constructor
        // on the play-mode side.
        static RealDragPlayModeTest()
        {
            if (SessionState.GetBool("RealDragArmed", false)
                && EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool("RealDragArmed", false);
                log.Clear(); failures = 0; phase = 0; screenshotTaken = false;
                phaseStart = Time.realtimeSinceStartup;
                EditorApplication.update += Tick;
                Log("play mode side armed, ticking");
            }
        }

        [MenuItem("Delivery Life/Run Real Drag Play Mode Test")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
            SessionState.SetBool("RealDragArmed", true);
            Debug.Log("[RealDrag] entering play mode");
            EditorApplication.EnterPlaymode();
        }

        static double Elapsed { get { return Time.realtimeSinceStartup - phaseStart; } }

        static void Next(int p)
        {
            phase = p;
            phaseStart = Time.realtimeSinceStartup;
            phaseGameStart = Time.time;
        }

        // Game-time elapsed in this phase. Batchmode frames can run
        // far slower than realtime; holds must be measured in game
        // time or the bicycle gets less drive time than intended.
        static float GameElapsed { get { return Time.time - phaseGameStart; } }

        static void Tick()
        {
            try { TickInner(); }
            catch (Exception e)
            {
                Log("EXCEPTION phase " + phase + ": " + e);
                Finish();
            }
        }

        static void TickInner()
        {
            switch (phase)
            {
                case 0: // wait for main menu (splash+loading), set phone res
                    if (Elapsed < 0.2) return;
                    Screen.SetResolution(2400, 1080, false);
                    Next(1);
                    return;
                case 1:
                    if (UIManager.Instance != null && UIManager.Instance.HasCurrentScreen
                        && UIManager.Instance.Current == ScreenId.MainMenu)
                    {
                        Log("screen=" + Screen.width + "x" + Screen.height
                            + " dpi=" + Screen.dpi + " safeArea=" + Screen.safeArea);
                        var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
                        if (canvas != null)
                            Log("canvas renderMode=" + canvas.renderMode
                                + " scaleFactor=" + canvas.scaleFactor.ToString("F3")
                                + " pixelRect=" + canvas.pixelRect);
                        Log("version label check: Application.version=" + Application.version);
                        var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuScreen>();
                        if (menu != null && menu.versionText != null)
                            Log("menu versionText='" + menu.versionText.text
                                + "' active=" + menu.versionText.gameObject.activeInHierarchy);
                        // Tap Play through the real raycast path.
                        Button play = menu != null && menu.playButtonText != null
                            ? menu.playButtonText.GetComponentInParent<Button>() : null;
                        if (play == null) { Check(false, "play button found"); Finish(); return; }
                        TapAt(CenterPx(play.transform as RectTransform), "Play button");
                        Next(2);
                    }
                    else if (Elapsed > 30) { Check(false, "reached main menu"); Finish(); }
                    return;
                case 2: // tutorial or HUD
                    if (Elapsed < 0.8) return;
                    if (UIManager.Instance.Current == ScreenId.Tutorial)
                    {
                        Log("tutorial shown (first-run flow) - tapping Skip");
                        Button skip = FindButtonWithText("Skip");
                        if (skip == null) { Check(false, "tutorial skip button"); Finish(); return; }
                        TapAt(CenterPx(skip.transform as RectTransform), "Tutorial Skip");
                        Next(3);
                    }
                    else Next(3);
                    return;
                case 3: // wait HUD, then inspect + start stick drag
                    if (UIManager.Instance.Current != ScreenId.Hud)
                    {
                        if (Elapsed > 15)
                        {
                            Check(false, "reached HUD (current="
                                + UIManager.Instance.Current + ")");
                            Finish();
                        }
                        return;
                    }
                    if (Elapsed < 1.0) return; // let entrance anim settle
                    InspectAndStartStickDrag();
                    Next(15);
                    return;

                case 15: // settle, then real stick drag
                    if (GameElapsed < 1.0f) return;
                    startPos = GameBootstrap.Instance.vehicle.transform.position;
                    stickPed = MakePed(0, stickCenterPx);
                    stickDragTarget = DispatchDown(stickPed, stickCenterPx);
                    Log("stick pointerDown dispatched, drag target=" + NameOf(stickDragTarget));
                    LogChain("right after pointerDown at center");
                    Next(4);
                    return;
                case 4: // drag up over 0.6s, then hold; log every 0.5s
                    float t = GameElapsed;
                    float k = Mathf.Clamp01(t / 0.6f);
                    Vector2 pos = stickCenterPx + new Vector2(0f, stickRadiusPx * 1.25f * k);
                    DispatchDrag(stickPed, stickDragTarget, pos);
                    if (t > 1.5 && !screenshotTaken)
                    {
                        screenshotTaken = true;
                        string shot = Path.GetFullPath(Path.Combine(
                            Application.dataPath,
                            "../Screenshots/real_drag_test.png"));
                        try
                        {
                            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(shot, tex.EncodeToPNG());
                            UnityEngine.Object.Destroy(tex);
                            Log("screenshot written: " + shot);
                        }
                        catch (Exception e)
                        {
                            // Batchmode framebuffer readback is null;
                            // render the main camera to a texture instead
                            // (3D view only, no overlay HUD).
                            try
                            {
                                Camera cam = Camera.main;
                                var rt = new RenderTexture(1280, 720, 24);
                                cam.targetTexture = rt;
                                cam.Render();
                                RenderTexture.active = rt;
                                var tex = new Texture2D(1280, 720,
                                    TextureFormat.RGB24, false);
                                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                                tex.Apply();
                                cam.targetTexture = null;
                                RenderTexture.active = null;
                                File.WriteAllBytes(shot, tex.EncodeToPNG());
                                UnityEngine.Object.Destroy(tex);
                                UnityEngine.Object.Destroy(rt);
                                Log("screenshot written via camera RT: " + shot
                                    + " speed=" + GameBootstrap.Instance.vehicle
                                        .SpeedMs.ToString("F1") + " m/s");
                            }
                            catch (Exception e2)
                            {
                                Log("screenshot failed: " + e.Message
                                    + " / RT: " + e2.Message);
                            }
                        }
                    }
                    if (Mathf.Abs(t % 0.5f) < 0.02f) LogChain("stick hold t=" + t.ToString("F1"));
                    if (t >= 4.5f)
                    {
                        LogChain("stick hold END");
                        var vehicle = GameBootstrap.Instance.vehicle;
                        float dist = Vector3.Distance(startPos, vehicle.transform.position);
                        Check(dist > 3f, "bicycle moved under real stick drag: "
                            + dist.ToString("F2") + " m");
                        Check(vehicle.SpeedMs > 1f, "speed while stick held: "
                            + vehicle.SpeedMs.ToString("F2") + " m/s");
                        DispatchUp(stickPed, stickDragTarget);
                        Next(5);
                    }
                    return;
                case 5: // settle, then Gas alone
                    if (GameElapsed < 2.5f) return;
                    var v2 = GameBootstrap.Instance.vehicle;
                    gasStartPos = v2.transform.position;
                    LogChain("before Gas");
                    Button gas = FindTouchButton("Throttle");
                    if (gas == null) { Check(false, "gas button found"); Finish(); return; }
                    Vector2 gp = CenterPx(gas.transform as RectTransform);
                    LogHits(gp, "Gas center");
                    gasPed = MakePed(1, gp);
                    gasTarget = DispatchDown(gasPed, gp);
                    Log("gas pointerDown dispatched to " + NameOf(gasTarget));
                    Next(6);
                    return;
                case 6:
                    if (Mathf.Abs(GameElapsed % 0.5f) < 0.02f)
                        LogChain("gas hold t=" + GameElapsed.ToString("F1"));
                    if (GameElapsed >= 3.5f)
                    {
                        LogChain("gas hold END");
                        var v3 = GameBootstrap.Instance.vehicle;
                        float dist = Vector3.Distance(gasStartPos, v3.transform.position);
                        Check(dist > 2f, "bicycle moved under real Gas press: "
                            + dist.ToString("F2") + " m");
                        DispatchUp(gasPed, gasTarget);
                        Next(7);
                    }
                    return;
                case 7: // stick + gas, release gas, stick must keep driving
                    if (GameElapsed < 2.5f) return;
                    startPos = GameBootstrap.Instance.vehicle.transform.position;
                    stickPed = MakePed(0, stickCenterPx);
                    stickDragTarget = DispatchDown(stickPed, stickCenterPx);
                    DispatchDrag(stickPed, stickDragTarget,
                        stickCenterPx + new Vector2(0f, stickRadiusPx * 1.25f));
                    Button gas2 = FindTouchButton("Throttle");
                    Vector2 gp2 = CenterPx(gas2.transform as RectTransform);
                    gasPed = MakePed(1, gp2);
                    gasTarget = DispatchDown(gasPed, gp2);
                    Log("stick+gas both held");
                    Next(8);
                    return;
                case 8:
                    if (GameElapsed < 1.5f) return;
                    DispatchUp(gasPed, gasTarget);
                    LogChain("gas released, stick still held");
                    Next(9);
                    return;
                case 9:
                    if (GameElapsed < 2.0f) return;
                    LogChain("2s after gas release");
                    var input = GameBootstrap.Instance.input;
                    Check(input.joystickThrottle > 0.5f,
                        "joystick throttle survives gas release: "
                        + input.joystickThrottle.ToString("F2"));
                    Check(GameBootstrap.Instance.vehicle.SpeedMs > 1f,
                        "still moving after gas release: "
                        + GameBootstrap.Instance.vehicle.SpeedMs.ToString("F2") + " m/s");
                    DispatchUp(stickPed, stickDragTarget);
                    Next(10);
                    return;

                // ---- delivery loop (reconstruction v1.1) ----
                // Real taps for accept/interact; vehicle is positioned
                // at pickup/dropoff zones with ResetToSpawn between
                // legs (driving itself is verified by phases 4-9 with
                // real pointer drags; this verifies the order/GPS/
                // reward state machine through the real UI path).
                case 10: // wait for an offer, tap Accept
                    var orders = GameBootstrap.Instance.orders;
                    if (orders == null) { Check(false, "order manager present"); Finish(); return; }
                    if (orders.HasActiveOrder) { Next(11); return; }
                    if (orders.Offered == null)
                    {
                        if (Elapsed > 40) { Check(false, "order offered"); Finish(); }
                        return;
                    }
                    cashBeforeOrder = GameBootstrap.Instance.save.Data.cash;
                    Button accept = FindButtonWithText("Accept");
                    if (accept == null)
                    {
                        if (Elapsed > 40) { Check(false, "accept button found"); Finish(); }
                        return;
                    }
                    // Banner toast animates in (0.3 s); a real player taps
                    // once it is visible. Retry the real tap once a second
                    // until the order is accepted (diagnose raycast chain
                    // on first attempt).
                    if (Elapsed > 40) { Check(false, "order accepted via real tap (timeout)"); Finish(); return; }
                    if (Time.time - lastTapGameTime < 1.0f) return;
                    lastTapGameTime = Time.time;
                    var art = accept.transform as RectTransform;
                    var corners = new Vector3[4];
                    art.GetWorldCorners(corners);
                    var aimg = accept.GetComponent<Image>();
                    Log("accept button path=" + PathOf(accept.gameObject)
                        + " interactable=" + accept.interactable
                        + " groups=" + GroupChain(accept.transform)
                        + " rect=" + art.rect + " anchoredPos=" + art.anchoredPosition
                        + " worldPos=" + art.position
                        + " corner0=" + corners[0] + " corner2=" + corners[2]
                        + " imgRaycast=" + (aimg != null && aimg.raycastTarget)
                        + " screen=" + Screen.width + "x" + Screen.height
                        + " centerPx=" + CenterPx(art));
                    TapAt(CenterPx(accept.transform as RectTransform), "Accept offer");
                    return;
                case 11: // accepted + GPS road route, then go to pickup
                    if (GameElapsed < 1.0f) return;
                    var ord = GameBootstrap.Instance.orders;
                    Check(ord.HasActiveOrder && ord.Current != null
                        && ord.Current.state == OrderState.TravelingToPickup,
                        "order accepted via real tap (state="
                        + (ord.Current != null ? ord.Current.state.ToString() : "null") + ")");
                    Check(ord.Current != null && ord.Current.deadlineSeconds >= 60f,
                        "deadline legal (>=60s, got "
                        + (ord.Current != null ? ord.Current.deadlineSeconds.ToString("F0") : "?") + "s)");
                    var gps = GameBootstrap.Instance.gps;
                    Check(gps != null && gps.HasRoadRoute && gps.RoutePoints.Count >= 2,
                        "GPS road route to restaurant (road="
                        + (gps != null && gps.HasRoadRoute) + " points="
                        + (gps != null ? gps.RoutePoints.Count : 0) + ")");
                    routeVersionBeforePickup = gps != null ? gps.RouteVersion : -1;
                    if (ord.Current == null || ord.Current.pickupPoint == null)
                    { Check(false, "pickup point present"); Finish(); return; }
                    GameBootstrap.Instance.vehicle.ResetToSpawn(
                        ord.Current.pickupPoint.position + Vector3.up * 0.6f,
                        Quaternion.identity);
                    Next(12);
                    return;
                case 12: // tap Interact at restaurant
                    if (GameElapsed < 1.0f) return;
                    Button interact = FindNamedButton("InteractButton");
                    if (interact == null) { Check(false, "interact button found"); Finish(); return; }
                    TapAt(CenterPx(interact.transform as RectTransform), "Interact pickup");
                    Next(17);
                    return;
                case 17: // Pickup confirmation screen -> tap Confirm
                    if (GameElapsed < 1.0f) return;
                    var pickup = UnityEngine.Object.FindFirstObjectByType<PickupScreen>();
                    if (pickup == null || pickup.confirmButton == null
                        || !pickup.gameObject.activeInHierarchy)
                    {
                        if (Elapsed > 20) { Check(false, "pickup screen shown"); Finish(); }
                        return;
                    }
                    TapAt(CenterPx(pickup.confirmButton.transform as RectTransform),
                        "Confirm pickup");
                    Next(13);
                    return;
                case 18: // Handover confirmation screen -> tap Confirm
                    if (GameElapsed < 1.0f) return;
                    var handover = UnityEngine.Object.FindFirstObjectByType<HandoverScreen>();
                    if (handover == null || handover.confirmButton == null
                        || !handover.gameObject.activeInHierarchy)
                    {
                        if (Elapsed > 20) { Check(false, "handover screen shown"); Finish(); }
                        return;
                    }
                    TapAt(CenterPx(handover.confirmButton.transform as RectTransform),
                        "Confirm handover");
                    Next(16);
                    return;
                case 13: // collected + rerouted, go to customer
                    if (GameElapsed < 1.0f) return;
                    var ord2 = GameBootstrap.Instance.orders;
                    Check(ord2.Current != null
                        && ord2.Current.state == OrderState.TravelingToCustomer,
                        "order collected via real tap (state="
                        + (ord2.Current != null ? ord2.Current.state.ToString() : "null") + ")");
                    var gps2 = GameBootstrap.Instance.gps;
                    Check(gps2 != null && gps2.RouteVersion != routeVersionBeforePickup
                        && gps2.HasRoadRoute,
                        "GPS recalculated to customer (routeVersion "
                        + routeVersionBeforePickup + "->"
                        + (gps2 != null ? gps2.RouteVersion : -1) + ")");
                    if (ord2.Current == null || ord2.Current.dropoffPoint == null)
                    { Check(false, "dropoff point present"); Finish(); return; }
                    GameBootstrap.Instance.vehicle.ResetToSpawn(
                        ord2.Current.dropoffPoint.position + Vector3.up * 0.6f,
                        Quaternion.identity);
                    Next(14);
                    return;
                case 14: // tap Interact at customer
                    if (GameElapsed < 1.0f) return;
                    Button interact2 = FindNamedButton("InteractButton");
                    if (interact2 == null) { Check(false, "interact button found (handover)"); Finish(); return; }
                    TapAt(CenterPx(interact2.transform as RectTransform), "Interact handover");
                    Next(18);
                    return;
                case 16: // result screen + reward
                    if (GameElapsed < 1.5f) return;
                    var ord3 = GameBootstrap.Instance.orders;
                    Check(ord3.Current == null && ord3.LastSettlement != null
                        && ord3.LastSettlement.netPayout > 0,
                        "delivery settled with reward (net="
                        + (ord3.LastSettlement != null
                            ? ord3.LastSettlement.netPayout.ToString() : "null") + ")");
                    int cashAfter = GameBootstrap.Instance.save.Data.cash;
                    Check(cashAfter > cashBeforeOrder,
                        "cash increased " + cashBeforeOrder + "->" + cashAfter);
                    Check(UIManager.Instance != null
                        && UIManager.Instance.Current == ScreenId.Success,
                        "delivery result screen shown (current="
                        + (UIManager.Instance != null
                            ? UIManager.Instance.Current.ToString() : "null") + ")");
                    Check(Application.version == "1.1.0",
                        "version 1.1.0 (Application.version=" + Application.version + ")");
                    Finish();
                    return;
            }
        }

        static void InspectAndStartStickDrag()
        {
            var boot = GameBootstrap.Instance;
            var input = boot.input;
            var vehicle = boot.vehicle;
            var hud = UnityEngine.Object.FindFirstObjectByType<HudController>();
            var joy = hud != null ? hud.joystick
                : UnityEngine.Object.FindFirstObjectByType<VirtualJoystick>();

            Log("HUD current, timeScale=" + Time.timeScale
                + " inputEnabled=" + (input != null && input.inputEnabled)
                + " paused=" + boot.IsPaused);
            Log("instances: InputReader="
                + UnityEngine.Object.FindObjectsByType<InputReader>(FindObjectsSortMode.None).Length
                + " VirtualJoystick="
                + UnityEngine.Object.FindObjectsByType<VirtualJoystick>(FindObjectsSortMode.None).Length
                + " VehicleController="
                + UnityEngine.Object.FindObjectsByType<VehicleController>(FindObjectsSortMode.None).Length);
            Log("input.vehicle == bootstrap.vehicle: "
                + (input != null && input.vehicle == vehicle)
                + " vehicle type=" + vehicle.CurrentType
                + " pos=" + vehicle.transform.position
                + " rb sleeping=" + (vehicle.rb != null && vehicle.rb.IsSleeping())
                + " rb kinematic=" + (vehicle.rb != null && vehicle.rb.isKinematic));
            Check(joy != null, "joystick found");
            if (joy == null) { Finish(); return; }
            Log("joystick input == bootstrap.input: " + (joy.input == input)
                + " controlsSteer=" + joy.controlsSteer
                + " controlsThrottle=" + joy.controlsThrottle
                + " radius=" + joy.radius + " deadZone=" + joy.deadZone
                + " activeInHierarchy=" + joy.gameObject.activeInHierarchy);
            // CanvasGroup chain
            Transform tr = joy.transform;
            while (tr != null)
            {
                var cg = tr.GetComponent<CanvasGroup>();
                if (cg != null)
                    Log("  CanvasGroup on " + tr.name + ": alpha=" + cg.alpha
                        + " interactable=" + cg.interactable
                        + " blocksRaycasts=" + cg.blocksRaycasts);
                tr = tr.parent;
            }

            var bg = joy.background;
            stickCenterPx = CenterPx(bg);
            var corners = new Vector3[4];
            bg.GetWorldCorners(corners);
            Vector2 c0 = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 c2 = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            stickRadiusPx = Mathf.Abs(c2.y - c0.y) * 0.5f
                * (joy.radius / (bg.rect.height * 0.5f));
            Log("joystick bg rect=" + bg.rect + " centerPx=" + stickCenterPx
                + " bgHalfHeightPx=" + (Mathf.Abs(c2.y - c0.y) * 0.5f).ToString("F1")
                + " radiusPx=" + stickRadiusPx.ToString("F1")
                + " handleHome=" + (joy.handle != null
                    ? joy.handle.anchoredPosition.ToString() : "null"));

            LogHits(stickCenterPx, "joystick center");
            LogHits(stickCenterPx + new Vector2(0f, stickRadiusPx), "joystick top");

            // Spawn blockage diagnostics: what colliders overlap / sit
            // ahead of the bicycle, and physics configuration.
            Log("vehicle forward=" + vehicle.transform.forward
                + " rotation=" + vehicle.transform.rotation.eulerAngles
                + " rb constraints=" + (vehicle.rb != null
                    ? vehicle.rb.constraints.ToString() : "?")
                + " linearDamping=" + (vehicle.rb != null
                    ? vehicle.rb.linearDamping.ToString("F2") : "?")
                + " mass=" + (vehicle.rb != null ? vehicle.rb.mass : -1)
                + " fixedDeltaTime=" + Time.fixedDeltaTime
                + " simulationMode=" + Physics.simulationMode
                + " gravity=" + Physics.gravity);
            var overlaps = Physics.OverlapSphere(
                vehicle.transform.position + Vector3.up * 0.9f, 2.5f);
            Log("colliders within 2.5m of spawn capsule: " + overlaps.Length);
            foreach (var c in overlaps)
                Log("  overlap: " + PathOf(c.gameObject)
                    + " layer=" + LayerMask.LayerToName(c.gameObject.layer)
                    + " trigger=" + c.isTrigger + " bounds=" + c.bounds);
            RaycastHit hit;
            Vector3 origin = vehicle.transform.position + Vector3.up * 0.9f;
            if (Physics.Raycast(origin, vehicle.transform.forward, out hit, 30f))
                Log("forward raycast hit " + PathOf(hit.collider.gameObject)
                    + " at " + hit.distance.ToString("F2") + "m point=" + hit.point);
            else Log("forward raycast: clear 30m");
            if (Physics.Raycast(origin, Vector3.down, out hit, 5f))
                Log("down raycast hit " + PathOf(hit.collider.gameObject)
                    + " at " + hit.distance.ToString("F2") + "m point=" + hit.point);

            startPos = vehicle.transform.position;
        }

        static void LogChain(string label)
        {
            var boot = GameBootstrap.Instance;
            var hud = UnityEngine.Object.FindFirstObjectByType<HudController>();
            var joy = hud != null ? hud.joystick : null;
            var input = boot.input;
            var vehicle = boot.vehicle;
            Log(label + ": joyValue=" + (joy != null ? joy.Value.ToString("F2") : "?")
                + " dragging=" + (joy != null && joy.IsDragging)
                + " handlePos=" + (joy != null && joy.handle != null
                    ? joy.handle.anchoredPosition.ToString("F0") : "?")
                + " joyThrottle=" + input.joystickThrottle.ToString("F2")
                + " touchThrottle=" + input.touchThrottle.ToString("F2")
                + " mergedThrottle=" + input.Throttle.ToString("F2")
                + " inputEnabled=" + input.inputEnabled
                + " vehicleThrottle=" + vehicle.throttleInput.ToString("F2")
                + " brake=" + vehicle.brakeInput
                + " rbVel=" + (vehicle.rb != null
                    ? vehicle.rb.linearVelocity.ToString("F2") : "?")
                + " speed=" + vehicle.SpeedMs.ToString("F2")
                + " pos=" + vehicle.transform.position.ToString("F1")
                + " timeScale=" + Time.timeScale
                + " gameTime=" + Time.time.ToString("F2")
                + " fixedTime=" + Time.fixedTime.ToString("F2")
                + " frame=" + Time.frameCount
                + " realtime=" + Time.realtimeSinceStartup.ToString("F1"));
        }

        // ---- real pointer dispatch helpers ----

        static Vector2 CenterPx(RectTransform rt)
        {
            return RectTransformUtility.WorldToScreenPoint(null, rt.position);
        }

        static PointerEventData MakePed(int pointerId, Vector2 pos)
        {
            return new PointerEventData(EventSystem.current)
            {
                pointerId = pointerId,
                position = pos,
                pressPosition = pos,
                button = PointerEventData.InputButton.Left,
                clickCount = 1,
                clickTime = Time.unscaledTime,
            };
        }

        static List<RaycastResult> Raycast(Vector2 pos)
        {
            var ped = MakePed(-1, pos);
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, results);
            return results;
        }

        static void LogHits(Vector2 pos, string label)
        {
            var hits = Raycast(pos);
            Log("raycast at " + label + " " + pos.ToString("F0") + ": "
                + hits.Count + " hits");
            for (int i = 0; i < Mathf.Min(hits.Count, 8); i++)
                Log("  hit[" + i + "] " + PathOf(hits[i].gameObject)
                    + " module=" + (hits[i].module != null
                        ? hits[i].module.GetType().Name : "null"));
        }

        static GameObject DispatchDown(PointerEventData ped, Vector2 pos)
        {
            var hits = Raycast(pos);
            if (hits.Count == 0) { Log("  !! no raycast hit at " + pos); return null; }
            ped.pointerCurrentRaycast = hits[0];
            ped.pointerPressRaycast = hits[0];
            // pressEventCamera is read-only, derived from
            // pointerPressRaycast.module.eventCamera — exactly as the
            // real input module leaves it.
            GameObject press = ExecuteEvents.ExecuteHierarchy(
                hits[0].gameObject, ped, ExecuteEvents.pointerDownHandler);
            ped.pointerPress = press;
            GameObject drag = ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
            ped.pointerDrag = drag;
            if (drag != null)
                ExecuteEvents.Execute(drag, ped, ExecuteEvents.initializePotentialDrag);
            Log("  down: topHit=" + PathOf(hits[0].gameObject)
                + " pressHandler=" + NameOf(press) + " dragHandler=" + NameOf(drag));
            return drag != null ? drag : press;
        }

        static void DispatchDrag(PointerEventData ped, GameObject target, Vector2 pos)
        {
            if (target == null || ped == null) return;
            ped.delta = pos - ped.position;
            ped.position = pos;
            if (!ped.dragging)
            {
                ped.dragging = true;
                ExecuteEvents.Execute(target, ped, ExecuteEvents.beginDragHandler);
            }
            ExecuteEvents.Execute(target, ped, ExecuteEvents.dragHandler);
        }

        static void DispatchUp(PointerEventData ped, GameObject target)
        {
            if (ped == null) return;
            if (target != null && ped.dragging)
                ExecuteEvents.Execute(target, ped, ExecuteEvents.endDragHandler);
            GameObject upTarget = ped.pointerPress != null ? ped.pointerPress : target;
            if (upTarget != null)
                ExecuteEvents.ExecuteHierarchy(upTarget, ped, ExecuteEvents.pointerUpHandler);
            ped.dragging = false;
        }

        static void TapAt(Vector2 pos, string label)
        {
            LogHits(pos, label);
            var ped = MakePed(0, pos);
            GameObject target = DispatchDown(ped, pos);
            DispatchUp(ped, target);
            if (ped.pointerPress != null)
                ExecuteEvents.ExecuteHierarchy(ped.pointerPress, ped,
                    ExecuteEvents.pointerClickHandler);
            Log("tapped " + label);
        }

        static Button FindButtonWithText(string text)
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<Button>(
                         FindObjectsSortMode.None))
            {
                if (!b.gameObject.activeInHierarchy) continue;
                var t = b.GetComponentInChildren<Text>(true);
                if (t != null && t.text == text) return b;
            }
            return null;
        }

        static Button FindTouchButton(string action)
        {
            foreach (var tb in UnityEngine.Object.FindObjectsByType<TouchButton>(
                         FindObjectsSortMode.None))
                if (tb.gameObject.activeInHierarchy && tb.action == action)
                    return tb.GetComponent<Button>() != null
                        ? tb.GetComponent<Button>()
                        : tb.gameObject.AddComponent<Button>();
            return null;
        }

        static Button FindNamedButton(string name)
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<Button>(
                         FindObjectsSortMode.None))
                if (b.gameObject.activeInHierarchy && b.gameObject.name == name)
                    return b;
            return null;
        }

        static string NameOf(GameObject go) { return go != null ? go.name : "null"; }

        static string PathOf(GameObject go)
        {
            string p = go.name;
            Transform t = go.transform.parent;
            while (t != null) { p = t.name + "/" + p; t = t.parent; }
            return p;
        }

        static string GroupChain(Transform t)
        {
            string s = "";
            while (t != null)
            {
                var g = t.GetComponent<CanvasGroup>();
                if (g != null)
                    s += t.name + "[alpha=" + g.alpha.ToString("F2")
                        + " interact=" + g.interactable
                        + " blocks=" + g.blocksRaycasts + "] ";
                t = t.parent;
            }
            return s;
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            Log("RESULT: " + (failures == 0 ? "ALL PASS" : failures + " FAILURES"));
            string path = Path.Combine(Application.dataPath, "../Logs/real_drag_test.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllLines(path, log.ToArray());
            int code = failures == 0 ? 0 : 1;
            EditorApplication.ExitPlaymode();
            EditorApplication.Exit(code);
        }
    }
}
