using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>The sand person's old neighbour on the beach. Breathes slowly and turns to face whoever is near.</summary>
    public class Npc : MonoBehaviour
    {
        public Walker lookAt;
        SpriteRenderer sr;
        Transform body;
        float t;

        public void Init(Sprite sprite, int order)
        {
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            sr = body.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.flipX = true;
        }

        void Update()
        {
            t += Time.deltaTime;
            float b = Mathf.Sin(t * 1.6f) * 0.015f;
            body.localScale = new Vector3(1f + b, 1f - b, 1f);
            if (lookAt != null && lookAt.gameObject.activeInHierarchy && Mathf.Abs(lookAt.x - transform.position.x) < 6f)
                sr.flipX = lookAt.x < transform.position.x;
        }
    }
}
