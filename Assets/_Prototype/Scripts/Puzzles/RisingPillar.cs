using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// A stone pillar that rises out of the ground or sinks flush with it (state 1 = up, 0 = down).
    /// Four of them side by side make the L0-L1 staircase: every step has to be up before it can be climbed.
    /// The collider and the visual body are resized together so the NavMesh follows the pillar.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class RisingPillar : PuzzleMechanism
    {
        [Tooltip("World height of the pillar's foot.")]
        public float bottom = -2f;
        [Tooltip("World height of the top when down (flush with the ground).")]
        public float downTop;
        [Tooltip("World height of the top when up.")]
        public float upTop = 1f;
        [Tooltip("Width (x) and depth (z) of the pillar.")]
        public Vector2 footprint = new Vector2(2f, 0.5f);
        public Transform body;
        public float moveTime = 0.4f;

        [SerializeField, HideInInspector] float currentTop;

        public override void SetStateInstant(int s)
        {
            StopAllCoroutines();
            IsMoving = false;
            State = s != 0 ? 1 : 0;
            SetTop(State == 1 ? upTop : downTop);
        }

        public void Toggle()
        {
            State = 1 - State;
            StopAllCoroutines();
            StartCoroutine(MoveTo(State == 1 ? upTop : downTop));
        }

        IEnumerator MoveTo(float target)
        {
            IsMoving = true;
            float from = currentTop;
            for (float t = 0f; t < moveTime; t += Time.deltaTime)
            {
                SetTop(Mathf.Lerp(from, target, Tween.Smooth(t / moveTime)));
                yield return null;
            }
            SetTop(target);
            IsMoving = false;
        }

        void SetTop(float top)
        {
            currentTop = top;
            float h = Mathf.Max(0.01f, top - bottom);
            var center = new Vector3(0f, (bottom + top) * 0.5f - transform.position.y, 0f);
            var size = new Vector3(footprint.x, h, footprint.y);
            var col = GetComponent<BoxCollider>();
            col.center = center;
            col.size = size;
            if (body)
            {
                body.localPosition = center;
                body.localScale = size;
            }
        }
    }
}
