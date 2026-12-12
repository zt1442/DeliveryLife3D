using UnityEngine;

namespace DeliveryLife.EditorTools
{
    public static partial class SceneBuilder
    {
        static void BuildPrefabs()
        {
            BuildBuildingPrefabs();
            BuildPropPrefabs();
            BuildCharacterPrefabs();
            BuildVehiclePrefabs();
            BuildPackageAndMarkerPrefabs();
            BuildVfxPrefabs();
            BuildRowPrefab();
            Debug.Log("[SceneBuilder] Prefabs built: " + Prefabs.Count);
        }

        // ---------------------------------------------------------- buildings
        static void Windows(Transform p, float w, float h, float d, int floors, int cols, Material glass)
        {
            for (int f = 0; f < floors; f++)
            {
                float y = 1.8f + f * ((h - 2.2f) / Mathf.Max(1, floors));
                for (int c = 0; c < cols; c++)
                {
                    float x = cols == 1 ? 0f : -w * 0.36f + c * (w * 0.72f / (cols - 1));
                    Box(p, "Window", glass, new Vector3(x, y, d * 0.5f + 0.03f), new Vector3(0.9f, 1.1f, 0.06f));
                    Box(p, "Window", glass, new Vector3(x, y, -d * 0.5f - 0.03f), new Vector3(0.9f, 1.1f, 0.06f));
                }
            }
        }

        static GameObject BuildingShell(string name, string bodyMat, float w, float h, float d,
            int floors, int cols, string roofMat)
        {
            var root = Empty(null, name);
            var lod0 = Empty(root.transform, "LOD0");
            var lod1 = Empty(root.transform, "LOD1");
            Box(lod0.transform, "Body", M(bodyMat), new Vector3(0f, h * 0.5f, 0f),
                new Vector3(w, h, d), 0f, true);
            Box(lod0.transform, "Roof", M(roofMat), new Vector3(0f, h + 0.25f, 0f),
                new Vector3(w + 0.5f, 0.5f, d + 0.5f));
            // Rounded corner caps (cheap bevel look).
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Cyl(lod0.transform, "Corner", M(bodyMat),
                        new Vector3(sx * w * 0.5f, h * 0.5f, sz * d * 0.5f), 0.28f, h);
            Windows(lod0.transform, w, h, d, floors, cols, M("Glass"));
            Box(lod0.transform, "Door", M("WoodDark"), new Vector3(0f, 1.1f, d * 0.5f + 0.05f),
                new Vector3(1.2f, 2.2f, 0.1f));
            Box(lod0.transform, "Step", M("Sidewalk"), new Vector3(0f, 0.12f, d * 0.5f + 0.7f),
                new Vector3(2.2f, 0.24f, 1.4f));
            Box(lod1.transform, "Body", M(bodyMat), new Vector3(0f, h * 0.5f, 0f),
                new Vector3(w, h, d), 0f, true);
            Box(lod1.transform, "Roof", M(roofMat), new Vector3(0f, h + 0.25f, 0f),
                new Vector3(w + 0.5f, 0.5f, d + 0.5f));
            AddLod(root, lod0, lod1);
            SetStatic(root);
            return root;
        }

