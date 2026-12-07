// ════════════════════════════════════════════════════════════════════════════════════════════
//  SHYEN BOX Vehicle Configurator — by AppFan Media
//  Copyright (C) 2026 AppFan Media
//
//  This program is free software: you can redistribute it and/or modify it under the terms of the
//  GNU General Public License version 3, with the additional terms and the Unity exception in
//  NOTICE.md (GPLv3 section 7). It is distributed WITHOUT ANY WARRANTY. See the GNU General Public
//  License (LICENSE) for details, or <https://www.gnu.org/licenses/>.
//
//  Additional terms: keep this notice and the in-app "Powered by SHYEN BOX · AppFan Media" credit,
//  mark modified versions, and do not use the SHYEN BOX or AppFan Media names for your own product.
//  Closed-source or attribution-free use needs a commercial licence from AppFan Media.
// ════════════════════════════════════════════════════════════════════════════════════════════

using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AppFanMedia.ShyenBox.Configurator.UI
{
    /// <summary>Builds the configurator's uGUI widgets in code, with procedurally generated rounded sprites.</summary>
    public static class UIKit
    {
        private const int RoundedSize = 64;
        private const int RoundedRadius = 24;

        private static Sprite rounded, roundedRing, circle, circleRing, gloss, softGlow, verticalFade;

        public static Sprite Rounded => rounded != null ? rounded : (rounded = MakeRounded(false));
        public static Sprite RoundedRing => roundedRing != null ? roundedRing : (roundedRing = MakeRounded(true));
        public static Sprite Circle => circle != null ? circle : (circle = MakeCircle(false));
        public static Sprite CircleRing => circleRing != null ? circleRing : (circleRing = MakeCircle(true));
        public static Sprite Gloss => gloss != null ? gloss : (gloss = MakeGloss());
        public static Sprite SoftGlow => softGlow != null ? softGlow : (softGlow = MakeGlow());
        public static Sprite VerticalFade => verticalFade != null ? verticalFade : (verticalFade = MakeVerticalFade());

        // ------------------------------------------------------------------ Sprites

        private static Sprite MakeRounded(bool ring)
        {
            var tex = NewTexture(RoundedSize, RoundedSize, "SB_Rounded" + (ring ? "Ring" : ""));
            var px = new Color32[RoundedSize * RoundedSize];
            float r = RoundedRadius;
            for (int y = 0; y < RoundedSize; y++)
            {
                for (int x = 0; x < RoundedSize; x++)
                {
                    // Signed distance to a rounded rectangle covering the texture.
                    float cx = Mathf.Clamp(x + 0.5f, r, RoundedSize - r);
                    float cy = Mathf.Clamp(y + 0.5f, r, RoundedSize - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - (r - 0.5f);
                    float a = Mathf.Clamp01(0.5f - d);
                    if (ring) a *= Mathf.Clamp01(d + 3.5f); // 3px outline
                    px[y * RoundedSize + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = RoundedRadius + 2;
            return Sprite.Create(tex, new Rect(0, 0, RoundedSize, RoundedSize), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite MakeCircle(bool ring)
        {
            const int s = 128;
            var tex = NewTexture(s, s, "SB_Circle" + (ring ? "Ring" : ""));
            var px = new Color32[s * s];
            float rad = s * 0.5f - 1f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s * 0.5f, s * 0.5f)) - rad;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (ring) a *= Mathf.Clamp01(d + 6f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Specular highlight + rim shading that makes a flat colour circle read as a glossy paint sample.</summary>
        private static Sprite MakeGloss()
        {
            const int s = 128;
            var tex = NewTexture(s, s, "SB_Gloss");
            var px = new Color32[s * s];
            var c = new Vector2(s * 0.5f, s * 0.5f);
            var hl = new Vector2(s * 0.36f, s * 0.68f);
            float rad = s * 0.5f - 1f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Vector2.Distance(p, c);
                    float inside = Mathf.Clamp01(rad - d + 0.5f);
                    float spec = Mathf.Pow(Mathf.Clamp01(1f - Vector2.Distance(p, hl) / (s * 0.32f)), 2.2f) * 0.75f;
                    float rim = Mathf.Pow(Mathf.Clamp01(d / rad), 4f) * 0.45f;
                    // white highlight over black rim darkening, encoded as premultiplied-ish grey + alpha
                    float a = Mathf.Clamp01(spec + rim) * inside;
                    float grey = spec + rim > 0 ? spec / (spec + rim) : 0f;
                    px[y * s + x] = new Color32((byte)(grey * 255), (byte)(grey * 255), (byte)(grey * 255), (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite MakeGlow()
        {
            const int s = 128;
            var tex = NewTexture(s, s, "SB_Glow");
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s * 0.5f, s * 0.5f)) / (s * 0.5f);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite MakeVerticalFade()
        {
            const int h = 64;
            var tex = NewTexture(4, h, "SB_Fade");
            var px = new Color32[4 * h];
            for (int y = 0; y < h; y++)
            {
                byte a = (byte)(Mathf.SmoothStep(0f, 1f, y / (float)(h - 1)) * 255);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Texture2D NewTexture(int w, int h, string name)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
        }

        // ------------------------------------------------------------------ Builders

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static RectTransform Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Panel(RectTransform rt, Color color, float radius, bool raycast = true)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = radius <= 0.01f ? 100f : RoundedRadius / radius;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>
        /// Designer "glass" finish for a floating panel: a hairline border and a bright top-edge highlight.
        /// Decorations ignore layout groups and never block clicks.
        /// </summary>
        public static void Glass(RectTransform rt, float radius, float borderAlpha = 0.10f)
        {
            var border = Rect("GlassBorder", rt);
            border.SetAsFirstSibling();
            Stretch(border);
            border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var bi = border.gameObject.AddComponent<Image>();
            bi.sprite = RoundedRing;
            bi.type = Image.Type.Sliced;
            bi.pixelsPerUnitMultiplier = radius <= 0.01f ? 100f : RoundedRadius / radius;
            bi.color = new Color(1f, 1f, 1f, borderAlpha);
            bi.raycastTarget = false;

            var edge = Rect("GlassEdge", rt);
            edge.SetSiblingIndex(1);
            edge.anchorMin = new Vector2(0f, 1f);
            edge.anchorMax = new Vector2(1f, 1f);
            edge.pivot = new Vector2(0.5f, 1f);
            edge.offsetMin = new Vector2(radius * 1.2f, -1.5f);
            edge.offsetMax = new Vector2(-radius * 1.2f, -0.5f);
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var ei = edge.gameObject.AddComponent<Image>();
            ei.sprite = SoftGlow;
            ei.color = new Color(1f, 1f, 1f, 0.35f);
            ei.raycastTarget = false;
        }

        public static Image Plain(RectTransform rt, Color color, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, ConfiguratorTheme theme, float size, Color color,
            FontStyles style = FontStyles.Normal, TextAlignmentOptions align = TextAlignmentOptions.Left, string name = "Text")
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (theme != null && theme.font != null) t.font = theme.font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = style;
            t.alignment = align;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            return t;
        }

        public enum ButtonStyle { Primary, Secondary, Ghost, Chip }

        public class ButtonRefs
        {
            public Button button;
            public Image background;
            public TextMeshProUGUI label;
            public RectTransform rect;
        }

        public static ButtonRefs Button(Transform parent, string label, ConfiguratorTheme theme, ButtonStyle style, Action onClick,
            float fontSize = 17f, float height = 44f, string name = null)
        {
            var rt = Rect(name ?? ("Btn " + label), parent);
            var bg = Panel(rt, Color.white, style == ButtonStyle.Chip ? height * 0.5f : theme.cornerRadius * 0.8f);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            Color baseCol;
            Color textCol;
            switch (style)
            {
                case ButtonStyle.Primary: baseCol = theme.accent; textCol = theme.accentText; break;
                case ButtonStyle.Secondary: baseCol = new Color(1, 1, 1, 0.1f); textCol = theme.text; break;
                case ButtonStyle.Chip: baseCol = new Color(1, 1, 1, 0.06f); textCol = theme.text; break;
                default: baseCol = new Color(1, 1, 1, 0f); textCol = theme.text; break;
            }
            bg.color = baseCol;
            colors.normalColor = Color.white;
            // Values above 1 brighten: translucent chips get more opaque on hover, solid ones a touch lighter.
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1.9f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1.4f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.12f;
            btn.colors = colors;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            btn.onClick.AddListener(ConfiguratorAudio.Click);
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var text = Text(rt, label, theme, fontSize, textCol, style == ButtonStyle.Primary ? FontStyles.Bold : FontStyles.Normal, TextAlignmentOptions.Center, "Label");
            text.enableWordWrapping = false;
            Stretch(text.rectTransform, 14, 14, 0, 0);

            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            le.preferredWidth = Mathf.Max(height, text.GetPreferredValues(label, 1000, height).x + 30f);

            rt.gameObject.AddComponent<HoverScale>();
            return new ButtonRefs { button = btn, background = bg, label = text, rect = rt };
        }

        public static void SetButtonActive(ButtonRefs b, ConfiguratorTheme theme, bool active)
        {
            if (b == null) return;
            b.background.color = active ? theme.accent : new Color(1, 1, 1, 0.06f);
            b.label.color = active ? theme.accentText : theme.text;
        }

        public static HorizontalLayoutGroup HLayout(RectTransform rt, float spacing, RectOffset padding = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = padding ?? new RectOffset();
            h.childAlignment = align;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            return h;
        }

        public static VerticalLayoutGroup VLayout(RectTransform rt, float spacing, RectOffset padding = null, TextAnchor align = TextAnchor.UpperLeft)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding ?? new RectOffset();
            v.childAlignment = align;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        /// <summary>ScrollRect → Viewport (RectMask2D) → Content (layout + ContentSizeFitter).</summary>
        public static RectTransform ScrollView(RectTransform root, bool horizontal, out ScrollRect scroll)
        {
            scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.08f;
            scroll.inertia = true;
            scroll.decelerationRate = 0.12f;
            scroll.scrollSensitivity = 28f;

            var viewport = Stretch(Rect("Viewport", root));
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = new Color(0, 0, 0, 0); // raycast target so empty space can be dragged
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = Rect("Content", viewport);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            if (horizontal)
            {
                content.anchorMin = new Vector2(0, 0);
                content.anchorMax = new Vector2(0, 1);
                content.pivot = new Vector2(0, 0.5f);
                content.offsetMin = content.offsetMax = Vector2.zero;
                fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            else
            {
                content.anchorMin = new Vector2(0, 1);
                content.anchorMax = new Vector2(1, 1);
                content.pivot = new Vector2(0.5f, 1);
                content.offsetMin = content.offsetMax = Vector2.zero;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
        }

        public static LayoutElement Size(Component c, float width = -1, float height = -1, float flexW = -1, float flexH = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (width >= 0) { le.preferredWidth = width; le.minWidth = width; }
            if (height >= 0) { le.preferredHeight = height; le.minHeight = height; }
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (flexH >= 0) le.flexibleHeight = flexH;
            return le;
        }
    }

    /// <summary>Subtle grow on hover / shrink on press for tactile buttons and cards.</summary>
    public class HoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float hover = 1.035f;
        public float pressed = 0.97f;
        private float target = 1f;
        private bool over;

        public void OnPointerEnter(PointerEventData e) { over = true; target = hover; }
        public void OnPointerExit(PointerEventData e) { over = false; target = 1f; }
        public void OnPointerDown(PointerEventData e) { target = pressed; }
        public void OnPointerUp(PointerEventData e) { target = over ? hover : 1f; }

        private void OnDisable() { transform.localScale = Vector3.one; target = 1f; over = false; }

        private void Update()
        {
            float s = transform.localScale.x;
            if (Mathf.Approximately(s, target)) return;
            s = Mathf.MoveTowards(s, target, Time.unscaledDeltaTime * 1.2f);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }

    /// <summary>Fades a CanvasGroup in/out.</summary>
    public class FadeGroup : MonoBehaviour
    {
        public float speed = 6f;
        public bool visible = true;
        private CanvasGroup group;

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        }

        public void Show(bool show, bool instant = false)
        {
            if (group == null) Awake();
            visible = show;
            if (show) gameObject.SetActive(true);
            group.blocksRaycasts = show;
            group.interactable = show;
            if (instant)
            {
                group.alpha = show ? 1 : 0;
                if (!show) gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            float t = visible ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, t, Time.unscaledDeltaTime * speed);
            if (!visible && group.alpha <= 0.001f) gameObject.SetActive(false);
        }
    }
}
