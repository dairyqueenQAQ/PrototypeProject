using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>
    /// The sand person's sand. Walking on snow knocks a chunk off every chunkDistance (a heap is left behind and the
    /// body flinches smaller); puzzles take sand out through Pour. The body's area matches the sand left
    /// (size = √fraction), so what he visibly loses is what lies on the snow and in the puzzles.
    /// Walking can never take him below Floor(), so he always has enough left for the puzzles ahead and the story
    /// ends exactly at endSand.
    /// </summary>
    public class SandBody : MonoBehaviour
    {
        public float sand = 100f;
        public System.Func<float> floor = () => 0f;
        public System.Action chunkLost;

        Walker walker;
        Tuning tuning;
        SandTrail trail;
        Grains grains;
        float snowDist, streakDist;

        public int ChunksLost { get; private set; }
        public float Fraction => sand / 100f;
        /// <summary>Linear body size for the sand left: area, not height, is proportional to sand.</summary>
        public float Size => Mathf.Sqrt(Mathf.Max(0f, Fraction));

        public void Init(Walker w, Tuning t, SandTrail tr, Grains g)
        {
            walker = w;
            tuning = t;
            trail = tr;
            grains = g;
            walker.size = Size;
        }

        /// <summary>Call after the walker moved this frame.</summary>
        public void OnMoved(float dx)
        {
            float x = walker.x;
            if (!walker.track.CostsSand(x) || Mathf.Abs(dx) < 1e-5f) return;

            snowDist += Mathf.Abs(dx);
            streakDist += Mathf.Abs(dx);
            if (streakDist >= tuning.streakSpacing)
            {
                streakDist -= tuning.streakSpacing;
                trail.Streak(x);
            }

            while (snowDist >= tuning.chunkDistance)
            {
                snowDist -= tuning.chunkDistance;
                float lose = Mathf.Min(tuning.chunkSand, sand - floor());
                if (lose <= 0.01f) continue;
                sand -= lose;
                ChunksLost++;
                float back = walker.facingRight ? -0.25f : 0.25f;
                // on the open snow it smears flat onto the ground rather than piling up (only the puzzles get heaps)
                trail.DropStain(x + back * walker.size, lose, tuning.chunkSand);
                grains.Puff(walker.transform.position + new Vector3(back * walker.size, 0.15f * walker.size, 0f), 10, 1f);
                walker.squashKick = 1f;
                chunkLost?.Invoke();
            }
        }

        /// <summary>Takes up to amount of sand out of the body, never below endSand. Returns what was taken.</summary>
        public float Pour(float amount)
        {
            float a = Mathf.Clamp(amount, 0f, sand - tuning.endSand);
            sand -= a;
            return a;
        }

        /// <summary>Drains whatever is above endSand (the end of his walk).</summary>
        public void DrainTo(float target, float rate, float dt)
        {
            sand = Mathf.MoveTowards(sand, target, rate * dt);
        }

        void Update()
        {
            // follow the sand amount quickly: a lost chunk reads as a step, pouring as a steady shrink
            walker.size = Mathf.MoveTowards(walker.size, Size, Time.deltaTime * 1.4f);
        }
    }
}