        static void BuildBuildingPrefabs()
        {
            // House: pitched roof, chimney, garden spheres.
            var house = BuildingShell("House", "Cream", 7f, 4.2f, 6f, 1, 3, "RoofRed");
            var hl = house.transform.Find("LOD0");
            var roofL = Box(hl, "RoofSlope", M("RoofRed"), new Vector3(-1.9f, 5.3f, 0f), new Vector3(4.6f, 0.25f, 6.8f));
            roofL.transform.localRotation = Quaternion.Euler(0f, 0f, 32f);
            var roofR = Box(hl, "RoofSlope", M("RoofRed"), new Vector3(1.9f, 5.3f, 0f), new Vector3(4.6f, 0.25f, 6.8f));
            roofR.transform.localRotation = Quaternion.Euler(0f, 0f, -32f);
            Box(hl, "Chimney", M("Brick"), new Vector3(2.2f, 6.2f, -1.2f), new Vector3(0.8f, 1.6f, 0.8f));
            Sph(hl, "Bush", M("Leaf"), new Vector3(-3f, 0.55f, 3.6f), new Vector3(1.3f, 1.1f, 1.3f));
            Sph(hl, "Bush", M("LeafDark"), new Vector3(3f, 0.55f, 3.6f), new Vector3(1.3f, 1.1f, 1.3f));
            SavePrefab(house, "House");

            SavePrefab(BuildingShell("HouseBlue", "SkyBlue", 7f, 4.6f, 6f, 2, 3, "RoofBlue"), "HouseBlue");
            SavePrefab(BuildingShell("Apartment", "Peach", 10f, 16f, 9f, 5, 4, "RoofGray"), "Apartment");
            SavePrefab(BuildingShell("ApartmentMint", "Mint", 10f, 20f, 9f, 6, 4, "RoofGray"), "ApartmentMint");
            SavePrefab(BuildingShell("TowerLavender", "Lavender", 11f, 26f, 10f, 8, 4, "RoofBlue"), "TowerLavender");
            SavePrefab(BuildingShell("OfficeBlock", "Sand", 12f, 13f, 10f, 4, 5, "RoofGray"), "OfficeBlock");

            // Shop: glass front, awning, sign.
            var shop = BuildingShell("Shop", "SoftWhite", 9f, 5.5f, 7f, 1, 4, "Teal");
            var sl = shop.transform.Find("LOD0");
            Box(sl, "GlassFront", M("GlassDark"), new Vector3(0f, 1.7f, 3.56f), new Vector3(7.6f, 3f, 0.1f));
            var awn = Box(sl, "Awning", M("Teal"), new Vector3(0f, 3.6f, 4.3f), new Vector3(8.4f, 0.18f, 1.9f));
            awn.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            Box(sl, "Sign", M("Gold"), new Vector3(0f, 4.9f, 3.62f), new Vector3(6f, 1f, 0.15f));
            SavePrefab(shop, "Shop");

            SavePrefab(Restaurant("RestaurantPizza", "Coral", "RoofRed", "Gold"), "RestaurantPizza");
            SavePrefab(Restaurant("RestaurantBurger", "Gold", "WoodDark", "Warning"), "RestaurantBurger");

            // Garage: wide, roller door with slats.
            var garage = BuildingShell("Garage", "Gray", 12f, 5f, 9f, 1, 4, "DarkGray");
            var gl = garage.transform.Find("LOD0");
            Box(gl, "RollerDoor", M("Chrome"), new Vector3(-2f, 1.9f, 4.56f), new Vector3(5f, 3.8f, 0.12f));
            for (int i = 0; i < 5; i++)
                Box(gl, "Slat", M("DarkGray"), new Vector3(-2f, 0.6f + i * 0.75f, 4.64f), new Vector3(5f, 0.1f, 0.05f));
            Box(gl, "Sign", M("Primary"), new Vector3(0f, 4.4f, 4.62f), new Vector3(7f, 0.9f, 0.15f));
            SavePrefab(garage, "Garage");

            // HQ: glass tower + gold crown + helipad disc.
            var hq = BuildingShell("Headquarters", "Navy", 12f, 24f, 11f, 8, 5, "Gold");
            var ql = hq.transform.Find("LOD0");
            Box(ql, "GlassBand", M("Glass"), new Vector3(0f, 12f, 5.56f), new Vector3(10f, 20f, 0.1f));
            Box(ql, "Sign", M("Gold"), new Vector3(0f, 6.5f, 5.66f), new Vector3(8f, 1.4f, 0.15f));
            Cyl(ql, "Helipad", M("DarkGray"), new Vector3(0f, 24.65f, 0f), 3.4f, 0.18f);
            Cyl(ql, "HelipadRing", M("Gold"), new Vector3(0f, 24.78f, 0f), 2.4f, 0.06f);
            SavePrefab(hq, "Headquarters");
        }

