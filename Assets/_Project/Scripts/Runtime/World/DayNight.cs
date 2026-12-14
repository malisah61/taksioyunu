using UnityEngine;

namespace Taksi.World
{
    /// <summary>Gün döngüsü: güneş, gökyüzü, ortam ışığı, sis ve gece ışıkları (_TaksiNight).</summary>
    public sealed class DayNight : MonoBehaviour
    {
        public const float DayLength = 720f;    // saniye (12 dakika = 1 gün)

        public float Time01 { get; set; } = 0.30f;   // 0 gece yarısı, 0.25 06:00, 0.5 öğlen, 0.75 18:00
        public float Night { get; private set; }
        public Light Sun { get; private set; }
        private Material _sky;
        private Camera _cam;

        public string ClockText
        {
            get
            {
                float h = Time01 * 24f;
                int hh = (int)h, mm = (int)((h - hh) * 60f);
                return hh.ToString("00") + ":" + mm.ToString("00");
            }
        }

        public void Init(Light sun)
        {
            Sun = sun;
            if (RenderSettings.skybox != null)
            {
                _sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = _sky;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            Apply();
        }

        public void SetCamera(Camera c) => _cam = c;

        private void Update()
        {
            Time01 = Mathf.Repeat(Time01 + Time.deltaTime / DayLength, 1f);
            Apply();
        }

        public void Apply()
        {
            if (Sun == null) return;
            // güneş açısı: 06:00'da doğar, 18:00'de batar
            float sunAngle = (Time01 - 0.25f) * 360f;
            Sun.transform.rotation = Quaternion.Euler(sunAngle, -35f, 0f);
            float elev = Mathf.Sin((Time01 - 0.25f) * Mathf.PI * 2f);       // -1..1
            float day = Mathf.Clamp01(elev * 3f + 0.25f);
            float dusk = Mathf.Clamp01(1f - Mathf.Abs(elev) * 4f) * (elev > -0.3f ? 1f : 0f);
            Night = Mathf.Clamp01(1f - Mathf.Clamp01(elev * 4f + 0.35f));
            Shader.SetGlobalFloat(MaterialLibrary.NightId, Night);

            var sunCol = Color.Lerp(new Color(1f, 0.62f, 0.38f), new Color(1f, 0.96f, 0.9f), Mathf.Clamp01(elev * 2.5f));
            Sun.color = sunCol;
            Sun.intensity = Mathf.Lerp(0.0f, 1.25f, day);
            Sun.shadowStrength = Mathf.Lerp(0f, 0.85f, day);
            if (elev < -0.05f)
            {
                // ay ışığı: güneşin tersinden soluk mavi
                Sun.transform.rotation = Quaternion.Euler(Mathf.Max(25f, -sunAngle + 180f), 140f, 0f);
                Sun.color = new Color(0.55f, 0.65f, 1f);
                Sun.intensity = 0.22f * Night;
                Sun.shadowStrength = 0.4f;
            }

            Color skyDay = new Color(0.52f, 0.70f, 0.92f), skyNight = new Color(0.03f, 0.05f, 0.11f), skyDusk = new Color(0.95f, 0.55f, 0.35f);
            Color sky = Color.Lerp(skyNight, skyDay, day);
            sky = Color.Lerp(sky, skyDusk, dusk * 0.55f);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.10f, 0.12f, 0.2f), new Color(0.62f, 0.70f, 0.82f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.08f, 0.08f, 0.12f), new Color(0.55f, 0.55f, 0.52f), day) + new Color(0.15f, 0.08f, 0.02f) * dusk;
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.04f, 0.04f, 0.05f), new Color(0.32f, 0.30f, 0.26f), day);
            var fog = Color.Lerp(new Color(0.05f, 0.06f, 0.10f), new Color(0.70f, 0.78f, 0.86f), day);
            fog = Color.Lerp(fog, new Color(0.85f, 0.60f, 0.45f), dusk * 0.4f);
            RenderSettings.fogColor = fog;
            if (_sky != null)
            {
                if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", Mathf.Lerp(0.12f, 1.25f, day));
                if (_sky.HasProperty("_SkyTint")) _sky.SetColor("_SkyTint", Color.Lerp(new Color(0.3f, 0.3f, 0.5f), new Color(0.5f, 0.5f, 0.5f), day));
                if (_sky.HasProperty("_AtmosphereThickness")) _sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(0.6f, 1.0f, day) + dusk * 0.4f);
            }
            else if (_cam != null)
            {
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = sky;
            }
        }
    }
}
