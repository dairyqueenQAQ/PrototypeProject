using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype.SandIce
{
    /// <summary>
    /// All on-screen text, built at runtime in the style of the reference: white boxes with thin black frames,
    /// an italic hint line at the top, a red "E - ..." prompt, a teal chapter tag, a letter sheet, a dialogue box,
    /// speech bubbles that follow characters, and a black fade with title cards.
    /// </summary>
    public class StoryUI : MonoBehaviour
    {
        static readonly Color Frame = new Color(0.13f, 0.12f, 0.11f, 1f);
        static readonly Color BoxWhite = new Color(0.98f, 0.97f, 0.95f, 0.97f);
        static readonly Color PromptRed = new Color(0.78f, 0.16f, 0.13f, 1f);
        static readonly Color InkText = new Color(0.16f, 0.15f, 0.14f, 1f);

        public Camera cam;
        /// <summary>Returns true on the frame the player presses E / Space / Enter.</summary>
        public System.Func<bool> advance = () => false;
        public bool Busy { get; private set; }

        Font font, hand;
        RectTransform canvasRect;
        RectTransform hintBox, promptBox, meterBox, chapterBox, bubbleBox;
        Text hintText, promptText, meterText, chapterText, bubbleText, letterText, dlgName, dlgText, cardText, debugText;
        CanvasGroup hintGroup, promptGroup, bubbleGroup, letterGroup, dlgGroup, cardGroup;
        GameObject dlgNameBox;
        Image fade;
        float hintTarget, promptTarget, bubbleUntil;
        Transform bubbleAnchor;
        Vector3 bubbleOffset;

        public float FadeAlpha => fade.color.a;

        public void Build()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "SimHei", "Noto Sans CJK SC", "Arial" }, 32);
            hand = Font.CreateDynamicFontFromOSFont(new[] { "KaiTi", "STKaiti", "Kaiti SC", "Microsoft YaHei", "PingFang SC", "Arial" }, 32);

            var canvasGo = new GameObject("StoryUI Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = canvasGo.GetComponent<RectTransform>();
            var root = canvasGo.transform;

            // speech bubble (follows a character)
            bubbleBox = FramedBox(root, "Bubble", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(400, 70), BoxWhite, 3f, out var bubbleInner);
            bubbleText = MakeText(bubbleInner, font, 30, TextAnchor.MiddleCenter, InkText);
            bubbleGroup = bubbleBox.gameObject.AddComponent<CanvasGroup>();
            bubbleGroup.alpha = 0f;

            // hint line, top centre
            hintBox = FramedBox(root, "Hint", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -72), new Vector2(900, 74), BoxWhite, 3f, out var hintInner);
            hintText = MakeText(hintInner, font, 32, TextAnchor.MiddleCenter, InkText);
            hintText.fontStyle = FontStyle.Italic;
            hintGroup = hintBox.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;

            // interaction prompt, under the middle of the screen
            promptBox = FramedBox(root, "Prompt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(520, 64), BoxWhite, 3f, out var promptInner);
            promptText = MakeText(promptInner, font, 34, TextAnchor.MiddleCenter, PromptRed);
            promptText.fontStyle = FontStyle.Bold;
            promptGroup = promptBox.gameObject.AddComponent<CanvasGroup>();
            promptGroup.alpha = 0f;

            // chapter tag, top left (teal like the reference's mode tag)
            chapterBox = FramedBox(root, "Chapter", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40, -30), new Vector2(320, 64), new Color(0.56f, 0.78f, 0.79f, 1f), 3f, out var chapterInner);
            chapterText = MakeText(chapterInner, font, 32, TextAnchor.MiddleCenter, InkText);
            chapterText.fontStyle = FontStyle.Bold;
            chapterBox.gameObject.SetActive(false);

            // sand meter, top right
            meterBox = FramedBox(root, "Meter", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40, -30), new Vector2(260, 64), BoxWhite, 3f, out var meterInner);
            meterText = MakeText(meterInner, font, 34, TextAnchor.MiddleCenter, InkText);
            meterText.fontStyle = FontStyle.Bold;
            meterBox.gameObject.SetActive(false);

            // letter sheet
            var letter = FramedBox(root, "Letter", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1040, 640), new Color(0.97f, 0.95f, 0.9f, 1f), 3f, out var letterInner);
            letter.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            letterText = MakeText(letterInner, hand, 40, TextAnchor.UpperLeft, InkText);
            letterText.lineSpacing = 1.15f;
            Pad(letterText.rectTransform, 70, 60, 70, 90);
            var letterFoot = MakeText(letterInner, font, 26, TextAnchor.LowerRight, PromptRed);
            letterFoot.text = "E  Continue";
            Pad(letterFoot.rectTransform, 40, 30, 40, 30);
            letterGroup = letter.gameObject.AddComponent<CanvasGroup>();
            letterGroup.alpha = 0f;

            // dialogue box
            var dlg = FramedBox(root, "Dialogue", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(1400, 220), BoxWhite, 3f, out var dlgInner);
            dlgText = MakeText(dlgInner, font, 36, TextAnchor.UpperLeft, InkText);
            dlgText.lineSpacing = 1.2f;
            Pad(dlgText.rectTransform, 50, 50, 50, 40);
            var dlgFoot = MakeText(dlgInner, font, 24, TextAnchor.LowerRight, PromptRed);
            dlgFoot.text = "E  Continue";
            Pad(dlgFoot.rectTransform, 30, 20, 30, 18);
            var nameBox = FramedBox(dlg, "Name", new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(40, -18), new Vector2(200, 56), new Color(0.56f, 0.78f, 0.79f, 1f), 3f, out var nameInner);
            dlgNameBox = nameBox.gameObject;
            dlgName = MakeText(nameInner, font, 30, TextAnchor.MiddleCenter, InkText);
            dlgName.fontStyle = FontStyle.Bold;
            dlgGroup = dlg.gameObject.AddComponent<CanvasGroup>();
            dlgGroup.alpha = 0f;

            // fade and title card
            var fadeGo = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(root, false);
            Stretch(fadeGo.GetComponent<RectTransform>());
            fade = fadeGo.GetComponent<Image>();
            fade.color = new Color(0.07f, 0.065f, 0.06f, 1f);
            fade.raycastTarget = false;

            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(CanvasGroup));
            cardGo.transform.SetParent(root, false);
            Stretch(cardGo.GetComponent<RectTransform>());
            cardGroup = cardGo.GetComponent<CanvasGroup>();
            cardGroup.alpha = 0f;
            cardText = MakeText(cardGo.transform, font, 52, TextAnchor.MiddleCenter, new Color(0.95f, 0.93f, 0.89f, 1f));
            cardText.lineSpacing = 1.3f;

            debugText = MakeText(root, font, 22, TextAnchor.LowerLeft, new Color(0.2f, 0.2f, 0.2f, 0.9f));
            Pad(debugText.rectTransform, 20, 20, 20, 20);
        }

        // ------------------------------------------------------------------ builders

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        static void Pad(RectTransform r, float l, float t, float rr, float b)
        {
            r.offsetMin = new Vector2(l, b);
            r.offsetMax = new Vector2(-rr, -t);
        }

        /// <summary>A box with a thin dark frame. Returns the outer rect; inner is the fill.</summary>
        static RectTransform FramedBox(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fill, float border, out Transform inner)
        {
            var outer = new GameObject(name, typeof(RectTransform), typeof(Image));
            outer.transform.SetParent(parent, false);
            var rt = outer.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = outer.GetComponent<Image>();
            img.color = Frame;
            img.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(outer.transform, false);
            var frt = fillGo.GetComponent<RectTransform>();
            Stretch(frt);
            frt.offsetMin = new Vector2(border, border);
            frt.offsetMax = new Vector2(-border, -border);
            var fimg = fillGo.GetComponent<Image>();
            fimg.color = fill;
            fimg.raycastTarget = false;
            inner = fillGo.transform;
            return rt;
        }

        static Text MakeText(Transform parent, Font f, int size, TextAnchor align, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Stretch(go.GetComponent<RectTransform>());
            var t = go.GetComponent<Text>();
            t.font = f;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void FitWidth(RectTransform box, Text t, float pad, float min)
        {
            var s = box.sizeDelta;
            box.sizeDelta = new Vector2(Mathf.Max(min, t.preferredWidth + pad * 2f), s.y);
        }

        // ------------------------------------------------------------------ simple elements

        public void Hint(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                hintTarget = 0f;
                return;
            }
            hintText.text = text;
            FitWidth(hintBox, hintText, 50f, 300f);
            hintTarget = 1f;
        }

        public string CurrentHint => hintTarget > 0f ? hintText.text : null;

        public void Prompt(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                promptTarget = 0f;
                return;
            }
            if (promptText.text != text)
            {
                promptText.text = text;
                FitWidth(promptBox, promptText, 40f, 260f);
            }
            promptTarget = 1f;
        }

        public void Chapter(string text)
        {
            chapterBox.gameObject.SetActive(!string.IsNullOrEmpty(text));
            chapterText.text = text;
            if (!string.IsNullOrEmpty(text)) FitWidth(chapterBox, chapterText, 36f, 200f);
        }

        public void Meter(string text)
        {
            meterBox.gameObject.SetActive(!string.IsNullOrEmpty(text));
            meterText.text = text;
        }

        public void DebugLine(string text) => debugText.text = text;

        public void Bubble(Transform anchor, Vector3 offset, string text, float duration)
        {
            bubbleAnchor = anchor;
            bubbleOffset = offset;
            bubbleText.text = text;
            FitWidth(bubbleBox, bubbleText, 28f, 120f);
            bubbleUntil = Time.time + duration;
            PlaceBubble();
        }

        public void HideBubble() => bubbleUntil = 0f;

        void PlaceBubble()
        {
            if (bubbleAnchor == null || cam == null) return;
            var screen = cam.WorldToScreenPoint(bubbleAnchor.position + bubbleOffset);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local))
                bubbleBox.anchoredPosition = local;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, Busy ? 0f : hintTarget, dt * 4f);
            promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, Busy ? 0f : promptTarget, dt * 6f);
            float bubbleTarget = Time.time < bubbleUntil && bubbleAnchor != null && bubbleAnchor.gameObject.activeInHierarchy ? 1f : 0f;
            bubbleGroup.alpha = Mathf.MoveTowards(bubbleGroup.alpha, bubbleTarget, dt * 5f);
            if (bubbleGroup.alpha > 0f) PlaceBubble();
        }

        // ------------------------------------------------------------------ modal pieces

        IEnumerator FadeGroup(CanvasGroup g, float to, float dur)
        {
            float from = g.alpha;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                g.alpha = Mathf.Lerp(from, to, t / dur);
                yield return null;
            }
            g.alpha = to;
        }

        IEnumerator WaitAdvance()
        {
            yield return null;
            while (!advance()) yield return null;
        }

        public IEnumerator Letter(string text)
        {
            Busy = true;
            letterText.text = text;
            yield return FadeGroup(letterGroup, 1f, 0.35f);
            yield return WaitAdvance();
            yield return FadeGroup(letterGroup, 0f, 0.25f);
            Busy = false;
        }

        public IEnumerator Dialogue((string who, string line)[] lines)
        {
            Busy = true;
            dlgText.text = "";
            dlgName.text = lines.Length > 0 ? lines[0].who : "";
            yield return FadeGroup(dlgGroup, 1f, 0.25f);
            foreach (var (who, line) in lines)
            {
                dlgName.text = who;
                dlgNameBox.SetActive(!string.IsNullOrEmpty(who));
                // typewriter; a press finishes the line, the next press moves on
                float shown = 0f;
                bool skipped = false;
                yield return null;
                while (shown < line.Length)
                {
                    if (advance())
                    {
                        skipped = true;
                        break;
                    }
                    shown += Time.deltaTime * 26f;
                    dlgText.text = line.Substring(0, Mathf.Min(line.Length, Mathf.FloorToInt(shown)));
                    yield return null;
                }
                dlgText.text = line;
                if (skipped) yield return null;
                yield return WaitAdvance();
            }
            yield return FadeGroup(dlgGroup, 0f, 0.25f);
            Busy = false;
        }

        public IEnumerator Fade(float to, float duration)
        {
            float from = fade.color.a;
            var c = fade.color;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                c.a = Mathf.Lerp(from, to, Tween.Smooth(t / duration));
                fade.color = c;
                yield return null;
            }
            c.a = to;
            fade.color = c;
        }

        /// <summary>Shows text on the (already black) screen for a while.</summary>
        public IEnumerator Card(string text, float hold)
        {
            cardText.text = text;
            yield return FadeGroup(cardGroup, 1f, 0.8f);
            yield return new WaitForSeconds(hold);
            yield return FadeGroup(cardGroup, 0f, 0.8f);
        }

        /// <summary>Text that stays on the black screen (the end card).</summary>
        public IEnumerator CardStay(string text)
        {
            cardText.text = text;
            yield return FadeGroup(cardGroup, 1f, 1.2f);
        }
    }
}
