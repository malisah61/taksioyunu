using System;
using System.Collections.Generic;

namespace Taksi.Core
{
    /// <summary>Şoför yetenekleri (her biri 0..5).</summary>
    public enum SkillId { Sohbet = 0, YolBilgisi = 1, Ekonomi = 2, Dayaniklilik = 3, UstaSofor = 4 }

    public sealed class SkillDef
    {
        public SkillId Id;
        public string Name, Desc;
        public const int MaxLevel = 5;
    }

    /// <summary>Günlük görev türleri.</summary>
    public enum MissionKind { Rides = 0, Kilometers = 1, FiveStars = 2, Elderly = 3, HurryOnTime = 4, Earn = 5, CleanRides = 6 }

    [Serializable]
    public sealed class Mission
    {
        public int kind;
        public int target;
        public int progress;
        public int reward;
        public int xp;
        public bool done;
    }

    /// <summary>Şoför kariyeri (kayda yazılır): seviye, tecrübe, yetenekler, yorgunluk, ceza, günlük görevler.</summary>
    [Serializable]
    public sealed class Career
    {
        public int level = 1;
        public int xp;
        public int skillPoints;
        public int[] skills = new int[5];
        public float fatigue;          // 0..100
        public int penaltyPoints;      // trafik ceza puanı
        public float finesPaid;
        public int missionDay = -1;
        public List<Mission> missions = new List<Mission>();
        public int totalRides;
        public int cleanStreak;        // kazasız ve kural ihlalsiz art arda yolculuk

        public int Skill(SkillId s)
        {
            if (skills == null || skills.Length < 5) skills = Resize(skills, 5);
            return skills[(int)s];
        }

        public void Fix()
        {
            if (level < 1) level = 1;
            if (xp < 0) xp = 0;
            if (skills == null || skills.Length < 5) skills = Resize(skills, 5);
            if (missions == null) missions = new List<Mission>();
            if (float.IsNaN(fatigue)) fatigue = 0f;
            fatigue = Math.Max(0f, Math.Min(100f, fatigue));
        }

        private static int[] Resize(int[] a, int n)
        {
            var r = new int[n];
            if (a != null) Array.Copy(a, r, Math.Min(a.Length, n));
            return r;
        }
    }

    /// <summary>Yolculuk sonrası kariyer güncellemesi için özet.</summary>
    public struct RideSummary
    {
        public float Meters;
        public int Stars;
        public bool Aborted;
        public PassengerType Type;
        public bool OnTime;          // acelesi olan yolcu zamanında ulaştı mı
        public float Earned;
        public bool Clean;           // kaza/ceza yok
    }

    public static class CareerLogic
    {
        public static readonly SkillDef[] Skills =
        {
            new SkillDef { Id = SkillId.Sohbet, Name = "Sohbet", Desc = "Bahşiş +%8, yolcu sabrı +%5 (seviye başına)" },
            new SkillDef { Id = SkillId.YolBilgisi, Name = "Yol Bilgisi", Desc = "Taksimetre kazancı +%4 (seviye başına)" },
            new SkillDef { Id = SkillId.Ekonomi, Name = "Ekonomik Sürüş", Desc = "Yakıt tüketimi -%6 (seviye başına)" },
            new SkillDef { Id = SkillId.Dayaniklilik, Name = "Dayanıklılık", Desc = "Yorgunluk %12 daha yavaş birikir" },
            new SkillDef { Id = SkillId.UstaSofor, Name = "Usta Şoför", Desc = "Kazalarda hasar -%8, konfor +" },
        };

        public const int MaxLevel = 50;

        /// <summary>Bir sonraki seviyeye gereken tecrübe.</summary>
        public static int XpToNext(int level)
        {
            int l = Math.Max(1, level) - 1;
            return 100 + l * 70 + l * l * 8;
        }