        static GameObject Restaurant(string name, string body, string roof, string sign)
        {
            var root = BuildingShell(name, body, 10f, 5.5f, 8f, 1, 4, roof);
            var l = root.transform.Find("LOD0");
            Box(l, "GlassFront", M("GlassDark"), new Vector3(0f, 1.7f, 4.06f), new Vector3(8.4f, 3f, 0.1f));
            var awn = Box(l, "Awning", M(sign), new Vector3(0f, 3.7f, 4.9f), new Vector3(9.2f, 0.18f, 2.1f));
            awn.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            Box(l, "Sign", M(sign), new Vector3(0f, 5f, 4.12f), new Vector3(7f, 1.1f, 0.15f));
            Sph(l, "SignBall", M("LampWarm"), new Vector3(-3.6f, 5f, 4.3f), Vector3.one * 0.55f);
            Sph(l, "SignBall", M("LampWarm"), new Vector3(3.6f, 5f, 4.3f), Vector3.one * 0.55f);
            for (int i = -1; i <= 1; i++)
            {
                Cyl(l, "Table", M("White"), new Vector3(i * 3f, 0.75f, 6.2f), 0.65f, 0.1f);
                Cyl(l, "TableLeg", M("DarkGray"), new Vector3(i * 3f, 0.37f, 6.2f), 0.08f, 0.75f);
                Cyl(l, "Umbrella", M(sign), new Vector3(i * 3f, 2.15f, 6.2f), 1.15f, 0.16f);
                Cyl(l, "UmbrellaPole", M("WoodDark"), new Vector3(i * 3f, 1.4f, 6.2f), 0.05f, 1.6f);
            }
            return root;
        }

        // ---------------------------------------------------------- props
        static void BuildPropPrefabs()
        {
            // Tree with LOD.
            var tree = Empty(null, "Tree");
            var t0 = Empty(tree.transform, "LOD0");
            var t1 = Empty(tree.transform, "LOD1");
            Cyl(t0.transform, "Trunk", M("Trunk"), new Vector3(0f, 1.1f, 0f), 0.22f, 2.2f, default(Vector3), true);
            Sph(t0.transform, "Canopy", M("Leaf"), new Vector3(0f, 3.4f, 0f), new Vector3(2.6f, 2.4f, 2.6f));
            Sph(t0.transform, "Canopy", M("LeafLight"), new Vector3(0.9f, 2.7f, 0.4f), new Vector3(1.7f, 1.5f, 1.7f));
            Sph(t0.transform, "Canopy", M("LeafDark"), new Vector3(-0.9f, 2.8f, -0.3f), new Vector3(1.6f, 1.5f, 1.6f));
            Cyl(t1.transform, "Trunk", M("Trunk"), new Vector3(0f, 1.1f, 0f), 0.22f, 2.2f, default(Vector3), true);
            Sph(t1.transform, "Canopy", M("Leaf"), new Vector3(0f, 3.3f, 0f), new Vector3(2.5f, 2.3f, 2.5f));
            AddLod(tree, t0, t1);
            SetStatic(tree);
            SavePrefab(tree, "Tree");

            var lamp = Empty(null, "StreetLamp");
            Cyl(lamp.transform, "Pole", M("DarkGray"), new Vector3(0f, 2.6f, 0f), 0.09f, 5.2f, default(Vector3), true);
            Box(lamp.transform, "Arm", M("DarkGray"), new Vector3(0f, 5.25f, 0.8f), new Vector3(0.14f, 0.14f, 1.7f));
            Sph(lamp.transform, "LampHead", M("LampWarm"), new Vector3(0f, 5.1f, 1.55f), new Vector3(0.55f, 0.4f, 0.55f));
            Cyl(lamp.transform, "Base", M("Gray"), new Vector3(0f, 0.3f, 0f), 0.3f, 0.6f);
            SetStatic(lamp);
            SavePrefab(lamp, "StreetLamp");

            var bench = Empty(null, "Bench");
            Box(bench.transform, "Seat", M("Wood"), new Vector3(0f, 0.55f, 0f), new Vector3(2f, 0.14f, 0.6f), 0f, true);
            Box(bench.transform, "Back", M("Wood"), new Vector3(0f, 1.0f, -0.32f), new Vector3(2f, 0.7f, 0.12f));
            Box(bench.transform, "Leg", M("DarkGray"), new Vector3(-0.85f, 0.27f, 0f), new Vector3(0.14f, 0.55f, 0.55f));
            Box(bench.transform, "Leg", M("DarkGray"), new Vector3(0.85f, 0.27f, 0f), new Vector3(0.14f, 0.55f, 0.55f));
            SetStatic(bench);
            SavePrefab(bench, "Bench");

            var sign = Empty(null, "SignPost");
            Cyl(sign.transform, "Pole", M("Gray"), new Vector3(0f, 1.5f, 0f), 0.07f, 3f, default(Vector3), true);
            Box(sign.transform, "Board", M("Primary"), new Vector3(0f, 2.7f, 0f), new Vector3(1.7f, 0.8f, 0.1f));
            Box(sign.transform, "BoardStripe", M("SoftWhite"), new Vector3(0f, 2.7f, 0.06f), new Vector3(1.45f, 0.3f, 0.03f));
            SetStatic(sign);
            SavePrefab(sign, "SignPost");

            // Traffic light: pole + one head (R/A/G lamp renderers named LampR/A/G).
            var tl = Empty(null, "TrafficLight");
            Cyl(tl.transform, "Pole", M("DarkGray"), new Vector3(0f, 2.2f, 0f), 0.1f, 4.4f, default(Vector3), true);
            Box(tl.transform, "Head", M("Black"), new Vector3(0f, 4.15f, 0.18f), new Vector3(0.55f, 1.5f, 0.4f));
            Sph(tl.transform, "LampR", M("LampRed"), new Vector3(0f, 4.62f, 0.42f), Vector3.one * 0.34f);
            Sph(tl.transform, "LampA", M("LampAmber"), new Vector3(0f, 4.15f, 0.42f), Vector3.one * 0.34f);
            Sph(tl.transform, "LampG", M("LampGreen"), new Vector3(0f, 3.68f, 0.42f), Vector3.one * 0.34f);
            Cyl(tl.transform, "Base", M("Gray"), new Vector3(0f, 0.3f, 0f), 0.32f, 0.6f);
            SetStatic(tl);
            SavePrefab(tl, "TrafficLight");

            var hydrant = Empty(null, "Hydrant");
            Cyl(hydrant.transform, "Body", M("Warning"), new Vector3(0f, 0.4f, 0f), 0.22f, 0.8f, default(Vector3), true);
            Sph(hydrant.transform, "Top", M("Gold"), new Vector3(0f, 0.85f, 0f), Vector3.one * 0.42f);
            SetStatic(hydrant);
            SavePrefab(hydrant, "Hydrant");

            var bin = Empty(null, "TrashBin");
            Cyl(bin.transform, "Body", M("Teal"), new Vector3(0f, 0.5f, 0f), 0.38f, 1f, default(Vector3), true);
            Cyl(bin.transform, "Lid", M("DarkGray"), new Vector3(0f, 1.05f, 0f), 0.44f, 0.14f);
            SetStatic(bin);
            SavePrefab(bin, "TrashBin");
        }

