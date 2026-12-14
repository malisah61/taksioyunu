using System.Collections.Generic;
using Taksi.Core;
using Taksi.Vehicles;
using Taksi.World;
using UnityEngine;

namespace Taksi.Traffic
{
    /// <summary>Oyuncunun çevresinde araç havuzu: uzaktakileri geri dönüştürür, yakına yenilerini koyar.</summary>
    public sealed class TrafficManager : MonoBehaviour
    {
        private static readonly string[] Types = { "serce", "marti", "atmaca", "albatros", "simsek", "suv", "pelikan", "dolmus", "marti", "serce", "suv" };
        private static readonly Color[] Paints =
        {
            new Color(0.93f, 0.93f, 0.94f), new Color(0.93f, 0.93f, 0.94f), new Color(0.72f, 0.74f, 0.77f), new Color(0.12f, 0.12f, 0.13f),
            new Color(0.55f, 0.08f, 0.08f), new Color(0.12f, 0.24f, 0.52f), new Color(0.35f, 0.37f, 0.40f), new Color(0.82f, 0.78f, 0.68f),
            new Color(0.15f, 0.32f, 0.22f), new Color(0.86f, 0.45f, 0.10f), new Color(0.93f, 0.93f, 0.94f),
        };

        private readonly List<TrafficCar> _cars = new List<TrafficCar>();
        private RoadGraph _g;
        private TrafficLights _lights;
        private Transform _player;
        private CarController _playerCar;
        private int _target = 16;
        private readonly Dictionary<int, TrafficCar> _nodeOwner = new Dictionary<int, TrafficCar>();
        private float _honkCooldown;
        private AudioSource _honk;
        private DayNight _dayNight;

        public int Count => _cars.Count;
        public IReadOnlyList<TrafficCar> Cars => _cars;

        public void Init(CityWorld world, Transform player, CarController playerCar, DayNight dn, int quality)
        {
            _g = world.Layout.Graph;
            _lights = world.Lights;
            _player = player;
            _playerCar = playerCar;
            _dayNight = dn;
            _target = quality == 0 ? 9 : (quality == 1 ? 16 : 24);
            _honk = gameObject.AddComponent<AudioSource>();
            _honk.clip = ProcAudio.Horn;
            _honk.spatialBlend = 1f;
            _honk.maxDistance = 80f;
            _honk.volume = 0.5f;
        }

        public void SetPlayer(Transform t, CarController c)
        {
            _player = t;
            _playerCar = c;
        }

        public void Clear()
        {
            foreach (var c in _cars) if (c != null) Destroy(c.gameObject);
            _cars.Clear();
            _nodeOwner.Clear();
        }

        private void Update()
        {
            if (_g == null || _player == null) return;
            if (Time.deltaTime <= 0f) return;
            Vector3 pp = _player.position;
            // geri dönüştür / ekle
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                var c = _cars[i];
                float d = (c.Position - pp).sqrMagnitude;
                // görünürken asla yok olmasın: yalnızca uzakta ya da görüş dışında takılıysa geri dönüştür
                if (d > 240f * 240f || (c.StuckTime > 20f && !c.Visible)) Respawn(c, pp);
            }
            if (_cars.Count < _target) Spawn(pp);
            if (_honkCooldown > 0f) _honkCooldown -= Time.deltaTime;
        }

