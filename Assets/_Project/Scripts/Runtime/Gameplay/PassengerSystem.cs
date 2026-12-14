using System;
using System.Collections.Generic;
using Taksi.Core;
using Taksi.People;
using Taksi.Vehicles;
using Taksi.World;
using UnityEngine;

namespace Taksi.Gameplay
{
    /// <summary>
    /// Yolcu döngüsü: yol kenarında el sallayan yolcular, yanaşıp durunca biniş, hedefe GPS, taksimetre,
    /// memnuniyet, varışta ödeme + bahşiş ve iniş.
    /// </summary>
    public sealed class PassengerSystem : MonoBehaviour
    {
        public enum Phase { Searching, Boarding, Riding, Alighting }

        public sealed class Waiting
        {
            public Person P;
            public Place Pickup;
            public PassengerType Type;
            public string Name;
            public GameObject Marker;
            public float Patience;
        }

        public Phase Current { get; private set; } = Phase.Searching;
        public RideState Ride { get; private set; }
        public Place Destination { get; private set; }
        public List<Vector2> Route { get; private set; } = new List<Vector2>();
        public float RouteLength { get; private set; }
        public readonly List<Waiting> WaitingList = new List<Waiting>();
        public Waiting Boarding { get; private set; }

        public event Action<RideResult, RideState> RideFinished;
        public event Action<string, string> Speech;     // kim, ne dedi
        public event Action<string> Notice;
        public event Action RouteChanged;

        private CityWorld _world;
        private CarController _car;
        private CarVisuals _vis;
        private CarAudio _audio;
        private ModelData _interior;
        private Person _seated;
        private Person _walker;
        private Vector3 _walkTarget;
        private float _phaseTimer, _routeTimer, _speechCooldown;
        private GameObject _destBeam;
        private float _comfort;
        private int _seed = 5000;
        private float _speedComplainT;

        public bool HasPassenger => Current == Phase.Riding;

        public void Init(CityWorld world)
        {
            _world = world;
        }

        public void SetCar(CarController car, CarVisuals vis, CarAudio audio, ModelData interior, float comfort)
        {
            if (_car != null) _car.Crashed -= OnCrash;
            _car = car;
            _vis = vis;
            _audio = audio;
            _interior = interior;
            _comfort = comfort;
            if (_car != null) _car.Crashed += OnCrash;
            if (_seated != null) SeatPassenger();
        }

        public void ClearAll()
        {
            foreach (var w in WaitingList) DestroyWaiting(w);
            WaitingList.Clear();
            if (_seated != null) Destroy(_seated.gameObject);
            if (_walker != null) Destroy(_walker.gameObject);
            if (_destBeam != null) Destroy(_destBeam);
            _seated = null;
            _walker = null;
            Ride = null;
            Destination = null;
            Boarding = null;
            Route.Clear();
            Current = Phase.Searching;
            if (_vis != null) { _vis.Hazard = false; _vis.SignLit = true; _vis.SetTaximeter("BOŞ"); }
            if (RouteChanged != null) RouteChanged();
        }

        private void DestroyWaiting(Waiting w)
        {
            if (w.P != null) Destroy(w.P.gameObject);
            if (w.Marker != null) Destroy(w.Marker);
        }

