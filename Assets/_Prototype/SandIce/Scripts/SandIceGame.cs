using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Prototype.SandIce
{
    public enum Phase { Boot, L1Intro, L1Walk, L1End, L2Intro, L2Walk, L2End, Done }

    /// <summary>
    /// Director of the Sand &amp; Ice prototype. Builds the whole map at runtime, then runs the two levels on it:
    /// level 1, the sand person walks right from the beach, loses sand on the snow and pours it into two puzzles;
    /// level 2, the ice person reads his letter and walks left over the same map, past everything level 1 left behind,
    /// picking up the buttons and the pine cone that fell off him; then a scrapbook page of their friendship.
    /// Keys: A/D move, E interact (hold to pour), R restart, F5 jump to level 2, F1 numbers, F9 autoplay.
    /// </summary>
    public class SandIceGame : MonoBehaviour
    {
        public static SandIceGame Instance { get; private set; }

        public Tuning tuning = new Tuning();
        public bool showNumbers;

        // test hooks: set these to drive the game without a keyboard
        [System.NonSerialized] public float? autoAxis;
        [System.NonSerialized] public bool autoPress, autoHold;

        public Phase State { get; private set; }
        public int l1Step, l2Step;

        public Track track;
        public Walker sand, ice;
        public SandBody body;
        public SandTrail trail;
        public Grains grains;
        public IceHole hole;
        public BalanceGate gate;
        public Bird bird;
        public StoryUI ui;
        public CameraFollow2D follow;

        Walker active;
        bool control, pouring;
        float inputBlockUntil;
        Spot current;
        SpriteRenderer heldLetter;
        Transform waves;
        bool snowHintShown, holeDoneSeen, gateDoneSeen, autopilot;
        NightSky night;

        /// <summary>Something of the sand person's lying on the snow in level 2.</summary>
        class Keepsake
        {
            public string name;
            public float x;
            public Transform t;
            public SpriteRenderer glint;
            public bool picked;
        }

        readonly List<Keepsake> keepsakes = new List<Keepsake>();
        int Found { get { int n = 0; foreach (var k in keepsakes) if (k.picked) n++; return n; } }
        readonly List<Spot> spots = new List<Spot>();
        readonly List<Bark> barks = new List<Bark>();

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            Time.timeScale = 1f;
            Build();
            StartCoroutine(Level1());
        }

        // ================================================================== building

        void Build()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera", typeof(Camera));
                go.tag = "MainCamera";
                cam = go.GetComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = tuning.camSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Pal.Paper;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;

            track = new Track(Layout.Ground, Layout.SnowStart);
            var lineMat = new Material(Shader.Find("Sprites/Default"));

            var worldRoot = new GameObject("World").transform;
            worldRoot.SetParent(transform, false);

            follow = cam.gameObject.GetComponent<CameraFollow2D>();
            if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow2D>();
            follow.track = track;
            follow.minX = Layout.CamMinX;
            follow.maxX = Layout.CamMaxX;
            follow.targetSize = tuning.camSize;

            World.BuildGround(worldRoot, track, Layout.HoleX0, Layout.HoleX1, Layout.HoleDepth);
            World.BuildSea(worldRoot, track, out waves);
            World.BuildSky(worldRoot, follow, tuning.camSize);
            World.BuildPaperGrain(cam.transform);
            World.BuildProps(worldRoot, track);

            grains = new GameObject("Grains").AddComponent<Grains>();
            grains.transform.SetParent(transform, false);
            grains.Init(track);
            trail = new GameObject("Sand Trail").AddComponent<SandTrail>();
            trail.transform.SetParent(transform, false);
            trail.Init(track);

            // puzzles
            hole = new GameObject("Ice Hole").AddComponent<IceHole>();
            hole.transform.SetParent(worldRoot, false);
            hole.Build(Layout.HoleX0, Layout.HoleX1, track.GroundAt(Layout.HoleX0), Layout.HoleDepth, tuning.holeSand);
            track.safeOnSnow.Add(x => hole.Done && hole.Contains(x));
            track.AddBlocker("hole", hole.x0, +1, () => !hole.Done);
            track.AddBlocker("hole", hole.x1, -1, () => !hole.Done);

            gate = new GameObject("Balance Gate").AddComponent<BalanceGate>();
            gate.transform.SetParent(worldRoot, false);
            gate.Build(Layout.PivotX, track.GroundAt(Layout.PivotX), tuning.panSand, lineMat);
            track.AddBlocker("gate", gate.GateLeftEdge, +1, () => !gate.Done);
            track.AddBlocker("gate", gate.GateX + gate.gateWidth * 0.5f, -1, () => !gate.Done);

            track.AddBlocker("beach", Layout.BeachLimitX, +1, () => State <= Phase.L1Walk && l1Step < 3);
            track.AddBlocker("letter", Layout.IcePostX - 2.2f, -1, () => State >= Phase.L2Intro && l2Step == 0);

            // characters
            sand = MakeWalker("Sand Person", Paint.SandPerson(), Z.Hero, 0.55f, 1.5f);
            body = sand.gameObject.AddComponent<SandBody>();
            body.Init(sand, tuning, trail, grains);
            body.floor = () => tuning.endSand + Mathf.Max(0f, hole.need - hole.filled) + Mathf.Max(0f, gate.need - gate.loaded);
            body.chunkLost = OnChunkLost;
            DressSandPerson();
            heldLetter = new GameObject("Held Letter").AddComponent<SpriteRenderer>();
            heldLetter.transform.SetParent(sand.Renderer.transform, false);
            heldLetter.sprite = Paint.Envelope();
            heldLetter.sortingOrder = Z.Hero + 1;
            heldLetter.enabled = false;

            ice = MakeWalker("Ice Person", Paint.IcePerson(), Z.Hero, 0.55f, 1.5f);
            ice.gameObject.SetActive(false);

            // evening falls as he gets to the gate (chapter 1); chapter 2 is broad daylight
            night = new GameObject("Night").AddComponent<NightSky>();
            night.Init(cam);

            bird = new GameObject("Bird").AddComponent<Bird>();
            bird.transform.SetParent(transform, false);
            bird.Init();
            bird.transform.position = new Vector3(Layout.PerchX + 0.05f, track.GroundAt(Layout.PerchX) + 1.6f, 0f);
            bird.Face(false);

            ui = new GameObject("Story UI").AddComponent<StoryUI>();
            ui.transform.SetParent(transform, false);
            ui.Build();
            ui.cam = cam;
            ui.advance = Pressed;
            ui.autoType = () => autopilot;

            BuildSpots();
        }

        /// <summary>
        /// Button eyes and a pine cone hat. They are props, not part of the body sprite: as he loses sand his body
        /// shrinks but they keep their size, so by the end they look far too big for him.
        /// </summary>
        void DressSandPerson()
        {
            const float mid = 0.245f, half = 0.09f, eyeRadius = 0.08f;
            // the eyes stay where the face is, but never closer together than their own width
            System.Func<float, Vector2> Eye(int side, float y) => size =>
                new Vector2(mid + side * Mathf.Max(half, eyeRadius * 1.04f / size), y);
            sand.AddProp("Eye L", Paint.ButtonEye(0), Eye(-1, 1.03f), Z.Hero + 2, 8f);
            sand.AddProp("Eye R", Paint.ButtonEye(1), Eye(+1, 1.01f), Z.Hero + 2, -14f);
            sand.AddProp("Pine Cone", Paint.PineConeHat(), size => new Vector2(-0.04f, 1.42f), Z.Hero + 1, -6f);
        }

        Walker MakeWalker(string name, Sprite sprite, int order, float halfWidth, float height)
        {
            var w = new GameObject(name).AddComponent<Walker>();
            w.transform.SetParent(transform, false);
            w.Init(track, sprite, order, halfWidth, height);
            w.speed = tuning.walkSpeed;
            w.uphillSlow = tuning.uphillSlow;
            w.minX = Layout.WalkMinX;
            w.maxX = Layout.WalkMaxX;
            return w;
        }

        void SetActiveWalker(Walker w)
        {
            active = w;
            follow.target = w;
        }

        void AddSpot(string name, Walker who, float x0, float x1, System.Func<bool> when, string prompt, System.Action press, System.Func<Vector3> mark)
        {
            spots.Add(new Spot { name = name, who = who, x0 = x0, x1 = x1, active = when, prompt = () => prompt, press = press, mark = mark });
        }

        void AddHoldSpot(string name, Walker who, float x0, float x1, System.Func<bool> when, string prompt, System.Action<float> tick, System.Func<Vector3> mark)
        {
            spots.Add(new Spot { name = name, who = who, x0 = x0, x1 = x1, active = when, prompt = () => prompt, hold = true, holdTick = tick, mark = mark });
        }

        Vector3 Above(float x, float h) => new Vector3(x, track.GroundAt(x) + h, 0f);

        void AddBark(string name, Walker who, System.Func<float> x0, System.Func<float> x1, System.Func<bool> when, System.Action fire)
        {
            barks.Add(new Bark { name = name, who = who, x0 = x0, x1 = x1, active = when, fire = fire });
        }

        void Say(Walker w, string text, float duration = 3.6f)
        {
            ui.Bubble(w.transform, new Vector3(0f, w.Height + 0.35f, 0f), text, duration);
        }

        void BuildSpots()
        {
            bool L1() => State == Phase.L1Walk;
            bool L2() => State == Phase.L2Walk;

            // ---- level 1: the letter, the bird, the two puzzles
            AddSpot("read", sand, Layout.TableX - 1.5f, Layout.TableX + 1.1f, () => L1() && l1Step == 0, Story.PromptRead,
                () => StartCoroutine(ReadIceLetter()), () => Above(Layout.TableX, 1.45f));
            AddSpot("write", sand, Layout.TableX - 1.5f, Layout.TableX + 1.1f, () => L1() && l1Step == 1, Story.PromptWrite,
                () => StartCoroutine(WriteReply()), () => Above(Layout.TableX, 1.45f));
            AddSpot("bird", sand, Layout.PerchX - 1.4f, Layout.PerchX + 1.3f, () => L1() && l1Step == 2, Story.PromptGiveBird,
                () => StartCoroutine(SendBird()), () => bird.transform.position + new Vector3(0f, 0.85f, 0f));
            AddHoldSpot("hole", sand, Layout.HoleX0 - 2.2f, Layout.HoleX0 + 0.01f, () => L1() && !hole.Done, Story.PromptHole,
                dt => PourInto(hole.Accept, hole.PourTarget, dt), () => Above((Layout.HoleX0 + Layout.HoleX1) * 0.5f, 0.8f));
            AddHoldSpot("pan", sand, gate.PanX - 1.7f, gate.PanX + 0.9f, () => L1() && !gate.Done, Story.PromptPan,
                dt => PourInto(gate.Accept, gate.PourTarget, dt), () => (Vector3)gate.PourTarget + new Vector3(0f, 0.75f, 0f));

            // ---- level 2: the letter arrives, the walk back along the trail, the truth
            AddSpot("readIce", ice, Layout.IcePostX - 1.0f, Layout.IcePostX + 2.4f, () => L2() && l2Step == 0, Story.PromptReadIce,
                () => StartCoroutine(IceReadsLetter()), () => bird.transform.position + new Vector3(0f, 0.85f, 0f));
            // the keepsakes are laid out when level 2 starts (they depend on where level 1 ended); spots are added then
        }

        /// <summary>The two buttons and the pine cone that fell off him, lying on his trail.</summary>
        void PlaceKeepsakes()
        {
            if (keepsakes.Count > 0) return;
            float remainsX = trail.RemainsObject ? trail.RemainsObject.position.x : Layout.SandEndX;
            var root = new GameObject("Keepsakes").transform;
            root.SetParent(transform, false);
            // He still had them on where chapter 1 ends, so they lie further on, on the long stretch towards the ice
            // post: one button first, then the other, the pine cone last. Walking left, the ice person finds them in
            // reverse order, the pine cone first.
            float from = remainsX + 1.5f, to = Layout.IcePostX - 4f;
            Lay(root, "button", Mathf.Lerp(from, to, 0.18f), Paint.ButtonOnSnow(0), false);
            Lay(root, "button", Mathf.Lerp(from, to, 0.48f), Paint.ButtonOnSnow(1), true);
            Lay(root, "pinecone", Mathf.Lerp(from, to, 0.8f), Paint.PineConeOnSnow(), false);
        }

        void Lay(Transform root, string name, float x, Sprite sprite, bool flip)
        {
            var k = new Keepsake { name = name, x = x };
            var go = new GameObject("Keepsake " + name);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(x, track.GroundAt(x) - 0.02f, 0f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan(track.SlopeAt(x)) * Mathf.Rad2Deg);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.flipX = flip;
            sr.sortingOrder = Z.Pile + 1;
            var g = new GameObject("Glint");
            g.transform.SetParent(go.transform, false);
            g.transform.localPosition = new Vector3(0.12f, 0.3f, 0f);
            k.glint = g.AddComponent<SpriteRenderer>();
            k.glint.sprite = Paint.Glint();
            k.glint.sortingOrder = Z.Grain;
            k.t = go.transform;
            keepsakes.Add(k);
            var kk = k;
            AddSpot("pick " + name, ice, x - 1.0f, x + 1.0f, () => State == Phase.L2Walk && l2Step >= 1 && !kk.picked, Story.PromptPickUp,
                () => StartCoroutine(PickUp(kk)), () => kk.t.position + new Vector3(0f, 0.75f, 0f));
        }

        void UpdateKeepsakes()
        {
            foreach (var k in keepsakes)
            {
                if (k.picked || k.glint == null) continue;
                float p = Mathf.Repeat(Time.time * 0.7f + k.x * 0.37f, 1f);
                float a = Mathf.Clamp01(1f - Mathf.Abs(p - 0.15f) / 0.15f);
                k.glint.color = new Color(1f, 1f, 1f, a);
                float s = 0.6f + 0.6f * a;
                k.glint.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        // ================================================================== input

        static Keyboard K => Keyboard.current;

        float Axis()
        {
            if (autoAxis.HasValue) return autoAxis.Value;
            var k = K;
            if (k == null) return 0f;
            float a = 0f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) a += 1f;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) a -= 1f;
            return a;
        }

        bool Pressed()
        {
            if (Time.unscaledTime < inputBlockUntil)
            {
                autoPress = false;
                return false;
            }
            if (autoPress)
            {
                autoPress = false;
                return true;
            }
            var k = K;
            return k != null && (k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame);
        }

        bool Held() => autoHold || (K != null && K.eKey.isPressed);

        void BlockInput(float seconds = 0.25f) => inputBlockUntil = Time.unscaledTime + seconds;

        // ================================================================== frame

        void Update()
        {
            var k = K;
            if (k != null)
            {
                if (k.rKey.wasPressedThisFrame && !ui.Typing) Restart();
                if (k.f5Key.wasPressedThisFrame && State < Phase.L2Intro && State != Phase.Boot) SkipToLevel2();
                if (k.f1Key.wasPressedThisFrame) showNumbers = !showNumbers;
                if (k.f9Key.wasPressedThisFrame) StartAutoplay(3f);
            }

            float dt = Time.deltaTime;
            if (active != null)
            {
                if (control && !ui.Busy && !pouring)
                {
                    active.Tick(Axis(), dt);
                    if (active == sand) body.OnMoved(active.LastMoved);
                }
                else active.Idle(dt);
            }

            UpdateSpots(dt);
            UpdateMarks();
            UpdateNight();
            UpdateBarks();
            UpdateBlockedHint();
            UpdateLevel1Feedback();
            UpdateKeepsakes();

            if (waves) waves.localPosition = new Vector3(-7.5f + Mathf.Sin(Time.time * 0.6f) * 0.2f, Layout.SeaSurface - 0.45f + Mathf.Sin(Time.time * 1.1f) * 0.03f, 0f);

            if (showNumbers)
                ui.DebugLine($"{State}  step {l1Step}/{l2Step}  x {(active ? active.x : 0f):0.0}  sand {body.sand:0.0}  floor {body.floor():0.0}  " +
                             $"hole {hole.filled:0.0}/{hole.need}  pan {gate.loaded:0.0}/{gate.need}  piles {trail.piles.Count}");
            else ui.DebugLine("");
        }

        void UpdateSpots(float dt)
        {
            current = null;
            pouring = false;
            if (control && !ui.Busy && active != null)
            {
                foreach (var s in spots)
                {
                    if (s.who == active && s.active() && s.Contains(active.x))
                    {
                        current = s;
                        break;
                    }
                }
            }
            ui.Prompt(current?.prompt());
            if (current == null) return;
            if (current.hold)
            {
                if (Held())
                {
                    pouring = true;
                    current.holdTick(dt);
                }
            }
            else if (Pressed())
            {
                ui.Prompt(null);
                current.press();
            }
        }

        /// <summary>"!" over everything the active character can use, turning into "E" once he is close enough.</summary>
        void UpdateMarks()
        {
            ui.BeginMarks();
            if (control && !ui.Busy && active != null)
            {
                foreach (var s in spots)
                {
                    if (s.who != active || s.mark == null || !s.active()) continue;
                    var p = s.mark();
                    if (Mathf.Abs(p.x - active.x) > 16f) continue;
                    ui.Mark(p, s.Contains(active.x));
                }
            }
            ui.EndMarks();
        }

        /// <summary>Dusk falls from the pan to the end of his walk; chapter 2 starts back in daylight.</summary>
        void UpdateNight()
        {
            if (night == null) return;
            bool l1 = State >= Phase.L1Intro && State <= Phase.L1End && sand.gameObject.activeSelf;
            night.amount = l1 ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(gate.PanX - 4f, Layout.SandEndX, sand.x)) : 0f;
        }

        void UpdateBarks()
        {
            if (active == null || !control) return;
            foreach (var b in barks)
            {
                if (b.done || b.who != active || !b.active()) continue;
                float x = active.x;
                if (x >= b.x0() && x <= b.x1())
                {
                    b.done = true;
                    b.fire();
                }
            }
        }

        void UpdateBlockedHint()
        {
            if (active == null || active.BlockedBy == null) return;
            string hint = active.BlockedBy.name switch
            {
                "beach" => Story.HintNotYet,
                "hole" => Story.HintHole,
                "gate" => Story.HintGate,
                "letter" => Story.HintBirdCame,
                _ => null,
            };
            if (hint != null && hint != ui.CurrentHint)
            {
                ui.Hint(hint);
            }
        }

        void UpdateLevel1Feedback()
        {
            if (State > Phase.L1End || State == Phase.Boot) return;
            ui.Meter($"Sand  {Mathf.CeilToInt(body.sand - 0.001f)}%");
            follow.targetSize = Mathf.Lerp(tuning.camSizeSmall, tuning.camSize, Mathf.InverseLerp(tuning.endSand, 100f, body.sand));

            heldLetter.enabled = l1Step == 2;
            if (heldLetter.enabled) heldLetter.transform.localPosition = new Vector3(sand.facingRight ? 0.62f : -0.62f, 0.62f, 0f);

            if (hole.Done && !holeDoneSeen)
            {
                holeDoneSeen = true;
                ui.Hint(null);
            }
            if (gate.Done && !gateDoneSeen)
            {
                gateDoneSeen = true;
                ui.Hint(null);
            }
        }

        void OnChunkLost()
        {
            if (snowHintShown) return;
            snowHintShown = true;
            ui.Hint(Story.HintSnow);
        }

        /// <summary>One frame of pouring sand from the body into a puzzle.</summary>
        void PourInto(System.Func<float, float> accept, Vector2 target, float dt)
        {
            float taken = body.Pour(tuning.pourRate * dt);
            float used = accept(taken);
            if (used < taken) body.sand += taken - used;
            if (used <= 0f) return;
            sand.facingRight = target.x >= sand.x;
            grains.Stream(sand.BodyPoint(0.5f, 0.75f), target, dt);
        }

        // ================================================================== level 1

        IEnumerator Level1()
        {
            State = Phase.L1Intro;
            SetActiveWalker(sand);
            sand.Teleport(Layout.SandStartX, true);
            follow.Snap();
            ui.Chapter(Story.ChapterSand);
            yield return new WaitForSeconds(0.3f);
            yield return ui.Fade(0f, 1.6f);
            ui.Hint(Story.HintMove);
            State = Phase.L1Walk;
            control = true;
            yield return new WaitUntil(() => gate.Done && sand.x >= Layout.SandEndX);
            yield return EndLevel1();
        }

        IEnumerator ReadIceLetter()
        {
            yield return ui.Letter(Story.IceLetter);
            l1Step = 1;
            BlockInput();
        }

        IEnumerator WriteReply()
        {
            // the player types the reply out sentence by sentence
            yield return ui.WriteLetter(Story.SandLetter);
            l1Step = 2;
            ui.Hint(Story.HintGiveBird);
            BlockInput();
        }

        IEnumerator SendBird()
        {
            control = false;
            ui.Hint(null);
            l1Step = 3;
            bird.SetLetter(true);
            sand.facingRight = bird.transform.position.x >= sand.x;
            yield return new WaitForSeconds(0.4f);
            ui.Bubble(bird.transform, new Vector3(0f, 0.85f, 0f), Story.FriendGoodbye, 3.2f);
            yield return new WaitForSeconds(3.2f);
            var p = bird.transform.position;
            yield return bird.FlyTo(p + new Vector3(4f, 2.6f, 0f), 1.3f, 0.8f, false);
            yield return bird.FlyTo(p + new Vector3(24f, 9f, 0f), 2.6f, 1.5f, false);
            bird.gameObject.SetActive(false);
            ui.Hint(Story.HintDepart);
            control = true;
            BlockInput();
        }

        IEnumerator EndLevel1()
        {
            State = Phase.L1End;
            control = false;
            ui.Prompt(null);
            ui.Hint(null);
            sand.facingRight = true;
            // whatever is left above endSand falls off in the last few steps
            float puff = 0f;
            while (body.sand > tuning.endSand + 0.01f)
            {
                body.DrainTo(tuning.endSand, 5f, Time.deltaTime);
                puff += Time.deltaTime;
                if (puff > 0.25f)
                {
                    puff = 0f;
                    grains.Puff(sand.transform.position + new Vector3(-0.1f, 0.1f, 0f), 4, 0.7f);
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.8f);
            Say(sand, Story.SandLast, 3.4f);
            yield return new WaitForSeconds(3.4f);
            yield return ui.Fade(1f, 3f);
            UnityEngine.Debug.Log($"[SandIce] Level 1 done: sand {body.sand:0.0}%, chunks {body.ChunksLost}, piles {trail.piles.Count}, " +
                                  $"streaks {trail.StreakCount}, hole {hole.filled:0.0}, pan {gate.loaded:0.0}, end x {sand.x:0.00}");
            trail.DropRemains(sand.x, sand.facingRight, body.Size * 0.85f);
            sand.gameObject.SetActive(false);
            ui.Meter(null);
            yield return Level2();
        }

        // ================================================================== level 2

        IEnumerator Level2()
        {
            State = Phase.L2Intro;
            control = false;
            l2Step = 0;
            ui.Chapter(Story.ChapterIce);
            follow.targetSize = tuning.camSize;
            yield return ui.Card(Story.ChapterIce, 1.6f);

            if (night) night.ResetToDay();
            ice.gameObject.SetActive(true);
            SetActiveWalker(ice);
            ice.Teleport(Layout.IceStartX, false);
            follow.Snap();

            var perchTop = new Vector3(Layout.IcePostX, track.GroundAt(Layout.IcePostX) + 1.3f, 0f);
            bird.gameObject.SetActive(true);
            bird.SetLetter(true);
            bird.transform.position = perchTop + new Vector3(-11f, 5f, 0f);
            yield return ui.Fade(0f, 1.6f);
            PlaceKeepsakes();
            ui.Meter(Story.FoundCount(0, keepsakes.Count));
            yield return bird.FlyTo(perchTop, 3f, 1.2f, true);
            bird.Face(true);
            ui.Hint(Story.HintBirdCame);
            State = Phase.L2Walk;
            control = true;
            yield return new WaitUntil(() => State == Phase.Done);
        }

        IEnumerator IceReadsLetter()
        {
            control = false;
            ui.Hint(null);
            bird.SetLetter(false);
            ice.facingRight = false;
            yield return ui.Letter(Story.SandLetter);
            // straight on: the bird flies off and he sets out to the left
            l2Step = 1;
            ui.Hint(Story.HintSearch);
            control = true;
            BlockInput();
            var p = bird.transform.position;
            yield return bird.FlyTo(p + new Vector3(-3f, 2.4f, 0f), 1.1f, 0.6f, false);
            yield return bird.FlyTo(p + new Vector3(-20f, 9f, 0f), 2.4f, 1.4f, false);
            bird.gameObject.SetActive(false);
        }

        IEnumerator PickUp(Keepsake k)
        {
            control = false;
            ui.Hint(null);
            k.picked = true;
            ice.facingRight = k.x > ice.x;
            if (k.glint) k.glint.enabled = false;
            // it hops up into his arm and is gone
            var from = k.t.position;
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                float u = t / 0.45f;
                var to = ice.BodyPoint(0.45f, 0.62f);
                k.t.position = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.6f;
                float s = Mathf.Lerp(1f, 0.55f, u);
                k.t.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            k.t.gameObject.SetActive(false);
            ui.Meter(Story.FoundCount(Found, keepsakes.Count));
            ice.squashKick = 0.6f;
            yield return new WaitForSeconds(0.35f);
            BlockInput();
            if (Found >= keepsakes.Count) yield return Ending();
            else control = true;
        }

        IEnumerator Ending()
        {
            l2Step = 2;
            State = Phase.L2End;
            control = false;
            ui.Prompt(null);
            ui.Hint(null);
            yield return new WaitForSeconds(1.2f);
            yield return ui.Fade(1f, 1.6f);
            ui.Chapter(null);
            ui.Meter(null);
            // a scrapbook page of their letters, the bottles they sent each other and their self-portraits
            yield return ui.Collage();
            yield return ui.Fade(1f, 1.6f);
            yield return ui.CardStay(Story.End + "\n\n<size=30>" + Story.Restart + "</size>");
            State = Phase.Done;
        }

        // ================================================================== debug

        void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().path);
        }

        /// <summary>F5: lay down everything level 1 would have left behind, then start level 2.</summary>
        public void SkipToLevel2()
        {
            StopAllCoroutines();
            control = false;
            pouring = false;
            ui.HideBubble();
            ui.Prompt(null);
            ui.Hint(null);
            SimulateLevel1();
            StartCoroutine(SkipRoutine());
        }

        IEnumerator SkipRoutine()
        {
            yield return ui.Fade(1f, 0.3f);
            sand.gameObject.SetActive(false);
            ui.Meter(null);
            yield return Level2();
        }

        void SimulateLevel1()
        {
            l1Step = 3;
            bird.gameObject.SetActive(false);
            if (!hole.Done) hole.SetFilledInstant();
            if (!gate.Done) gate.SetLoadedInstant();
            float from = Mathf.Max(track.snowStartX, sand.x);
            for (float x = from + tuning.chunkDistance; x < Layout.SandEndX; x += tuning.chunkDistance)
                if (!(x > hole.x0 - 0.3f && x < hole.x1 + 0.3f)) trail.DropStain(x - 0.25f, tuning.chunkSand, tuning.chunkSand, false);
            for (float x = from; x < Layout.SandEndX; x += tuning.streakSpacing)
                if (!hole.Contains(x)) trail.Streak(x);
            body.sand = tuning.endSand;
            if (trail.RemainsObject == null) trail.DropRemains(Mathf.Max(Layout.SandEndX, sand.x), true, Mathf.Sqrt(tuning.endSand / 100f) * 0.85f);
        }

        /// <summary>Plays both levels by itself (F9, or call from a test). timeScale speeds it up.</summary>
        public void StartAutoplay(float timeScale = 1f)
        {
            Time.timeScale = timeScale;
            autopilot = true;
            StartCoroutine(Autopilot());
        }

        IEnumerator Autopilot()
        {
            while (State != Phase.Done)
            {
                autoAxis = 0f;
                autoHold = false;
                if (ui.Typing)
                {
                    yield return null;
                    continue;
                }
                if (ui.Busy)
                {
                    autoPress = true;
                    yield return new WaitForSeconds(0.5f);
                    continue;
                }
                if (!control || active == null)
                {
                    yield return null;
                    continue;
                }
                if (current != null)
                {
                    if (current.hold) autoHold = true;
                    else
                    {
                        autoPress = true;
                        yield return new WaitForSeconds(0.4f);
                        continue;
                    }
                    yield return null;
                    continue;
                }
                float goal = AutoGoal();
                float dx = goal - active.x;
                autoAxis = Mathf.Abs(dx) > 0.15f ? Mathf.Sign(dx) : 0f;
                yield return null;
            }
            autoAxis = null;
            autoHold = false;
            autopilot = false;
            Time.timeScale = 1f;
        }

        float AutoGoal()
        {
            if (State == Phase.L1Walk)
            {
                if (l1Step < 2) return Layout.TableX;
                if (l1Step == 2) return Layout.PerchX;
                if (!hole.Done) return Layout.HoleX0;
                if (!gate.Done) return gate.PanX - 0.6f;
                return Layout.SandEndX + 1f;
            }
            if (State == Phase.L2Walk)
            {
                if (l2Step == 0) return Layout.IcePostX + 0.5f;
                foreach (var k in keepsakes)
                    if (!k.picked) return k.x;
            }
            return active.x;
        }

        /// <summary>A one-line summary for tests.</summary>
        public string Report() =>
            $"state={State} l1={l1Step} l2={l2Step} control={control} activeX={(active ? active.x : -1f):0.00} sand={body.sand:0.00} " +
            $"hole={hole.filled:0.0}/{hole.need} holeDone={hole.Done} pan={gate.loaded:0.0}/{gate.need} gateDone={gate.Done} " +
            $"piles={trail.piles.Count} streaks={trail.StreakCount} remains={(trail.RemainsObject ? trail.RemainsObject.position.x : -1f):0.00} " +
            $"busy={ui.Busy} fade={ui.FadeAlpha:0.00}";
    }
}
