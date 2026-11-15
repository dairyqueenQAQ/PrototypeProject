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
    /// Builds the greybox mountain for both eras from code (menu: Prototype/Rebuild Mountain).
    /// Everything it makes lives under "Mountain_Generated" and "Prototype_Runtime"; rebuilding replaces both.
    ///
    /// Layout (Y = height, terrace tops): T0 0, T1 2, T2 4, T3 6, T4 8. The back corner of the mountain is (0,0);
    /// the camera looks from +X+Z, so larger X/Z is closer to the viewer. Stairs climb toward -X or -Z.
    /// </summary>
    public static class MountainBuilder
    {
        public const string RootName = "Mountain_Generated";
        public const string RuntimeName = "Prototype_Runtime";
        const string MatFolder = "Assets/_Prototype/Materials";

        static Transform root;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static readonly (string name, string hex)[] Palette =
        {
            ("Grass", "#A9CF62"), ("Rock", "#A99C8C"), ("Sand", "#E3D3A6"), ("Water", "#62B6E8"),
            ("RiverBed", "#6F8E9C"), ("Wood", "#B07A45"), ("Stone", "#D5D0C6"), ("Rubble", "#97918A"),
            ("Soil", "#7A5636"), ("Pit", "#4E4034"), ("Leaf", "#4E9A4F"), ("LeafLight", "#7DBB5C"),
            ("Trunk", "#8A5D3B"), ("HutWall", "#F1E6CF"), ("Roof", "#E2574A"), ("Door", "#5A4632"),
            ("Net", "#F7F7F7"), ("Bird", "#F4C431"), ("Beak", "#E8833A"), ("Fish", "#F27A32"),
            ("Eye", "#2C2A28"), ("Player", "#F8F7F2"), ("Marker", "#BFE6FF"), ("Vine", "#3F9447"),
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
            root = new GameObject(RootName).transform;
            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            BuildTerrain();
            BuildLevel1();
            BuildLevel2();
            BuildDecor();
            BuildRuntime(surface);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[MountainBuilder] Mountain rebuilt.");
        }

        // ------------------------------------------------------------------ terrain (both eras)

        static void BuildTerrain()
        {
            var t = Group("Terrain");

            Terrace("T0", 0, 42, 0, 21, -2, 0, t);
            Terrace("Village", -2, 44, 27, 36, -2, 0, t, "Sand");
            var river = Group("River", t);
            Box("RiverBed", new Vector3(-2, -2, 21), new Vector3(44, -1.3f, 27), "RiverBed", river, false);
            Box("Water", new Vector3(-2, -1.3f, 21), new Vector3(44, -0.6f, 27), "Water", river, false);

            Terrace("T1_West", 0, 24, 0, 15, 0, 2, t);
            Terrace("T1_EastBack", 24, 33, 0, 6, 0, 2, t);
            Terrace("T1_EastFront", 24, 33, 8.5f, 15, 0, 2, t);
            Terrace("T1_RavineSection", 24, 33, 6, 8.5f, 0, 2, Group("T1_Ravine_PastOnly", t, EraMask.PastOnly));

            Terrace("T2", 0, 24, 0, 12, 2, 4, t);

            Terrace("T3_West", 0, 9, 0, 9, 4, 6, t);
            Terrace("T3_East", 13, 18, 0, 9, 4, 6, t);
            Terrace("T3_Middle", 9, 13, 6, 9, 4, 6, t);
            Terrace("T3_ChasmSection", 9, 13, 0, 6, 4, 6, Group("T3_Chasm_PastOnly", t, EraMask.PastOnly));

            Terrace("T4", 0, 9, 0, 6, 6, 8, t);

            Stairs("Stairs_T0_T1", 26, 29, 15, 17.4f, 0, 2, StairDir.TowardMinusZ, "Stone", t);
            Stairs("Stairs_T1_T2", 24, 26.4f, 1.5f, 4.5f, 2, 4, StairDir.TowardMinusX, "Stone", t);

            // bush on T3 where the bird is trapped (stays in both eras)
            var bush = Group("Bush", t);
            Box("BushBlock", new Vector3(13.8f, 6, 0.8f), new Vector3(16.2f, 7.4f, 3.2f), "Leaf", bush);
            Shape(PrimitiveType.Sphere, "BushTop", new Vector3(15, 7.4f, 2), new Vector3(2.4f, 1.2f, 2.4f), "Leaf", bush);

            // hut on T4 (stays in both eras)
            var hut = Group("Hut", t);
            Box("Walls", new Vector3(1.8f, 8, 1), new Vector3(5.2f, 10.2f, 4), "HutWall", hut);
            Box("RoofLow", new Vector3(1.5f, 10.2f, 0.7f), new Vector3(5.5f, 10.7f, 4.3f), "Roof", hut, false);
            Box("RoofHigh", new Vector3(2.2f, 10.7f, 1.4f), new Vector3(4.8f, 11.2f, 3.6f), "Roof", hut, false);
            Box("RoofTop", new Vector3(2.9f, 11.2f, 2.1f), new Vector3(4.1f, 11.6f, 2.9f), "Roof", hut, false);
            Box("Door", new Vector3(5.2f, 8, 2), new Vector3(5.28f, 9.5f, 3), "Door", hut, false);
        }

        // ------------------------------------------------------------------ level 1 (past)

        static void BuildLevel1()
        {
            var p = Group("Level1_Past", null, EraMask.PastOnly);

            // stairs on the 3-wide T2 strip are kept shallow (1.6 deep) so the strip in front of them stays walkable
            Stairs("Stairs_T2_T3", 12, 15, 9, 10.6f, 4, 6, StairDir.TowardMinusZ, "Stone", p);
            Stairs("Stairs_T3_T4", 9, 11.4f, 2, 5, 6, 8, StairDir.TowardMinusX, "Stone", p);

            // wooden bridge over the river
            var bridge = Group("Bridge", p);
            Box("Deck", new Vector3(30, -0.25f, 19.5f), new Vector3(34, 0.1f, 28.5f), "Wood", bridge);
            Box("RailL", new Vector3(30, 0.1f, 20.5f), new Vector3(30.2f, 0.75f, 27.5f), "Wood", bridge, false);
            Box("RailR", new Vector3(33.8f, 0.1f, 20.5f), new Vector3(34, 0.75f, 27.5f), "Wood", bridge, false);

            // stranded fish in a drying puddle on the T0 east ledge
            Shape(PrimitiveType.Cylinder, "Puddle", new Vector3(39, 0.01f, 10), new Vector3(3.4f, 0.02f, 3.4f), "Water", p);
            var fishGo = Trigger("StrandedFish", new Vector3(39, 0, 10), new Vector3(1.8f, 1.2f, 1.8f), p);
            var fish = fishGo.AddComponent<StrandedFish>();
            fish.prompt = "捡起翻肚皮的小鱼";
            fish.interactionPoint = Point("InteractionPoint", new Vector3(39, 0, 11.6f), fishGo.transform);
            var fishVisual = new GameObject("Visual").transform;
            fishVisual.SetParent(fishGo.transform, false);
            SmallFish(fishVisual);
            fish.visual = fishVisual;

            // river edge where the fish is released
            var rz = Trigger("FishReleaseZone", new Vector3(38, 0, 21.6f), new Vector3(4, 1.6f, 2.6f), p, new Vector3(0, -0.2f, 0));
            var release = rz.AddComponent<FishReleaseZone>();
            release.prompt = "把小鱼放回河里";
            release.range = 1.2f;
            release.interactionPoint = Point("InteractionPoint", new Vector3(38, 0, 20.2f), rz.transform);
            release.splashPoint = Point("SplashPoint", new Vector3(38, -0.7f, 24), rz.transform);
            release.swimDirection = new Vector3(-1, 0, 0);
            release.marker = Shape(PrimitiveType.Cylinder, "Marker", new Vector3(38, 0.03f, 20.4f), new Vector3(1.4f, 0.02f, 1.4f), "Marker", rz.transform);

            // planting spots
            PlantSpot("TreeSpot", PlantingSpot.PlantType.Tree, new Vector3(29.2f, 2, 10.8f), new Vector3(29.2f, 2, 12.3f), p);
            PlantSpot("VineSpot", PlantingSpot.PlantType.Vine, new Vector3(16.5f, 4, 10.5f), new Vector3(18.0f, 4, 10.5f), p);

            // small bird tangled in a net on the bush
            var birdGo = Trigger("TrappedBird", new Vector3(15, 6, 3.4f), new Vector3(2.6f, 2.2f, 1.6f), p, new Vector3(0, 1, 0));
            var trapped = birdGo.AddComponent<TrappedBird>();
            trapped.prompt = "解开缠住小鸟的网";
            trapped.interactionPoint = Point("InteractionPoint", new Vector3(15, 6, 4.8f), birdGo.transform);
            var bird = new GameObject("Bird").transform;
            bird.SetParent(birdGo.transform, false);
            bird.localPosition = new Vector3(0, 1.0f, 0.15f);
            SmallBird(bird);
            trapped.bird = bird;
            var net = new GameObject("Net").transform;
            net.SetParent(birdGo.transform, false);
            net.localPosition = new Vector3(0, 1.0f, 0.4f);
            for (int i = -2; i <= 2; i++)
            {
                Shape(PrimitiveType.Cube, "NetV", new Vector3(i * 0.22f, 0, 0), new Vector3(0.03f, 1.0f, 0.03f), "Net", net, false, null, true);
                Shape(PrimitiveType.Cube, "NetH", new Vector3(0, i * 0.2f, 0), new Vector3(1.0f, 0.03f, 0.03f), "Net", net, false, null, true);
            }
            trapped.net = net.gameObject;

            // goal: the hut door
            var hutGoal = new GameObject("Goal_HutDoor");
            hutGoal.transform.SetParent(p, false);
            hutGoal.transform.position = new Vector3(6.4f, 8, 2.5f);
            var g = hutGoal.AddComponent<GoalZone>();
            g.kind = GoalZone.Kind.Hut;
            g.radius = 1.2f;
        }

        // ------------------------------------------------------------------ level 2 (future)

        static void BuildLevel2()
        {
            var f = Group("Level2_Future", null, EraMask.FutureOnly);

            // fallback routes: rubble slopes left by the landslides, plus a stone ford across the river
            // (all three sit on 3-wide strips, so they are shallow: 1.6 deep, leaving a walkable band in front)
            Stairs("Rubble_T4_T3", 0.5f, 3.5f, 6, 7.6f, 6, 8, StairDir.TowardMinusZ, "Rubble", f);
            Stairs("Rubble_T3_T2", 1, 4, 9, 10.6f, 4, 6, StairDir.TowardMinusZ, "Rubble", f);
            Stairs("Rubble_T2_T1", 6, 9, 12, 13.6f, 2, 4, StairDir.TowardMinusZ, "Rubble", f);
            var ford = Group("StoneFord", f);
            Box("Stone1", new Vector3(4, -1.5f, 20.4f), new Vector3(7, -0.1f, 22.4f), "Stone", ford);
            Box("Stone2", new Vector3(4.3f, -1.5f, 22.2f), new Vector3(7.3f, -0.2f, 24.4f), "Stone", ford);
            Box("Stone3", new Vector3(3.9f, -1.5f, 24.2f), new Vector3(6.9f, -0.1f, 26.2f), "Stone", ford);
            Box("Stone4", new Vector3(4.2f, -1.5f, 26), new Vector3(7.2f, -0.05f, 27.6f), "Stone", ford);

            // damage: chasm in front of the hut, ravine on T1, collapsed stairs, washed-away bridge
            var dmg = Group("Damage", f);
            Box("ChasmFloor", new Vector3(9, 4, 0), new Vector3(13, 4.08f, 6), "Pit", dmg, false);
            Box("RavineFloor", new Vector3(24, 0, 6), new Vector3(33, 0.08f, 8.5f), "Pit", dmg, false);
            Rock(dmg, new Vector3(10.5f, 4.3f, 2), 0.9f);
            Rock(dmg, new Vector3(12, 4.25f, 4.5f), 0.7f);
            Rock(dmg, new Vector3(27, 0.3f, 7.2f), 0.8f);
            Rock(dmg, new Vector3(31.5f, 0.3f, 7), 1.0f);
            Rock(dmg, new Vector3(13.2f, 4.2f, 10.3f), 0.6f);
            Rock(dmg, new Vector3(12.6f, 4.15f, 11.2f), 0.45f);
            Box("BridgeStubL", new Vector3(30, -0.3f, 19.6f), new Vector3(30.5f, 0.35f, 20.1f), "Wood", dmg, false);
            Box("BridgeStubR", new Vector3(33.5f, -0.3f, 27.9f), new Vector3(34, 0.35f, 28.4f), "Wood", dmg, false);

            // helper: grown bird carries the player over the chasm
            var birdPath = Group("BigBirdPath", f);
            var bigBirdGo = Trigger("BigBird", new Vector3(8.0f, 8, 4.6f), new Vector3(2.4f, 2.6f, 2.4f), f, new Vector3(0, 1.2f, 0));
            SetEra(bigBirdGo, EraMask.FutureOnly, ProgressFlags.BirdRescued);
            bigBirdGo.transform.rotation = Quaternion.Euler(0, 270, 0);
            BigBird(bigBirdGo.transform);
            var birdRide = bigBirdGo.AddComponent<RideHelper>();
            birdRide.prompt = "骑上长大的鸟，飞过缺口";
            birdRide.range = 1.2f;
            birdRide.interactionPoint = Point("InteractionPoint", new Vector3(6.6f, 8, 4.6f), bigBirdGo.transform);
            birdRide.path = new[]
            {
                Point("WP1", new Vector3(10, 10.5f, 4.8f), birdPath),
                Point("WP2", new Vector3(13, 10, 5.2f), birdPath),
                Point("WP3", new Vector3(15.5f, 6.0f, 5.4f), birdPath),
            };
            birdRide.dropPoint = Point("Drop", new Vector3(15.5f, 6, 7.0f), birdPath);
            birdRide.seatOffset = new Vector3(0, 2.3f, -0.2f);
            birdRide.speed = 5f;
            birdRide.bobAmplitude = 0.06f;

            // helper: grown fish ferries the player across the river
            var fishPath = Group("BigFishPath", f);
            var bigFishGo = Trigger("BigFish", new Vector3(31, -1.0f, 22.6f), new Vector3(2.4f, 1.8f, 3.6f), f, new Vector3(0, 0.5f, 0));
            SetEra(bigFishGo, EraMask.FutureOnly, ProgressFlags.FishRescued);
            BigFish(bigFishGo.transform);
            var fishRide = bigFishGo.AddComponent<RideHelper>();
            fishRide.prompt = "骑上长大的鱼，渡过河";
            fishRide.range = 1.2f;
            fishRide.interactionPoint = Point("InteractionPoint", new Vector3(31, 0, 20.3f), bigFishGo.transform);
            fishRide.path = new[] { Point("WP1", new Vector3(31, -1.0f, 25.4f), fishPath) };
            fishRide.dropPoint = Point("Drop", new Vector3(31, 0, 28.3f), fishPath);
            fishRide.seatOffset = new Vector3(0, 1.5f, 0.2f);
            fishRide.speed = 3f;
            fishRide.bobAmplitude = 0.1f;

            // helper: grown vine on the T3 cliff face (Z = 9) is a climbable NavMeshLink
            var vine = Group("GrownVine", f);
            SetEra(vine.gameObject, EraMask.FutureOnly, ProgressFlags.VinePlanted);
            Box("VineSheet", new Vector3(15.5f, 4, 9.0f), new Vector3(17.5f, 6.25f, 9.25f), "Vine", vine, false);
            Box("VineTop", new Vector3(15.5f, 6, 8.5f), new Vector3(17.5f, 6.08f, 9.25f), "Vine", vine, false);
            for (int i = 0; i < 7; i++)
            {
                var pos = new Vector3(15.6f + (i * 0.31f) % 1.8f, 4.3f + i * 0.27f, 9.3f);
                Shape(PrimitiveType.Sphere, "Leaf", pos, Vector3.one * (0.35f + (i % 3) * 0.08f), "LeafLight", vine);
            }
            var linkGo = new GameObject("VineLink");
            linkGo.transform.SetParent(vine, false);
            linkGo.transform.position = new Vector3(16.5f, 5, 9);
            var link = linkGo.AddComponent<NavMeshLink>();
            link.startPoint = new Vector3(0, 1, -0.7f);
            link.endPoint = new Vector3(0, -1, 1.0f);
            link.width = 1.5f;
            link.bidirectional = true;
            var climbGo = Trigger("VineClimb", new Vector3(16.5f, 5, 9.2f), new Vector3(2.2f, 2.6f, 0.8f), vine, Vector3.zero);
            var climb = climbGo.AddComponent<ClimbSpot>();
            climb.prompt = "顺着藤蔓爬下去";
            climb.range = 0.9f;
            climb.top = Point("Top", new Vector3(16.5f, 6, 7.9f), climbGo.transform);
            climb.bottom = Point("Bottom", new Vector3(16.5f, 4, 10.6f), climbGo.transform);

            // helper: grown tree fell across the T1 ravine (plain walkable collider)
            var tree = Group("FallenTree", f);
            SetEra(tree.gameObject, EraMask.FutureOnly, ProgressFlags.TreePlanted);
            Box("Trunk", new Vector3(28, 1.95f, 5.4f), new Vector3(30.4f, 2.35f, 9.1f), "Trunk", tree);
            Shape(PrimitiveType.Sphere, "Canopy1", new Vector3(31.8f, 2.9f, 4.0f), new Vector3(3.0f, 1.8f, 2.6f), "Leaf", tree);
            Shape(PrimitiveType.Sphere, "Canopy2", new Vector3(32.4f, 2.6f, 2.6f), new Vector3(2.0f, 1.4f, 2.0f), "LeafLight", tree);
            Shape(PrimitiveType.Cylinder, "Stump", new Vector3(30.8f, 2.25f, 10.4f), new Vector3(0.7f, 0.25f, 0.7f), "Trunk", tree);

            // goal: back in the village
            var villageGoal = new GameObject("Goal_Village");
            villageGoal.transform.SetParent(f, false);
            villageGoal.transform.position = new Vector3(38, 0, 32);
            var g = villageGoal.AddComponent<GoalZone>();
            g.kind = GoalZone.Kind.Village;
            g.radius = 2.5f;

            // overgrowth
            Shrub(f, new Vector3(20.5f, 4, 11.3f), 1.1f);
            Shrub(f, new Vector3(35, 0, 14.5f), 1.4f);
            Shrub(f, new Vector3(11, 2, 14.4f), 1.0f);
            Shrub(f, new Vector3(41, 0, 8), 1.3f);
            Shrub(f, new Vector3(2.2f, 0, 16.2f), 1.2f);
        }

        // ------------------------------------------------------------------ decoration (both eras)

        static void BuildDecor()
        {
            var d = Group("Decor");
            Tree(d, new Vector3(41, 0, 1.5f), 1.2f);
            Tree(d, new Vector3(41.3f, 0, 19.6f), 1.0f);
            Tree(d, new Vector3(1.2f, 0, 19.8f), 1.1f);
            Tree(d, new Vector3(22.8f, 4, 11.2f), 0.9f);
            Tree(d, new Vector3(17, 6, 0.8f), 0.9f);
            Tree(d, new Vector3(8.2f, 8, 0.8f), 0.8f);
            Tree(d, new Vector3(32.3f, 2, 0.8f), 0.9f);

            // village: signpost and two cottages
            Shape(PrimitiveType.Cylinder, "SignPost", new Vector3(40.5f, 0.8f, 30.5f), new Vector3(0.15f, 0.8f, 0.15f), "Wood", d, true);
            Box("SignBoard", new Vector3(39.9f, 1.3f, 30.4f), new Vector3(41.1f, 1.8f, 30.6f), "Wood", d, false);
            Cottage(d, new Vector3(8, 0, 32.5f));
            Cottage(d, new Vector3(15, 0, 33));
        }

        // ------------------------------------------------------------------ runtime objects

        static void BuildRuntime(NavMeshSurface surface)
        {
            var rt = new GameObject(RuntimeName).transform;

            var pastSpawn = Point("Spawn_Past_Village", new Vector3(38, 0, 32), rt);
            pastSpawn.rotation = Quaternion.Euler(0, 180, 0);
            var futureSpawn = Point("Spawn_Future_Hut", new Vector3(7.2f, 8, 2.5f), rt);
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
            if (type == PlantingSpot.PlantType.Tree)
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
            Shape(PrimitiveType.Sphere, "Body", t.TransformPoint(0, 0.3f, 0), new Vector3(1.6f, 0.9f, 3.0f), "Fish", visual);
            Shape(PrimitiveType.Cube, "Tail", t.TransformPoint(0, 0.3f, -1.7f), new Vector3(0.15f, 1.0f, 0.6f), "Fish", visual);
            Shape(PrimitiveType.Cube, "Fin", t.TransformPoint(0, 0.8f, -0.2f), new Vector3(0.1f, 0.4f, 0.8f), "Beak", visual);
            Shape(PrimitiveType.Sphere, "EyeL", t.TransformPoint(0.6f, 0.5f, 1.0f), Vector3.one * 0.18f, "Eye", visual);
            Shape(PrimitiveType.Sphere, "EyeR", t.TransformPoint(-0.6f, 0.5f, 1.0f), Vector3.one * 0.18f, "Eye", visual);
        }

        static void Tree(Transform parent, Vector3 basePos, float s)
        {
            var g = Group("Tree", parent);
            Shape(PrimitiveType.Cylinder, "Trunk", basePos + Vector3.up * 0.5f * s, new Vector3(0.35f, 0.5f, 0.35f) * s, "Trunk", g, true);
            Shape(PrimitiveType.Cube, "Crown1", basePos + Vector3.up * 1.6f * s, new Vector3(1.4f, 1.4f, 1.4f) * s, "Leaf", g, false, new Vector3(45, 45, 0));
            Shape(PrimitiveType.Cube, "Crown2", basePos + Vector3.up * 2.5f * s, new Vector3(0.9f, 0.9f, 0.9f) * s, "Leaf", g, false, new Vector3(45, 45, 0));
        }

        static void Shrub(Transform parent, Vector3 basePos, float s)
        {
            var g = Group("Shrub", parent);
            Shape(PrimitiveType.Sphere, "A", basePos + new Vector3(0, 0.35f, 0) * s, new Vector3(1.2f, 0.8f, 1.2f) * s, "LeafLight", g);
            Shape(PrimitiveType.Sphere, "B", basePos + new Vector3(0.45f, 0.3f, 0.3f) * s, new Vector3(0.8f, 0.6f, 0.8f) * s, "Leaf", g);
        }

        static void Rock(Transform parent, Vector3 pos, float s)
        {
            Shape(PrimitiveType.Cube, "Rock", pos, new Vector3(1.2f, 0.7f, 1.0f) * s, "Rubble", parent, false, new Vector3(12, 35, 8));
        }

        static void Cottage(Transform parent, Vector3 basePos)
        {
            var g = Group("Cottage", parent);
            Box("Walls", basePos + new Vector3(-1.4f, 0, -1.1f), basePos + new Vector3(1.4f, 1.9f, 1.1f), "HutWall", g);
            Box("Roof", basePos + new Vector3(-1.7f, 1.9f, -1.4f), basePos + new Vector3(1.7f, 2.4f, 1.4f), "Roof", g, false);
            Box("RoofTop", basePos + new Vector3(-1.0f, 2.4f, -0.8f), basePos + new Vector3(1.0f, 2.8f, 0.8f), "Roof", g, false);
        }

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

        static void Terrace(string name, float x0, float x1, float z0, float z1, float yBottom, float yTop, Transform parent, string topMat = "Grass")
        {
            var g = Group(name, parent);
            Box("Cliff", new Vector3(x0, yBottom, z0), new Vector3(x1, yTop - 0.3f, z1), "Rock", g);
            Box("Top", new Vector3(x0, yTop - 0.3f, z0), new Vector3(x1, yTop, z1), topMat, g);
        }

        static void Stairs(string name, float x0, float x1, float z0, float z1, float yBottom, float yTop, StairDir dir, string mat, Transform parent, int steps = 4)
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
