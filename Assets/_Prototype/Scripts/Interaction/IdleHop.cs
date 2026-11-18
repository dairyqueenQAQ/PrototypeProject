using UnityEngine;

namespace Prototype
{
    /// <summary>Decorative: a little hop every few seconds (the small bird in its nest, the whale's spout).</summary>
    public class IdleHop : MonoBehaviour
    {
        public float interval = 2.4f;
        public float height = 0.18f;
        public float hopTime = 0.3f;
        public float sway = 12f;
        Vector3 basePos;
        Quaternion baseRot;
        float offset;

        void Awake()
        {
            basePos = transform.localPosition;
            baseRot = transform.localRotation;
            offset = Random.value * interval;
        }

        void Update()
        {
            float t = (Time.time + offset) % interval;
            float hop = t < hopTime ? Mathf.Sin(Mathf.PI * t / hopTime) : 0f;
            transform.localPosition = basePos + Vector3.up * hop * height;
            transform.localRotation = baseRot * Quaternion.Euler(0f, Mathf.Sin((Time.time + offset) * 1.3f) * sway, 0f);
        }
    }
}