        // ---------------------------------------------------------- characters
        static GameObject Person(string name, string shirt, string pants, string skin, bool courier)
        {
            var root = Empty(null, name);
            var body = Empty(root.transform, "Body", new Vector3(0f, 0.95f, 0f));
            Caps(body.transform, "Torso", M(shirt), new Vector3(0f, 0.32f, 0f), 0.30f, 0.85f);
            if (courier)
            {
                Box(body.transform, "Bag", M("BagRed"), new Vector3(0f, 0.38f, -0.42f),
                    new Vector3(0.62f, 0.72f, 0.34f));
                Box(body.transform, "BagFlap", M("Gold"), new Vector3(0f, 0.68f, -0.60f),
                    new Vector3(0.5f, 0.14f, 0.04f));
                Box(body.transform, "ChestStripe", M("Gold"), new Vector3(0f, 0.45f, 0.30f),
                    new Vector3(0.44f, 0.14f, 0.05f));
            }
            var head = Empty(body.transform, "Head", new Vector3(0f, 0.92f, 0f));
            Sph(head.transform, "Face", M(skin), Vector3.zero, Vector3.one * 0.52f);
            Sph(head.transform, "EyeL", M("Black"), new Vector3(-0.10f, 0.03f, 0.24f), Vector3.one * 0.07f);
            Sph(head.transform, "EyeR", M("Black"), new Vector3(0.10f, 0.03f, 0.24f), Vector3.one * 0.07f);
            var lidL = Empty(head.transform, "EyelidL", new Vector3(-0.10f, 0.10f, 0.25f));
            Box(lidL.transform, "Lid", M(skin), Vector3.zero, new Vector3(0.13f, 0.05f, 0.03f));
            var lidR = Empty(head.transform, "EyelidR", new Vector3(0.10f, 0.10f, 0.25f));
            Box(lidR.transform, "Lid", M(skin), Vector3.zero, new Vector3(0.13f, 0.05f, 0.03f));
            Sph(head.transform, "Nose", M(skin), new Vector3(0f, -0.04f, 0.27f), Vector3.one * 0.09f);
            if (courier)
            {
                Sph(head.transform, "Helmet", M("HelmetWhite"), new Vector3(0f, 0.13f, -0.02f),
                    new Vector3(0.60f, 0.48f, 0.60f));
                Box(head.transform, "HelmetStripe", M("Primary"), new Vector3(0f, 0.34f, 0f),
                    new Vector3(0.16f, 0.10f, 0.58f));
            }
            else
            {
                Sph(head.transform, "Hair", M("WoodDark"), new Vector3(0f, 0.14f, -0.04f),
                    new Vector3(0.55f, 0.42f, 0.55f));
            }
            ArmLeg(body.transform, "ArmL", -0.40f, 0.58f, shirt, skin);
            ArmLeg(body.transform, "ArmR", 0.40f, 0.58f, shirt, skin);
            ArmLeg(root.transform, "LegL", -0.17f, 0.92f, pants, "Black");
            ArmLeg(root.transform, "LegR", 0.17f, 0.92f, pants, "Black");
            return root;
        }

