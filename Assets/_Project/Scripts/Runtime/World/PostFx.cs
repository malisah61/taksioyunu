using UnityEngine;

namespace Taksi.World
{
    /// <summary>
    /// Daha gerçekçi görüntü için hafif kamera son işlemi (Built-in RP, OnRenderImage):
    /// ACES ton eşleme, doygunluk/kontrast, vinyet; yüksek kalitede gece ışıkları için parlama (bloom).
    /// Kalite 0'da kapalıdır (düşük cihazlar).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class PostFx : MonoBehaviour
    {
        public bool Bloom = true;
        public float Exposure = 1.32f;
        public float Saturation = 1.10f;
        public float Contrast = 1.06f;
        public float Vignette = 0.55f;
        public float BloomStrength = 0.55f;
        public float Threshold = 0.85f;
        public Color Tint = Color.white;

        private Material _mat;
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure"), SatId = Shader.PropertyToID("_Saturation"),
            ConId = Shader.PropertyToID("_Contrast"), VigId = Shader.PropertyToID("_Vignette"), BloomStrId = Shader.PropertyToID("_BloomStrength"),
            ThrId = Shader.PropertyToID("_Threshold"), TintId = Shader.PropertyToID("_Tint"), BloomTexId = Shader.PropertyToID("_BloomTex");

        private void Awake()
        {
            var s = Resources.Load<Shader>("Taksi/Shaders/TaksiPostFx");
            if (s == null || !s.isSupported) { enabled = false; return; }
            _mat = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (_mat == null) { Graphics.Blit(src, dst); return; }
            _mat.SetFloat(ExposureId, Exposure);
            _mat.SetFloat(SatId, Saturation);
            _mat.SetFloat(ConId, Contrast);
            _mat.SetFloat(VigId, Vignette);
            _mat.SetColor(TintId, Tint);
            RenderTexture bloom = null, b2 = null;
            if (Bloom)
            {
                int w = Mathf.Max(32, src.width / 4), h = Mathf.Max(32, src.height / 4);
                var fmt = src.format;
                bloom = RenderTexture.GetTemporary(w, h, 0, fmt);
                b2 = RenderTexture.GetTemporary(w / 2, h / 2, 0, fmt);
                _mat.SetFloat(ThrId, Threshold);
                Graphics.Blit(src, bloom, _mat, 1);
                Graphics.Blit(bloom, b2, _mat, 2);
                Graphics.Blit(b2, bloom, _mat, 2);
                _mat.SetTexture(BloomTexId, bloom);
                _mat.SetFloat(BloomStrId, BloomStrength);
            }
            else
            {
                _mat.SetTexture(BloomTexId, Texture2D.blackTexture);
                _mat.SetFloat(BloomStrId, 0f);
            }
            Graphics.Blit(src, dst, _mat, 0);
            if (bloom != null) RenderTexture.ReleaseTemporary(bloom);
            if (b2 != null) RenderTexture.ReleaseTemporary(b2);
        }
    }
}
