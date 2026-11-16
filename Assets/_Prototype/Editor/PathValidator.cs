using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Prototype.EditorTools
{
    /// <summary>
    /// Prototype/Validate Paths: bakes the NavMesh for each era/helper combination and checks that
    /// level 1 can be finished, level 2 can be finished with no helpers (fallback routes),
    /// and that each helper really is a shortcut.
    /// </summary>
    public static class PathValidator
    {
        // positions match MountainBuilder (2 m cube grid)
        static readonly Vector3 Village = new Vector3(18, 0, 29);
        static readonly Vector3 HutDoor = new Vector3(4.6f, 8, 2.0f);
        static readonly Vector3 WakeUp = new Vector3(4.8f, 8, 2.0f);
        static readonly Vector3 BirdDrop = new Vector3(9, 6, 2.6f);         // L3 strip past the chasm
        static readonly Vector3 L2StairsTop = new Vector3(13, 4, 5);        // L2 end of the L1-L2 stairs
        static readonly Vector3 L1North = new Vector3(17, 2, 3);            // L1 beyond the ravine
        static readonly Vector3 L1South = new Vector3(17, 2, 12.6f);        // L1 in front of the tree spot
        static readonly Vector3 Winch = new Vector3(7.0f, 6, 7.45f);        // L3 terrace, in front of the bridge winch

        [MenuItem("Prototype/Validate Paths")]
        public static bool Validate()
        {
            var root = EraPreviewMenu.Root();
            if (!root) return false;
            var surface = root.GetComponent<NavMeshSurface>();
            var sb = new StringBuilder("[PathValidator]\n");
            bool ok = true;

            // ---- level 1, puzzles at their start: only the riverside ledge is open
            Bake(root, surface, Era.Past, ProgressFlags.None, false, false);
            ok &= Check(sb, "L1(start) village -> fish", Village, new Vector3(19, 0, 10.6f), out _);
            ok &= Check(sb, "L1(start) village -> plate A", Village, new Vector3(9, 0, 19), out _);
            ok &= Check(sb, "L1(start) village -> plate B", Village, new Vector3(11, 0, 19), out _);
            ok &= Check(sb, "L1(start) village -> plate C", Village, new Vector3(13, 0, 19), out _);
            ok &= ExpectNoPath(sb, "L1(start) village -> L1 (steps not raised)", Village, L1South);

            // ---- level 1, steps raised but bridge still turned: the winch is reachable, the hut is not
            Bake(root, surface, Era.Past, ProgressFlags.None, true, false);
            ok &= Check(sb, "L1(steps) village -> winch", Village, Winch, out _);
            ok &= ExpectNoPath(sb, "L1(steps) village -> hut door (bridge turned)", Village, HutDoor);

            // ---- level 1, both puzzles solved
            Bake(root, surface, Era.Past, ProgressFlags.None);
            ok &= Check(sb, "L1 village -> hut door", Village, HutDoor, out _);
            ok &= Check(sb, "L1 village -> fish", Village, new Vector3(19, 0, 10.6f), out _);
            ok &= Check(sb, "L1 fish -> river edge", new Vector3(19, 0, 10.6f), new Vector3(17, 0, 21.0f), out _);
            ok &= Check(sb, "L1 village -> tree spot", Village, new Vector3(17, 2, 12.6f), out _);
            ok &= Check(sb, "L1 village -> vine spot", Village, new Vector3(12.2f, 4, 3.0f), out _);
            ok &= Check(sb, "L1 village -> trapped bird", Village, new Vector3(3, 6, 9.1f), out _);

            // ---- level 2 without helpers: fallback routes must work
            Bake(root, surface, Era.Future, ProgressFlags.None);
            ok &= Check(sb, "L2(none) hut -> village", WakeUp, Village, out float noneTotal);
            Check(sb, "L2(none) L3 strip -> L2 stairs", BirdDrop, L2StairsTop, out float noneVine);
            Check(sb, "L2(none) L1 north -> L1 south", L1North, L1South, out float noneLog);
            ok &= ExpectUnreachable(sb, "L2(none) hut -> L3 strip directly", WakeUp, BirdDrop, out float noneHutToT3);

            // ---- level 2 is still finishable if the bridge were left turned
            Bake(root, surface, Era.Future, ProgressFlags.None, true, false);
            ok &= Check(sb, "L2(none, bridge turned) hut -> village", WakeUp, Village, out _);

            // ---- level 2 with every helper
            Bake(root, surface, Era.Future, ProgressFlags.All);
            ok &= Check(sb, "L2(all) hut -> big bird", WakeUp, new Vector3(5, 8, 1.9f), out _);
            ok &= Check(sb, "L2(all) bird drop -> vine top", BirdDrop, new Vector3(9.0f, 6, 3), out _);
            Check(sb, "L2(all) L3 strip -> L2 stairs", BirdDrop, L2StairsTop, out float allVine);
            Check(sb, "L2(all) L1 north -> L1 south", L1North, L1South, out float allLog);
            ok &= Check(sb, "L2(all) L0 -> big fish", new Vector3(11, 0, 21), new Vector3(15, 0, 21.2f), out _);
            ok &= Check(sb, "L2(all) fish drop -> village", new Vector3(15, 0, 26.9f), Village, out _);

            sb.AppendLine($"Shortcut check  vine: {allVine:0.0} vs fallback {noneVine:0.0}   log: {allLog:0.0} vs fallback {noneLog:0.0}   (hut->village with no helpers {noneTotal:0.0})");
            if (!(allVine < noneVine * 0.6f)) { ok = false; sb.AppendLine("  FAIL vine is not a real shortcut"); }
            if (!(allLog < noneLog * 0.6f)) { ok = false; sb.AppendLine("  FAIL fallen tree is not a real shortcut"); }

            SetPuzzles(root, false, false); // the scene keeps level 1's start state
            EraObject.ShowAll(root);
            surface.RemoveData();
            sb.Insert(0, ok ? "ALL PASSED " : "SOME CHECKS FAILED ");
            if (ok) Debug.Log(sb.ToString()); else Debug.LogError(sb.ToString());
            return ok;
        }

        /// <summary>Puts the stone steps and the rotating bridge into their solved or start state.</summary>
        static void SetPuzzles(Transform root, bool stepsSolved, bool bridgeSolved)
        {
            foreach (var m in root.GetComponentsInChildren<PuzzleMechanism>(true))
            {
                bool solved = m is RotatingBridge ? bridgeSolved : stepsSolved;
                m.SetStateInstant(solved ? m.solvedState : m.initialState);
            }
        }

        static void Bake(Transform root, NavMeshSurface surface, Era era, ProgressFlags flags, bool stepsSolved = true, bool bridgeSolved = true)
        {
            SetPuzzles(root, stepsSolved, bridgeSolved);
            EraObject.ApplyAll(root, era, flags);
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            foreach (var link in root.GetComponentsInChildren<NavMeshLink>()) link.UpdateLink();
        }

        static bool TryPath(Vector3 a, Vector3 b, out NavMeshPathStatus status, out float length, out string error)
        {
            status = NavMeshPathStatus.PathInvalid;
            length = float.PositiveInfinity;
            error = null;
            if (!NavMesh.SamplePosition(a, out var ha, 1.5f, NavMesh.AllAreas)) { error = $"start {a} not on NavMesh"; return false; }
            if (!NavMesh.SamplePosition(b, out var hb, 1.5f, NavMesh.AllAreas)) { error = $"end {b} not on NavMesh"; return false; }
            var path = new NavMeshPath();
            NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
            status = path.status;
            if (path.corners.Length < 2) return status == NavMeshPathStatus.PathComplete;
            length = 0f;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return status == NavMeshPathStatus.PathComplete;
        }

        static bool Check(StringBuilder sb, string label, Vector3 a, Vector3 b, out float length)
        {
            bool ok = TryPath(a, b, out var status, out length, out var err);
            sb.AppendLine($"  {(ok ? "ok  " : "FAIL")} {label}: {(err ?? status.ToString())} len={length:0.0}");
            return ok;
        }

        static bool ExpectNoPath(StringBuilder sb, string label, Vector3 a, Vector3 b)
        {
            bool reachable = TryPath(a, b, out var status, out float length, out var err);
            bool ok = !reachable && err == null; // both ends must be on the NavMesh, just not connected
            sb.AppendLine($"  {(ok ? "ok  " : "FAIL")} {label}: {(err ?? status.ToString())} len={length:0.0} (must be blocked)");
            return ok;
        }

        static bool ExpectUnreachable(StringBuilder sb, string label, Vector3 a, Vector3 b, out float length)
        {
            bool reachable = TryPath(a, b, out var status, out length, out var err);
            // reachable is fine too as long as it is via the long fallback; we only flag a short direct hop
            bool ok = !reachable || length > 18f;
            sb.AppendLine($"  {(ok ? "ok  " : "FAIL")} {label}: {(err ?? status.ToString())} len={length:0.0} (must not be a short hop)");
            return ok;
        }
    }
}
