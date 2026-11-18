using System.Collections;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Prototype
{
    /// <summary>
    /// Owns the run: applies the era to the pyramid, rebuilds the NavMesh, places the player,
    /// plays the time-skip (turning the clock on top) between level 1 and level 2,
    /// and the ending (the whale carries the player away) and restarts.
    /// </summary>
    public class LevelDirector : MonoBehaviour
    {
        public static LevelDirector Instance { get; private set; }

        public Transform mountainRoot;
        public NavMeshSurface surface;
        public PlayerController player;
        public IsoCameraFollow cameraFollow;
        public Transform pastSpawn;
        public Transform futureSpawn;

        [Header("Debug start (editor testing)")]
        public bool useDebugStart;
        public Era debugEra = Era.Future;
        public ProgressFlags debugFlags = ProgressFlags.All;

        HUD hud;
        bool busy;
        bool ended;
        string toast;
        float toastUntil;

        public Era CurrentEra => GameProgress.Era;
        public ProgressFlags Flags => GameProgress.Flags;

        void Awake()
        {
            Instance = this;
            hud = GetComponent<HUD>();
            if (!hud) hud = gameObject.AddComponent<HUD>();
        }

        void Start()
        {
            Era era = Era.Past;
            ProgressFlags flags = ProgressFlags.None;
            if (GameProgress.TryConsumePending(out var pe, out var pf)) { era = pe; flags = pf; }
            else if (useDebugStart) { era = debugEra; flags = debugFlags; }

            SetupWorld(era, flags);
            StartCoroutine(IntroTitle(era));
        }

        IEnumerator IntroTitle(Era era)
        {
            hud.SetFade(1f);
            player.Lock();
            yield return new WaitForSeconds(0.4f);
            yield return hud.FadeTo(0f, 1.0f);
            player.Unlock();
        }


        public void SetupWorld(Era era, ProgressFlags flags)
        {
            GameProgress.Era = era;
            GameProgress.Flags = flags;
            Inventory.Clear(); // every level (and every restart) starts with an empty item bar
            EraObject.ApplyAll(mountainRoot, era, flags);
            PuzzleMechanism.ApplyForEra(mountainRoot, era);
            EraMaterialSwap.ApplyAll(mountainRoot, era);
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            foreach (var link in mountainRoot.GetComponentsInChildren<NavMeshLink>()) link.UpdateLink();

            var spawn = era == Era.Past ? pastSpawn : futureSpawn;
            player.Teleport(spawn.position, spawn.rotation);
            if (cameraFollow) cameraFollow.Snap();
            RefreshCounter();
        }

        /// <summary>Updates the NavMesh in place after a puzzle mechanism moved (agents stay on it).</summary>
        public IEnumerator RefreshNavMesh()
        {
            Physics.SyncTransforms();
            var op = surface.UpdateNavMesh(surface.navMeshData);
            while (op != null && !op.isDone) yield return null;
        }

        public void AddFlag(ProgressFlags flag)
        {
            GameProgress.Flags |= flag;
            RefreshCounter();
        }

        /// <summary>A short message in the hint line (e.g. "the vine looks thirsty").</summary>
        public void Toast(string text, float seconds = 2.5f)
        {
            toast = text;
            toastUntil = Time.time + seconds;
        }

        void RefreshCounter()
        {
            var f = GameProgress.Flags;
            if (GameProgress.Era == Era.Past)
            {
                int fish = GameProgress.Has(f, ProgressFlags.FishRescued) ? 1 : 0;
                int vine = GameProgress.Has(f, ProgressFlags.VinePlanted) ? 1 : 0;
                hud.SetCounter($"放生小鱼 {fish}/1   ·   浇灌藤蔓 {vine}/1");
            }
            else hud.SetCounter("很多年以后   ·   去那片金色的光芒处");
        }

        void Update()
        {
            if (!player) return;

            if (!busy && !ended)
            {
                string hint = "";
                if (Time.time < toastUntil) hint = toast;
                else if (player.Hovered) hint = "点击：" + player.Hovered.GetPrompt(player);
                else if (player.Carried) hint = player.Carried.CarryHint;
                hud.SetHint(hint);
            }

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame) Restart(GameProgress.Era);
            if (kb.nKey.wasPressedThisFrame) Restart(Era.Past);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (kb.f1Key.wasPressedThisFrame) DebugJump(Era.Future, ProgressFlags.All);
            if (kb.f2Key.wasPressedThisFrame) DebugJump(Era.Future, ProgressFlags.None);
#endif
        }

        /// <summary>The RESTART button: back to the very beginning of level 1.</summary>
        public void RestartFromBeginning() => Restart(Era.Past);

        void Restart(Era era)
        {
            if (era == Era.Past) GameProgress.PuzzleStates.Clear(); // level 2 restarts keep level 1's puzzle states
            GameProgress.RequestStart(era, era == Era.Past ? ProgressFlags.None : GameProgress.Flags);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void DebugJump(Era era, ProgressFlags flags)
        {
            GameProgress.PuzzleStates.Clear(); // debug jumps start level 2 with every puzzle solved
            GameProgress.RequestStart(era, flags);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>The clock on top was turned: time goes by, level 2 begins.</summary>
        public void OnClockTurned()
        {
            if (busy || ended || GameProgress.Era != Era.Past) return;
            StartCoroutine(TimeSkip());
        }

        /// <summary>The whale has carried the player away: the game ends.</summary>
        public void OnFinale()
        {
            if (ended) return;
            StartCoroutine(Ending());
        }

        public void OnGoalReached(GoalZone.Kind kind)
        {
            if (busy || ended) return;
            if (GameProgress.Era == Era.Past) StartCoroutine(TimeSkip());
            else StartCoroutine(Ending());
        }

        IEnumerator TimeSkip()
        {
            busy = true;
            player.Lock();
            hud.SetHint("");
            yield return hud.FadeTo(1f, 1.4f);
            yield return new WaitForSeconds(1.0f);

            PuzzleMechanism.Snapshot(mountainRoot); // level 2 keeps the puzzles as level 1 left them
            SetupWorld(Era.Future, GameProgress.Flags);
            player.Lock(); // SetupWorld's Teleport cleared locks; keep the player still during the fade-in.

            yield return new WaitForSeconds(0.6f);
            yield return hud.FadeTo(0f, 1.4f);
            player.Unlock();
            busy = false;
        }

        IEnumerator Ending()
        {
            // no closing screen: the whale swims away with the player; RESTART (top-right) or N starts over
            ended = true;
            player.Lock();
            hud.SetHint("");
            yield break;
        }
    }
}

