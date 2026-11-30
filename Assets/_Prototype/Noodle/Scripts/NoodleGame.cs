using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using T = Prototype.Noodle.NoodleTuning;

namespace Prototype.Noodle
{
    /// <summary>
    /// Director of the Noodle prototype. Builds everything at runtime, then runs the clock:
    ///   0:00 climb the strange forest of upright sticks;
    ///   1:30 steam starts seeping up from below;
    ///   2:00 the sticks soften and lean - pairs of tall ones tip together and make new footholds;
    ///   then the steam fills the view. On the highest stick a bubble drifts in, the bug hops inside and floats away,
    ///   and the camera pulls back: it was a pot of noodles on a stove all along.
    /// Keys: WASD move, Space jump (again in the air for a second hop), mouse look (click to capture, Esc to release),
    /// scroll zoom, R back to the last foothold. Debug: F1 info, F2 clock +30s, F3 jump to the end of the route.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class NoodleGame : MonoBehaviour
    {
        public int seed = 583;
        public bool showDebug;

        enum Phase { Climb, Ending, Done }
        Phase phase = Phase.Climb;

        float clock;
        bool leanDone;
        float leanT;

        NoodleField field;
        BugController bug;
        NoodleCamera camRig;
        Camera mainCam;
        Light sun;
        ParticleSystem steamLow, steamHigh, steamSurge, potSteam;
        bool surgeStarted;
        float surgeT;
        const float SurgeDuration = 7f;
        float steamAmt;   // 0..1, follows how far along the route you are
        const int SurgeFromEnd = 4;   // the steam surges up once you reach one of the last few platforms
        Transform kitchen, water;
        float waterY = 0.9f;
        float hintAlpha = 1f, endTextAlpha;

        readonly List<Transform> boilPool = new List<Transform>();
        readonly List<float> boilAge = new List<float>();
        readonly List<float> boilLife = new List<float>();
        bool boiling;

        // ================================================================== setup

        void Start()
        {
            Time.timeScale = 1f;
            BuildLighting();
            BuildCameras();
            BuildPotAndKitchen();

            var tints = new Material[NoodleArt.NoodleTints.Length];
            for (int i = 0; i < tints.Length; i++) tints[i] = NoodleArt.Opaque("Noodle" + i, NoodleArt.NoodleTints[i], 0.18f);

            field = new GameObject("NoodleField").AddComponent<NoodleField>();
            field.seed = seed;
            field.Build(tints);

            var start = field.route[0];
            bug = BugController.Create(null, start.TopCenter + Vector3.up * 0.05f);
            SetLayerRecursive(bug.gameObject, 2);
            bug.cam = mainCam.transform;
            bug.SetCheckpoint(start);
            bug.killY = waterY + 0.03f;

            // look along the route, a little towards the middle of the crater
            Vector3 toNext = field.route[1].transform.position - start.transform.position; toNext.y = 0f;
            Vector3 toCentre = -start.transform.position; toCentre.y = 0f;
            Vector3 look = toNext.normalized * 0.75f + toCentre.normalized * 0.25f;
            float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
            camRig.SnapTo(bug.transform, yaw);

            BuildSteam();
            Physics.SyncTransforms();
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }

        void BuildLighting()
        {
            var sunGo = new GameObject("Sun");
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(58f, -35f, 0f);

            var fillGo = new GameObject("Fill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.85f, 0.88f, 1f);
            fill.intensity = 0.25f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(25f, 150f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.72f, 0.68f, 0.62f);
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(0.72f, 0.68f, 0.62f));
            RenderSettings.ambientProbe = sh;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = NoodleArt.SteamCol;
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 160f;
        }

        void BuildCameras()
        {
            // black bars around the portrait view
            var barGo = new GameObject("Letterbox");
            var bar = barGo.AddComponent<Camera>();
            bar.depth = -100;
            bar.clearFlags = CameraClearFlags.SolidColor;
            bar.backgroundColor = Color.black;
            bar.cullingMask = 0;

            var existing = Camera.main;
            GameObject camGo = existing != null ? existing.gameObject : new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            mainCam = camGo.GetComponent<Camera>();
            mainCam.orthographic = false;
            mainCam.fieldOfView = 55f;
            mainCam.nearClipPlane = 0.03f;
            mainCam.farClipPlane = 400f;
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = NoodleArt.Paper;
            mainCam.depth = 0;
            camRig = camGo.GetComponent<NoodleCamera>();
            if (camRig == null) camRig = camGo.AddComponent<NoodleCamera>();
            camRig.FitPortrait();
        }

        // ================================================================== pot, stove, kitchen

        void BuildPotAndKitchen()
        {
            var root = new GameObject("Pot").transform;
            var metal = NoodleArt.Opaque("PotMetal", new Color(0.62f, 0.63f, 0.66f), 0.7f, 0.85f);
            var metalDark = NoodleArt.Opaque("PotMetalDark", new Color(0.35f, 0.36f, 0.38f), 0.55f, 0.8f);

            NoodleArt.MeshObject("Wall", root, NoodleArt.Tube(T.PotInnerRadius, T.PotInnerRadius + 0.3f, -0.4f, 6.5f, 96), metal);
            NoodleArt.Prim(PrimitiveType.Cylinder, "Bottom", root, new Vector3(0f, -0.4f, 0f), new Vector3((T.PotInnerRadius + 0.3f) * 2f, 0.1f, (T.PotInnerRadius + 0.3f) * 2f), metalDark);
            for (int s = -1; s <= 1; s += 2)
            {
                NoodleArt.Prim(PrimitiveType.Cube, "Handle", root, new Vector3((T.PotInnerRadius + 1.1f) * s, 5.6f, 0f), new Vector3(1.8f, 0.35f, 2.6f), metalDark);
                NoodleArt.Prim(PrimitiveType.Cube, "HandleMount", root, new Vector3((T.PotInnerRadius + 0.45f) * s, 5.6f, 0f), new Vector3(0.4f, 0.9f, 1.2f), metal);
            }

            water = NoodleArt.Prim(PrimitiveType.Cylinder, "Water", root, new Vector3(0f, waterY, 0f), new Vector3(T.PotInnerRadius * 2f, 0.02f, T.PotInnerRadius * 2f),
                NoodleArt.Opaque("Water", new Color(0.86f, 0.86f, 0.8f), 0.9f)).transform;

            // stove + kitchen: hidden until the reveal
            kitchen = new GameObject("Kitchen").transform;
            var stove = NoodleArt.Opaque("Stove", new Color(0.13f, 0.13f, 0.14f), 0.5f, 0.3f);
            var grate = NoodleArt.Opaque("Grate", new Color(0.08f, 0.08f, 0.08f), 0.3f, 0.6f);
            var counter = NoodleArt.Opaque("Counter", new Color(0.82f, 0.78f, 0.7f), 0.35f);
            var cabinet = NoodleArt.Opaque("Cabinet", new Color(0.55f, 0.42f, 0.32f), 0.25f);
            var tile = NoodleArt.Opaque("Tile", new Color(0.9f, 0.88f, 0.82f), 0.6f);
            var tileAlt = NoodleArt.Opaque("TileAlt", new Color(0.84f, 0.86f, 0.84f), 0.6f);
            var flame = NoodleArt.Emissive("Flame", new Color(0.3f, 0.5f, 1f), new Color(0.6f, 1.2f, 4f));

            NoodleArt.Prim(PrimitiveType.Cube, "Cooktop", kitchen, new Vector3(0f, -1.05f, 0f), new Vector3(26f, 0.3f, 22f), stove);
            NoodleArt.Prim(PrimitiveType.Cube, "Counter", kitchen, new Vector3(0f, -1.3f, 2f), new Vector3(90f, 0.5f, 30f), counter);
            NoodleArt.Prim(PrimitiveType.Cube, "Cabinets", kitchen, new Vector3(0f, -10f, 1f), new Vector3(90f, 17f, 28f), cabinet);
            for (int k = 0; k < 4; k++)
            {
                var bar = NoodleArt.Prim(PrimitiveType.Cube, "Grate", kitchen, new Vector3(0f, -0.7f, 0f), new Vector3(21f, 0.35f, 0.45f), grate);
                bar.transform.localRotation = Quaternion.Euler(0f, k * 45f, 0f);
            }
            for (int k = 0; k < 28; k++)
            {
                float a = k * Mathf.PI * 2f / 28f;
                NoodleArt.Prim(PrimitiveType.Capsule, "Flame", kitchen, new Vector3(Mathf.Cos(a) * 4.5f, -0.75f, Mathf.Sin(a) * 4.5f), new Vector3(0.25f, 0.18f, 0.25f), flame);
            }
            var glowGo = new GameObject("FlameGlow");
            glowGo.transform.SetParent(kitchen, false);
            glowGo.transform.localPosition = new Vector3(0f, -0.6f, -6f);
            var glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.5f, 0.65f, 1f);
            glow.range = 14f;
            glow.intensity = 3f;

            // back wall with tiles
            NoodleArt.Prim(PrimitiveType.Cube, "BackWall", kitchen, new Vector3(0f, 20f, 18f), new Vector3(90f, 44f, 0.5f), tile);
            for (int x = -8; x <= 8; x++)
                for (int y = 0; y < 9; y++)
                {
                    if ((x + y) % 2 != 0) continue;
                    NoodleArt.Prim(PrimitiveType.Cube, "Tile", kitchen, new Vector3(x * 3.2f, 0.6f + y * 3.2f, 17.7f), new Vector3(3.15f, 3.15f, 0.12f), tileAlt);
                }
            // a few kitchen bits so the scale reads
            var jar = NoodleArt.Opaque("Jar", new Color(0.7f, 0.82f, 0.78f), 0.8f);
            NoodleArt.Prim(PrimitiveType.Cylinder, "Jar", kitchen, new Vector3(-18f, 3.2f, 10f), new Vector3(5f, 4.4f, 5f), jar);
            NoodleArt.Prim(PrimitiveType.Cylinder, "JarLid", kitchen, new Vector3(-18f, 7.8f, 10f), new Vector3(5.2f, 0.4f, 5.2f), NoodleArt.Opaque("Lid", new Color(0.5f, 0.35f, 0.25f), 0.3f));
            NoodleArt.Prim(PrimitiveType.Cube, "Board", kitchen, new Vector3(19f, -0.9f, 6f), new Vector3(12f, 0.6f, 8f), NoodleArt.Opaque("Board", new Color(0.72f, 0.55f, 0.36f), 0.2f));
            kitchen.gameObject.SetActive(false);
        }