        private void Update()
        {
            if (_world == null || _car == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (_speechCooldown > 0f) _speechCooldown -= dt;
            MaintainWaiting(dt);
            switch (Current)
            {
                case Phase.Searching: UpdateSearching(); break;
                case Phase.Boarding: UpdateBoarding(dt); break;
                case Phase.Riding: UpdateRiding(dt); break;
                case Phase.Alighting: UpdateAlighting(dt); break;
            }
            // işaretleri canlandır
            float t = Time.time;
            foreach (var w in WaitingList)
                if (w.Marker != null)
                {
                    w.Marker.transform.localPosition = new Vector3(0f, 2.35f + Mathf.Sin(t * 3f) * 0.12f, 0f);
                    w.Marker.transform.localRotation = Quaternion.Euler(0f, t * 90f, 0f);
                    w.Marker.SetActive(Current == Phase.Searching);
                }
        }

        // ----------------------------------------------------------------- bekleyen yolcular
        private void MaintainWaiting(float dt)
        {
            Vector3 cp = _car.transform.position;
            for (int i = WaitingList.Count - 1; i >= 0; i--)
            {
                var w = WaitingList[i];
                if (w == Boarding) continue;
                float d = Vector3.Distance(cp, P3(w.Pickup.Curb));
                w.Patience -= dt;
                if (d > 520f || (w.Patience < 0f && d > 90f))
                {
                    DestroyWaiting(w);
                    WaitingList.RemoveAt(i);
                }
            }
            int want = Current == Phase.Searching ? 4 : 2;
            if (WaitingList.Count < want) SpawnWaiting(cp, WaitingList.Count == 0 ? 160f : 380f);
        }

        private static Vector3 P3(V2 p, float y = 0f) => new Vector3(p.x, y, p.y);

        private void SpawnWaiting(Vector3 near, float maxDist)
        {
            var places = _world.Layout.Places;
            for (int tries = 0; tries < 24; tries++)
            {
                var pl = places[UnityEngine.Random.Range(0, places.Count)];
                if (pl.Kind == LotKind.Garage || pl.Kind == LotKind.Repair || pl.Kind == LotKind.GasStation) continue;
                float d = Vector3.Distance(near, P3(pl.Curb));
                if (d < 45f || d > maxDist) continue;
                bool clash = false;
                foreach (var o in WaitingList) if (V2.Distance(o.Pickup.Curb, pl.Curb) < 20f) { clash = true; break; }
                if (clash) continue;
                var w = new Waiting { Pickup = pl, Patience = UnityEngine.Random.Range(90f, 180f) };
                float r = UnityEngine.Random.value;
                w.Type = r < 0.5f ? PassengerType.Normal : r < 0.66f ? PassengerType.Hurry : r < 0.78f ? PassengerType.Tourist : r < 0.9f ? PassengerType.Elderly : PassengerType.Business;
                w.Name = GameData.FirstNames[UnityEngine.Random.Range(0, GameData.FirstNames.Length)] + " " + GameData.Surnames[UnityEngine.Random.Range(0, GameData.Surnames.Length)];
                w.P = PersonFactory.Build(_seed++, transform, w.Type == PassengerType.Elderly);
                // kaldırım kenarında, yola dönük
                V2 inward = InwardAt(pl);
                Vector3 pos = P3(pl.Curb + inward * 0.9f, CityLayout.CurbHeight);
                w.P.transform.position = pos;
                w.P.transform.rotation = Quaternion.LookRotation(new Vector3(-inward.x, 0f, -inward.y), Vector3.up);
                w.P.Pose = PersonPose.Wave;
                w.Marker = Markers.Diamond(w.P.transform, new Color(1f, 0.82f, 0.1f), 0.32f);
                WaitingList.Add(w);
                return;
            }
        }

        /// <summary>Bordürden bloğun içine doğru birim vektör.</summary>
        private V2 InwardAt(Place pl)
        {
            var b = _world.Layout.BlockAt(pl.Curb + new V2(0.01f, 0.01f));
            if (b == null) b = _world.Layout.BlockAt(pl.Door);
            if (b == null) return new V2(0, 1);
            float dx0 = Mathf.Abs(pl.Curb.x - b.X0), dx1 = Mathf.Abs(pl.Curb.x - b.X1), dz0 = Mathf.Abs(pl.Curb.y - b.Z0), dz1 = Mathf.Abs(pl.Curb.y - b.Z1);
            float m = Mathf.Min(Mathf.Min(dx0, dx1), Mathf.Min(dz0, dz1));
            if (m == dz0) return new V2(0, 1);
            if (m == dz1) return new V2(0, -1);
            if (m == dx0) return new V2(1, 0);
            return new V2(-1, 0);
        }

        // ----------------------------------------------------------------- arama
        private void UpdateSearching()
        {
            if (_car.SpeedKmh > 5f) return;
            Vector3 cp = _car.transform.position;
            foreach (var w in WaitingList)
            {
                if (w.P == null) continue;
                if (Vector3.Distance(cp, w.P.transform.position) < 9.5f)
                {
                    StartBoarding(w);
                    return;
                }
            }
        }

        private void StartBoarding(Waiting w)
        {
            Boarding = w;
            Current = Phase.Boarding;
            _phaseTimer = 0f;
            w.P.Pose = PersonPose.Walk;
            if (w.Marker != null) w.Marker.SetActive(false);
            _vis.Hazard = true;
        }

        private void UpdateBoarding(float dt)
        {
            var w = Boarding;
            _phaseTimer += dt;
            if (w == null || w.P == null) { Current = Phase.Searching; return; }
            Vector3 door = DoorWorld();
            Vector3 p = w.P.transform.position;
            if (Vector3.Distance(p, door) > 16f || _car.SpeedKmh > 12f)
            {
                // taksi gitti: yolcu yerine dönsün
                w.P.Pose = PersonPose.Wave;
                Boarding = null;
                Current = Phase.Searching;
                _vis.Hazard = false;
                Say(w.Name, "Hey! Beni almayacak mısın?");
                return;
            }
            Vector3 to = door - p;
            to.y = 0f;
            if (to.magnitude < 0.6f || _phaseTimer > 6f)
            {
                WaitingList.Remove(w);
                if (w.Marker != null) Destroy(w.Marker);
                Destroy(w.P.gameObject);
                Boarding = null;
                BeginRide(w);
                return;
            }
            w.P.transform.position = p + to.normalized * Mathf.Min(to.magnitude, 1.6f * dt);
            w.P.transform.position = new Vector3(w.P.transform.position.x, Mathf.Max(0f, Ground(w.P.transform.position)), w.P.transform.position.z);
            w.P.transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
        }

        private float Ground(Vector3 p) => _world.OnSidewalk(p) ? CityLayout.CurbHeight : 0f;

        private Vector3 DoorWorld()
        {
            var body = ModelLibrary.Get("taxi_" + _car.Def.Id);
            Vector3 local = body != null && body.HasAnchor("door_R") ? body.GetAnchor("door_R").Pos : new Vector3(1.5f, 0f, -0.4f);
            var w = _car.transform.TransformPoint(local);
            w.y = 0f;
            return w;
        }

        private void BeginRide(Waiting w)
        {
            if (_audio != null) _audio.PlayOneShot(ProcAudio.Door, 0.8f);
            // hedef seç: rota 300 m - şehir çapı
            var layout = _world.Layout;
            Vector3 cp = _car.transform.position;
            var from = new V2(cp.x, cp.z);
            Place best = null;
            float bestLen = 0f;
            float maxLen = Mathf.Max(700f, (layout.MaxX - layout.MinX) * 1.1f);
            for (int tries = 0; tries < 30; tries++)
            {
                var pl = layout.Places[UnityEngine.Random.Range(0, layout.Places.Count)];
                if (pl.Kind == LotKind.Garage || pl.Kind == LotKind.Repair) continue;
                float straight = V2.Distance(pl.Curb, from);
                if (straight < 260f || straight > maxLen) continue;
                float len;
                layout.Graph.Route(from, pl.Curb, out len);
                best = pl;
                bestLen = len;
                if (pl.Landmark || UnityEngine.Random.value < 0.6f) break;
            }
            if (best == null) best = layout.Places[UnityEngine.Random.Range(0, layout.Places.Count)];
            Destination = best;
            Ride = new RideState
            {
                Type = w.Type,
                PassengerName = w.Name,
                Destination = best.Name + (best.Landmark ? "" : " (" + best.District + ")"),
                CityMultiplier = _world.Def.FareMultiplier,
            };
            Ride.ExpectedSeconds = w.Type == PassengerType.Hurry ? RideMath.ExpectedSeconds(bestLen) : 0f;
            Current = Phase.Riding;
            _vis.Hazard = false;
            _vis.SignLit = false;
            SpawnSeated(w);
            RecomputeRoute();
            if (_destBeam != null) Destroy(_destBeam);
            _destBeam = Markers.Beam(transform, new Color(0.2f, 1f, 0.55f), 42f, 2.6f);
            _destBeam.transform.position = P3(best.Curb, 0.05f);
            Say(w.Name, PickupLine(w.Type, Ride.Destination));
        }

        private void SpawnSeated(Waiting w)
        {
            if (_seated != null) Destroy(_seated.gameObject);
            _seated = PersonFactory.Build(_seed++, _car.transform, w.Type == PassengerType.Elderly);
            SeatPassenger();
        }

        private void SeatPassenger()
        {
            if (_seated == null || _car == null) return;
            _seated.transform.SetParent(_car.transform, false);
            Vector3 seat = _interior != null && _interior.HasAnchor("seat_rear_R") ? _interior.GetAnchor("seat_rear_R").Pos : new Vector3(0.4f, 0.6f, -0.9f);
            _seated.transform.localPosition = seat + new Vector3(0f, -0.82f, 0.02f);
            _seated.transform.localRotation = Quaternion.identity;
            _seated.Pose = PersonPose.Sit;
            foreach (var t in _seated.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Interior;
        }

        // ----------------------------------------------------------------- yolculuk
        private void UpdateRiding(float dt)
        {
            if (Ride == null || Destination == null) { Current = Phase.Searching; return; }
            Vector3 cp = _car.transform.position;
            float limit = _world.SpeedLimitAt(cp);
            bool sidewalk = _world.OnSidewalk(cp) && _car.SpeedKmh > 3f;
            float before = Ride.Mood;
            Ride.Tick(dt, Mathf.Abs(_car.ForwardSpeed), limit, _car.Accel, sidewalk);
            if (Ride.Mood < before - 0.01f && _car.SpeedKmh * 1f > limit * 3.6f + 15f)
            {
                _speedComplainT += dt;
                if (_speedComplainT > 4f) { _speedComplainT = 0f; Say(Ride.PassengerName, SpeedLine(Ride.Type)); }
            }
            if (sidewalk) Say(Ride.PassengerName, "Kaldırıma çıktın! İnsanlar var!");
            _vis.SetTaximeter(Economy.Money2(Ride.Fare));
            _routeTimer -= dt;
            if (_routeTimer <= 0f) RecomputeRoute();
            float d = Vector3.Distance(new Vector3(cp.x, 0f, cp.z), P3(Destination.Curb));
            if (d < 12f && _car.SpeedKmh < 4f) Finish(false);
            else if (Ride.Mood <= 0.5f)
            {
                Say(Ride.PassengerName, "Yeter! İn beni burada!");
                Finish(true);
            }
            if (_destBeam != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 3f) * 0.08f;
                _destBeam.transform.localScale = new Vector3(pulse, 1f, pulse);
            }
        }

        public void RecomputeRoute()
        {
            _routeTimer = 1.2f;
            Route.Clear();
            if (Destination == null || _car == null) { if (RouteChanged != null) RouteChanged(); return; }
            Vector3 cp = _car.transform.position;
            float len;
            var pts = _world.Layout.Graph.Route(new V2(cp.x, cp.z), Destination.Curb, out len);
            foreach (var p in pts) Route.Add(new Vector2(p.x, p.y));
            RouteLength = len;
            if (RouteChanged != null) RouteChanged();
        }

        private void Finish(bool aborted)
        {
            var result = RideMath.Finish(Ride, _comfort, aborted);
            var ride = Ride;
            Current = Phase.Alighting;
            _phaseTimer = 0f;
            _vis.Hazard = true;
            _vis.SignLit = true;
            _vis.SetTaximeter(Economy.Money2(result.Fare));
            if (_destBeam != null) Destroy(_destBeam);
            // yolcu kapıdan iner, binaya yürür
            if (_seated != null) Destroy(_seated.gameObject);
            _seated = null;
            _walker = PersonFactory.Build(_seed++, transform, ride.Type == PassengerType.Elderly);
            Vector3 door = DoorWorld();
            _walker.transform.position = new Vector3(door.x, 0f, door.z);
            _walkTarget = Destination != null ? P3(Destination.Door, CityLayout.CurbHeight) : door + _car.transform.right * 5f;
            _walker.Pose = PersonPose.Walk;
            if (_audio != null)
            {
                _audio.PlayOneShot(ProcAudio.Door, 0.8f);
                if (!aborted) _audio.PlayOneShot(ProcAudio.Cash, 0.9f);
            }
            if (!aborted) Say(ride.PassengerName, ThanksLine(result.Stars));
            Route.Clear();
            if (RouteChanged != null) RouteChanged();
            if (RideFinished != null) RideFinished(result, ride);
            Ride = null;
            Destination = null;
        }

        private void UpdateAlighting(float dt)
        {
            _phaseTimer += dt;
            if (_walker != null)
            {
                Vector3 p = _walker.transform.position;
                Vector3 to = _walkTarget - p;
                to.y = 0f;
                if (to.magnitude > 0.3f)
                {
                    Vector3 np = p + to.normalized * Mathf.Min(to.magnitude, 1.5f * dt);
                    np.y = Ground(np);
                    _walker.transform.position = np;
                    _walker.transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
                }
                if (_phaseTimer > 1.2f && _vis != null) _vis.Hazard = false;
                if (_phaseTimer > 5f || to.magnitude < 0.5f)
                {
                    Destroy(_walker.gameObject);
                    _walker = null;
                }
            }
            if (_phaseTimer > 1.2f)
            {
                _vis.Hazard = false;
                _vis.SetTaximeter("BOŞ");
                Current = Phase.Searching;
            }
        }

        private void OnCrash(float dv, Vector3 point)
        {
            if (Current != Phase.Riding || Ride == null) return;
            Ride.Crash(dv);
            if (dv > 2.5f) Say(Ride.PassengerName, CrashLine(Ride.Type));
        }

        private void Say(string who, string text)
        {
            if (_speechCooldown > 0f) return;
            _speechCooldown = 3.5f;
            if (Speech != null) Speech(who, text);
        }

        // ----------------------------------------------------------------- replikler
        private static string Pick(params string[] s) => s[UnityEngine.Random.Range(0, s.Length)];

        private static string PickupLine(PassengerType t, string dest)
        {
            switch (t)
            {
                case PassengerType.Hurry: return Pick("Acelem var! " + dest + ", hemen lütfen!", "Çok geç kaldım, " + dest + "! Bas gaza!");
                case PassengerType.Tourist: return Pick("Hello! " + dest + "... yani, lütfen!", "Merhaba! " + dest + " çok güzelmiş, oraya lütfen.");
                case PassengerType.Elderly: return Pick("Evladım, " + dest + " lütfen. Yavaş ol ama.", "Hayırlı işler oğlum. " + dest + " lütfen, acele yok.");
                case PassengerType.Business: return Pick(dest + ". Toplantıya yetişmem lazım.", "İyi günler. " + dest + " lütfen, faturalı olsun.");
                default: return Pick("Merhaba, " + dest + " lütfen.", "İyi günler! " + dest + " gidelim.", "Selam usta, " + dest + " lütfen.");
            }
        }

        private static string CrashLine(PassengerType t)
        {
            if (t == PassengerType.Elderly) return Pick("Kalbime iniyor evladım!", "Aman Allah'ım! Yavaş!");
            if (t == PassengerType.Tourist) return Pick("Oh my god! Dikkat!", "Wow! Tehlikeli!");
            return Pick("Ayy! Dikkatli olsana!", "Ne yapıyorsun?!", "Kaza yapacağız usta!", "Bu ne biçim sürüş!");
        }

        private static string SpeedLine(PassengerType t)
        {
            if (t == PassengerType.Hurry) return Pick("Güzel, devam!", "İşte böyle!");
            if (t == PassengerType.Elderly) return Pick("Yavaş evladım, yavaş!", "Başım döndü...");
            return Pick("Biraz yavaş olur musun?", "Hız sınırı var ama!", "Acelemiz yok usta.");
        }

        private static string ThanksLine(int stars)
        {
            if (stars >= 5) return Pick("Harika bir yolculuktu, teşekkürler!", "Ellerine sağlık usta, bahşişin bende!", "Süpersin! İyi çalışmalar!");
            if (stars >= 3) return Pick("Teşekkürler, iyi çalışmalar.", "Sağ ol usta.");
            return Pick("Bir daha seninle binmem!", "Berbat bir yolculuktu.");
        }
    }
}
