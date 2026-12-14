using UnityEngine;

namespace Taksi
{
    /// <summary>Ses dosyası gerektirmeyen, kodla sentezlenen sesler.</summary>
    public static class ProcAudio
    {
        private const int Rate = 22050;
        private static AudioClip _engine, _horn, _crash, _cash, _click, _door, _skid, _city, _beep, _electric, _doorOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _engine = _horn = _crash = _cash = _click = _door = _skid = _city = _beep = _electric = _doorOpen = null;
        }

        private static AudioClip Make(string name, float seconds, System.Func<float, int, float> f)
        {
            int n = Mathf.Max(1, (int)(Rate * seconds));
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate, i), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static uint _noise = 22222u;
        private static float Noise()
        {
            _noise ^= _noise << 13;
            _noise ^= _noise >> 17;
            _noise ^= _noise << 5;
            return (_noise & 0xffff) / 32768f - 1f;
        }

        /// <summary>Motor döngüsü: 55 Hz temel, harmonikler + hafif gürültü. Pitch ile devir verilir.</summary>
        public static AudioClip Engine
        {
            get
            {
                if (_engine != null) return _engine;
                float f0 = 55f;
                float lp = 0f;
                _engine = Make("motor", 1f, (t, i) =>
                {
                    float ph = t * f0;
                    float v = 0.55f * Saw(ph) + 0.25f * Mathf.Sin(ph * 2f * Mathf.PI * 2f) + 0.15f * Mathf.Sin(ph * 3f * Mathf.PI * 2f + 0.5f);
                    v += 0.12f * Mathf.Sin(ph * 0.5f * Mathf.PI * 2f);
                    lp += (Noise() - lp) * 0.08f;
                    v += lp * 0.35f;
                    // silindir vuruşu
                    v *= 0.75f + 0.25f * Mathf.Sin(ph * Mathf.PI * 2f * 0.25f);
                    return v * 0.5f;
                });
                return _engine;
            }
        }

        public static AudioClip Electric
        {
            get
            {
                if (_electric != null) return _electric;
                _electric = Make("elektrik", 1f, (t, i) => 0.25f * Mathf.Sin(t * 400f * Mathf.PI * 2f) + 0.12f * Mathf.Sin(t * 800f * Mathf.PI * 2f) + 0.04f * Noise());
                return _electric;
            }
        }

        private static float Saw(float ph) => 2f * (ph - Mathf.Floor(ph + 0.5f));

        public static AudioClip Horn
        {
            get
            {
                if (_horn != null) return _horn;
                _horn = Make("korna", 0.5f, (t, i) =>
                {
                    float a = Mathf.Sign(Mathf.Sin(t * 415f * Mathf.PI * 2f)) * 0.35f + Mathf.Sign(Mathf.Sin(t * 523f * Mathf.PI * 2f)) * 0.3f;
                    return a * 0.55f;
                });
                return _horn;
            }
        }

        public static AudioClip Crash
        {
            get
            {
                if (_crash != null) return _crash;
                float lp = 0f;
                _crash = Make("carpisma", 0.7f, (t, i) =>
                {
                    lp += (Noise() - lp) * 0.25f;
                    float env = Mathf.Exp(-t * 7f);
                    float thud = Mathf.Sin(t * 70f * Mathf.PI * 2f) * Mathf.Exp(-t * 12f);
                    float clank = Mathf.Sin(t * 1310f * Mathf.PI * 2f) * Mathf.Exp(-t * 18f) * 0.3f;
                    return (lp * 0.9f + thud * 0.8f + clank) * env;
                });
                return _crash;
            }
        }

        public static AudioClip Cash
        {
            get
            {
                if (_cash != null) return _cash;
                _cash = Make("kasa", 0.7f, (t, i) =>
                {
                    float a = Mathf.Sin(t * 1568f * Mathf.PI * 2f) * Mathf.Exp(-t * 6f);
                    float b = t > 0.12f ? Mathf.Sin(t * 2093f * Mathf.PI * 2f) * Mathf.Exp(-(t - 0.12f) * 5f) : 0f;
                    return (a + b) * 0.35f;
                });
                return _cash;
            }
        }

