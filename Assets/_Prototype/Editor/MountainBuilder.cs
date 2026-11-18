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
    /// Builds the stepped pyramid for both eras from code (menu: Prototype/Rebuild Mountain).
    /// Everything it makes lives under "Mountain_Generated" and "Prototype_Runtime"; rebuilding replaces both.
    ///
    /// Layout (from the sketch, layout v2). The terrain is a 14 x 14 grid of 2 m cube columns rising out of the sea;
    /// cell (i, j) covers x [2i, 2i+2], z [2j, 2j+2]; tier L has its walkable top at y = 2L. The camera looks from +X+Z,
    /// so the +Z faces are on the right of the screen and the +X faces on the left. Tier by ring d = distance to the edge:
    ///     d 0-1 -> tier 1 (y 2)   d 2-3 -> tier 2 (y 4)   d 4 -> tier 3 (y 6)   d 5 -> tier 4 (y 8)   d 6 -> tier 5 (y 10, top)
    ///
    ///   A  dock (y 0) in front of the +Z side, x 0-16, z 32-38: player start, stranded fish, water to fill the bottle
    ///   B  stepping stones from the dock up to tier 1 (x 13-15.5, z 28-32)
    ///   C  empty water bottle on tier 1 (+Z side)
    ///   D  tier 1 cut through on the +X side (z 10-12); left of it (smaller z) the shining golden spot, only reachable later by the vine
    ///   E  valve on the tier-2 wall; it lowers the draw bridge that joins tier 2 (z 24) and the tower F on the dock (z 32), both at y 4
    ///   G  withered vine at the foot of the tier-3 cliff (+X side); next to it (smaller z) a broken log up to tier 3 that breaks after use
    ///   H  pile of rocks from tier 3 up to tier 4 (+Z side), climbed like the stump
    ///   I  tree stump against the top block (tier 4 to 5), with a bird's nest beside it
    ///      the clock on top turns the time: level 2 (same terrain, green, overgrown)
    ///   level 2: the big bird on top flies the player down a tier; the grown vine links tiers 3-2-1 down to the golden spot;
    ///            touching it brings the whale, which carries the player away.
    /// </summary>
    public static class MountainBuilder
    {
        public const string RootName = "Mountain_Generated";
        public const string RuntimeName = "Prototype_Runtime";
        public const int LayoutVersion = 10;
        const string MatFolder = "Assets/_Prototype/Materials";
        const string ArtSetPath = "Assets/_Prototype/Art/ArtSet.asset";
        const string SceneName = "Mountain";

        const float C = 2f;       // cube size
        const int N = 14;         // pyramid cells per side
        const int Base = -1;      // every column starts one cube below y = 0
        const float CapH = 0.25f; // grass cap on the top cube of a column

        // key positions (ground points), shared with PathValidator
        public static readonly Vector3 PastSpawn = new Vector3(8.5f, 0, 36.6f);
        public static readonly Vector3 FutureSpawn = new Vector3(14.6f, 10, 15.2f);
        public static readonly Vector3 FishPoint = new Vector3(11.5f, 0, 35.0f);
        // the shore slope running from dock A into the sea (towards the camera): fish release and bottle filling
        public static readonly Vector3 ShorePoint = new Vector3(10f, -0.4f, 39.2f);
        public static readonly Vector3 ReleasePoint = ShorePoint;
        public static readonly Vector3 FillPoint = ShorePoint;
        public static readonly Vector3 BottlePoint = new Vector3(19.5f, 2, 25.4f);
        public static readonly Vector3 ValvePoint = new Vector3(9.2f, 2, 25.2f);
        public static readonly Vector3 L2BridgeEnd = new Vector3(6f, 4, 22.5f);
        public static readonly Vector3 VinePoint = new Vector3(21.6f, 4, 13f);
        public static readonly Vector3 LogBottom = new Vector3(22.6f, 4, 10f);
        public static readonly Vector3 LogTop = new Vector3(19.0f, 6, 10f);
        public static readonly Vector3 RockBottom = new Vector3(17.0f, 6, 19.4f);
        public static readonly Vector3 RockTop = new Vector3(15.0f, 8, 17.2f);
        public static readonly Vector3 StumpBottom = new Vector3(17.5f, 8, 13.9f);
        public static readonly Vector3 StumpTop = new Vector3(15.2f, 10, 13f);
        public static readonly Vector3 ClockPoint = new Vector3(14.9f, 10, 14.9f);
        public static readonly Vector3 BirdPoint = new Vector3(13.7f, 10, 14.3f);
        public static readonly Vector3 BirdDrop = new Vector3(15f, 8, 17.1f);
        public static readonly Vector3 NestSide = new Vector3(17f, 8, 16.6f);
        public static readonly Vector3 VineTop = new Vector3(19.0f, 6, 13f);
        public static readonly Vector3 GoldenPoint = new Vector3(26.4f, 2, 5.2f);

        static Transform root;
        static ArtSet art;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static readonly (string name, string hex)[] Palette =
        {
            ("Grass", "#8FC660"), ("Rock", "#A99C8C"), ("Sand", "#E3D3A6"), ("Water", "#62B6E8"),
            ("RiverBed", "#6F8E9C"), ("Wood", "#B07A45"), ("Stone", "#D5D0C6"), ("Rubble", "#97918A"),
            ("Soil", "#7A5636"), ("Pit", "#4E4034"), ("Leaf", "#4E9A4F"), ("LeafLight", "#7DBB5C"),
            ("Trunk", "#8A5D3B"), ("HutWall", "#F1E6CF"), ("Roof", "#E2574A"), ("Door", "#5A4632"),
            ("Net", "#F7F7F7"), ("Bird", "#F4C431"), ("Beak", "#E8833A"), ("Fish", "#F27A32"),
            ("Eye", "#2C2A28"), ("Player", "#F8F7F2"), ("Marker", "#BFE6FF"), ("Vine", "#3F9447"),
            // checkerboard partners so every cube reads on its own
            ("GrassDark", "#83BA56"), ("RockDark", "#968877"), ("SandDark", "#D8C797"), ("PitDark", "#45392E"),
            ("RiverBedDark", "#668594"), ("StoneDark", "#C6C0B4"),
            // extra shades used only by the low-poly models (their FBX materials are remapped onto these)
            ("BirdLight", "#F8D96A"), ("BirdWing", "#E2A52B"), ("FishFin", "#F7A35C"), ("FishBelly", "#FBD2A6"),
            ("VineStem", "#6B7F3A"), ("WoodLight", "#C99A62"), ("WoodDark", "#7E5634"),
            // layout v2: withered past, lush future, props
            ("DryGrass", "#C9B26A"), ("DryGrassDark", "#BBA35E"), ("DeadWood", "#8C6A48"), ("DryReed", "#B79A58"),
            ("Gold", "#F2B21B"), ("Whale", "#5F7F8C"), ("WhaleBelly", "#C8D6DA"), ("Bottle", "#DCEFF5"),
            ("BottleCap", "#3A7BD5"), ("WaterDrop", "#3FA2E0"), ("Bubble", "#FFFFFF"), ("Moss", "#6E9F45"),
            ("Palm", "#3C8C44"), ("PalmLight", "#79C05A"), ("ClockFace", "#F7F1E3"), ("ClockRim", "#6B4A2E"),
            ("Valve", "#A4532E"), ("Feather", "#F2A23A"), ("FeatherLight", "#FFD36B"), ("Flower", "#F48FB1"),
            ("FlowerYellow", "#FFE066"),
            // layout v4: textured terrain, glass bottle, grass blades
            ("GroundDry", "#FFFFFF"), ("GroundLush", "#FFFFFF"), ("CliffDry", "#FFFFFF"), ("CliffLush", "#FFFFFF"),
            ("Glass", "#E4F6FC"), ("WaterFill", "#2F95E6"),
            ("GrassBlade", "#5C9C3D"), ("GrassBladeLight", "#8DC75A"), ("DryBlade", "#B29651"), ("DryBladeLight", "#D3BD7E"),
            // layout v6: weathered wood for the abandoned pier, tower and bridge
            ("OldWood", "#8B7A63"), ("OldWoodDark", "#5E5040"), ("OldWoodLight", "#A69378"),
            // layout v8: bark trunks, the hatching egg
            ("Bark", "#6A4A33"), ("WoodInner", "#CFA874"), ("Egg", "#F3ECDC"), ("EggSpeck", "#B8A586"), ("Crack", "#4E3F31"),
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
            root.gameObject.AddComponent<LayoutMarker>().version = LayoutVersion;
            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            var swap = root.gameObject.AddComponent<EraMaterialSwap>();
            swap.past = new[] { mats["DryGrass"], mats["DryGrassDark"], mats["GroundDry"], mats["CliffDry"] };
            swap.future = new[] { mats["Grass"], mats["GrassDark"], mats["GroundLush"], mats["CliffLush"] };

            BuildTerrain();
            BuildBridge();
            BuildLandmarks();
            BuildLevel1();
            BuildLevel2();
            BuildDecorPast();
            BuildDecorFuture();
            BuildRuntime(surface);

            swap.Apply(Era.Past);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[MountainBuilder] Pyramid (layout v2) rebuilt.");
        }

        /// <summary>After a script reload, rebuilds the open Mountain scene once if it still holds the old layout.</summary>
        [InitializeOnLoadMethod]
        static void AutoUpgrade()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var scene = EditorSceneManager.GetActiveScene();
                if (!scene.IsValid() || scene.name != SceneName) return;
                var existing = GameObject.Find(RootName);
                var marker = existing ? existing.GetComponent<LayoutMarker>() : null;
                if (marker && marker.version >= LayoutVersion) return;
                Debug.Log("[MountainBuilder] Old layout found in the Mountain scene: rebuilding it from the new sketch.");
                Build();
                EditorSceneManager.SaveScene(scene);
            };
        }

        // ------------------------------------------------------------------ grid

        static Vector3 P(float i, float j, float y) => new Vector3(i * C, y, j * C);

        const int NZ = 19; // rows 0-13 the island, 14-15 sea (stepping stones), 16-18 dock A

        /// <summary>
        /// Level of every cell (row = j, column = i): '.' sea, '0' a low rock ledge just above the water, 1-5 tiers.
        /// The camera never sees the -X / -Z sides, so most of them are cut away to the sea, with a ridge rising
        /// behind the top. Every cell on the player's routes keeps its original level.
        /// </summary>
        static readonly string[] Map =
        {
            "...........110", // j 0    golden ledge (i 11-13) runs to here
            "...........111", // j 1
            "........111111", // j 2
            "....1111111111", // j 3
            "....5443332211", // j 4    back ridge (i 4-6), vine foot at (11, 4) / (12, 4)
            "....45544322..", // j 5    gap D at (12-13, 5)
            "..114555432211", // j 6
            "..11345543220.", // j 7    a little cove on the +X shore
            "..11344443221.", // j 8
            "..113333332211", // j 9
            "..222222222211", // j 10
            "..222222222211", // j 11
            "..111111111110", // j 12
            "..11111111110.", // j 13
            "..............", // j 14
            "..............", // j 15
            ".0000000......", // j 16   dock A (now a rocky, sandy ledge)
            ".0000000......", // j 17
            "00000000......", // j 18
        };

        /// <summary>Walkable level of a cell, or int.MinValue for open sea.</summary>
        public static int Tier(int i, int j)
        {
            if (i < 0 || j < 0 || i >= N || j >= NZ) return int.MinValue;
            char c = Map[j][i];
            return c == '.' ? int.MinValue : c - '0';
        }

        static bool Exists(int i, int j) => Tier(i, j) != int.MinValue;

        // ------------------------------------------------------------------ terrain (both eras)

        static void BuildTerrain()
        {
            var t = Group("Terrain");
            // walkable / blocking shape: plain box colliders per cell (what the NavMesh sees)
            var cubes = Group("PyramidColliders", t);
            for (int i = 0; i < N; i++)
            for (int j = 0; j < NZ; j++)
            {
                if (!Exists(i, j)) continue;
                ColliderColumn($"Cell_{i}_{j}", i, j, Base, Tier(i, j), cubes);
            }
            // what you see: one sculpted mesh with uneven cliffs and crumbled edges, textured per era
            var mesh = Sculpt.Save(Sculpt.Pyramid(N, NZ, C, Base * C,
                (i, j) => Exists(i, j) ? Tier(i, j) * C : float.NegativeInfinity, CalmZones()), "PyramidMesh");
            var vis = new GameObject("PyramidVisual");
            vis.transform.SetParent(t, false);
            vis.AddComponent<MeshFilter>().sharedMesh = mesh;
            vis.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats["GroundDry"], mats["CliffDry"] };

            // A: the ledge itself is part of the sculpted island; what is left of an old pier lies on it
            var dock = Group("Dock_A", t);
            AbandonedPier(dock);
            ShoreRamp(dock);

            // the sea
            Box("Sea", new Vector3(-40, -1.4f, -40), new Vector3(80, -0.6f, 80), "Water", t, false);
        }

        /// <summary>Places where a prop sits against a cliff, so the cliff stays nearly flat there.</summary>
        static List<Rect> CalmZones() => new List<Rect>
        {
            new Rect(19.6f, 11.4f, 1.0f, 3.2f),  // G / grown vine on the tier-3 face
            new Rect(23.6f, 6.4f, 0.8f, 3.2f),   // grown vine on the tier-2 face
            new Rect(19.6f, 8.8f, 0.8f, 2.4f),   // the broken log
            new Rect(4.0f, 23.6f, 6.8f, 0.8f),   // bridge abutment and valve E
            new Rect(15.6f, 11.6f, 0.8f, 2.8f),  // stump I
            new Rect(13.6f, 17.6f, 4.4f, 0.8f),  // rock pile H
            new Rect(12.6f, 27.6f, 3.2f, 0.8f),  // stepping stones B landing
        };

        /// <summary>An invisible box collider for one cell, from level <paramref name="from"/> to <paramref name="to"/>.</summary>
        static void ColliderColumn(string name, int i, int j, int from, int to, Transform parent)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.position = new Vector3((i + 0.5f) * C, 0f, (j + 0.5f) * C);
            var bc = g.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, (from + to) * 0.5f * C, 0f);
            bc.size = new Vector3(C, (to - from) * C, C);
        }

        // ------------------------------------------------------------------ E / F: draw bridge at tier-2 height (both eras)

        static void BuildBridge()
        {
            var pz = Group("Bridge_EF");

            // F: a timber tower on the dock, top at y 4, with stairs up from the dock
            var f = Group("Tower_F", pz);
            var fCol = Box("Collider", new Vector3(4.5f, -2f, 32f), new Vector3(7.5f, 4f, 35f), "OldWood", f);
            HideMesh(fCol);
            Box("Deck", new Vector3(4.4f, 3.75f, 31.95f), new Vector3(7.6f, 4.0f, 35.1f), "OldWood", f, false);
            foreach (var (x, z) in new[] { (4.5f, 32f), (7.2f, 32f), (4.5f, 34.7f), (7.2f, 34.7f) })
                Box("Post", new Vector3(x, -0.6f, z), new Vector3(x + 0.3f, 3.75f, z + 0.3f), "OldWoodDark", f, false);
            Box("BeamFront", new Vector3(4.5f, 1.6f, 32.0f), new Vector3(7.5f, 1.85f, 32.25f), "OldWoodDark", f, false);
            Box("BeamBack", new Vector3(4.5f, 1.6f, 34.75f), new Vector3(7.5f, 1.85f, 35.0f), "OldWoodDark", f, false);
            Box("BeamSide", new Vector3(4.5f, 1.6f, 32.0f), new Vector3(4.75f, 1.85f, 35.0f), "OldWoodDark", f, false);
            Stick("Brace1", new Vector3(4.65f, 0f, 32.1f), new Vector3(4.65f, 3.7f, 34.9f), 0.08f, "OldWoodDark", f);
            Stick("Brace2", new Vector3(7.35f, 0f, 34.9f), new Vector3(7.35f, 3.7f, 32.1f), 0.08f, "OldWoodDark", f);
            Stairs("Stairs", 7.5f, 11.5f, 32.5f, 34.5f, 0f, 4f, StairDir.TowardMinusX, "OldWood", f, 8);

            // the bridge: two leaves hinged at tier 2 (z 24) and at F (z 32), raised = broken
            var bridgeGo = new GameObject("DrawBridge");
            bridgeGo.transform.SetParent(pz, false);
            var leafA = Point("LeafA_Hinge", new Vector3(6f, 4f, 24f), bridgeGo.transform);
            var leafB = Point("LeafB_Hinge", new Vector3(6f, 4f, 32f), bridgeGo.transform);
            BridgeLeaf(leafA, 24f, 28f);
            BridgeLeaf(leafB, 28f, 32f, true);
            var db = bridgeGo.AddComponent<DrawBridge>();
            db.id = "drawbridge";
            db.leafA = leafA;
            db.leafB = leafB;
            db.initialState = 0;
            db.solvedState = 1;
            db.SetStateInstant(db.initialState);

            // E: the valve wheel on the tier-2 wall, turned from tier 1
            var valveGo = Trigger("Valve_E", new Vector3(9.2f, 2f, 24.5f), new Vector3(2.0f, 2.6f, 1.2f), pz);
            Shape(PrimitiveType.Cylinder, "Pipe", new Vector3(9.2f, 3.2f, 24.1f), new Vector3(0.2f, 0.12f, 0.2f), "WoodDark", valveGo.transform, false, new Vector3(90, 0, 0));
            var wheel = Point("Wheel", new Vector3(9.2f, 3.2f, 24.25f), valveGo.transform);
            LShape(PrimitiveType.Cylinder, "Rim", Vector3.zero, new Vector3(1.0f, 0.05f, 1.0f), new Vector3(90, 0, 0), "Valve", wheel);
            LShape(PrimitiveType.Cylinder, "Hole", new Vector3(0, 0, 0.01f), new Vector3(0.78f, 0.05f, 0.78f), new Vector3(90, 0, 0), "WoodDark", wheel);
            LShape(PrimitiveType.Cube, "SpokeA", new Vector3(0, 0, 0.04f), new Vector3(0.9f, 0.1f, 0.08f), Vector3.zero, "Valve", wheel);
            LShape(PrimitiveType.Cube, "SpokeB", new Vector3(0, 0, 0.04f), new Vector3(0.1f, 0.9f, 0.08f), Vector3.zero, "Valve", wheel);
            LShape(PrimitiveType.Cylinder, "Hub", new Vector3(0, 0, 0.06f), new Vector3(0.24f, 0.06f, 0.24f), new Vector3(90, 0, 0), "Valve", wheel);
            LShape(PrimitiveType.Cylinder, "Grip", new Vector3(0.38f, 0.38f, 0.16f), new Vector3(0.08f, 0.1f, 0.08f), new Vector3(90, 0, 0), "WoodDark", wheel);
            var valve = valveGo.AddComponent<BridgeValve>();
            valve.prompt = "转动阀门，放下吊桥";
            valve.range = 0.7f;
            valve.interactionPoint = Point("InteractionPoint", ValvePoint, valveGo.transform);
            valve.bridge = db;
            valve.wheel = wheel;
            wheel.localScale = Vector3.one * 1.5f; // interactables read big
        }

        /// <summary>One bridge leaf from z0 to z1 (walkable deck top at y 4), built under its hinge.</summary>
        static void BridgeLeaf(Transform hinge, float z0, float z1, bool broken = false)
        {
            Box("Deck", new Vector3(4.5f, 3.75f, z0), new Vector3(7.5f, 4.0f, z1), "OldWood", hinge);
            Box("RailL", new Vector3(4.5f, 4.0f, z0), new Vector3(4.62f, 4.6f, z1), "OldWoodDark", hinge, false);
            if (!broken) Box("RailR", new Vector3(7.38f, 4.0f, z0), new Vector3(7.5f, 4.6f, z1), "OldWoodDark", hinge, false);
            else
            {
                // the right rail has rotted through: a stub and a snapped piece hanging off
                Box("RailRStub", new Vector3(7.38f, 4.0f, z1 - 1.3f), new Vector3(7.5f, 4.6f, z1), "OldWoodDark", hinge, false);
                Shape(PrimitiveType.Cube, "RailRSnapped", new Vector3(7.55f, 3.75f, z0 + 1.3f), new Vector3(0.12f, 0.12f, 1.6f), "OldWoodDark", hinge, false, new Vector3(-28f, 6f, 0));
            }
            for (float z = z0 + 0.5f; z < z1 - 0.1f; z += 0.5f)
                Box("Seam", new Vector3(4.62f, 4.0f, z - 0.02f), new Vector3(7.38f, 4.01f, z + 0.02f), "OldWoodDark", hinge, false);
        }

        /// <summary>A boulder (visual only) with a flat top at <paramref name="top"/>, standing on tier 3 (y 6).</summary>
        static void RockBox(Transform parent, string name, float x, float z, float sx, float sz, float top, float yaw)
        {
            const float bottom = 6f;
            var m = Art(a => a.steppingStone);
            if (m) Visual(m, name, parent, new Vector3(x, bottom, z), yaw, new Vector3(sx, top - bottom, sz));
            else Box(name, new Vector3(x - sx * 0.5f, bottom, z - sz * 0.5f), new Vector3(x + sx * 0.5f, top, z + sz * 0.5f), "Rubble", parent, false);
        }

        /// <summary>What is left of an old pier on the rocky ledge A: a few loose planks, rotten posts, a sunken ladder.</summary>
        /// <summary>A gentle sandy slope from the dock's camera-side edge down into the sea.</summary>
        static void ShoreRamp(Transform parent)
        {
            var g = Group("ShoreRamp", parent);
            const float z0 = 37.6f, zEnd = 42.6f, drop = 1.25f;
            float slope = drop / (zEnd - z0);
            float ang = Mathf.Atan(slope) * Mathf.Rad2Deg;
            Vector3 n = Quaternion.Euler(ang, 0, 0) * Vector3.up;
            // what you see: the whole slope, its lower end under the water
            {
                float len = new Vector2(zEnd - z0, drop).magnitude, th = 0.6f;
                Vector3 mid = new Vector3(10f, -drop * 0.5f, (z0 + zEnd) * 0.5f);
                Shape(PrimitiveType.Cube, "Slope", mid - n * th * 0.5f, new Vector3(3.4f, th, len), "Sand", g, false, new Vector3(ang, 0, 0));
                Shape(PrimitiveType.Cube, "SlopeEdgeL", mid - n * th * 0.5f + new Vector3(-1.75f, -0.05f, 0), new Vector3(0.5f, th, len * 0.96f), "SandDark", g, false, new Vector3(ang, 0, 0));
                Shape(PrimitiveType.Cube, "SlopeEdgeR", mid - n * th * 0.5f + new Vector3(1.75f, -0.05f, 0), new Vector3(0.5f, th, len * 0.96f), "SandDark", g, false, new Vector3(ang, 0, 0));
            }
            // what the NavMesh walks on: only down to the water line
            {
                const float zw = 40.2f;
                float len = (zw - z0) / Mathf.Cos(ang * Mathf.Deg2Rad), th = 0.4f;
                Vector3 mid = new Vector3(10f, -slope * (zw - z0) * 0.5f, (z0 + zw) * 0.5f);
                var col = new GameObject("WalkSlope");
                col.transform.SetParent(g, false);
                col.transform.position = mid - n * th * 0.5f;
                col.transform.rotation = Quaternion.Euler(ang, 0, 0);
                col.AddComponent<BoxCollider>().size = new Vector3(3.2f, th, len);
            }
            // a few pebbles at its sides
            foreach (var (pos, sc) in new[] { (new Vector3(8.1f, -0.35f, 39.0f), 0.55f), (new Vector3(11.9f, -0.5f, 39.8f), 0.7f),
                                              (new Vector3(12.1f, -0.15f, 38.4f), 0.4f), (new Vector3(7.9f, -0.75f, 41.0f), 0.6f) })
                Shape(PrimitiveType.Sphere, "Pebble", pos, new Vector3(sc, sc * 0.6f, sc * 0.85f), "Rock", g, false, new Vector3(0, sc * 90f, 8));
        }

        static void AbandonedPier(Transform parent)
        {
            var g = Group("OldPier", parent);
            // broken boardwalk from the stepping stones towards the stairs: planks missing, shifted, tilted
            var planks = new (float x, float z, float yaw, float tilt, float len)[]
            {
                (14.2f, 33.0f, 38f, 2f, 1.5f), (13.6f, 33.5f, 31f, -3f, 1.6f), (12.4f, 34.6f, 45f, 6f, 1.3f),
                (11.8f, 35.3f, 36f, -2f, 1.6f), (10.4f, 36.3f, 52f, 9f, 1.1f), (2.2f, 36.4f, 80f, -4f, 1.4f),
                (3.4f, 35.9f, 96f, 3f, 1.0f),
            };
            for (int k = 0; k < planks.Length; k++)
            {
                var pl = planks[k];
                Shape(PrimitiveType.Cube, "Plank" + k, new Vector3(pl.x, 0.05f, pl.z), new Vector3(pl.len, 0.08f, 0.32f),
                    (k & 1) == 0 ? "OldWood" : "OldWoodLight", g, false, new Vector3(0, pl.yaw, pl.tilt));
            }
            // rotten posts standing in the water around the ledge
            foreach (var (x, z, top, lean) in new[] { (0.6f, 39.0f, 0.7f, 6f), (6.6f, 38.8f, 0.35f, -9f), (16.7f, 32.9f, 0.9f, 4f),
                                                      (16.9f, 37.9f, 0.2f, -5f), (-0.4f, 34.6f, 0.5f, 10f) })
            {
                var q = Quaternion.Euler(lean, x * 37f, 0);
                Vector3 bottom = new Vector3(x, -1.6f, z);
                Stick("Post", bottom, bottom + q * Vector3.up * (top + 1.6f), 0.13f, "OldWoodDark", g);
            }
            // a plank adrift and the old ladder, half sunk
            Shape(PrimitiveType.Cube, "Adrift", new Vector3(3.6f, -0.55f, 39.8f), new Vector3(1.3f, 0.08f, 0.3f), "OldWood", g, false, new Vector3(0, 23f, 4f));
            Stick("LadderL", new Vector3(1.2f, 0.3f, 38.0f), new Vector3(1.0f, -1.6f, 40.0f), 0.06f, "OldWoodDark", g);
            Stick("LadderR", new Vector3(2.4f, 0.1f, 38.0f), new Vector3(2.5f, -1.6f, 40.0f), 0.06f, "OldWoodDark", g);
            for (int k = 0; k < 3; k++)
            {
                if (k == 1) continue; // a missing rung
                float zz = 38.25f + k * 0.55f, yy = 0.05f - k * 0.55f;
                Shape(PrimitiveType.Cube, "Rung" + k, new Vector3(1.75f, yy, zz), new Vector3(1.3f, 0.07f, 0.07f), "OldWood", g, false, new Vector3(0, 0, k * 4f));
            }
        }

        // ------------------------------------------------------------------ landmarks that exist in both eras

        static void BuildLandmarks()
        {
            var lm = Group("Landmarks");

            // B: stepping stones from the dock (y 0, z 32) up to tier 1 (y 2, z 28)
            var ford = Group("Stones_B", lm);
            FordStone("Stone1", new Vector3(13.0f, -1.5f, 30.67f), new Vector3(15.4f, 0.5f, 32.0f), ford, 0);
            FordStone("Stone2", new Vector3(13.1f, -1.5f, 29.33f), new Vector3(15.5f, 1.0f, 30.67f), ford, 180);
            FordStone("Stone3", new Vector3(13.0f, -1.5f, 28.0f), new Vector3(15.4f, 1.5f, 29.33f), ford, 0);

            // H: pile of rocks from tier 3 up to tier 4 on cell (7, 9)
            var h = Group("RockPile_H", lm);
            // boulders piled against the tier-4 wall at the east end of the tier-3 path; the path itself stays clear.
            // The climb is a NavMeshLink with a LinkPath, so the player scrambles up over the boulders, not through them.
            var link = AddLink("RockLink", RockBottom, RockTop, 1.2f, h);
            link.AddComponent<LinkPath>().points = new[] { RockBottom, new Vector3(16.4f, 7.0f, 18.7f), new Vector3(15.8f, 8.05f, 18.0f), RockTop };
            // stepping boulders just under the climbing line
            RockBox(h, "Step1", 16.64f, 18.98f, 0.85f, 0.7f, 6.42f, 0);
            RockBox(h, "Step2", 16.40f, 18.70f, 0.85f, 0.7f, 6.93f, 180);
            RockBox(h, "Step3", 16.16f, 18.42f, 0.85f, 0.7f, 7.33f, 0);
            RockBox(h, "Step4", 15.94f, 18.17f, 0.85f, 0.6f, 7.72f, 180);
            // bigger boulders on both sides of the climb
            RockBox(h, "Side1", 17.15f, 18.15f, 0.9f, 0.6f, 7.3f, 0);
            RockBox(h, "Side2", 17.55f, 18.85f, 0.7f, 0.7f, 6.6f, 180);
            RockBox(h, "Side3", 15.90f, 19.55f, 0.9f, 0.7f, 6.55f, 0);
            RockBox(h, "Side4", 15.35f, 19.00f, 1.0f, 0.8f, 7.05f, 180);
            RockBox(h, "Side5", 14.60f, 19.25f, 1.1f, 0.9f, 6.7f, 0);
            RockBox(h, "Side6", 14.85f, 18.45f, 1.0f, 0.8f, 7.55f, 180);
            RockBox(h, "Side7", 14.20f, 18.50f, 0.8f, 0.8f, 7.0f, 0);
            var rockGo = Trigger("RockClimbSpot", new Vector3(16.0f, 6f, 18.8f), new Vector3(3.4f, 2.6f, 2.0f), h);
            var rockClimb = rockGo.AddComponent<ClimbSpot>();
            rockClimb.prompt = "顺着石堆爬上去";
            rockClimb.range = 0.9f;
            rockClimb.top = Point("Top", RockTop, rockGo.transform);
            rockClimb.bottom = Point("Bottom", RockBottom, rockGo.transform);
            rockClimb.downText = "顺着石堆爬下去";
            rockClimb.upText = "顺着石堆爬上去";

            // I: a broken old trunk leaning against the top block, roots spread at its foot: a ramp to scramble up
            var stump = Group("Stump_I", lm);
            stump.gameObject.AddComponent<EraObject>().futureHiddenBy = ProgressFlags.TreePlanted;
            var stumpMesh = Sculpt.Save(Sculpt.Trunk("StumpTrunk",
                new[] { new Vector3(17.45f, 7.7f, 13.0f), new Vector3(16.8f, 8.7f, 13.02f), new Vector3(15.95f, 9.8f, 12.98f) },
                new[] { 0.58f, 0.48f, 0.42f }, new Vector3(16.7f, 8.75f, 13f), 41, true, false, true,
                new List<(float, Vector3, float, float)> { (0.55f, new Vector3(0.1f, 0.6f, -1f), 0.45f, 0.1f), (0.75f, new Vector3(0.3f, 0.4f, 1f), 0.35f, 0.08f) }),
                "StumpTrunk");
            MeshObject("Trunk", stumpMesh, stump, new Vector3(16.7f, 8.75f, 13f), "Bark", "WoodInner");

            var nest = Group("Nest", lm);
            Shape(PrimitiveType.Cylinder, "Bowl", new Vector3(17.1f, 8.14f, 15.1f), new Vector3(1.3f, 0.14f, 1.3f), "DeadWood", nest);
            for (int k = 0; k < 9; k++)
            {
                float a = k * 40f * Mathf.Deg2Rad;
                Vector3 c = new Vector3(17.1f + Mathf.Cos(a) * 0.62f, 8.32f, 15.1f + Mathf.Sin(a) * 0.62f);
                Shape(PrimitiveType.Capsule, "Twig" + k, c, new Vector3(0.16f, 0.38f, 0.16f), (k % 2) == 0 ? "DeadWood" : "Trunk", nest, false,
                    new Vector3(90, k * 40f + 90f, 0));
            }

            // the clock on top
            var clock = Group("Clock", lm);
            var cc = new Vector3(13.6f, 10f, 13.6f);
            Shape(PrimitiveType.Cylinder, "Pedestal", cc + new Vector3(0, 0.25f, 0), new Vector3(0.9f, 0.25f, 0.9f), "Stone", clock);
            Shape(PrimitiveType.Cylinder, "Post", cc + new Vector3(0, 0.85f, 0), new Vector3(0.2f, 0.4f, 0.2f), "ClockRim", clock);
            var face = Point("Face", cc + new Vector3(0, 2.3f, 0), clock);
            face.rotation = Quaternion.Euler(0, 45, 0); // local +Z faces the camera side (+X+Z)
            face.localScale = Vector3.one * 1.3f;
            LShape(PrimitiveType.Cylinder, "Rim", new Vector3(0, 0, -0.05f), new Vector3(2.3f, 0.08f, 2.3f), new Vector3(90, 0, 0), "ClockRim", face);
            LShape(PrimitiveType.Cylinder, "Dial", new Vector3(0, 0, 0.04f), new Vector3(2.0f, 0.06f, 2.0f), new Vector3(90, 0, 0), "ClockFace", face);
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f * Mathf.Deg2Rad;
                bool big = k % 3 == 0;
                LShape(PrimitiveType.Cube, "Tick" + k, new Vector3(Mathf.Sin(a) * 0.82f, Mathf.Cos(a) * 0.82f, 0.11f),
                    big ? new Vector3(0.08f, 0.2f, 0.03f) : new Vector3(0.05f, 0.1f, 0.03f), new Vector3(0, 0, -k * 30f), "ClockRim", face);
            }
            var hourHand = LPoint("HourHand", new Vector3(0, 0, 0.13f), face);
            LShape(PrimitiveType.Cube, "Hand", new Vector3(0, 0.27f, 0), new Vector3(0.11f, 0.55f, 0.03f), Vector3.zero, "Eye", hourHand);
            var minuteHand = LPoint("MinuteHand", new Vector3(0, 0, 0.16f), face);
            LShape(PrimitiveType.Cube, "Hand", new Vector3(0.35f, 0, 0), new Vector3(0.72f, 0.08f, 0.03f), Vector3.zero, "Eye", minuteHand);
            LShape(PrimitiveType.Sphere, "Cap", new Vector3(0, 0, 0.18f), Vector3.one * 0.14f, Vector3.zero, "ClockRim", face);
            // clickable only in level 1, so it never covers the big bird standing beside it in level 2
            var clockUse = Group("ClockInteraction", clock, EraMask.PastOnly);
            var clockGo = Trigger("TimeClock", cc, new Vector3(2.2f, 4.0f, 2.2f), clockUse);
            var tc = clockGo.AddComponent<TimeClock>();
            tc.prompt = "拨动时钟";
            tc.range = 0.8f;
            tc.interactionPoint = Point("InteractionPoint", ClockPoint, clockGo.transform);
            tc.hourHand = hourHand;
            tc.minuteHand = minuteHand;

            // the golden spot left of D (reachable only by the grown vine in level 2)
            var gold = Group("GoldenSpot", lm);
            var gc = new Vector3(26.6f, 2f, 4f);
            var glow = Shape(PrimitiveType.Cylinder, "Glow", gc + new Vector3(0, 0.03f, 0), new Vector3(2.4f, 0.02f, 2.4f), "Gold", gold);
            Shape(PrimitiveType.Sphere, "Orb", gc + new Vector3(0, 1.0f, 0), new Vector3(0.85f, 1.3f, 0.85f), "Gold", gold);
            var rays = Point("Rays", gc + new Vector3(0, 1.0f, 0), gold);
            for (int k = 0; k < 10; k++)
            {
                float yaw = k * 36f;
                var rot = Quaternion.Euler(k % 2 == 0 ? -25f : 10f, yaw, 0);
                Shape(PrimitiveType.Cube, "Ray" + k, rays.position + rot * Vector3.forward * (k % 2 == 0 ? 1.35f : 1.05f),
                    new Vector3(0.1f, 0.1f, k % 2 == 0 ? 1.1f : 0.7f), "Gold", rays, false, rot.eulerAngles);
            }
            var goldGo = Trigger("Golden_Finale", gc, new Vector3(2.6f, 2.4f, 2.6f), gold);
            var fin = goldGo.AddComponent<WhaleFinale>();
            fin.prompt = "触碰金色的光";
            fin.range = 0.9f;
            fin.interactionPoint = Point("InteractionPoint", GoldenPoint, goldGo.transform);
            fin.glow = glow.transform;
            fin.rays = rays;
            finale = fin; // whale and its paths are filled in by BuildLevel2
        }

        static WhaleFinale finale;

        // ------------------------------------------------------------------ level 1 (past)

        static void BuildLevel1()
        {
            var p = Group("Level1_Past", null, EraMask.PastOnly);

            // A: stranded fish in a puddle on the dock, released over the dock's front edge
            Shape(PrimitiveType.Cylinder, "Puddle", new Vector3(11.5f, 0.01f, 36.2f), new Vector3(2.2f, 0.02f, 2.2f), "Water", p);
            var fishGo = Trigger("StrandedFish", new Vector3(11.5f, 0, 36.2f), new Vector3(2.2f, 1.6f, 2.2f), p);
            var fish = fishGo.AddComponent<StrandedFish>();
            fish.prompt = "捡起翻肚皮的小鱼";
            fish.interactionPoint = Point("InteractionPoint", FishPoint, fishGo.transform);
            var fishVisual = new GameObject("Visual").transform;
            fishVisual.SetParent(fishGo.transform, false);
            // a little whale: same shape and colours as the whale of the ending, so the player links the two
            var mini = LPoint("MiniWhale", Vector3.zero, fishVisual);
            WhaleModel(mini, false);
            mini.localScale = Vector3.one * 0.13f;
            fish.visual = fishVisual;
            fishVisual.localScale = Vector3.one * 1.7f;

            // A: the shore slope: standing on it, the fish is released / the bottle filled from the item bar
            var shoreGo = new GameObject("ShoreZone");
            shoreGo.transform.SetParent(p, false);
            shoreGo.transform.position = new Vector3(10f, -0.3f, 39.3f);
            var shore = shoreGo.AddComponent<ShoreZone>();
            shore.size = new Vector3(3.6f, 3f, 2.8f);
            shore.fishEntry = Point("FishEntry", new Vector3(10f, -0.7f, 42.6f), shoreGo.transform);
            shore.swimCenter = Point("SwimCenter", new Vector3(10.5f, -0.7f, 45.4f), shoreGo.transform);
            shore.swimRadius = 2.6f;
            shore.splashPoint = Point("SplashPoint", new Vector3(10f, -0.58f, 40.7f), shoreGo.transform);
            shore.ripple = Shape(PrimitiveType.Cylinder, "Ripple", new Vector3(10f, -0.57f, 40.7f), new Vector3(1.2f, 0.01f, 1.2f), "Bubble", shoreGo.transform).transform;
            float shoreAng = Mathf.Atan(1.25f / 5f) * Mathf.Rad2Deg;
            shore.marker = Shape(PrimitiveType.Cylinder, "Marker", new Vector3(10f, -0.38f, 39.2f), new Vector3(2.0f, 0.02f, 2.0f), "Marker", shoreGo.transform, false, new Vector3(shoreAng, 0, 0));

            // C: the empty bottle lying on tier 1
            var bottleGo = Trigger("WaterBottle_C", new Vector3(19.5f, 2f, 26.2f), new Vector3(1.8f, 1.4f, 1.8f), p);
            var bottle = bottleGo.AddComponent<WaterBottle>();
            bottle.prompt = "捡起空矿泉水瓶";
            bottle.range = 0.9f;
            bottle.interactionPoint = Point("InteractionPoint", BottlePoint, bottleGo.transform);
            var bv = LPoint("Visual", new Vector3(0, 0.31f, 0), bottleGo.transform);
            bv.localRotation = Quaternion.Euler(0, 30, 90); // lying on its side until picked up
            bv.localScale = Vector3.one * 2.0f;
            // clear plastic: empty it is see-through; filled, the blue water shows inside
            LShape(PrimitiveType.Cylinder, "Body", Vector3.zero, new Vector3(0.3f, 0.28f, 0.3f), Vector3.zero, "Glass", bv);
            LShape(PrimitiveType.Sphere, "Shoulder", new Vector3(0, 0.28f, 0), new Vector3(0.3f, 0.16f, 0.3f), Vector3.zero, "Glass", bv);
            LShape(PrimitiveType.Cylinder, "Neck", new Vector3(0, 0.4f, 0), new Vector3(0.12f, 0.05f, 0.12f), Vector3.zero, "Glass", bv);
            LShape(PrimitiveType.Cylinder, "Cap", new Vector3(0, 0.47f, 0), new Vector3(0.13f, 0.035f, 0.13f), Vector3.zero, "BottleCap", bv);
            LShape(PrimitiveType.Cylinder, "Ring", new Vector3(0, 0.08f, 0), new Vector3(0.305f, 0.012f, 0.305f), Vector3.zero, "BottleCap", bv);
            var water = LShape(PrimitiveType.Cylinder, "Water", new Vector3(0, -0.08f, 0), new Vector3(0.26f, 0.19f, 0.26f), Vector3.zero, "WaterFill", bv);
            bottle.visual = bv;
            bottle.water = water;

            // G: the withered vine on the tier-3 cliff (+X face, x = 20), with a thought bubble asking for water
            var g = Group("DryVine_G", p);
            var dryMesh = Sculpt.Save(Sculpt.Vine("VineDry", new[]
            {
                new Sculpt.Panel(new Vector3(20.06f, 6.0f, 13f), Vector3.down, 2.0f, Vector3.forward, 1.8f, Vector3.right),
                new Sculpt.Panel(new Vector3(20.1f, 4.02f, 13f), Vector3.right, 0.8f, Vector3.forward, 1.4f, Vector3.up),
            }, 17, true), "VineDry");
            VineObject("DryVineMesh", dryMesh, g, "Vine", "DeadWood", "DryReed", "DryBlade");
            var vineGo = Trigger("DryVine", new Vector3(20.6f, 4f, 13f), new Vector3(1.4f, 2.4f, 2.2f), g);
            var dry = vineGo.AddComponent<DryVine>();
            dry.prompt = "给干枯的藤蔓浇水";
            dry.range = 0.9f;
            dry.interactionPoint = Point("InteractionPoint", VinePoint, vineGo.transform);
            // thought bubble (faces the camera at runtime); the drop sits on its camera side (local -Z)
            ThirstBubble(dry, new Vector3(21.3f, 7.4f, 13.6f), new Vector3(20.3f, 5.2f, 13f));
            var sprout = new GameObject("Sprout").transform;
            sprout.SetParent(vineGo.transform, false);
            sprout.position = new Vector3(20.5f, 4f, 13.1f);
            var sproutArt = Art(a => a.vineSprout);
            if (sproutArt) Visual(sproutArt, "VineSproutModel", sprout, Vector3.zero);
            else
            {
                Shape(PrimitiveType.Cylinder, "Stem", sprout.position + Vector3.up * 0.25f, new Vector3(0.05f, 0.25f, 0.05f), "Vine", sprout);
                Shape(PrimitiveType.Sphere, "Leaf1", sprout.position + new Vector3(0.12f, 0.45f, 0), new Vector3(0.28f, 0.1f, 0.18f), "LeafLight", sprout);
                Shape(PrimitiveType.Sphere, "Leaf2", sprout.position + new Vector3(-0.1f, 0.32f, 0.05f), new Vector3(0.24f, 0.1f, 0.16f), "LeafLight", sprout);
            }
            dry.sprout = sprout;
            var burst = new List<Transform>();
            for (int k = 0; k < 6; k++)
            {
                float a = k * 60f;
                var rot = Quaternion.Euler(-30f, a, 0);
                var leaf = Shape(PrimitiveType.Sphere, "BurstLeaf" + k, new Vector3(20.2f, 4.9f + (k % 3) * 0.3f, 13f) + rot * Vector3.forward * 0.3f,
                    new Vector3(0.12f, 0.06f, 0.32f), k % 2 == 0 ? "LeafLight" : "Leaf", vineGo.transform, false, rot.eulerAngles);
                burst.Add(leaf.transform);
            }
            dry.burstLeaves = burst.ToArray();

            // the broken log left of G: climb it from tier 2 to tier 3, then it breaks
            var logGo = Trigger("BrokenLog", new Vector3(21f, 5f, 10f), new Vector3(3.6f, 3f, 1.4f), p, Vector3.zero);
            var log = logGo.AddComponent<BreakingLog>();
            log.prompt = "顺着断木爬上去";
            log.range = 0.8f;
            log.bottom = Point("Bottom", LogBottom, logGo.transform);
            log.top = Point("Top", LogTop, logGo.transform);
            log.via = Point("Via", new Vector3(20.0f, 6.15f, 10f), logGo.transform);
            log.interactionPoint = log.bottom;
            var logVisual = new GameObject("Visual").transform;
            logVisual.SetParent(logGo.transform, false);
            // a broken trunk in two pieces (they fall apart separately), bark, branch stubs and splintered ends
            var lowerPivot = new Vector3(21.8f, 4.5f, 10.0f);
            var upperPivot = new Vector3(20.4f, 5.65f, 9.98f);
            var lowerMesh = Sculpt.Save(Sculpt.Trunk("LogLower",
                new[] { new Vector3(22.6f, 3.85f, 10.05f), new Vector3(21.85f, 4.45f, 10.0f), new Vector3(21.12f, 5.0f, 9.97f) },
                new[] { 0.42f, 0.4f, 0.37f }, lowerPivot, 52, false, true, true,
                new List<(float, Vector3, float, float)> { (0.45f, new Vector3(0.2f, 0.7f, -1f), 0.4f, 0.09f) }), "LogLower");
            var upperMesh = Sculpt.Save(Sculpt.Trunk("LogUpper",
                new[] { new Vector3(21.08f, 5.03f, 9.97f), new Vector3(20.4f, 5.62f, 9.99f), new Vector3(19.65f, 6.25f, 10.0f) },
                new[] { 0.37f, 0.34f, 0.3f }, upperPivot, 53, false, true, true,
                new List<(float, Vector3, float, float)> { (0.35f, new Vector3(0.3f, 0.6f, 1f), 0.5f, 0.09f), (0.7f, new Vector3(-0.2f, 1f, -0.4f), 0.35f, 0.07f) }), "LogUpper");
            var lower = MeshObject("Lower", lowerMesh, logVisual, lowerPivot, "Bark", "WoodInner");
            var upper = MeshObject("Upper", upperMesh, logVisual, upperPivot, "Bark", "WoodInner");
            log.visual = logVisual;
            log.pieces = new[] { lower.transform, upper.transform };

            // I: the stump is climbable in level 1 (NavMeshLink); years later it has sprouted and is not
            // I: the old trunk is thirsty too: half a bottle makes it sprout (sets TreePlanted -> a big tree in level 2)
            var thirsty = Trigger("ThirstyStump", new Vector3(18.6f, 11.8f, 14.4f), new Vector3(1.9f, 1.8f, 1.9f), p, Vector3.zero);
            var stumpPlant = thirsty.AddComponent<DryVine>();
            stumpPlant.grants = ProgressFlags.TreePlanted;
            stumpPlant.prompt = "给树桩浇水";
            stumpPlant.range = 1.0f;
            stumpPlant.waterReach = 2.6f;
            stumpPlant.interactionPoint = Point("InteractionPoint", StumpBottom, thirsty.transform);
            ThirstBubble(stumpPlant, new Vector3(18.6f, 11.8f, 14.4f), new Vector3(16.9f, 9.2f, 13.0f));
            var stumpSprout = Point("Sprout", new Vector3(16.3f, 9.95f, 13.0f), thirsty.transform);
            var stumpLeaves = new List<Transform>();
            foreach (var (from, to) in new[] {
                         (new Vector3(16.2f, 10.0f, 12.9f), new Vector3(16.1f, 10.75f, 12.7f)),
                         (new Vector3(16.35f, 9.95f, 13.15f), new Vector3(16.6f, 10.55f, 13.45f)),
                         (new Vector3(17.05f, 9.25f, 12.75f), new Vector3(17.2f, 9.75f, 12.45f)) })
            {
                Stick("Shoot", from, to, 0.045f, "Leaf", stumpSprout);
                stumpLeaves.Add(Shape(PrimitiveType.Sphere, "Leaf", to + new Vector3(0.12f, 0, 0), new Vector3(0.34f, 0.09f, 0.2f), "LeafLight", thirsty.transform, false, new Vector3(0, 30, 15)).transform);
                stumpLeaves.Add(Shape(PrimitiveType.Sphere, "Leaf", to + new Vector3(-0.12f, -0.05f, 0), new Vector3(0.3f, 0.09f, 0.18f), "LeafLight", thirsty.transform, false, new Vector3(0, -40, -15)).transform);
            }
            stumpPlant.sprout = stumpSprout;
            stumpPlant.burstLeaves = stumpLeaves.ToArray();

            var stumpLink = Group("StumpClimb", p);
            var stumpLinkGo = AddLink("StumpLink", StumpBottom, StumpTop, 1.0f, stumpLink);
            stumpLinkGo.AddComponent<LinkPath>().points = new[]
            {
                StumpBottom, new Vector3(17.65f, 8.4f, 13.25f), new Vector3(17.1f, 9.05f, 13.0f),
                new Vector3(16.55f, 9.72f, 13.0f), new Vector3(16.15f, 10.05f, 13.0f), StumpTop,
            };
            var climbGo = Trigger("StumpClimbSpot", new Vector3(16.8f, 8f, 13f), new Vector3(2.0f, 2.8f, 1.6f), stumpLink);
            var climb = climbGo.AddComponent<ClimbSpot>();
            climb.prompt = "顺着断树干爬上去";
            climb.range = 0.9f;
            climb.top = Point("Top", StumpTop, climbGo.transform);
            climb.bottom = Point("Bottom", StumpBottom, climbGo.transform);
            climb.downText = "顺着断树干爬下去";
            climb.upText = "顺着断树干爬上去";

            // an egg about to hatch in the nest: cracked, a little beak poking out, rocking now and then
            var eggGo = Trigger("HatchingEgg", new Vector3(17.1f, 8.3f, 15.1f), new Vector3(1.0f, 1.0f, 1.0f), p);
            var hatch = eggGo.AddComponent<HatchEgg>();
            hatch.prompt = "捡起快要破壳的鸟蛋";
            hatch.range = 1.0f;
            hatch.interactionPoint = Point("InteractionPoint", NestSide, eggGo.transform);
            var egg = new GameObject("Visual").transform;
            egg.SetParent(eggGo.transform, false);
            egg.position = new Vector3(17.1f, 8.3f, 15.1f);
            hatch.visual = egg;
            egg.rotation = Quaternion.Euler(0, 45, 0); // local +Z faces the camera
            var eggBody = LPoint("Body", Vector3.zero, egg);
            eggBody.gameObject.AddComponent<EggWobble>();
            const float ex = 0.24f, ey = 0.31f, ez = 0.24f; // half sizes
            LShape(PrimitiveType.Sphere, "Shell", new Vector3(0, ey, 0), new Vector3(ex * 2, ey * 2, ez * 2), Vector3.zero, "Egg", eggBody);
            var er = new System.Random(5);
            for (int k = 0; k < 14; k++)
            {
                float u = (float)er.NextDouble() * Mathf.PI * 2f, v = Mathf.Lerp(-0.7f, 0.8f, (float)er.NextDouble());
                Vector3 sp = new Vector3(Mathf.Cos(u) * Mathf.Cos(v) * ex, ey + Mathf.Sin(v) * ey, Mathf.Sin(u) * Mathf.Cos(v) * ez);
                LShape(PrimitiveType.Sphere, "Speck" + k, sp * 1.01f + new Vector3(0, ey * -0.01f, 0), Vector3.one * (0.035f + (float)er.NextDouble() * 0.03f), Vector3.zero, "EggSpeck", eggBody);
            }
            // zigzag crack around the upper front of the shell
            var crack = new[] { new Vector2(-0.19f, 0.36f), new Vector2(-0.12f, 0.44f), new Vector2(-0.06f, 0.37f), new Vector2(0.0f, 0.46f),
                                new Vector2(0.06f, 0.38f), new Vector2(0.12f, 0.45f), new Vector2(0.19f, 0.37f) };
            Vector3 OnShell(Vector2 q)
            {
                float nx = q.x / ex, ny = (q.y - ey) / ey;
                float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx - ny * ny));
                return new Vector3(q.x, q.y, nz * ez * 1.02f);
            }
            for (int k = 0; k < crack.Length - 1; k++)
            {
                Vector3 a0 = OnShell(crack[k]), a1 = OnShell(crack[k + 1]);
                Vector3 mid = (a0 + a1) * 0.5f, dir = a1 - a0;
                LShape(PrimitiveType.Cube, "Crack" + k, mid, new Vector3(dir.magnitude + 0.02f, 0.016f, 0.012f),
                    new Vector3(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg), "Crack", eggBody);
            }
            // a chip broken out of the shell and the tip of a beak peeking through
            Vector3 hole = OnShell(new Vector2(0.03f, 0.5f));
            LShape(PrimitiveType.Sphere, "Hole", hole, new Vector3(0.11f, 0.08f, 0.03f), Vector3.zero, "Crack", eggBody);
            LShape(PrimitiveType.Cube, "Beak", hole + new Vector3(0, 0, 0.02f), new Vector3(0.05f, 0.05f, 0.07f), new Vector3(0, 0, 45), "Beak", eggBody);
            LShape(PrimitiveType.Cube, "Shard", hole + new Vector3(0.12f, -0.02f, 0.02f), new Vector3(0.07f, 0.05f, 0.012f), new Vector3(10, 20, 35), "Egg", eggBody);
        }

        // ------------------------------------------------------------------ level 2 (future)

        static void BuildLevel2()
        {
            var f = Group("Level2_Future", null, EraMask.FutureOnly);

            // the little bird has grown into a phoenix-like big bird standing next to the clock;
            // it flies the player down one tier
            var birdPath = Group("BigBirdPath", f);
            var bigBirdGo = Trigger("BigBird", new Vector3(12.8f, 10f, 15.1f), new Vector3(2.2f, 2.6f, 2.0f), f, new Vector3(0, 1.2f, 0));
            bigBirdGo.transform.rotation = Quaternion.Euler(0, 45, 0);
            BigBird(bigBirdGo.transform);
            PhoenixTail(bigBirdGo.transform.Find("Visual"));
            var birdRide = bigBirdGo.AddComponent<RideHelper>();
            birdRide.prompt = "骑上大鸟，飞到下一层";
            birdRide.range = 1.2f;
            birdRide.interactionPoint = Point("InteractionPoint", BirdPoint, bigBirdGo.transform);
            birdRide.path = new[]
            {
                Point("WP1", new Vector3(13.6f, 12.6f, 16.6f), birdPath),
                Point("WP2", new Vector3(14.8f, 9.7f, 17.1f), birdPath),
            };
            birdRide.dropPoint = Point("Drop", BirdDrop, birdPath);
            birdRide.seatOffset = new Vector3(0, 2.3f, -0.2f);
            birdRide.speed = 4f;
            birdRide.bobAmplitude = 0.05f;

            // the vine watered at G has grown huge: down the tier-3 cliff, across tier 2, down to the golden ledge on tier 1
            var vine = Group("GrownVine", f);
            SetEra(vine.gameObject, EraMask.FutureOnly, ProgressFlags.VinePlanted);
            // built like the original GrownVine model, but laid over the whole climb: tier-3 lip, tier-3 face,
            // across tier 2, the tier-2 face, and onto the golden ledge
            Vector3 acrossL2 = new Vector3(4f, 0, -4.4f).normalized;
            var vineMesh = Sculpt.Save(Sculpt.Vine("VineGrown", new[]
            {
                new Sculpt.Panel(new Vector3(18.9f, 6.03f, 13f), Vector3.right, 1.15f, Vector3.forward, 2.6f, Vector3.up),
                new Sculpt.Panel(new Vector3(20.06f, 6.0f, 13f), Vector3.down, 2.0f, Vector3.forward, 2.6f, Vector3.right),
                new Sculpt.Panel(new Vector3(20.0f, 4.03f, 13f), acrossL2, 5.95f, Vector3.Cross(Vector3.up, acrossL2), 2.4f, Vector3.up),
                new Sculpt.Panel(new Vector3(24.06f, 4.0f, 8.6f), Vector3.down, 2.0f, Vector3.forward, 2.4f, Vector3.right),
                new Sculpt.Panel(new Vector3(24.0f, 2.03f, 8.6f), new Vector3(1f, 0, -0.35f), 1.9f, new Vector3(0.35f, 0, 1f), 2.0f, Vector3.up),
            }, 71, false), "VineGrown");
            VineObject("GrownVineMesh", vineMesh, vine, "Vine", "VineStem", "LeafLight", "Leaf");
            AddLink("VineLinkUpper", VineTop, new Vector3(21.3f, 4f, 13f), 1.2f, vine);
            AddLink("VineLinkLower", new Vector3(22.7f, 4f, 8.6f), new Vector3(25.3f, 2f, 8.6f), 1.0f, vine);
            var climbGo = Trigger("VineClimb", new Vector3(20.3f, 5f, 13f), new Vector3(1.0f, 2.6f, 2.4f), vine, Vector3.zero);
            var climb = climbGo.AddComponent<ClimbSpot>();
            climb.prompt = "顺着藤蔓爬下去";
            climb.range = 0.9f;
            climb.top = Point("Top", VineTop, climbGo.transform);
            climb.bottom = Point("Bottom", new Vector3(25.3f, 2f, 8.6f), climbGo.transform);
            climb.downText = "顺着藤蔓爬到金色的光那里";
            climb.upText = "顺着藤蔓爬上去";

            // the whale out at sea; the golden spot calls it in
            var whale = new GameObject("Whale").transform;
            whale.SetParent(f, false);
            whale.position = new Vector3(42f, -0.9f, -6f);
            whale.rotation = Quaternion.LookRotation(new Vector3(-1f, 0, 0.35f));
            WhaleModel(whale);
            var whalePath = Group("WhalePath", f);
            finale.whale = whale;
            finale.approachPath = new[]
            {
                Point("In1", new Vector3(36f, -0.9f, 0f), whalePath),
                Point("In2", new Vector3(30.4f, -0.9f, 4.6f), whalePath),
            };
            finale.exitPath = new[]
            {
                Point("Out1", new Vector3(36f, -0.9f, -3f), whalePath),
                Point("Out2", new Vector3(54f, -0.9f, -24f), whalePath),
            };
            finale.seatOffset = new Vector3(0, 2.25f, 0.3f);
        }

        // ------------------------------------------------------------------ decoration

        static void BuildDecorPast()
        {
            // the past is sparse: only a few tiny dry tufts on the terrain
            var d = Group("Decor_Past", null, EraMask.PastOnly);
            var grass = Sculpt.Save(Sculpt.Grass("GrassPast", GrassPoints(false, 11), 11, 0.15f, 0.3f), "GrassPast");
            GrassObject("DryTufts", grass, d, "DryBlade", "DryBladeLight");
        }

        static void BuildDecorFuture()
        {
            // years later: green ground (texture swap) and lots of tiny grass tufts; no trees
            var d = Group("Decor_Future", null, EraMask.FutureOnly);
            var grass = Sculpt.Save(Sculpt.Grass("GrassFuture", GrassPoints(true, 23), 23, 0.18f, 0.4f), "GrassFuture");
            GrassObject("GrassTufts", grass, d, "GrassBlade", "GrassBladeLight");

            // H: moss on the rock pile; B: moss on the stepping stones
            Moss(d, new Vector3(15.35f, 7.07f, 19.0f), 0.8f);
            Moss(d, new Vector3(14.85f, 7.57f, 18.45f), 0.75f);
            Moss(d, new Vector3(14.6f, 6.72f, 19.25f), 0.85f);
            Moss(d, new Vector3(17.15f, 7.32f, 18.15f), 0.6f);
            Moss(d, new Vector3(13.6f, 1.55f, 28.6f), 0.6f);
            Moss(d, new Vector3(15.1f, 0.55f, 31.6f), 0.55f);

            // I: watered in level 1, the old stump has grown into a big tree
            BigTree(Group("BigTree", d, EraMask.FutureOnly, ProgressFlags.TreePlanted));
            Moss(d, new Vector3(17.1f, 8.32f, 15.1f), 0.75f);
        }

        /// <summary>
        /// Tuft positions, clumped rather than even: clusters gather along the shore, at cliff feet and (years later)
        /// around the vine; open ground gets only the odd clump. Points stay off crumbled edges.
        /// </summary>
        static List<Vector3> GrassPoints(bool future, int seed)
        {
            var r = new System.Random(seed);
            var pts = new List<Vector3>();
            var vine = new[] { new Vector2(19f, 13f), new Vector2(20f, 13f), new Vector2(24f, 8.6f), new Vector2(25.6f, 8f) };
            for (int i = 0; i < N; i++)
            for (int j = 0; j < NZ; j++)
            {
                if (!Exists(i, j)) continue;
                int L = Tier(i, j);
                bool shore = false, cliffFoot = false;
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    if (!Exists(i + di, j + dj)) shore = true;
                    else if (Tier(i + di, j + dj) > L) cliffFoot = true;
                }
                var c = new Vector2((i + 0.5f) * C, (j + 0.5f) * C);
                float dv = DistToPolyline(c, vine);
                float w = future ? 0.2f : 0.04f;
                if (shore) w += future ? 1.3f : 0.4f;
                if (cliffFoot) w += future ? 0.6f : 0.22f;
                if (future && dv < 3.5f) w += 0.6f + 2.2f * (1f - dv / 3.5f);
                int clusters = (int)(w + r.NextDouble());
                for (int k = 0; k < clusters; k++)
                {
                    float cx = i * C + 0.4f + (float)r.NextDouble() * 1.2f, cz = j * C + 0.4f + (float)r.NextDouble() * 1.2f;
                    int tufts = future ? r.Next(3, 9) : r.Next(1, 4);
                    float spread = 0.12f + (float)r.NextDouble() * 0.45f;
                    for (int t = 0; t < tufts; t++)
                    {
                        float a = (float)r.NextDouble() * Mathf.PI * 2f, rad = spread * Mathf.Sqrt((float)r.NextDouble());
                        float px = Mathf.Clamp(cx + Mathf.Cos(a) * rad, i * C + 0.32f, i * C + C - 0.32f);
                        float pz = Mathf.Clamp(cz + Mathf.Sin(a) * rad, j * C + 0.32f, j * C + C - 0.32f);
                        pts.Add(new Vector3(px, L * C, pz));
                    }
                }
            }
            return pts;
        }

        static float DistToPolyline(Vector2 p, Vector2[] line)
        {
            float best = float.MaxValue;
            for (int k = 0; k < line.Length - 1; k++)
            {
                Vector2 a = line[k], b = line[k + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        static void GrassObject(string name, Mesh mesh, Transform parent, string dark, string light)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { mats[dark], mats[light] };
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>The "I'm thirsty" thought bubble with a water drop (faces the camera at runtime; its tail points at aim).</summary>
        static void ThirstBubble(DryVine plant, Vector3 pos, Vector3 aim)
        {
            var bubble = Point("Bubble", pos, plant.transform);
            LShape(PrimitiveType.Sphere, "Cloud", Vector3.zero, new Vector3(1.2f, 1.1f, 0.2f), Vector3.zero, "Bubble", bubble);
            var tail = LPoint("Tail", Vector3.zero, bubble);
            LShape(PrimitiveType.Sphere, "Puff1", new Vector3(0, -0.74f, 0), Vector3.one * 0.26f, Vector3.zero, "Bubble", tail);
            LShape(PrimitiveType.Sphere, "Puff2", new Vector3(0, -1.04f, 0), Vector3.one * 0.15f, Vector3.zero, "Bubble", tail);
            LShape(PrimitiveType.Sphere, "Puff3", new Vector3(0, -1.24f, 0), Vector3.one * 0.08f, Vector3.zero, "Bubble", tail);
            var dropMesh = Sculpt.Save(Sculpt.Drop("WaterDropMesh"), "WaterDropMesh");
            var drop = MeshObject("Drop", dropMesh, bubble, bubble.position, "WaterDrop");
            drop.transform.localPosition = new Vector3(0, -0.12f, -0.14f);
            drop.transform.localScale = new Vector3(0.42f, 0.42f, 0.2f);
            LShape(PrimitiveType.Sphere, "Shine", new Vector3(-0.08f, -0.1f, -0.25f), new Vector3(0.07f, 0.11f, 0.03f), Vector3.zero, "Bubble", bubble);
            plant.bubble = bubble;
            plant.tail = tail;
            plant.aimAt = Point("AimAt", aim, plant.transform);
            bubble.localScale = Vector3.one * 1.5f;
        }

        /// <summary>A generated mesh placed at <paramref name="pivot"/> (its vertices are relative to it).</summary>
        static GameObject MeshObject(string name, Mesh mesh, Transform parent, Vector3 pivot, params string[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pivot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var ms = new Material[materials.Length];
            for (int i = 0; i < ms.Length; i++) ms[i] = mats[materials[i]];
            go.AddComponent<MeshRenderer>().sharedMaterials = ms;
            return go;
        }

        static void VineObject(string name, Mesh mesh, Transform parent, string sheet, string stem, string leafLight, string leaf)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats[sheet], mats[stem], mats[leafLight], mats[leaf] };
        }

        // ------------------------------------------------------------------ runtime objects

        static void BuildRuntime(NavMeshSurface surface)
        {
            var rt = new GameObject(RuntimeName).transform;

            var pastSpawn = Point("Spawn_Past_DockA", PastSpawn, rt);
            pastSpawn.rotation = Quaternion.Euler(0, 180, 0);
            var futureSpawn = Point("Spawn_Future_Top", FutureSpawn, rt);
            futureSpawn.rotation = Quaternion.Euler(0, 225, 0);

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
            cam.backgroundColor = Hex("#EEF3F0");
            cam.orthographic = true;
            cam.orthographicSize = 10f;
            var follow = cam.GetComponent<IsoCameraFollow>();
            if (!follow) follow = cam.gameObject.AddComponent<IsoCameraFollow>();
            follow.target = player.transform;
            follow.size = 10f;
            follow.maxSize = 24f;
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

        static GameObject AddLink(string name, Vector3 start, Vector3 end, float width, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            var link = go.AddComponent<NavMeshLink>();
            link.startPoint = start;
            link.endPoint = end;
            link.width = width;
            link.bidirectional = true;
            return go;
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
            LShape(PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(0.42f, 0.38f, 0.42f), Vector3.zero, "Bird", b);
            LShape(PrimitiveType.Cube, "Beak", new Vector3(0, 0.03f, 0.23f), new Vector3(0.1f, 0.08f, 0.12f), Vector3.zero, "Beak", b);
            LShape(PrimitiveType.Sphere, "EyeL", new Vector3(0.11f, 0.08f, 0.17f), Vector3.one * 0.06f, Vector3.zero, "Eye", b);
            LShape(PrimitiveType.Sphere, "EyeR", new Vector3(-0.11f, 0.08f, 0.17f), Vector3.one * 0.06f, Vector3.zero, "Eye", b);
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
            LShape(PrimitiveType.Sphere, "Body", new Vector3(0, 1.0f, 0), new Vector3(1.6f, 1.3f, 1.8f), Vector3.zero, "Bird", visual);
            LShape(PrimitiveType.Sphere, "Head", new Vector3(0, 1.8f, 0.7f), Vector3.one * 0.9f, Vector3.zero, "Bird", visual);
            LShape(PrimitiveType.Cube, "Beak", new Vector3(0, 1.75f, 1.25f), new Vector3(0.3f, 0.22f, 0.4f), Vector3.zero, "Beak", visual);
            LShape(PrimitiveType.Sphere, "WingL", new Vector3(0.9f, 1.1f, -0.1f), new Vector3(0.4f, 0.9f, 1.4f), Vector3.zero, "BirdWing", visual);
            LShape(PrimitiveType.Sphere, "WingR", new Vector3(-0.9f, 1.1f, -0.1f), new Vector3(0.4f, 0.9f, 1.4f), Vector3.zero, "BirdWing", visual);
            LShape(PrimitiveType.Sphere, "EyeL", new Vector3(0.32f, 1.95f, 1.05f), Vector3.one * 0.14f, Vector3.zero, "Eye", visual);
            LShape(PrimitiveType.Sphere, "EyeR", new Vector3(-0.32f, 1.95f, 1.05f), Vector3.one * 0.14f, Vector3.zero, "Eye", visual);
        }

        /// <summary>Long flowing tail feathers and a small crest, so the grown bird reads as a phoenix.</summary>
        static void PhoenixTail(Transform visual)
        {
            if (!visual) return;
            for (int k = -3; k <= 3; k++)
            {
                float spread = k * 13f;
                var rot = Quaternion.Euler(-104f + Mathf.Abs(k) * 5f, spread, 0);
                Vector3 baseP = new Vector3(k * 0.08f, 1.15f, -0.85f);
                Vector3 dir = rot * Vector3.up;
                float len = 1.6f - Mathf.Abs(k) * 0.15f;
                LShape(PrimitiveType.Capsule, "Tail" + k, baseP + dir * len, new Vector3(0.24f, len, 0.1f), rot.eulerAngles,
                    (k & 1) == 0 ? "Feather" : "FeatherLight", visual);
            }
            for (int k = -1; k <= 1; k++)
                LShape(PrimitiveType.Capsule, "Crest" + k, new Vector3(k * 0.1f, 2.55f, 0.35f), new Vector3(0.07f, 0.28f, 0.07f),
                    new Vector3(-25f, 0, k * 22f), "Feather", visual);
        }

        static void WhaleModel(Transform w, bool withSpout = true)
        {
            var v = LPoint("Visual", Vector3.zero, w);
            LShape(PrimitiveType.Sphere, "Body", new Vector3(0, 0.35f, 0), new Vector3(3.2f, 2.1f, 6.0f), Vector3.zero, "Whale", v);
            LShape(PrimitiveType.Sphere, "Belly", new Vector3(0, -0.05f, 0.5f), new Vector3(2.9f, 1.4f, 4.8f), Vector3.zero, "WhaleBelly", v);
            LShape(PrimitiveType.Sphere, "Tailstock", new Vector3(0, 0.5f, -3.0f), new Vector3(1.2f, 0.9f, 2.0f), Vector3.zero, "Whale", v);
            LShape(PrimitiveType.Cube, "FlukeL", new Vector3(0.75f, 0.8f, -3.9f), new Vector3(1.5f, 0.12f, 0.75f), new Vector3(0, -25, 8), "Whale", v);
            LShape(PrimitiveType.Cube, "FlukeR", new Vector3(-0.75f, 0.8f, -3.9f), new Vector3(1.5f, 0.12f, 0.75f), new Vector3(0, 25, -8), "Whale", v);
            LShape(PrimitiveType.Cube, "FinL", new Vector3(1.6f, 0.0f, 0.8f), new Vector3(1.1f, 0.1f, 0.5f), new Vector3(0, -30, -20), "Whale", v);
            LShape(PrimitiveType.Cube, "FinR", new Vector3(-1.6f, 0.0f, 0.8f), new Vector3(1.1f, 0.1f, 0.5f), new Vector3(0, 30, 20), "Whale", v);
            LShape(PrimitiveType.Sphere, "EyeL", new Vector3(1.35f, 0.55f, 1.7f), Vector3.one * 0.2f, Vector3.zero, "Eye", v);
            LShape(PrimitiveType.Sphere, "EyeR", new Vector3(-1.35f, 0.55f, 1.7f), Vector3.one * 0.2f, Vector3.zero, "Eye", v);
            if (!withSpout) return;
            var spout = LPoint("Spout", new Vector3(0, 1.4f, 1.0f), v);
            LShape(PrimitiveType.Cylinder, "Jet", new Vector3(0, 0.5f, 0), new Vector3(0.14f, 0.5f, 0.14f), Vector3.zero, "Water", spout);
            for (int k = 0; k < 5; k++)
            {
                float a = k * 72f * Mathf.Deg2Rad;
                LShape(PrimitiveType.Sphere, "Drop" + k, new Vector3(Mathf.Cos(a) * 0.35f, 1.0f + (k % 2) * 0.15f, Mathf.Sin(a) * 0.35f),
                    Vector3.one * 0.16f, Vector3.zero, "Water", spout);
            }
            var hop = spout.gameObject.AddComponent<IdleHop>();
            hop.interval = 1.6f;
            hop.height = 0.35f;
            hop.hopTime = 0.6f;
            hop.sway = 0f;
        }

        static void BigTree(Transform g)
        {
            var pivot = new Vector3(17.4f, 10.5f, 13f);
            var trunk = Sculpt.Save(Sculpt.Trunk("BigTreeTrunk",
                new[] { new Vector3(17.3f, 7.6f, 13.2f), new Vector3(17.35f, 9.5f, 13.1f), new Vector3(17.5f, 11.6f, 12.9f), new Vector3(17.8f, 13.6f, 12.6f) },
                new[] { 1.0f, 0.72f, 0.56f, 0.4f }, pivot, 77, true, false, false,
                new List<(float, Vector3, float, float)>
                {
                    (0.55f, new Vector3(1f, 0.8f, -0.4f), 2.0f, 0.24f), (0.62f, new Vector3(-0.7f, 0.9f, 0.6f), 1.8f, 0.22f),
                    (0.78f, new Vector3(0.3f, 0.8f, 1f), 1.6f, 0.18f), (0.4f, new Vector3(0.6f, 0.5f, 0.9f), 1.0f, 0.14f),
                }), "BigTreeTrunk");
            MeshObject("Trunk", trunk, g, pivot, "Bark", "WoodInner");
            var c = new Vector3(17.9f, 14.3f, 12.6f);
            var blobs = new (Vector3 o, float r, string m)[]
            {
                (new Vector3(0, 0, 0), 2.2f, "Palm"), (new Vector3(1.6f, -0.4f, -0.6f), 1.6f, "PalmLight"), (new Vector3(-1.3f, -0.3f, 0.8f), 1.5f, "Leaf"),
                (new Vector3(0.4f, 0.9f, 0.9f), 1.5f, "PalmLight"), (new Vector3(0.9f, -0.3f, 1.5f), 1.3f, "Palm"), (new Vector3(-0.9f, 0.5f, -1.2f), 1.4f, "PalmLight"),
                (new Vector3(1.8f, 0.6f, 0.6f), 1.1f, "Leaf"), (new Vector3(-0.2f, 1.4f, -0.3f), 1.4f, "Palm"), (new Vector3(-1.6f, 0.9f, 0.1f), 1.0f, "LeafLight"),
            };
            foreach (var (o, r, m) in blobs)
                Shape(PrimitiveType.Sphere, "Leaves", c + o, new Vector3(r * 2f, r * 1.75f, r * 2f), m, g, false, new Vector3(0, o.x * 20f, 0));
        }

        static void Palm(Transform parent, Vector3 basePos, float s)
        {
            var g = Group("Palm", parent);
            float yaw = Yaw(basePos);
            Vector3 lean = Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, 0.14f);
            Vector3 p = basePos;
            for (int k = 0; k < 4; k++)
            {
                Vector3 q = p + (Vector3.up * 0.85f + lean * (k + 1)) * s;
                Stick("Trunk" + k, p, q, (0.2f - 0.025f * k) * s, (k & 1) == 0 ? "Trunk" : "WoodDark", g);
                p = q;
            }
            Shape(PrimitiveType.Sphere, "Nuts", p, Vector3.one * 0.38f * s, "WoodDark", g);
            for (int a = 0; a < 7; a++)
            {
                var rot = Quaternion.Euler(28f + (a & 1) * 10f, yaw + a * (360f / 7f), 0);
                Shape(PrimitiveType.Cube, "Frond" + a, p + rot * Vector3.forward * 0.95f * s, new Vector3(0.42f, 0.05f, 1.9f) * s,
                    (a & 1) == 0 ? "Palm" : "PalmLight", g, false, rot.eulerAngles);
            }
        }

        static void TropicalPlant(Transform parent, Vector3 basePos, float s)
        {
            var g = Group("TropicalPlant", parent);
            float yaw = Yaw(basePos);
            for (int k = 0; k < 7; k++)
            {
                var rot = Quaternion.Euler(-48f + (k % 3) * 12f, yaw + k * (360f / 7f), 0);
                Shape(PrimitiveType.Cube, "Leaf" + k, basePos + Vector3.up * 0.12f * s + rot * Vector3.forward * 0.65f * s,
                    new Vector3(0.45f, 0.05f, 1.35f) * s, (k & 1) == 0 ? "Palm" : "PalmLight", g, false, rot.eulerAngles);
            }
        }

        static void RoundTree(Transform parent, Vector3 basePos, float s)
        {
            var g = Group("RoundTree", parent);
            Stick("Trunk", basePos, basePos + Vector3.up * 1.7f * s, 0.18f * s, "Trunk", g);
            Shape(PrimitiveType.Sphere, "Crown1", basePos + new Vector3(0, 2.2f, 0) * s, new Vector3(1.8f, 1.4f, 1.8f) * s, "Leaf", g);
            Shape(PrimitiveType.Sphere, "Crown2", basePos + new Vector3(0.45f, 2.6f, 0.3f) * s, new Vector3(1.2f, 1.0f, 1.2f) * s, "LeafLight", g);
            Shape(PrimitiveType.Sphere, "Crown3", basePos + new Vector3(-0.4f, 2.45f, -0.35f) * s, new Vector3(1.1f, 0.9f, 1.1f) * s, "LeafLight", g);
        }

        static void DryTuft(Transform parent, Vector3 pos)
        {
            var g = Group("DryTuft", parent);
            float yaw = Yaw(pos);
            for (int k = 0; k < 6; k++)
            {
                var rot = Quaternion.Euler(15f + (k % 3) * 8f, yaw + k * 60f, 0);
                Vector3 dir = rot * Vector3.up;
                Shape(PrimitiveType.Cube, "Blade" + k, pos + dir * 0.22f, new Vector3(0.05f, 0.45f + (k % 2) * 0.15f, 0.05f), "DryReed", g, false, rot.eulerAngles);
            }
        }

        static void DeadTree(Transform parent, Vector3 basePos, float s)
        {
            var g = Group("DeadTree", parent);
            Vector3 top = basePos + new Vector3(0.1f, 2.0f, 0.05f) * s;
            Stick("Trunk", basePos, top, 0.14f * s, "DeadWood", g);
            float yaw = Yaw(basePos);
            for (int k = 0; k < 4; k++)
            {
                Vector3 from = Vector3.Lerp(basePos, top, 0.45f + k * 0.15f);
                Vector3 dir = Quaternion.Euler(-50f, yaw + k * 95f, 0) * Vector3.forward;
                Stick("Branch" + k, from, from + dir * (0.9f - k * 0.12f) * s, 0.06f * s, "DeadWood", g);
            }
        }

        static void DeadBush(Transform parent, Vector3 pos)
        {
            var g = Group("DeadBush", parent);
            float yaw = Yaw(pos);
            for (int k = 0; k < 6; k++)
            {
                Vector3 dir = Quaternion.Euler(-35f - (k % 3) * 12f, yaw + k * 60f, 0) * Vector3.forward;
                Stick("Twig" + k, pos, pos + dir * (0.55f + (k % 2) * 0.2f), 0.035f, "DeadWood", g);
            }
        }

        static void Moss(Transform parent, Vector3 pos, float s)
        {
            Shape(PrimitiveType.Sphere, "Moss", pos, new Vector3(0.95f, 0.22f, 0.75f) * s, "Moss", parent, false, new Vector3(0, Yaw(pos), 0));
        }

        static void Flowers(Transform parent, Vector3 pos)
        {
            var g = Group("Flowers", parent);
            float yaw = Yaw(pos);
            for (int k = 0; k < 4; k++)
            {
                Vector3 off = Quaternion.Euler(0, yaw + k * 90f, 0) * new Vector3(0, 0, 0.22f + (k % 2) * 0.1f);
                Vector3 head = pos + off + Vector3.up * (0.28f + (k % 2) * 0.08f);
                Stick("Stem" + k, pos + off, head, 0.02f, "Leaf", g);
                Shape(PrimitiveType.Sphere, "Bloom" + k, head, Vector3.one * 0.14f, (k & 1) == 0 ? "Flower" : "FlowerYellow", g);
            }
        }

        /// <summary>A trailing vine: a thin stem from a to b with leaves along it.</summary>
        static void LeafRun(Transform parent, Vector3 a, Vector3 b, int leaves)
        {
            var g = Group("LeafRun", parent);
            Stick("Stem", a, b, 0.05f, "VineStem", g);
            for (int k = 0; k < leaves; k++)
            {
                float t = (k + 0.5f) / leaves;
                Vector3 p = Vector3.Lerp(a, b, t) + new Vector3(Mathf.Sin(k * 2.1f) * 0.12f, 0.06f, Mathf.Cos(k * 1.7f) * 0.12f);
                Shape(PrimitiveType.Sphere, "Leaf" + k, p, new Vector3(0.32f, 0.12f, 0.24f), (k & 1) == 0 ? "Leaf" : "LeafLight", g, false,
                    new Vector3(0, k * 57f, (k % 3) * 15f));
            }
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

        /// <summary>A one-cube rubble ramp on cell (i, j) climbing toward -Z from <paramref name="level"/> to the next level,
        /// as greybox step colliders dressed with the rubble model when there is one.</summary>
        static Transform RubbleStairs(string name, int i, int j, int level, Transform parent)
        {
            var g = CellStairs(name, i, j, level, StairDir.TowardMinusZ, "Rubble", parent);
            var m = Art(a => a.rubbleSlope);
            if (!m) return g;
            foreach (Transform step in g) HideMesh(step.gameObject);
            // the model is authored for 3 wide x 1.6 deep x 2 high with its pivot at the low front edge centre
            Visual(m, "RubbleModel", g, P(i + 0.5f, j + 1, level * C), 0, new Vector3(C / 3f, C / 2f, C / 1.6f));
            return g;
        }

        /// <summary>A walkable stepping stone: box collider, dressed with the stone model when there is one.</summary>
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
        /// thin <paramref name="cap"/>. Shades alternate like a checkerboard so every cube reads on its own.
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

        static string Shade(string mat, int i, int j, int k) => ((i + j + k) & 1) == 0 ? mat : mat + "Dark";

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

        /// <summary>A primitive placed in world space (euler is a world rotation).</summary>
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

        /// <summary>A primitive placed in its parent's local space, without a collider.</summary>
        static GameObject LShape(PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Vector3 localEuler, string mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mats[mat];
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>A cylinder from a to b (world points), without a collider.</summary>
        static GameObject Stick(string name, Vector3 a, Vector3 b, float radius, string mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            Vector3 d = b - a;
            go.transform.position = (a + b) * 0.5f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up);
            go.transform.localScale = new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f);
            go.GetComponent<Renderer>().sharedMaterial = mats[mat];
            Object.DestroyImmediate(go.GetComponent<Collider>());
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

        static Transform LPoint(string name, Vector3 localPos, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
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
                m.SetFloat("_Smoothness", name == "Water" || name == "Bottle" ? 0.6f : 0.12f);
                if (name == "Gold" || name == "Bubble")
                {
                    // the golden spot shines; the thought bubble stays bright white in shade
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    m.SetColor("_EmissionColor", name == "Gold" ? Hex(hex) * 0.55f : new Color(0.45f, 0.45f, 0.45f));
                }
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                mats[name] = m;
            }

            // textured terrain (tileable, one tile per 4 m)
            foreach (var (name, kind) in new[] { ("GroundDry", Sculpt.Tex.GroundDry), ("GroundLush", Sculpt.Tex.GroundLush),
                                                 ("CliffDry", Sculpt.Tex.CliffDry), ("CliffLush", Sculpt.Tex.CliffLush) })
            {
                var tex = Sculpt.Save(Sculpt.MakeTexture(kind), "T_" + kind);
                var m = mats[name];
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.05f);
                EditorUtility.SetDirty(m);
            }
            // the bottle is clear plastic; the water inside is a deeper, less transparent blue
            MakeTransparent(mats["Glass"], 0.22f, 0.9f);
            MakeTransparent(mats["WaterFill"], 0.82f, 0.7f);
            // grass blades are single triangles seen from both sides
            foreach (var name in new[] { "GrassBlade", "GrassBladeLight", "DryBlade", "DryBladeLight" })
            {
                mats[name].SetFloat("_Cull", 0f);
                mats[name].doubleSidedGI = true;
                EditorUtility.SetDirty(mats[name]);
            }
            AssetDatabase.SaveAssets();
        }

        static void MakeTransparent(Material m, float alpha, float smoothness)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent + (m.name.Contains("Glass") ? 1 : 0);
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            var c = m.GetColor("_BaseColor");
            c.a = alpha;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}

