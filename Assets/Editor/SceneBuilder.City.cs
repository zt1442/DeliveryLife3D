using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace DeliveryLife.EditorTools
{
    public static partial class SceneBuilder
    {
        static readonly float[] Avenues = { -66f, -22f, 22f, 66f };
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

            var player = BuildPlayer();
            BuildCamerasAndLights(player.transform);
            var services = BuildServices(player);
            var uiManager = BuildUi();
            WireServices(services, player, uiManager);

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
                    var lamp = InstantiatePrefab("StreetLamp", props.transform,
                        new Vector3(a + 7.4f, 0.18f, t), -90f);
                    SetStatic(lamp);
                    var lamp2 = InstantiatePrefab("StreetLamp", props.transform,
                        new Vector3(t, 0.18f, a - 7.4f), 180f);
                    SetStatic(lamp2);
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
            string[] pool = { "House", "HouseBlue", "Apartment", "ApartmentMint", "Shop",
                              "OfficeBlock", "TowerLavender", "House", "Apartment", "Shop" };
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
                            float rotY = (a == 0 ? 90f : -90f); // face nearest vertical avenue
                            if ((i + j + a + b) % 3 == 0) rotY = b == 0 ? 180f : 0f;
                            var inst = InstantiatePrefab(prefab, block.transform,
                                new Vector3(offs[a], 0.12f, offs[b]), rotY);
                            SetStatic(inst);
                        }
                    // Corner trees / benches / bins.
                    var tree = InstantiatePrefab("Tree", block.transform,
                        new Vector3(x0 - cx + 2.2f, 0.12f, z0 - cz + 2.2f));
                    SetStatic(tree);
                    var tree2 = InstantiatePrefab("Tree", block.transform,
                        new Vector3(x1 - cx - 2.2f, 0.12f, z1 - cz - 2.2f));
                    SetStatic(tree2);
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
            Cyl(block, "FountainBasin", M("Sidewalk"), new Vector3(0f, 0.45f, 0f), 3.2f, 0.9f,
                default(Vector3), true);
            Cyl(block, "FountainWater", M("Glass"), new Vector3(0f, 0.92f, 0f), 2.8f, 0.1f);
            Cyl(block, "FountainPillar", M("Gray"), new Vector3(0f, 1.5f, 0f), 0.35f, 1.6f);
            Sph(block, "FountainOrb", M("Glass"), new Vector3(0f, 2.6f, 0f), Vector3.one * 0.9f);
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
                var hedgeNS = Box(root.transform, "Hedge", M("LeafDark"),
                    new Vector3(s * 94f, 1.1f, 0f), new Vector3(2f, 2.2f, 190f), 0f, true);
                SetStatic(hedgeNS);
                var hedgeEW = Box(root.transform, "Hedge", M("LeafDark"),
                    new Vector3(0f, 1.1f, s * 94f), new Vector3(190f, 2.2f, 2f), 0f, true);
                SetStatic(hedgeEW);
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
            var player = Empty(null, "Player", new Vector3(24.5f, 0.6f, -44f));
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

            var visualRoot = Empty(player.transform, "VisualRoot", Vector3.zero);
            string[] types = { "Bicycle", "EBike", "Scooter", "Motorcycle", "Car", "Van", "Drone" };
            foreach (string t in types)
            {
                var visual = InstantiatePrefab("Vehicle" + t, visualRoot.transform, Vector3.zero);
                visual.name = t;
                visual.SetActive(t == "Bicycle");
            }
            var courier = InstantiatePrefab("Courier", player.transform, new Vector3(0f, 0.42f, -0.1f));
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

        static void BuildCamerasAndLights(Transform player)
        {
            var rig = Empty(null, "CameraRig", player.position + new Vector3(0f, 14f, -13f));
            var cam = rig.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 320f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Hex("#A8D8F0");
            cam.cullingMask = ~(1 << MinimapLayer);
            var listener = rig.AddComponent<AudioListener>();
            var cameraRig = rig.AddComponent<CameraRig>();
            cameraRig.target = player;
            cameraRig.vehicle = vehicleController;
            rig.transform.LookAt(player.position + Vector3.up * 1.2f);

            // Minimap camera: heading-up, child of player, renders to MinimapRT.
            var mini = Empty(player, "MinimapCamera", new Vector3(0f, 70f, 0f));
            mini.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var miniCam = mini.AddComponent<Camera>();
            miniCam.orthographic = true;
            miniCam.orthographicSize = 55f;
            miniCam.nearClipPlane = 1f;
            miniCam.farClipPlane = 160f;
            miniCam.clearFlags = CameraClearFlags.SolidColor;
            miniCam.backgroundColor = Palette.Hex("#58B368");
            miniCam.targetTexture = minimapRT;
            miniCam.cullingMask = ~(1 << 5); // everything except UI layer

            var sun = Empty(null, "Directional Light", new Vector3(0f, 40f, 0f));
            // Sun from the south-west so the default north-facing gameplay
            // camera and menu backdrop see lit faces.
            sun.transform.rotation = Quaternion.Euler(50f, 35f, 0f);
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.intensity = 2.4f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.75f;
            // Large city + far overview camera: generous bias avoids
            // whole-scene shadow acne at distance.
            light.shadowBias = 0.15f;
            light.shadowNormalBias = 2.5f;
            light.shadowNearPlane = 1f;

            // Flat ambient: URP ignores Trilight without a skybox, which left
            // backlit faces near-black in overview shots.
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.72f, 0.80f, 0.90f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Hex("#C4E2F2");
            RenderSettings.fogStartDistance = 170f;
            RenderSettings.fogEndDistance = 460f;
            // Procedural skybox also drives URP ambient (flat/trilight are
            // ignored by URP without one, leaving backlit faces black).
            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var sky = new Material(skyShader) { name = "SkyboxMat" };
                sky.SetColor("_SkyTint", Palette.Hex("#3D7BD6"));
                sky.SetColor("_GroundColor", Palette.Hex("#6A7A8A"));
                sky.SetFloat("_Exposure", 1.0f);
                sky.SetFloat("_AtmosphereThickness", 0.45f);
                AssetDatabase.CreateAsset(sky, "Assets/Materials/SkyboxMat.mat");
                RenderSettings.skybox = sky;
                cam.clearFlags = CameraClearFlags.Skybox;
            }
            else
            {
                RenderSettings.skybox = null;
            }

            var eventSystem = Empty(null, "EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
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
