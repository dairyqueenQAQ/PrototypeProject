using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// Builds its own uGUI at runtime: progress counter, hover hint, centered title text and a fade overlay.
    /// Uses legacy Text with an OS font so Chinese renders without a TMP CJK font asset.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        [Tooltip("左上角的目标进度文字（暂时隐藏）")]
        public bool showCounter = false;
        [Tooltip("屏幕底部的中文操作提示（暂时隐藏）")]
        public bool showHint = false;

        [Tooltip("左上角的操作说明")]
        public string helpText = "Mouse to move";

        public static HUD Instance { get; private set; }

        Text counter, hint, center, help;
        RectTransform restartRect;
        Image restartBg;
        static readonly Color RestartIdle = new Color(0.12f, 0.1f, 0.08f, 0.55f);
        static readonly Color RestartHover = new Color(0.12f, 0.1f, 0.08f, 0.85f);

        // item bar
        RectTransform barRect, popupRect;
        readonly RectTransform[] slotRects = new RectTransform[Inventory.Slots];
        readonly Image[] slotBgs = new Image[Inventory.Slots];
        readonly Image[] slotIcons = new Image[Inventory.Slots];
        Image popupBg;
        int popupSlot = -1;
        int consumedFrame = -1;
        static readonly Color SlotIdle = new Color(1f, 1f, 1f, 0.32f);
        static readonly Color SlotHover = new Color(1f, 1f, 1f, 0.58f);
        static Sprite rounded;

        /// <summary>A white 9-sliced rounded rectangle, generated once.</summary>
        static Sprite Rounded()
        {
            if (rounded) return rounded;
            const int size = 64, r = 22;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, size - r), cy = Mathf.Clamp(y + 0.5f, r, size - r);
                float d = new Vector2(x + 0.5f - cx, y + 0.5f - cy).magnitude - r;
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }
            tex.SetPixels(px);
            tex.Apply();
            rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(r + 2, r + 2, r + 2, r + 2));
            return rounded;
        }

        static void MakeRounded(Image img)
        {
            img.sprite = Rounded();
            img.type = Image.Type.Sliced;
        }
        CanvasGroup centerGroup;
        Image fade;

        void Awake()
        {
            Instance = this;
            Build();
        }

        /// <summary>True when a screen point is over the HUD's clickable UI (the player ignores such clicks).</summary>
        public static bool IsOverUI(Vector2 screenPos)
        {
            var h = Instance;
            if (!h || !h.restartRect) return false;
            if (h.consumedFrame == Time.frameCount) return true;
            return Over(h.restartRect, screenPos) || Over(h.barRect, screenPos) ||
                   (h.popupSlot >= 0 && Over(h.popupRect, screenPos));
        }

        static bool Over(RectTransform r, Vector2 p) =>
            r && r.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(r, p, null);

        void OnEnable() => Inventory.Changed += RefreshBar;
        void OnDisable() => Inventory.Changed -= RefreshBar;

        void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null || !restartRect) return;
            Vector2 pos = pointer.position.ReadValue();
            bool pressed = pointer.press.wasPressedThisFrame;

            bool overRestart = Over(restartRect, pos);
            restartBg.color = overRestart ? RestartHover : RestartIdle;

            int overSlot = -1;
            for (int i = 0; i < Inventory.Slots; i++)
            {
                bool o = Over(slotRects[i], pos) && i < Inventory.Items.Count;
                slotBgs[i].color = o ? SlotHover : SlotIdle;
                if (o) overSlot = i;
            }
            bool overPopup = popupSlot >= 0 && Over(popupRect, pos);
            if (popupSlot >= 0) popupBg.color = overPopup ? RestartHover : RestartIdle;

            if (!pressed) return;
            if (overRestart)
            {
                consumedFrame = Time.frameCount;
                if (LevelDirector.Instance) LevelDirector.Instance.RestartFromBeginning();
                return;
            }
            if (overPopup)
            {
                consumedFrame = Time.frameCount;
                int slot = popupSlot;
                ClosePopup();
                Inventory.WarmUpEgg();
                if (slot >= 0) StartCoroutine(Tween.Pop(slotIcons[slot].rectTransform, Vector3.one, 0.35f));
                return;
            }
            bool wasOpen = popupSlot >= 0;
            ClosePopup();
            if (overSlot >= 0)
            {
                consumedFrame = Time.frameCount;
                if (wasOpen) return;
                switch (Inventory.Use(overSlot))
                {
                    case UseResult.Menu: OpenPopup(overSlot); break;
                    case UseResult.Failed: StartCoroutine(Shake(slotRects[overSlot])); break;
                    case UseResult.Done:
                        if (overSlot < Inventory.Items.Count)
                            StartCoroutine(Tween.Pop(slotIcons[overSlot].rectTransform, Vector3.one, 0.3f));
                        break;
                }
            }
            else if (Over(barRect, pos)) consumedFrame = Time.frameCount;
        }

        void OpenPopup(int slot)
        {
            popupSlot = slot;
            popupRect.gameObject.SetActive(true);
            Vector3 world = slotRects[slot].position;
            popupRect.position = new Vector3(world.x, world.y, world.z);
            popupRect.anchoredPosition += new Vector2(0, 100);
        }

        void ClosePopup()
        {
            popupSlot = -1;
            if (popupRect) popupRect.gameObject.SetActive(false);
        }

        void RefreshBar()
        {
            for (int i = 0; i < Inventory.Slots; i++)
            {
                if (!slotIcons[i]) return;
                bool has = i < Inventory.Items.Count;
                slotIcons[i].enabled = has;
                if (has) slotIcons[i].sprite = ItemIcons.Get(Inventory.Items[i]);
            }
            if (popupSlot >= 0 && (popupSlot >= Inventory.Items.Count || Inventory.Items[popupSlot] != ItemKind.Egg)) ClosePopup();
        }

        static IEnumerator Shake(RectTransform r)
        {
            Vector2 home = r.anchoredPosition;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                r.anchoredPosition = home + new Vector2(Mathf.Sin(t * 70f) * 9f * (1f - t / 0.35f), 0f);
                yield return null;
            }
            r.anchoredPosition = home;
        }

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

            counter.gameObject.SetActive(showCounter);

            // operating help, top-left
            help = MakeText(canvasGo.transform, font, 30, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -36), new Vector2(700, 60));
            help.text = helpText;

            // RESTART button, top-right
            var btn = new GameObject("RestartButton", typeof(RectTransform), typeof(Image));
            btn.transform.SetParent(canvasGo.transform, false);
            restartRect = btn.GetComponent<RectTransform>();
            restartRect.anchorMin = restartRect.anchorMax = restartRect.pivot = new Vector2(1, 1);
            restartRect.anchoredPosition = new Vector2(-36, -30);
            restartRect.sizeDelta = new Vector2(200, 64);
            restartBg = btn.GetComponent<Image>();
            restartBg.color = RestartIdle;
            restartBg.raycastTarget = false;
            MakeRounded(restartBg);
            var label = MakeText(btn.transform, font, 30, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 64));
            label.text = "RESTART";

            // item bar, bottom centre
            const float slot = 120f, gap = 16f, pad = 14f;
            float barW = Inventory.Slots * slot + (Inventory.Slots - 1) * gap + pad * 2f;
            var bar = new GameObject("ItemBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(canvasGo.transform, false);
            barRect = bar.GetComponent<RectTransform>();
            barRect.anchorMin = barRect.anchorMax = barRect.pivot = new Vector2(0.5f, 0f);
            barRect.anchoredPosition = new Vector2(0, 26);
            barRect.sizeDelta = new Vector2(barW, slot + pad * 2f);
            var barImg = bar.GetComponent<Image>();
            barImg.color = new Color(1f, 1f, 1f, 0.2f);
            barImg.raycastTarget = false;
            MakeRounded(barImg);
            for (int i = 0; i < Inventory.Slots; i++)
            {
                var sg = new GameObject("Slot" + i, typeof(RectTransform), typeof(Image));
                sg.transform.SetParent(bar.transform, false);
                var sr = sg.GetComponent<RectTransform>();
                sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(0f, 0.5f);
                sr.anchoredPosition = new Vector2(pad + i * (slot + gap), 0);
                sr.sizeDelta = new Vector2(slot, slot);
                slotRects[i] = sr;
                slotBgs[i] = sg.GetComponent<Image>();
                slotBgs[i].color = SlotIdle;
                slotBgs[i].raycastTarget = false;
                MakeRounded(slotBgs[i]);
                var ig = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                ig.transform.SetParent(sg.transform, false);
                var ir = ig.GetComponent<RectTransform>();
                ir.anchorMin = Vector2.zero; ir.anchorMax = Vector2.one;
                ir.offsetMin = new Vector2(8, 8); ir.offsetMax = new Vector2(-8, -8);
                slotIcons[i] = ig.GetComponent<Image>();
                slotIcons[i].preserveAspect = true;
                slotIcons[i].raycastTarget = false;
                slotIcons[i].enabled = false;
            }

            // option popup above a slot (the egg's WARM UP)
            var pop = new GameObject("ItemPopup", typeof(RectTransform), typeof(Image));
            pop.transform.SetParent(canvasGo.transform, false);
            popupRect = pop.GetComponent<RectTransform>();
            popupRect.anchorMin = popupRect.anchorMax = new Vector2(0.5f, 0f);
            popupRect.pivot = new Vector2(0f, 0.5f);
            popupRect.sizeDelta = new Vector2(slot + 70f, 58f);
            popupBg = pop.GetComponent<Image>();
            popupBg.color = RestartIdle;
            popupBg.raycastTarget = false;
            MakeRounded(popupBg);
            var popLabel = MakeText(pop.transform, font, 28, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(slot + 70f, 58f));
            popLabel.text = "WARM UP";
            pop.SetActive(false);
            RefreshBar();
            hint.gameObject.SetActive(showHint);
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
