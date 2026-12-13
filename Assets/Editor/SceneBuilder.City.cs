using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeliveryLife.EditorTools
{
    public static partial class SceneBuilder
    {
        static readonly float[] Avenues = { -66f, -22f, 22f, 66f };

        // Player spawn + menu/garage showcase focus. Tall dressing (trees,
        // street lamps) is skipped inside this radius so the menu orbit
        // (9m) and follow-camera start are never filled by a trunk/canopy
        // (a TreePine at (29.3,-45.8) sat 5.1m from spawn and filled the
        // right third of every menu/screen capture). Low props (planters,
        // benches, bins, banner) stay; density elsewhere is unchanged.
        static readonly Vector3 PlayerSpawnPos = new Vector3(24.5f, 0.6f, -44f);
        const float SpawnClearRadius = 14f;

        static bool InSpawnClearance(Vector3 worldPos)
        {
            float dx = worldPos.x - PlayerSpawnPos.x;
            float dz = worldPos.z - PlayerSpawnPos.z;
            return dx * dx + dz * dz < SpawnClearRadius * SpawnClearRadius;
        }
        static readonly List<DeliveryPoint> restaurantPoints = new List<DeliveryPoint>();
        static readonly List<DeliveryPoint> customerPoints = new List<DeliveryPoint>();
        static readonly List<LaneNode> allLaneNodes = new List<LaneNode>();
        static readonly List<LaneNode> spawnLaneNodes = new List<LaneNode>();
        static readonly List<Transform> sidewalkRouteParents = new List<Transform>();
        static readonly List<StopLineZone> stopZones = new List<StopLineZone>();
        static readonly List<SidewalkZone> sidewalkZones = new List<SidewalkZone>();
        static readonly List<ParkingZone> parkingZones = new List<ParkingZone>();
        static readonly Dictionary<string, TrafficLightController> intersections =
            new Dictionary<string, TrafficLightController>();

        static void BuildScene()
        {
            restaurantPoints.Clear(); customerPoints.Clear(); allLaneNodes.Clear();
            spawnLaneNodes.Clear(); sidewalkRouteParents.Clear(); stopZones.Clear();
            sidewalkZones.Clear(); parkingZones.Clear(); intersections.Clear();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var city = Empty(null, "City");
            BuildGroundAndRoads(city.transform);
            BuildIntersections(city.transform);
            BuildBlocks(city.transform);
            BuildLaneGraph(city.transform);
            BuildSidewalkRoutes(city.transform);
            BuildBoundary(city.transform);
            BuildDeliveryPoints(city.transform);
            BuildSliceDressing(city.transform); // ART POLISH (Workstream B)
            BuildEnvironmentDetailing(city.transform); // ENVIRONMENT detailing

            var player = BuildPlayer();
            BuildCamerasAndLights(player.transform);
            var services = BuildServices(player);
            var uiManager = BuildUi();
            WireServices(services, player, uiManager);
            OptimizeScene(city.transform); // reconstruction v1.1 perf pass

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[SceneBuilder] Scene saved: signals=" + intersections.Count +
                      " laneNodes=" + allLaneNodes.Count +
                      " restaurants=" + restaurantPoints.Count +
                      " customers=" + customerPoints.Count +
                      " stopZones=" + stopZones.Count +
                      " sidewalkZones=" + sidewalkZones.Count +
                      " parkingZones=" + parkingZones.Count);
        }

        // ---------------------------------------------------------- roads
        static void BuildGroundAndRoads(Transform city)
        {
            var ground = Box(city, "Ground", M("Grass"), new Vector3(0f, -0.25f, 0f),
                new Vector3(190f, 0.5f, 190f), 0f, true);
            SetStatic(ground);
            var roads = Empty(city, "Roads");
            foreach (float a in Avenues)
            {
                SetStatic(Box(roads.transform, "AvenueNS", M("Asphalt"),
                    new Vector3(a, 0.03f, 0f), new Vector3(10f, 0.06f, 190f), 0f, true));
                SetStatic(Box(roads.transform, "AvenueEW", M("Asphalt"),
                    new Vector3(0f, 0.04f, a), new Vector3(190f, 0.06f, 10f), 0f, true));
            }
            // Sidewalk segments (between intersections) + sidewalk violation zones.
            float[] segCenters = { -83f, -44f, 0f, 44f, 83f };
            float[] segLengths = { 24f, 34f, 34f, 34f, 24f };
            var walks = Empty(city, "Sidewalks");
            foreach (float a in Avenues)
            {
                for (int s = 0; s < segCenters.Length; s++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float off = side * 6.5f;
                        SetStatic(Box(walks.transform, "SidewalkNS", M("Sidewalk"),
                            new Vector3(a + off, 0.09f, segCenters[s]),
                            new Vector3(3f, 0.18f, segLengths[s]), 0f, true));
                        SetStatic(Box(walks.transform, "SidewalkEW", M("Sidewalk"),
                            new Vector3(segCenters[s], 0.09f, a + off),
                            new Vector3(segLengths[s], 0.18f, 3f), 0f, true));
                        AddZone<SidewalkZone>(walks.transform, "SidewalkZone",
                            new Vector3(a + off, 1f, segCenters[s]),
                            new Vector3(3f, 2f, segLengths[s]), sidewalkZones);
                        AddZone<SidewalkZone>(walks.transform, "SidewalkZone",
                            new Vector3(segCenters[s], 1f, a + off),
                            new Vector3(segLengths[s], 2f, 3f), sidewalkZones);
                    }
                }
            }
            // Lane dashes (skip intersections).
            var dashes = Empty(city, "LaneMarkings");
            foreach (float a in Avenues)
            {
                for (float t = -91f; t <= 91f; t += 7f)
                {
                    bool nearCross = false;
                    foreach (float c in Avenues) if (Mathf.Abs(t - c) < 8f) nearCross = true;
                    if (nearCross) continue;
                    SetStatic(Box(dashes.transform, "Dash", M("RoadLine"),
                        new Vector3(a, 0.08f, t), new Vector3(0.28f, 0.02f, 3f)));
                    SetStatic(Box(dashes.transform, "Dash", M("RoadLine"),
                        new Vector3(t, 0.09f, a), new Vector3(3f, 0.02f, 0.28f)));
                }
            }
            // Crosswalks at every intersection, 4 sides x 4 stripes.
            foreach (float x in Avenues)
                foreach (float z in Avenues)
                    for (int side = 0; side < 4; side++)
                        for (int i = 0; i < 4; i++)
                        {
                            float o = -3.6f + i * 2.4f;
                            Vector3 pos; Vector3 size;
                            if (side == 0) { pos = new Vector3(x + o, 0.08f, z - 6.2f); size = new Vector3(1.4f, 0.02f, 2.2f); }
                            else if (side == 1) { pos = new Vector3(x + o, 0.08f, z + 6.2f); size = new Vector3(1.4f, 0.02f, 2.2f); }
                            else if (side == 2) { pos = new Vector3(x - 6.2f, 0.09f, z + o); size = new Vector3(2.2f, 0.02f, 1.4f); }
                            else { pos = new Vector3(x + 6.2f, 0.09f, z + o); size = new Vector3(2.2f, 0.02f, 1.4f); }
                            SetStatic(Box(dashes.transform, "Crosswalk", M("Crosswalk"), pos, size));
                        }
            // Street lamps + trees along sidewalks.
            var props = Empty(city, "StreetProps");
            foreach (float a in Avenues)
            {
                for (float t = -83f; t <= 84f; t += 22f)
                {
                    bool nearCross = false;
                    foreach (float c in Avenues) if (Mathf.Abs(t - c) < 10f) nearCross = true;
                    if (nearCross) continue;
                    var lampPos = new Vector3(a + 7.4f, 0.18f, t);
                    if (!InSpawnClearance(lampPos))
                        SetStatic(InstantiatePrefab("StreetLamp", props.transform,
                            lampPos, -90f));
                    var lamp2Pos = new Vector3(t, 0.18f, a - 7.4f);
                    if (!InSpawnClearance(lamp2Pos))
                        SetStatic(InstantiatePrefab("StreetLamp", props.transform,
                            lamp2Pos, 180f));
                }
            }
        }

        static T AddZone<T>(Transform parent, string name, Vector3 pos, Vector3 size, List<T> collect)
            where T : Component
        {
            var go = Empty(parent, name, pos);
            var col = go.AddComponent<BoxCollider>();
            col.size = size;
            col.isTrigger = true;
            var comp = go.AddComponent<T>();
            if (collect != null) collect.Add(comp);
            return comp;
        }

        // ---------------------------------------------------------- intersections
        static string Key(float x, float z) { return x + "," + z; }

        static void BuildIntersections(Transform city)
        {
            var root = Empty(city, "Intersections");
            for (int i = 0; i < Avenues.Length; i++)
                for (int j = 0; j < Avenues.Length; j++)
                {
                    float x = Avenues[i], z = Avenues[j];
                    var go = Empty(root.transform, "Intersection_" + x + "_" + z, new Vector3(x, 0f, z));
                    var ctrl = go.AddComponent<TrafficLightController>();
                    ctrl.phaseOffset = ((i + j) % 2) * 11f; // green-wave offset
                    intersections[Key(x, z)] = ctrl;

                    // 4 corner poles: NE/SW serve NS traffic, NW/SE serve EW.
                    AddSignalPole(go.transform, ctrl, true, new Vector3(6.6f, 0.18f, 6.6f), 180f);
                    AddSignalPole(go.transform, ctrl, true, new Vector3(-6.6f, 0.18f, -6.6f), 0f);
                    AddSignalPole(go.transform, ctrl, false, new Vector3(-6.6f, 0.18f, 6.6f), 90f);
                    AddSignalPole(go.transform, ctrl, false, new Vector3(6.6f, 0.18f, -6.6f), -90f);

                    // Stop-line zones on each entry lane.
                    AddStopZone(go.transform, ctrl, 0, new Vector3(2.5f, 1f, -7f), new Vector3(5f, 2f, 2f));
                    AddStopZone(go.transform, ctrl, 0, new Vector3(-2.5f, 1f, 7f), new Vector3(5f, 2f, 2f));
                    AddStopZone(go.transform, ctrl, 1, new Vector3(-7f, 1f, -2.5f), new Vector3(2f, 2f, 5f));
                    AddStopZone(go.transform, ctrl, 1, new Vector3(7f, 1f, 2.5f), new Vector3(2f, 2f, 5f));

                    // Lane-direction zones through the junction approaches.
                    AddLaneZone(go.transform, new Vector3(2.5f, 1f, -12f), new Vector3(5f, 2f, 10f), Vector3.forward);
                    AddLaneZone(go.transform, new Vector3(-2.5f, 1f, 12f), new Vector3(5f, 2f, 10f), Vector3.back);
                    AddLaneZone(go.transform, new Vector3(-12f, 1f, -2.5f), new Vector3(10f, 2f, 5f), Vector3.right);
                    AddLaneZone(go.transform, new Vector3(12f, 1f, 2.5f), new Vector3(10f, 2f, 5f), Vector3.left);
                }
        }

        static void AddSignalPole(Transform parent, TrafficLightController ctrl, bool ns,
            Vector3 pos, float rotY)
        {
            var pole = InstantiatePrefab("TrafficLight", parent, pos, rotY);
            SetStatic(pole);
            var list = ns ? ctrl.nsLamps : ctrl.ewLamps;
            foreach (string lampName in new[] { "LampR", "LampA", "LampG" })
            {
                var t = FindDeep(pole.transform, lampName);
                if (t != null) list.Add(t.GetComponent<Renderer>());
            }
        }

        static void AddStopZone(Transform parent, TrafficLightController ctrl, int approach,
            Vector3 pos, Vector3 size)
        {
            var zone = AddZone<StopLineZone>(parent, "StopLineZone", pos, size, stopZones);
            zone.light = ctrl;
            zone.approachIndex = approach;
        }

        static void AddLaneZone(Transform parent, Vector3 pos, Vector3 size, Vector3 direction)
        {
            var zone = AddZone<LaneZone>(parent, "LaneZone", pos, size, null);
            zone.direction = direction;
        }

        // ---------------------------------------------------------- blocks
        static void BuildBlocks(Transform city)
        {
            var root = Empty(city, "Blocks");
            // Block intervals between sidewalk corridors (avenue +-8).
            float[,] intervals = { { -95f, -74f }, { -58f, -30f }, { -14f, 14f }, { 30f, 58f }, { 74f, 95f } };
            // ENVIRONMENT: wider building variety — authored variants plus
            // Kenney CC0 suburban/commercial blocks (docs/ASSET_CREDITS.md).
            string[] pool = { "House", "HouseBlue", "Apartment", "ApartmentMint", "Shop",
                              "OfficeBlock", "TowerLavender", "KenneyHouseA", "KenneyShopA",
                              "ApartmentCoral", "HouseButter", "KenneyHouseF", "KenneyBlockF",
                              "ApartmentSage", "ShopBakery", "KenneyHouseK", "OfficeSlate",
                              "KenneyShopE", "HouseRose", "KenneyBlockI", "KenneyHouseT",
                              "KenneyBlockL", "KenneyHouseH", "KenneyTowerB", "KenneyShopC",
                              "KenneyBlockM", "KenneyHouseB", "KenneyHouseD", "KenneyTowerD" };
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 5; j++)
                {
                    float x0 = intervals[i, 0], x1 = intervals[i, 1];
                    float z0 = intervals[j, 0], z1 = intervals[j, 1];
                    float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
                    var block = Empty(root.transform, "Block_" + i + "_" + j, new Vector3(cx, 0f, cz));

                    if (i == 2 && j == 3) { BuildPark(block.transform); continue; }
                    if (i == 1 && j == 1) { BuildParkingLot(block.transform, true); continue; }
                    if (i == 3 && j == 1) { BuildParkingLot(block.transform, false); continue; }

                    // Paved block base.
                    SetStatic(Box(block.transform, "BlockBase", M("Sidewalk"),
                        new Vector3(0f, 0.06f, 0f),
                        new Vector3(x1 - x0 - 1f, 0.12f, z1 - z0 - 1f), 0f, true));

                    float[] offs = (x1 - x0) > 24f ? new[] { -7f, 7f } : new[] { -5.2f, 5.2f };
                    for (int a = 0; a < 2; a++)
                        for (int b = 0; b < 2; b++)
                        {
                            int pick = Mathf.Abs(i * 7 + j * 13 + a * 3 + b * 5) % pool.Length;
                            string prefab = pool[pick];
                            // Special landmarks replace one slot.
                            if (i == 3 && j == 2 && a == 0 && b == 0) prefab = "Headquarters";
                            if (i == 1 && j == 2 && a == 1 && b == 0) prefab = "Garage";
                            if (i == 2 && j == 1 && a == 0 && b == 1) prefab = "RestaurantPizza";
                            if (i == 3 && j == 3 && a == 1 && b == 1) prefab = "RestaurantBurger";
                            // ART POLISH: hero customer house beside the first
                            // customer point (Maria, x=15.5 sidewalk).
                            if (i == 2 && j == 1 && a == 1 && b == 1) prefab = "CustomerHouse";
                            float rotY = (a == 0 ? 90f : -90f); // face nearest vertical avenue
                            if ((i + j + a + b) % 3 == 0) rotY = b == 0 ? 180f : 0f;
                            // Hero fronts must face their delivery points:
                            // restaurants face +Z (north sidewalk), the
                            // customer house faces +X (avenue x=22).
                            if (prefab == "RestaurantPizza" || prefab == "RestaurantBurger") rotY = 0f;
                            if (prefab == "CustomerHouse") rotY = 90f;
                            var inst = InstantiatePrefab(prefab, block.transform,
                                new Vector3(offs[a], 0.12f, offs[b]), rotY);
                            SetStatic(inst);
                        }
                    // Corner trees / benches / bins (trees respect the
                    // spawn clearance; world pos = block centre + local).
                    var treeLocal = new Vector3(x0 - cx + 2.2f, 0.12f, z0 - cz + 2.2f);
                    if (!InSpawnClearance(new Vector3(cx + treeLocal.x, 0f, cz + treeLocal.z)))
                        SetStatic(InstantiatePrefab("Tree", block.transform, treeLocal));
                    var tree2Local = new Vector3(x1 - cx - 2.2f, 0.12f, z1 - cz - 2.2f);
                    if (!InSpawnClearance(new Vector3(cx + tree2Local.x, 0f, cz + tree2Local.z)))
                        SetStatic(InstantiatePrefab("Tree", block.transform, tree2Local));
                    var bench = InstantiatePrefab("Bench", block.transform,
                        new Vector3(0f, 0.12f, z0 - cz + 1.6f), 0f);
                    SetStatic(bench);
                    var bin = InstantiatePrefab("TrashBin", block.transform,
                        new Vector3(1.8f, 0.12f, z0 - cz + 1.6f));
                    SetStatic(bin);
                }
        }

        static void BuildPark(Transform block)
        {
            SetStatic(Box(block, "ParkGrass", M("GrassDark"), new Vector3(0f, 0.06f, 0f),
                new Vector3(27f, 0.12f, 27f), 0f, true));
            SetStatic(Box(block, "ParkPathNS", M("ParkPath"), new Vector3(0f, 0.14f, 0f),
                new Vector3(3f, 0.05f, 27f)));
            SetStatic(Box(block, "ParkPathEW", M("ParkPath"), new Vector3(0f, 0.15f, 0f),
                new Vector3(27f, 0.05f, 3f)));
            // ART POLISH: lathe fountain with rim, upper bowl and spouts.
            Geo(block, "FountainBasin", MeshFactory.Lathe("fountainbasin", new[]
            {
                new Vector2(3.35f, 0f), new Vector2(3.3f, 0.35f), new Vector2(3.05f, 0.8f),
                new Vector2(3.2f, 0.95f),
            }, 30), M("PathStone"), Vector3.zero, default(Vector3), default(Vector3), true);
            Geo(block, "FountainRim", MeshFactory.TorusX(3.12f, 0.14f, 36, 10), M("SoftWhite"),
                new Vector3(0f, 0.95f, 0f), new Vector3(0f, 0f, 90f));
            Geo(block, "FountainWater", MeshFactory.Disc(2.95f, 32), M("Water"),
                new Vector3(0f, 0.88f, 0f), new Vector3(-90f, 0f, 0f),
                default(Vector3), false, false);
            Geo(block, "FountainPillar", MeshFactory.Lathe("fountainpillar", new[]
            {
                new Vector2(0.55f, 0f), new Vector2(0.34f, 0.3f), new Vector2(0.26f, 1.1f),
                new Vector2(0.4f, 1.45f),
            }, 18), M("PathStone"), new Vector3(0f, 0.8f, 0f));
            Geo(block, "FountainBowl", MeshFactory.Lathe("fountainbowl", new[]
            {
                new Vector2(0.25f, 0f), new Vector2(1.05f, 0.18f), new Vector2(1.3f, 0.42f),
            }, 24), M("SoftWhite"), new Vector3(0f, 2.15f, 0f));
            Geo(block, "FountainBowlWater", MeshFactory.Disc(1.12f, 26), M("Water"),
                new Vector3(0f, 2.5f, 0f), new Vector3(-90f, 0f, 0f),
                default(Vector3), false, false);
            Ell(block, "FountainOrb", M("Water"), new Vector3(0f, 2.95f, 0f),
                new Vector3(0.34f, 0.42f, 0.34f));
            var spouts = new MergeSet();
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                spouts.Add("Water", MeshFactory.Tube("fountainspout" + i, new[]
                {
                    dir * 0.25f + new Vector3(0f, 2.95f, 0f),
                    dir * 1.05f + new Vector3(0f, 2.72f, 0f),
                    dir * 1.55f + new Vector3(0f, 1.9f, 0f),
                    dir * 1.85f + new Vector3(0f, 0.95f, 0f),
                }, 0.045f, 0.06f, 8), Vector3.zero);
            }
            spouts.Build(block, "Fountain_spouts", false);
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                {
                    if (a == 0 && b == 0) continue;
                    var tree = InstantiatePrefab("Tree", block,
                        new Vector3(a * 9.5f, 0.12f, b * 9.5f), (a + b) * 40f);
                    SetStatic(tree);
                    var bench = InstantiatePrefab("Bench", block,
                        new Vector3(a * 5.5f, 0.12f, b * 5.5f), a * 90f);
                    SetStatic(bench);
                }
            var sign = InstantiatePrefab("SignPost", block, new Vector3(3f, 0.12f, -12f), 0f);
            SetStatic(sign);
        }

        static void BuildParkingLot(Transform block, bool withZone)
        {
            SetStatic(Box(block, "ParkingPad", M("Parking"), new Vector3(0f, 0.07f, 0f),
                new Vector3(26f, 0.14f, 26f), 0f, true));
            for (int i = 0; i < 6; i++)
            {
                float x = -11f + i * 4.4f;
                SetStatic(Box(block, "BayLine", M("Crosswalk"), new Vector3(x, 0.16f, -8f),
                    new Vector3(0.22f, 0.02f, 6f)));
                SetStatic(Box(block, "BayLine", M("Crosswalk"), new Vector3(x, 0.16f, 8f),
                    new Vector3(0.22f, 0.02f, 6f)));
            }
            string[] cars = { "NpcCarRed", "NpcCarBlue", "NpcCarGreen", "NpcCarYellow" };
            for (int i = 0; i < 4; i++)
            {
                var car = InstantiatePrefab(cars[i], block,
                    new Vector3(-8.8f + i * 5.6f, 0.14f, i % 2 == 0 ? -8f : 8f),
                    i % 2 == 0 ? 0f : 180f);
                var npc = car.GetComponent<NpcCar>();
                if (npc != null) npc.enabled = false; // parked, not traffic
                SetStatic(car);
            }
            var lamp = InstantiatePrefab("StreetLamp", block, new Vector3(11f, 0.14f, 0f), -90f);
            SetStatic(lamp);
            if (withZone)
                AddZone<ParkingZone>(block, "ParkingZone", new Vector3(0f, 1f, 0f),
                    new Vector3(26f, 2f, 26f), parkingZones);
            else
                AddZone<ParkingZone>(block, "ParkingZone", new Vector3(0f, 1f, 0f),
                    new Vector3(26f, 2f, 26f), parkingZones);
        }

        static void BuildBoundary(Transform city)
        {
            var root = Empty(city, "Boundary");
            for (int s = -1; s <= 1; s += 2)
            {
                var hedgeNS = RBox(root.transform, "Hedge", M("Hedge"),
                    new Vector3(s * 94f, 1.1f, 0f), new Vector3(2.2f, 2.2f, 190f), 0.95f,
                    default(Vector3), true);
                SetStatic(hedgeNS);
                var hedgeEW = RBox(root.transform, "Hedge", M("Hedge"),
                    new Vector3(0f, 1.1f, s * 94f), new Vector3(190f, 2.2f, 2.2f), 0.95f,
                    default(Vector3), true);
                SetStatic(hedgeEW);
                // Tree row just inside the hedge softens the city edge.
                for (float t = -84f; t <= 84f; t += 24f)
                {
                    string treeName = ((int)((t + 84f) / 24f) % 2 == 0) ? "Tree" : "TreePine";
                    var edgeTree = InstantiatePrefab(treeName, root.transform,
                        new Vector3(s * 90.5f, 0f, t), t * 3f);
                    SetStatic(edgeTree);
                    var edgeTree2 = InstantiatePrefab(treeName, root.transform,
                        new Vector3(t, 0f, s * 90.5f), t * -2f);
                    SetStatic(edgeTree2);
                }
                // Invisible safety walls just inside the hedge.
                var wallNS = Empty(root.transform, "Wall", new Vector3(s * 92.5f, 2f, 0f));
                var c1 = wallNS.AddComponent<BoxCollider>(); c1.size = new Vector3(1f, 6f, 190f);
                var wallEW = Empty(root.transform, "Wall", new Vector3(0f, 2f, s * 92.5f));
                var c2 = wallEW.AddComponent<BoxCollider>(); c2.size = new Vector3(190f, 6f, 1f);
            }
            foreach (float x in new[] { -94f, 94f })
                foreach (float z in new[] { -94f, 94f })
                {
                    var tree = InstantiatePrefab("Tree", root.transform, new Vector3(x, 0f, z));
                    SetStatic(tree);
                }
        }

        // ---------------------------------------------------------- lane graph
        // Directed lanes: vertical avenue A northbound lane x=A+2.5, southbound x=A-2.5;
        // horizontal avenue B eastbound lane z=B-2.5, westbound z=B+2.5 (right-hand traffic).
        static void BuildLaneGraph(Transform city)
        {
            var root = Empty(city, "LaneGraph");
            float[] coords = { -88f, -74f, -58f, -44f, -30f, -14f, 0f, 14f, 30f, 44f, 58f, 74f, 88f };
            // key: "V|A|dir|coord" or "H|B|dir|coord" (dir +1/-1, coord = along-axis position)
            var map = new Dictionary<string, LaneNode>();

            foreach (float a in Avenues)
            {
                foreach (int dir in new[] { 1, -1 })
                {
                    float laneX = a + dir * 2.5f;
                    foreach (float c in coords)
                    {
                        var node = MakeLaneNode(root.transform,
                            new Vector3(laneX, 0.2f, c), "Lane_V_" + a + "_" + dir + "_" + c);
                        map["V|" + a + "|" + dir + "|" + c] = node;
                        // Stop-line node sits 8m before an intersection centre.
                        foreach (float cross in Avenues)
                            if (Mathf.Approximately(c, cross - dir * 8f))
                            {
                                node.isStopLine = true;
                                node.light = intersections[Key(a, cross)];
                                node.approachIndex = 0;
                            }
                    }
                    float laneZ = a - dir * 2.5f; // eastbound dir=+1 -> z=B-2.5
                    foreach (float c in coords)
                    {
                        var node = MakeLaneNode(root.transform,
                            new Vector3(c, 0.2f, laneZ), "Lane_H_" + a + "_" + dir + "_" + c);
                        map["H|" + a + "|" + dir + "|" + c] = node;
                        foreach (float cross in Avenues)
                            if (Mathf.Approximately(c, cross - dir * 8f))
                            {
                                node.isStopLine = true;
                                node.light = intersections[Key(cross, a)];
                                node.approachIndex = 1;
                            }
                    }
                }
            }

            // Sequential links along travel direction (wrap at city edge via U-turn link).
            foreach (float a in Avenues)
                foreach (int dir in new[] { 1, -1 })
                {
                    LinkSequence(map, "V", a, dir, coords);
                    LinkSequence(map, "H", a, dir, coords);
                }

            // Turn links at intersections: from each exit node (8m past centre)
            // to the entry-side nodes of the perpendicular lanes.
            foreach (float x in Avenues)
                foreach (float z in Avenues)
                {
                    // Northbound exit -> eastbound / westbound
                    AddTurn(map, "V|" + x + "|1|" + (z + 8f), "H|" + z + "|1|" + (x + 8f));
                    AddTurn(map, "V|" + x + "|1|" + (z + 8f), "H|" + z + "|-1|" + (x - 8f));
                    // Southbound exit
                    AddTurn(map, "V|" + x + "|-1|" + (z - 8f), "H|" + z + "|-1|" + (x - 8f));
                    AddTurn(map, "V|" + x + "|-1|" + (z - 8f), "H|" + z + "|1|" + (x + 8f));
                    // Eastbound exit
                    AddTurn(map, "H|" + z + "|1|" + (x + 8f), "V|" + x + "|-1|" + (z - 8f));
                    AddTurn(map, "H|" + z + "|1|" + (x + 8f), "V|" + x + "|1|" + (z + 8f));
                    // Westbound exit
                    AddTurn(map, "H|" + z + "|-1|" + (x - 8f), "V|" + x + "|1|" + (z + 8f));
                    AddTurn(map, "H|" + z + "|-1|" + (x - 8f), "V|" + x + "|-1|" + (z - 8f));
                }

            // Spawn nodes: mid-block nodes away from junctions.
            foreach (var kv in map)
            {
                string k = kv.Key;
                if (k.EndsWith("|-44") || k.EndsWith("|0") || k.EndsWith("|44"))
                    spawnLaneNodes.Add(kv.Value);
            }

            // Lane-direction zones along each directed segment between junctions.
            var zonesRoot = Empty(city, "LaneZones");
            float[] segCenters = { -83f, -44f, 0f, 44f, 83f };
            float[] segLengths = { 18f, 34f, 34f, 34f, 18f };
            foreach (float a in Avenues)
                for (int s = 0; s < segCenters.Length; s++)
                {
                    AddLaneZone(zonesRoot.transform, new Vector3(a + 2.5f, 1f, segCenters[s]),
                        new Vector3(5f, 2f, segLengths[s]), Vector3.forward);
                    AddLaneZone(zonesRoot.transform, new Vector3(a - 2.5f, 1f, segCenters[s]),
                        new Vector3(5f, 2f, segLengths[s]), Vector3.back);
                    AddLaneZone(zonesRoot.transform, new Vector3(segCenters[s], 1f, a - 2.5f),
                        new Vector3(segLengths[s], 2f, 5f), Vector3.right);
                    AddLaneZone(zonesRoot.transform, new Vector3(segCenters[s], 1f, a + 2.5f),
                        new Vector3(segLengths[s], 2f, 5f), Vector3.left);
                }
        }

        static LaneNode MakeLaneNode(Transform parent, Vector3 pos, string name)
        {
            var go = Empty(parent, name, pos);
            var node = go.AddComponent<LaneNode>();
            node.speedLimit = 8f;
            allLaneNodes.Add(node);
            return node;
        }

        static void LinkSequence(Dictionary<string, LaneNode> map, string orient, float avenue,
            int dir, float[] coords)
        {
            for (int i = 0; i < coords.Length; i++)
            {
                int j = dir > 0 ? i + 1 : i - 1;
                var from = map[orient + "|" + avenue + "|" + dir + "|" + coords[i]];
                if (j >= 0 && j < coords.Length)
                {
                    from.next.Add(map[orient + "|" + avenue + "|" + dir + "|" + coords[j]]);
                }
                else
                {
                    // Edge of city: U-turn onto the opposing lane of same avenue.
                    from.next.Add(map[orient + "|" + avenue + "|" + (-dir) + "|" + coords[i]]);
                }
            }
        }

        static void AddTurn(Dictionary<string, LaneNode> map, string fromKey, string toKey)
        {
            LaneNode from, to;
            if (map.TryGetValue(fromKey, out from) && map.TryGetValue(toKey, out to) &&
                !from.next.Contains(to))
                from.next.Add(to);
        }

        // ---------------------------------------------------------- sidewalk routes
        static void BuildSidewalkRoutes(Transform city)
        {
            var root = Empty(city, "SidewalkRoutes");
            // Loops around inner blocks on sidewalk centre lines (avenue +-6.5).
            float[][] loops =
            {
                new[] { -28.5f, -15.5f, 15.5f, 28.5f },   // around centre block (x0,z0,x1,z1) approx
                new[] { -72.5f, -59.5f, -15.5f, -28.5f },
                new[] { 15.5f, 28.5f, 59.5f, 72.5f },
                new[] { -28.5f, 15.5f, 15.5f, 59.5f },
                new[] { 15.5f, -72.5f, 59.5f, -28.5f },
                new[] { -72.5f, 15.5f, -28.5f, 59.5f },
                new[] { -15.5f, -72.5f, 28.5f, -28.5f },
                new[] { 28.5f, 15.5f, 72.5f, 59.5f },
            };
            for (int r = 0; r < loops.Length; r++)
            {
                float x0 = loops[r][0], z0 = loops[r][1], x1 = loops[r][2], z1 = loops[r][3];
                var route = Empty(root.transform, "SidewalkRoute_" + r);
                Vector3[] corners =
                {
                    new Vector3(x0, 0.2f, z0), new Vector3((x0 + x1) * 0.5f, 0.2f, z0),
                    new Vector3(x1, 0.2f, z0), new Vector3(x1, 0.2f, (z0 + z1) * 0.5f),
                    new Vector3(x1, 0.2f, z1), new Vector3((x0 + x1) * 0.5f, 0.2f, z1),
                    new Vector3(x0, 0.2f, z1), new Vector3(x0, 0.2f, (z0 + z1) * 0.5f),
                };
                for (int i = 0; i < corners.Length; i++)
                    Empty(route.transform, "Waypoint_" + i, corners[i]);
                sidewalkRouteParents.Add(route.transform);
            }
        }

        // ---------------------------------------------------------- delivery points
        static void BuildDeliveryPoints(Transform city)
        {
            var root = Empty(city, "DeliveryPoints");
            // Restaurants sit in blocks (2,1) and (3,3); points on the facing sidewalk.
            AddDeliveryPoint(root.transform, "Pizza Palace", true, new Vector3(-7f, 0.2f, -28.5f), "Warning");
            AddDeliveryPoint(root.transform, "Burger Barn", true, new Vector3(51f, 0.2f, 59.5f), "Gold");
            string[] names = { "Alex", "Maria", "Chen", "Priya", "Omar",
                               "Sofia", "Liam", "Nora", "Yusuf", "Emma" };
            Vector3[] spots =
            {
                new Vector3(-28.5f, 0.2f, -44f), new Vector3(15.5f, 0.2f, -44f),
                new Vector3(28.5f, 0.2f, 0f),    new Vector3(-15.5f, 0.2f, 15.5f),
                new Vector3(-59.5f, 0.2f, 28.5f), new Vector3(59.5f, 0.2f, -15.5f),
                new Vector3(-44f, 0.2f, -72.5f), new Vector3(44f, 0.2f, 72.5f),
                new Vector3(72.5f, 0.2f, 44f),   new Vector3(-72.5f, 0.2f, -44f),
            };
            for (int i = 0; i < names.Length; i++)
                AddDeliveryPoint(root.transform, names[i], false, spots[i], "Success");
        }

        static void AddDeliveryPoint(Transform parent, string pointName, bool isRestaurant,
            Vector3 pos, string discMat)
        {
            var go = Empty(parent, (isRestaurant ? "Restaurant_" : "Customer_") + pointName, pos);
            var point = go.AddComponent<DeliveryPoint>();
            point.pointName = pointName;
            point.isRestaurant = isRestaurant;
            point.districtId = "neighborhood";
            var interact = Empty(go.transform, "InteractPoint", Vector3.zero);
            point.interactPoint = interact.transform;
            // Ground ring + minimap disc (Minimap layer, hidden from main camera).
            Cyl(go.transform, "Ring", M(isRestaurant ? "MarkerGold" : "MarkerGreen"),
                new Vector3(0f, 0.12f, 0f), 1.6f, 0.24f);
            var disc = Cyl(go.transform, "MinimapDisc", M(discMat),
                new Vector3(0f, 18f, 0f), 2.6f, 0.3f);
            disc.layer = MinimapLayer;
            var sign = InstantiatePrefab("SignPost", go.transform, new Vector3(1.8f, 0f, 0f),
                isRestaurant ? 0f : 90f);
            SetStatic(sign);
            if (isRestaurant) restaurantPoints.Add(point);
            else customerPoints.Add(point);
        }

        // ---------------------------------------------------------- player / cameras
        static GameObject BuildPlayer()
        {
            var player = Empty(null, "Player", PlayerSpawnPos);
            player.tag = "Player";
            var rb = player.AddComponent<Rigidbody>();
            rb.mass = 90f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            var cap = player.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.9f, 0f);
            cap.radius = 0.45f;
            cap.height = 1.8f;
            // Frictionless: the arcade VehicleController sets velocity
            // directly; default ground friction (mu 0.6) cancels more
            // tangential velocity per physics step (0.118 m/s) than the
            // bicycle drive adds (0.08 m/s), so it could never move.
            // VehicleController.Awake re-asserts this at runtime.
            cap.sharedMaterial = new PhysicsMaterial("PlayerFrictionless")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };

            var visualRoot = Empty(player.transform, "VisualRoot", Vector3.zero);
            string[] types = { "Bicycle", "EBike", "Scooter", "Motorcycle", "Car", "Van", "Drone" };
            foreach (string t in types)
            {
                var visual = InstantiatePrefab("Vehicle" + t, visualRoot.transform, Vector3.zero);
                visual.name = t;
                visual.SetActive(t == "Bicycle");
            }
            // Seated anchor: hips (Body at courier-local y=0.92) land on the
            // bicycle saddle (y=1.0, z=-0.33) and shoulders come within arm
            // reach of the grips (x=+-0.28, y=1.09, z=0.37); the old
            // (0,0.2,-0.36) anchor put the grips ~0.69m from the shoulder,
            // beyond the 0.56m arm, so hands could never reach the bars.
            var courier = InstantiatePrefab("Courier", player.transform, new Vector3(0f, 0.08f, -0.28f));
            courier.name = "Courier";
            var courierAnim = courier.GetComponent<CourierAnimator>();

            vehicleController = player.AddComponent<VehicleController>();
            vehicleController.vehicles = new List<VehicleConfig>(vehicleConfigs);
            vehicleController.visualRoot = visualRoot.transform;
            vehicleController.rb = rb;
            vehicleController.courier = courierAnim;

            inputReader = player.AddComponent<InputReader>();
            inputReader.vehicle = vehicleController;

            var speed = player.AddComponent<SpeedMonitor>();
            speed.vehicle = vehicleController;
            speed.rb = rb;
            speed.config = gameConfig;

            var collision = player.AddComponent<CollisionReporter>();
            collision.vehicle = vehicleController;

            // Minimap marker above player (Minimap layer only).
            var disc = Cyl(player.transform, "MinimapDisc", M("Primary"),
                new Vector3(0f, 18f, 0f), 3f, 0.3f);
            disc.layer = MinimapLayer;
            var nose = Box(player.transform, "MinimapNose", M("Gold"),
                new Vector3(0f, 18f, 3.4f), new Vector3(1.2f, 0.3f, 2.2f));
            nose.layer = MinimapLayer;
            return player;
        }

        // ---------------------------------------------------------- cameras / lighting
        // ART POLISH (Workstream B): the old setup left the menu backdrop
        // dark/backlit — flat ambient is ignored by URP, the procedural sky
        // ground colour was near-black and there was no post volume. Now:
        // warm high sun from the south-west (camera looks north, so the
        // faces it sees are lit), skybox ambient with a bright warm ground
        // bounce, gentle fog, closer default camera framing, and a global
        // URP post volume (warm colour grade, subtle bloom/vignette).
        static void BuildCamerasAndLights(Transform player)
        {
            var rig = Empty(null, "CameraRig", player.position + new Vector3(0f, 4.0f, -5.6f));
            var cam = rig.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.25f;
            // City is 190 m + skyline ring; 260 m far + fog end 300 m
            // keeps the skyline while tightening depth precision.
            cam.farClipPlane = 260f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Hex("#9FD2F2");
            cam.cullingMask = ~(1 << MinimapLayer);
            var listener = rig.AddComponent<AudioListener>();
            var cameraRig = rig.AddComponent<CameraRig>();
            cameraRig.target = player;
            cameraRig.vehicle = vehicleController;
            // Reconstruction brief framing (validator-asserted):
            // offset (0,4.0,-5.6) = 6.9m distance, 4.0m height,
            // 35.5deg pitch, FOV 60.
            cameraRig.offset = new Vector3(0f, 4.0f, -5.6f);
            cameraRig.lookOffset = new Vector3(0f, 1.15f, 0f);
            cameraRig.baseFieldOfView = 60f;
            cameraRig.minDistance = 4.5f;
            cameraRig.maxDistance = 11f;
            rig.transform.LookAt(player.position + Vector3.up * 1.15f);
            // Menu/garage showcase focus (private serialized fields on
            // CameraRig): orbit the courier+bike at spawn, where the slice
            // dressing + banner form the backdrop. MainMenuScreen's
            // backdropRoot/courierShowcaseRoot are UI-side (Workstream A);
            // the 3D side is this focus + SetMenuShowcase().
            var rigSo = new SerializedObject(cameraRig);
            var menuFocus = rigSo.FindProperty("menuFocus");
            if (menuFocus != null) menuFocus.objectReferenceValue = player;
            var garageFocus = rigSo.FindProperty("garageFocus");
            if (garageFocus != null) garageFocus.objectReferenceValue = player;
            rigSo.ApplyModifiedPropertiesWithoutUndo();
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;

            // Minimap: static builder-drawn map texture (Optimize pass).
            // The old heading-up minimap camera re-rendered the whole
            // city into a 512x512 RT every frame — removed in v1.1.

            var sun = Empty(null, "Directional Light", new Vector3(0f, 40f, 0f));
            // Warm sun high in the south-west: gameplay/menu camera looks
            // north (+Z), so south and west faces — the ones it sees — are
            // sunlit, with short soft shadows falling away from camera.
            sun.transform.rotation = Quaternion.Euler(55f, 32f, 0f);
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.85f);
            light.intensity = 2.7f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.62f;
            light.shadowBias = 0.06f;
            light.shadowNormalBias = 1.0f;
            light.shadowNearPlane = 1f;

            // Skybox ambient (URP ignores flat/trilight without a skybox):
            // bright sky + warm green ground bounce keeps shaded faces
            // saturated instead of near-black.
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.25f;
            RenderSettings.reflectionIntensity = 0.55f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Hex("#CDE8F5");
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 300f;
            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var sky = new Material(skyShader) { name = "SkyboxMat" };
                sky.SetColor("_SkyTint", Palette.Hex("#4A90D9"));
                sky.SetColor("_GroundColor", Palette.Hex("#8A9A7A"));
                sky.SetFloat("_Exposure", 1.15f);
                sky.SetFloat("_AtmosphereThickness", 0.55f);
                sky.SetFloat("_SunSize", 0.045f);
                AssetDatabase.CreateAsset(sky, "Assets/Materials/SkyboxMat.mat");
                RenderSettings.skybox = sky;
                cam.clearFlags = CameraClearFlags.Skybox;
            }
            else
            {
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.75f, 0.82f, 0.92f);
            }

            BuildArtVolume();

            var eventSystem = Empty(null, "EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
        }

        /// <summary>
        /// Global URP post volume authored in code: warm colour grade,
        /// high-threshold bloom (only emissive signs/lamps glow), subtle
        /// vignette, neutral tonemapping. Profile saved as an asset.
        /// </summary>
        static void BuildArtVolume()
        {
            const string profilePath = "Assets/Settings/ArtVolumeProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath) != null)
                AssetDatabase.DeleteAsset(profilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "ArtVolumeProfile";

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.overrideState = true;
            color.postExposure.value = 0.22f;
            color.contrast.overrideState = true;
            color.contrast.value = 10f;
            color.saturation.overrideState = true;
            color.saturation.value = 16f;
            color.colorFilter.overrideState = true;
            color.colorFilter.value = new Color(1f, 0.985f, 0.94f);

            var whiteBalance = profile.Add<WhiteBalance>(true);
            whiteBalance.temperature.overrideState = true;
            whiteBalance.temperature.value = 6f;
            whiteBalance.tint.overrideState = true;
            whiteBalance.tint.value = 2f;

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.32f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.16f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.Neutral;

            AssetDatabase.CreateAsset(profile, profilePath);

            var volumeGo = Empty(null, "ArtVolume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 2f;
            volume.weight = 1f;
            volume.sharedProfile = profile; // validator reads sharedProfile
            volume.profile = profile;
        }

        // ---------------------------------------------------------- slice dressing
        /// <summary>
        /// ART POLISH: extra density in the vertical-slice neighbourhood
        /// (spawn avenue x=22, Pizza Palace, first customer): bike lane,
        /// manholes, planters/trees/benches/bins/hydrants on sidewalks,
        /// banner across the avenue. All static, shared materials; props
        /// sit on sidewalk outer edges so lanes/sidewalk routes stay clear.
        /// </summary>
        static void BuildSliceDressing(Transform city)
        {
            var root = Empty(city, "SliceDressing");

            // Bike lane along the spawn avenue (player spawns on it).
            SetStatic(Box(root.transform, "BikeLane", M("BikeLane"),
                new Vector3(25.7f, 0.075f, -44f), new Vector3(1.7f, 0.03f, 44f)));
            SetStatic(Box(root.transform, "BikeLaneEdge", M("Crosswalk"),
                new Vector3(24.8f, 0.08f, -44f), new Vector3(0.14f, 0.03f, 44f)));
            var bikeMarks = new MergeSet();
            for (float z = -62f; z <= -26f; z += 9f)
            {
                bikeMarks.Add("Crosswalk", MeshFactory.Ring(0.16f, 0.24f, 18),
                    new Vector3(25.45f, 0.1f, z), new Vector3(-90f, 0f, 0f));
                bikeMarks.Add("Crosswalk", MeshFactory.Ring(0.16f, 0.24f, 18),
                    new Vector3(26.0f, 0.1f, z), new Vector3(-90f, 0f, 0f));
                bikeMarks.AddBox("Crosswalk", new Vector3(25.72f, 0.1f, z + 0.28f),
                    new Vector3(0.5f, 0.02f, 0.09f), 0.03f, new Vector3(0f, -24f, 0f));
            }
            bikeMarks.Build(root.transform, "Slice_bikemarks", false);

            // Manholes + drain grates merged citywide along avenues.
            var manholes = new MergeSet();
            foreach (float a in Avenues)
                for (float t = -80f; t <= 80f; t += 22f)
                {
                    manholes.Add("DarkGray", MeshFactory.Disc(0.55f, 20),
                        new Vector3(a - 3.4f, 0.075f, t), new Vector3(-90f, 0f, 0f));
                    manholes.Add("ChromeDark", MeshFactory.Ring(0.38f, 0.5f, 20),
                        new Vector3(a - 3.4f, 0.085f, t), new Vector3(-90f, 0f, 0f));
                    manholes.AddBox("GripBlack", new Vector3(a + 4.7f, 0.07f, t + 8f),
                        new Vector3(0.5f, 0.03f, 1.1f), 0.02f);
                }
            manholes.Build(root.transform, "Slice_manholes", false);

            // Sidewalk props along the slice avenue, both sides.
            string[] cycle = { "Planter", "Bench", "TrashBin", "FlowerBed", "Hydrant", "Bush" };
            int idx = 0;
            for (float z = -62f; z <= -24f; z += 6.5f)
            {
                string prefab = cycle[idx % cycle.Length];
                var east = InstantiatePrefab(prefab, root.transform,
                    new Vector3(29.2f, 0.18f, z), -90f);
                SetStatic(east);
                string prefab2 = cycle[(idx + 3) % cycle.Length];
                var west = InstantiatePrefab(prefab2, root.transform,
                    new Vector3(14.8f, 0.18f, z + 3.2f), 90f);
                SetStatic(west);
                if (idx % 2 == 0)
                {
                    // Skip trees inside the spawn clearance: the pines at
                    // z=-45.8 / tree at z=-32.8 (x=29.3) blocked the menu
                    // orbit + follow camera; the z=-58.8 tree stays.
                    var treePos = new Vector3(29.3f, 0.18f, z + 3.2f);
                    if (!InSpawnClearance(treePos))
                        SetStatic(InstantiatePrefab(idx % 4 == 0 ? "Tree" : "TreePine",
                            root.transform, treePos, z * 7f));
                }
                idx++;
            }
            // Extra dressing around Pizza Palace front (z=-30 sidewalk)
            // and the customer house gate (x=14 sidewalk).
            var sign1 = InstantiatePrefab("SignPost", root.transform,
                new Vector3(-13.5f, 0.18f, -28.5f), 0f);
            SetStatic(sign1);
            var planter1 = InstantiatePrefab("Planter", root.transform,
                new Vector3(-1.5f, 0.18f, -28.6f), 0f);
            SetStatic(planter1);
            var planter2 = InstantiatePrefab("Planter", root.transform,
                new Vector3(-12.5f, 0.18f, -28.6f), 0f);
            SetStatic(planter2);
            var bench1 = InstantiatePrefab("Bench", root.transform,
                new Vector3(14.8f, 0.18f, -37f), 90f);
            SetStatic(bench1);
            var bed1 = InstantiatePrefab("FlowerBed", root.transform,
                new Vector3(14.8f, 0.18f, -51f), 90f);
            SetStatic(bed1);

            // Banner across the avenue above the spawn point.
            var banner = Empty(root.transform, "Banner", new Vector3(22f, 0f, -44f));
            for (int s = -1; s <= 1; s += 2)
                Geo(banner.transform, "BannerPole",
                    MeshFactory.TaperedY("bannerpole", 0.09f, 0.07f, 7.2f, 10),
                    M("DarkGray"), new Vector3(s * 8.2f, 0f, 0f),
                    default(Vector3), default(Vector3), true);
            var ropePts = new Vector3[9];
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f;
                ropePts[i] = new Vector3(Mathf.Lerp(-8.2f, 8.2f, t),
                    7.1f - Mathf.Sin(t * Mathf.PI) * 0.8f, 0f);
            }
            TubeGeo(banner.transform, "BannerRope", M("GripBlack"), "bannerrope",
                ropePts, 0.025f, 0.025f, 6);
            var flags = new MergeSet();
            string[] flagMats = { "Warning", "Gold", "Success", "Primary", "FlowerPink", "Teal" };
            for (int i = 0; i < 15; i++)
            {
                float t = (i + 0.5f) / 15f;
                float x = Mathf.Lerp(-8.2f, 8.2f, t);
                float y = 7.1f - Mathf.Sin(t * Mathf.PI) * 0.8f;
                flags.Add(flagMats[i % flagMats.Length],
                    MeshFactory.Extrude("bannerflag", new[]
                    {
                        new Vector2(-0.34f, 0f), new Vector2(0.34f, 0f), new Vector2(0f, -0.78f),
                    }, 0.04f),
                    new Vector3(x, y, 0f), new Vector3(0f, (i % 3 - 1) * 14f, 0f));
            }
            flags.Build(banner.transform, "Slice_bannerflags", false);
            SetStatic(banner);
        }

        // ---------------------------------------------------------- services
        class Services
        {
            public SaveService save; public EconomyService economy; public OrderManager orders;
            public ViolationTracker violations; public TrafficManager traffic;
            public AudioManager audio; public VfxManager vfx; public BusinessService business;
            public AchievementService achievements; public GameBootstrap bootstrap;
            public PerformanceMonitor performance; public GpsGuide gps;
        }

        static Services BuildServices(GameObject player)
        {
            var root = Empty(null, "Services");
            var s = new Services();
            s.save = AddService<SaveService>(root.transform);
            s.economy = AddService<EconomyService>(root.transform);
            s.violations = AddService<ViolationTracker>(root.transform);
            s.orders = AddService<OrderManager>(root.transform);
            s.traffic = AddService<TrafficManager>(root.transform);
            s.audio = AddService<AudioManager>(root.transform);
            s.vfx = AddService<VfxManager>(root.transform);
            s.business = AddService<BusinessService>(root.transform);
            s.achievements = AddService<AchievementService>(root.transform);
            s.performance = AddService<PerformanceMonitor>(root.transform);
            s.bootstrap = AddService<GameBootstrap>(root.transform);

            var gpsGo = Empty(null, "GpsGuide");
            s.gps = gpsGo.AddComponent<GpsGuide>();
            var line = gpsGo.AddComponent<LineRenderer>();
            line.material = M("Gold");
            line.startWidth = 0.4f; line.endWidth = 0.4f;
            line.positionCount = 0;
            line.useWorldSpace = true;
            s.gps.routeLine = line;
            var arrow = InstantiatePrefab("GpsArrow", null, player.transform.position + Vector3.up * 3.2f);
            arrow.name = "GpsArrow";
            s.gps.arrow = arrow.transform;
            var marker = InstantiatePrefab("DestinationMarker", null, Vector3.zero);
            marker.name = "DestinationMarker";
            marker.SetActive(false);
            s.gps.destinationMarker = marker;
            s.gps.player = player.transform;
            s.gps.orders = s.orders;
            return s;
        }

        static T AddService<T>(Transform parent) where T : Component
        {
            var go = Empty(parent, typeof(T).Name);
            return go.AddComponent<T>();
        }

        static void WireServices(Services s, GameObject player, UIManager ui)
        {
            s.economy.config = gameConfig;
            s.economy.save = s.save;
            s.violations.config = gameConfig;
            s.orders.config = gameConfig;
            s.orders.restaurants = new List<DeliveryPoint>(restaurantPoints);
            s.orders.customers = new List<DeliveryPoint>(customerPoints);
            s.orders.violations = s.violations;
            s.orders.economy = s.economy;
            s.orders.player = player.transform;
            s.orders.playerVehicle = vehicleController;

            s.traffic.npcCarPrefab = Prefabs["NpcCarRed"].GetComponent<NpcCar>();
            s.traffic.pedestrianPrefab = Prefabs["Pedestrian"].GetComponent<Pedestrian>();
            s.traffic.pedestrianVariants = new List<Pedestrian>
            {
                Prefabs["PedestrianFemale"].GetComponent<Pedestrian>(),
                Prefabs["PedestrianMaleC"].GetComponent<Pedestrian>(),
                Prefabs["PedestrianWorker"].GetComponent<Pedestrian>(),
            };
            s.traffic.spawnNodes = new List<LaneNode>(spawnLaneNodes);
            s.traffic.sidewalkRoutes = new List<Transform>(sidewalkRouteParents);
            s.traffic.player = player.transform;
            s.traffic.maxCars = 10;
            s.traffic.maxPeds = 14;

            // AudioMixer is optional per contract: volumes applied directly.
            s.audio.vehicle = vehicleController;
            s.audio.save = s.save;

            s.vfx.confetti = Prefabs["VfxConfetti"].GetComponent<ParticleSystem>();
            s.vfx.coins = Prefabs["VfxCoins"].GetComponent<ParticleSystem>();
            s.vfx.warning = Prefabs["VfxWarning"].GetComponent<ParticleSystem>();
            s.vfx.dust = Prefabs["VfxDust"].GetComponent<ParticleSystem>();
            s.vfx.sparkle = Prefabs["VfxSparkle"].GetComponent<ParticleSystem>();
            s.vfx.pickupRing = Prefabs["VfxPickupRing"].GetComponent<ParticleSystem>();
            var pool = Empty(null, "VfxPool");
            s.vfx.poolParent = pool.transform;
            s.vfx.save = s.save;

            s.business.economy = s.economy;
            s.achievements.economy = s.economy;
            s.achievements.save = s.save;

            // Zones -> tracker / orders.
            foreach (var z in stopZones) z.tracker = s.violations;
            foreach (var z in sidewalkZones) z.tracker = s.violations;
            foreach (var z in parkingZones) { z.tracker = s.violations; z.orders = s.orders; }

            // Player-side monitors.
            var speed = player.GetComponent<SpeedMonitor>();
            speed.tracker = s.violations;
            var collision = player.GetComponent<CollisionReporter>();
            collision.tracker = s.violations;
            vehicleController.economy = s.economy;
            inputReader.save = s.save;
            var rig = GameObject.Find("CameraRig").GetComponent<CameraRig>();
            rig.save = s.save;
            inputReader.cameraRig = rig;

            s.performance.bootstrap = s.bootstrap;
            var b = s.bootstrap;
            b.config = gameConfig;
            b.save = s.save;
            b.economy = s.economy;
            b.orders = s.orders;
            b.violations = s.violations;
            b.business = s.business;
            b.achievements = s.achievements;
            b.traffic = s.traffic;
            b.audioManager = s.audio;
            b.vfx = s.vfx;
            b.ui = ui;
            b.vehicle = vehicleController;
            b.input = inputReader;
            b.cameraRig = rig;
            b.courier = player.GetComponentInChildren<CourierAnimator>(true);
            b.gps = s.gps;
            b.performance = s.performance;
        }
    }
}