        static void ArmLeg(Transform parent, string name, float x, float y, string mat, string endMat)
        {
            var pivot = Empty(parent, name, new Vector3(x, y, 0f));
            Caps(pivot.transform, "Limb", M(mat), new Vector3(0f, -0.30f, 0f), 0.11f, 0.68f);
            Sph(pivot.transform, "End", M(endMat), new Vector3(0f, -0.66f, 0.03f), Vector3.one * 0.20f);
        }

        static void BuildCharacterPrefabs()
        {
            var courier = Person("Courier", "UniformBlue", "PantsNavy", "Skin", true);
            var anim = courier.AddComponent<CourierAnimator>();
            WireCourier(anim, courier.transform);
            SavePrefab(courier, "Courier");

            var ped = Person("Pedestrian", "Coral", "DarkGray", "SkinDark", false);
            var p = ped.AddComponent<Pedestrian>();
            p.body = ped.transform.Find("Body");
            p.armL = FindDeep(ped.transform, "ArmL");
            p.armR = FindDeep(ped.transform, "ArmR");
            p.legL = FindDeep(ped.transform, "LegL");
            p.legR = FindDeep(ped.transform, "LegR");
            var cap = ped.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.95f, 0f); cap.radius = 0.35f; cap.height = 1.9f;
            cap.isTrigger = true;
            SavePrefab(ped, "Pedestrian");
        }

        public static void WireCourier(CourierAnimator anim, Transform root)
        {
            anim.body = FindDeep(root, "Body");
            anim.head = FindDeep(root, "Head");
            anim.armL = FindDeep(root, "ArmL");
            anim.armR = FindDeep(root, "ArmR");
            anim.legL = FindDeep(root, "LegL");
            anim.legR = FindDeep(root, "LegR");
            anim.eyelidL = FindDeep(root, "EyelidL");
            anim.eyelidR = FindDeep(root, "EyelidR");
        }

        // ---------------------------------------------------------- vehicles
        static GameObject Wheel(Transform parent, string name, Vector3 pos, float radius, float width)
        {
            var pivot = Empty(parent, name, pos);
            Cyl(pivot.transform, "Tire", M("Tire"), Vector3.zero, radius, width,
                new Vector3(0f, 0f, 90f));
            Cyl(pivot.transform, "Hub", M("Chrome"), Vector3.zero, radius * 0.45f, width + 0.02f,
                new Vector3(0f, 0f, 90f));
            return pivot;
        }

