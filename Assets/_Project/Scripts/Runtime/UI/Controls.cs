using System;
using UnityEngine;
using UnityEngine.UI;

namespace Taksi.UI
{
    /// <summary>Dokunmatik sürüş kontrolleri: yön okları, gaz/fren pedalı, el freni, korna, kamera.</summary>
    public sealed class Controls : MonoBehaviour
    {
        public HoldButton Left, Right, Gas, Brake, Handbrake, Horn;
        public LookPad Look;
        public Button CameraButton, LightsButton, PauseButton, ActionButton, MapButton;
        public Text ActionLabel;
        private RectTransform _steerGroup;

        public event Action CameraPressed, LightsPressed, PausePressed, ActionPressed, MapPressed;

        private static Sprite _tri;

        public static Controls Build(Transform canvas)
        {
            var root = UIKit.Stretch("Kontroller", canvas);
            var c = root.gameObject.AddComponent<Controls>();
            // bakış alanı (ekranın üst/orta bölümü, butonların arkasında)
            var look = UIKit.Rect("BakışAlanı", root, new Vector2(0.25f, 0.28f), new Vector2(0.75f, 0.78f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var li = look.gameObject.AddComponent<Image>();
            li.color = new Color(0f, 0f, 0f, 0f);
            c.Look = look.gameObject.AddComponent<LookPad>();

            c._steerGroup = UIKit.Rect("Direksiyon", root, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(40f, 40f), new Vector2(520f, 250f));
            c.Left = Arrow(c._steerGroup, "Sol", new Vector2(0f, 0f), 180f);
            c.Right = Arrow(c._steerGroup, "Sag", new Vector2(270f, 0f), 0f);

            var pedals = UIKit.Rect("Pedallar", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 36f), new Vector2(470f, 330f));
            c.Brake = Pedal(pedals, "FREN", new Vector2(0f, 0f), new Vector2(190f, 230f), new Color(0.75f, 0.18f, 0.16f, 0.92f));
            c.Gas = Pedal(pedals, "GAZ", new Vector2(220f, 0f), new Vector2(230f, 320f), new Color(0.16f, 0.62f, 0.28f, 0.92f));
            c.Handbrake = Pedal(pedals, "EL FRENİ", new Vector2(0f, 250f), new Vector2(190f, 70f), new Color(0.2f, 0.2f, 0.24f, 0.9f));

            var top = UIKit.Rect("ÜstButonlar", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -420f), new Vector2(380f, 90f));
            c.CameraButton = SmallButton(top, "KAMERA", new Vector2(0f, 0f), () => { if (c.CameraPressed != null) c.CameraPressed(); });
            c.LightsButton = SmallButton(top, "FAR", new Vector2(130f, 0f), () => { if (c.LightsPressed != null) c.LightsPressed(); });
            var hornRt = UIKit.Rect("Korna", top, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(260f, 0f), new Vector2(120f, 84f));
            UIKit.Panel(hornRt, new Color(0.17f, 0.18f, 0.21f, 0.9f));
            UIKit.Label(hornRt, "KORNA", 26, Pal.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            c.Horn = hornRt.gameObject.AddComponent<HoldButton>();

            var pauseRt = UIKit.Rect("Duraklat", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(96f, 96f));
            c.PauseButton = UIKit.Button(pauseRt, "II", 40, new Color(0.1f, 0.1f, 0.12f, 0.85f), Pal.Yellow, () => { if (c.PausePressed != null) c.PausePressed(); });

            var actRt = UIKit.Rect("Eylem", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 390f), new Vector2(330f, 96f));
            c.ActionButton = UIKit.Button(actRt, "", 32, Pal.Yellow, Pal.Ink, () => { if (c.ActionPressed != null) c.ActionPressed(); });
            c.ActionLabel = actRt.GetComponentInChildren<Text>();
            c.ActionButton.gameObject.SetActive(false);
            return c;
        }

        public void SetSteeringButtonsVisible(bool v)
        {
            if (_steerGroup != null) _steerGroup.gameObject.SetActive(v);
        }

        public void SetAction(string label)
        {
            bool on = !string.IsNullOrEmpty(label);
            if (ActionButton.gameObject.activeSelf != on) ActionButton.gameObject.SetActive(on);
            if (on && ActionLabel != null && ActionLabel.text != label) ActionLabel.text = label;
        }

        private static HoldButton Arrow(RectTransform parent, string name, Vector2 pos, float rot)
        {
            var rt = UIKit.Rect(name, parent, Vector2.zero, Vector2.zero, Vector2.zero, pos, new Vector2(240f, 240f));
            var bg = UIKit.Panel(rt, new Color(0.08f, 0.08f, 0.1f, 0.55f), UIKit.Circle);
            var icon = UIKit.Rect("Ok", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 110f));
            var img = icon.gameObject.AddComponent<Image>();
            img.sprite = Triangle;
            img.color = new Color(1f, 0.85f, 0.2f, 0.95f);
            img.raycastTarget = false;
            icon.localRotation = Quaternion.Euler(0f, 0f, rot);
            var hb = rt.gameObject.AddComponent<HoldButton>();
            hb.Visual = bg;
            return hb;
        }

        private static HoldButton Pedal(RectTransform parent, string label, Vector2 pos, Vector2 size, Color col)
        {
            var rt = UIKit.Rect(label, parent, Vector2.zero, Vector2.zero, Vector2.zero, pos, size);
            var bg = UIKit.Panel(rt, col, UIKit.RoundedBig);
            // pedal çizgileri
            for (int i = 0; i < 4 && size.y > 150f; i++)
            {
                var g = UIKit.Rect("Çizgi", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, size.y * (0.25f + i * 0.13f)), new Vector2(size.x * 0.6f, 8f));
                var gi = g.gameObject.AddComponent<Image>();
                gi.color = new Color(0f, 0f, 0f, 0.25f);
                gi.raycastTarget = false;
            }
            UIKit.Label(rt, label, size.y > 150f ? 40 : 24, Pal.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            var hb = rt.gameObject.AddComponent<HoldButton>();
            hb.Visual = bg;
            return hb;
        }

        private static Button SmallButton(RectTransform parent, string label, Vector2 pos, Action onClick)
        {
            var rt = UIKit.Rect(label, parent, Vector2.zero, Vector2.zero, Vector2.zero, pos, new Vector2(120f, 84f));
            return UIKit.Button(rt, label, 24, new Color(0.17f, 0.18f, 0.21f, 0.9f), Pal.Text, onClick);
        }

        private static Sprite Triangle
        {
            get
            {
                if (_tri != null) return _tri;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        // sağa bakan üçgen
                        float fx = (x + 0.5f) / n, fy = (y + 0.5f) / n;
                        float half = 0.5f * (1f - fx);
                        float d = Mathf.Min(half - Mathf.Abs(fy - 0.5f), fx - 0.08f);
                        float a = Mathf.Clamp01(d * n * 0.9f);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _tri = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
                return _tri;
            }
        }
    }
}
