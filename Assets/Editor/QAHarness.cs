using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// Acceptance QA harness (edit-mode, no Play mode required).
    ///
    /// INTEGRATION ENTRY POINT (exact):
    ///   Unity -batchmode -quit -projectPath &lt;project&gt;
    ///     -executeMethod DeliveryLife.EditorTools.QAHarness.Run
    /// Exit code 0 = all checks pass, 1 = any failure (batchmode).
    /// Menu: "Delivery Life/Run QA Harness".
    ///
    /// Coverage: settlement math table (clean 165 / red-light 125 /
    /// late 140 / floor 0 / failed 0 / every fine), violation dedup +
    /// cooldown for all six types, vehicle movement/brake/reverse sim,
    /// pickup correct/wrong/duplicate, handover correct/wrong/duplicate,
    /// expiry, pause timer, anti-duplicate settle, purchase + upgrade
    /// persistence, passive cap, save migration, signal exclusion,
    /// deadline bounds, lane-graph BFS, GPS road route restaurant ->
    /// every customer + reroute + straight fallback + minimap data,
    /// camera framing spec + showcase mode, audio cue inventory + peaks
    /// + music states + volumes, VFX effect inventory/caps, 34 screens.
    /// Uses a temp save file, restored after. Scene mutations made by
    /// tests (GPS route line, camera pose, synthesized audio) are undone.
    /// </summary>
    public static class QAHarness
    {
        static int passed, failed;
        static readonly List<string> failures = new List<string>();
        static readonly List<GameObject> tempObjects = new List<GameObject>();

        static void Check(bool ok, string name)
        {
            if (ok) { passed++; Debug.Log("[Harness] PASS " + name); }
            else { failed++; failures.Add(name); Debug.LogError("[Harness] FAIL " + name); }
        }

        static T Make<T>(string name) where T : Component
        {
            var go = new GameObject("QA_" + name);
            tempObjects.Add(go);
            return go.AddComponent<T>();
        }

        static ViolationRecord V(ViolationType type)
        {
            return new ViolationRecord(type, 0, 0f); // fine derived from config
        }

        [MenuItem("Delivery Life/Run QA Harness")]
        public static void Run()
        {
            passed = 0; failed = 0; failures.Clear(); tempObjects.Clear();
            string tempSave = Path.Combine(Path.GetTempPath(),
                "deliverylife_qa_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var cfg = ScriptableObject.CreateInstance<GameConfig>();

                // ---------- settlement math table ----------
                var clean = SettlementCalculator.Calculate(cfg, new List<ViolationRecord>(), true, false);
                Check(clean.netPayout == 165 && clean.xp == 50 && clean.baseReward == 120
                    && clean.onTimeBonus == 25 && clean.cleanBonus == 20,
                    "settlement clean on-time 165 (got " + clean.netPayout + ")");
                var late = SettlementCalculator.Calculate(cfg, new List<ViolationRecord>(), false, false);
                Check(late.netPayout == 140, "settlement late clean 140 (got " + late.netPayout + ")");
                var failedResult = SettlementCalculator.Calculate(cfg, new List<ViolationRecord>(), true, true);
                Check(failedResult.netPayout == 0 && failedResult.xp == 0, "settlement failed zero");
                var many = new List<ViolationRecord>();
                for (int i = 0; i < 10; i++) many.Add(new ViolationRecord(ViolationType.Collision, 30, i));
                Check(SettlementCalculator.Calculate(cfg, many, true, false).netPayout == 0,
                    "settlement floor 0");
                // Every fine individually: 120+25-fine (no clean bonus).
                var fineCases = new[]
                {
                    new[] { (int)ViolationType.RedLight, 20, 125 },
                    new[] { (int)ViolationType.Speeding, 15, 130 },
                    new[] { (int)ViolationType.WrongWay, 25, 120 },
                    new[] { (int)ViolationType.Sidewalk, 15, 130 },
                    new[] { (int)ViolationType.Collision, 30, 115 },
                    new[] { (int)ViolationType.IllegalParking, 10, 135 }
                };
                foreach (int[] c in fineCases)
                {
                    var type = (ViolationType)c[0];
                    var result = SettlementCalculator.Calculate(cfg,
                        new List<ViolationRecord> { V(type) }, true, false);
                    Check(result.netPayout == c[2] && result.totalFines == c[1]
                        && result.cleanBonus == 0 && result.fines.Count == 1,
                        "settlement fine " + type + " -> " + c[2] + " (got " + result.netPayout + ")");
                }
                var twoFines = SettlementCalculator.Calculate(cfg,
                    new List<ViolationRecord> { V(ViolationType.RedLight), V(ViolationType.Speeding) },
                    false, false);
                Check(twoFines.netPayout == 120 - 35, "settlement late two fines 85 (got "
                    + twoFines.netPayout + ")");

                // ---------- violations: once + cooldown, all types ----------
                var tracker = Make<ViolationTracker>("Tracker");
                tracker.config = cfg;
                tracker.BeginOrder();
                tracker.Tracking = true;
                tracker.Record(ViolationType.RedLight);
                tracker.Record(ViolationType.RedLight); // cooldown dedup
                Check(tracker.CurrentOrderViolations.Count == 1,
                    "red-light dedup one fine (count=" + tracker.CurrentOrderViolations.Count + ")");
                Check(SettlementCalculator.Calculate(cfg, tracker.CurrentOrderViolations, true, false)
                        .netPayout == 125, "settlement red-light 125");

                var trackerAll = Make<ViolationTracker>("TrackerAll");
                trackerAll.config = cfg;
                trackerAll.BeginOrder();
                foreach (ViolationType type in Enum.GetValues(typeof(ViolationType)))
                {
                    trackerAll.Record(type);
                    trackerAll.Record(type); // duplicate inside cooldown
                }
                Check(trackerAll.CurrentOrderViolations.Count == 6
                    && trackerAll.CurrentTotalFines == 115,
                    "each violation once, fines sum 115 (count="
                    + trackerAll.CurrentOrderViolations.Count
                    + " fines=" + trackerAll.CurrentTotalFines + ")");
                // Cooldown expiry: rewind last-recorded times, record again.
                var lastField = typeof(ViolationTracker).GetField("lastRecordedAt",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                var lastTimes = (float[])lastField.GetValue(trackerAll);
                for (int i = 0; i < lastTimes.Length; i++) lastTimes[i] = Time.time - 30f;
                Check(trackerAll.Record(ViolationType.RedLight)
                    && trackerAll.CurrentOrderViolations.Count == 7,
                    "violation records again after cooldown");
                var trackerOff = Make<ViolationTracker>("TrackerOff");
                trackerOff.config = cfg;
                trackerOff.Tracking = false;
                Check(!trackerOff.Record(ViolationType.Speeding)
                    && trackerOff.CurrentOrderViolations.Count == 0,
                    "no fine recorded outside an order");

                // ---------- economy / save / purchases ----------
                var save = Make<SaveService>("Save");
                save.savePathOverride = tempSave;
                save.Data = new SaveData { cash = 100, level = 5 };
                var economy = Make<EconomyService>("Economy");
                economy.config = cfg;
                economy.save = save;

                var ebike = ScriptableObject.CreateInstance<VehicleConfig>();
                ebike.type = VehicleType.EBike; ebike.displayName = "E-Bike";
                ebike.price = 1500; ebike.requiredLevel = 2;
                bool bought = economy.TryBuyVehicle(ebike);
                Check(!bought && save.Data.cash == 100 && !economy.OwnsVehicle(VehicleType.EBike),
                    "purchase insufficient funds rejected");

                save.Data.cash = 5000;
                bought = economy.TryBuyVehicle(ebike);
                Check(bought && economy.OwnsVehicle(VehicleType.EBike) && save.Data.cash == 3500,
                    "purchase success + spend");
                Check(!economy.TryBuyVehicle(ebike) && save.Data.cash == 3500,
                    "duplicate vehicle purchase rejected");

                int upgradeCost = economy.UpgradeCost(VehicleType.Bicycle, "handling");
                bool upgraded = economy.TryBuyUpgrade(VehicleType.Bicycle, "handling");
                Check(upgraded && economy.UpgradeLevel(VehicleType.Bicycle, "handling") == 1
                    && save.Data.cash == 3500 - upgradeCost,
                    "upgrade purchase (cost " + upgradeCost + ")");

                save.Save();
                var save2 = Make<SaveService>("Save2");
                save2.savePathOverride = tempSave;
                save2.Load();
                var economy2 = Make<EconomyService>("Economy2");
                economy2.config = cfg;
                economy2.save = save2;
                Check(save2.Data.cash == 3500 - upgradeCost
                    && save2.Data.ownedVehicles.Contains("EBike")
                    && economy2.UpgradeLevel(VehicleType.Bicycle, "handling") == 1,
                    "save roundtrip preserves purchase + upgrade");

                // Anti-duplicate settlement.
                var order = new Order
                {
                    id = "qa-order-1", state = OrderState.TravelingToCustomer,
                    deadlineSeconds = 120f, timeRemaining = 60f,
                    violations = new List<ViolationRecord>()
                };
                int cashBefore = save.Data.cash;
                var first = economy.SettleOrder(order, true, false);
                var second = economy.SettleOrder(order, true, false);
                Check(first.netPayout == 165 && second.netPayout == 0
                    && save.Data.cash == cashBefore + 165,
                    "anti-duplicate settle pays once");

                // Passive income cap.
                save.Data.employees = 2;
                save.Data.lastSavedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 100 * 3600;
                int passive = economy.CollectPassiveIncome();
                int expectedPassive = 2 * (90 - 35) * 8;
                Check(passive == expectedPassive,
                    "passive cap 8h = " + expectedPassive + " (got " + passive + ")");
                Check(economy.CollectPassiveIncome() == 0, "passive not double-collected");

                // ---------- vehicle movement sim ----------
                VehicleMovementSim();
                JoystickMovementSim();

                // ---------- order flow: pickup/handover/expiry/pause ----------
                var orders = Make<OrderManager>("Orders");
                orders.config = cfg;
                orders.economy = economy;
                orders.violations = tracker;
                orders.offersEnabled = false;
                tracker.BeginOrder(); // as AcceptOrder does: clean slate
                var playerGo = new GameObject("QA_Player");
                tempObjects.Add(playerGo);
                orders.player = playerGo.transform;
                var pickupGo = new GameObject("QA_Pickup");
                tempObjects.Add(pickupGo);
                pickupGo.transform.position = new Vector3(10f, 0f, 0f);
                var dropoffGo = new GameObject("QA_Dropoff");
                tempObjects.Add(dropoffGo);
                dropoffGo.transform.position = new Vector3(60f, 0f, 0f);

                orders.Current = new Order
                {
                    id = "qa-flow-1", state = OrderState.TravelingToPickup,
                    pickupPoint = pickupGo.transform, dropoffPoint = dropoffGo.transform,
                    deadlineSeconds = 180f, timeRemaining = 170f,
                    violations = new List<ViolationRecord>()
                };
                playerGo.transform.position = new Vector3(40f, 0f, 0f); // wrong place
                Check(!orders.TryPickup(), "pickup rejected away from restaurant");
                Check(!orders.TryHandover(), "handover rejected before pickup");
                playerGo.transform.position = new Vector3(11f, 0f, 0f); // at restaurant
                Check(orders.TryPickup() && orders.Current.state == OrderState.Collected,
                    "pickup accepted at restaurant");
                Check(!orders.TryPickup(), "duplicate pickup rejected");
                Check(!orders.TryHandover(), "handover rejected at wrong destination");
                playerGo.transform.position = new Vector3(59f, 0f, 0f); // at customer
                cashBefore = save.Data.cash;
                Check(orders.TryHandover() && orders.Current == null
                    && orders.LastSettlement != null && orders.LastSettlement.netPayout == 165
                    && save.Data.cash == cashBefore + 165,
                    "handover accepted, clean payout 165");
                Check(!orders.TryHandover(), "duplicate handover rejected");

                // Expiry pays 0.
                orders.Current = new Order
                {
                    id = "qa-order-expire", state = OrderState.TravelingToPickup,
                    deadlineSeconds = 60f, timeRemaining = 0f,
                    violations = new List<ViolationRecord>()
                };
                cashBefore = save.Data.cash;
                var failMethod = typeof(OrderManager).GetMethod("FailCurrent",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                failMethod.Invoke(orders, new object[] { "Time expired!" });
                Check(orders.Current == null && orders.LastSettlement != null
                    && orders.LastSettlement.netPayout == 0 && save.Data.cash == cashBefore,
                    "expiry settles zero");

                // Pause freezes timer.
                orders.Current = new Order
                {
                    id = "qa-order-pause", state = OrderState.TravelingToPickup,
                    deadlineSeconds = 120f, timeRemaining = 100f,
                    violations = new List<ViolationRecord>()
                };
                orders.Paused = true;
                var update = typeof(OrderManager).GetMethod("Update",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                update.Invoke(orders, null);
                Check(Mathf.Approximately(orders.Current.timeRemaining, 100f),
                    "pause timer frozen");
                orders.Paused = false;
                orders.Current = null;

                // Save migration v1 -> v2.
                string v1Path = tempSave + ".v1";
                File.WriteAllText(v1Path,
                    "{\"version\":1,\"playerName\":\"Old\",\"cash\":777,\"xp\":10,\"level\":1}");
                var save3 = Make<SaveService>("Save3");
                save3.savePathOverride = v1Path;
                save3.Load();
                Check(save3.Data.version == SaveData.CurrentVersion && save3.Data.cash == 777
                    && save3.Data.ownedVehicles.Contains("Bicycle")
                    && save3.Data.musicVolume > 0f && save3.Data.outfit == "Default",
                    "migration v1->v2 fills defaults");
                try { File.Delete(v1Path); } catch { }

                // Signal mutual exclusion.
                var light = Make<TrafficLightController>("Light");
                bool exclusive = true;
                for (int i = 0; i < 12; i++)
                {
                    if (light.IsGreenForApproach(0) && light.IsGreenForApproach(1)) exclusive = false;
                    if (light.IsGreenForApproach(0) && !light.IsRedForApproach(1)) exclusive = false;
                    if (light.IsGreenForApproach(1) && !light.IsRedForApproach(0)) exclusive = false;
                    light.AdvancePhase();
                }
                Check(exclusive, "signal phases mutually exclusive");

                // Deadline bounds.
                Check(Mathf.Approximately(OrderManager.ComputeDeadline(0f, 1.6f), 60f)
                    && Mathf.Approximately(OrderManager.ComputeDeadline(100000f, 1.6f), 300f)
                    && OrderManager.ComputeDeadline(200f, 1.6f) > 60f
                    && OrderManager.ComputeDeadline(200f, 1.6f) < 300f,
                    "deadline bounds [60,300]");

                // ---------- scene-dependent acceptance ----------
                SceneAcceptance();
            }
            catch (Exception e)
            {
                failed++;
                failures.Add("exception: " + e.Message);
                Debug.LogError("[Harness] EXCEPTION " + e);
            }
            finally
            {
                foreach (var go in tempObjects)
                    if (go != null) UnityEngine.Object.DestroyImmediate(go);
                foreach (string suffix in new[] { "", ".bak", ".tmp" })
                {
                    try { if (File.Exists(tempSave + suffix)) File.Delete(tempSave + suffix); }
                    catch { }
                }
            }
            Debug.Log("[Harness] HARNESS " + (failed == 0 ? "PASS" : "FAIL")
                + " " + passed + "/" + (passed + failed));
            if (failures.Count > 0)
                Debug.LogError("[Harness] failures: " + string.Join("; ", failures));
            if (Application.isBatchMode) EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        /// <summary>
        /// Drives VehicleController.FixedUpdate directly (edit-mode sim):
        /// throttle accelerates, integrated travel covers ground, brake
        /// stops, reverse is capped. Heading change is reported but only
        /// asserted when MoveRotation applies in edit mode; full heading
        /// verification is the playtest recording (VERIFICATION_PLAN).
        /// </summary>
        static void VehicleMovementSim()
        {
            var vehicle = Make<VehicleController>("Vehicle");
            var rb = vehicle.gameObject.AddComponent<Rigidbody>();
            vehicle.gameObject.AddComponent<CapsuleCollider>();
            vehicle.rb = rb;
            var bike = ScriptableObject.CreateInstance<VehicleConfig>();
            bike.type = VehicleType.Bicycle;
            bike.displayName = "Bicycle";
            bike.maxSpeed = 8f; bike.acceleration = 6f;
            bike.brakeForce = 10f; bike.turnSpeed = 90f;
            vehicle.vehicles = new List<VehicleConfig> { bike };
            vehicle.SetVehicle(VehicleType.Bicycle);

            // Regression (2026-12-13, Harry on device twice): default
            // ground friction cancelled more tangential velocity per
            // physics step (mu*g*dt ~= 0.118 m/s) than the bicycle
            // drive adds (accel*dt = 0.08 m/s), so the bicycle could
            // never start moving despite full throttle. The capsule
            // must carry a frictionless material. NOTE: this edit-mode
            // sim cannot see solver friction — the authoritative check
            // is RealDragPlayModeTest (real raycast pointer drag in
            // Play mode); keep both.
            var ensure = typeof(VehicleController).GetMethod(
                "EnsureFrictionlessCapsule",
                BindingFlags.NonPublic | BindingFlags.Instance);
            ensure.Invoke(vehicle, null);
            var cap = vehicle.GetComponent<CapsuleCollider>();
            Check(cap != null && cap.sharedMaterial != null
                && cap.sharedMaterial.dynamicFriction == 0f
                && cap.sharedMaterial.staticFriction == 0f
                && cap.sharedMaterial.frictionCombine
                    == PhysicsMaterialCombine.Minimum,
                "player capsule is frictionless (ground friction cannot "
                + "cancel the drive)");
            Check(vehicle.HasVehicle && vehicle.EffectiveMaxSpeed > 0f,
                "vehicle config applied (maxSpeed " + vehicle.EffectiveMaxSpeed + ")");

            var fixedUpdate = typeof(VehicleController).GetMethod("FixedUpdate",
                BindingFlags.NonPublic | BindingFlags.Instance);
            float dt = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
            Vector3 simPos = Vector3.zero;
            float startYaw = vehicle.transform.eulerAngles.y;

            vehicle.SetInputs(1f, 0.4f, false);
            for (int i = 0; i < 150; i++)
            {
                fixedUpdate.Invoke(vehicle, null);
                simPos += rb.linearVelocity * dt;
            }
            Check(vehicle.ForwardSpeedMs > 3f,
                "throttle accelerates (speed " + vehicle.ForwardSpeedMs.ToString("0.0") + " m/s)");
            Check(simPos.magnitude > 4f,
                "vehicle travels under throttle (" + simPos.magnitude.ToString("0.0") + " m sim)");
            float yawChange = Mathf.Abs(Mathf.DeltaAngle(startYaw,
                vehicle.transform.eulerAngles.y));
            Debug.Log("[Harness] steering yaw change in edit sim = "
                + yawChange.ToString("0.0") + " deg (playtest verifies heading)");

            vehicle.SetInputs(0f, 0f, true);
            for (int i = 0; i < 150 && !vehicle.IsStopped; i++)
                fixedUpdate.Invoke(vehicle, null);
            Check(vehicle.IsStopped, "brake stops vehicle (speed "
                + vehicle.SpeedMs.ToString("0.00") + " m/s)");

            vehicle.SetInputs(-1f, 0f, false);
            for (int i = 0; i < 150; i++) fixedUpdate.Invoke(vehicle, null);
            Check(vehicle.ForwardSpeedMs < -0.5f && vehicle.ForwardSpeedMs >= -3.5f,
                "reverse capped (speed " + vehicle.ForwardSpeedMs.ToString("0.0") + " m/s)");
            vehicle.SetInputs(0f, 0f, true);
        }

        /// <summary>
        /// Joystick-only driving regression (Harry: "Cycle can't be move
        /// by a joystick"). Simulates a held stick vector through the real
        /// path VirtualJoystick.ApplyVector -> InputReader joystick
        /// channel -> StepInput arbitration/smoothing ->
        /// VehicleController.SetInputs/FixedUpdate, and asserts the
        /// bicycle displaces and changes heading with no Gas button.
        /// Also covers: Gas release must not clobber a held stick, Brake
        /// button overrides, stick down = capped reverse, Gas alone
        /// still drives after the stick is released, left stick = left
        /// yaw. Heading is integrated from YawRateDegPerSec because
        /// MoveRotation does not apply to the transform in edit mode.
        /// </summary>
        static void JoystickMovementSim()
        {
            var vehicle = Make<VehicleController>("JoystickVehicle");
            var rb = vehicle.gameObject.AddComponent<Rigidbody>();
            vehicle.gameObject.AddComponent<CapsuleCollider>();
            vehicle.rb = rb;
            var bike = ScriptableObject.CreateInstance<VehicleConfig>();
            bike.type = VehicleType.Bicycle;
            bike.displayName = "Bicycle";
            bike.maxSpeed = 7f; bike.acceleration = 4f;
            bike.brakeForce = 8f; bike.turnSpeed = 95f;
            vehicle.vehicles = new List<VehicleConfig> { bike };
            vehicle.SetVehicle(VehicleType.Bicycle);

            var reader = Make<InputReader>("JoystickInput");
            reader.vehicle = vehicle;
            reader.inputEnabled = true;
            var stick = Make<VirtualJoystick>("Joystick");
            stick.input = reader;
            stick.controlsSteer = true;
            stick.controlsThrottle = true;

            var fixedUpdate = typeof(VehicleController).GetMethod("FixedUpdate",
                BindingFlags.NonPublic | BindingFlags.Instance);
            float dt = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;

            // Held stick up+right, no Gas: pedal forward and steer.
            stick.ApplyVector(new Vector2(0.6f, 1f));
            Vector3 simPos = Vector3.zero;
            float headingDeg = 0f;
            for (int i = 0; i < 150; i++)
            {
                reader.StepInput(dt, 0f, 0f, false);
                fixedUpdate.Invoke(vehicle, null);
                simPos += rb.linearVelocity * dt;
                headingDeg += vehicle.YawRateDegPerSec * dt;
            }
            Check(reader.Throttle > 0.9f && vehicle.throttleInput > 0.9f,
                "joystick up alone gives full throttle (reader "
                + reader.Throttle.ToString("0.00") + ")");
            Check(vehicle.ForwardSpeedMs > 3f && simPos.magnitude > 4f,
                "joystick alone moves bicycle (speed "
                + vehicle.ForwardSpeedMs.ToString("0.0") + " m/s, travelled "
                + simPos.magnitude.ToString("0.0") + " m sim)");
            Check(headingDeg > 10f,
                "joystick right changes heading (+" + headingDeg.ToString("0")
                + " deg sim)");

            // Regression: pressing then releasing Gas (or sliding off it)
            // must not zero the still-held joystick.
            reader.SetTouchThrottle(1f);
            reader.SetTouchThrottle(0f);
            for (int i = 0; i < 30; i++)
            {
                reader.StepInput(dt, 0f, 0f, false);
                fixedUpdate.Invoke(vehicle, null);
            }
            Check(reader.Throttle > 0.9f && vehicle.ForwardSpeedMs > 3f,
                "Gas release does not clobber held joystick (throttle "
                + reader.Throttle.ToString("0.00") + ")");

            // Brake button overrides the held stick.
            reader.SetTouchBrake(true);
            for (int i = 0; i < 150 && !vehicle.IsStopped; i++)
            {
                reader.StepInput(dt, 0f, 0f, false);
                fixedUpdate.Invoke(vehicle, null);
            }
            Check(vehicle.IsStopped,
                "Brake button stops bicycle despite held joystick (speed "
                + vehicle.SpeedMs.ToString("0.00") + " m/s)");
            reader.SetTouchBrake(false);

            // Stick down: brake/reverse, capped slow.
            stick.ApplyVector(new Vector2(0f, -1f));
            for (int i = 0; i < 200; i++)
            {
                reader.StepInput(dt, 0f, 0f, false);
                fixedUpdate.Invoke(vehicle, null);
            }
            Check(vehicle.ForwardSpeedMs < -0.5f
                && vehicle.ForwardSpeedMs >= -3.5f,
                "joystick down reverses slowly (speed "
                + vehicle.ForwardSpeedMs.ToString("0.0") + " m/s)");

            // Stick released, Gas alone still drives; then left stick
            // yaws left.
            stick.ApplyVector(Vector2.zero);
            reader.SetTouchThrottle(1f);
            for (int i = 0; i < 150; i++)
            {
                reader.StepInput(dt, 0f, 0f, false);
                fixedUpdate.Invoke(vehicle, null);
            }
            Check(vehicle.ForwardSpeedMs > 2f,
                "Gas button alone still drives (speed "
                + vehicle.ForwardSpeedMs.ToString("0.0") + " m/s)");
            reader.SetTouchThrottle(0f);
            stick.ApplyVector(new Vector2(-1f, 1f));
            for (int i = 0; i < 30; i++)
            {
                reader.StepInput(dt, 0f, 0f, false);
                fixedUpdate.Invoke(vehicle, null);
            }
            Check(vehicle.YawRateDegPerSec < -1f,
                "joystick left yaws left (" + vehicle.YawRateDegPerSec.ToString("0")
                + " deg/s)");
            stick.ApplyVector(Vector2.zero);
            reader.ClearTouch();
        }

        static void SceneAcceptance()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneBuilder.ScenePath) == null)
            {
                Check(false, "scene acceptance (scene missing)");
                return;
            }
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);

            // Lane graph BFS reachability.
            var nodes = UnityEngine.Object.FindObjectsByType<LaneNode>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            int reachable = 0;
            if (nodes.Length > 0)
            {
                var seen = new HashSet<LaneNode>();
                var queue = new Queue<LaneNode>();
                queue.Enqueue(nodes[0]); seen.Add(nodes[0]);
                while (queue.Count > 0)
                {
                    var node = queue.Dequeue();
                    if (node.next == null) continue;
                    foreach (var next in node.next)
                        if (next != null && seen.Add(next)) queue.Enqueue(next);
                }
                reachable = seen.Count;
            }
            Check(nodes.Length > 50 && reachable == nodes.Length,
                "lane graph BFS reachability " + reachable + "/" + nodes.Length);

            // 34 screens present, one per ScreenId.
            var ui = UnityEngine.Object.FindFirstObjectByType<UIManager>();
            var ids = new HashSet<ScreenId>();
            if (ui != null && ui.screens != null)
                foreach (var screen in ui.screens)
                    if (screen != null) ids.Add(screen.id);
            Check(Enum.GetValues(typeof(ScreenId)).Length == 34 && ids.Count == 34,
                "34 screens present (" + ids.Count + ")");

            GpsAcceptance();
            CameraAcceptance();
            AudioAcceptance();
            VfxAcceptance();
        }

        static void GpsAcceptance()
        {
            var gps = UnityEngine.Object.FindFirstObjectByType<GpsGuide>();
            Check(gps != null, "GPS guide present");
            if (gps == null) return;
            int graphNodes = gps.EnsureGraph();
            Check(graphNodes > 50, "GPS lane graph loaded (" + graphNodes + " nodes)");

            var points = UnityEngine.Object.FindObjectsByType<DeliveryPoint>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            DeliveryPoint restaurant = null;
            var customers = new List<DeliveryPoint>();
            foreach (var p in points)
            {
                if (p.isRestaurant && restaurant == null) restaurant = p;
                if (!p.isRestaurant) customers.Add(p);
            }
            Check(restaurant != null && customers.Count >= 10,
                "GPS endpoints (restaurant + " + customers.Count + " customers)");
            if (restaurant == null || customers.Count == 0) return;

            int routed = 0;
            float worstRatio = 0f;
            foreach (var customer in customers)
            {
                bool road = gps.ComputeRoute(restaurant.InteractPosition,
                    customer.InteractPosition, false);
                float straight = Vector3.Distance(
                    restaurant.InteractPosition, customer.InteractPosition);
                if (road && gps.RoutePoints.Count >= 2
                    && gps.RouteLengthMeters >= straight - 1f)
                {
                    routed++;
                    if (straight > 1f)
                        worstRatio = Mathf.Max(worstRatio, gps.RouteLengthMeters / straight);
                }
            }
            Check(routed == customers.Count,
                "GPS road route restaurant->every customer (" + routed + "/"
                + customers.Count + ", worst detour x" + worstRatio.ToString("0.00") + ")");

            // Minimap data exposure.
            var buffer = new Vector2[512];
            int copied = gps.CopyRoutePointsXZ(buffer);
            Check(copied == Mathf.Min(buffer.Length, gps.RoutePoints.Count) && copied >= 2,
                "GPS minimap route data (" + copied + " points)");

            // Reroute from a deviated start.
            int reroutesBefore = gps.RerouteCount;
            Vector3 deviated = restaurant.InteractPosition + new Vector3(35f, 0f, -35f);
            bool rerouted = gps.ComputeRoute(deviated, customers[0].InteractPosition, true);
            Check(rerouted && gps.HasRoadRoute && !gps.IsFallbackRoute
                && gps.RerouteCount == reroutesBefore + 1,
                "GPS reroute from deviated position");

            // Straight fallback when no graph exists.
            var fallbackGps = Make<GpsGuide>("GpsFallback");
            fallbackGps.autoDiscoverLaneNodes = false;
            fallbackGps.laneNodes = new List<LaneNode>();
            bool fallbackRoad = fallbackGps.ComputeRoute(
                Vector3.zero, new Vector3(50f, 0f, 30f), false);
            Check(!fallbackRoad && fallbackGps.IsFallbackRoute
                && fallbackGps.RoutePoints.Count >= 2
                && fallbackGps.RouteLengthMeters > 50f,
                "GPS straight fallback without graph");

            gps.ClearRoute();
        }

        static void CameraAcceptance()
        {
            var rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>();
            Check(rig != null, "camera rig present");
            if (rig == null) return;

            string detail;
            Check(rig.IsFramingWithinSpec(out detail),
                "camera framing spec (" + detail + ")");

            Vector3 desired = rig.ComputeDesiredPosition(Vector3.zero, 0f);
            float dist = desired.magnitude;
            Check(dist >= 5.8f && dist <= 7.4f && desired.y >= 3.5f
                && desired.y <= 4.5f && desired.z < 0f,
                "camera desired pose behind/above courier (dist "
                + dist.ToString("0.0") + "m height " + desired.y.ToString("0.0") + "m)");

            Vector3 savedPos = rig.transform.position;
            Quaternion savedRot = rig.transform.rotation;
            rig.SetMenuShowcase(null);
            bool showcase = rig.Mode == CameraRig.CameraMode.MenuShowcase && rig.IsShowcase;
            rig.SetGarageOrbit(null);
            bool garage = rig.Mode == CameraRig.CameraMode.GarageOrbit;
            rig.SetFollowMode();
            Check(showcase && garage && rig.Mode == CameraRig.CameraMode.Follow,
                "camera menu/garage/follow modes");
            rig.transform.position = savedPos;
            rig.transform.rotation = savedRot;

            bool savedReduced = rig.reducedMotion;
            rig.reducedMotion = true;
            rig.Shake(1f); // must be a no-op under reduced motion (no throw)
            Check(rig.IsReducedMotionActive, "camera reduced-motion respected");
            rig.reducedMotion = savedReduced;
        }

        static void AudioAcceptance()
        {
            var audio = UnityEngine.Object.FindFirstObjectByType<AudioManager>();
            Check(audio != null, "audio manager present");
            if (audio == null) return;
            bool wasInitialized = audio.IsInitialized;
            float savedMusic = audio.musicVolume;
            audio.EnsureInitialized();

            int present = 0;
            float worstPeak = 0f;
            foreach (string cue in AudioManager.RequiredCues)
            {
                if (!audio.HasCue(cue)) continue;
                present++;
                worstPeak = Mathf.Max(worstPeak, audio.GetClipPeak(cue));
            }
            Check(present == AudioManager.RequiredCues.Length,
                "audio cue inventory (" + present + "/"
                + AudioManager.RequiredCues.Length + ")");
            Check(worstPeak > 0f && worstPeak <= 0.95f,
                "audio peaks limited (worst " + worstPeak.ToString("0.00") + ")");

            audio.SetMusicState("delivery");
            bool delivery = audio.MusicState == "delivery";
            audio.SetDeadlineUrgency(0.8f);
            audio.SetMusicState("garage");
            bool garage = audio.MusicState == "garage";
            audio.SetMusicState("menu");
            Check(delivery && garage && audio.MusicState == "menu",
                "audio music states delivery/garage/menu");
            audio.SetDeadlineUrgency(-1f);

            audio.SetVolumes(new SaveData
            {
                musicVolume = 0.5f, sfxVolume = 0.4f, vehicleVolume = 0.3f,
                environmentVolume = 0.2f, voiceVolume = 0.1f
            });
            Check(Mathf.Approximately(audio.musicVolume, 0.5f)
                && Mathf.Approximately(audio.sfxVolume, 0.4f)
                && Mathf.Approximately(audio.vehicleVolume, 0.3f)
                && Mathf.Approximately(audio.environmentVolume, 0.2f)
                && Mathf.Approximately(audio.voiceVolume, 0.1f),
                "audio volume fields respected");
            audio.musicVolume = savedMusic;

            if (!wasInitialized) audio.ReleaseSynthesizedForTest();
        }

        static void VfxAcceptance()
        {
            var vfx = UnityEngine.Object.FindFirstObjectByType<VfxManager>();
            Check(vfx != null, "VFX manager present");
            if (vfx == null) return;
            string[] effects =
            {
                "confetti", "coins", "warning", "dust", "sparkle", "pickupRing",
                "pickup", "delivery", "violation", "levelup", "beaconPulse",
                "buttonSparkle", "speedDust", "speedLines", "coinFly"
            };
            int present = 0;
            foreach (string effect in effects)
                if (vfx.HasEffect(effect)) present++;
            Check(present == effects.Length,
                "VFX effect inventory (" + present + "/" + effects.Length + ")");
            Check(vfx.maxActiveEffects > 0 && vfx.maxParticlesPerEffect > 0
                && vfx.maxParticlesPerEffect <= 200,
                "VFX particle caps (" + vfx.maxActiveEffects + " systems, "
                + vfx.maxParticlesPerEffect + " particles)");
        }
    }
}
