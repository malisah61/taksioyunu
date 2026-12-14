using System.Collections.Generic;
using Taksi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Taksi.UI
{
    /// <summary>Ekran göstergeleri: para, yakıt, hasar, saat, iş paneli, hız, mini harita, konuşma balonu, bildirimler.</summary>
    public sealed class Hud : MonoBehaviour
    {
        public Text Money, City, Clock, Speed, Gear, JobTitle, JobLine, Meter, SpeechWho, SpeechText, Center, Career;
        public RectTransform ChoicePanel;
        private readonly Button[] _choices = new Button[3];
        private readonly Text[] _choiceTexts = new Text[3];
        private System.Action<int> _onChoice;
        private float _choiceT;
        public Image FuelFill, DamageFill, MoodFill;
        public RawImage MapImage;
        public RectTransform JobPanel, SpeechPanel, SummaryPanel, MapRoot;
        public Text SummaryText;
        public Button MapButton;
        private float _speechT, _summaryT, _centerT;
        private readonly Queue<string> _toasts = new Queue<string>();
        private Text _toast;
        private RectTransform _toastPanel;
        private float _toastT;
        private bool _bigMap;

        public static Hud Build(Transform canvas, Texture map)
        {
            var root = UIKit.Stretch("HUD", canvas);
            var h = root.gameObject.AddComponent<Hud>();

            // sol üst: para + yakıt/hasar
            var mp = UIKit.Rect("Para", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(140f, -24f), new Vector2(430f, 176f));
            UIKit.Panel(mp, Pal.Panel, null, false);
            var mt = UIKit.Rect("ParaYazı", mp, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(-32f, 64f));
            h.Money = UIKit.Label(mt, "0 TL", 48, Pal.Yellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            var ct = UIKit.Rect("Şehir", mp, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(-32f, 36f));
            h.City = UIKit.Label(ct, "Trabzon", 26, Pal.TextDim, TextAnchor.MiddleLeft);
            h.Clock = UIKit.Label(ct, "08:00", 26, Pal.TextDim, TextAnchor.MiddleRight);
            Image back;
            var fb = UIKit.Rect("Yakıt", mp, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(-150f, 22f));
            fb.anchoredPosition = new Vector2(55f, 52f);
            h.FuelFill = UIKit.Bar(fb, new Color(0.95f, 0.65f, 0.15f), out back);
            var fl = UIKit.Rect("YakıtEtiket", mp, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 42f), new Vector2(110f, 34f));
            UIKit.Label(fl, "YAKIT", 22, Pal.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            var db = UIKit.Rect("Hasar", mp, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(55f, 14f), new Vector2(-150f, 22f));
            h.DamageFill = UIKit.Bar(db, new Color(0.9f, 0.25f, 0.2f), out back);
            var dl = UIKit.Rect("HasarEtiket", mp, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 8f), new Vector2(110f, 34f));
            UIKit.Label(dl, "HASAR", 22, Pal.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);

            // şoför: seviye, tecrübe, yorgunluk (para panelinin altında)
            var careerRt = UIKit.Rect("Şoför", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(140f, -204f), new Vector2(430f, 40f));
            UIKit.Panel(careerRt, Pal.Panel, null, false);
            var crt = UIKit.Rect("ŞoförYazı", careerRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, 0f));
            h.Career = UIKit.Label(crt, "", 22, Pal.Text, TextAnchor.MiddleLeft);

            // yolcu sohbeti: 3 cevap düğmesi (konuşma balonunun altında)
            h.ChoicePanel = UIKit.Rect("Cevaplar", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-60f, -292f), new Vector2(760f, 220f));
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var br = UIKit.Rect("Cevap" + i, h.ChoicePanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -i * 74f), new Vector2(0f, 66f));
                h._choices[i] = UIKit.Button(br, "", 26, new Color(0.13f, 0.15f, 0.19f, 0.95f), Pal.Text, () => h.Choose(k));
                h._choiceTexts[i] = h._choices[i].GetComponentInChildren<Text>();
            }
            h.ChoicePanel.gameObject.SetActive(false);

            // üst orta: iş paneli
            h.JobPanel = UIKit.Rect("İş", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-60f, -20f), new Vector2(760f, 150f));
            UIKit.Panel(h.JobPanel, Pal.Panel, null, false);
            var jt = UIKit.Rect("Başlık", h.JobPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-40f, 44f));
            h.JobTitle = UIKit.Label(jt, "Yolcu ara", 32, Pal.Yellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            h.Meter = UIKit.Label(jt, "", 34, new Color(1f, 0.35f, 0.25f), TextAnchor.MiddleRight, FontStyle.Bold);
            var jl = UIKit.Rect("Satır", h.JobPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(-40f, 56f));
            h.JobLine = UIKit.Label(jl, "", 26, Pal.Text, TextAnchor.UpperLeft);
            var mb = UIKit.Rect("Memnuniyet", h.JobPanel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(-40f, 18f));
            h.MoodFill = UIKit.Bar(mb, Pal.Green, out back);

            // konuşma balonu
            h.SpeechPanel = UIKit.Rect("Konuşma", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-60f, -182f), new Vector2(760f, 104f));
            UIKit.Panel(h.SpeechPanel, new Color(1f, 1f, 1f, 0.94f), null, false);
            var sw = UIKit.Rect("Kim", h.SpeechPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(-36f, 34f));
            h.SpeechWho = UIKit.Label(sw, "", 22, new Color(0.45f, 0.35f, 0.05f), TextAnchor.MiddleLeft, FontStyle.Bold, false);
            var st = UIKit.Rect("Söz", h.SpeechPanel, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(-36f, -36f));
            h.SpeechText = UIKit.Label(st, "", 28, Pal.Ink, TextAnchor.MiddleLeft, FontStyle.Normal, false);
            h.SpeechPanel.gameObject.SetActive(false);

            // sağ üst: mini harita (yuvarlak maske)
            h.MapRoot = UIKit.Rect("Harita", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(360f, 360f));
            var ring = UIKit.Panel(h.MapRoot, new Color(0.05f, 0.05f, 0.06f, 0.9f), UIKit.Circle);
            ring.type = Image.Type.Simple;
            var maskRt = UIKit.Stretch("Maske", h.MapRoot, 8f);
            var maskImg = maskRt.gameObject.AddComponent<Image>();
            maskImg.sprite = UIKit.Circle;
            var mask = maskRt.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            var rawRt = UIKit.Stretch("Görüntü", maskRt);
            h.MapImage = rawRt.gameObject.AddComponent<RawImage>();
            h.MapImage.texture = map;
            h.MapImage.raycastTarget = false;
            h.MapButton = h.MapRoot.gameObject.AddComponent<Button>();
            h.MapButton.targetGraphic = ring;
            h.MapButton.onClick.AddListener(h.ToggleBigMap);
            var north = UIKit.Rect("K", h.MapRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(40f, 40f));
            UIKit.Label(north, "", 24, Pal.Text, TextAnchor.MiddleCenter, FontStyle.Bold);

            // alt orta: hız
            var sp = UIKit.Rect("Hız", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(300f, 130f));
            UIKit.Panel(sp, new Color(0f, 0f, 0f, 0.45f), null, false);
            var sv = UIKit.Rect("Değer", sp, new Vector2(0f, 0f), new Vector2(0.72f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            h.Speed = UIKit.Label(sv, "0", 76, Pal.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            var sg = UIKit.Rect("Vites", sp, new Vector2(0.72f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            h.Gear = UIKit.Label(sg, "km/s\n1", 24, Pal.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);

            // orta: büyük bildirim
            var cr = UIKit.Rect("Merkez", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(1200f, 120f));
            h.Center = UIKit.Label(cr, "", 54, Pal.Yellow, TextAnchor.MiddleCenter, FontStyle.Bold);

            // yolculuk özeti
            h.SummaryPanel = UIKit.Rect("Özet", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(620f, 320f));
            UIKit.Panel(h.SummaryPanel, Pal.Panel, null, false);
            var smt = UIKit.Stretch("Yazı", h.SummaryPanel, 24f);
            h.SummaryText = UIKit.Label(smt, "", 34, Pal.Text, TextAnchor.MiddleCenter);
            h.SummaryPanel.gameObject.SetActive(false);

            // bildirim şeridi
            h._toastPanel = UIKit.Rect("Bildirim", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 180f), new Vector2(900f, 70f));
            UIKit.Panel(h._toastPanel, new Color(0f, 0f, 0f, 0.7f), null, false);
            h._toast = UIKit.Label(h._toastPanel, "", 30, Pal.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            h._toastPanel.gameObject.SetActive(false);
            return h;
        }

        public void ToggleBigMap()
        {
            _bigMap = !_bigMap;
            MapRoot.sizeDelta = _bigMap ? new Vector2(760f, 760f) : new Vector2(360f, 360f);
        }

        public bool BigMap => _bigMap;

        public void Say(string who, string text)
        {
            SpeechWho.text = who;
            SpeechText.text = "\"" + text + "\"";
            SpeechPanel.gameObject.SetActive(true);
            _speechT = 4.5f;
        }

        /// <summary>Cevap seçenekleri göster (süre dolarsa -1 ile çağrılır).</summary>
        public void ShowChoices(string[] options, System.Action<int> onChoice, float seconds = 12f)
        {
            _onChoice = onChoice;
            _choiceT = seconds;
            for (int i = 0; i < 3; i++)
            {
                bool on = options != null && i < options.Length;
                _choices[i].gameObject.SetActive(on);
                if (on) _choiceTexts[i].text = (i + 1) + ") " + options[i];
            }
            ChoicePanel.gameObject.SetActive(true);
        }

        public void HideChoices()
        {
            _onChoice = null;
            _choiceT = 0f;
            if (ChoicePanel != null) ChoicePanel.gameObject.SetActive(false);
        }

        private void Choose(int i)
        {
            var cb = _onChoice;
            HideChoices();
            if (cb != null) cb(i);
        }

        public void Toast(string text)
        {
            if (_toasts.Count < 4) _toasts.Enqueue(text);
        }

        public void Big(string text, float seconds = 2.5f)
        {
            Center.text = text;
            _centerT = seconds;
        }

        public void Summary(string text, float seconds = 4.5f)
        {
            SummaryText.text = text;
            SummaryPanel.gameObject.SetActive(true);
            _summaryT = seconds;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_choiceT > 0f)
            {
                _choiceT -= Time.unscaledDeltaTime;
                if (_choiceT <= 0f) Choose(-1);
            }
            if (_speechT > 0f)
            {
                _speechT -= dt;
                if (_speechT <= 0f) SpeechPanel.gameObject.SetActive(false);
            }
            if (_summaryT > 0f)
            {
                _summaryT -= dt;
                if (_summaryT <= 0f) SummaryPanel.gameObject.SetActive(false);
            }
            if (_centerT > 0f)
            {
                _centerT -= dt;
                if (_centerT <= 0f) Center.text = "";
            }
            if (_toastT > 0f)
            {
                _toastT -= dt;
                if (_toastT <= 0f) _toastPanel.gameObject.SetActive(false);
            }
            else if (_toasts.Count > 0)
            {
                _toast.text = _toasts.Dequeue();
                _toastPanel.gameObject.SetActive(true);
                _toastT = 2.6f;
            }
        }

        private Image[] _stars;

        public void SetStars(int n)
        {
            if (_stars == null)
            {
                _stars = new Image[5];
                for (int i = 0; i < 5; i++)
                {
                    var rt = UIKit.Rect("Yıldız" + i, SummaryPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2((i - 2) * 70f, 22f), new Vector2(60f, 60f));
                    _stars[i] = rt.gameObject.AddComponent<Image>();
                    _stars[i].sprite = UIKit.Star;
                    _stars[i].raycastTarget = false;
                }
            }
            for (int i = 0; i < 5; i++) _stars[i].color = i < n ? Pal.Yellow : new Color(1f, 1f, 1f, 0.18f);
        }
    }
}
