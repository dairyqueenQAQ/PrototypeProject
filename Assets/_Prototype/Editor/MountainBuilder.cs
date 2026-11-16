using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Prototype.EditorTools
{
    /// <summary>
    /// Builds the mountain for both eras from code (menu: Prototype/Rebuild Mountain).
    /// Everything it makes lives under "Mountain_Generated" and "Prototype_Runtime"; rebuilding replaces both.
    ///
    /// The terrain is a grid of 2 m cubes, Monument Valley style. Cell (i, j) covers x [2i, 2i+2] and z [2j, 2j+2];
    /// level L means the walkable top is at y = 2L. Terraces wrap the back corner (0, 0); the camera looks from +X+Z,
    /// so larger i / j is closer to the viewer. Mountain levels per cell (row = j, column = i):
    ///
    ///          i: 0  1  2  3  4  5  6  7  8  9
    ///    j  0     4  4  4  3c 3  2  2  1  1  0      a  stairs L2-L3 (level 1 only)
    ///       1     4  4  4  3b 3  2v 2  1  1  0      b  stairs L3-L4 (level 1 only)    c  chasm in level 2
    ///       2     4  4  4  T  T= 2  2  1S 1  0      S  stairs (both levels)           v  vine spot / grown vine
    ///       3     3r 3n 3  3k 3  2a 2  1  1  0      n  bush with the trapped bird     r  rubble ramp (level 2 only)
    ///       4     3  3  3  3  3  2  2  1x 1x 0f     x  ravine in level 2 (fallen tree)  f  stranded fish
    ///       5     2  2  2  2  2r 2  2  1  1t 0      t  tree spot
    ///       6     2  2  2  2  2  2  2  1  1  0      T  trench (both levels)   =  rotating bridge   k  its winch
    ///       7     1r 1  1  1  1  1  1  1  1  0
    ///       8     1  1  1  1  1  1  1  1  1  0
    ///       9     0  0  0  0  1  2  3  0P 0  0      P  stone-pillar steps   1 2 3  pressure plates that move them
    ///      10     0  0  0  0  0  0  0  0  0  0
    ///
    /// Puzzles (both levels, see BuildPuzzles): the L0-L1 stairs are four pillars toggled by three plates, and the
    /// L3 strip beside the hut is cut off by a trench that only the rotating bridge spans.
    ///   11-12     river: bridge / big fish at i 7, stone ford at i 0-1
    ///   13-15     village
    ///
    /// The hut sits on cells (0-1, 0-1) of the L4 plateau with its door facing +X.
    /// </summary>
    public static class MountainBuilder
    {
        public const string RootName = "Mountain_Generated";
        public const string RuntimeName = "Prototype_Runtime";
        const string MatFolder = "Assets/_Prototype/Materials";
        const string ArtSetPath = "Assets/_Prototype/Art/ArtSet.asset";

        const float C = 2f;       // cube size
        const int Base = -1;      // every column starts one cube below y = 0 (the island's floating base)
        const float CapH = 0.25f; // grass / sand cap on the top cube of a column

        static Transform root;
        static ArtSet art;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static readonly (string name, string hex)[] Palette =
        {
            ("Grass", "#A9CF62"), ("Rock", "#A99C8C"), ("Sand", "#E3D3A6"), ("Water", "#62B6E8"),
            ("RiverBed", "#6F8E9C"), ("Wood", "#B07A45"), ("Stone", "#D5D0C6"), ("Rubble", "#97918A"),
            ("Soil", "#7A5636"), ("Pit", "#4E4034"), ("Leaf", "#4E9A4F"), ("LeafLight", "#7DBB5C"),
            ("Trunk", "#8A5D3B"), ("HutWall", "#F1E6CF"), ("Roof", "#E2574A"), ("Door", "#5A4632"),
            ("Net", "#F7F7F7"), ("Bird", "#F4C431"), ("Beak", "#E8833A"), ("Fish", "#F27A32"),
            ("Eye", "#2C2A28"), ("Player", "#F8F7F2"), ("Marker", "#BFE6FF"), ("Vine", "#3F9447"),
            // checkerboard partners so every cube reads on its own
            ("GrassDark", "#9DC458"), ("RockDark", "#968877"), ("SandDark", "#D8C797"), ("PitDark", "#45392E"),
            ("RiverBedDark", "#668594"), ("StoneDark", "#C6C0B4"),
            // extra shades used only by the low-poly models (their FBX materials are remapped onto these)
            ("BirdLight", "#F8D96A"), ("BirdWing", "#E2A52B"), ("FishFin", "#F7A35C"), ("FishBelly", "#FBD2A6"),
            ("VineStem", "#6B7F3A"), ("WoodLight", "#C99A62"), ("WoodDark", "#7E5634"),
        };

        // ------------------------------------------------------------------ entry

        [MenuItem("Prototype/Rebuild Mountain")]
        public static void Build()
        {
            foreach (var n in new[] { RootName, RuntimeName })
            {
                var old = GameObject.Find(n);
                if (old) Object.DestroyImmediate(old);
            }

            LoadMaterials();
            art = AssetDatabase.LoadAssetAtPath<ArtSet>(ArtSetPath); // optional: without it everything stays greybox
            root = new GameObject(RootName).transform;
            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            BuildTerrain();
            BuildPuzzles();
            BuildLevel1();
            BuildLevel2();
            BuildDecor();
            BuildRuntime(surface);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[MountainBuilder] Mountain rebuilt.");
        }

        // ------------------------------------------------------------------ grid

        /// <summary>World point from cell coordinates (i, j may be fractional) and a world height.</summary>
        static Vector3 P(float i, float j, float y) => new Vector3(i * C, y, j * C);

        /// <summary>Top level of a mountain cell (shared by both eras before the chasm / ravine are cut out).</summary>
        static int MountainLevel(int i, int j)
        {
            if (i <= 2 && j <= 2) return 4; // hut plateau
            if (i <= 4 && j <= 4) return 3;
            if (i <= 6 && j <= 6) return 2;
            if (i <= 8 && j <= 8) return 1;
            return 0;                        // front ledge (j 9-10) and east ledge (i 9)
        }

        static bool IsChasm(int i, int j) => i == 3 && j <= 2;              // L3 strip beside the hut, gone in level 2
        static bool IsRavine(int i, int j) => (i == 7 || i == 8) && j == 4; // L1 strip, gone in level 2
        static bool IsTrench(int i, int j) => (i == 3 || i == 4) && j == 2; // under the rotating bridge, both levels
        static bool IsPillarCell(int i, int j) => i == 7 && j == 9;          // the stone-pillar steps fill this cell

        // ------------------------------------------------------------------ terrain (both eras)

        static void BuildTerrain()
        {
            var t = Group("Terrain");
            var cubes = Group("Cubes", t);
            var pastFill = Group("PastOnly_Fill", t, EraMask.PastOnly);

            for (int i = 0; i <= 9; i++)
            for (int j = 0; j <= 10; j++)
            {
                int top = MountainLevel(i, j);
                string name = $"Cell_{i}_{j}";
                if (IsPillarCell(i, j)) continue;
                if (IsTrench(i, j))
                {
                    Column(name, i, j, Base, 1, "Pit", cubes); // 4 m deep in both eras
                }
                else if (IsChasm(i, j))
                {
                    Column(name, i, j, Base, 1, "Pit", cubes);               // chasm floor, 4 m below its rim
                    Column(name + "_Fill", i, j, 1, top, "Grass", pastFill); // still solid in level 1
                }
                else if (IsRavine(i, j))
                {
                    var r = Group(name, cubes);
                    Box("Floor", P(i, j, -2f), P(i + 1, j + 1, -1.2f), Shade("Rock", i, j, Base), r);
                    Box("FloorTop", P(i, j, -1.2f), P(i + 1, j + 1, -1f), Shade("Pit", i, j, 0), r);
                    var fill = Group(name + "_Fill", pastFill);
                    Box("FillBase", P(i, j, -1f), P(i + 1, j + 1, 0f), Shade("Rock", i, j, Base), fill);
                    Column("FillTop", i, j, 0, 1, "Grass", fill);
                }
                else Column(name, i, j, Base, top, "Grass", cubes);
            }

            var river = Group("River", t);
            for (int i = 0; i <= 9; i++)
            for (int j = 11; j <= 12; j++)
                Box($"Bed_{i}_{j}", P(i, j, -2f), P(i + 1, j + 1, -1.4f), Shade("RiverBed", i, j, 0), river, false);
            Box("Water", P(0, 11, -1.4f), P(10, 13, -0.6f), "Water", river, false);

            var village = Group("Village", t);
            for (int i = 0; i <= 9; i++)
            for (int j = 13; j <= 15; j++)
                Column($"Village_{i}_{j}", i, j, Base, 0, "Sand", village);

            CellStairs("Stairs_L1_L2", 7, 2, 1, StairDir.TowardMinusX, "Stone", t);

            // bush on L3 where the bird is trapped (stays in both eras)
            var bush = Group("Bush", t);
            var bushBlock = Box("BushBlock", new Vector3(2.3f, 6, 6.3f), new Vector3(3.7f, 7.2f, 7.7f), "Leaf", bush);
            var bushArt = Art(a => a.bush);
            if (bushArt)
            {
                HideMesh(bushBlock);
                Visual(bushArt, "BushModel", bush, new Vector3(3, 6, 7), 0, Vector3.one * 0.6f);
            }
            else Shape(PrimitiveType.Sphere, "BushTop", new Vector3(3, 7.2f, 7), new Vector3(1.4f, 0.8f, 1.4f), "Leaf", bush);

            // hut on the L4 plateau (stays in both eras), door facing +X at z = 2
            var hut = Group("Hut", t);
            var walls = Box("Walls", new Vector3(0.8f, 8, 0.6f), new Vector3(3.6f, 10.2f, 3.4f), "HutWall", hut);
            var hutArt = Art(a => a.hut);
            if (hutArt)
            {
                // model walls are 1.3 (x) x 0.9 (z) with the door facing +Z: turned to +X and scaled onto the 2.8 x 2.8 walls
                HideMesh(walls);
                Visual(hutArt, "HutModel", hut, new Vector3(2.2f, 8, 2.0f), 90, new Vector3(2.15f, 2.4f, 3.11f));
                return;
            }
            Box("RoofLow", new Vector3(0.5f, 10.2f, 0.3f), new Vector3(3.9f, 10.7f, 3.7f), "Roof", hut, false);
            Box("RoofHigh", new Vector3(1.2f, 10.7f, 1.0f), new Vector3(3.2f, 11.2f, 3.0f), "Roof", hut, false);
            Box("RoofTop", new Vector3(1.8f, 11.2f, 1.6f), new Vector3(2.6f, 11.6f, 2.4f), "Roof", hut, false);
            Box("Door", new Vector3(3.6f, 8, 1.5f), new Vector3(3.68f, 9.5f, 2.5f), "Door", hut, false);
        }

        // ------------------------------------------------------------------ puzzles (both eras, state carries over)

        static void BuildPuzzles()
        {
            var pz = Group("Puzzles");

            // 1) the L0-L1 stairs on cell (7, 9) are four stone pillars, lowest (S1) at the south edge z = 20.
            //    Every step must be up to climb (a missing step leaves a 1 m rise). Plates on (4..6, 9) each toggle two.
            var steps = Group("PillarSteps", pz);
            var pillars = new RisingPillar[4];
            int[] startUp = { 1, 0, 1, 0 };
            for (int k = 0; k < 4; k++)
            {
                float z1 = 20f - k * 0.5f, z0 = z1 - 0.5f;
                var go = new GameObject($"Step{k + 1}");
                go.transform.SetParent(steps, false);
                go.transform.position = new Vector3(15f, 0f, (z0 + z1) * 0.5f);
                go.AddComponent<BoxCollider>();
                var body = Box("Body", new Vector3(14f, -2f, z0), new Vector3(16f, 0f, z1), (k & 1) == 0 ? "Stone" : "StoneDark", go.transform, false);
                var p = go.AddComponent<RisingPillar>();
                p.id = $"step{k + 1}";
                p.bottom = Base * C;
                p.downTop = 0f;
                p.upTop = (k + 1) * 0.5f;
                p.footprint = new Vector2(C, 0.5f);
                p.body = body.transform;
                p.initialState = startUp[k];
                p.solvedState = 1;
                p.SetStateInstant(p.initialState);
                pillars[k] = p;
            }
            Plate("PlateA", new Vector3(9, 0, 19), new[] { 0, 1 }, pillars, pz);
            Plate("PlateB", new Vector3(11, 0, 19), new[] { 1, 2 }, pillars, pz);
            Plate("PlateC", new Vector3(13, 0, 19), new[] { 2, 3 }, pillars, pz);

            // 2) a plank bridge on a post in the trench (3..4, 2). Along Z it links the L3 terrace (4, 3) with the strip
            //    beside the hut (4, 1); it starts turned along X. The winch is on the terrace side only, so level 1 always
            //    ends with the bridge spanning the trench.
            var bridgeGo = new GameObject("RotatingBridge");
            bridgeGo.transform.SetParent(pz, false);
            bridgeGo.transform.position = new Vector3(9, 6, 5);
            Box("Plank", new Vector3(8.1f, 5.85f, 3.2f), new Vector3(9.9f, 6.12f, 6.8f), "Wood", bridgeGo.transform);
            Box("EdgeL", new Vector3(8.1f, 6.12f, 3.2f), new Vector3(8.25f, 6.2f, 6.8f), "WoodDark", bridgeGo.transform, false);
            Box("EdgeR", new Vector3(9.75f, 6.12f, 3.2f), new Vector3(9.9f, 6.2f, 6.8f), "WoodDark", bridgeGo.transform, false);
            // post moves with the plank; it reaches 1 m into the trench floor so it still stands on it when raised
            Shape(PrimitiveType.Cylinder, "Post", new Vector3(9, 3.425f, 5), new Vector3(0.6f, 2.425f, 0.6f), "Stone", bridgeGo.transform);
            var bridge = bridgeGo.AddComponent<RotatingBridge>();
            bridge.id = "bridge";
            bridge.baseYaw = 0f;
            bridge.restPosition = bridgeGo.transform.position;
            bridge.initialState = 1;
            bridge.solvedState = 0;
            bridge.SetStateInstant(bridge.initialState);

            var crankGo = Trigger("BridgeWinch", new Vector3(7.0f, 6, 6.6f), new Vector3(1.0f, 1.4f, 1.0f), pz);
            Shape(PrimitiveType.Cylinder, "Post", new Vector3(7.0f, 6.4f, 6.6f), new Vector3(0.22f, 0.4f, 0.22f), "Wood", crankGo.transform);
            var handle = Point("Handle", new Vector3(7.0f, 6.9f, 6.6f), crankGo.transform);
            Shape(PrimitiveType.Cylinder, "Hub", handle.position, new Vector3(0.4f, 0.06f, 0.4f), "WoodDark", handle);
            Box("SpokeX", new Vector3(6.45f, 6.86f, 6.56f), new Vector3(7.55f, 6.94f, 6.64f), "WoodDark", handle, false);
            Box("SpokeZ", new Vector3(6.96f, 6.86f, 6.05f), new Vector3(7.04f, 6.94f, 7.15f), "WoodDark", handle, false);
            var crank = crankGo.AddComponent<BridgeCrank>();
            crank.prompt = "转动绞盘，旋转木桥";
            crank.range = 0.7f;
            crank.interactionPoint = Point("InteractionPoint", new Vector3(7.0f, 6, 7.45f), crankGo.transform);
            crank.bridge = bridge;
            crank.handle = handle;
        }

        /// <summary>A pressure plate at <paramref name="center"/> that toggles the given steps. Its dots, laid out
        /// south to north like the steps, show which steps it moves.</summary>
        static void Plate(string name, Vector3 center, int[] toggles, RisingPillar[] pillars, Transform parent)
        {
            var go = Trigger(name, center, new Vector3(1.4f, 0.5f, 1.4f), parent);
            var top = Point("Top", center, go.transform);
            Box("Slab", center + new Vector3(-0.65f, 0, -0.65f), center + new Vector3(0.65f, 0.05f, 0.65f), "Stone", top, false);
            var targets = new RisingPillar[toggles.Length];
            for (int n = 0; n < toggles.Length; n++) targets[n] = pillars[toggles[n]];
            for (int k = 0; k < pillars.Length; k++)
            {
                float z = center.z + 0.45f - k * 0.3f;
                bool on = System.Array.IndexOf(toggles, k) >= 0;
                Box("Dot" + (k + 1), new Vector3(center.x - 0.1f, 0.05f, z - 0.1f), new Vector3(center.x + 0.1f, 0.08f, z + 0.1f), on ? "Marker" : "Pit", top, false);
            }
            var plate = go.AddComponent<PressurePlate>();
            plate.prompt = "踩下石板";
            plate.range = 0.35f;
            plate.interactionPoint = Point("InteractionPoint", center, go.transform);
            plate.targets = targets;
            plate.top = top;
        }

        // ------------------------------------------------------------------ level 1 (past)

        static void BuildLevel1()
        {
            var p = Group("Level1_Past", null, EraMask.PastOnly);

            // the two stairs the landslides take away in level 2
            CellStairs("Stairs_L2_L3", 5, 3, 2, StairDir.TowardMinusX, "Stone", p); // lands south of the trench
            CellStairs("Stairs_L3_L4", 3, 1, 3, StairDir.TowardMinusX, "Stone", p);

            // narrow wooden bridge over the river (one cube wide)
            var bridge = Group("Bridge", p);
            var deck = Box("Deck", new Vector3(14, -0.25f, 21.4f), new Vector3(16, 0.1f, 26.6f), "Wood", bridge);
            var bridgeArt = Art(a => a.bridge);
            if (bridgeArt)
            {
                HideMesh(deck);
                Visual(bridgeArt, "BridgeModel", bridge, new Vector3(15, 0.1f, 24), 0, new Vector3(0.5f, 1f, 0.58f));
            }
            else
            {
                Box("RailL", new Vector3(14, 0.1f, 22), new Vector3(14.15f, 0.7f, 26), "Wood", bridge, false);
                Box("RailR", new Vector3(15.85f, 0.1f, 22), new Vector3(16, 0.7f, 26), "Wood", bridge, false);
            }

            // stranded fish in a drying puddle on the narrow east ledge
            Shape(PrimitiveType.Cylinder, "Puddle", new Vector3(19, 0.01f, 9), new Vector3(1.5f, 0.02f, 1.5f), "Water", p);
            var fishGo = Trigger("StrandedFish", new Vector3(19, 0, 9), new Vector3(1.6f, 1.2f, 1.6f), p);
            var fish = fishGo.AddComponent<StrandedFish>();
            fish.prompt = "捡起翻肚皮的小鱼";
            fish.interactionPoint = Point("InteractionPoint", new Vector3(19, 0, 10.6f), fishGo.transform);
            var fishVisual = new GameObject("Visual").transform;
            fishVisual.SetParent(fishGo.transform, false);
            var smallFishArt = Art(a => a.smallFish);
            if (smallFishArt) Visual(smallFishArt, "SmallFishModel", fishVisual, Vector3.zero);
            else SmallFish(fishVisual);
            fish.visual = fishVisual;

            // river edge where the fish is released, just east of the bridge
            var rz = Trigger("FishReleaseZone", new Vector3(17, 0, 22.4f), new Vector3(2.6f, 1.6f, 2.6f), p, new Vector3(0, -0.2f, 0));
            var release = rz.AddComponent<FishReleaseZone>();
            release.prompt = "把小鱼放回河里";
            release.range = 1.2f;
            release.interactionPoint = Point("InteractionPoint", new Vector3(17, 0, 21.0f), rz.transform);
            release.splashPoint = Point("SplashPoint", new Vector3(17, -0.7f, 24), rz.transform);
            release.swimDirection = new Vector3(1, 0, 0);
            release.marker = Shape(PrimitiveType.Cylinder, "Marker", new Vector3(17, 0.03f, 21.2f), new Vector3(1.2f, 0.02f, 1.2f), "Marker", rz.transform);

            // planting spots: tree on L1 next to the future ravine, vine on L2 at the foot of the L3 cliff (x = 10)
            PlantSpot("TreeSpot", PlantingSpot.PlantType.Tree, new Vector3(17, 2, 11.2f), new Vector3(17, 2, 12.6f), p);
            PlantSpot("VineSpot", PlantingSpot.PlantType.Vine, new Vector3(10.9f, 4, 3.0f), new Vector3(12.2f, 4, 3.0f), p);

            // small bird tangled in a net on the bush (bush front face z = 7.7)
            var birdGo = Trigger("TrappedBird", new Vector3(3, 6, 7.75f), new Vector3(2.0f, 2.0f, 1.4f), p, new Vector3(0, 1, 0));
            var trapped = birdGo.AddComponent<TrappedBird>();
            trapped.prompt = "解开缠住小鸟的网";
            trapped.interactionPoint = Point("InteractionPoint", new Vector3(3, 6, 9.1f), birdGo.transform);
            var bird = new GameObject("Bird").transform;
            bird.SetParent(birdGo.transform, false);
            bird.localPosition = new Vector3(0, 0.9f, 0.15f);
            var smallBirdArt = Art(a => a.smallBird);
            if (smallBirdArt) Visual(smallBirdArt, "SmallBirdModel", bird, Vector3.zero, 25); // turned a little towards the camera
            else SmallBird(bird);
            trapped.bird = bird;
            var net = new GameObject("Net").transform;
            net.SetParent(birdGo.transform, false);
            net.localPosition = new Vector3(0, 0.9f, 0.4f);
            var netArt = Art(a => a.net);
            if (netArt) Visual(netArt, "NetModel", net, Vector3.zero);
            else
            {
                for (int i = -2; i <= 2; i++)
                {
                    Shape(PrimitiveType.Cube, "NetV", new Vector3(i * 0.22f, 0, 0), new Vector3(0.03f, 1.0f, 0.03f), "Net", net, false, null, true);
                    Shape(PrimitiveType.Cube, "NetH", new Vector3(0, i * 0.2f, 0), new Vector3(1.0f, 0.03f, 0.03f), "Net", net, false, null, true);
                }
            }
            trapped.net = net.gameObject;

            // goal: the hut door
            var hutGoal = new GameObject("Goal_HutDoor");
            hutGoal.transform.SetParent(p, false);
            hutGoal.transform.position = new Vector3(4.6f, 8, 2.0f);
            var g = hutGoal.AddComponent<GoalZone>();
            g.kind = GoalZone.Kind.Hut;
            g.radius = 1.0f;
        }

        // ------------------------------------------------------------------ level 2 (future)

        static void BuildLevel2()
        {
            var f = Group("Level2_Future", null, EraMask.FutureOnly);

            // fallback routes: rubble ramps left by the landslides (one cube each), plus a stone ford across the river
            RubbleStairs("Rubble_L4_L3", 0, 3, 3, f); // hut plateau down to the west end of L3
            RubbleStairs("Rubble_L3_L2", 4, 5, 2, f); // L3 corner down to L2
            RubbleStairs("Rubble_L2_L1", 0, 7, 1, f); // far west: L2 down to L1
            var ford = Group("StoneFord", f);
            FordStone("Stone1", new Vector3(1.0f, -1.5f, 21.7f), new Vector3(3.6f, -0.1f, 23.3f), ford, 0);
            FordStone("Stone2", new Vector3(1.3f, -1.5f, 23.1f), new Vector3(3.9f, -0.2f, 24.7f), ford, 180);
            FordStone("Stone3", new Vector3(1.0f, -1.5f, 24.5f), new Vector3(3.6f, -0.05f, 26.3f), ford, 0);

            // damage: rocks in the chasm and the ravine, where the L2-L3 stairs were, and the washed-away bridge
            var dmg = Group("Damage", f);
            Rock(dmg, new Vector3(7, 2.3f, 1.2f), 0.8f);
            Rock(dmg, new Vector3(7.2f, 2.25f, 4.4f), 0.6f);
            Rock(dmg, new Vector3(15.2f, -0.75f, 9), 0.7f);
            Rock(dmg, new Vector3(17, -0.7f, 8.8f), 0.8f);
            Rock(dmg, new Vector3(10.7f, 4.25f, 6.5f), 0.7f);
            Rock(dmg, new Vector3(11.3f, 4.2f, 7.5f), 0.5f);
            Box("BridgeStubL", new Vector3(14.0f, -0.3f, 21.4f), new Vector3(14.4f, 0.35f, 21.8f), "Wood", dmg, false);
            Box("BridgeStubR", new Vector3(15.6f, -0.3f, 26.2f), new Vector3(16.0f, 0.35f, 26.6f), "Wood", dmg, false);

            // helper: grown bird carries the player over the chasm, from the hut to the L3 strip
            var birdPath = Group("BigBirdPath", f);
            var bigBirdGo = Trigger("BigBird", new Vector3(5, 8, 0.8f), new Vector3(2.2f, 2.6f, 2.0f), f, new Vector3(0, 1.2f, 0));
            SetEra(bigBirdGo, EraMask.FutureOnly, ProgressFlags.BirdRescued);
            BigBird(bigBirdGo.transform);
            var birdRide = bigBirdGo.AddComponent<RideHelper>();
            birdRide.prompt = "骑上长大的鸟，飞过缺口";
            birdRide.range = 1.2f;
            birdRide.interactionPoint = Point("InteractionPoint", new Vector3(5, 8, 1.9f), bigBirdGo.transform);
            birdRide.path = new[]
            {
                Point("WP1", new Vector3(6.0f, 10.5f, 1.4f), birdPath),
                Point("WP2", new Vector3(8.0f, 9.6f, 1.4f), birdPath),
                Point("WP3", new Vector3(9.0f, 6.0f, 1.0f), birdPath),
            };
            birdRide.dropPoint = Point("Drop", new Vector3(9.0f, 6, 2.6f), birdPath);
            birdRide.seatOffset = new Vector3(0, 2.3f, -0.2f);
            birdRide.speed = 4f;
            birdRide.bobAmplitude = 0.06f;

            // helper: grown fish ferries the player across the river where the bridge was
            var fishPath = Group("BigFishPath", f);
            var bigFishGo = Trigger("BigFish", new Vector3(15, -1.0f, 23.4f), new Vector3(2.2f, 1.8f, 3.4f), f, new Vector3(0, 0.5f, 0));
            SetEra(bigFishGo, EraMask.FutureOnly, ProgressFlags.FishRescued);
            BigFish(bigFishGo.transform);
            var fishRide = bigFishGo.AddComponent<RideHelper>();
            fishRide.prompt = "骑上长大的鱼，渡过河";
            fishRide.range = 1.2f;
            fishRide.interactionPoint = Point("InteractionPoint", new Vector3(15, 0, 21.2f), bigFishGo.transform);
            fishRide.path = new[] { Point("WP1", new Vector3(15, -1.0f, 24.6f), fishPath) };
            fishRide.dropPoint = Point("Drop", new Vector3(15, 0, 26.9f), fishPath);
            fishRide.seatOffset = new Vector3(0, 1.5f, 0.2f);
            fishRide.speed = 3f;
            fishRide.bobAmplitude = 0.1f;

            // helper: grown vine on the L3 cliff face (x = 10) is a climbable NavMeshLink down to L2
            var vine = Group("GrownVine", f);
            SetEra(vine.gameObject, EraMask.FutureOnly, ProgressFlags.VinePlanted);
            var vineArt = Art(a => a.grownVine);
            if (vineArt) Visual(vineArt, "GrownVineModel", vine, new Vector3(10, 4, 3), 90); // model face is local +Z -> world +X
            else
            {
                Box("VineSheet", new Vector3(10.0f, 4, 2.0f), new Vector3(10.25f, 6.25f, 4.0f), "Vine", vine, false);
                Box("VineTop", new Vector3(9.5f, 6, 2.0f), new Vector3(10.25f, 6.08f, 4.0f), "Vine", vine, false);
                for (int i = 0; i < 7; i++)
                {
                    var pos = new Vector3(10.3f, 4.3f + i * 0.27f, 2.1f + (i * 0.31f) % 1.8f);
                    Shape(PrimitiveType.Sphere, "Leaf", pos, Vector3.one * (0.35f + (i % 3) * 0.08f), "LeafLight", vine);
                }
            }
            var linkGo = new GameObject("VineLink");
            linkGo.transform.SetParent(vine, false);
            linkGo.transform.position = new Vector3(10, 5, 3);
            var link = linkGo.AddComponent<NavMeshLink>();
            link.startPoint = new Vector3(-0.7f, 1, 0);
            link.endPoint = new Vector3(1.0f, -1, 0);
            link.width = 1.0f;
            link.bidirectional = true;
            var climbGo = Trigger("VineClimb", new Vector3(10.2f, 5, 3), new Vector3(0.8f, 2.6f, 2.2f), vine, Vector3.zero);
            var climb = climbGo.AddComponent<ClimbSpot>();
            climb.prompt = "顺着藤蔓爬下去";
            climb.range = 0.9f;
            climb.top = Point("Top", new Vector3(9.0f, 6, 3), climbGo.transform);
            climb.bottom = Point("Bottom", new Vector3(11.2f, 4, 3), climbGo.transform);

            // helper: the grown tree fell north across the L1 ravine (plain walkable collider)
            var tree = Group("FallenTree", f);
            SetEra(tree.gameObject, EraMask.FutureOnly, ProgressFlags.TreePlanted);
            var trunk = Box("Trunk", new Vector3(15.8f, 1.95f, 7.15f), new Vector3(18.2f, 2.35f, 10.85f), "Trunk", tree);
            var treeArt = Art(a => a.fallenTree);
            if (treeArt)
            {
                HideMesh(trunk); // the walkable collider stays; the model's log top sits flush with it
                Visual(treeArt, "FallenTreeModel", tree, new Vector3(17, 2.35f, 9.0f));
            }
            else
            {
                Shape(PrimitiveType.Sphere, "Canopy1", new Vector3(17.4f, 2.9f, 5.8f), new Vector3(2.4f, 1.6f, 2.4f), "Leaf", tree);
                Shape(PrimitiveType.Sphere, "Canopy2", new Vector3(17.8f, 2.6f, 4.4f), new Vector3(1.8f, 1.3f, 1.8f), "LeafLight", tree);
                Shape(PrimitiveType.Cylinder, "Stump", new Vector3(17, 2.25f, 11.6f), new Vector3(0.6f, 0.25f, 0.6f), "Trunk", tree);
            }

            // goal: back in the village
            var villageGoal = new GameObject("Goal_Village");
            villageGoal.transform.SetParent(f, false);
            villageGoal.transform.position = new Vector3(18, 0, 29);
            var g = villageGoal.AddComponent<GoalZone>();
            g.kind = GoalZone.Kind.Village;
            g.radius = 1.5f;

            // overgrowth (visual only, kept off the walking routes)
            Shrub(f, new Vector3(19, 0, 2.5f), 1.0f);
            Shrub(f, new Vector3(19, 0, 16.5f), 1.0f);
            Shrub(f, new Vector3(1, 0, 19.2f), 1.1f);
            Shrub(f, new Vector3(13, 2, 15.2f), 0.9f);
            Shrub(f, new Vector3(1.2f, 4, 11), 1.0f);
        }

        // ------------------------------------------------------------------ decoration (both eras)

        static void BuildDecor()
        {
            var d = Group("Decor");
            Tree(d, new Vector3(5, 0, 19), 0.9f);
            Tree(d, new Vector3(11, 2, 15), 0.85f);
            Tree(d, new Vector3(15, 2, 1), 0.85f);
            Tree(d, new Vector3(3, 4, 11), 0.8f);
            Tree(d, new Vector3(1.2f, 0, 30.8f), 1.0f);
            Tree(d, new Vector3(13, 0, 31), 0.9f);

            // village: signpost and two cottages
            Shape(PrimitiveType.Cylinder, "SignPost", new Vector3(19.2f, 0.8f, 30.5f), new Vector3(0.15f, 0.8f, 0.15f), "Wood", d, true);
            Box("SignBoard", new Vector3(18.6f, 1.3f, 30.4f), new Vector3(19.8f, 1.8f, 30.6f), "Wood", d, false);
            Cottage(d, new Vector3(4.5f, 0, 30.4f));
            Cottage(d, new Vector3(9, 0, 30.4f));
        }

        // ------------------------------------------------------------------ runtime objects

        static void BuildRuntime(NavMeshSurface surface)
        {
            var rt = new GameObject(RuntimeName).transform;

            var pastSpawn = Point("Spawn_Past_Village", new Vector3(18, 0, 29), rt);
            pastSpawn.rotation = Quaternion.Euler(0, 225, 0);
            var futureSpawn = Point("Spawn_Future_Hut", new Vector3(4.8f, 8, 2.0f), rt);
            futureSpawn.rotation = Quaternion.Euler(0, 90, 0);

            // player
            var player = new GameObject("Player");
            player.transform.SetParent(rt, false);
            player.transform.position = pastSpawn.position + Vector3.up * 0.8f;
            Shape(PrimitiveType.Capsule, "Body", player.transform.position, new Vector3(0.8f, 0.8f, 0.8f), "Player", player.transform);
            Shape(PrimitiveType.Sphere, "Nose", player.transform.position + new Vector3(0, 0.25f, 0.33f), Vector3.one * 0.16f, "Eye", player.transform);
            var anchor = Point("CarryAnchor", player.transform.position + Vector3.up * 1.25f, player.transform);
            var agent = player.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f;
            agent.height = 1.6f;
            agent.baseOffset = 0.8f;
            agent.speed = 4.5f;
            agent.angularSpeed = 720f;
            agent.acceleration = 24f;
            agent.stoppingDistance = 0.05f;
            agent.enabled = false; // LevelDirector enables it after the NavMesh is built
            var pc = player.AddComponent<PlayerController>();
            pc.carryAnchor = anchor;

            // camera
            var cam = Camera.main;
            if (!cam)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("#F3EDE2");
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            var follow = cam.GetComponent<IsoCameraFollow>();
            if (!follow) follow = cam.gameObject.AddComponent<IsoCameraFollow>();
            follow.target = player.transform;
            cam.transform.rotation = Quaternion.Euler(follow.eulerAngles);
            cam.transform.position = player.transform.position + follow.targetOffset - cam.transform.forward * follow.distance;
            pc.cam = cam;

            // light and ambient: soft, pastel, low contrast
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                l.transform.rotation = Quaternion.Euler(50, 250, 0);
                l.intensity = 1.15f;
                l.color = Hex("#FFF4E3");
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.6f;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#E9EEF2");
            RenderSettings.ambientEquatorColor = Hex("#D9D4C8");
            RenderSettings.ambientGroundColor = Hex("#9C9182");

            // director
            var dirGo = new GameObject("LevelDirector");
            dirGo.transform.SetParent(rt, false);
            dirGo.AddComponent<HUD>();
            var director = dirGo.AddComponent<LevelDirector>();
            director.mountainRoot = root;
            director.surface = surface;
            director.player = pc;
            director.cameraFollow = follow;
            director.pastSpawn = pastSpawn;
            director.futureSpawn = futureSpawn;
        }

        // ------------------------------------------------------------------ prop recipes

        static void PlantSpot(string name, PlantingSpot.PlantType type, Vector3 center, Vector3 interactAt, Transform parent)
        {
            Box(name + "_Soil", center + new Vector3(-0.8f, 0, -0.7f), center + new Vector3(0.8f, 0.06f, 0.7f), "Soil", parent, false);
            var go = Trigger(name, center, new Vector3(1.8f, 1.2f, 1.8f), parent, new Vector3(0, 0.5f, 0));
            var spot = go.AddComponent<PlantingSpot>();
            spot.type = type;
            spot.prompt = type == PlantingSpot.PlantType.Tree ? "种下一棵树苗" : "种下一株藤蔓";
            spot.interactionPoint = Point("InteractionPoint", interactAt, go.transform);
            var sprout = new GameObject("Sprout").transform;
            sprout.SetParent(go.transform, false);
            sprout.localPosition = new Vector3(0, 0.06f, 0);
            var sproutArt = type == PlantingSpot.PlantType.Tree ? Art(a => a.sapling) : Art(a => a.vineSprout);
            if (sproutArt)
            {
                Visual(sproutArt, type == PlantingSpot.PlantType.Tree ? "SaplingModel" : "VineSproutModel", sprout, Vector3.zero);
            }
            else if (type == PlantingSpot.PlantType.Tree)
            {
                Shape(PrimitiveType.Cylinder, "Stem", sprout.position + Vector3.up * 0.3f, new Vector3(0.08f, 0.3f, 0.08f), "Trunk", sprout);
                Shape(PrimitiveType.Sphere, "Leaves", sprout.position + Vector3.up * 0.75f, new Vector3(0.5f, 0.45f, 0.5f), "LeafLight", sprout);
            }
            else
            {
                Shape(PrimitiveType.Cylinder, "Stem", sprout.position + Vector3.up * 0.25f, new Vector3(0.05f, 0.25f, 0.05f), "Vine", sprout);
                Shape(PrimitiveType.Sphere, "Leaf1", sprout.position + new Vector3(0.12f, 0.4f, 0), Vector3.one * 0.16f, "LeafLight", sprout);
                Shape(PrimitiveType.Sphere, "Leaf2", sprout.position + new Vector3(-0.1f, 0.28f, 0.05f), Vector3.one * 0.14f, "LeafLight", sprout);
                Shape(PrimitiveType.Sphere, "Leaf3", sprout.position + new Vector3(0, 0.52f, -0.06f), Vector3.one * 0.12f, "LeafLight", sprout);
            }
            sprout.gameObject.SetActive(false);
            spot.sprout = sprout;
        }

        static void SmallFish(Transform v)
        {
            Shape(PrimitiveType.Sphere, "Body", v.position, new Vector3(0.32f, 0.26f, 0.7f), "Fish", v);
            Shape(PrimitiveType.Cube, "Tail", v.position + new Vector3(0, 0, -0.42f), new Vector3(0.05f, 0.3f, 0.22f), "Fish", v);
            Shape(PrimitiveType.Sphere, "EyeL", v.position + new Vector3(0.12f, 0.05f, 0.2f), Vector3.one * 0.07f, "Eye", v);
            Shape(PrimitiveType.Sphere, "EyeR", v.position + new Vector3(-0.12f, 0.05f, 0.2f), Vector3.one * 0.07f, "Eye", v);
        }

        static void SmallBird(Transform b)
        {
            Shape(PrimitiveType.Sphere, "Body", b.position, new Vector3(0.42f, 0.38f, 0.42f), "Bird", b);
            Shape(PrimitiveType.Cube, "Beak", b.position + new Vector3(0, 0.03f, 0.23f), new Vector3(0.1f, 0.08f, 0.12f), "Beak", b);
            Shape(PrimitiveType.Sphere, "EyeL", b.position + new Vector3(0.11f, 0.08f, 0.17f), Vector3.one * 0.06f, "Eye", b);
            Shape(PrimitiveType.Sphere, "EyeR", b.position + new Vector3(-0.11f, 0.08f, 0.17f), Vector3.one * 0.06f, "Eye", b);
        }

        static void BigBird(Transform t)
        {
            var visual = new GameObject("Visual").transform;
            visual.SetParent(t, false);
            var m = Art(a => a.bigBird);
            if (m)
            {
                Visual(m, "BigBirdModel", visual, Vector3.zero);
                return;
            }
            Shape(PrimitiveType.Sphere, "Body", t.TransformPoint(0, 1.0f, 0), new Vector3(1.6f, 1.3f, 1.8f), "Bird", visual);
            Shape(PrimitiveType.Sphere, "Head", t.TransformPoint(0, 1.8f, 0.7f), Vector3.one * 0.9f, "Bird", visual);
            Shape(PrimitiveType.Cube, "Beak", t.TransformPoint(0, 1.75f, 1.25f), new Vector3(0.3f, 0.22f, 0.4f), "Beak", visual);
            Shape(PrimitiveType.Sphere, "WingL", t.TransformPoint(0.9f, 1.1f, -0.1f), new Vector3(0.4f, 0.9f, 1.4f), "Bird", visual);
            Shape(PrimitiveType.Sphere, "WingR", t.TransformPoint(-0.9f, 1.1f, -0.1f), new Vector3(0.4f, 0.9f, 1.4f), "Bird", visual);
            Shape(PrimitiveType.Sphere, "EyeL", t.TransformPoint(0.32f, 1.95f, 1.05f), Vector3.one * 0.14f, "Eye", visual);
            Shape(PrimitiveType.Sphere, "EyeR", t.TransformPoint(-0.32f, 1.95f, 1.05f), Vector3.one * 0.14f, "Eye", visual);
            foreach (Transform c in visual) c.rotation = t.rotation;
        }

        static void BigFish(Transform t)
        {
            var visual = new GameObject("Visual").transform;
            visual.SetParent(t, false);
            var m = Art(a => a.bigFish);
            if (m)
            {
                Visual(m, "BigFishModel", visual, Vector3.zero);
                return;
            }
            Shape(PrimitiveType.Sphere, "Body", t.TransformPoint(0, 0.3f, 0), new Vector3(1.6f, 0.9f, 3.0f), "Fish", visual);
            Shape(PrimitiveType.Cube, "Tail", t.TransformPoint(0, 0.3f, -1.7f), new Vector3(0.15f, 1.0f, 0.6f), "Fish", visual);
            Shape(PrimitiveType.Cube, "Fin", t.TransformPoint(0, 0.8f, -0.2f), new Vector3(0.1f, 0.4f, 0.8f), "Beak", visual);
            Shape(PrimitiveType.Sphere, "EyeL", t.TransformPoint(0.6f, 0.5f, 1.0f), Vector3.one * 0.18f, "Eye", visual);
            Shape(PrimitiveType.Sphere, "EyeR", t.TransformPoint(-0.6f, 0.5f, 1.0f), Vector3.one * 0.18f, "Eye", visual);
        }

        static void Tree(Transform parent, Vector3 basePos, float s)
        {
            var g = Group("Tree", parent);
            var trunk = Shape(PrimitiveType.Cylinder, "Trunk", basePos + Vector3.up * 0.5f * s, new Vector3(0.35f, 0.5f, 0.35f) * s, "Trunk", g, true);
            var m = Art(a => a.pineTree);
            if (m)
            {
                HideMesh(trunk); // keeps the trunk collider
                Visual(m, "PineModel", g, basePos, Yaw(basePos), Vector3.one * s);
                return;
            }
            Shape(PrimitiveType.Cube, "Crown1", basePos + Vector3.up * 1.6f * s, new Vector3(1.4f, 1.4f, 1.4f) * s, "Leaf", g, false, new Vector3(45, 45, 0));
            Shape(PrimitiveType.Cube, "Crown2", basePos + Vector3.up * 2.5f * s, new Vector3(0.9f, 0.9f, 0.9f) * s, "Leaf", g, false, new Vector3(45, 45, 0));
        }

        static void Shrub(Transform parent, Vector3 basePos, float s)
        {
            var g = Group("Shrub", parent);
            var m = Art(a => a.bush);
            if (m)
            {
                Visual(m, "ShrubModel", g, basePos, Yaw(basePos), Vector3.one * 0.48f * s);
                return;
            }
            Shape(PrimitiveType.Sphere, "A", basePos + new Vector3(0, 0.35f, 0) * s, new Vector3(1.2f, 0.8f, 1.2f) * s, "LeafLight", g);
            Shape(PrimitiveType.Sphere, "B", basePos + new Vector3(0.45f, 0.3f, 0.3f) * s, new Vector3(0.8f, 0.6f, 0.8f) * s, "Leaf", g);
        }

        static void Rock(Transform parent, Vector3 pos, float s)
        {
            var m = Art(a => a.rock);
            if (m)
            {
                Visual(m, "RockModel", parent, pos, Yaw(pos), Vector3.one * s);
                return;
            }
            Shape(PrimitiveType.Cube, "Rock", pos, new Vector3(1.2f, 0.7f, 1.0f) * s, "Rubble", parent, false, new Vector3(12, 35, 8));
        }

        static void Cottage(Transform parent, Vector3 basePos)
        {
            var g = Group("Cottage", parent);
            var walls = Box("Walls", basePos + new Vector3(-1.4f, 0, -1.1f), basePos + new Vector3(1.4f, 1.9f, 1.1f), "HutWall", g);
            var m = Art(a => a.hut);
            if (m)
            {
                HideMesh(walls); // hut model walls are 1.3 x 0.9: scaled to the 2.8 x 2.2 walls collider, door facing the camera
                Visual(m, "CottageModel", g, basePos, 0, new Vector3(2.15f, 2.0f, 2.45f));
                return;
            }
            Box("Roof", basePos + new Vector3(-1.7f, 1.9f, -1.4f), basePos + new Vector3(1.7f, 2.4f, 1.4f), "Roof", g, false);
            Box("RoofTop", basePos + new Vector3(-1.0f, 2.4f, -0.8f), basePos + new Vector3(1.0f, 2.8f, 0.8f), "Roof", g, false);
        }

        /// <summary>A one-cube rubble ramp on cell (i, j) climbing toward -Z from <paramref name="level"/> to the next level,
        /// as greybox step colliders dressed with the rubble model when there is one.</summary>
        static void RubbleStairs(string name, int i, int j, int level, Transform parent)
        {
            var g = CellStairs(name, i, j, level, StairDir.TowardMinusZ, "Rubble", parent);
            var m = Art(a => a.rubbleSlope);
            if (!m) return;
            foreach (Transform step in g) HideMesh(step.gameObject);
            // the model is authored for 3 wide x 1.6 deep x 2 high with its pivot at the low front edge centre
            Visual(m, "RubbleModel", g, P(i + 0.5f, j + 1, level * C), 0, new Vector3(C / 3f, C / 2f, C / 1.6f));
        }

        /// <summary>A walkable stepping stone in the river: box collider, dressed with the stone model when there is one.</summary>
        static void FordStone(string name, Vector3 min, Vector3 max, Transform parent, float yaw)
        {
            var box = Box(name, min, max, "Stone", parent);
            var m = Art(a => a.steppingStone);
            if (!m) return;
            HideMesh(box);
            // unit model (1 x 1 x 1, pivot at the bottom centre) scaled to the collider; yaw 0 or 180 keeps the extents
            Visual(m, name + "Model", parent, new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f), yaw, max - min);
        }

        // ------------------------------------------------------------------ art (ArtSet)

        /// <summary>The ArtSet prefab picked by <paramref name="pick"/>, or null when there is no ArtSet or nothing is assigned.</summary>
        static GameObject Art(System.Func<ArtSet, GameObject> pick)
        {
            if (!art) return null;
            var prefab = pick(art);
            return prefab ? prefab : null;
        }

        /// <summary>Adds a model as a purely visual child (local placement). Any collider on it is removed so the NavMesh never changes.</summary>
        static GameObject Visual(GameObject prefab, string name, Transform parent, Vector3 localPos, float yaw = 0f, Vector3? scale = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            go.transform.localScale = scale ?? Vector3.one;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return go;
        }

        /// <summary>Keeps a greybox object's collider (walkable or blocking) but drops its mesh, once a model covers it.</summary>
        static void HideMesh(GameObject go)
        {
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        }

        /// <summary>A stable pseudo-random yaw so repeated decor models don't all face the same way.</summary>
        static float Yaw(Vector3 p) => Mathf.Repeat(p.x * 73.1f + p.z * 41.7f, 360f);

        // ------------------------------------------------------------------ cubes

        /// <summary>
        /// A column of whole cubes on cell (i, j) from level <paramref name="from"/> up to level <paramref name="to"/>
        /// (top surface y = to * C). One collider covers the whole column; the visible cubes have none. The top cube gets a
        /// thin <paramref name="cap"/> (grass, sand...). Shades alternate like a checkerboard so every cube reads on its own.
        /// </summary>
        static Transform Column(string name, int i, int j, int from, int to, string cap, Transform parent)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.position = new Vector3((i + 0.5f) * C, 0f, (j + 0.5f) * C);
            var bc = g.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, (from + to) * 0.5f * C, 0f);
            bc.size = new Vector3(C, (to - from) * C, C);
            for (int k = from; k < to; k++)
            {
                bool top = k == to - 1 && cap != null;
                float y0 = k * C, y1 = (k + 1) * C;
                Box("Cube", P(i, j, y0), P(i + 1, j + 1, top ? y1 - CapH : y1), Shade("Rock", i, j, k), g, false);
                if (top) Box("Cap", P(i, j, y1 - CapH), P(i + 1, j + 1, y1), Shade(cap, i, j, k), g, false);
            }
            return g;
        }

        /// <summary>Checkerboard shade: odd cubes use the "Dark" partner material.</summary>
        static string Shade(string mat, int i, int j, int k) => ((i + j + k) & 1) == 0 ? mat : mat + "Dark";

        /// <summary>Stairs filling cell (i, j), climbing one cube from <paramref name="level"/> toward -X or -Z.</summary>
        static Transform CellStairs(string name, int i, int j, int level, StairDir dir, string mat, Transform parent) =>
            Stairs(name, i * C, (i + 1) * C, j * C, (j + 1) * C, level * C, (level + 1) * C, dir, mat, parent);

        // ------------------------------------------------------------------ primitives

        enum StairDir { TowardMinusZ, TowardMinusX }

        static Transform Group(string name, Transform parent = null, EraMask era = EraMask.Both, ProgressFlags requires = ProgressFlags.None)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent ? parent : root, false);
            if (era != EraMask.Both || requires != ProgressFlags.None) SetEra(g.gameObject, era, requires);
            return g;
        }

        static void SetEra(GameObject go, EraMask era, ProgressFlags requires = ProgressFlags.None)
        {
            var e = go.GetComponent<EraObject>();
            if (!e) e = go.AddComponent<EraObject>();
            e.era = era;
            e.requires = requires;
        }

        static GameObject Box(string name, Vector3 min, Vector3 max, string mat, Transform parent, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;
            go.transform.localScale = max - min;
            go.GetComponent<Renderer>().sharedMaterial = mats[mat];
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Shape(PrimitiveType type, string name, Vector3 worldPos, Vector3 scale, string mat, Transform parent,
            bool collider = false, Vector3? euler = null, bool localPos = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            if (localPos) go.transform.localPosition = worldPos; else go.transform.position = worldPos;
            if (euler.HasValue) go.transform.rotation = Quaternion.Euler(euler.Value);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mats[mat];
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static Transform Stairs(string name, float x0, float x1, float z0, float z1, float yBottom, float yTop, StairDir dir, string mat, Transform parent, int steps = 4)
        {
            var g = Group(name, parent);
            float rise = (yTop - yBottom) / steps;
            for (int k = 0; k < steps; k++)
            {
                float top = yBottom + (k + 1) * rise;
                if (dir == StairDir.TowardMinusZ)
                {
                    float d = (z1 - z0) / steps;
                    Box("Step" + k, new Vector3(x0, yBottom, z1 - (k + 1) * d), new Vector3(x1, top, z1 - k * d), mat, g);
                }
                else
                {
                    float d = (x1 - x0) / steps;
                    Box("Step" + k, new Vector3(x1 - (k + 1) * d, yBottom, z0), new Vector3(x1 - k * d, top, z1), mat, g);
                }
            }
            return g;
        }

        /// <summary>An interactable root with a trigger box that the NavMesh ignores.</summary>
        static GameObject Trigger(string name, Vector3 pos, Vector3 size, Transform parent, Vector3? center = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
            bc.center = center ?? new Vector3(0, size.y * 0.5f, 0);
            var mod = go.AddComponent<NavMeshModifier>();
            mod.ignoreFromBuild = true;
            return go;
        }

        static Transform Point(string name, Vector3 pos, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = pos;
            return t;
        }

        // ------------------------------------------------------------------ materials

        static void LoadMaterials()
        {
            mats.Clear();
            if (!AssetDatabase.IsValidFolder("Assets/_Prototype")) AssetDatabase.CreateFolder("Assets", "_Prototype");
            if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/_Prototype", "Materials");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var (name, hex) in Palette)
            {
                string path = $"{MatFolder}/M_{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(shader);
                    AssetDatabase.CreateAsset(m, path);
                }
                m.SetColor("_BaseColor", Hex(hex));
                m.SetFloat("_Smoothness", name == "Water" ? 0.6f : 0.12f);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                mats[name] = m;
            }
            AssetDatabase.SaveAssets();
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
