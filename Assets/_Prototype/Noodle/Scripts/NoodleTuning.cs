using UnityEngine;

namespace Prototype.Noodle
{
    /// <summary>
    /// Shared numbers. The level generator uses the same jump physics as the player so every gap it builds is jumpable.
    /// </summary>
    public static class NoodleTuning
    {
        // field
        public const float Cell = 0.2f;          // one "thin noodle" is 1 cell across; landable needs 3+ cells
        public const int LandableCells = 3;
        public const float FieldRadius = 8.0f;
        public const float WallRadius = 7.2f;    // beyond this the noodles become a tall outer wall
        public const float PotInnerRadius = 8.5f;

        // player
        public const float EyeHeight = 0.34f;
        public const float Aspect = 16f / 9f;
        public const float Fov = 62f;            // vertical, about 94 across
        public const float MoveSpeed = 2.4f;
        public const float Gravity = 16f;
        public const float JumpHeight = 0.7f;    // first jump (normal steps only need about half of this)
        public const float AirJumpHeight = 0.55f; // second jump, from wherever you are

        // timeline (seconds since start)
        public const float BoilStart = 12f;      // the first bubbles are heard
        public const float TiltStart = 25f;      // the view starts to lean, barely
        public const float HeatFull = 120f;      // bobbing and leaning view are at their strongest from here on

        // the noodles lean once the player stands on the last platform of the route
        public const float LeanDelay = 1.2f;
        public const float WedgeGap = 0.14f;     // between the footholds of the finale: narrower than the player
        public const float WedgeWidth = 0.7f;    // of one leaning noodle; two of them make a foothold
        public const float WedgeSide = 1.25f;    // how far to the side of the foothold they stand
        public const float WedgeSunk = 2.4f;     // they rise by this much as they lean together
        public const float LeanDuration = 7f;

        // noodles that move as you approach, counted in platforms before you get there
        public const int GatherAhead = 3;        // a merged platform starts forming
        public const float GatherTime = 2.2f;
        public const int SinkAhead = 2;          // sinking ones go when you are 2 (some of them 1) away
        public const float SinkTime = 1.5f;
        public const float DecoySink = 4f;     // far enough that riding one down sends you back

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