        public static AudioClip Click
        {
            get
            {
                if (_click != null) return _click;
                _click = Make("tik", 0.04f, (t, i) => Noise() * Mathf.Exp(-t * 150f) * 0.6f);
                return _click;
            }
        }

        public static AudioClip Beep
        {
            get
            {
                if (_beep != null) return _beep;
                _beep = Make("bip", 0.12f, (t, i) => Mathf.Sin(t * 1760f * Mathf.PI * 2f) * (t < 0.1f ? 0.3f : 0f));
                return _beep;
            }
        }

        /// <summary>Kapı kolu + kilit dili "çıt-tık" (açılış).</summary>
        public static AudioClip DoorOpen
        {
            get
            {
                if (_doorOpen != null) return _doorOpen;
                float lp = 0f;
                _doorOpen = Make("kapi_ac", 0.28f, (t, i) =>
                {
                    lp += (Noise() - lp) * 0.5f;
                    float c1 = lp * Mathf.Exp(-t * 260f);
                    float t2 = t - 0.09f;
                    float c2 = t2 > 0f ? (lp * 0.7f + Mathf.Sin(t2 * 1900f * Mathf.PI * 2f) * 0.35f) * Mathf.Exp(-t2 * 180f) : 0f;
                    float body = Mathf.Sin(t * 140f * Mathf.PI * 2f) * 0.25f * Mathf.Exp(-t * 22f);
                    return (c1 + c2 + body) * 0.9f;
                });
                return _doorOpen;
            }
        }

        // ------------------------------------------------------------------ konuşma (anlamsız ama dile benzer)
        private struct Formant { public float F1, F2; }

        private static Formant VowelFormant(char c)
        {
            switch (char.ToLowerInvariant(c))
            {
                case 'a': case 'â': return new Formant { F1 = 720f, F2 = 1220f };
                case 'e': return new Formant { F1 = 520f, F2 = 1850f };
                case 'ı': return new Formant { F1 = 370f, F2 = 1480f };
                case 'i': case 'î': return new Formant { F1 = 300f, F2 = 2250f };
                case 'o': return new Formant { F1 = 470f, F2 = 880f };
                case 'ö': return new Formant { F1 = 420f, F2 = 1480f };
                case 'u': case 'û': return new Formant { F1 = 330f, F2 = 820f };
                case 'ü': return new Formant { F1 = 310f, F2 = 1680f };
                default: return new Formant { F1 = 500f, F2 = 1500f };
            }
        }

        private static bool IsVowel(char c) => "aeıioöuüâîûAEIİOÖUÜ".IndexOf(c) >= 0;

