using UnityEngine;

namespace Prototype
{
    /// <summary>Decorative: an egg about to hatch rocks in short bursts every few seconds.</summary>
    public class EggWobble : MonoBehaviour
    {
        public float interval = 2.6f;
        public float burst = 0.6f;
        public float angle = 12f;
        Quaternion baseRot;
        float offset;

        void Awake()
        {
            baseRot = transform.localRotation;
            offset = Random.value * interval;
        }

        void Update()
        {
            float t = (Time.time + offset) % interval;
            float a = t < burst ? Mathf.Sin(t / burst * Mathf.PI * 4f) * angle * (1f - t / burst) : 0f;
            transform.localRotation = baseRot * Quaternion.Euler(a * 0.4f, 0f, a);
        }
    }
}
