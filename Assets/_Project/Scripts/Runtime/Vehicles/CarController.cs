using System;
using Taksi.Core;
using UnityEngine;

namespace Taksi.Vehicles
{
    /// <summary>
    /// Oyuncu aracı fiziği (Unity WheelCollider). Otomatik vites, hıza duyarlı direksiyon, viraj denge
    /// çubuğu, el freni kayması, yakıt tüketimi, hasar ve gövde göçmesi.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CarController : MonoBehaviour
    {
        public CarDef Def { get; private set; }
        public CarState State { get; private set; }
        public Rigidbody Body { get; private set; }
        /// <summary>Şoför yeteneklerinden: yakıt ve hasar çarpanları.</summary>
        public float FuelUseMultiplier = 1f, DamageMultiplier = 1f;

        public float Throttle, Brake, Steer;
        public bool Handbrake;
        /// <summary>Durunca FREN'e basılı tutmak geri vitese takar. Yolcu inip binerken kapalı.</summary>
        public bool AllowReverse = true;

        public float ForwardSpeed { get; private set; }   // m/s, geri giderken negatif
        public float SpeedKmh => Mathf.Abs(ForwardSpeed) * 3.6f;
        public float Rpm { get; private set; }
        public int Gear { get; private set; } = 1;          // -1 geri, 1..6
        public float SteerAngle { get; private set; }
        public float Slip { get; private set; }
        public float Accel { get; private set; }            // m/s² ileri ivme
        public bool EngineOn => State == null || State.fuel > 0.01f;
        public float FuelCapacity { get; private set; }
        public float Odometer { get; private set; }
        public bool Grounded { get; private set; }

        public event Action<float, Vector3> Crashed;        // hız değişimi (m/s), dünya noktası

        private readonly WheelCollider[] _wheels = new WheelCollider[4];
        private readonly Transform[] _visuals = new Transform[4];
        private float[] _gearTop = { 0.20f, 0.36f, 0.53f, 0.70f, 0.86f, 1.02f };
        private readonly float[] _gearTorque = { 1.0f, 0.78f, 0.63f, 0.53f, 0.46f, 0.41f };
        private float _reverseTimer;
        private float _lastSpeed;
        private float _upsideTimer;
        private float _torqueMul = 1f, _brakeMul = 1f, _gripMul = 1f, _antiRoll = 6000f;
        private MeshDeformer _deformer;
        private float _crashCooldown;

        public float TopSpeed => Def.TopSpeedKmh / 3.6f * (1f + 0.05f * (State != null ? State.Level(UpgradeId.Engine) : 0));

        public void Init(CarDef def, CarState state, ModelData body, MeshDeformer deformer)
        {
            Def = def;
            State = state;
            _deformer = deformer;
            Body = GetComponent<Rigidbody>();
            Body.mass = def.Mass;
            Body.linearDamping = 0.01f;
            Body.angularDamping = 0.35f;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            Body.maxAngularVelocity = 10f;
            Body.centerOfMass = new Vector3(0f, 0.42f, 0.05f);
            // çarpışmada iç içe geçme düzeltmesi yumuşak olsun (araç havaya fırlamasın)
            Body.maxDepenetrationVelocity = 1.5f;

            string[] names = { "wheel_FL", "wheel_FR", "wheel_RL", "wheel_RR" };
            var wheelModel = ModelLibrary.Get("wheel_" + def.Id);
            for (int i = 0; i < 4; i++)
            {
                var a = body.GetAnchor(names[i]);
                float radius = Mathf.Max(0.25f, a.Pos.y);
                const float travel = 0.22f;
                var go = new GameObject("Tekerlek_" + names[i]);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(a.Pos.x, radius + travel * 0.5f, a.Pos.z);
                var wc = go.AddComponent<WheelCollider>();
                wc.radius = radius;
                wc.mass = 20f;
                wc.suspensionDistance = travel;
                wc.forceAppPointDistance = 0.25f;
                wc.wheelDampingRate = 0.3f;
                _wheels[i] = wc;
                if (wheelModel != null)
                {
                    var v = new GameObject("Jant_" + names[i]);
                    v.transform.SetParent(transform, false);
                    var pivot = new GameObject("Model");
                    pivot.transform.SetParent(v.transform, false);
                    if (a.Pos.x < 0f) pivot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    pivot.AddComponent<MeshFilter>().sharedMesh = wheelModel.Mesh;
                    pivot.AddComponent<MeshRenderer>().sharedMaterials = wheelModel.Materials();
                    _visuals[i] = v.transform;
                }
            }
            _wheels[0].ConfigureVehicleSubsteps(5f, 12, 15);
            ApplyUpgrades();
        }

        /// <summary>Yükseltme seviyelerini fizik değerlerine uygula (garajdan dönünce de çağrılır).</summary>
        public void ApplyUpgrades()
        {
            if (State == null) return;
            int eng = State.Level(UpgradeId.Engine), brk = State.Level(UpgradeId.Brakes), tire = State.Level(UpgradeId.Tires), sus = State.Level(UpgradeId.Suspension);
            _torqueMul = 1f + 0.13f * eng;
            _brakeMul = 1f + 0.16f * brk;
            _gripMul = Def.Grip * (1f + 0.07f * tire);
            _antiRoll = Def.Mass * (4.5f + 0.9f * sus);
            FuelCapacity = Def.FuelCapacity + 8f * State.Level(UpgradeId.FuelTank);
            if (State.fuel < 0f || State.fuel > FuelCapacity) State.fuel = FuelCapacity;
            float quarter = Def.Mass * 0.25f;
            float k = quarter * (85f + 12f * sus);
            foreach (var wc in _wheels)
            {
                if (wc == null) continue;
                wc.suspensionSpring = new JointSpring { spring = k, damper = 2f * 0.42f * Mathf.Sqrt(k * quarter), targetPosition = 0.5f };
                wc.forwardFriction = Curve(0.38f, 1f, 0.8f, 0.62f, 1.55f * _gripMul);
                wc.sidewaysFriction = Curve(0.22f, 1f, 0.55f, 0.78f, 1.9f * _gripMul);
            }
        }

        private static WheelFrictionCurve Curve(float exSlip, float exVal, float asSlip, float asVal, float stiff)
        {
            return new WheelFrictionCurve { extremumSlip = exSlip, extremumValue = exVal, asymptoteSlip = asSlip, asymptoteValue = asVal, stiffness = stiff };
        }

        private float DamageFactor => State == null ? 1f : 1f - 0.45f * Mathf.Clamp01((State.damage - 0.4f) / 0.6f);

        private float _kinContact;

        /// <summary>Kinematik trafik aracıyla temas sonrası dikey fırlamayı ve takla dönmeyi bastır.</summary>
        private void ClampAfterContacts(float dt)
        {
            if (_kinContact > 0f) _kinContact -= dt;
            var v = Body.linearVelocity;
            float maxUp = _kinContact > 0f ? 0.8f : 4f;
            if (v.y > maxUp) { v.y = maxUp; Body.linearVelocity = v; }
            if (_kinContact > 0f)
            {
                var w = transform.InverseTransformDirection(Body.angularVelocity);
                w.x = Mathf.Clamp(w.x, -0.8f, 0.8f);
                w.z = Mathf.Clamp(w.z, -0.8f, 0.8f);
                Body.angularVelocity = transform.TransformDirection(w);
            }
        }

        private void OnCollisionStay(Collision c)
        {
            if (c.rigidbody != null && c.rigidbody.isKinematic) _kinContact = 0.35f;
        }

        private void FixedUpdate()
        {
            if (Body != null) ClampAfterContacts(Time.fixedDeltaTime);
            if (Def == null) return;
            float dt = Time.fixedDeltaTime;
            Vector3 vel = Body.linearVelocity;
            float v = Vector3.Dot(vel, transform.forward);
            ForwardSpeed = v;
            Accel = Mathf.Lerp(Accel, (v - _lastSpeed) / dt, 0.2f);
            _lastSpeed = v;
            Odometer += Mathf.Abs(v) * dt;

            // vites (ileri/geri)
            if (Gear >= 1)
            {
                if (AllowReverse && Brake > 0.1f && v < 0.5f && Throttle < 0.05f)
                {
                    _reverseTimer += dt;
                    if (_reverseTimer > 0.7f) Gear = -1;
                }
                else _reverseTimer = 0f;
            }
            else if (Throttle > 0.05f && v > -0.7f) Gear = 1;

            float drive = Gear >= 1 ? Throttle : Brake;
            float brakeIn = Gear >= 1 ? Brake : Throttle;
            if (!EngineOn) drive = 0f;

            // otomatik vites + devir
            float top = TopSpeed;
            float frac = Mathf.Abs(v) / Mathf.Max(top, 1f);
            float torqueShape;
            if (Def.Electric)
            {
                Rpm = Mathf.Lerp(Rpm, 800f + frac * 9000f, 0.3f);
                torqueShape = frac < 0.45f ? 1f : Mathf.Lerp(1f, 0.55f, (frac - 0.45f) / 0.55f);
                if (Gear >= 1) Gear = 1;
            }
            else if (Gear >= 1)
            {
                int g = Gear - 1;
                if (g < 5 && frac > _gearTop[g] * 0.97f) Gear++;
                else if (g > 0 && frac < _gearTop[g - 1] * 0.72f) Gear--;
                g = Gear - 1;
                float lo = g == 0 ? 0f : _gearTop[g - 1] * 0.72f;
                float t = Mathf.InverseLerp(lo, _gearTop[g], frac);
                float target = Mathf.Lerp(g == 0 ? 900f : 2300f, 6300f, t);
                if (drive < 0.05f) target = Mathf.Lerp(900f, target, 0.65f);
                Rpm = Mathf.Lerp(Rpm, target, 0.25f);
                torqueShape = _gearTorque[g];
            }
            else
            {
                Rpm = Mathf.Lerp(Rpm, 900f + frac * 12000f, 0.3f);
                torqueShape = 0.8f;
            }

            float fade = Mathf.Clamp01((top - Mathf.Abs(v)) / (top * 0.12f));
            if (Gear < 0) fade = Mathf.Clamp01((22f / 3.6f - Mathf.Abs(v)) / 2f);
            float torque = drive * Def.Torque * _torqueMul * torqueShape * fade * DamageFactor;
            if (Gear < 0) torque = -torque * 0.7f;

            // çekiş kontrolü (patinaj sınırlama)
            bool rwd = Def.Rwd;
            int d0 = rwd ? 2 : 0;
            float maxSlip = 0f;
            for (int i = d0; i < d0 + 2; i++)
            {
                WheelHit hit;
                if (_wheels[i].GetGroundHit(out hit)) maxSlip = Mathf.Max(maxSlip, Mathf.Abs(hit.forwardSlip));
            }
            if (maxSlip > 0.6f) torque *= 0.6f;

            float brakeT = brakeIn * Def.Brake * _brakeMul;
            float coast = (drive < 0.05f && brakeIn < 0.05f) ? 1f : 0f;
            for (int i = 0; i < 4; i++)
            {
                bool driven = rwd ? i >= 2 : i < 2;
                _wheels[i].motorTorque = driven ? torque * 0.5f : 0f;
                bool front = i < 2;
                float b = brakeT * (front ? 0.62f : 0.38f);
                b += coast * (driven ? 140f : 40f);
                if (!front && Handbrake) b = Mathf.Max(b, 5000f);
                _wheels[i].brakeTorque = b;
            }
            // el freni: arka yanal tutuşu düşür (kaydırma)
            float rearSide = (Handbrake ? 0.55f : 1.9f) * _gripMul;
            for (int i = 2; i < 4; i++)
            {
                var sf = _wheels[i].sidewaysFriction;
                sf.stiffness = Mathf.Lerp(sf.stiffness, rearSide, 0.2f);
                _wheels[i].sidewaysFriction = sf;
            }

            // direksiyon: hıza duyarlı
            float speedK = Mathf.Clamp01(Mathf.Abs(v) / 38f);
            float maxAngle = Mathf.Lerp(36f, 9f, speedK);
            float targetAngle = Steer * maxAngle;
            float rate = (Mathf.Abs(targetAngle) < Mathf.Abs(SteerAngle) ? 220f : 140f) * dt;
            SteerAngle = Mathf.MoveTowards(SteerAngle, targetAngle, rate);
            _wheels[0].steerAngle = SteerAngle;
            _wheels[1].steerAngle = SteerAngle;

            // denge çubukları
            AntiRoll(_wheels[0], _wheels[1]);
            AntiRoll(_wheels[2], _wheels[3]);

            // aerodinamik sürtünme + bastırma
            Body.AddForce(-vel * vel.magnitude * 0.36f);
            Body.AddForce(-transform.up * Mathf.Abs(v) * 35f);

            // savrulma sönümlemesi (mobil kontrolde aşırı spin'i önler)
            if (!Handbrake && Mathf.Abs(v) > 6f)
            {
                float yaw = Vector3.Dot(Body.angularVelocity, transform.up);
                float desired = SteerAngle * Mathf.Deg2Rad * v / 2.7f;
                float err = yaw - desired;
                if (Mathf.Abs(err) > 0.35f) Body.AddTorque(-transform.up * err * Def.Mass * 0.9f);
            }

            // yakıt
            if (State != null && Def != null && State.fuel > 0f)
            {
                float lPerM = Def.FuelPer100Km / 100000f;
                float use = lPerM * Mathf.Abs(v) * dt * (0.55f + 0.9f * drive) + (Def.Electric ? 0f : 0.00012f * dt);
                State.fuel = Mathf.Max(0f, State.fuel - use * FuelUseMultiplier);
            }

            // kayma (ses/iz)
            float s = 0f;
            Grounded = false;
            for (int i = 0; i < 4; i++)
            {
                WheelHit hit;
                if (_wheels[i].GetGroundHit(out hit))
                {
                    Grounded = true;
                    s = Mathf.Max(s, Mathf.Abs(hit.sidewaysSlip) * 1.2f, Mathf.Abs(hit.forwardSlip) * 0.8f);
                }
            }
            Slip = Mathf.Lerp(Slip, s, 0.3f);

            // devrilme kurtarma
            if (Vector3.Dot(transform.up, Vector3.up) < 0.3f && Body.linearVelocity.magnitude < 2f)
            {
                _upsideTimer += dt;
                if (_upsideTimer > 2.5f) Recover();
            }
            else _upsideTimer = 0f;
            if (_crashCooldown > 0f) _crashCooldown -= dt;
        }

        private void AntiRoll(WheelCollider l, WheelCollider r)
        {
            WheelHit hit;
            float tl = 1f, tr = 1f;
            bool gl = l.GetGroundHit(out hit);
            if (gl) tl = (-l.transform.InverseTransformPoint(hit.point).y - l.radius) / l.suspensionDistance;
            bool gr = r.GetGroundHit(out hit);
            if (gr) tr = (-r.transform.InverseTransformPoint(hit.point).y - r.radius) / r.suspensionDistance;
            float force = (tl - tr) * _antiRoll;
            if (gl) Body.AddForceAtPosition(l.transform.up * -force, l.transform.position);
            if (gr) Body.AddForceAtPosition(r.transform.up * force, r.transform.position);
        }

        private void LateUpdate()
        {
            for (int i = 0; i < 4; i++)
            {
                if (_visuals[i] == null || _wheels[i] == null) continue;
                Vector3 p;
                Quaternion q;
                _wheels[i].GetWorldPose(out p, out q);
                _visuals[i].SetPositionAndRotation(p, q);
            }
        }

        private void OnCollisionEnter(Collision c)
        {
            if (Body == null) return;
            if (c.rigidbody != null && c.rigidbody.isKinematic) _kinContact = 0.35f;
            float dv = c.impulse.magnitude / Body.mass;
            if (dv < 1.2f || _crashCooldown > 0f) return;
            _crashCooldown = 0.25f;
            Vector3 point = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            if (State != null && dv > 2f)
            {
                float k = 0.011f * (1f - 0.06f * State.Level(UpgradeId.Suspension)) * DamageMultiplier;
                State.damage = Mathf.Clamp01(State.damage + (dv - 1.5f) * k);
            }
            if (_deformer != null && dv > 2.5f)
            {
                Vector3 dir = c.contactCount > 0 ? -c.GetContact(0).normal : -c.relativeVelocity.normalized;
                _deformer.Dent(point, dir, dv);
            }
            if (Crashed != null) Crashed(dv, point);
        }

        /// <summary>Aracı dik konuma ve yakındaki yola koy.</summary>
        public void Recover()
        {
            _upsideTimer = 0f;
            var pos = transform.position;
            var fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Teleport(new Vector3(pos.x, 0.8f, pos.z), Quaternion.LookRotation(fwd.normalized, Vector3.up));
        }

        public void Teleport(Vector3 pos, Quaternion rot)
        {
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(pos, rot);
            Body.position = pos;
            Body.rotation = rot;
            Gear = 1;
            Rpm = 900f;
        }

        public void StopInstantly()
        {
            if (Body == null) return;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
        }
    }
}
