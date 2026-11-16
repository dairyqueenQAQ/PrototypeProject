using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// A moving part of a puzzle (a stone step, the rotating bridge) whose state is a small integer.
    /// Level 1 starts every mechanism at <see cref="initialState"/>. Level 2 keeps whatever state level 1 left it in
    /// (saved in <see cref="GameProgress.PuzzleStates"/> at the time skip), or <see cref="solvedState"/> when level 2
    /// is started directly for testing.
    /// </summary>
    public abstract class PuzzleMechanism : MonoBehaviour
    {
        public string id;
        public int initialState;
        public int solvedState;

        [SerializeField, HideInInspector] int state;

        public int State { get => state; protected set => state = value; }
        public bool IsMoving { get; protected set; }

        /// <summary>Snap to a state with no animation (level setup, editor tools).</summary>
        public abstract void SetStateInstant(int s);

        /// <summary>Puts every mechanism under root into the state the era starts with.</summary>
        public static void ApplyForEra(Transform root, Era era)
        {
            foreach (var m in root.GetComponentsInChildren<PuzzleMechanism>(true))
            {
                int s = m.initialState;
                if (era == Era.Future) s = GameProgress.PuzzleStates.TryGetValue(m.id, out var saved) ? saved : m.solvedState;
                m.SetStateInstant(s);
            }
        }

        /// <summary>Remembers the current state of every mechanism, so level 2 (and its restarts) start from it.</summary>
        public static void Snapshot(Transform root)
        {
            GameProgress.PuzzleStates.Clear();
            foreach (var m in root.GetComponentsInChildren<PuzzleMechanism>(true)) GameProgress.PuzzleStates[m.id] = m.State;
        }
    }
}
