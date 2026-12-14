using Taksi.Vehicles;
using UnityEngine;

namespace Taksi.Gameplay
{
    public enum CamMode { Chase = 0, Cockpit = 1, Hood = 2, Far = 3 }

    /// <summary>Dış (takip), iç (sürücü koltuğu), kaput ve uzak kameralar. Kokpitte parmakla etrafa bakılır.</summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public CamMode Mode { get; private set; } = CamMode.Chase;
        public float LookYaw, LookPitch;          // kokpitte serbest bakış (derece)
        public bool LookHeld;

        private CarController _car;
        private CarVisuals _vis;
        private Vector3 _driverLocal = new Vector3(-0.37f, 1.27f, -0.32f);
        private Vector3 _vel;
        private float _shake;
        private Vector3 _lean;

        public void Init(Camera cam)
        {
            Cam = cam;
        }

        public void SetCar(CarController car, CarVisuals vis, ModelData interior)
        {
            _car = car;
            _vis = vis;
            if (interior != null && interior.HasAnchor("cam_driver")) _driverLocal = interior.GetAnchor("cam_driver").Pos;
            ApplyMode();
            Snap();
        }

        public void SetMode(CamMode m)
        {
            Mode = m;
            LookYaw = LookPitch = 0f;
            ApplyMode();
            Snap();
        }

        public void Cycle()
        {
            SetMode(Mode == CamMode.Chase ? CamMode.Cockpit : (Mode == CamMode.Cockpit ? CamMode.Hood : (Mode == CamMode.Hood ? CamMode.Far : CamMode.Chase)));
        }

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        private void ApplyMode()
        {
            if (Cam == null) return;
            bool inside = Mode == CamMode.Cockpit;
            Cam.cullingMask = inside ? Layers.CockpitCameraMask : Layers.MainCameraMask;
            Cam.nearClipPlane = inside ? 0.04f : 0.3f;
            Cam.fieldOfView = inside ? 66f : 60f;
            if (_vis != null) _vis.SetInteriorVisible(inside);
        }

        public void Snap()
        {
            if (_car == null || Cam == null) return;
            Vector3 pos;
            Quaternion rot;
            Target(out pos, out rot, 1f);
            Cam.transform.SetPositionAndRotation(pos, rot);
            _vel = Vector3.zero;
        }

        private void Target(out Vector3 pos, out Quaternion rot, float dt)
        {
            var t = _car.transform;
            switch (Mode)
            {
                case CamMode.Cockpit:
                {
                    // ivmeye göre hafif baş hareketi
                    Vector3 accLocal = new Vector3(-_car.SteerAngle * 0.0012f * _car.SpeedKmh * 0.1f, 0f, -Mathf.Clamp(_car.Accel, -8f, 8f) * 0.004f);
                    _lean = Vector3.Lerp(_lean, accLocal, 3f * dt);
                    // arkaya bakarken koltuk aralığına doğru eğil (ön koltuk sırtları görüşü kapatmasın)
                    float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(70f, 140f, Mathf.Abs(LookYaw)));
                    Vector3 turn = new Vector3(-_driverLocal.x * 0.85f, 0.06f, 0.12f) * back;
                    pos = t.TransformPoint(_driverLocal + _lean + turn);
                    rot = t.rotation * Quaternion.Euler(LookPitch + 1.5f, LookYaw + _car.SteerAngle * 0.25f, 0f);
                    return;
                }
                case CamMode.Hood:
                {
                    pos = t.TransformPoint(new Vector3(0f, 1.5f, 0.6f));
                    rot = t.rotation * Quaternion.Euler(5f, 0f, 0f);
                    return;
                }
                default:
                {
                    float far = Mode == CamMode.Far ? 1.7f : 1f;
                    Vector3 fwd = t.forward;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                    fwd.Normalize();
                    // geri giderken kamera önden
                    if (_car.Gear < 0 && _car.SpeedKmh > 3f) fwd = -fwd;
                    float speedK = Mathf.Clamp01(_car.SpeedKmh / 120f);
                    float dist = (6.2f + speedK * 1.6f) * far;
                    float height = (2.3f + speedK * 0.3f) * far;
                    Quaternion yawOnly = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, LookYaw, 0f);
                    pos = t.position - (yawOnly * Vector3.forward) * dist + Vector3.up * height;
                    Vector3 look = t.position + Vector3.up * 1.1f + (yawOnly * Vector3.forward) * 2.5f;
                    // engelden kaçın
                    RaycastHit hit;
                    Vector3 from = t.position + Vector3.up * 1.4f;
                    Vector3 dir = pos - from;
                    if (Physics.SphereCast(from, 0.3f, dir.normalized, out hit, dir.magnitude, ~((1 << Layers.Minimap) | (1 << Layers.Interior)), QueryTriggerInteraction.Ignore)
                        && hit.rigidbody != _car.Body)
                        pos = from + dir.normalized * Mathf.Max(1.2f, hit.distance - 0.2f);
                    rot = Quaternion.LookRotation(look - pos, Vector3.up);
                    return;
                }
            }
        }

        private void LateUpdate()
        {
            if (_car == null || Cam == null) return;
            float dt = Time.unscaledDeltaTime;
            Vector3 pos;
            Quaternion rot;
            if (!LookHeld)
            {
                LookYaw = Mathf.Lerp(LookYaw, 0f, 2.5f * dt);
                LookPitch = Mathf.Lerp(LookPitch, 0f, 2.5f * dt);
            }
            Target(out pos, out rot, dt);
            if (Mode == CamMode.Chase || Mode == CamMode.Far)
            {
                Cam.transform.position = Vector3.SmoothDamp(Cam.transform.position, pos, ref _vel, 0.09f, 200f, dt);
                Cam.transform.rotation = Quaternion.Slerp(Cam.transform.rotation, rot, 12f * dt);
                float fov = 60f + Mathf.Clamp01(_car.SpeedKmh / 140f) * 10f;
                Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, fov, 3f * dt);
            }
            else
            {
                Cam.transform.SetPositionAndRotation(pos, rot);
            }
            if (_shake > 0.001f)
            {
                Cam.transform.position += Random.insideUnitSphere * _shake * 0.12f;
                _shake = Mathf.MoveTowards(_shake, 0f, 2.5f * dt);
            }
        }
    }
}