        static GameObject TwoWheeler(string name, string paint, bool motor, bool box)
        {
            var root = Empty(null, name);
            Wheel(root.transform, "WheelF", new Vector3(0f, 0.34f, 0.72f), 0.34f, 0.09f);
            Wheel(root.transform, "WheelR", new Vector3(0f, 0.34f, -0.72f), 0.34f, 0.09f);
            var frame = Box(root.transform, "BodyFrame", M(paint), new Vector3(0f, 0.62f, 0f),
                new Vector3(0.14f, 0.14f, 1.25f));
            frame.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            Cyl(root.transform, "BodyPost", M(paint), new Vector3(0f, 0.85f, 0.62f), 0.05f, 0.75f,
                new Vector3(14f, 0f, 0f));
            Box(root.transform, "Handlebar", M("DarkGray"), new Vector3(0f, 1.18f, 0.55f),
                new Vector3(0.62f, 0.07f, 0.07f));
            Box(root.transform, "Seat", M("Black"), new Vector3(0f, 0.98f, -0.28f),
                new Vector3(0.34f, 0.12f, 0.55f));
            if (motor)
            {
                Box(root.transform, "BodyTank", M(paint), new Vector3(0f, 0.82f, 0.18f),
                    new Vector3(0.42f, 0.38f, 0.85f));
                Sph(root.transform, "BodyTankTop", M(paint), new Vector3(0f, 0.95f, 0.18f),
                    new Vector3(0.42f, 0.3f, 0.8f));
                Cyl(root.transform, "Exhaust", M("Chrome"), new Vector3(0.24f, 0.42f, -0.45f),
                    0.07f, 0.8f, new Vector3(90f, 0f, 0f));
                Sph(root.transform, "Headlight", M("LampWarm"), new Vector3(0f, 1.0f, 0.78f),
                    Vector3.one * 0.22f);
            }
            if (box)
                Box(root.transform, "DeliveryBox", M("BagRed"), new Vector3(0f, 1.12f, -0.78f),
                    new Vector3(0.58f, 0.5f, 0.5f));
            return root;
        }

        static GameObject FourWheeler(string name, string paint, bool van)
        {
            var root = Empty(null, name);
            float len = van ? 4.6f : 3.9f;
            float h = van ? 1.15f : 0.72f;
            Box(root.transform, "Body", M(paint), new Vector3(0f, 0.55f + h * 0.28f, 0f),
                new Vector3(1.8f, h, len));
            Sph(root.transform, "BodyNose", M(paint), new Vector3(0f, 0.72f, len * 0.5f),
                new Vector3(1.75f, 0.65f, 0.7f));
            if (van)
            {
                Box(root.transform, "BodyCargo", M(paint), new Vector3(0f, 1.55f, -0.55f),
                    new Vector3(1.85f, 1.5f, 3.1f));
                Box(root.transform, "Windshield", M("GlassDark"), new Vector3(0f, 1.45f, 1.55f),
                    new Vector3(1.6f, 0.85f, 0.1f));
                Box(root.transform, "Stripe", M("Primary"), new Vector3(0f, 1.15f, -0.55f),
                    new Vector3(1.9f, 0.35f, 3.15f));
            }
            else
            {
                Box(root.transform, "BodyCabin", M(paint), new Vector3(0f, 1.18f, -0.15f),
                    new Vector3(1.6f, 0.62f, 1.9f));
                Box(root.transform, "Glasshouse", M("GlassDark"), new Vector3(0f, 1.22f, -0.15f),
                    new Vector3(1.64f, 0.5f, 1.7f));
                Box(root.transform, "BodyRoof", M(paint), new Vector3(0f, 1.52f, -0.15f),
                    new Vector3(1.55f, 0.12f, 1.6f));
            }
            Sph(root.transform, "HeadlightL", M("LampWarm"), new Vector3(-0.62f, 0.78f, len * 0.52f), Vector3.one * 0.26f);
            Sph(root.transform, "HeadlightR", M("LampWarm"), new Vector3(0.62f, 0.78f, len * 0.52f), Vector3.one * 0.26f);
            Box(root.transform, "TailLight", M("LampRed"), new Vector3(0f, 0.85f, -len * 0.51f),
                new Vector3(1.5f, 0.18f, 0.08f));
            float wz = len * 0.34f;
            Wheel(root.transform, "WheelFL", new Vector3(-0.85f, 0.36f, wz), 0.36f, 0.24f);
            Wheel(root.transform, "WheelFR", new Vector3(0.85f, 0.36f, wz), 0.36f, 0.24f);
            Wheel(root.transform, "WheelRL", new Vector3(-0.85f, 0.36f, -wz), 0.36f, 0.24f);
            Wheel(root.transform, "WheelRR", new Vector3(0.85f, 0.36f, -wz), 0.36f, 0.24f);
            return root;
        }

