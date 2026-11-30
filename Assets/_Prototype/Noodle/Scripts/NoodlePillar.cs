using UnityEngine;

namespace Prototype.Noodle
{
    public enum PillarKind { Filler, Route, Wedge, Summit, Wall, Spire }

    /// <summary>
    /// One "noodle": a tall box whose pivot sits at its base, so rotating the transform leans it like a stick.
    /// Width/depth are whole multiples of the field cell size. Thin ones (fewer than 3 cells across) can't be stood on.
    /// </summary>
    [DisallowMultipleComponent]
    public class NoodlePillar : MonoBehaviour
    {
        public PillarKind kind;
        public int cellsW, cellsD;
        public float height;
        public bool landable;
        public int routeIndex = -1;          // >= 0 for route platforms (checkpoints)

        // leaning
        [System.NonSerialized] public Quaternion uprightRot;
        [System.NonSerialized] public Quaternion leanRot;
        [System.NonSerialized] public float leanDelay;      // 0..1 share of the lean phase before this one starts
        [System.NonSerialized] public bool landableAfterLean;

        // collapse (ending)
        [System.NonSerialized] public Vector3 startPos, endPos;
        [System.NonSerialized] public Quaternion startRot, endRot;
        [System.NonSerialized] public Vector3 startScale, endScale;
        [System.NonSerialized] public float collapseDelay;

        public float Width => transform.localScale.x;
        public float Depth => transform.localScale.z;

        /// <summary>World position of the centre of the top face.</summary>
        public Vector3 TopCenter => transform.TransformPoint(new Vector3(0f, 1f, 0f));

        public void ApplyLean(float t)
        {
            float k = Mathf.Clamp01((t - leanDelay) / Mathf.Max(0.0001f, 1f - leanDelay));
            k = k * k * (3f - 2f * k);
            transform.rotation = Quaternion.SlerpUnclamped(uprightRot, leanRot, k);
            if (landableAfterLean && k > 0.85f) landable = true;
        }

        public void ApplyCollapse(float t)
        {
            float k = Mathf.Clamp01((t - collapseDelay) / 0.45f);
            // ease: slow start (softening), then a flop
            float e = k * k * (3f - 2f * k);
            transform.position = Vector3.LerpUnclamped(startPos, endPos, e);
            transform.rotation = Quaternion.SlerpUnclamped(startRot, endRot, k * k);
            transform.localScale = Vector3.LerpUnclamped(startScale, endScale, e);
        }
    }
}
