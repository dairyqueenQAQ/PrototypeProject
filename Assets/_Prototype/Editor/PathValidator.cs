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
        static readonly Vector3 Village = new Vector3(38, 0, 32);
        static readonly Vector3 HutDoor = new Vector3(6.4f, 8, 2.5f);
        static readonly Vector3 WakeUp = new Vector3(7.2f, 8, 2.5f);

        [MenuItem("Prototype/Validate Paths")]
        public static bool Validate()
        {
            var root = EraPreviewMenu.Root();
            if (!root) return false;
            var surface = root.GetComponent<NavMeshSurface>();
            var sb = new StringBuilder("[PathValidator]\n");
            bool ok = true;

            // ---- level 1
            Bake(root, surface, Era.Past, ProgressFlags.None);
            ok &= Check(sb, "L1 village -> hut door", Village, HutDoor, out _);
            ok &= Check(sb, "L1 village -> fish", Village, new Vector3(39, 0, 11.6f), out _);
            ok &= Check(sb, "L1 fish -> river edge", new Vector3(39, 0, 11.6f), new Vector3(38, 0, 20.2f), out _);
            ok &= Check(sb, "L1 village -> tree spot", Village, new Vector3(29.2f, 2, 12.3f), out _);
            ok &= Check(sb, "L1 village -> vine spot", Village, new Vector3(18.0f, 4, 10.5f), out _);
            ok &= Check(sb, "L1 village -> trapped bird", Village, new Vector3(15, 6, 4.8f), out _);

            // ---- level 2 without helpers: fallback routes must work
            Bake(root, surface, Era.Future, ProgressFlags.None);
            ok &= Check(sb, "L2(none) hut -> village", WakeUp, Village, out float noneTotal);
            Check(sb, "L2(none) T3 east -> T2 east", new Vector3(15.5f, 6, 7), new Vector3(21, 4, 3), out float noneVine);
            Check(sb, "L2(none) T1 back -> T1 front", new Vector3(27.5f, 2, 3), new Vector3(29.2f, 2, 12.4f), out float noneLog);
            ok &= ExpectUnreachable(sb, "L2(none) hut -> T3 east directly", WakeUp, new Vector3(15.5f, 6, 7), out float noneHutToT3);

            // ---- level 2 with every helper
            Bake(root, surface, Era.Future, ProgressFlags.All);
            ok &= Check(sb, "L2(all) hut -> big bird", WakeUp, new Vector3(6.6f, 8, 4.6f), out _);
            ok &= Check(sb, "L2(all) bird drop -> vine top", new Vector3(15.5f, 6, 7), new Vector3(16.5f, 6, 7.9f), out _);
            Check(sb, "L2(all) T3 east -> T2 east", new Vector3(15.5f, 6, 7), new Vector3(21, 4, 3), out float allVine);
            Check(sb, "L2(all) T1 back -> T1 front", new Vector3(27.5f, 2, 3), new Vector3(29.2f, 2, 12.4f), out float allLog);
            ok &= Check(sb, "L2(all) T0 -> big fish", new Vector3(27.5f, 0, 18.5f), new Vector3(31, 0, 20.3f), out _);
            ok &= Check(sb, "L2(all) fish drop -> village", new Vector3(31, 0, 28.3f), Village, out _);

            sb.AppendLine($"Shortcut check  vine: {allVine:0.0} vs fallback {noneVine:0.0}   log: {allLog:0.0} vs fallback {noneLog:0.0}   (hut->village with no helpers {noneTotal:0.0})");
            if (!(allVine < noneVine * 0.6f)) { ok = false; sb.AppendLine("  FAIL vine is not a real shortcut"); }
            if (!(allLog < noneLog * 0.6f)) { ok = false; sb.AppendLine("  FAIL fallen tree is not a real shortcut"); }

            EraObject.ShowAll(root);
            surface.RemoveData();
            sb.Insert(0, ok ? "ALL PASSED " : "SOME CHECKS FAILED ");
            if (ok) Debug.Log(sb.ToString()); else Debug.LogError(sb.ToString());
            return ok;
        }

        static void Bake(Transform root, NavMeshSurface surface, Era era, ProgressFlags flags)
        {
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
