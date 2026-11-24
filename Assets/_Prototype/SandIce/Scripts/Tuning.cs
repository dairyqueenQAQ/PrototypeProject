namespace Prototype.SandIce
{
    /// <summary>Every number worth tweaking while playing. Edit them on the SandIceGame object in the Inspector.</summary>
    [System.Serializable]
    public class Tuning
    {
        [UnityEngine.Header("Movement")]
        public float walkSpeed = 2.6f;
        [UnityEngine.Tooltip("Speed multiplier on the steepest uphill stretches.")]
        public float uphillSlow = 0.55f;

        [UnityEngine.Header("Sand (percent of the sand person's body)")]
        [UnityEngine.Tooltip("Distance walked on snow before a chunk of sand falls off.")]
        public float chunkDistance = 2f;
        public float chunkSand = 2f;
        [UnityEngine.Tooltip("What is left of him when the first level ends.")]
        public float endSand = 20f;
        public float holeSand = 20f;
        public float panSand = 18f;
        [UnityEngine.Tooltip("Sand poured per second while E is held.")]
        public float pourRate = 10f;
        [UnityEngine.Tooltip("Spacing of the faint sand smears left on the snow.")]
        public float streakSpacing = 0.4f;

        [UnityEngine.Header("Camera")]
        public float camSize = 5.5f;
        [UnityEngine.Tooltip("Camera size when the sand person is down to endSand, so he stays readable.")]
        public float camSizeSmall = 4.5f;
    }
}
