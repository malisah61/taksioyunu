using System;
using System.Collections.Generic;

namespace Taksi.Core
{
    /// <summary>JsonUtility uyumlu kayıt (sadece public alanlar, Dictionary yok).</summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public float money = GameData.StartMoney;
        public string currentCar = "serce";
        public string currentCity = "trabzon";
        public List<string> ownedCars = new List<string>();
        public List<string> unlockedCities = new List<string>();
        public List<CarState> cars = new List<CarState>();
        public Stats stats = new Stats();
        public Settings settings = new Settings();
        public Career career = new Career();
        public int day = 1;                   // oyun günü (günlük görevler)
        public float timeOfDay = 0.30f;       // 0..1 (0.25 = sabah 06:00 sonrası)
        public bool tutorialDone;

        public static SaveData CreateNew()
        {
            var d = new SaveData();
            d.ownedCars.Add("serce");
            d.unlockedCities.Add("trabzon");
            d.cars.Add(CarState.Create("serce"));
            return d;
        }

        public CarState Car(string id)
        {
            foreach (var c in cars) if (c.id == id) return c;
            var n = CarState.Create(id);
            cars.Add(n);
            return n;
        }

        public CarState Current => Car(currentCar);
    }

    [Serializable]
    public sealed class CarState
    {
        public string id;
        public int[] upgrades = new int[6];
        public float damage;       // 0..1
        public float fuel = -1f;   // litre, -1 = dolu başla
        public int paint;          // ileride: renk seçimi

        public static CarState Create(string id) => new CarState { id = id, upgrades = new int[6], damage = 0f, fuel = -1f };

        public int Level(UpgradeId u)
        {
            if (upgrades == null || upgrades.Length < 6) upgrades = Resize(upgrades, 6);
            return upgrades[(int)u];
        }

        private static int[] Resize(int[] a, int n)
        {
            var r = new int[n];
            if (a != null) Array.Copy(a, r, Math.Min(a.Length, n));
            return r;
        }

        public void SetLevel(UpgradeId u, int lvl)
        {
            if (upgrades == null || upgrades.Length < 6) upgrades = Resize(upgrades, 6);
            upgrades[(int)u] = lvl;
        }
    }

    [Serializable]
    public sealed class Stats
    {
        public int rides;
        public float earned;
        public float tips;
        public float distanceKm;
        public int fiveStars;
        public float bestFare;
        public int crashes;
    }

    [Serializable]
    public sealed class Settings
    {
        public int quality = 1;        // 0 düşük, 1 orta, 2 yüksek
        public int steering = 0;       // 0 butonlar, 1 eğim (ivmeölçer)
        public float volume = 0.8f;
        public int camera = 0;         // 0 dış, 1 iç
        public bool autoLights = true;
        public float steerSensitivity = 1f;
    }

    public static class SaveMigrator
    {
        public static SaveData Migrate(SaveData d)
        {
            if (d == null) return SaveData.CreateNew();
            if (d.ownedCars == null) d.ownedCars = new List<string>();
            if (d.unlockedCities == null) d.unlockedCities = new List<string>();
            if (d.cars == null) d.cars = new List<CarState>();
            if (d.stats == null) d.stats = new Stats();
            if (d.settings == null) d.settings = new Settings();
            if (d.career == null) d.career = new Career();
            d.career.Fix();
            if (d.day < 1) d.day = 1;
            if (!d.ownedCars.Contains("serce")) d.ownedCars.Insert(0, "serce");
            if (!d.unlockedCities.Contains("trabzon")) d.unlockedCities.Insert(0, "trabzon");
            if (!d.ownedCars.Contains(d.currentCar)) d.currentCar = d.ownedCars[0];
            if (!d.unlockedCities.Contains(d.currentCity)) d.currentCity = d.unlockedCities[0];
            foreach (var id in d.ownedCars) d.Car(id);
            if (float.IsNaN(d.money) || float.IsInfinity(d.money)) d.money = GameData.StartMoney;
            d.version = SaveData.CurrentVersion;
            return d;
        }
    }

    /// <summary>Satın alma / yükseltme / tamir / yakıt işlemleri. Başarısızsa false ve sebep.</summary>
    public static class Shop
    {
        public static bool BuyCar(SaveData d, string id, out string msg)
        {
            var def = GameData.Car(id);
            if (d.ownedCars.Contains(id)) { msg = "Bu araç zaten senin."; return false; }
            if (d.money < def.Price) { msg = "Yetersiz bakiye: " + Economy.Money(def.Price - d.money) + " eksik."; return false; }
            d.money -= def.Price;
            d.ownedCars.Add(id);
            d.Car(id);
            d.currentCar = id;
            msg = def.Name + " satın alındı!";
            return true;
        }

        public static bool SelectCar(SaveData d, string id)
        {
            if (!d.ownedCars.Contains(id)) return false;
            d.currentCar = id;
            return true;
        }

        public static bool BuyUpgrade(SaveData d, UpgradeId u, out string msg)
        {
            var cs = d.Current;
            int lvl = cs.Level(u);
            int cost = GameData.UpgradeCost(u, lvl);
            if (cost < 0) { msg = "Bu yükseltme en üst seviyede."; return false; }
            if (d.money < cost) { msg = "Yetersiz bakiye."; return false; }
            d.money -= cost;
            cs.SetLevel(u, lvl + 1);
            msg = GameData.Upgrade(u).Name + " seviye " + (lvl + 1) + "!";
            return true;
        }

        public static bool UnlockCity(SaveData d, string id, out string msg)
        {
            var c = GameData.City(id);
            if (d.unlockedCities.Contains(id)) { msg = "Bu il zaten açık."; return false; }
            if (d.money < c.UnlockPrice) { msg = "Yetersiz bakiye: " + Economy.Money(c.UnlockPrice - d.money) + " eksik."; return false; }
            d.money -= c.UnlockPrice;
            d.unlockedCities.Add(id);
            msg = c.Name + " açıldı! Taksi plakan: " + c.PlateCode + " T";
            return true;
        }

        public static bool Repair(SaveData d, out float cost, out string msg)
        {
            var cs = d.Current;
            cost = Economy.RepairCost(cs.damage, GameData.Car(cs.id));
            if (cs.damage <= 0.001f) { msg = "Araçta hasar yok."; return false; }
            if (d.money < cost) { msg = "Yetersiz bakiye."; return false; }
            d.money -= cost;
            cs.damage = 0f;
            msg = "Araç tamir edildi.";
            return true;
        }

        public static float TankCapacity(SaveData d)
        {
            var def = GameData.Car(d.currentCar);
            return def.FuelCapacity + 8f * d.Current.Level(UpgradeId.FuelTank);
        }

        public static bool Refuel(SaveData d, float liters, out float cost, out string msg)
        {
            var def = GameData.Car(d.currentCar);
            var cs = d.Current;
            float cap = TankCapacity(d);
            float cur = cs.fuel < 0f ? cap : cs.fuel;
            liters = Math.Min(liters, cap - cur);
            if (liters <= 0.05f) { cost = 0f; msg = "Depo zaten dolu."; return false; }
            cost = (float)Math.Round(Economy.FuelCost(liters, def.Electric));
            if (d.money < cost)
            {
                // parası yettiği kadar
                float can = d.money / (def.Electric ? Economy.ElectricPricePerKwhEq : Economy.FuelPricePerL);
                if (can < 0.5f) { msg = "Yetersiz bakiye."; return false; }
                liters = can;
                cost = (float)Math.Floor(Economy.FuelCost(liters, def.Electric));
            }
            d.money -= cost;
            cs.fuel = cur + liters;
            msg = (def.Electric ? "Şarj edildi: " : "Yakıt alındı: ") + liters.ToString("0.0") + (def.Electric ? " kWh" : " L");
            return true;
        }
    }
}
