using Taksi.Core;
using Taksi.People;
using UnityEngine;
using UnityEngine.UI;

namespace Taksi.Vehicles
{
    /// <summary>
    /// Oyuncu taksisinin görsel tarafı: farlar/stoplar/sinyaller (MaterialPropertyBlock), kokpit
    /// (direksiyon, ibreler, taksimetre ekranı, GPS ekranı, dikiz aynası), plaka ve gece far ışığı.
    /// </summary>
    public sealed class CarVisuals : MonoBehaviour
    {
        public Renderer BodyRenderer;
        public Transform InteriorRoot;
        public Transform SteeringWheel;
        public Quaternion SteeringBase;
        /// <summary>Sürücünün el tutamakları: simitle döner ama ±85°'de kalır (tam kilitte eller çaprazlanmasın).</summary>
        public Transform GripRoot;
        public Transform NeedleSpeed, NeedleRpm;
        public Quaternion NeedleSpeedBase, NeedleRpmBase;
        public Text TaximeterText;
        public Text ClusterText;
        public RawImage GpsImage;
        public Camera MirrorCamera;
        public Light HeadSpot;
        public Renderer HeadGlow;
        public Color Paint = new Color(1f, 0.78f, 0.05f);
        /// <summary>Sağ arka kapı (menteşede döner) ve sürücü.</summary>
        public Transform RearDoor;
        public Renderer RearDoorRenderer;
        public Person Driver;
        /// <summary>0 kapalı, 1 açık. Kapı buna doğru yumuşakça döner.</summary>
        public float RearDoorTarget;
        public float RearDoorOpen => _door;
        public event System.Action DoorSlam;
        private float _door, _doorVel;

        public bool HeadlightsOn;
        public bool Hazard;
        public bool SignLit = true;
        public float TopSpeedKmh = 200f;

        private CarController _car;
        private MaterialPropertyBlock _mpb;
        private float _blinkT;
        private int _mirrorFrame;
        private bool _interiorVisible = true;
        private Renderer[] _interiorRenderers;

        public void Init(CarController car)
        {
            _car = car;
            _mpb = new MaterialPropertyBlock();
            if (InteriorRoot != null) _interiorRenderers = InteriorRoot.GetComponentsInChildren<Renderer>(true);
            SetInteriorVisible(false);
        }

        /// <summary>
        /// Kokpit görünümü açık/kapalı. İç mekan her zaman çizilir (cam yarı saydam, içerisi dışarıdan görünür);
        /// gösterge ekranları ve ayna yalnızca kokpitte güncellenir; sürücü kokpitte gizlenir (kamera onun gözü).
        /// </summary>
        public void SetInteriorVisible(bool on)
        {
            if (_interiorVisible == on) return;
            _interiorVisible = on;
            if (_interiorRenderers != null)
                foreach (var r in _interiorRenderers) if (r != null) r.enabled = true;
            if (InteriorRoot != null)
            {
                foreach (var c in InteriorRoot.GetComponentsInChildren<Canvas>(true)) c.enabled = on;
            }
            if (MirrorCamera != null) MirrorCamera.enabled = false;
            if (Driver != null) Driver.SetVisible(!on);
        }

        public void SetTaximeter(string text)
        {
            if (TaximeterText != null && TaximeterText.text != text) TaximeterText.text = text;
        }

        private void LateUpdate()
        {
            if (_car == null) return;
            float dt = Time.deltaTime;
            _blinkT += dt;
            bool blink = Mathf.Repeat(_blinkT, 0.8f) < 0.42f;
            bool braking = (_car.Gear >= 1 && _car.Brake > 0.05f) || (_car.Gear < 0 && _car.Throttle > 0.05f);
            float head = HeadlightsOn ? 1f : 0f;
            float tail = Mathf.Max(braking ? 1f : 0f, HeadlightsOn ? 0.35f : 0f);
            float left = 0f, right = 0f;
            if (Hazard) { left = right = blink ? 1f : 0f; }
            else if (Mathf.Abs(_car.Steer) > 0.65f && _car.SpeedKmh < 35f)
            {
                if (_car.Steer < 0f) left = blink ? 1f : 0f;
                else right = blink ? 1f : 0f;
            }
            if (BodyRenderer != null)
            {
                BodyRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(MaterialLibrary.PaintColorId, Paint);
                _mpb.SetVector(MaterialLibrary.LightStateId, new Vector4(head, tail, left, right));
                float night = Shader.GetGlobalFloat(MaterialLibrary.NightId);
                _mpb.SetVector(MaterialLibrary.LightState2Id, new Vector4(_car.Gear < 0 ? 1f : 0f, SignLit ? Mathf.Lerp(0.25f, 1f, night) : 0f, 0f, 0f));
                _mpb.SetFloat(MaterialLibrary.DirtId, _car.State != null ? _car.State.damage * 0.6f : 0f);
                BodyRenderer.SetPropertyBlock(_mpb);
            }
            if (HeadSpot != null) HeadSpot.enabled = HeadlightsOn;
            if (HeadGlow != null) HeadGlow.enabled = HeadlightsOn;

            // sağ arka kapı: yumuşak açılır, kapanırken sonda hafif sekme + "küt" sesi
            if (RearDoor != null)
            {
                float prev = _door;
                _door = Mathf.SmoothDamp(_door, RearDoorTarget, ref _doorVel, RearDoorTarget > _door ? 0.22f : 0.16f, 6f, dt);
                if (RearDoorTarget <= 0.001f && prev > 0.03f && _door <= 0.03f) { _door = 0f; _doorVel = 0f; DoorSlam?.Invoke(); }
                RearDoor.localRotation = Quaternion.Euler(0f, -70f * _door, 0f);
                if (RearDoorRenderer != null)
                {
                    RearDoorRenderer.GetPropertyBlock(_mpb);
                    _mpb.SetColor(MaterialLibrary.PaintColorId, Paint);
                    _mpb.SetFloat(MaterialLibrary.DirtId, _car.State != null ? _car.State.damage * 0.6f : 0f);
                    RearDoorRenderer.SetPropertyBlock(_mpb);
                }
            }
            if (SteeringWheel != null)
                SteeringWheel.localRotation = SteeringBase * Quaternion.Euler(0f, _car.SteerAngle * 11f, 0f);
            if (GripRoot != null)
                GripRoot.localRotation = SteeringBase * Quaternion.Euler(0f, Mathf.Clamp(_car.SteerAngle * 11f, -85f, 85f), 0f);
            if (!_interiorVisible) return;
            if (NeedleSpeed != null)
            {
                float a = Mathf.Lerp(-120f, 120f, Mathf.Clamp01(_car.SpeedKmh / Mathf.Max(TopSpeedKmh, 60f)));
                NeedleSpeed.localRotation = NeedleSpeedBase * Quaternion.Euler(0f, 0f, -a);
            }
            if (NeedleRpm != null)
            {
                float a = Mathf.Lerp(-120f, 120f, Mathf.Clamp01(_car.Rpm / 7000f));
                NeedleRpm.localRotation = NeedleRpmBase * Quaternion.Euler(0f, 0f, -a);
            }
            if (ClusterText != null)
            {
                string g = _car.Gear < 0 ? "R" : (_car.SpeedKmh < 0.5f && _car.Throttle < 0.05f ? "N" : _car.Gear.ToString());
                ClusterText.text = Mathf.RoundToInt(_car.SpeedKmh) + "\n" + g;
            }
            if (MirrorCamera != null)
            {
                _mirrorFrame++;
                if (_mirrorFrame % 2 == 0) MirrorCamera.Render();
            }
        }
    }
}