        /// <summary>
        /// Metnin ünlülerini izleyen, biçimlendiricili (formant) bir "konuşma" sesi üretir: ses telleri titreşimi
        /// (testere dişi) iki rezonatörden geçer; ünsüzler kısa gürültü patlamaları; vurgu ve tonlama cümle sonuna
        /// doğru düşer, soru cümlesinde yükselir. seed aynı kişide aynı sesi verir.
        /// </summary>
        public static AudioClip Voice(string text, bool female, int seed)
        {
            if (string.IsNullOrEmpty(text)) text = "merhaba";
            var rng = new System.Random(seed);
            float baseF0 = female ? 195f + (float)rng.NextDouble() * 45f : 100f + (float)rng.NextDouble() * 35f;
            float fScale = female ? 1.16f : 1f;
            bool question = text.TrimEnd().EndsWith("?");
            // hece listesi: her ünlü bir hece, öncesindeki ünsüzler başlangıç gürültüsü
            var syl = new System.Collections.Generic.List<(Formant f, int cons, bool pause)>();
            int cons = 0;
            foreach (char ch in text)
            {
                if (IsVowel(ch)) { syl.Add((VowelFormant(ch), cons, false)); cons = 0; }
                else if (char.IsLetter(ch)) cons++;
                else if ((ch == ' ' || ch == ',' || ch == '.' || ch == '!' || ch == '?') && syl.Count > 0 && !syl[syl.Count - 1].pause)
                {
                    var last = syl[syl.Count - 1];
                    syl[syl.Count - 1] = (last.f, last.cons, ch != ' ' || rng.NextDouble() < 0.25);
                }
                if (syl.Count >= 26) break;
            }
            if (syl.Count == 0) syl.Add((VowelFormant('a'), 1, false));
            float sylLen = female ? 0.105f : 0.115f;
            float total = 0.08f;
            foreach (var x in syl) total += sylLen + (x.pause ? 0.12f : 0f);
            int n = (int)(Rate * total);
            var data = new float[n];
            float phase = 0f;
            // iki rezonatör (çift kutuplu) durumları
            float a1 = 0, a2 = 0, b1 = 0, b2 = 0, lpN = 0;
            int pos = (int)(Rate * 0.03f);
            for (int si = 0; si < syl.Count; si++)
            {
                var sy = syl[si];
                float prog = si / (float)Mathf.Max(1, syl.Count - 1);
                float contour = question ? Mathf.Lerp(1.0f, 1.25f, prog * prog) : Mathf.Lerp(1.08f, 0.86f, prog);
                float stress = (si % 3 == 0) ? 1.07f : 1f;
                float f0 = baseF0 * contour * stress * (0.97f + (float)rng.NextDouble() * 0.06f);
                int len = (int)(Rate * sylLen * (0.85f + (float)rng.NextDouble() * 0.3f));
                int consLen = Mathf.Min(sy.cons, 2) * (int)(Rate * 0.018f);
                float F1 = sy.f.F1 * fScale, F2 = sy.f.F2 * fScale;
                // rezonatör katsayıları
                float r1 = Mathf.Exp(-Mathf.PI * 90f / Rate), r2 = Mathf.Exp(-Mathf.PI * 120f / Rate);
                float c1 = 2f * r1 * Mathf.Cos(2f * Mathf.PI * F1 / Rate), c2 = 2f * r2 * Mathf.Cos(2f * Mathf.PI * F2 / Rate);
                for (int k = 0; k < len && pos < n; k++, pos++)
                {
                    float tt = k / (float)len;
                    float env = Mathf.Clamp01(k / (Rate * 0.012f)) * Mathf.Clamp01((len - k) / (Rate * 0.025f));
                    float src;
                    if (k < consLen)
                    {
                        lpN += (Noise() - lpN) * 0.6f;
                        src = lpN * 0.35f;
                    }
                    else
                    {
                        phase += f0 * (1f + 0.02f * Mathf.Sin(tt * 9f)) / Rate;
                        if (phase > 1f) phase -= 1f;
                        src = (phase * 2f - 1f) * 0.6f + Noise() * 0.02f;
                    }
                    float y1 = src + c1 * a1 - r1 * r1 * a2; a2 = a1; a1 = y1;
                    float y2 = src + c2 * b1 - r2 * r2 * b2; b2 = b1; b1 = y2;
                    data[pos] += (y1 * 0.020f + y2 * 0.012f) * env;
                }
                if (sy.pause) pos += (int)(Rate * 0.12f);
            }
            float peak = 0.001f;
            for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float g = 0.6f / peak;
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i] * g, -1f, 1f);
            var clip = AudioClip.Create("konusma", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip Door
        {
            get
            {
                if (_door != null) return _door;
                float lp = 0f;
                _door = Make("kapi", 0.35f, (t, i) =>
                {
                    lp += (Noise() - lp) * 0.12f;
                    return (Mathf.Sin(t * 95f * Mathf.PI * 2f) * 0.8f + lp) * Mathf.Exp(-t * 16f);
                });
                return _door;
            }
        }

        public static AudioClip Skid
        {
            get
            {
                if (_skid != null) return _skid;
                float a = 0f, b = 0f;
                _skid = Make("lastik", 1f, (t, i) =>
                {
                    float n = Noise();
                    a += (n - a) * 0.45f;
                    b += (a - b) * 0.45f;
                    return (a - b) * 1.6f + Mathf.Sin(t * 920f * Mathf.PI * 2f) * 0.08f;
                });
                return _skid;
            }
        }

        public static AudioClip City
        {
            get
            {
                if (_city != null) return _city;
                float lp = 0f, lp2 = 0f;
                _city = Make("sehir", 4f, (t, i) =>
                {
                    lp += (Noise() - lp) * 0.02f;
                    lp2 += (lp - lp2) * 0.05f;
                    float fadeLoop = Mathf.Min(1f, Mathf.Min(t, 4f - t) * 4f);
                    return lp2 * 3f * fadeLoop;
                });
                return _city;
            }
        }
    }
}