        /// <summary>Tecrübe ekler; kazanılan seviye sayısını döndürür (her seviye 1 yetenek puanı).</summary>
        public static int AddXp(Career c, int amount)
        {
            if (amount <= 0) return 0;
            c.xp += amount;
            int gained = 0;
            while (c.level < MaxLevel && c.xp >= XpToNext(c.level))
            {
                c.xp -= XpToNext(c.level);
                c.level++;
                c.skillPoints++;
                gained++;
            }
            if (c.level >= MaxLevel) c.xp = Math.Min(c.xp, XpToNext(c.level));
            return gained;
        }

        /// <summary>Yolculuktan tecrübe: mesafe + yıldız + temiz sürüş.</summary>
        public static int RideXp(in RideSummary r)
        {
            if (r.Aborted) return 3;
            int xp = 12 + (int)Math.Round(r.Meters / 1000f * 9f) + r.Stars * 5;
            if (r.Clean) xp += 6;
            if (r.Type == PassengerType.Hurry && r.OnTime) xp += 10;
            return xp;
        }

        public static bool BuySkill(Career c, SkillId s, out string msg)
        {
            int lv = c.Skill(s);
            if (lv >= SkillDef.MaxLevel) { msg = "Bu yetenek en üst seviyede."; return false; }
            if (c.skillPoints <= 0) { msg = "Yetenek puanın yok. Yolculuk yaparak seviye atla."; return false; }
            c.skills[(int)s] = lv + 1;
            c.skillPoints--;
            msg = Skills[(int)s].Name + " seviye " + (lv + 1);
            return true;
        }

        // ---------------------------------------------------------------- yetenek etkileri
        public static float TipMultiplier(Career c) => 1f + 0.08f * c.Skill(SkillId.Sohbet);
        public static float PatienceMultiplier(Career c) => 1f - 0.05f * c.Skill(SkillId.Sohbet);
        public static float FareMultiplier(Career c) => 1f + 0.04f * c.Skill(SkillId.YolBilgisi);
        public static float FuelMultiplier(Career c) => 1f - 0.06f * c.Skill(SkillId.Ekonomi);
        public static float FatigueMultiplier(Career c) => 1f - 0.12f * c.Skill(SkillId.Dayaniklilik);
        public static float DamageMultiplier(Career c) => 1f - 0.08f * c.Skill(SkillId.UstaSofor);

        // ---------------------------------------------------------------- yorgunluk
        /// <summary>Sürerken yorgunluk artar (yaklaşık 70 dakikada dolar), dururken yavaşça azalır.</summary>
        public static void TickFatigue(Career c, float dt, bool driving)
        {
            if (driving) c.fatigue += dt * 0.024f * FatigueMultiplier(c);
            else c.fatigue -= dt * 0.006f;
            c.fatigue = Math.Max(0f, Math.Min(100f, c.fatigue));
        }

        public static float Fatigue01(Career c) => c.fatigue / 100f;
        public static bool Tired(Career c) => c.fatigue >= 75f;

        /// <summary>Yorgunken yolcu memnuniyeti daha hızlı düşer (0 = etkisiz).</summary>
        public static float FatigueMoodPenalty(Career c) => c.fatigue < 60f ? 0f : (c.fatigue - 60f) / 40f;

        public static void Rest(Career c) => c.fatigue = 0f;

        // ---------------------------------------------------------------- cezalar
        public static float RedLightFine(float cityMultiplier) => (float)Math.Round(300f * cityMultiplier);
        public static float SpeedingFine(float overKmh, float cityMultiplier) => (float)Math.Round((150f + overKmh * 12f) * cityMultiplier);

        public static void ApplyFine(SaveData d, float amount, int points)
        {
            d.money = Math.Max(0f, d.money - amount);
            d.career.finesPaid += amount;
            d.career.penaltyPoints += points;
            d.career.cleanStreak = 0;
        }

