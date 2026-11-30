using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>A place on the track where one character can press (or hold) E.</summary>
    public class Spot
    {
        public string name;
        public Walker who;
        public float x0, x1;
        public System.Func<bool> active = () => true;
        public System.Func<string> prompt;
        /// <summary>Hold E (pouring) instead of a single press.</summary>
        public bool hold;
        public System.Action press;
        public System.Action<float> holdTick;
        /// <summary>Where the "!" / "E" marker floats (world space).</summary>
        public System.Func<Vector3> mark;

        public bool Contains(float x) => x >= x0 && x <= x1;
    }

    /// <summary>Fires once when a character first walks into a stretch of the track (thoughts, hints, remarks).</summary>
    public class Bark
    {
        public string name;
        public Walker who;
        public System.Func<float> x0, x1;
        public System.Func<bool> active = () => true;
        public System.Action fire;
        public bool done;
    }
}