        static void BuildVehiclePrefabs()
        {
            SavePrefab(TwoWheeler("Bicycle", "Primary", false, false), "VehicleBicycle");
            var ebike = TwoWheeler("EBike", "Success", false, true);
            Box(ebike.transform, "Battery", M("Black"), new Vector3(0f, 0.5f, 0.05f),
                new Vector3(0.2f, 0.28f, 0.7f));
            SavePrefab(ebike, "VehicleEBike");
            SavePrefab(TwoWheeler("Scooter", "Gold", true, true), "VehicleScooter");
            SavePrefab(TwoWheeler("Motorcycle", "Warning", true, false), "VehicleMotorcycle");
            SavePrefab(FourWheeler("Car", "Teal", false), "VehicleCar");
            SavePrefab(FourWheeler("Van", "SoftWhite", true), "VehicleVan");

            var drone = Empty(null, "Drone");
            Box(drone.transform, "Body", M("CarPurple"), new Vector3(0f, 0.15f, 0f),
                new Vector3(0.85f, 0.32f, 0.85f));
            Sph(drone.transform, "BodyDome", M("GlassDark"), new Vector3(0f, 0.36f, 0f),
                new Vector3(0.55f, 0.35f, 0.55f));
            Box(drone.transform, "Package", M("PackageBrown"), new Vector3(0f, -0.32f, 0f),
                new Vector3(0.5f, 0.42f, 0.5f));
            string[] wn = { "WheelFL", "WheelFR", "WheelRL", "WheelRR" };
            Vector3[] wp = {
                new Vector3(-0.75f, 0.28f, 0.75f), new Vector3(0.75f, 0.28f, 0.75f),
                new Vector3(-0.75f, 0.28f, -0.75f), new Vector3(0.75f, 0.28f, -0.75f) };
            for (int i = 0; i < 4; i++)
            {
                var arm = Box(drone.transform, "Arm", M("DarkGray"),
                    wp[i] * 0.55f + new Vector3(0f, 0.1f, 0f), new Vector3(0.12f, 0.1f, 1.05f));
                arm.transform.LookAt(arm.transform.position + (wp[i] - Vector3.zero));
                var rotor = Empty(drone.transform, wn[i], wp[i]);
                Cyl(rotor.transform, "Motor", M("Black"), Vector3.zero, 0.11f, 0.16f);
                Box(rotor.transform, "Blade", M("Gray"), new Vector3(0f, 0.1f, 0f),
                    new Vector3(0.95f, 0.03f, 0.13f));
                Box(rotor.transform, "Blade", M("Gray"), new Vector3(0f, 0.1f, 0f),
                    new Vector3(0.13f, 0.03f, 0.95f));
            }
            Sph(drone.transform, "DroneLight", M("LampGreen"), new Vector3(0f, 0.05f, 0.48f),
                Vector3.one * 0.16f);
            SavePrefab(drone, "VehicleDrone");

            // NPC cars: 4 colour variants via materials + NpcCar component.
            string[] paints = { "CarRed", "CarBlue", "CarGreen", "CarYellow" };
            string[] names = { "NpcCarRed", "NpcCarBlue", "NpcCarGreen", "NpcCarYellow" };
            for (int i = 0; i < 4; i++)
            {
                var car = FourWheeler(names[i], paints[i], false);
                var npc = car.AddComponent<NpcCar>();
                npc.wheels.Clear();
                foreach (var t in car.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Wheel")) npc.wheels.Add(t);
                var col = car.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.8f, 0f);
                col.size = new Vector3(1.9f, 1.6f, 4.1f);
                col.isTrigger = true;
                SavePrefab(car, names[i]);
            }
        }

        // ---------------------------------------------------------- packages / markers
        static void BuildPackageAndMarkerPrefabs()
        {
            var pizza = Empty(null, "PackagePizza");
            Box(pizza.transform, "Box", M("PizzaBox"), new Vector3(0f, 0.09f, 0f), new Vector3(0.62f, 0.18f, 0.62f));
            Cyl(pizza.transform, "Pizza", M("Gold"), new Vector3(0f, 0.2f, 0f), 0.26f, 0.05f);
            SavePrefab(pizza, "PackagePizza");

            var burger = Empty(null, "PackageBurger");
            Cyl(burger.transform, "BunBottom", M("BurgerBun"), new Vector3(0f, 0.08f, 0f), 0.26f, 0.14f);
            Cyl(burger.transform, "Patty", M("WoodDark"), new Vector3(0f, 0.2f, 0f), 0.28f, 0.1f);
            Cyl(burger.transform, "Lettuce", M("Leaf"), new Vector3(0f, 0.28f, 0f), 0.3f, 0.05f);
            Sph(burger.transform, "BunTop", M("BurgerBun"), new Vector3(0f, 0.34f, 0f),
                new Vector3(0.55f, 0.34f, 0.55f));
            SavePrefab(burger, "PackageBurger");

            var hotdog = Empty(null, "PackageHotDog");
            Caps(hotdog.transform, "Bun", M("BurgerBun"), new Vector3(0f, 0.14f, 0f), 0.17f, 0.75f,
                new Vector3(90f, 0f, 0f));
            Caps(hotdog.transform, "Sausage", M("HotDogRed"), new Vector3(0f, 0.26f, 0f), 0.1f, 0.85f,
                new Vector3(90f, 0f, 0f));
            SavePrefab(hotdog, "PackageHotDog");

            var parcel = Empty(null, "PackageParcel");
            Box(parcel.transform, "Box", M("PackageBrown"), new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 0.6f, 0.6f));
            Box(parcel.transform, "Tape", M("Gold"), new Vector3(0f, 0.61f, 0f), new Vector3(0.62f, 0.04f, 0.16f));
            SavePrefab(parcel, "PackageParcel");

