using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// Level 1, dock A: the gentle slope that runs from the dock into the sea. Standing on it, the player can
    /// release the fish and fill the bottle from the item bar.
    /// </summary>
    public class ShoreZone : MonoBehaviour
    {
        public static ShoreZone Instance { get; private set; }

        [Tooltip("World-space box (around this transform) the player must stand in.")]
        public Vector3 size = new Vector3(3.6f, 3f, 2.8f);
        [Tooltip("Where the released fish lands in the water.")]
        public Transform fishEntry;
        [Tooltip("Centre of the circle the released fish swims around.")]
        public Transform swimCenter;
        public float swimRadius = 2.6f;
        [Tooltip("Where the bottle is dipped (a ripple appears there).")]
        public Transform splashPoint;
        public Transform ripple;
        [Tooltip("Shown while the player holds the fish or the empty bottle.")]
        public GameObject marker;

        void Awake()
        {
            Instance = this;
            if (ripple) ripple.gameObject.SetActive(false);
        }

        public bool Contains(Vector3 p)
        {
            Vector3 d = p - transform.position;
            return Mathf.Abs(d.x) <= size.x * 0.5f && Mathf.Abs(d.y) <= size.y * 0.5f && Mathf.Abs(d.z) <= size.z * 0.5f;
        }

        void Update()
        {
            if (marker) marker.SetActive(Inventory.Has(ItemKind.Fish) || Inventory.Has(ItemKind.EmptyBottle));
        }

        public void Splash()
        {
            if (ripple) StartCoroutine(Ripple());
        }

        IEnumerator Ripple()
        {
            ripple.gameObject.SetActive(true);
            Vector3 s = ripple.localScale;
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                float k = t / 0.7f;
                ripple.localScale = new Vector3(s.x * (0.3f + k * 1.6f), s.y, s.z * (0.3f + k * 1.6f));
                yield return null;
            }
            ripple.localScale = s;
            ripple.gameObject.SetActive(false);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.7f, 1f, 0.4f);
            Gizmos.DrawWireCube(transform.position, size);
        }
    }
}
