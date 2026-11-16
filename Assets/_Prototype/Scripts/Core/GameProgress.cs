using System;
using UnityEngine;

namespace Prototype
{
    public enum Era { Past, Future }

    public enum EraMask { Both, PastOnly, FutureOnly }

    [Flags]
    public enum ProgressFlags
    {
        None = 0,
        BirdRescued = 1 << 0,
        FishRescued = 1 << 1,
        VinePlanted = 1 << 2,
        TreePlanted = 1 << 3,
        All = BirdRescued | FishRescued | VinePlanted | TreePlanted,
    }

    /// <summary>Run-wide state. Static so it survives the scene reload used by "restart level".</summary>
    public static class GameProgress
    {
        public static Era Era = Era.Past;
        public static ProgressFlags Flags = ProgressFlags.None;

        /// <summary>Puzzle mechanism states (by id) as level 1 left them; level 2 and its restarts start from these.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, int> PuzzleStates =
            new System.Collections.Generic.Dictionary<string, int>();

        static bool hasPending;
        static Era pendingEra;
        static ProgressFlags pendingFlags;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Era = Era.Past;
            Flags = ProgressFlags.None;
            PuzzleStates.Clear();
            hasPending = false;
        }

        public static void RequestStart(Era era, ProgressFlags flags)
        {
            hasPending = true;
            pendingEra = era;
            pendingFlags = flags;
        }

        public static bool TryConsumePending(out Era era, out ProgressFlags flags)
        {
            era = pendingEra;
            flags = pendingFlags;
            if (!hasPending) return false;
            hasPending = false;
            return true;
        }

        public static int AnimalsRescued(ProgressFlags f) =>
            (Has(f, ProgressFlags.BirdRescued) ? 1 : 0) + (Has(f, ProgressFlags.FishRescued) ? 1 : 0);

        public static int PlantsPlanted(ProgressFlags f) =>
            (Has(f, ProgressFlags.VinePlanted) ? 1 : 0) + (Has(f, ProgressFlags.TreePlanted) ? 1 : 0);

        public static bool Has(ProgressFlags f, ProgressFlags flag) => (f & flag) == flag;
    }
}