        // ---------------------------------------------------------------- günlük görevler
        /// <summary>Yeni oyun gününde 3 yeni görev üretir (gün numarasına göre belirlenimli).</summary>
        public static bool EnsureMissions(Career c, int day)
        {
            if (c.missionDay == day && c.missions != null && c.missions.Count > 0) return false;
            c.missionDay = day;
            c.missions = new List<Mission>();
            var rng = new Rng(day * 7919 + 1013);
            var kinds = new List<int> { 0, 1, 2, 3, 4, 5, 6 };
            for (int i = 0; i < 3; i++)
            {
                int k = kinds[rng.Range(0, kinds.Count)];
                kinds.Remove(k);
                var m = new Mission { kind = k };
                switch ((MissionKind)k)
                {
                    case MissionKind.Rides: m.target = 4 + rng.Range(0, 4); m.reward = 120 * m.target; m.xp = 20 * m.target; break;
                    case MissionKind.Kilometers: { int km = 5 + rng.Range(0, 6); m.target = km * 1000; m.reward = 110 * km; m.xp = 18 * km; break; }
                    case MissionKind.FiveStars: m.target = 2 + rng.Range(0, 3); m.reward = 220 * m.target; m.xp = 35 * m.target; break;
                    case MissionKind.Elderly: m.target = 1 + rng.Range(0, 2); m.reward = 350 * m.target; m.xp = 50 * m.target; break;
                    case MissionKind.HurryOnTime: m.target = 1 + rng.Range(0, 2); m.reward = 400 * m.target; m.xp = 60 * m.target; break;
                    case MissionKind.Earn: m.target = 1000 + 250 * rng.Range(0, 7); m.reward = m.target / 4; m.xp = m.target / 12; break;
                    default: m.target = 3 + rng.Range(0, 3); m.reward = 200 * m.target; m.xp = 30 * m.target; break;
                }
                c.missions.Add(m);
            }
            return true;
        }

        /// <summary>Yolculuk sonucu görevleri ilerletir; yeni tamamlananları döndürür (ödül ayrıca verilir).</summary>
        public static List<Mission> OnRide(Career c, in RideSummary r)
        {
            var done = new List<Mission>();
            c.totalRides++;
            c.cleanStreak = r.Clean && !r.Aborted ? c.cleanStreak + 1 : 0;
            if (c.missions == null) return done;
            foreach (var m in c.missions)
            {
                if (m.done) continue;
                switch ((MissionKind)m.kind)
                {
                    case MissionKind.Rides: if (!r.Aborted) m.progress++; break;
                    case MissionKind.Kilometers: if (!r.Aborted) m.progress += (int)Math.Round(r.Meters); break;   // metre
                    case MissionKind.FiveStars: if (!r.Aborted && r.Stars >= 5) m.progress++; break;
                    case MissionKind.Elderly: if (!r.Aborted && r.Type == PassengerType.Elderly) m.progress++; break;
                    case MissionKind.HurryOnTime: if (!r.Aborted && r.Type == PassengerType.Hurry && r.OnTime) m.progress++; break;
                    case MissionKind.Earn: m.progress += (int)Math.Round(r.Earned); break;
                    case MissionKind.CleanRides: m.progress = r.Clean && !r.Aborted ? m.progress + 1 : 0; break;
                }
                if (m.progress >= m.target) { m.progress = m.target; m.done = true; done.Add(m); }
            }
            return done;
        }

        /// <summary>İlerleme yazısı (km görevi metre tutar).</summary>
        public static string ProgressText(Mission m)
        {
            if ((MissionKind)m.kind == MissionKind.Kilometers) return (m.progress / 1000f).ToString("0.0") + "/" + (m.target / 1000) + " km";
            if ((MissionKind)m.kind == MissionKind.Earn) return Economy.Money(m.progress) + "/" + Economy.Money(m.target);
            return m.progress + "/" + m.target;
        }

        public static string MissionText(Mission m)
        {
            switch ((MissionKind)m.kind)
            {
                case MissionKind.Rides: return m.target + " yolculuk tamamla";
                case MissionKind.Kilometers: return "Toplam " + (m.target / 1000) + " km yolcu taşı";
                case MissionKind.FiveStars: return m.target + " kez 5 yıldız al";
                case MissionKind.Elderly: return m.target + " yaşlı yolcuyu evine götür";
                case MissionKind.HurryOnTime: return "Acelesi olan " + m.target + " yolcuyu zamanında yetiştir";
                case MissionKind.Earn: return "Bugün " + Economy.Money(m.target) + " kazan";
                default: return "Kazasız, cezasız art arda " + m.target + " yolculuk";
            }
        }
    }

