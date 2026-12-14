using UnityEngine;

namespace Taksi
{
    /// <summary>Ses dosyası gerektirmeyen, kodla sentezlenen sesler.</summary>
    public static class ProcAudio
    {
        private const int Rate = 22050;
        private static AudioClip _engine, _horn, _crash, _cash, _click, _door, _skid, _city, _beep, _electric;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _engine = _horn = _crash = _cash = _click = _door = _skid = _city = _beep = _electric = null;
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
