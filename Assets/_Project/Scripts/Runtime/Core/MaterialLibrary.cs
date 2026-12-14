using UnityEngine;

namespace Taksi
{
    /// <summary>Paylaşılan malzemeler. Shader.Find yerine Resources'tan yüklenir (build'de güvenli).</summary>
    public static class MaterialLibrary
    {
        private static Material _vertex, _atlas, _additive, _lampPool, _unlit, _fallback, _sea, _glass;
        private static Shader _lit, _add, _unl;

        public static readonly int PaintColorId = Shader.PropertyToID("_PaintColor");
        public static readonly int LightStateId = Shader.PropertyToID("_LightState");
        public static readonly int LightState2Id = Shader.PropertyToID("_LightState2");
        public static readonly int DirtId = Shader.PropertyToID("_Dirt");
        public static readonly int NightId = Shader.PropertyToID("_TaksiNight");
        public static readonly int ColorId = Shader.PropertyToID("_Color");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _vertex = _atlas = _additive = _lampPool = _unlit = _fallback = _sea = null;
            _lit = _add = _unl = null;
        }

        private static Shader Lit => _lit != null ? _lit : (_lit = LoadShader("TaksiLit"));
        private static Shader Add => _add != null ? _add : (_add = LoadShader("TaksiAdditive"));
        private static Shader Unl => _unl != null ? _unl : (_unl = LoadShader("TaksiUnlit"));

        private static Shader LoadShader(string n)
        {
            var s = Resources.Load<Shader>("Taksi/Shaders/" + n);
            if (s == null || !s.isSupported)
            {
                Debug.LogWarning("[Materials] Shader yüklenemedi/desteklenmiyor: " + n);
                return null;
            }
            return s;
        }

        /// <summary>Shader yoksa Unity'nin varsayılan malzemesinden kopya (pembe görüntüyü önler).</summary>
        public static Material Fallback
        {
            get
            {
                if (_fallback != null) return _fallback;
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _fallback = new Material(probe.GetComponent<MeshRenderer>().sharedMaterial) { name = "TK_Fallback" };
                Object.Destroy(probe);
                return _fallback;
            }
        }

        public static Material Vertex
        {
            get
            {
                if (_vertex != null) return _vertex;
                _vertex = Lit != null ? new Material(Lit) { name = "TK_Vertex" } : new Material(Fallback);
                _vertex.enableInstancing = false;
                return _vertex;
            }
        }

        public static Material Atlas
        {
            get
            {
                if (_atlas != null) return _atlas;
                _atlas = Lit != null ? new Material(Lit) { name = "TK_Atlas" } : new Material(Fallback);
                var tex = Resources.Load<Texture2D>("Taksi/Textures/kenney_colormap");
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    _atlas.mainTexture = tex;
                }
                return _atlas;
            }
        }

        public static Material Sea
        {
            get
            {
                if (_sea != null) return _sea;
                _sea = new Material(Vertex) { name = "TK_Sea" };
                return _sea;
            }
        }

        public static Material Additive
        {
            get
            {
                if (_additive != null) return _additive;
                _additive = Add != null ? new Material(Add) { name = "TK_Additive" } : new Material(Fallback);
                return _additive;
            }
        }

        /// <summary>Gece yanan ışık havuzları (sokak lambası altı).</summary>
        public static Material LampPool
        {
            get
            {
                if (_lampPool != null) return _lampPool;
                _lampPool = new Material(Additive) { name = "TK_LampPool" };
                if (_lampPool.HasProperty("_UseNight")) _lampPool.SetFloat("_UseNight", 1f);
                if (_lampPool.HasProperty("_MainTex")) _lampPool.mainTexture = Glow;
                return _lampPool;
            }
        }

        public static Material Unlit
        {
            get
            {
                if (_unlit != null) return _unlit;
                _unlit = Unl != null ? new Material(Unl) { name = "TK_Unlit" } : new Material(Fallback);
                return _unlit;
            }
        }

        public static Material NewUnlit(Texture tex)
        {
            var m = new Material(Unlit);
            m.mainTexture = tex;
            return m;
        }

        public static Material NewAdditive(Color c, bool nightOnly = false)
        {
            var m = new Material(Additive);
            m.mainTexture = Glow;
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
            if (nightOnly && m.HasProperty("_UseNight")) m.SetFloat("_UseNight", 1f);
            return m;
        }

        /// <summary>Oyuncu taksisinin yarı saydam camı (içerideki insanlar görünür).</summary>
        public static Material Glass
        {
            get
            {
                if (_glass != null) return _glass;
                var s = Resources.Load<Shader>("Taksi/Shaders/TaksiGlass");
                _glass = s != null ? new Material(s) { name = "TK_Glass" } : Vertex;
                return _glass;
            }
        }

        public static Material ForSlot(string slot)
        {
            switch (slot)
            {
                case "atlas": return Atlas;
                case "glass": return Glass;
                default: return Vertex;
            }
        }

        private static Texture2D _glow;

        /// <summary>Yumuşak dairesel parıltı dokusu.</summary>
        public static Texture2D Glow
        {
            get
            {
                if (_glow != null) return _glow;
                const int n = 64;
                _glow = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "TK_Glow", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a * (3f - 2f * a);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                }
                _glow.SetPixels32(px);
                _glow.Apply(false, true);
                return _glow;
            }
        }
    }
}
