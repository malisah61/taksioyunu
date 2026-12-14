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
        public event Action RouteChanged;

        private CityWorld _world;
        private CarController _car;
        private CarVisuals _vis;
        private CarAudio _audio;
        private ModelData _interior;
        private Person _seated;
        private Person _walker;
        private Vector3 _walkTarget;
        // biniş / iniş adımları (kapı açma, oturma, bacakları içeri alma...)
        private int _stage, _wStage;
        private float _stageT, _wStageT, _talkT;
        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private Person _mover;
        private float _moverWalk = 1.25f;
        private float _phaseTimer, _routeTimer, _speechCooldown;
        private GameObject _destBeam;
        private float _comfort;
        private int _seed = 5000;
        private float _speedComplainT;

        public bool HasPassenger => Current == Phase.Riding;

        // --- simülasyon / RPG bağlantıları (GameManager doldurur)
        /// <summary>Yolcu sohbet açtı: cevap seçenekleri gösterilmeli.</summary>
        public event Action<ChatTopic> ChatStarted;
        /// <summary>Sohbet yeteneği seviyesi (olumlu cevapların etkisi artar).</summary>
        public int ChatSkill;
        /// <summary>Yorgunluktan saniyede ek memnuniyet kaybı (0 = yok).</summary>
        public float MoodDrain;
        /// <summary>Bu yolculukta kural ihlali oldu mu (temiz yolculuk görevi için).</summary>
        public bool Violated { get; private set; }
        private ChatTopic _chat;
        private float _chatT = 25f;

        /// <summary>Şoför cevabı (−1 = cevap vermedi).</summary>
        public void AnswerChat(int i)
        {
            var t = _chat;
            _chat = null;
            if (t == null || Ride == null || Current != Phase.Riding) return;
            if (i < 0 || i >= t.Options.Length)
            {
                Ride.Mood = Mathf.Max(0f, Ride.Mood - 4f);
                return;
            }
            float d = t.Mood[i];
            if (d > 0f) d *= 1f + 0.1f * ChatSkill;
            Ride.Mood = Mathf.Clamp(Ride.Mood + d, 0f, 100f);
            _speechCooldown = 0f;
            Say(Ride.PassengerName, t.Replies[i]);
        }

        /// <summary>Trafik kuralı ihlali (ör. kırmızı ışık): yolcu tepki verir.</summary>
        public void OnViolation(float moodPenalty, string line)
        {
            Violated = true;
            if (Ride == null || Current != Phase.Riding) return;
            Ride.Mood = Mathf.Max(0f, Ride.Mood - moodPenalty);
            _speechCooldown = 0f;
            Say(Ride.PassengerName, line);
        }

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
            // inen yolcu, taksi yeni iş ararken de binasına yürümeye devam eder
            if (Current != Phase.Alighting && _walker != null) UpdateAlighting(dt);
            // konuşan yolcu el-kol hareketiyle konuşur
            if (_talkT > 0f)
            {
                _talkT -= dt;
                if (_seated != null) _seated.Pose = _talkT > 0f ? PersonPose.CarSitTalk : PersonPose.CarSit;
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
            _stage = 0;
            _stageT = 0f;
            w.P.Pose = PersonPose.Walk;
            if (w.Marker != null) w.Marker.SetActive(false);
            _vis.Hazard = true;
        }

        // --- taksiye göre yerler (aracın yerel uzayı)
        private Vector3 StandLocal()
        {
            var body = ModelLibrary.Get("taxi_" + _car.Def.Id);
            if (body != null && body.HasAnchor("door_RR_stand")) return body.GetAnchor("door_RR_stand").Pos;
            if (body != null && body.HasAnchor("door_R")) return body.GetAnchor("door_R").Pos - new Vector3(0.15f, 0f, 0f);
            return new Vector3(1.3f, 0f, -0.5f);
        }

        private Vector3 SeatAnchor() => _interior != null && _interior.HasAnchor("seat_rear_R") ? _interior.GetAnchor("seat_rear_R").Pos : new Vector3(0.4f, 0.5f, -0.9f);

        /// <summary>
        /// Oturan kişinin kök konumu: kalça minderin (seat_rear_R = minder üstü) ~7.5 cm üstüne gelsin. Oturma klibinde
        /// kalça kökün gerisinde durur (ayaklar önde); kenarda dışarı dönükken (90°) bu fark kapıya doğru döner,
        /// ayaklar dışarıda kalır. Araç içi klip (CarSit) ayakları taban halısına indirir.
        /// </summary>
        private Vector3 SeatRootLocal(Person p, bool edge)
        {
            Vector3 seat = SeatAnchor();
            Vector3 hip = p != null ? p.ClipHip(PersonPose.Sit, false) : new Vector3(0f, 0.5f, -0.35f);
            Vector3 target = new Vector3(seat.x + (edge ? 0.26f : 0f), seat.y + 0.075f, seat.z + 0.04f);
            Quaternion rot = edge ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            return target - rot * hip;
        }

        private float GroundLocalY(Vector3 local)
        {
            Vector3 w = _car.transform.TransformPoint(local);
            w.y = Ground(w);
            return _car.transform.InverseTransformPoint(w).y;
        }

        private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        private void UpdateBoarding(float dt)
        {
            var w = Boarding;
            _phaseTimer += dt;
            _stageT += dt;
            if (w == null || w.P == null) { Current = Phase.Searching; _vis.RearDoorTarget = 0f; return; }
            var person = w.P;
            Transform ct = _car.transform;
            if (_stage <= 1)
            {
                Vector3 stand = ct.TransformPoint(StandLocal());
                stand.y = Ground(stand);
                if (Vector3.Distance(person.transform.position, stand) > 16f || _car.SpeedKmh > 12f)
                {
                    // taksi gitti: yolcu yerine dönsün
                    person.Pose = PersonPose.Wave;
                    Boarding = null;
                    Current = Phase.Searching;
                    _vis.Hazard = false;
                    _vis.RearDoorTarget = 0f;
                    Say(w.Name, "Hey! Beni almayacak mısın?");
                    return;
                }
                if (_stage == 0)
                {
                    // kapıya yürü
                    Vector3 p = person.transform.position;
                    Vector3 to = stand - p;
                    to.y = 0f;
                    if (to.magnitude < 0.12f || _stageT > 9f)
                    {
                        person.transform.position = stand;
                        _stage = 1; _stageT = 0f;
                        person.Play(PersonPose.Interact, 0.2f, true);
                        _fromRot = person.transform.rotation;
                        return;
                    }
                    float sp = Mathf.Lerp(0.7f, 1.35f, Mathf.Clamp01(to.magnitude / 1.5f));
                    person.WalkSpeed = sp;
                    Vector3 np = p + to.normalized * Mathf.Min(to.magnitude, sp * dt);
                    np.y = Ground(np);
                    person.transform.position = np;
                    person.transform.rotation = Quaternion.Slerp(person.transform.rotation, Quaternion.LookRotation(to.normalized, Vector3.up), 10f * dt);
                    return;
                }
                // 1: arabaya dön, kapı kolunu çek, kapı açılsın
                Quaternion face = Quaternion.LookRotation(-ct.right, Vector3.up);
                person.transform.rotation = Quaternion.Slerp(_fromRot, face, Ease(_stageT / 0.35f));
                if (_stageT > 0.45f && _vis.RearDoorTarget < 0.5f)
                {
                    _vis.RearDoorTarget = 1f;
                    if (_audio != null) _audio.PlayOneShot(ProcAudio.DoorOpen, 0.6f);
                }
                if (_stageT > 1.15f)
                {
                    // arabaya bağlan; sırtını koltuğa ver, otur
                    person.transform.SetParent(ct, true);
                    _fromPos = person.transform.localPosition;
                    _fromRot = person.transform.localRotation;
                    _stage = 2; _stageT = 0f;
                    person.Play(PersonPose.SitEnter, 0.25f, true);
                    foreach (var t in person.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Interior;
                }
                return;
            }
            if (_car.SpeedKmh > 12f) { FinishBoarding(w); return; }   // sürücü acele etti: hemen otursun
            if (_stage == 2)
            {
                // sırtı arabaya dönük oturuş: kapı açıklığından koltuk kenarına
                float len = Mathf.Max(person.ClipLength(PersonPose.SitEnter), 0.5f);
                float k = Ease(_stageT / len);
                Vector3 edge = SeatRootLocal(person, true);
                Vector3 from = new Vector3(_fromPos.x, GroundLocalY(_fromPos), _fromPos.z);
                person.transform.localPosition = Vector3.Lerp(from, edge, k);
                person.transform.localRotation = Quaternion.Slerp(_fromRot, Quaternion.Euler(0f, 90f, 0f), Ease(_stageT / 0.4f));
                if (_stageT >= len) { _stage = 3; _stageT = 0f; person.Play(PersonPose.CarSit, 0.7f); }
                return;
            }
            if (_stage == 3)
            {
                // bacakları içeri al, öne dön, koltuğa kay
                float k = Ease(_stageT / 0.7f);
                person.transform.localPosition = Vector3.Lerp(SeatRootLocal(person, true), SeatRootLocal(person, false), k);
                person.transform.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, 90f, 0f), Quaternion.identity, k);
                if (_stageT > 0.55f) _vis.RearDoorTarget = 0f;
                if (_stageT >= 0.9f) FinishBoarding(w);
            }
        }

        private void FinishBoarding(Waiting w)
        {
            var person = w.P;
            WaitingList.Remove(w);
            if (w.Marker != null) Destroy(w.Marker);
            Boarding = null;
            _vis.RearDoorTarget = 0f;
            if (_seated != null && _seated != person) Destroy(_seated.gameObject);
            _seated = person;
            SeatPassenger();
            BeginRide(w);
        }

        private float Ground(Vector3 p) => _world.OnSidewalk(p) ? CityLayout.CurbHeight : 0f;

        private Vector3 DoorWorld()
        {
            var w = _car.transform.TransformPoint(StandLocal());
            w.y = 0f;
            return w;
        }

        private void BeginRide(Waiting w)
        {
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
            Violated = false;
            _chat = null;
            _chatT = UnityEngine.Random.Range(14f, 26f);
            _vis.Hazard = false;
            _vis.SignLit = false;
            if (_seated == null) SpawnSeated(w);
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
            _seated.transform.localPosition = SeatRootLocal(_seated, false);
            _seated.transform.localRotation = Quaternion.identity;
            _seated.Pose = PersonPose.CarSit;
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
            if (MoodDrain > 0f) Ride.Mood = Mathf.Max(0f, Ride.Mood - MoodDrain * 0.6f * dt);
            _chatT -= dt;
            if (_chatT <= 0f && _chat == null && Ride.Mood > 20f)
            {
                _chatT = UnityEngine.Random.Range(40f, 70f);
                _chat = Chats.Pick(UnityEngine.Random.Range(0, 100000));
                _speechCooldown = 0f;
                Say(Ride.PassengerName, _chat.Line);
                if (ChatStarted != null) ChatStarted(_chat);
            }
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
            // yolcu kapıyı açar, bacaklarını dışarı alır, kalkar ve binaya yürür (aynı kişi)
            if (_walker != null) Destroy(_walker.gameObject);
            _walker = _seated;
            _seated = null;
            if (_walker == null)
            {
                _walker = PersonFactory.Build(_seed++, _car.transform, ride.Type == PassengerType.Elderly);
                _walker.transform.localPosition = SeatRootLocal(_walker, false);
                _walker.Pose = PersonPose.Sit;
            }
            _walkTarget = Destination != null ? P3(Destination.Door, CityLayout.CurbHeight) : DoorWorld() + _car.transform.right * 5f;
            _wStage = 0;
            _wStageT = 0f;
            _vis.RearDoorTarget = 1f;
            if (_audio != null)
            {
                _audio.PlayOneShot(ProcAudio.DoorOpen, 0.6f);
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
            _wStageT += dt;
            var p = _walker;
            if (p == null)
            {
                _vis.RearDoorTarget = 0f;
                if (_phaseTimer > 0.6f) { _vis.Hazard = false; _vis.SetTaximeter("BOŞ"); Current = Phase.Searching; }
                return;
            }
            Transform ct = _car.transform;
            bool inCar = p.transform.parent == ct;
            if (inCar && _car.SpeedKmh > 6f && _wStage < 3)
            {
                // taksi kalktı: yolcu hemen dışarıda olsun
                p.transform.SetParent(transform, true);
                Vector3 st = ct.TransformPoint(StandLocal());
                st.y = Ground(st);
                p.transform.position = st;
                p.Play(PersonPose.Walk, 0.2f);
                _wStage = 3; _wStageT = 0f;
                _vis.RearDoorTarget = 0f;
                return;
            }
            switch (_wStage)
            {
                case 0:   // kapı açılıyor
                    if (_wStageT > 0.55f) { _wStage = 1; _wStageT = 0f; p.Play(PersonPose.Sit, 0.6f); }
                    break;
                case 1:   // dışarı dön, koltuk kenarına kay
                {
                    float k = Ease(_wStageT / 0.6f);
                    p.transform.localPosition = Vector3.Lerp(SeatRootLocal(p, false), SeatRootLocal(p, true), k);
                    p.transform.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(0f, 90f, 0f), k);
                    if (_wStageT >= 0.65f)
                    {
                        _wStage = 2; _wStageT = 0f;
                        _fromPos = p.transform.localPosition;
                        p.Play(PersonPose.SitExit, 0.2f, true);
                    }
                    break;
                }
                case 2:   // kalk ve kapı açıklığından dışarı çık
                {
                    float len = Mathf.Max(p.ClipLength(PersonPose.SitExit), 0.5f);
                    float k = Ease(_wStageT / len);
                    Vector3 stand = StandLocal();
                    stand.y = GroundLocalY(stand);
                    p.transform.localPosition = Vector3.Lerp(_fromPos, stand, k);
                    if (_wStageT >= len)
                    {
                        p.transform.SetParent(transform, true);
                        foreach (var t in p.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
                        _wStage = 3; _wStageT = 0f;
                        _vis.RearDoorTarget = 0f;
                        p.Play(PersonPose.Walk, 0.3f);
                        _fromRot = p.transform.rotation;
                    }
                    break;
                }
                default:  // kapı kapandı; binaya yürü
                {
                    Vector3 pos = p.transform.position;
                    Vector3 to = _walkTarget - pos;
                    to.y = 0f;
                    if (to.magnitude > 0.3f)
                    {
                        p.WalkSpeed = 1.3f;
                        Vector3 np = pos + to.normalized * Mathf.Min(to.magnitude, 1.3f * dt);
                        np.y = Ground(np);
                        p.transform.position = np;
                        p.transform.rotation = Quaternion.Slerp(p.transform.rotation, Quaternion.LookRotation(to.normalized, Vector3.up), 6f * dt);
                    }
                    if (_wStageT > 0.6f && Current == Phase.Alighting)
                    {
                        _vis.Hazard = false;
                        _vis.SetTaximeter("BOŞ");
                        Current = Phase.Searching;
                    }
                    if (_wStageT > 9f || to.magnitude < 0.5f)
                    {
                        Destroy(p.gameObject);
                        _walker = null;
                    }
                    break;
                }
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
            if (Current == Phase.Riding && _seated != null) _talkT = Mathf.Clamp(text.Length * 0.06f, 1.5f, 4f);
            if (_audio != null) _audio.Speak(who, text, _seated != null ? _seated.Female : (Boarding != null && Boarding.P != null && Boarding.P.Female));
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
