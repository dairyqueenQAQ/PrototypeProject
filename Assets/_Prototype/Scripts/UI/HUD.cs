using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// Builds its own uGUI at runtime: progress counter, hover hint, centered title text and a fade overlay.
    /// Uses legacy Text with an OS font so Chinese renders without a TMP CJK font asset.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        Text counter, hint, center;
        CanvasGroup centerGroup;
        Image fade;

        void Awake() => Build();

        void Build()
        {
            var font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "SimHei", "Noto Sans CJK SC", "Arial" }, 32);

            var canvasGo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            counter = MakeText(canvasGo.transform, font, 34, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -36), new Vector2(900, 60));
            hint = MakeText(canvasGo.transform, font, 32, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(1400, 60));

            var fadeGo = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(canvasGo.transform, false);
            var frt = fadeGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            fade = fadeGo.GetComponent<Image>();
            fade.color = new Color(0.08f, 0.07f, 0.06f, 0f);
            fade.raycastTarget = false;

            var centerGo = new GameObject("Center", typeof(RectTransform), typeof(CanvasGroup));
            centerGo.transform.SetParent(canvasGo.transform, false);
            var crt = centerGo.GetComponent<RectTransform>();
            crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one;
            crt.offsetMin = Vector2.zero; crt.offsetMax = Vector2.zero;
            centerGroup = centerGo.GetComponent<CanvasGroup>();
            centerGroup.alpha = 0f;
            centerGroup.blocksRaycasts = false;
            center = MakeText(centerGo.transform, font, 56, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 600));
            center.lineSpacing = 1.3f;
        }

        static Text MakeText(Transform parent, Font font, int size, TextAnchor anchor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = anchorMin;
            if (anchorMin == new Vector2(0.5f, 0.5f)) rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = new Color(1f, 0.98f, 0.94f);
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = go.GetComponent<Outline>();
            o.effectColor = new Color(0.15f, 0.12f, 0.1f, 0.6f);
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        public void SetCounter(string text) => counter.text = text;
        public void SetHint(string text) => hint.text = text;

        public void SetFade(float alpha)
        {
            var c = fade.color; c.a = alpha; fade.color = c;
        }

        public IEnumerator FadeTo(float alpha, float duration)
        {
            float from = fade.color.a;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                SetFade(Mathf.Lerp(from, alpha, Tween.Smooth(t / duration)));
                yield return null;
            }
            SetFade(alpha);
        }

        public IEnumerator ShowCenter(string text, float fadeIn, float hold, float fadeOut)
        {
            center.text = text;
            yield return FadeCenter(1f, fadeIn);
            yield return new WaitForSeconds(hold);
            if (fadeOut > 0f) yield return FadeCenter(0f, fadeOut);
        }

        public void SetCenter(string text, float alpha)
        {
            center.text = text;
            centerGroup.alpha = alpha;
        }

        public IEnumerator FadeCenter(float alpha, float duration)
        {
            float from = centerGroup.alpha;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                centerGroup.alpha = Mathf.Lerp(from, alpha, Tween.Smooth(t / duration));
                yield return null;
            }
            centerGroup.alpha = alpha;
        }
    }
}