            // Destination marker beam.
            var marker = Empty(null, "DestinationMarker");
            Cyl(marker.transform, "Beam", M("MarkerGold"), new Vector3(0f, 7f, 0f), 1.1f, 14f);
            Cyl(marker.transform, "Ring", M("MarkerGreen"), new Vector3(0f, 0.25f, 0f), 1.7f, 0.5f);
            Sph(marker.transform, "Orb", M("Gold"), new Vector3(0f, 3.4f, 0f), Vector3.one * 0.8f);
            SavePrefab(marker, "DestinationMarker");

            // GPS arrow (cone-ish: rotated cylinder + shaft), points +Z.
            var arrow = Empty(null, "GpsArrow");
            Box(arrow.transform, "Shaft", M("Gold"), new Vector3(0f, 0f, -0.35f), new Vector3(0.28f, 0.16f, 0.9f));
            var tip = Cyl(arrow.transform, "Tip", M("Success"), new Vector3(0f, 0f, 0.55f), 0.42f, 0.8f,
                new Vector3(90f, 0f, 0f));
            tip.transform.localScale = new Vector3(0.84f, 0.4f, 0.84f);
            SavePrefab(arrow, "GpsArrow");
        }

        // ---------------------------------------------------------- VFX
        static GameObject ParticlePrefab(string name, Color color, float size, float speed,
            int count, float lifetime, ParticleSystemShapeType shape, bool gravity)
        {
            var root = Empty(null, name);
            var ps = root.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = color;
            main.maxParticles = Mathf.Max(count * 2, 64);
            main.gravityModifier = gravity ? 0.6f : 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shapeModule = ps.shape;
            shapeModule.shapeType = shape;
            shapeModule.radius = 0.6f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                var mat = new Material(shader) { name = name + "Mat" };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                UnityEditor.AssetDatabase.CreateAsset(mat, MatDir + "/" + name + "Mat.mat");
                renderer.sharedMaterial = mat;
            }
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return root;
        }

        static void BuildVfxPrefabs()
        {
            SavePrefab(ParticlePrefab("VfxConfetti", Palette.Gold, 0.16f, 5f, 90, 1.6f,
                ParticleSystemShapeType.Cone, true), "VfxConfetti");
            SavePrefab(ParticlePrefab("VfxCoins", new Color(1f, 0.8f, 0.2f), 0.2f, 3.5f, 40, 1.2f,
                ParticleSystemShapeType.Cone, true), "VfxCoins");
            SavePrefab(ParticlePrefab("VfxWarning", Palette.Warning, 0.22f, 2f, 26, 0.9f,
                ParticleSystemShapeType.Sphere, false), "VfxWarning");
            SavePrefab(ParticlePrefab("VfxDust", new Color(0.8f, 0.78f, 0.72f, 0.7f), 0.4f, 1.2f, 30, 1.1f,
                ParticleSystemShapeType.Sphere, false), "VfxDust");
            SavePrefab(ParticlePrefab("VfxSparkle", new Color(0.6f, 0.9f, 1f), 0.14f, 1.6f, 36, 1f,
                ParticleSystemShapeType.Sphere, false), "VfxSparkle");
            SavePrefab(ParticlePrefab("VfxPickupRing", Palette.Success, 0.24f, 2.6f, 48, 0.9f,
                ParticleSystemShapeType.Circle, false), "VfxPickupRing");
        }
    }
}
