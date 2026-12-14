using System;

namespace Taksi.Core
{
    /// <summary>Satın alınabilir taksi.</summary>
    public sealed class CarDef
    {
        public string Id;            // model kimliği (baker ile aynı: serce, marti, ...)
        public string Name;
        public string Desc;
        public int Price;
        public float Mass;           // kg
        public float Torque;         // tekerlekteki taban tork (Nm, toplam)
        public float TopSpeedKmh;
        public float Grip;           // lastik tutuşu çarpanı
        public float Brake;          // fren torku (Nm)
        public float FuelCapacity;   // litre
        public float FuelPer100Km;   // litre
        public float Comfort;        // 0..1 bahşiş etkisi
        public int Seats;            // arka koltuk sayısı
        public bool Electric;
        public bool Rwd;
    }

    /// <summary>İl tanımı: plan, ücret çarpanı, yer adları.</summary>
    public sealed class CityDef
    {
        public string Id;
        public string Name;
        public string PlateCode;
        public int Seed;
        public int BlocksX, BlocksZ;
        public int UnlockPrice;
        public float FareMultiplier;
        public bool Coastal;
        public int CoastSide;
        public int Landmark;           // 0 cami, 1 saat kulesi
        public bool Palms;
        public string[] Districts;
        public string MosqueName, SquareName, MallName, HospitalName, BusStationName;
        public string Tagline;
    }

    public enum UpgradeId { Engine = 0, Brakes = 1, Tires = 2, Suspension = 3, Comfort = 4, FuelTank = 5 }

    public sealed class UpgradeDef
    {
        public UpgradeId Id;
        public string Name;
        public string Desc;
        public int MaxLevel;
        public int BaseCost;
        public float CostGrowth;
    }

    public enum PassengerType { Normal = 0, Hurry = 1, Tourist = 2, Elderly = 3, Business = 4 }

    public static class GameData
    {
        public const int StartMoney = 750;

        public static readonly CarDef[] Cars =
        {
            new CarDef { Id = "serce", Name = "Serçe 1.2", Desc = "Küçük, ekonomik hatchback. Şehir içi için ideal.", Price = 0,
                Mass = 1080f, Torque = 1350f, TopSpeedKmh = 155f, Grip = 1.0f, Brake = 2200f, FuelCapacity = 40f, FuelPer100Km = 6.2f, Comfort = 0.0f, Seats = 3 },
            new CarDef { Id = "marti", Name = "Martı 1.4 Sedan", Desc = "Türkiye'nin klasik sarı taksisi. Geniş bagaj, rahat koltuk.", Price = 18000,
                Mass = 1220f, Torque = 1650f, TopSpeedKmh = 175f, Grip = 1.05f, Brake = 2500f, FuelCapacity = 45f, FuelPer100Km = 6.8f, Comfort = 0.15f, Seats = 3 },
            new CarDef { Id = "pelikan", Name = "Pelikan Panelvan", Desc = "Yüksek tavanlı, ferah. Yolcular bu araca bayılır.", Price = 32000,
                Mass = 1420f, Torque = 1850f, TopSpeedKmh = 160f, Grip = 0.98f, Brake = 2700f, FuelCapacity = 55f, FuelPer100Km = 7.4f, Comfort = 0.3f, Seats = 3 },
            new CarDef { Id = "atmaca", Name = "Atmaca 1.6 Turbo", Desc = "Spor sedan. Hızlı ve çevik, acelesi olanların favorisi.", Price = 52000,
                Mass = 1300f, Torque = 2350f, TopSpeedKmh = 215f, Grip = 1.18f, Brake = 3100f, FuelCapacity = 50f, FuelPer100Km = 7.9f, Comfort = 0.2f, Seats = 3 },
            new CarDef { Id = "simsek", Name = "Şimşek EV", Desc = "Elektrikli crossover. Anında tork, ucuz şarj.", Price = 78000,
                Mass = 1650f, Torque = 2600f, TopSpeedKmh = 190f, Grip = 1.12f, Brake = 3200f, FuelCapacity = 60f, FuelPer100Km = 2.5f, Comfort = 0.35f, Seats = 3, Electric = true },
            new CarDef { Id = "albatros", Name = "Albatros Premium", Desc = "VIP taksi. Lüks iç mekan, en yüksek bahşişler.", Price = 125000,
                Mass = 1580f, Torque = 2750f, TopSpeedKmh = 225f, Grip = 1.2f, Brake = 3400f, FuelCapacity = 65f, FuelPer100Km = 8.5f, Comfort = 0.6f, Seats = 3, Rwd = true },
        };

