using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>
    /// Evening over the snow field. amount 0 is the paper-white day; towards 1 the sky behind the ranges turns to a
    /// dusky blue with a moon and stars, the sun sets, and the whole scene is washed in a cool evening tint
    /// (warm at first, like a sunset, then blue). Lives on the camera so it always fills the view.
    /// </summary>
    public class NightSky : MonoBehaviour
    {
        [Range(0f, 1f)] public float amount;

        Camera cam;
        SpriteRenderer sky, dim, moon;
        SpriteRenderer sun;
        Color dayBg;
        float shown;

        static readonly Color Dusk = new Color(0.93f, 0.55f, 0.32f, 1f);
        static readonly Color Night = new Color(0.1f, 0.13f, 0.27f, 1f);
        static readonly Color NightBg = new Color(0.16f, 0.18f, 0.32f, 1f);

        public void Init(Camera c)
        {
            cam = c;
            dayBg = c.backgroundColor;
            transform.SetParent(c.transform, false);
            transform.localPosition = new Vector3(0f, 0f, 10f);

            sky = Make("Night Sky", Paint.NightSky(), Z.Paper + 50);
            dim = Make("Evening Tint", Paint.WhitePixel(), 450);
            dim.transform.localScale = new Vector3(40f, 24f, 1f);
            // high in the sky, where the sun was; in front of the tint so it glows
            moon = Make("Moon", Paint.Moon(), 451);
            moon.transform.localPosition = new Vector3(-6.4f, 3.7f, 0f);
            var sunGo = GameObject.Find("Sun");
            if (sunGo) sun = sunGo.GetComponent<SpriteRenderer>();
            Apply(0f);
        }

        SpriteRenderer Make(string name, Sprite s, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        void LateUpdate()
        {
            // eases towards the target so the light never jumps
            shown = Mathf.MoveTowards(shown, amount, Time.deltaTime * 0.6f);
            Apply(shown);
        }

        /// <summary>0 below a, 1 above b, smooth in between.</summary>
        static float Edge(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        void Apply(float t)
        {
            // the sky only shows above the ranges; it fades in through the paper colour
            sky.color = new Color(1f, 1f, 1f, Edge(0f, 1f, t));
            if (cam) cam.backgroundColor = Color.Lerp(dayBg, NightBg, t);
            // the tint over everything: a warm sunset glow first, then the cold blue of the evening
            var c = Color.Lerp(Dusk, Night, Edge(0.15f, 0.7f, t));
            c.a = Mathf.Lerp(0f, 0.42f, t) * (t < 0.35f ? Mathf.Lerp(0.6f, 1f, t / 0.35f) : 1f);
            dim.color = c;
            dim.enabled = t > 0.001f;
            sky.enabled = t > 0.001f;
            moon.color = new Color(1f, 1f, 1f, Edge(0.45f, 1f, t));
            moon.enabled = t > 0.45f;
            if (sun) sun.color = new Color(1f, 1f, 1f, 1f - Edge(0.1f, 0.6f, t));
        }

        /// <summary>Back to daylight at once (start of chapter 2).</summary>
        public void ResetToDay()
        {
            amount = 0f;
            shown = 0f;
            Apply(0f);
        }
    }
}
