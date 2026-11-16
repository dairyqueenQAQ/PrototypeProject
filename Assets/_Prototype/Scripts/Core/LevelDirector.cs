using System.Collections;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Prototype
{
    /// <summary>
    /// Owns the run: applies the era to the mountain, rebuilds the NavMesh, places the player,
    /// plays the time-skip between level 1 and level 2, and handles the ending and restarts.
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
            hud.SetCenter(era == Era.Past ? "第一关\n回到山顶的小屋" : "第二关\n很多年以后，回到山下", 1f);
            yield return new WaitForSeconds(0.6f);
            yield return hud.FadeTo(0f, 1.0f);
            yield return new WaitForSeconds(0.8f);
            yield return hud.FadeCenter(0f, 0.8f);
            player.Unlock();
        }

        public void SetupWorld(Era era, ProgressFlags flags)
        {
            GameProgress.Era = era;
            GameProgress.Flags = flags;
            EraObject.ApplyAll(mountainRoot, era, flags);
            PuzzleMechanism.ApplyForEra(mountainRoot, era);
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

        void RefreshCounter()
        {
            var f = GameProgress.Flags;
            if (GameProgress.Era == Era.Past)
                hud.SetCounter($"小动物 {GameProgress.AnimalsRescued(f)}/2   ·   植物 {GameProgress.PlantsPlanted(f)}/2");
            else
                hud.SetCounter("很多年以后   ·   回到山下的村子");
        }

        void Update()
        {
            if (!player) return;

            if (!busy && !ended)
            {
                string hint = "";
                if (player.Hovered) hint = "点击：" + player.Hovered.GetPrompt(player);
                else if (player.Carried) hint = "抱着小鱼：点击河边，把它放回河里";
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

        public void OnGoalReached(GoalZone.Kind kind)
        {
            if (busy || ended) return;
            if (kind == GoalZone.Kind.Hut && GameProgress.Era == Era.Past) StartCoroutine(TimeSkip());
            else if (kind == GoalZone.Kind.Village && GameProgress.Era == Era.Future) StartCoroutine(Ending());
        }

        IEnumerator TimeSkip()
        {
            busy = true;
            player.Lock();
            hud.SetHint("");
            yield return hud.FadeTo(1f, 1.4f);
            yield return hud.ShowCenter("推门进屋，躺下休息……", 0.8f, 1.2f, 0.8f);
            yield return hud.ShowCenter("很多很多年过去了……", 1.0f, 1.8f, 0.8f);

            PuzzleMechanism.Snapshot(mountainRoot); // level 2 keeps the puzzles as level 1 left them
            SetupWorld(Era.Future, GameProgress.Flags);
            player.Lock(); // SetupWorld's Teleport cleared locks; keep the player still during the fade-in.

            hud.SetCenter("醒来时，山路已经变了样\n\n第二关 · 回到山下", 0f);
            yield return hud.FadeCenter(1f, 0.8f);
            yield return new WaitForSeconds(1.6f);
            yield return hud.FadeTo(0f, 1.4f);
            yield return hud.FadeCenter(0f, 0.8f);
            player.Unlock();
            busy = false;
        }

        IEnumerator Ending()
        {
            ended = true;
            player.Lock();
            hud.SetHint("");
            var f = GameProgress.Flags;
            yield return hud.FadeTo(0.75f, 1.2f);
            hud.SetCenter(
                "回到了山下的村子\n\n" +
                $"第一关救助了 {GameProgress.AnimalsRescued(f)}/2 只小动物，种下了 {GameProgress.PlantsPlanted(f)}/2 株植物\n\n" +
                "R 重玩第二关   ·   N 从头开始", 0f);
            yield return hud.FadeCenter(1f, 1f);
        }
    }
}
