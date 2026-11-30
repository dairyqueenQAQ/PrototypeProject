using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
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
        /// <summary>True while the letter-writing typing game runs (the game must not treat keys as shortcuts).</summary>
        public bool Typing { get; private set; }
        /// <summary>Test hook: return true to type the next key correctly by itself.</summary>
        public System.Func<bool> autoType = () => false;

        Font font, hand;
        RectTransform canvasRect;
        RectTransform hintBox, promptBox, meterBox, chapterBox, bubbleBox;
        Text hintText, promptText, meterText, chapterText, bubbleText, letterText, letterSign, letterFoot, dlgName, dlgText, cardText, debugText;
        Font Hand => hand;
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

            // interaction prompt, bottom centre of the screen (clear of the characters, the bird and the letter)
            promptBox = FramedBox(root, "Prompt", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 64), new Vector2(520, 64), BoxWhite, 3f, out var promptInner);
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
            Pad(letterText.rectTransform, 70, 60, 70, 170);
            // the signature sits on its own line, well above the footer, so the two never overlap
            letterSign = MakeText(letterInner, hand, 40, TextAnchor.LowerRight, InkText);
            Pad(letterSign.rectTransform, 70, 60, 90, 100);
            letterFoot = MakeText(letterInner, font, 26, TextAnchor.LowerRight, PromptRed);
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

            BuildMarks(root);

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

        /// <summary>Top-of-screen hints are switched off: the game teaches through the "!" / "E" markers instead.</summary>
        public void Hint(string text)
        {
            hintTarget = 0f;
        }

        public string CurrentHint => hintTarget > 0f ? hintText.text : null;

        /// <summary>Text prompts ("E - Pour sand into the hole" …) are switched off: see Mark.</summary>
        public void Prompt(string text)
        {
            promptTarget = 0f;
        }

        // ------------------------------------------------------------------ interaction markers

        RectTransform markRoot;
        readonly List<RectTransform> marks = new List<RectTransform>();
        readonly List<Text> markTexts = new List<Text>();
        readonly List<Image> markFills = new List<Image>();
        int marksUsed;
        static readonly Color MarkYellow = new Color(0.96f, 0.8f, 0.32f, 1f);

        void BuildMarks(Transform root)
        {
            var go = new GameObject("Marks", typeof(RectTransform));
            go.transform.SetParent(root, false);
            markRoot = go.GetComponent<RectTransform>();
            Stretch(markRoot);
        }

        RectTransform MakeMark()
        {
            var box = FramedBox(markRoot, "Mark", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(56, 56), BoxWhite, 3f, out var inner);
            var t = MakeText(inner, font, 38, TextAnchor.MiddleCenter, InkText);
            t.fontStyle = FontStyle.Bold;
            marks.Add(box);
            markTexts.Add(t);
            markFills.Add(inner.GetComponent<Image>());
            return box;
        }

        /// <summary>Call once per frame before Mark().</summary>
        public void BeginMarks() => marksUsed = 0;

        /// <summary>
        /// A marker floating at a world point: a bobbing yellow "!" while something can be interacted with,
        /// turning into "E" once the player is close enough to press it.
        /// </summary>
        public void Mark(Vector3 world, bool near)
        {
            if (cam == null) return;
            if (marksUsed >= marks.Count) MakeMark();
            int i = marksUsed++;
            var rt = marks[i];
            var screen = cam.WorldToScreenPoint(world);
            if (screen.z < 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local))
            {
                rt.gameObject.SetActive(false);
                return;
            }
            rt.gameObject.SetActive(true);
            float t = Time.time;
            rt.anchoredPosition = local + new Vector2(0f, near ? 0f : Mathf.Abs(Mathf.Sin(t * 3.2f)) * 10f);
            markTexts[i].text = near ? "E" : "!";
            markTexts[i].color = near ? PromptRed : InkText;
            markFills[i].color = near ? BoxWhite : MarkYellow;
            float sc = near ? 1f + 0.06f * Mathf.Sin(t * 8f) : 1f;
            rt.localScale = new Vector3(sc, sc, 1f);
        }

        /// <summary>Call once per frame after the last Mark(): hides the markers not used this frame.</summary>
        public void EndMarks()
        {
            for (int i = marksUsed; i < marks.Count; i++) marks[i].gameObject.SetActive(false);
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

        /// <summary>Splits off the "—— name" line at the end of a letter.</summary>
        static void SplitSignature(string text, out string body, out string sign)
        {
            int i = text.LastIndexOf("——", System.StringComparison.Ordinal);
            if (i < 0)
            {
                body = text;
                sign = "";
                return;
            }
            int lineStart = text.LastIndexOf('\n', i);
            body = lineStart < 0 ? "" : text.Substring(0, lineStart).TrimEnd('\n');
            sign = text.Substring(i).Trim();
        }

        public IEnumerator Letter(string text)
        {
            Busy = true;
            SplitSignature(text, out var body, out var sign);
            letterText.text = body;
            letterSign.text = sign;
            letterFoot.enabled = true;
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

        // ------------------------------------------------------------------ the letter-writing typing game

        /// <summary>
        /// The player writes the letter themself: any key they type puts the next few characters of the letter on
        /// the sheet, with a blinking pencil cursor. Nothing else is shown, so their eyes stay on the letter.
        /// </summary>
        public IEnumerator WriteLetter(string text)
        {
            Busy = true;
            Typing = true;
            SplitSignature(text, out var body, out var sign);
            letterText.text = "";
            letterSign.text = "";
            letterFoot.enabled = false;
            yield return FadeGroup(letterGroup, 1f, 0.35f);

            // what gets written, in order: the body, then the signature
            int bodyLen = body.Length, total = bodyLen + sign.Length;
            float shown = 0f, target = 0f, autoTimer = 0f;
            const float perKey = 2.2f;
            // count every character typed (several can land in one frame when typing fast)
            int pending = 0;
            System.Action<char> onChar = _ => pending++;
            var kb = Keyboard.current;
            if (kb != null) kb.onTextInput += onChar;
            yield return null;
            pending = 0;
            while (shown < total)
            {
                int presses = pending;
                pending = 0;
                var k = Keyboard.current;
                // keys that make no text (or an input method still composing) still count once
                if (presses == 0 && k != null && k.anyKey.wasPressedThisFrame) presses = 1;
                autoTimer += Time.deltaTime;
                if (presses == 0 && autoType() && autoTimer > 0.06f)
                {
                    autoTimer = 0f;
                    presses = 1;
                }
                if (presses > 0)
                {
                    target = Mathf.Min(total, target + perKey * presses);
                    // spaces and line breaks come for free, so every key press puts ink on the paper
                    int ti = Mathf.FloorToInt(target);
                    while (ti < total && char.IsWhiteSpace(ti < bodyLen ? body[ti] : sign[ti - bodyLen])) ti++;
                    target = Mathf.Max(target, ti);
                }
                shown = Mathf.MoveTowards(shown, target, Time.deltaTime * 40f);
                int n = Mathf.FloorToInt(shown + 0.001f);
                bool blink = Mathf.Repeat(Time.time, 0.8f) < 0.45f;
                string cursor = blink ? "<color=#38363480>|</color>" : " ";
                if (target <= 0f)
                {
                    // a faint placeholder until the first key press
                    letterText.text = cursor + "<color=#38363480>" + Story.TypePlaceholder + "</color>";
                    letterSign.text = "";
                }
                else if (n <= bodyLen)
                {
                    letterText.text = body.Substring(0, n) + cursor;
                    letterSign.text = "";
                }
                else
                {
                    letterText.text = body;
                    letterSign.text = sign.Substring(0, n - bodyLen) + cursor;
                }
                yield return null;
            }

            if (kb != null) kb.onTextInput -= onChar;
            letterText.text = body;
            letterSign.text = sign;
            yield return new WaitForSeconds(0.25f);
            letterFoot.enabled = true;
            Typing = false;
            yield return WaitAdvance();
            yield return FadeGroup(letterGroup, 0f, 0.25f);
            Busy = false;
        }

        // ------------------------------------------------------------------ the photo collage at the end

        static Image AddImage(Transform parent, Sprite sprite, Vector2 pos, float height, float rot)
        {
            var go = new GameObject(sprite.name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(height * sprite.rect.width / sprite.rect.height, height);
            rt.localRotation = Quaternion.Euler(0f, 0f, rot);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A tilted snapshot: something on a white polaroid card, held on with tape, with a handwritten caption.</summary>
        RectTransform Polaroid(Transform parent, Sprite sprite, Vector2 pos, float rot, string caption)
        {
            var frame = FramedBox(parent, "Photo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(330, 430), new Color(0.995f, 0.99f, 0.98f, 1f), 2f, out var inner);
            frame.localRotation = Quaternion.Euler(0f, 0f, rot);
            var pic = AddImage(inner, sprite, new Vector2(0f, 30f), 330f, 0f);
            pic.rectTransform.sizeDelta = new Vector2(Mathf.Min(290f, pic.rectTransform.sizeDelta.x), pic.rectTransform.sizeDelta.y);
            var cap = MakeText(inner, hand, 38, TextAnchor.LowerCenter, InkText);
            cap.text = caption;
            Pad(cap.rectTransform, 10, 10, 10, 14);
            AddImage(frame, Paint.Tape(), new Vector2(0f, 205f), 54f, -4f);
            return frame;
        }

        /// <summary>
        /// The ending: a warm scrapbook page of everything the two of them sent each other.
        /// It sits just under the black fade, so the game fades in to it and out of it.
        /// </summary>
        public IEnumerator Collage()
        {
            var root = new GameObject("Collage", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(canvasRect, false);
            root.transform.SetSiblingIndex(fade.transform.GetSiblingIndex());
            Stretch(root.GetComponent<RectTransform>());
            var bg = root.GetComponent<Image>();
            bg.color = new Color(0.95f, 0.92f, 0.86f, 1f);
            bg.raycastTarget = false;
            var page = root.transform;

            var pieces = new List<RectTransform>();
            void Add(RectTransform rt)
            {
                rt.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
                pieces.Add(rt);
            }

            // letters on the left
            var l1 = AddImage(page, Paint.LetterSheet(1), new Vector2(-600f, 200f), 330f, -7f).rectTransform;
            AddImage(l1, Paint.Tape(), new Vector2(-120f, 150f), 50f, 30f);
            Add(l1);
            var l2 = AddImage(page, Paint.LetterSheet(0), new Vector2(-560f, -170f), 330f, 5f).rectTransform;
            AddImage(l2, Paint.Tape(), new Vector2(150f, 150f), 50f, -25f);
            Add(l2);
            // the two self-portraits in the middle
            Add(Polaroid(page, Paint.SelfPortrait(true), new Vector2(-110f, 90f), -4f, Story.SandName));
            Add(Polaroid(page, Paint.SelfPortrait(false), new Vector2(260f, 120f), 3.5f, Story.IceName));
            // the drift bottles along the bottom right: what each of them sent the other
            float[] bx = { 130f, 300f, 470f, 640f };
            float[] brot = { -8f, 4f, -3f, 9f };
            for (int i = 0; i < 4; i++)
                Add(AddImage(page, Paint.DriftBottle(i), new Vector2(bx[i], -330f + (i % 2) * 18f), 250f, brot[i]).rectTransform);
            // a couple of hearts in the corners
            Add(AddImage(page, Paint.Heart(), new Vector2(620f, 330f), 70f, 12f).rectTransform);
            Add(AddImage(page, Paint.Heart(), new Vector2(-250f, -380f), 54f, -15f).rectTransform);

            var title = MakeText(page, hand, 60, TextAnchor.UpperCenter, InkText);
            Pad(title.rectTransform, 0, 40, 0, 0);
            title.text = Story.SandName + "  &  " + Story.IceName;
            var titleGroup = title.gameObject.AddComponent<CanvasGroup>();
            titleGroup.alpha = 0f;

            var foot = MakeText(page, font, 26, TextAnchor.LowerRight, PromptRed);
            Pad(foot.rectTransform, 40, 30, 50, 34);
            foot.text = "E  Continue";
            var footGroup = foot.gameObject.AddComponent<CanvasGroup>();
            footGroup.alpha = 0f;

            Busy = true;
            // the page comes up from black, then the pieces are laid down one by one
            yield return Fade(0f, 1.2f);
            yield return FadeGroup(titleGroup, 1f, 0.5f);
            foreach (var rt in pieces)
            {
                StartCoroutine(DropIn(rt));
                yield return new WaitForSeconds(0.28f);
            }
            yield return new WaitForSeconds(0.6f);
            yield return FadeGroup(footGroup, 1f, 0.4f);
            yield return WaitAdvance();
            yield return FadeGroup(footGroup, 0f, 0.2f);
            Busy = false;
        }

        static IEnumerator DropIn(RectTransform rt)
        {
            var g = rt.GetComponent<CanvasGroup>();
            var end = rt.anchoredPosition;
            var start = end + new Vector2(0f, 40f);
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                float k = Tween.Smooth(t / 0.35f);
                rt.anchoredPosition = Vector2.Lerp(start, end, k);
                float s = Mathf.Lerp(1.12f, 1f, k);
                rt.localScale = new Vector3(s, s, 1f);
                g.alpha = k;
                yield return null;
            }
            rt.anchoredPosition = end;
            rt.localScale = Vector3.one;
            g.alpha = 1f;
        }
    }
}