        public static readonly CityDef[] Cities =
        {
            new CityDef { Id = "trabzon", Name = "Trabzon", PlateCode = "61", Seed = 6161, BlocksX = 5, BlocksZ = 4, UnlockPrice = 0, FareMultiplier = 1.0f,
                Coastal = true, CoastSide = 0, Landmark = 0, Districts = new[] { "Ortahisar", "Kaşüstü", "Boztepe", "Pelitli", "Soğuksu", "Çarşı", "Yalıncak" },
                MosqueName = "Gülbahar Hatun Camii", SquareName = "Meydan", MallName = "Forum AVM", HospitalName = "Devlet Hastanesi", BusStationName = "Trabzon Otogarı",
                Tagline = "Karadeniz'in incisi. İlk direksiyon burada!" },
            new CityDef { Id = "antalya", Name = "Antalya", PlateCode = "07", Seed = 707, BlocksX = 6, BlocksZ = 5, UnlockPrice = 30000, FareMultiplier = 1.25f,
                Coastal = true, CoastSide = 1, Landmark = 1, Palms = true, Districts = new[] { "Muratpaşa", "Konyaaltı", "Lara", "Kaleiçi", "Kepez", "Fener" },
                MosqueName = "Yivli Minare Camii", SquareName = "Saat Kulesi", MallName = "Terracity AVM", HospitalName = "Eğitim ve Araştırma Hastanesi", BusStationName = "Antalya Otogarı",
                Tagline = "Turistler bol, bahşişler cömert." },
            new CityDef { Id = "izmir", Name = "İzmir", PlateCode = "35", Seed = 3535, BlocksX = 6, BlocksZ = 6, UnlockPrice = 65000, FareMultiplier = 1.4f,
                Coastal = true, CoastSide = 2, Landmark = 1, Palms = true, Districts = new[] { "Konak", "Alsancak", "Karşıyaka", "Bornova", "Buca", "Göztepe", "Kemeraltı" },
                MosqueName = "Hisar Camii", SquareName = "Konak Saat Kulesi", MallName = "Agora AVM", HospitalName = "Atatürk Hastanesi", BusStationName = "İzmir Otogarı",
                Tagline = "Kordon boyunca gün batımında taksicilik." },
            new CityDef { Id = "ankara", Name = "Ankara", PlateCode = "06", Seed = 606, BlocksX = 7, BlocksZ = 7, UnlockPrice = 120000, FareMultiplier = 1.6f,
                Coastal = false, Landmark = 0, Districts = new[] { "Çankaya", "Kızılay", "Ulus", "Bahçelievler", "Keçiören", "Yenimahalle", "Etimesgut" },
                MosqueName = "Kocatepe Camii", SquareName = "Kızılay Meydanı", MallName = "Armada AVM", HospitalName = "Şehir Hastanesi", BusStationName = "AŞTİ Otogarı",
                Tagline = "Geniş bulvarlar, iş insanları, yoğun mesai." },
            new CityDef { Id = "istanbul", Name = "İstanbul", PlateCode = "34", Seed = 3434, BlocksX = 8, BlocksZ = 7, UnlockPrice = 250000, FareMultiplier = 1.9f,
                Coastal = true, CoastSide = 0, Landmark = 0, Districts = new[] { "Kadıköy", "Beşiktaş", "Fatih", "Üsküdar", "Şişli", "Beyoğlu", "Bakırköy", "Moda" },
                MosqueName = "Süleymaniye Camii", SquareName = "Taksim Meydanı", MallName = "Kanyon AVM", HospitalName = "Şehir Hastanesi", BusStationName = "Esenler Otogarı",
                Tagline = "Megakent. En yüksek ücretler, en zorlu trafik." },
        };