        private void FixedUpdate()
        {
            if (_g == null || _player == null) return;
            float night = _dayNight != null ? _dayNight.Night : 0f;
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < _cars.Count; i++) _cars[i].Tick(dt, night);
        }

        private void Spawn(Vector3 near)
        {
            string id = Types[Random.Range(0, Types.Length)];
            Renderer br;
            Transform[] wheels;
            Vector3 dims;
            var go = CarFactory.BuildTrafficVisual(id, transform, out br, out wheels, out dims);
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var col = go.AddComponent<BoxCollider>();
            // alt kenar taksinin alt kutusuyla aynı yükseklikte: kutular birbirinin altına girip aracı kaldırmasın
            col.center = new Vector3(0f, (0.32f + dims.y * 0.92f) * 0.5f, 0f);
            col.size = new Vector3(dims.x - 0.05f, dims.y * 0.92f - 0.32f, dims.z - 0.05f);
            var car = go.AddComponent<TrafficCar>();
            car.BodyRenderer = br;
            car.Wheels = wheels;
            car.Length = dims.z;
            car.WheelRadius = wheels[0] != null ? wheels[0].localPosition.y : 0.31f;
            car.Paint = id == "dolmus" ? new Color(0.95f, 0.82f, 0.35f) : Paints[Random.Range(0, Paints.Length)];
            car.Setup(this, _g, rb);
            _cars.Add(car);
            Respawn(car, near);
        }

        private void Respawn(TrafficCar c, Vector3 near)
        {
            // oyuncudan 70-200 m uzakta rastgele bir kenar
            for (int tries = 0; tries < 20; tries++)
            {
                int eid = Random.Range(0, _g.Edges.Count);
                var e = _g.Edges[eid];
                V2 mid = (_g.Nodes[e.A].Pos + _g.Nodes[e.B].Pos) * 0.5f;
                float d = Vector2.Distance(new Vector2(mid.x, mid.y), new Vector2(near.x, near.z));
                if (d < 70f || d > 210f) continue;
                int from = Random.value < 0.5f ? e.A : e.B;
                int lane = Random.Range(0, e.Lanes);
                float t = Random.Range(0.05f, 0.75f);
                // başka araca çok yakınsa atla
                V2 s, en;
                _g.LaneSegment(e, from, lane, out s, out en);
                Vector3 p = new Vector3(Mathf.Lerp(s.x, en.x, t), 0f, Mathf.Lerp(s.y, en.y, t));
                bool blocked = false;
                foreach (var o in _cars) if (o != c && (o.Position - p).sqrMagnitude < 100f) { blocked = true; break; }
                if (blocked) continue;
                if (d < 170f && InView(p)) continue;   // gözün önünde birden belirmesin
                c.Place(eid, from, lane, t);
                return;
            }
        }

        private Camera _viewCam;

        private bool InView(Vector3 p)
        {
            if (_viewCam == null) _viewCam = Camera.main;
            if (_viewCam == null) return false;
            Vector3 v = _viewCam.WorldToViewportPoint(p + Vector3.up);
            return v.z > 0f && v.x > -0.15f && v.x < 1.15f && v.y > -0.15f && v.y < 1.15f;
        }

        /// <summary>
        /// Aracın önündeki en yakın engelin (araç/oyuncu) mesafesi. Kilitlenme olmasın diye:
        /// karşıdan gelen ve kavşak dışında bekleyen (ışıkta duran) araçlar dönen aracı durdurmaz;
        /// kavşaktaki iki araçtan önce giren geçiş hakkına sahiptir; uzun süre takılan dönen araç yoluna devam eder.
        /// </summary>
        public float GapAhead(TrafficCar me, float range)
        {
            Vector3 p = me.Position, f = me.Forward;
            Vector3 right = new Vector3(f.z, 0f, -f.x);
            float best = range;
            bool meIn = me.InIntersection;
            if (meIn && me.StuckTime > 5f) return range;    // kavşakta kilitlendiyse (hayalet gibi) geç, trafik açılsın
            for (int i = 0; i < _cars.Count; i++)
            {
                var o = _cars[i];
                if (o == me) continue;
                Vector3 d = o.Position - p;
                float along = Vector3.Dot(d, f);
                if (along <= 0f || along > best + me.Length) continue;
                float side = Vector3.Dot(d, right);
                float cross = Mathf.Abs(Vector3.Dot(o.Forward, right));     // 1 = bana dik
                if (Mathf.Abs(side) > 1.0f + 0.9f + cross * o.Length * 0.5f) continue;
                float dirDot = Vector3.Dot(o.Forward, f);
                if (dirDot < -0.5f && !o.InIntersection && !meIn) continue;                 // karşı şerit
                if (meIn && !o.InIntersection && o.Speed < 0.6f && dirDot < 0.3f) continue; // ışıkta bekleyen
                if (meIn && o.InIntersection && o.EnterTime > me.EnterTime) continue;      // sonra giren bana yol verir
                float g = along - (me.Length + o.Length * (1f - cross * 0.5f)) * 0.5f;
                if (g < best) best = Mathf.Max(0f, g);
            }
            if (_player != null)
            {
                Vector3 d = _player.position - p;
                d.y = 0f;
                float along = Vector3.Dot(d, f);
                if (along > 0f && along < best + 5f)
                {
                    float side = Vector3.Dot(d, new Vector3(f.z, 0f, -f.x));
                    if (Mathf.Abs(side) < 2.2f)
                    {
                        float g = along - 4.5f;
                        if (g < best) best = Mathf.Max(0f, g);
                    }
                }
            }
            return best;
        }

        /// <summary>Kavşağa girilebilir mi? Işık varsa ışığa, yoksa kavşak doluluğuna bakar.</summary>
        public bool MayEnter(TrafficCar car, int nodeId, bool alongX, float toStop)
        {
            if (_lights != null && _lights.HasLight(nodeId))
            {
                int s = _lights.State(nodeId, alongX);
                if (s == 0) { EnsureNext(car); return true; }
                if (s == 1 && toStop < 6f) { EnsureNext(car); return true; }     // sarıda durma mesafesi yoksa geç
                return false;
            }
            TrafficCar owner;
            if (_nodeOwner.TryGetValue(nodeId, out owner) && owner != null && owner != car && owner.Active && owner.InIntersection)
            {
                // aynı yönde ilerleyen araç ise takip etmek serbest
                if (Vector3.Dot(owner.Forward, car.Forward) < 0.7f) return false;
            }
            if (toStop < 4f)
            {
                _nodeOwner[nodeId] = car;
                car.MarkReserved(nodeId);
            }
            EnsureNext(car);
            return true;
        }

        private static void EnsureNext(TrafficCar car)
        {
            car.ChooseNextIfNeeded();
        }

        public void Release(int nodeId, TrafficCar car)
        {
            TrafficCar owner;
            if (_nodeOwner.TryGetValue(nodeId, out owner) && owner == car) _nodeOwner.Remove(nodeId);
        }

        public void Honk(Vector3 at)
        {
            if (_honkCooldown > 0f || _honk == null) return;
            _honkCooldown = 2f;
            transform.position = at;
            _honk.PlayOneShot(ProcAudio.Horn, 0.6f * CarAudio.MasterVolume);
        }
    }
}
