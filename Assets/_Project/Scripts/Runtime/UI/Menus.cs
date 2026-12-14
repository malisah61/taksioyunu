using System;
using Taksi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Taksi.UI
{
    /// <summary>Tam ekran menüler: ana menü, duraklatma, garaj (araç / yükseltme / il), tamirhane, akaryakıt, ayarlar.</summary>
    public sealed class Menus : MonoBehaviour
    {
        private RectTransform _root;
        private RectTransform _current;
        public bool IsOpen => _current != null;
        public event Action Closed;

        public static Menus Build(Transform canvas)
        {
            var rt = UIKit.Stretch("Menüler", canvas);
            var m = rt.gameObject.AddComponent<Menus>();
            m._root = rt;
            return m;
        }

        public void Close()
        {
            if (_current != null) Destroy(_current.gameObject);
            _current = null;
            if (Closed != null) Closed();
        }

        private RectTransform Modal(string title, Vector2 size, bool closeButton = true, Action onClose = null)
        {
            if (_current != null) Destroy(_current.gameObject);
            var dim = UIKit.Stretch("Arkaplan", _root);
            UIKit.Panel(dim, new Color(0f, 0f, 0f, 0.6f), null, true).type = Image.Type.Simple;
            _current = dim;
            var panel = UIKit.Rect("Pencere", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            UIKit.Panel(panel, new Color(0.08f, 0.085f, 0.1f, 0.97f), UIKit.RoundedBig);
            // sarı-siyah dama şerit
            var strip = UIKit.Rect("Şerit", panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 12f));
            for (int i = 0; i < 40; i++)
            {
                var c = UIKit.Rect("D", strip, new Vector2(i / 40f, 0f), new Vector2((i + 1) / 40f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                var img = c.gameObject.AddComponent<Image>();
                img.color = i % 2 == 0 ? Pal.Yellow : Pal.Ink;
                img.raycastTarget = false;
            }
            var t = UIKit.Rect("Başlık", panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(-60f, 70f));
            UIKit.Label(t, title, 50, Pal.Yellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (closeButton)
            {
                var cb = UIKit.Rect("Kapat", panel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(190f, 70f));
                UIKit.Button(cb, "KAPAT", 30, Pal.Button, Pal.Text, () => { if (onClose != null) onClose(); Close(); });
            }
            var content = UIKit.Rect("İçerik", panel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(-60f, -150f));
            return content;
        }

        private static Button Btn(RectTransform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, Color fg, Action a, int font = 32)
        {
            var rt = UIKit.Rect(label, parent, anchor, anchor, anchor, pos, size);
            return UIKit.Button(rt, label, font, bg, fg, a);
        }

        private static Text Txt(RectTransform parent, string text, Vector2 aMin, Vector2 aMax, int size, Color col, TextAnchor anchor = TextAnchor.UpperLeft, FontStyle st = FontStyle.Normal)
        {
            var rt = UIKit.Rect("Yazı", parent, aMin, aMax, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return UIKit.Label(rt, text, size, col, anchor, st);
        }

        // ------------------------------------------------------------------ ana menü
        public void MainMenu(bool hasSave, Action play, Action newGame, Action settings)
        {
            if (_current != null) Destroy(_current.gameObject);
            var dim = UIKit.Stretch("AnaMenü", _root);
            _current = dim;
            var grad = dim.gameObject.AddComponent<Image>();
            grad.color = new Color(0f, 0f, 0f, 0.35f);
            var title = UIKit.Rect("Başlık", dim, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(110f, 230f), new Vector2(1000f, 170f));
            UIKit.Label(title, "TAKSİ USTASI", 120, Pal.Yellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            var sub = UIKit.Rect("Alt", dim, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(116f, 130f), new Vector2(1000f, 60f));
            UIKit.Label(sub, "Türkiye'nin sokaklarında sarı taksinle para kazan", 34, Pal.Text, TextAnchor.MiddleLeft);
            float y = 20f;
            if (hasSave)
            {
                Btn(dim, "DEVAM ET", new Vector2(0f, 0.5f), new Vector2(110f, y), new Vector2(520f, 110f), Pal.Yellow, Pal.Ink, play, 44);
                y -= 130f;
                Btn(dim, "YENİ OYUN", new Vector2(0f, 0.5f), new Vector2(110f, y), new Vector2(520f, 90f), Pal.Button, Pal.Text, newGame, 34);
            }
            else
            {
                Btn(dim, "BAŞLA", new Vector2(0f, 0.5f), new Vector2(110f, y), new Vector2(520f, 110f), Pal.Yellow, Pal.Ink, play, 44);
            }
            y -= 110f;
            Btn(dim, "AYARLAR", new Vector2(0f, 0.5f), new Vector2(110f, y), new Vector2(520f, 90f), Pal.Button, Pal.Text, settings, 34);
            var help = UIKit.Rect("Yardım", dim, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-50f, 40f), new Vector2(760f, 260f));
            UIKit.Label(help, "Yol kenarında el sallayan yolcunun yanında dur.\nHaritadaki yeşil ışına götür, parayı al.\nGarajda yeni taksi ve yükseltme, tamirhanede tamir,\nbenzinlikte yakıt. Yeni iller seni bekliyor!", 28, Pal.TextDim, TextAnchor.LowerRight);
        }

        // ------------------------------------------------------------------ duraklat
        public void Pause(Action resume, Action settings, Action garage, Action mainMenu)
        {
            var c = Modal("DURAKLATILDI", new Vector2(760f, 640f), false);
            Btn(c, "DEVAM", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(520f, 100f), Pal.Yellow, Pal.Ink, () => { Close(); resume(); }, 40);
            Btn(c, "GARAJ / İLLER", new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(520f, 90f), Pal.Button, Pal.Text, garage);
            Btn(c, "AYARLAR", new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(520f, 90f), Pal.Button, Pal.Text, settings);
            Btn(c, "ANA MENÜ", new Vector2(0.5f, 1f), new Vector2(0f, -380f), new Vector2(520f, 90f), Pal.Button, Pal.Text, mainMenu);
        }

        // ------------------------------------------------------------------ garaj
        public Action<SkillId> SkillAction;
        public Action RestAction;

        public void Garage(SaveData d, int tab, Action<string> buyOrSelectCar, Action<UpgradeId> upgrade, Action<string> city, Action onClose)
        {
            var c = Modal("TAKSİ GARAJI", new Vector2(1760f, 960f), true, onClose);
            string[] tabs = { "ARAÇLAR", "YÜKSELTMELER", "İLLER", "ŞOFÖR" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int k = i;
                Btn(c, tabs[i], new Vector2(0f, 1f), new Vector2(i * 300f + 155f, -10f), new Vector2(285f, 76f), i == tab ? Pal.Yellow : Pal.Button, i == tab ? Pal.Ink : Pal.Text,
                    () => Garage(d, k, buyOrSelectCar, upgrade, city, onClose), 28);
            }
            var money = UIKit.Rect("Para", c, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -10f), new Vector2(500f, 76f));
            UIKit.Label(money, "Bakiye: " + Economy.Money(d.money), 36, Pal.Yellow, TextAnchor.MiddleRight, FontStyle.Bold);
            var body = UIKit.Rect("Liste", c, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(0f, -120f));
            if (tab == 0) CarsTab(body, d, buyOrSelectCar);
            else if (tab == 1) UpgradesTab(body, d, upgrade);
            else if (tab == 2) CitiesTab(body, d, city);
            else DriverTab(body, d);
        }

        private void DriverTab(RectTransform body, SaveData d)
        {
            var c = d.career;
            int need = CareerLogic.XpToNext(c.level);
            Txt(body, "Seviye " + c.level + "   Tecrübe " + c.xp + "/" + need + "   Yetenek puanı: <color=#FFD21A>" + c.skillPoints + "</color>"
                + "   Ceza puanı: " + c.penaltyPoints, new Vector2(0f, 0.9f), new Vector2(0.62f, 1f), 30, Pal.Text, TextAnchor.MiddleLeft);
            // yetenekler
            for (int i = 0; i < CareerLogic.Skills.Length; i++)
            {
                var sd = CareerLogic.Skills[i];
                int lv = c.Skill(sd.Id);
                float y0 = 0.86f - (i + 1) * 0.125f;
                var row = UIKit.Rect(sd.Name, body, new Vector2(0f, y0), new Vector2(0.62f, y0 + 0.115f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                UIKit.Panel(row, Pal.PanelLight);
                Txt(row, sd.Name, new Vector2(0.02f, 0f), new Vector2(0.3f, 1f), 30, Pal.Yellow, TextAnchor.MiddleLeft, FontStyle.Bold);
                Txt(row, sd.Desc, new Vector2(0.3f, 0f), new Vector2(0.72f, 1f), 22, Pal.TextDim, TextAnchor.MiddleLeft);
                string pips = "";
                for (int k = 0; k < SkillDef.MaxLevel; k++) pips += k < lv ? "<color=#FFD21A>■</color>" : "<color=#444444>■</color>";
                Txt(row, pips, new Vector2(0.72f, 0f), new Vector2(0.84f, 1f), 26, Pal.Text, TextAnchor.MiddleLeft);
                var id = sd.Id;
                bool can = c.skillPoints > 0 && lv < SkillDef.MaxLevel;
                var b = Btn(row, lv >= SkillDef.MaxLevel ? "MAKS" : "+1", new Vector2(1f, 0.5f), new Vector2(-62f, 0f), new Vector2(110f, 60f),
                    can ? Pal.Green : new Color(0.3f, 0.3f, 0.33f), Pal.Text, () => { if (SkillAction != null) SkillAction(id); }, 30);
                b.interactable = can;
            }
            // günlük görevler + dinlenme
            var side = UIKit.Rect("Görevler", body, new Vector2(0.64f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UIKit.Panel(side, Pal.PanelLight);
            Txt(side, "GÜNLÜK GÖREVLER (Gün " + d.day + ")", new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.98f), 28, Pal.Yellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            for (int i = 0; i < c.missions.Count && i < 3; i++)
            {
                var m = c.missions[i];
                float y1 = 0.86f - i * 0.17f;
                Txt(side, (m.done ? "<color=#48C774>√</color> " : "• ") + CareerLogic.MissionText(m) + "\n<size=22><color=#AAAAAA>"
                    + CareerLogic.ProgressText(m) + "   Ödül: " + Economy.Money(m.reward) + " + " + m.xp + " XP</color></size>",
                    new Vector2(0.04f, y1 - 0.15f), new Vector2(0.96f, y1), 25, m.done ? Pal.TextDim : Pal.Text, TextAnchor.UpperLeft);
            }
            int fat = Mathf.RoundToInt(c.fatigue);
            Txt(side, "Yorgunluk: %" + fat + (fat >= 75 ? "  <color=#FF6B5A>(çok yorgun!)</color>" : ""), new Vector2(0.04f, 0.2f), new Vector2(0.96f, 0.3f), 26, Pal.Text, TextAnchor.MiddleLeft);
            Btn(side, "DİNLEN (çay molası, 2 saat)", new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(540f, 80f), fat > 5 ? Pal.Green : Pal.Button, Pal.Text,
                () => { if (RestAction != null) RestAction(); }, 26);
        }

        private void CarsTab(RectTransform body, SaveData d, Action<string> act)
        {
            var cars = GameData.Cars;
            for (int i = 0; i < cars.Length; i++)
            {
                var def = cars[i];
                int col = i % 3, row = i / 3;
                // 3 x 2 ızgara: her kart kendi hücresini doldurur (satırlar üst üste binmez)
                var card = UIKit.Rect(def.Id, body, new Vector2(col / 3f, 0.5f - row * 0.5f), new Vector2((col + 1) / 3f, 1f - row * 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -18f));
                bool owned = d.ownedCars.Contains(def.Id);
                bool current = d.currentCar == def.Id;
                UIKit.Panel(card, current ? new Color(0.3f, 0.26f, 0.05f, 0.95f) : Pal.PanelLight);
                Txt(card, def.Name, new Vector2(0.05f, 0.80f), new Vector2(0.95f, 0.97f), 34, Pal.Yellow, TextAnchor.MiddleLeft, FontStyle.Bold);
                Txt(card, def.Desc, new Vector2(0.05f, 0.61f), new Vector2(0.95f, 0.80f), 22, Pal.TextDim);
                string stats = "Güç: " + Bar(def.Torque / 2750f) + "\nHız: " + Bar(def.TopSpeedKmh / 225f) + "  " + (int)def.TopSpeedKmh + " km/s\nKonfor: " + Bar(0.2f + def.Comfort) +
                               "\n" + (def.Electric ? "Elektrikli" : (def.FuelPer100Km.ToString("0.0") + " L/100 km")) + (def.Rwd ? " • Arkadan itiş" : "");
                Txt(card, stats, new Vector2(0.05f, 0.25f), new Vector2(0.95f, 0.61f), 22, Pal.Text);
                string label = current ? "KULLANIMDA" : owned ? "SEÇ" : "SATIN AL  " + Economy.Money(def.Price);
                var b = Btn(card, label, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(440f, 60f), current ? Pal.Button : (owned ? Pal.Blue : (d.money >= def.Price ? Pal.Green : new Color(0.3f, 0.3f, 0.33f))), Pal.Text,
                    () => act(def.Id), 28);
                b.interactable = !current;
            }
        }

        private static string Bar(float f)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(f * 10f), 1, 10);
            return "<color=#FFD21A>" + new string('|', n) + "</color><color=#555555>" + new string('|', 10 - n) + "</color>";
        }

        private void UpgradesTab(RectTransform body, SaveData d, Action<UpgradeId> act)
        {
            var cs = d.Current;
            var def = GameData.Car(d.currentCar);
            Txt(body, "Araç: " + def.Name + "   (hasar %" + Mathf.RoundToInt(cs.damage * 100f) + ")", new Vector2(0f, 0.9f), new Vector2(1f, 1f), 30, Pal.TextDim, TextAnchor.MiddleLeft);
            var ups = GameData.Upgrades;
            for (int i = 0; i < ups.Length; i++)
            {
                var u = ups[i];
                int lvl = cs.Level(u.Id);
                int cost = GameData.UpgradeCost(u.Id, lvl);
                float y0 = 0.88f - (i + 1) * 0.145f;
                var row = UIKit.Rect(u.Name, body, new Vector2(0f, y0), new Vector2(1f, y0 + 0.13f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                UIKit.Panel(row, Pal.PanelLight);
                Txt(row, u.Name, new Vector2(0.02f, 0f), new Vector2(0.22f, 1f), 36, Pal.Yellow, TextAnchor.MiddleLeft, FontStyle.Bold);
                Txt(row, u.Desc, new Vector2(0.22f, 0f), new Vector2(0.52f, 1f), 26, Pal.TextDim, TextAnchor.MiddleLeft);
                string pips = "";
                for (int k = 0; k < u.MaxLevel; k++) pips += k < lvl ? "<color=#FFD21A>■</color> " : "<color=#444444>■</color> ";
                Txt(row, "Seviye " + lvl + "/" + u.MaxLevel + "   " + pips, new Vector2(0.52f, 0f), new Vector2(0.78f, 1f), 28, Pal.Text, TextAnchor.MiddleLeft);
                var id = u.Id;
                var b = Btn(row, cost < 0 ? "MAKS" : Economy.Money(cost), new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(330f, 70f),
                    cost < 0 ? Pal.Button : (d.money >= cost ? Pal.Green : new Color(0.3f, 0.3f, 0.33f)), Pal.Text, () => act(id), 30);
                b.interactable = cost >= 0;
            }
        }

        private void CitiesTab(RectTransform body, SaveData d, Action<string> act)
        {
            var cities = GameData.Cities;
            for (int i = 0; i < cities.Length; i++)
            {
                var c = cities[i];
                bool open = d.unlockedCities.Contains(c.Id);
                bool here = d.currentCity == c.Id;
                float x0 = i / (float)cities.Length;
                var card = UIKit.Rect(c.Id, body, new Vector2(x0, 0.05f), new Vector2(x0 + 1f / cities.Length, 0.98f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, 0f));
                UIKit.Panel(card, here ? new Color(0.3f, 0.26f, 0.05f, 0.95f) : Pal.PanelLight);
                Txt(card, c.PlateCode, new Vector2(0.05f, 0.80f), new Vector2(0.95f, 0.98f), 70, open ? Pal.Yellow : Pal.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
                Txt(card, c.Name, new Vector2(0.05f, 0.68f), new Vector2(0.95f, 0.80f), 42, Pal.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
                Txt(card, c.Tagline + "\n\nÜcret çarpanı: x" + c.FareMultiplier.ToString("0.00") + "\nŞehir: " + c.BlocksX + "x" + c.BlocksZ + " mahalle" + (c.Coastal ? "\nSahil şehri" : ""),
                    new Vector2(0.07f, 0.2f), new Vector2(0.93f, 0.66f), 24, Pal.TextDim, TextAnchor.UpperCenter);
                string label = here ? "BURADASIN" : open ? "GİT" : "AÇ  " + Economy.Money(c.UnlockPrice);
                var id = c.Id;
                var b = Btn(card, label, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(300f, 70f), here ? Pal.Button : (open ? Pal.Blue : (d.money >= c.UnlockPrice ? Pal.Green : new Color(0.3f, 0.3f, 0.33f))), Pal.Text, () => act(id), 28);
                b.interactable = !here;
            }
        }

        // ------------------------------------------------------------------ tamirhane / benzinlik
        public void Repair(SaveData d, float cost, Action repair, Action onClose)
        {
            var c = Modal("TAMİRHANE", new Vector2(980f, 620f), true, onClose);
            var cs = d.Current;
            Txt(c, "Araç: " + GameData.Car(cs.id).Name + "\nHasar: %" + Mathf.RoundToInt(cs.damage * 100f) +
                   "\nTamir ücreti: " + Economy.Money(cost) + "\n\nHasar arttıkça motor gücü düşer ve yolcular huzursuz olur.\nAraç %100 hasarda çekiciyle buraya getirilir.",
                new Vector2(0.04f, 0.3f), new Vector2(0.96f, 1f), 32, Pal.Text);
            var b = Btn(c, cs.damage <= 0.001f ? "HASAR YOK" : "TAMİR ET  " + Economy.Money(cost), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(560f, 100f),
                cs.damage <= 0.001f ? Pal.Button : Pal.Green, Pal.Text, repair, 36);
            b.interactable = cs.damage > 0.001f;
        }

        public void Fuel(SaveData d, float liters, float capacity, bool electric, Action fill, Action add10, Action onClose)
        {
            var c = Modal(electric ? "ŞARJ İSTASYONU" : "AKARYAKIT", new Vector2(980f, 620f), true, onClose);
            float missing = Mathf.Max(0f, capacity - liters);
            float price = Economy.FuelCost(missing, electric);
            string unit = electric ? " kWh" : " L";
            Txt(c, "Depo: " + liters.ToString("0.0") + " / " + capacity.ToString("0") + unit + "\nBirim fiyat: " +
                   Economy.Money2(electric ? Economy.ElectricPricePerKwhEq : Economy.FuelPricePerL) + unit + "\nFulle: " + Economy.Money(price),
                new Vector2(0.04f, 0.35f), new Vector2(0.96f, 1f), 34, Pal.Text);
            var b1 = Btn(c, "DEPOYU DOLDUR", new Vector2(0.5f, 0f), new Vector2(-230f, 20f), new Vector2(420f, 100f), Pal.Green, Pal.Text, fill, 34);
            var b2 = Btn(c, "+10" + unit, new Vector2(0.5f, 0f), new Vector2(230f, 20f), new Vector2(380f, 100f), Pal.Blue, Pal.Text, add10, 34);
            b1.interactable = missing > 0.1f;
            b2.interactable = missing > 0.1f;
        }

        // ------------------------------------------------------------------ ayarlar
        public void Settings(Core.Settings s, Action changed, Action resetSave, Action onClose)
        {
            var c = Modal("AYARLAR", new Vector2(1200f, 860f), true, onClose);
            string[] q = { "DÜŞÜK", "ORTA", "YÜKSEK" };
            Txt(c, "Grafik kalitesi", new Vector2(0f, 0.85f), new Vector2(0.4f, 1f), 34, Pal.Text, TextAnchor.MiddleLeft);
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                Btn(c, q[i], new Vector2(0f, 1f), new Vector2(520f + i * 220f, -40f), new Vector2(200f, 76f), s.quality == i ? Pal.Yellow : Pal.Button, s.quality == i ? Pal.Ink : Pal.Text,
                    () => { s.quality = k; changed(); Settings(s, changed, resetSave, onClose); }, 28);
            }
            Txt(c, "Direksiyon", new Vector2(0f, 0.68f), new Vector2(0.4f, 0.83f), 34, Pal.Text, TextAnchor.MiddleLeft);
            string[] st = { "BUTONLAR", "EĞİM" };
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                Btn(c, st[i], new Vector2(0f, 1f), new Vector2(520f + i * 220f, -180f), new Vector2(200f, 76f), s.steering == i ? Pal.Yellow : Pal.Button, s.steering == i ? Pal.Ink : Pal.Text,
                    () => { s.steering = k; changed(); Settings(s, changed, resetSave, onClose); }, 26);
            }
            Txt(c, "Ses: %" + Mathf.RoundToInt(s.volume * 100f), new Vector2(0f, 0.51f), new Vector2(0.4f, 0.66f), 34, Pal.Text, TextAnchor.MiddleLeft);
            Btn(c, "-", new Vector2(0f, 1f), new Vector2(520f, -320f), new Vector2(120f, 76f), Pal.Button, Pal.Text, () => { s.volume = Mathf.Clamp01(s.volume - 0.1f); changed(); Settings(s, changed, resetSave, onClose); }, 40);
            Btn(c, "+", new Vector2(0f, 1f), new Vector2(660f, -320f), new Vector2(120f, 76f), Pal.Button, Pal.Text, () => { s.volume = Mathf.Clamp01(s.volume + 0.1f); changed(); Settings(s, changed, resetSave, onClose); }, 40);
            Txt(c, "Direksiyon hassasiyeti: " + s.steerSensitivity.ToString("0.0"), new Vector2(0f, 0.34f), new Vector2(0.5f, 0.49f), 34, Pal.Text, TextAnchor.MiddleLeft);
            Btn(c, "-", new Vector2(0f, 1f), new Vector2(520f + 120f, -460f), new Vector2(120f, 76f), Pal.Button, Pal.Text, () => { s.steerSensitivity = Mathf.Clamp(s.steerSensitivity - 0.1f, 0.5f, 2f); changed(); Settings(s, changed, resetSave, onClose); }, 40);
            Btn(c, "+", new Vector2(0f, 1f), new Vector2(660f + 120f, -460f), new Vector2(120f, 76f), Pal.Button, Pal.Text, () => { s.steerSensitivity = Mathf.Clamp(s.steerSensitivity + 0.1f, 0.5f, 2f); changed(); Settings(s, changed, resetSave, onClose); }, 40);
            Btn(c, "KAYDI SİL", new Vector2(0f, 0f), new Vector2(170f, 20f), new Vector2(300f, 76f), Pal.Red, Pal.Text, () => Confirm("Tüm ilerleme silinsin mi?", resetSave, () => Settings(s, changed, resetSave, onClose)), 26);
            Txt(c, "Klavye: WASD/oklar, Boşluk el freni, C kamera, H korna, L far, E eylem, R kurtar, Esc menü", new Vector2(0.27f, 0f), new Vector2(1f, 0.12f), 22, Pal.TextDim, TextAnchor.MiddleRight);
        }

        public void Confirm(string text, Action yes, Action no)
        {
            var c = Modal("EMİN MİSİN?", new Vector2(900f, 460f), false);
            Txt(c, text, new Vector2(0f, 0.4f), new Vector2(1f, 1f), 36, Pal.Text, TextAnchor.MiddleCenter);
            Btn(c, "EVET", new Vector2(0.5f, 0f), new Vector2(-200f, 20f), new Vector2(340f, 90f), Pal.Red, Pal.Text, () => { Close(); yes(); }, 34);
            Btn(c, "VAZGEÇ", new Vector2(0.5f, 0f), new Vector2(200f, 20f), new Vector2(340f, 90f), Pal.Button, Pal.Text, () => { Close(); if (no != null) no(); }, 34);
        }

        public void Message(string title, string text, Action ok)
        {
            var c = Modal(title, new Vector2(1000f, 560f), false);
            Txt(c, text, new Vector2(0f, 0.3f), new Vector2(1f, 1f), 34, Pal.Text, TextAnchor.MiddleCenter);
            Btn(c, "TAMAM", new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(360f, 90f), Pal.Yellow, Pal.Ink, () => { Close(); if (ok != null) ok(); }, 36);
        }
    }
}