        public static readonly UpgradeDef[] Upgrades =
        {
            new UpgradeDef { Id = UpgradeId.Engine, Name = "Motor", Desc = "Daha fazla güç ve hız", MaxLevel = 5, BaseCost = 2500, CostGrowth = 1.7f },
            new UpgradeDef { Id = UpgradeId.Brakes, Name = "Fren", Desc = "Daha kısa duruş mesafesi", MaxLevel = 5, BaseCost = 1500, CostGrowth = 1.6f },
            new UpgradeDef { Id = UpgradeId.Tires, Name = "Lastik", Desc = "Virajlarda daha iyi tutuş", MaxLevel = 5, BaseCost = 1800, CostGrowth = 1.6f },
            new UpgradeDef { Id = UpgradeId.Suspension, Name = "Süspansiyon", Desc = "Daha az yalpalama, rahat yolculuk", MaxLevel = 5, BaseCost = 1600, CostGrowth = 1.6f },
            new UpgradeDef { Id = UpgradeId.Comfort, Name = "Konfor", Desc = "Klima, deri koltuk: daha çok bahşiş", MaxLevel = 5, BaseCost = 2000, CostGrowth = 1.75f },
            new UpgradeDef { Id = UpgradeId.FuelTank, Name = "Yakıt Deposu", Desc = "+8 litre depo", MaxLevel = 3, BaseCost = 1200, CostGrowth = 1.8f },
        };

        public static CarDef Car(string id)
        {
            foreach (var c in Cars) if (c.Id == id) return c;
            return Cars[0];
        }

        public static int CarIndex(string id)
        {
            for (int i = 0; i < Cars.Length; i++) if (Cars[i].Id == id) return i;
            return 0;
        }

        public static CityDef City(string id)
        {
            foreach (var c in Cities) if (c.Id == id) return c;
            return Cities[0];
        }

        public static UpgradeDef Upgrade(UpgradeId id) => Upgrades[(int)id];

        public static int UpgradeCost(UpgradeId id, int currentLevel)
        {
            var u = Upgrade(id);
            if (currentLevel >= u.MaxLevel) return -1;
            return (int)Math.Round(u.BaseCost * Math.Pow(u.CostGrowth, currentLevel) / 50.0) * 50;
        }

        public static string PassengerTypeName(PassengerType t)
        {
            switch (t)
            {
                case PassengerType.Hurry: return "Acelesi var";
                case PassengerType.Tourist: return "Turist";
                case PassengerType.Elderly: return "Yaşlı yolcu";
                case PassengerType.Business: return "İş insanı";
                default: return "Yolcu";
            }
        }

        public static readonly string[] FirstNames =
        {
            "Ayşe", "Fatma", "Zeynep", "Elif", "Emine", "Hatice", "Merve", "Esra", "Selin", "Derya", "Gül", "Özlem",
            "Mehmet", "Ahmet", "Mustafa", "Ali", "Hüseyin", "Murat", "Emre", "Burak", "Hasan", "Kemal", "Osman", "Can",
        };

        public static readonly string[] Surnames = { "Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Aydın", "Öztürk", "Arslan", "Doğan", "Kılıç", "Koç" };
    }

    public static class Names
    {
        public static readonly string[] Avenues =
        {
            "Atatürk Bulvarı", "Cumhuriyet Caddesi", "İstiklal Caddesi", "Gazi Caddesi", "Millet Caddesi", "Hürriyet Caddesi",
            "Fevzi Paşa Caddesi", "İnönü Caddesi", "Barış Caddesi", "Sahil Yolu", "Kanuni Bulvarı", "Zafer Caddesi",
        };

        public static readonly string[] Streets =
        {
            "Lale", "Gül", "Menekşe", "Papatya", "Zambak", "Sümbül", "Çınar", "Ihlamur", "Akasya", "Manolya", "Nergis",
            "Karanfil", "Leylak", "Defne", "Erguvan", "Söğüt", "Kavak", "Meşe", "Çamlık", "Selvi", "Ardıç", "Fındık",
            "Hamsi", "Kiraz", "Ceviz", "Nar", "Zeytin", "Badem", "Dut", "Ayva",
        };
    }
}
