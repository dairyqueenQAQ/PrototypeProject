using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using B = Prototype.EditorTools.MountainBuilder;

namespace Prototype.EditorTools
{
    /// <summary>
    /// Prototype/Validate Paths: bakes the NavMesh for each era / bridge state and checks the intended routes:
    /// level 1 dock -> stones -> valve -> bridge -> G -> (log) -> H -> stump -> clock, with the gates closed where they should be;
    /// level 2 top -> (bird) -> H -> vine -> golden spot.
    /// The log is a scripted climb, not a NavMesh link, so tier 3 is checked from the log's top.
    /// </summary>
    public static class PathValidator
    {
        [MenuItem("Prototype/Validate Paths")]
        public static bool Validate()
        {
            var root = EraPreviewMenu.Root();
            if (!root) return false;
            var surface = root.GetComponent<NavMeshSurface>();
            var sb = new StringBuilder("[PathValidator]\n");
            bool ok = true;

            // ---- level 1, bridge still raised
            Bake(root, surface, Era.Past, ProgressFlags.None, false);
            ok &= Check(sb, "L1(bridge up) dock -> fish", B.PastSpawn, B.FishPoint);
            ok &= Check(sb, "L1(bridge up) fish -> release edge", B.FishPoint, B.ReleasePoint);
            ok &= Check(sb, "L1(bridge up) dock -> fill water", B.PastSpawn, B.FillPoint);
            ok &= Check(sb, "L1(bridge up) dock -> bottle C (stones B)", B.PastSpawn, B.BottlePoint);
            ok &= Check(sb, "L1(bridge up) dock -> valve E", B.PastSpawn, B.ValvePoint);
            ok &= ExpectNoPath(sb, "L1(bridge up) dock -> tier 2", B.PastSpawn, B.L2BridgeEnd);
            ok &= ExpectNoPath(sb, "L1(bridge up) dock -> golden ledge (gap D)", B.PastSpawn, B.GoldenPoint);

            // ---- level 1, bridge lowered
            Bake(root, surface, Era.Past, ProgressFlags.None, true);
            ok &= Check(sb, "L1 dock -> tier 2 over the bridge", B.PastSpawn, B.L2BridgeEnd);
            ok &= Check(sb, "L1 dock -> dry vine G", B.PastSpawn, B.VinePoint);
            ok &= Check(sb, "L1 dock -> foot of the log", B.PastSpawn, B.LogBottom);
            ok &= ExpectNoPath(sb, "L1 tier 2 -> tier 3 without the log", B.LogBottom, B.LogTop);
            ok &= ExpectNoPath(sb, "L1 tier 2 -> golden ledge", B.LogBottom, B.GoldenPoint);
            ok &= Check(sb, "L1 log top -> foot of rock pile H", B.LogTop, B.RockBottom);
            ok &= Check(sb, "L1 rock pile H (link) -> stump foot", B.RockBottom, B.StumpBottom);
            ok &= Check(sb, "L1 log top -> stump foot", B.LogTop, B.StumpBottom);
            ok &= Check(sb, "L1 log top -> nest", B.LogTop, B.NestSide);
            ok &= Check(sb, "L1 stump foot -> clock (stump link)", B.StumpBottom, B.ClockPoint);

            // ---- level 2, vine grown
            Bake(root, surface, Era.Future, ProgressFlags.All, true);
            ok &= Check(sb, "L2 wake up -> big bird", B.FutureSpawn, B.BirdPoint);
            ok &= ExpectNoPath(sb, "L2 top -> tier 4 without the bird (stump not climbable)", B.FutureSpawn, B.BirdDrop);
            ok &= Check(sb, "L2 bird drop -> vine top", B.BirdDrop, B.VineTop);
            ok &= Check(sb, "L2 bird drop -> golden spot (vine)", B.BirdDrop, B.GoldenPoint);

            // ---- level 2, vine never watered: the golden spot stays out of reach
            Bake(root, surface, Era.Future, ProgressFlags.None, true);
            ok &= ExpectNoPath(sb, "L2(no vine) bird drop -> golden spot", B.BirdDrop, B.GoldenPoint);

            SetBridge(root, false); // the scene keeps level 1's start state
            EraObject.ShowAll(root);
            EraMaterialSwap.ApplyAll(root, Era.Past);
            surface.RemoveData();
            sb.Insert(0, ok ? "ALL PASSED " : "SOME CHECKS FAILED ");
            if (ok) Debug.Log(sb.ToString()); else Debug.LogError(sb.ToString());
            return ok;
        }

        static void SetBridge(Transform root, bool closed)
        {
            foreach (var m in root.GetComponentsInChildren<PuzzleMechanism>(true))
                m.SetStateInstant(closed ? m.solvedState : m.initialState);
        }

        static void Bake(Transform root, NavMeshSurface surface, Era era, ProgressFlags flags, bool bridgeClosed)
        {
            SetBridge(root, bridgeClosed);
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
            if (!NavMesh.SamplePosition(a, out var ha, 1.0f, NavMesh.AllAreas)) { error = $"start {a} not on NavMesh"; return false; }
            if (!NavMesh.SamplePosition(b, out var hb, 1.0f, NavMesh.AllAreas)) { error = $"end {b} not on NavMesh"; return false; }
            var path = new NavMeshPath();
            NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
            status = path.status;
            if (path.corners.Length < 2) return status == NavMeshPathStatus.PathComplete;
            length = 0f;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return status == NavMeshPathStatus.PathComplete;
        }

        static bool Check(StringBuilder sb, string label, Vector3 a, Vector3 b)
        {
            bool ok = TryPath(a, b, out var status, out var length, out var err);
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
    }
}