    /// <summary>Yolculuk sohbetleri: yolcu bir şey söyler, şoför cevap seçer (yolcu memnuniyetini etkiler).</summary>
    public sealed class ChatTopic
    {
        public string Line;
        public string[] Options;
        public float[] Mood;        // seçeneğin yolcu memnuniyetine etkisi
        public string[] Replies;    // yolcunun karşılığı
    }

    public static class Chats
    {
        public static readonly ChatTopic[] Topics =
        {
            new ChatTopic { Line = "Bu trafik de hiç bitmiyor, değil mi?",
                Options = new[] { "Kestirmeden götürürüm abi.", "İstanbul'u görmediniz daha!", "..." },
                Mood = new[] { 8f, 5f, -4f }, Replies = new[] { "Sağ olun, iyi olur.", "Haha, doğru söylüyorsunuz!", "Peki..." } },
            new ChatTopic { Line = "Radyoda maç var mı acaba?",
                Options = new[] { "Açayım hemen.", "Ben futboldan anlamam.", "Yolu dinleyelim." },
                Mood = new[] { 9f, -2f, -5f }, Replies = new[] { "Süper, teşekkürler!", "Olsun, sorun değil.", "Hıh, peki." } },
            new ChatTopic { Line = "Buraların en iyi lokantası hangisi sizce?",
                Options = new[] { "Sahildeki balıkçıya gidin.", "Hepsi pahalı, evde yiyin.", "Bilmiyorum." },
                Mood = new[] { 10f, 2f, -3f }, Replies = new[] { "Not aldım, sağ olun!", "Haha, olabilir.", "Tamam." } },
            new ChatTopic { Line = "Biraz yavaş gidebilir miyiz? Midem bulandı da.",
                Options = new[] { "Tabii, yavaşlıyorum.", "Az kaldı, dayanın.", "Camı açayım mı?" },
                Mood = new[] { 10f, -6f, 6f }, Replies = new[] { "Çok naziksiniz.", "Of...", "İyi olur, teşekkürler." } },
            new ChatTopic { Line = "Kaç yıldır taksicilik yapıyorsunuz?",
                Options = new[] { "Yirmi yılı geçti!", "Yeni başladım ama iyiyim.", "Önemli mi?" },
                Mood = new[] { 7f, 4f, -8f }, Replies = new[] { "Maşallah, tecrübelisiniz.", "Kolay gelsin o zaman!", "Pardon, sadece sordum." } },
            new ChatTopic { Line = "Hava da ne güzel bugün.",
                Options = new[] { "Tam gezmelik!", "Yarın yağmur varmış.", "Hıhı." },
                Mood = new[] { 6f, 3f, -2f }, Replies = new[] { "Kesinlikle!", "Aa, şemsiye alayım.", "..." } },
            new ChatTopic { Line = "Kredi kartı geçiyor mu?",
                Options = new[] { "Tabii, POS cihazım var.", "Nakit olsa daha iyi.", "Sadece nakit." },
                Mood = new[] { 8f, 0f, -7f }, Replies = new[] { "Harika.", "Bakarım, bende var galiba.", "Hay aksi..." } },
            new ChatTopic { Line = "Şu binayı ne zaman yaptılar, hiç görmemiştim.",
                Options = new[] { "Geçen yıl açıldı, AVM.", "Hep oradaydı.", "Bilmem." },
                Mood = new[] { 7f, 1f, -3f }, Replies = new[] { "Vay, şehir çok değişmiş.", "Hiç dikkat etmemişim.", "Peki." } },
        };

        public static ChatTopic Pick(int seed) => Topics[(int)((uint)seed % (uint)Topics.Length)];
    }
}
