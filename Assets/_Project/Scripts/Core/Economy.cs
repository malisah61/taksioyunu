using System;

namespace Taksi.Core
{
    /// <summary>Taksimetre ve ödeme hesapları. Tüm tutarlar TL (float), ekranda kuruşa yuvarlanır.</summary>
    public static class Economy
    {
        public const float OpeningFare = 45f;     // açılış
        public const float PerKm = 32f;           // km başı
        public const float PerWaitMinute = 9f;    // trafikte bekleme dakikası
        public const float MinFare = 120f;        // indi-bindi
        public const float FuelPricePerL = 44.9f;
        public const float ElectricPricePerKwhEq = 12f;
        public const float TowFee = 900f;
        public const float RepairPerPercent = 38f;

        /// <summary>Türkçe biçim: 12.345 TL (kültür verisine bağımlı değil; IL2CPP güvenli, her yazı tipinde var).</summary>
        public static string Money(float tl) => Group((long)Math.Round(tl)) + " TL";

        /// <summary>12.345,67 TL</summary>
        public static string Money2(float tl)
        {
            long kurus = (long)Math.Round(Math.Abs(tl) * 100.0);
            string s = Group(kurus / 100) + "," + (kurus % 100).ToString("00");
            return (tl < 0 ? "-" : "") + s + " TL";
        }

        public static string Group(long v)
        {
            bool neg = v < 0;
            ulong u = (ulong)(neg ? -v : v);
            string digits = u.ToString();
            var sb = new System.Text.StringBuilder();
            int first = digits.Length % 3;
            if (first == 0) first = 3;
            sb.Append(digits, 0, first);
            for (int i = first; i < digits.Length; i += 3)
            {
                sb.Append('.');
                sb.Append(digits, i, 3);
            }
            return (neg ? "-" : "") + sb.ToString();
        }

        public static string Km(float meters) => meters < 1000f ? ((int)meters) + " m" : (meters / 1000f).ToString("0.0").Replace('.', ',') + " km";

        /// <summary>Yolculuk sırasında taksimetrenin gösterdiği ücret.</summary>
        public static float Meter(float meters, float waitSeconds, float cityMultiplier)
        {
            float f = OpeningFare + PerKm * (meters / 1000f) + PerWaitMinute * (waitSeconds / 60f);
            return f * cityMultiplier;
        }

        public static float FinalFare(float meter, float cityMultiplier) => Math.Max(meter, MinFare * cityMultiplier);

        /// <summary>Memnuniyet 0..100, konfor 0..1 (araç + yükseltme). Bahşiş oranı 0..0.35.</summary>
        public static float TipRate(float mood, float comfort, PassengerType type)
        {
            float m = MathF2.Clamp01((mood - 55f) / 45f);
            float baseRate = 0.22f * m + 0.10f * MathF2.Clamp01(comfort) * m;
            if (type == PassengerType.Tourist) baseRate *= 1.4f;
            if (type == PassengerType.Business) baseRate *= 1.2f;
            return MathF2.Clamp(baseRate, 0f, 0.35f);
        }

        /// <summary>1-5 yıldız.</summary>
        public static int Stars(float mood)
        {
            if (mood >= 90f) return 5;
            if (mood >= 72f) return 4;
            if (mood >= 50f) return 3;
            if (mood >= 25f) return 2;
            return 1;
        }

        public static float RepairCost(float damage01, CarDef car)
        {
            float valueFactor = 1f + car.Price / 100000f;
            return (float)Math.Round(damage01 * 100f * RepairPerPercent * valueFactor / 10.0) * 10f;
        }

        public static float FuelCost(float liters, bool electric) => liters * (electric ? ElectricPricePerKwhEq : FuelPricePerL);
    }

    /// <summary>Bir yolculuğun anlık durumu ve memnuniyet modeli (Unity'siz test edilir).</summary>
    public sealed class RideState
    {
        public PassengerType Type;
        public string PassengerName;
        public string Destination;
        public float Meters;
        public float WaitSeconds;
        public float Seconds;
        public float Mood = 100f;
        public float ExpectedSeconds;      // acelesi olan yolcular için süre
        public float CityMultiplier = 1f;
        public int Crashes;

        public float Fare => Economy.Meter(Meters, WaitSeconds, CityMultiplier);

        public void Tick(float dt, float speedMps, float speedLimitMps, float accel, bool onSidewalk)
        {
            Seconds += dt;
            Meters += speedMps * dt;
            if (speedMps < 1.5f) WaitSeconds += dt;
            float over = speedMps - speedLimitMps;
            float speedPenalty = Type == PassengerType.Hurry ? 0.25f : (Type == PassengerType.Elderly ? 2.0f : 0.9f);
            if (over > 3f) Mood -= speedPenalty * (over / 6f) * dt;
            if (Math.Abs(accel) > 6.5f) Mood -= (Type == PassengerType.Elderly ? 6f : 2.5f) * dt;
            if (onSidewalk) Mood -= 6f * dt;
            if (Type == PassengerType.Hurry && ExpectedSeconds > 0f && Seconds > ExpectedSeconds) Mood -= 2.2f * dt;
            if (Type == PassengerType.Tourist && speedMps > 1f && speedMps < speedLimitMps * 0.8f) Mood += 0.4f * dt;
            Mood = MathF2.Clamp(Mood, 0f, 100f);
        }

        /// <summary>Çarpışma: darbe büyüklüğü (m/s cinsinden hız değişimi).</summary>
        public void Crash(float deltaV)
        {
            if (deltaV < 1.2f) return;
            Crashes++;
            float k = Type == PassengerType.Elderly ? 9f : (Type == PassengerType.Hurry ? 4f : 6f);
            Mood = MathF2.Clamp(Mood - k * Math.Min(deltaV, 8f), 0f, 100f);
        }

        public float HurryBonus()
        {
            if (Type != PassengerType.Hurry || ExpectedSeconds <= 0f) return 0f;
            float left = ExpectedSeconds - Seconds;
            return left > 0f ? Math.Min(left, 60f) * 2.5f * CityMultiplier : 0f;
        }
    }

    public struct RideResult
    {
        public float Fare;
        public float Tip;
        public float Bonus;
        public int Stars;
        public bool Aborted;
        public float Total => Fare + Tip + Bonus;
    }

    public static class RideMath
    {
        public static RideResult Finish(RideState r, float comfort, bool aborted)
        {
            var res = new RideResult();
            float fare = Economy.FinalFare(r.Fare, r.CityMultiplier);
            res.Aborted = aborted;
            if (aborted)
            {
                res.Fare = (float)Math.Round(fare * 0.5f);
                res.Stars = 1;
                return res;
            }
            res.Fare = (float)Math.Round(fare);
            res.Tip = (float)Math.Round(fare * Economy.TipRate(r.Mood, comfort, r.Type));
            res.Bonus = (float)Math.Round(r.HurryBonus());
            res.Stars = Economy.Stars(r.Mood);
            return res;
        }

        /// <summary>Acelesi olan yolcu için beklenen süre: ortalama 9 m/s + 20 sn tolerans.</summary>
        public static float ExpectedSeconds(float routeMeters) => routeMeters / 9f + 20f;
    }
}
