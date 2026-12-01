using UnityEngine;

namespace Prototype.Noodle
{
    public enum PillarKind { Filler, Route, Wedge, Summit, Wall, Spire, Decoy }

    /// <summary>
    /// One "noodle": a tall box whose pivot sits at its base, so rotating the transform leans it like a stick.
    /// Width/depth are whole multiples of the field cell size. Thin ones (fewer than 3 cells across) can't be stood on.
    /// Its pose is rebuilt every frame from layers: base + bob + sway + shift (sinking) + gather (merging) + lean.
    /// </summary>
    [DisallowMultipleComponent]
    public class NoodlePillar : MonoBehaviour
    {
        public PillarKind kind;
        public int cellsW, cellsD;
        public float height;
        public bool landable;
        public int routeIndex = -1;          // >= 0 for route platforms (checkpoints)
        public NoodlePillar anchor;          // set on the pieces of a merged platform: the (invisible) whole

        [System.NonSerialized] public Vector3 basePos;

        // bobbing, like something floating in simmering water
        [System.NonSerialized] public float bobAmp, bobFreq, bobPhase;
        [System.NonSerialized] public float swayAmp;        // degrees
        [System.NonSerialized] public Vector3 swayAxis;

        // sinking: metres added to y, driven by the field's tweens
        [System.NonSerialized] public float shift;
        [System.NonSerialized] public bool sunk;

        // merging: 0 = splayed apart and low, 1 = part of the platform
        [System.NonSerialized] public float gather = 1f;
        [System.NonSerialized] public float gatherDelay, gatherDrop;
        [System.NonSerialized] public Quaternion splayRot = Quaternion.identity;

        // leaning
        [System.NonSerialized] public Quaternion uprightRot;
        [System.NonSerialized] public Quaternion leanRot;
        [System.NonSerialized] public float leanDelay;      // 0..1 share of the lean phase before this one starts
        [System.NonSerialized] public bool landableAfterLean;
        [System.NonSerialized] public float sunkUntilLean;  // how far below its final height it waits for the lean

        // collapse (ending)
        [System.NonSerialized] public Vector3 startPos, endPos;
        [System.NonSerialized] public Quaternion startRot, endRot;
        [System.NonSerialized] public Vector3 startScale, endScale;
        [System.NonSerialized] public float collapseDelay;

        BoxCollider box;

        public void Init(BoxCollider c)
        {
            box = c;
            basePos = transform.localPosition;
        }

        /// <summary>World position of the centre of the top face.</summary>
        public Vector3 TopCenter => transform.TransformPoint(new Vector3(0f, 1f, 0f));

        float BobAt(float time, float heat) => Mathf.Sin(time * bobFreq + bobPhase) * bobAmp * heat;

        public void Pose(float time, float heat, float leanT)
        {
            float y = BobAt(time, heat) + shift;
            if (anchor != null) y = Mathf.Lerp(y - gatherDrop, anchor.BobAt(time, heat) + anchor.shift, gather);

            Quaternion rot = uprightRot;
            float k = 0f;
            if (leanT > 0f)
            {
                k = Mathf.Clamp01((leanT - leanDelay) / Mathf.Max(0.0001f, 1f - leanDelay));
                k = k * k * (3f - 2f * k);
                rot = Quaternion.SlerpUnclamped(uprightRot, leanRot, k);
                if (landableAfterLean && k > 0.85f) landable = true;
            }
            y -= sunkUntilLean * (1f - k);
            if (swayAmp > 0f)
                rot = Quaternion.AngleAxis(swayAmp * heat * Mathf.Sin(time * bobFreq * 0.7f + bobPhase * 1.7f), swayAxis) * rot;
            if (gather < 1f)
                rot = Quaternion.SlerpUnclamped(splayRot, Quaternion.identity, gather) * rot;

            transform.SetLocalPositionAndRotation(new Vector3(basePos.x, basePos.y + y, basePos.z), rot);
        }

        /// <summary>Only the noodles near the player need to be solid (there are about two thousand moving ones).</summary>
        public void SetSolid(bool on)
        {
            if (box != null && box.enabled != on) box.enabled = on;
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
