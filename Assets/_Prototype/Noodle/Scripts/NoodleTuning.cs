using UnityEngine;

namespace Prototype.Noodle
{
    /// <summary>
    /// Shared numbers. The level generator uses the same jump physics as the bug so every gap it builds is jumpable.
    /// </summary>
    public static class NoodleTuning
    {
        // field
        public const float Cell = 0.2f;          // one "thin noodle" is 1 cell across; landable needs 3+ cells
        public const int LandableCells = 3;
        public const float FieldRadius = 8.0f;
        public const float WallRadius = 7.2f;    // beyond this the noodles become a tall outer wall
        public const float PotInnerRadius = 8.5f;

        // bug
        public const float MoveSpeed = 2.4f;
        public const float Gravity = 16f;
        public const float JumpHeight = 0.7f;    // first jump (normal steps only need about half of this)
        public const float AirJumpHeight = 0.55f; // second jump, from wherever you are

        // timeline (seconds since start)
        public const float SteamStart = 90f;
        public const float LeanStart = 120f;
        public const float LeanDuration = 7f;
        public const float SteamFull = 170f;

        public static float JumpVel(float h) => Mathf.Sqrt(2f * Gravity * h);

        /// <summary>Longest time in the air when jumping up by <paramref name="rise"/> (using the double jump at the apex).</summary>
        public static float AirTime(float rise)
        {
            float top = JumpHeight + AirJumpHeight;
            if (rise > top - 0.02f) return 0f;
            float t1 = JumpVel(JumpHeight) / Gravity;
            float t2 = JumpVel(AirJumpHeight) / Gravity;
            float t3 = Mathf.Sqrt(2f * (top - rise) / Gravity);
            return t1 + t2 + t3;
        }

        /// <summary>A comfortable edge-to-edge gap for a jump that rises by <paramref name="rise"/>.</summary>
        public static float SafeGap(float rise) => Mathf.Min(0.55f, 0.42f * MoveSpeed * AirTime(rise));
    }
}
