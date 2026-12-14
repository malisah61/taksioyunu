using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Taksi.UI
{
    public static class Pal
    {
        public static readonly Color Yellow = new Color(1f, 0.80f, 0.08f);
        public static readonly Color YellowDark = new Color(0.85f, 0.62f, 0.0f);
        public static readonly Color Ink = new Color(0.08f, 0.08f, 0.09f);
        public static readonly Color Panel = new Color(0.07f, 0.075f, 0.09f, 0.86f);
        public static readonly Color PanelLight = new Color(0.16f, 0.17f, 0.2f, 0.92f);
        public static readonly Color Text = new Color(0.97f, 0.97f, 0.96f);
        public static readonly Color TextDim = new Color(0.72f, 0.74f, 0.78f);
        public static readonly Color Green = new Color(0.20f, 0.80f, 0.40f);
        public static readonly Color Red = new Color(0.92f, 0.26f, 0.22f);
        public static readonly Color Blue = new Color(0.25f, 0.55f, 0.95f);
        public static readonly Color Button = new Color(0.17f, 0.18f, 0.21f, 0.95f);
    }

    /// <summary>Koddan uGUI öğeleri: prefab gerektirmez.</summary>
    public static class UIKit
    {
        private static Font _font;
        private static Sprite _circle, _rounded, _roundedBig;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _font = null; _circle = null; _rounded = null; _roundedBig = null; _star = null; }

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeRounded(128, 64, "Daire"));

        private static Sprite _star;

        /// <summary>Beş köşeli yıldız (yazı tipine bağımlı olmasın diye doku).</summary>
        public static Sprite Star
        {
            get
            {
                if (_star != null) return _star;
                const int n = 96;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Yildiz", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                var pts = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                    float r = (i % 2 == 0) ? 0.48f : 0.2f;
                    pts[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r);
                }
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        var p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                        bool inside = false;
                        for (int i = 0, j = 9; i < 10; j = i++)
                        {
                            if (((pts[i].y > p.y) != (pts[j].y > p.y)) && (p.x < (pts[j].x - pts[i].x) * (p.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x))
                                inside = !inside;
                        }
                        px[y * n + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _star = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
                return _star;
            }
        }
        public static Sprite Rounded => _rounded != null ? _rounded : (_rounded = MakeRounded(64, 16, "Yuvarlak"));
        public static Sprite RoundedBig => _roundedBig != null ? _roundedBig : (_roundedBig = MakeRounded(128, 40, "YuvarlakBuyuk"));

        public static Canvas CreateCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.matchWidthOrHeight = 0.65f;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            UnityEngine.Object.DontDestroyOnLoad(es);
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Tek çapa noktası (ör. sol üst) ile kutu.</summary>
        public static RectTransform At(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            return Rect(name, parent, anchor, anchor, anchor, pos, size);
        }

        public static RectTransform Stretch(string name, Transform parent, float inset = 0f)
        {
            var rt = Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Panel(RectTransform rt, Color color, Sprite sprite = null, bool raycast = true)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : Rounded;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool shadow = true)
        {
            var rt = Stretch("Yazı", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            if (shadow)
            {
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
                sh.effectDistance = new Vector2(2f, -2f);
            }
            return t;
        }

        public static Button Button(RectTransform rt, string text, int fontSize, Color bg, Color fg, Action onClick)
        {
            var img = Panel(rt, bg);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            cb.fadeDuration = 0.06f;
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            Label(rt, text, fontSize, fg, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            return b;
        }

        public static Image Bar(RectTransform rt, Color fill, out Image back)
        {
            back = rt.gameObject.AddComponent<Image>();
            back.sprite = Rounded;
            back.type = Image.Type.Sliced;
            back.color = new Color(0f, 0f, 0f, 0.55f);
            back.raycastTarget = false;
            var f = Stretch("Dolgu", rt, 3f);
            var img = f.gameObject.AddComponent<Image>();
            img.sprite = Rounded;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 1f;
            img.color = fill;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Dünya uzayında küçük tuval (araç içi ekranlar). widthMeters genişliğinde.</summary>
        public static Canvas WorldCanvas(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector2 sizePx, float widthMeters, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localPosition = localPos;
            rt.localRotation = localRot;
            rt.sizeDelta = sizePx;
            float s = widthMeters / sizePx.x;
            rt.localScale = new Vector3(s, s, s);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            return c;
        }

        private static Sprite MakeRounded(int size, int radius, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float r = radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, size - r), cy = Mathf.Clamp(y + 0.5f, r, size - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
