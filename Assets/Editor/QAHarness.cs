using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeliveryLife.EditorTools
{
    /// <summary>Pure-logic QA per CONTRACTS. Uses a temp save file, restored after.</summary>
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

        [MenuItem("Delivery Life/Run QA Harness")]
        public static void Run()
        {
            passed = 0; failed = 0; failures.Clear(); tempObjects.Clear();
            string tempSave = Path.Combine(Path.GetTempPath(),
                "deliverylife_qa_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var cfg = ScriptableObject.CreateInstance<GameConfig>();

                // 1. Clean on-time settlement = 120+25+20 = 165, XP 50.
                var clean = SettlementCalculator.Calculate(cfg, new List<ViolationRecord>(), true, false);
                Check(clean.netPayout == 165 && clean.xp == 50,
                    "settlement clean on-time 165 (got " + clean.netPayout + ")");

                // 2. One red light (dedup) on-time = 120+25-20 = 125, exactly one fine.
                var tracker = Make<ViolationTracker>("Tracker");
                tracker.config = cfg;
                tracker.BeginOrder();
                tracker.Tracking = true;
                tracker.Record(ViolationType.RedLight);
                tracker.Record(ViolationType.RedLight); // within cooldown -> dedup
                Check(tracker.CurrentOrderViolations.Count == 1,
                    "red-light dedup one fine (count=" + tracker.CurrentOrderViolations.Count + ")");
                var red = SettlementCalculator.Calculate(cfg, tracker.CurrentOrderViolations, true, false);
                Check(red.netPayout == 125 && red.fines.Count == 1,
                    "settlement red-light 125 (got " + red.netPayout + ")");

                // 3. Floor at 0 with heavy fines; late loses on-time bonus.
                var many = new List<ViolationRecord>();
                for (int i = 0; i < 10; i++)
                    many.Add(new ViolationRecord(ViolationType.Collision, 30, i));
                var floored = SettlementCalculator.Calculate(cfg, many, true, false);
                Check(floored.netPayout == 0, "settlement floor 0 (got " + floored.netPayout + ")");
                var late = SettlementCalculator.Calculate(cfg, new List<ViolationRecord>(), false, false);
                Check(late.netPayout == 140, "settlement late clean 140 (got " + late.netPayout + ")");

                // 4. Failed = 0 payout, 0 XP.
                var failedResult = SettlementCalculator.Calculate(cfg, new List<ViolationRecord>(), true, true);
                Check(failedResult.netPayout == 0 && failedResult.xp == 0, "settlement failed zero");

                // Economy + save rig on a temp file.
                var save = Make<SaveService>("Save");
                save.savePathOverride = tempSave;
                save.Data = new SaveData { cash = 100, level = 5 };
                var economy = Make<EconomyService>("Economy");
                economy.config = cfg;
                economy.save = save;

                // 5. Purchase with insufficient funds.
                var ebike = ScriptableObject.CreateInstance<VehicleConfig>();
                ebike.type = VehicleType.EBike; ebike.displayName = "E-Bike";
                ebike.price = 1500; ebike.requiredLevel = 2;
                bool bought = economy.TryBuyVehicle(ebike);
                Check(!bought && save.Data.cash == 100 && !economy.OwnsVehicle(VehicleType.EBike),
                    "purchase insufficient funds rejected");

                // 6. Successful purchase persists through save/load roundtrip.
                save.Data.cash = 5000;
                bought = economy.TryBuyVehicle(ebike);
                Check(bought && economy.OwnsVehicle(VehicleType.EBike) && save.Data.cash == 3500,
                    "purchase success + spend");
                save.Save();
                var save2 = Make<SaveService>("Save2");
                save2.savePathOverride = tempSave;
                save2.Load();
                Check(save2.Data.cash == 3500 && save2.Data.ownedVehicles.Contains("EBike"),
                    "save roundtrip preserves purchase");

                // 7. Anti-duplicate settlement.
                var order = new Order
                {
                    id = "qa-order-1", state = OrderState.TravelingToCustomer,
                    deadlineSeconds = 120f, timeRemaining = 60f,
                    violations = new List<ViolationRecord>()
                };
                int cashBefore = save.Data.cash;
                var first = economy.SettleOrder(order, true, false);
                var second = economy.SettleOrder(order, true, false);
                Check(first.netPayout == 165 && second.netPayout == 0 &&
                      save.Data.cash == cashBefore + 165,
                    "anti-duplicate settle pays once");

                // 8. Passive income cap: 2 employees, 100h elapsed -> capped 8h.
                save.Data.employees = 2;
                save.Data.lastSavedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 100 * 3600;
                int passive = economy.CollectPassiveIncome();
                int expectedPassive = 2 * (90 - 35) * 8;
                Check(passive == expectedPassive,
                    "passive cap 8h = " + expectedPassive + " (got " + passive + ")");
                int passiveAgain = economy.CollectPassiveIncome();
                Check(passiveAgain == 0, "passive not double-collected");

                // 9. Order expiry pays 0 (simulated via OrderManager fail path).
                var orders = Make<OrderManager>("Orders");
                orders.config = cfg;
                orders.economy = economy;
                orders.violations = tracker;
                orders.offersEnabled = false;
                cashBefore = save.Data.cash;
                orders.Current = new Order
                {
                    id = "qa-order-expire", state = OrderState.TravelingToPickup,
                    deadlineSeconds = 60f, timeRemaining = 0f,
                    violations = new List<ViolationRecord>()
                };
                var failMethod = typeof(OrderManager).GetMethod("FailCurrent",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                failMethod.Invoke(orders, new object[] { "Time expired!" });
                Check(orders.Current == null && orders.LastSettlement != null &&
                      orders.LastSettlement.netPayout == 0 && save.Data.cash == cashBefore,
                    "expiry settles zero");

                // 10. Pause freezes the order timer.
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

                // 11. Save migration v1 -> v2.
                string v1Path = tempSave + ".v1";
                File.WriteAllText(v1Path,
                    "{\"version\":1,\"playerName\":\"Old\",\"cash\":777,\"xp\":10,\"level\":1}");
                var save3 = Make<SaveService>("Save3");
                save3.savePathOverride = v1Path;
                save3.Load();
                Check(save3.Data.version == SaveData.CurrentVersion && save3.Data.cash == 777 &&
                      save3.Data.ownedVehicles.Contains("Bicycle") &&
                      save3.Data.musicVolume > 0f && save3.Data.outfit == "Default",
                    "migration v1->v2 fills defaults");
                try { File.Delete(v1Path); } catch { }

                // 12. Signal mutual exclusion across the full cycle.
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

                // 13. Deadline bounds.
                Check(Mathf.Approximately(OrderManager.ComputeDeadline(0f, 1.6f), 60f) &&
                      Mathf.Approximately(OrderManager.ComputeDeadline(100000f, 1.6f), 300f) &&
                      OrderManager.ComputeDeadline(200f, 1.6f) > 60f &&
                      OrderManager.ComputeDeadline(200f, 1.6f) < 300f,
                    "deadline bounds [60,300]");

                // 14. Lane graph reachability (BFS) in the authored scene.
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneBuilder.ScenePath) != null)
                {
                    EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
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
                }
                else
                {
                    Check(false, "lane graph BFS (scene missing)");
                }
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
            Debug.Log("[Harness] HARNESS " + (failed == 0 ? "PASS" : "FAIL") +
                      " " + passed + "/" + (passed + failed));
            if (failures.Count > 0)
                Debug.LogError("[Harness] failures: " + string.Join("; ", failures));
            if (Application.isBatchMode) EditorApplication.Exit(failed == 0 ? 0 : 1);
        }
    }
}