        // ================================================================== steam

        ParticleSystem MakeSteam(string name, Vector3 pos, Vector3 boxSize, Vector2 rise, Vector2 size, float lifetime, float alpha)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.75f, lifetime);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 1f, 1f, alpha);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(rise.x, rise.y);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));

            var rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = NoodleArt.SoftParticle("Steam");
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            ps.Play();
            return ps;
        }

        void BuildSteam()
        {
            float d = T.FieldRadius * 2f;
            steamLow = MakeSteam("SteamLow", new Vector3(0f, 2.6f, 0f), new Vector3(d, 0.5f, d), new Vector2(0.5f, 1.2f), new Vector2(1.5f, 4f), 13f, 0.22f);
            steamHigh = MakeSteam("SteamHigh", new Vector3(0f, 3f, 0f), new Vector3(d, 2f, d), new Vector2(0.15f, 0.5f), new Vector2(1.2f, 3.5f), 10f, 0.18f);
            // the rising front: its emitter climbs from the bottom towards the summit, leaving a column of steam below
            steamSurge = MakeSteam("SteamSurge", new Vector3(0f, 3f, 0f), new Vector3(d, 1.2f, d), new Vector2(0.4f, 1.0f), new Vector2(2f, 5f), 7f, 0.28f);
            potSteam = MakeSteam("PotSteam", new Vector3(0f, 5f, 0f), new Vector3(d, 0.5f, d), new Vector2(1.5f, 3f), new Vector2(2.5f, 6f), 7f, 0.16f);
        }

        static void SetRate(ParticleSystem ps, float rate)
        {
            var em = ps.emission;
            em.rateOverTime = rate;
        }

        // ================================================================== loop

        void Update()
        {
            var kb = Keyboard.current;
            float dt = Time.deltaTime;

            if (kb != null)
            {
                if (kb.f1Key.wasPressedThisFrame) showDebug = !showDebug;
                if (kb.rKey.wasPressedThisFrame)
                {
                    if (phase == Phase.Climb) bug.RespawnAtCheckpoint();
                    else if (phase == Phase.Done) Restart();
                }
                if (phase == Phase.Climb && kb.f2Key.wasPressedThisFrame) clock += 30f;
                if (phase == Phase.Climb && kb.f4Key.wasPressedThisFrame) bug.autopilot = !bug.autopilot;
                if (kb.f5Key.wasPressedThisFrame) debugClearFog = !debugClearFog;
                if (phase == Phase.Climb && kb.f3Key.wasPressedThisFrame)
                {
                    var last = field.route[field.route.Count - 1];
                    bug.SetCheckpoint(last);
                    bug.RespawnAtCheckpoint();
                }
            }

            if (phase == Phase.Climb)
            {
                clock += dt;
                if (clock > 8f) hintAlpha = Mathf.MoveTowards(hintAlpha, 0f, dt * 0.5f);
                UpdateAtmosphere();
                UpdateLean(dt);
                if (bug.autopilot) Autopilot();

                if (leanDone && bug.Grounded && bug.Ground == field.summit)
                    StartCoroutine(Ending());
            }

            UpdateBoil(dt);
        }

        void UpdateAtmosphere()
        {
            // Steam follows progress along the route, not the clock:
            //   first third: none; from 1/3 it starts seeping up from below and keeps building;
            //   on any of the last few platforms it surges upwards and swallows the view.
            int cp = bug != null && bug.Checkpoint != null ? bug.Checkpoint.routeIndex : 0;
            int last = Mathf.Max(1, field.route.Count - 1);
            float progress = cp / (float)last;
            float surgeAt = (field.route.Count - SurgeFromEnd) / (float)last;
            float target = Mathf.Clamp01((progress - 1f / 3f) / Mathf.Max(0.01f, surgeAt - 1f / 3f));
            steamAmt = Mathf.MoveTowards(steamAmt, target, Time.deltaTime * 0.15f);   // ease, never jump

            SetRate(steamLow, steamAmt > 0f ? Mathf.Lerp(40f, 180f, steamAmt) : 0f);
            float haze = steamAmt * 0.4f;

            if (!surgeStarted && cp >= field.route.Count - SurgeFromEnd) surgeStarted = true;
            if (surgeStarted) surgeT = Mathf.MoveTowards(surgeT, 1f, Time.deltaTime / SurgeDuration);
            float st = surgeT * surgeT * (3f - 2f * surgeT);

            float bottom = 3f;
            float front = Mathf.Lerp(bottom, field.SummitHeight - 0.8f, st);
            steamSurge.transform.position = new Vector3(0f, front, 0f);
            var shape = steamHigh.shape;
            float fill = Mathf.Max(0.5f, front - bottom);
            shape.scale = new Vector3(T.FieldRadius * 2f, fill, T.FieldRadius * 2f);
            steamHigh.transform.position = new Vector3(0f, bottom + fill * 0.5f, 0f);
            SetRate(steamSurge, surgeStarted ? Mathf.Lerp(250f, 450f, st) : 0f);
            SetRate(steamHigh, st * 300f);

            float fog = Mathf.Max(haze, st);
            if (debugClearFog) fog = 0f;
            RenderSettings.fogStartDistance = Mathf.Lerp(60f, 0.2f, fog);
            RenderSettings.fogEndDistance = Mathf.Lerp(160f, 5.5f, fog);
            mainCam.backgroundColor = Color.Lerp(NoodleArt.Paper, NoodleArt.SteamCol, fog);
            sun.intensity = Mathf.Lerp(1.25f, 0.9f, fog);
        }

        void UpdateLean(float dt)
        {
            if (leanDone || clock < T.LeanStart) return;
            leanT = Mathf.Clamp01((clock - T.LeanStart) / T.LeanDuration);
            field.SetLean(leanT);
            Physics.SyncTransforms();
            if (leanT >= 1f) leanDone = true;
        }

        // ================================================================== debug autopilot (F4)

        int autoTarget = -1, autoFinale;
        float autoStuck;
        bool debugClearFog;
        string autoInfo = "";

        /// <summary>Walks the route: heads for the next foothold, jumps at the edge, double-jumps at the top of the arc.</summary>
        void Autopilot()
        {
            int cp = bug.Checkpoint != null ? bug.Checkpoint.routeIndex : 0;
            Vector3 targetTop;
            var route = field.route;
            int finaleIdx = -1;
            if (cp < route.Count - 1) targetTop = route[cp + 1].TopCenter;
            else
            {
                if (!leanDone) { bug.autoWish = Vector3.zero; return; }   // wait for the noodles to lean
                // remember which meeting point we've reached (only counts once we're standing on it)
                if (bug.Grounded)
                    for (int i = 0; i < field.finalePoints.Count; i++)
                    {
                        Vector3 fp = field.finalePoints[i];
                        Vector3 d = bug.transform.position - fp; d.y = 0f;
                        if (d.magnitude < 0.5f && bug.transform.position.y > fp.y - 0.2f) autoFinale = Mathf.Max(autoFinale, i + 1);
                    }
                finaleIdx = autoFinale;
                targetTop = finaleIdx < field.finalePoints.Count ? field.finalePoints[finaleIdx] : field.summit.TopCenter;
            }

            Vector3 pos = bug.transform.position;
            Vector3 to = targetTop - pos; to.y = 0f;
            float dist = to.magnitude;
            autoInfo = $"target cp{cp} finale{finaleIdx} dist {dist:0.00} dy {targetTop.y - pos.y:0.00} gnd {(bug.Ground != null ? bug.Ground.name : "-")}";
            Vector3 dir = dist > 1e-3f ? to / dist : Vector3.zero;
            bug.autoWish = dist > 0.05f ? dir : Vector3.zero;

            if (bug.Grounded)
            {
                // jump when the ground ends just ahead
                Vector3 probe = pos + dir * 0.16f + Vector3.up * 0.1f;
                bool edge = !Physics.Raycast(probe, Vector3.down, 0.25f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                if (edge && dist > 0.2f) bug.autoJump = true;
            }
            else
            {
                // second hop near the apex if the target is still above us
                if (bug.AirJumpsLeft > 0 && bug.VerticalSpeed < 0.6f && targetTop.y > pos.y - 0.25f) bug.autoJump = true;
            }

            int key = cp * 10 + finaleIdx;
            if (key != autoTarget) { autoTarget = key; autoStuck = 0f; }
            autoStuck += Time.deltaTime;
            if (autoStuck > 12f && leanDone) { autoStuck = 0f; autoFinale = 0; bug.RespawnAtCheckpoint(); }
        }

        // ================================================================== ending

        IEnumerator Ending()
        {
            phase = Phase.Ending;
            bug.controlEnabled = false;
            camRig.SetScripted(true);
            Transform camT = mainCam.transform;

            Vector3 summitTop = field.summit.TopCenter;
            Vector3 hover = summitTop + Vector3.up * 0.42f;

            // 1) a bubble drifts in out of the steam
            var bubble = new GameObject("Bubble").transform;
            var bubMat = NoodleArt.Transparent("Bubble", new Color(0.82f, 0.9f, 1f, 0.28f));
            var shell = NoodleArt.Prim(PrimitiveType.Sphere, "Shell", bubble, Vector3.zero, Vector3.one * 0.5f, bubMat);
            shell.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var shine = NoodleArt.Prim(PrimitiveType.Sphere, "Shine", bubble, new Vector3(-0.1f, 0.12f, -0.1f), new Vector3(0.07f, 0.05f, 0.07f),
                NoodleArt.Emissive("Shine", Color.white, new Color(1.2f, 1.2f, 1.2f)));
            shine.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            Vector3 side = Vector3.Cross(Vector3.up, field.wedgeDirIn).normalized;
            Vector3 from = hover + side * 4f + Vector3.up * 1.5f - field.wedgeDirIn * 2f;
            bubble.position = from;

            Vector3 camFrom = camT.position;
            Vector3 camLook = hover;
            float t = 0f;
            const float floatIn = 4f;
            while (t < floatIn)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / floatIn);
                bubble.position = Vector3.Lerp(from, hover, k) + new Vector3(0f, Mathf.Sin(t * 2.2f) * 0.05f * (1f - k), 0f);
                Wobble(shell.transform, t);
                // the camera eases round to frame both
                Vector3 mid = Vector3.Lerp(bug.transform.position, bubble.position, 0.5f);
                camLook = Vector3.Lerp(camLook, mid, 1f - Mathf.Exp(-3f * Time.deltaTime));
                Vector3 want = mid - field.wedgeDirIn * 1.8f + side * 0.9f + Vector3.up * 0.7f;
                camT.position = Vector3.Lerp(camFrom, want, Mathf.SmoothStep(0f, 1f, t / floatIn));
                camT.rotation = Quaternion.LookRotation(camLook - camT.position, Vector3.up);
                yield return null;
            }

            // 2) the bug hops in by itself
            yield return StartCoroutine(bug.HopTo(bubble, 0.6f, 0.35f));
            yield return new WaitForSeconds(0.5f);

            // 3) the bubble floats up and away; the camera pulls back to reveal the pot
            Vector3 endBubble = new Vector3(-2.5f, 21f, -36f);   // upper left of the final shot, near the camera
            Vector3 ctrl = hover + Vector3.up * 3f + (endBubble - hover).normalized * 2f;
            Vector3 camEnd = new Vector3(0f, 24f, -52f);
            Vector3 lookEnd = new Vector3(0f, 4f, 4f);
            camFrom = camT.position;
            Vector3 lookFrom = camLook;

            kitchen.gameObject.SetActive(true);
            field.PrepareCollapse();
            float fogS0 = RenderSettings.fogStartDistance, fogE0 = RenderSettings.fogEndDistance;
            Color bg0 = mainCam.backgroundColor;

            const float rise = 14f, pull = 10f, pullDelay = 1.8f, collapseDelay = 3f, collapseDur = 7f;
            t = 0f;
            boiling = false;
            while (t < Mathf.Max(rise, pullDelay + pull, collapseDelay + collapseDur) + 0.5f)
            {
                t += Time.deltaTime;

                float b = Mathf.Clamp01(t / rise);
                float bb = b * b * (3f - 2f * b);
                Vector3 p0 = Vector3.Lerp(hover, ctrl, bb), p1 = Vector3.Lerp(ctrl, endBubble, bb);
                bubble.position = Vector3.Lerp(p0, p1, bb) + new Vector3(Mathf.Sin(t * 0.9f) * 0.3f, 0f, Mathf.Cos(t * 0.7f) * 0.2f) * b;
                bubble.localScale = Vector3.one * Mathf.Lerp(1f, 6.5f, bb);   // reads at the wide shot
                Wobble(shell.transform, t);

                float c = Mathf.Clamp01((t - pullDelay) / pull);
                float cc = c * c * c * (c * (c * 6f - 15f) + 10f);
                // early on stay close to the bubble, then sweep out to the wide shot
                Vector3 follow = bubble.position - field.wedgeDirIn * 2.2f + Vector3.up * 0.8f;
                Vector3 nearPos = Vector3.Lerp(camFrom, follow, Mathf.Clamp01(t / pullDelay));
                camT.position = Vector3.Lerp(nearPos, camEnd, cc);
                Vector3 look = Vector3.Lerp(Vector3.Lerp(lookFrom, bubble.position, Mathf.Clamp01(t / 1.2f)), lookEnd, cc);
                camT.rotation = Quaternion.LookRotation(look - camT.position, Vector3.up);
                mainCam.fieldOfView = Mathf.Lerp(55f, 50f, cc);

                // the fog lifts as we get out of the pot
                float f = Mathf.Clamp01((t - pullDelay) / (pull * 0.6f));
                RenderSettings.fogStartDistance = Mathf.Lerp(fogS0, 140f, f);
                RenderSettings.fogEndDistance = Mathf.Lerp(fogE0, 420f, f);
                mainCam.backgroundColor = Color.Lerp(bg0, NoodleArt.Paper, f);
                SetRate(steamHigh, Mathf.Lerp(220f, 0f, f));
                SetRate(steamSurge, Mathf.Lerp(320f, 0f, f));
                SetRate(steamLow, Mathf.Lerp(140f, 0f, f));
                SetRate(potSteam, f * 35f);

                // the noodles soften and slump into the pot
                float u = Mathf.Clamp01((t - collapseDelay) / collapseDur);
                if (u > 0f)
                {
                    field.SetCollapse(u);
                    water.localPosition = new Vector3(0f, Mathf.Lerp(waterY, 4.3f, Mathf.SmoothStep(0f, 1f, u)), 0f);
                    if (u > 0.3f) boiling = true;
                }
                yield return null;
            }

            phase = Phase.Done;
            // let the bubble keep drifting off
            while (true)
            {
                bubble.position += new Vector3(-0.35f, 0.25f, -0.1f) * Time.deltaTime;
                Wobble(shell.transform, Time.time);
                endTextAlpha = Mathf.MoveTowards(endTextAlpha, 1f, Time.deltaTime * 0.4f);
                yield return null;
            }
        }

        /// <summary>Soft jelly wobble of the bubble shell (base diameter 0.5).</summary>
        static void Wobble(Transform shell, float time)
        {
            float a = Mathf.Sin(time * 3.1f) * 0.04f, b = Mathf.Sin(time * 2.3f + 1f) * 0.04f;
            shell.localScale = new Vector3(0.5f * (1f + a), 0.5f * (1f - a + b), 0.5f * (1f - b));
        }

        static void Restart()
        {
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.name);
#endif
        }

        void UpdateBoil(float dt)
        {
            if (!boiling) return;
            var mat = NoodleArt.Opaque("BoilBubble", new Color(0.93f, 0.93f, 0.9f), 0.9f);
            // spawn
            int want = 60;
            if (boilPool.Count < want && Random.value < 0.6f)
            {
                var b = NoodleArt.Prim(PrimitiveType.Sphere, "Boil", water.parent, Vector3.zero, Vector3.zero, mat).transform;
                b.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                boilPool.Add(b); boilAge.Add(99f); boilLife.Add(1f);
            }
            for (int i = 0; i < boilPool.Count; i++)
            {
                boilAge[i] += dt;
                var b = boilPool[i];
                if (boilAge[i] >= boilLife[i])
                {
                    Vector2 c = Random.insideUnitCircle * (T.PotInnerRadius - 0.8f);
                    b.localPosition = new Vector3(c.x, water.localPosition.y, c.y);
                    boilAge[i] = 0f;
                    boilLife[i] = Random.Range(0.6f, 1.4f);
                    b.localScale = Vector3.zero;
                    continue;
                }
                float k = boilAge[i] / boilLife[i];
                float s = k < 0.85f ? Mathf.Lerp(0.2f, 1.6f, k / 0.85f) : Mathf.Lerp(1.9f, 0f, (k - 0.85f) / 0.15f);
                b.localScale = new Vector3(s, s * 0.6f, s);
            }
        }

        // ================================================================== HUD

        GUIStyle style, small;

        void OnGUI()
        {
            if (mainCam == null) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft };
            }
            Rect pr = mainCam.pixelRect;
            Rect view = new Rect(pr.x, Screen.height - pr.yMax, pr.width, pr.height);
            int fs = Mathf.Max(12, Mathf.RoundToInt(view.height / 45f));
            style.fontSize = fs;
            small.fontSize = Mathf.Max(10, fs - 4);

            Color ink = new Color(0.25f, 0.22f, 0.2f);

            if (phase == Phase.Climb && hintAlpha > 0.01f)
            {
                style.normal.textColor = new Color(ink.r, ink.g, ink.b, hintAlpha);
                GUI.Label(new Rect(view.x + 16, view.yMax - fs * 9f, view.width - 32, fs * 7.5f),
                    "WASD move  ·  Space jump\nSpace again in the air: double jump\nClick to look with the mouse  ·  Esc release\nThin sticks can't hold you", style);
            }

            if (phase == Phase.Climb && bug != null && bug.TimeOffRoute > 3f)
            {
                style.normal.textColor = ink;
                GUI.Label(new Rect(view.x + 20, view.yMax - fs * 3.5f, view.width - 40, fs * 2f), "Press R to return to your last foothold", style);
            }

            if (phase == Phase.Done && endTextAlpha > 0.01f)
            {
                style.normal.textColor = new Color(ink.r, ink.g, ink.b, endTextAlpha);
                GUI.Label(new Rect(view.x + 20, view.yMax - fs * 3f, view.width - 40, fs * 2f), "Press R to play again", style);
            }

            if (showDebug)
            {
                small.normal.textColor = Color.black;
                int m = Mathf.FloorToInt(clock / 60f), s = Mathf.FloorToInt(clock % 60f);
                string cp = bug != null && bug.Checkpoint != null ? bug.Checkpoint.routeIndex + "/" + field.route.Count : "-";
                GUI.Label(new Rect(view.x + 10, view.y + 10, view.width - 20, fs * 8f),
                    $"{m}:{s:00}  phase {phase}  lean {leanT:0.00}  surge {surgeT:0.00}  auto {(bug != null && bug.autopilot ? "on" : "off")}\ncheckpoint {cp}  pillars {field.pillars.Count}\nF2 +30s   F3 to route end   F4 autopilot   F5 fog\n{autoInfo}", small);
            }
        }
    }
}
