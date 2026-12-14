using Taksi.Core;
using Taksi.Gameplay;
using Taksi.People;
using Taksi.Traffic;
using Taksi.UI;
using Taksi.Vehicles;
using Taksi.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Taksi
{
    /// <summary>
    /// Oyunun kalbi: kaydı yükler, şehri/arabayı/sistemleri kurar, girdi-HUD-menü akışını yönetir,
    /// garaj / tamirhane / benzinlik bölgelerini ve il değiştirmeyi yürütür.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public SaveData Save { get; private set; }
        public bool Ready { get; private set; }
        private SaveService _saveSvc;

        private Camera _cam;
        private CameraRig _rig;
        private Light _sun;
        private DayNight _dn;
        private AudioSource _ambient;

        private CityWorld _world;
        private TrafficManager _traffic;
        private PedestrianManager _peds;
        private PassengerSystem _ps;
        private Minimap _map;

        private CarController _car;
        private CarVisuals _vis;
        private CarAudio _audio;

        private Hud _hud;
        private Controls _controls;
        private Menus _menus;
        private readonly PlayerInput _input = new PlayerInput();

        private bool _playing;
        private float _saveTimer;
        private bool _headlightsManual, _headlightsManualOn;
        private string _zone = "";
        private float _lowFuelWarnT, _damageWarnT;
        private bool _broken;

        // ------------------------------------------------------------------ kurulum
        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Input.multiTouchEnabled = true;
            Time.fixedDeltaTime = 1f / 60f;

            _saveSvc = new SaveService();
            bool hadSave = _saveSvc.Exists;
            Save = _saveSvc.Load();

            // güneş
            var sunGo = new GameObject("Güneş");
            sunGo.transform.SetParent(transform, false);
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowBias = 0.05f;
            _sun.shadowNormalBias = 0.4f;
            _dn = gameObject.AddComponent<DayNight>();
            _dn.Time01 = Save.timeOfDay;
            _dn.Init(_sun);
            RenderSettings.sun = _sun;

            // kamera
            var camGo = new GameObject("Kamera");
            camGo.transform.SetParent(transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.tag = "MainCamera";
            _cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            _rig = camGo.AddComponent<CameraRig>();
            _rig.Init(_cam);
            _dn.SetCamera(_cam);
            // görsel kalite: orta ve üstünde sinematik ton eşleme + vinyet, yüksekte gece parlaması (bloom)
            if (Save.settings.quality >= 1)
            {
                var fx = camGo.AddComponent<PostFx>();
                fx.Bloom = Save.settings.quality >= 2;
            }

            _ambient = gameObject.AddComponent<AudioSource>();
            _ambient.clip = ProcAudio.City;
            _ambient.loop = true;
            _ambient.volume = 0.25f;
            _ambient.Play();

            // arayüz
            UIKit.EnsureEventSystem();
            var hudCanvas = UIKit.CreateCanvas("HUD_Tuval", 0);
            hudCanvas.transform.SetParent(transform, false);
            var menuCanvas = UIKit.CreateCanvas("Menü_Tuval", 20);
            menuCanvas.transform.SetParent(transform, false);
            _controls = Controls.Build(hudCanvas.transform);
            _menus = Menus.Build(menuCanvas.transform);

            // sistemler
            var psGo = new GameObject("Yolcular");
            psGo.transform.SetParent(transform, false);
            _ps = psGo.AddComponent<PassengerSystem>();
            var mapGo = new GameObject("MiniHarita");
            mapGo.transform.SetParent(transform, false);
            _map = mapGo.AddComponent<Minimap>();
            _map.Init(_ps, Save.settings.quality);
            _hud = Hud.Build(hudCanvas.transform, _map.Texture);
            _hud.transform.SetAsFirstSibling();

            _ps.RideFinished += OnRideFinished;
            _ps.Speech += (who, text) => _hud.Say(who, text);
            _ps.ChatStarted += topic => _hud.ShowChoices(topic.Options, i => _ps.AnswerChat(i));
            CareerLogic.EnsureMissions(Save.career, Save.day);
            _menus.SkillAction = id =>
            {
                string msg;
                CareerLogic.BuySkill(Save.career, id, out msg);
                _hud.Toast(msg);
                ApplyCareer();
                PersistNow();
                OpenGarage(3);
            };
            _menus.RestAction = () =>
            {
                CareerLogic.Rest(Save.career);
                float before = _dn.Time01;
                _dn.Time01 = Mathf.Repeat(_dn.Time01 + 2f / 24f, 1f);
                if (_dn.Time01 < before) NewDay();
                _dn.Apply();
                _hud.Toast("Çayını içtin, dinlendin. Yorgunluk sıfırlandı.");
                PersistNow();
                OpenGarage(3);
            };
            _controls.CameraPressed += () => { _rig.Cycle(); Save.settings.camera = (int)_rig.Mode; };
            _controls.LightsPressed += ToggleLights;
            _controls.PausePressed += OpenPause;
            _controls.ActionPressed += DoAction;

            ApplySettings();
            StartCity(Save.currentCity);
            ShowMainMenu(hadSave);
            Ready = true;
        }

        private void ApplySettings()
        {
            var s = Save.settings;
            int q = Mathf.Clamp(s.quality, 0, 2);
            QualitySettings.shadows = q == 0 ? ShadowQuality.Disable : (q == 1 ? ShadowQuality.HardOnly : ShadowQuality.All);
            QualitySettings.shadowDistance = q == 0 ? 0f : (q == 1 ? 45f : 75f);
            QualitySettings.shadowResolution = q == 2 ? ShadowResolution.High : ShadowResolution.Medium;
            QualitySettings.shadowCascades = q == 2 ? 2 : 1;
            QualitySettings.antiAliasing = q == 0 ? 0 : (q == 1 ? 2 : 4);
            QualitySettings.pixelLightCount = q == 0 ? 0 : 2;
            QualitySettings.vSyncCount = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            _cam.farClipPlane = q == 0 ? 260f : (q == 1 ? 340f : 440f);
            RenderSettings.fogStartDistance = _cam.farClipPlane * 0.4f;
            RenderSettings.fogEndDistance = _cam.farClipPlane * 0.97f;
            _sun.shadows = q == 0 ? LightShadows.None : (q == 1 ? LightShadows.Hard : LightShadows.Soft);
            CarAudio.MasterVolume = s.volume;
            AudioListener.volume = s.volume;
            _input.TiltSteering = s.steering == 1;
            _input.Sensitivity = s.steerSensitivity;
            _controls.SetSteeringButtonsVisible(s.steering == 0);
        }

        // ------------------------------------------------------------------ şehir + araç
        private void StartCity(string cityId)
        {
            var def = GameData.City(cityId);
            Save.currentCity = def.Id;
            if (_traffic != null) { _traffic.Clear(); Destroy(_traffic.gameObject); }
            if (_peds != null) { _peds.Clear(); Destroy(_peds.gameObject); }
            if (_ps != null) _ps.ClearAll();
            if (_car != null) Destroy(_car.gameObject);
            if (_world != null) Destroy(_world.gameObject);
            _car = null;

            _world = CityWorld.Build(def, transform);
            _ps.Init(_world);
            SpawnCar(_world.SpawnPoint, _world.SpawnRotation);

            var tGo = new GameObject("Trafik");
            tGo.transform.SetParent(transform, false);
            _traffic = tGo.AddComponent<TrafficManager>();
            _traffic.Init(_world, _car.transform, _car, _dn, Save.settings.quality);
            var pGo = new GameObject("Yayalar");
            pGo.transform.SetParent(transform, false);
            _peds = pGo.AddComponent<PedestrianManager>();
            _peds.Init(_world.Layout, _car.transform, Save.settings.quality);
            _hud.City.text = def.Name + " (" + def.PlateCode + ")";
            AddZoneBeams();
            _hud.Big(def.Name, 2.5f);
        }

        private void AddZoneBeams()
        {
            var L = _world.Layout;
            if (L.GarageLot != null) ZoneBeam(L.GarageLot, new Color(1f, 0.8f, 0.1f));
            if (L.RepairLot != null) ZoneBeam(L.RepairLot, new Color(1f, 0.3f, 0.25f));
            if (L.GasLot != null) ZoneBeam(L.GasLot, new Color(0.3f, 1f, 0.45f));
        }

        private void ZoneBeam(Lot lot, Color c)
        {
            var b = Markers.Beam(_world.transform, c * 0.55f, 9f, 3.5f);
            b.transform.position = new Vector3(lot.CurbPoint.x + lot.Front.x * 2f, 0.05f, lot.CurbPoint.y + lot.Front.y * 2f);
        }

        private string PlateText()
        {
            var def = GameData.City(Save.currentCity);
            uint h = (uint)def.Seed;
            foreach (char ch in Save.currentCar) h = h * 31u + ch;
            int num = 1000 + (int)(h % 8999u);
            return def.PlateCode + " T " + num;
        }

        private void SpawnCar(Vector3 pos, Quaternion rot)
        {
            if (_car != null) Destroy(_car.gameObject);
            var def = GameData.Car(Save.currentCar);
            var cs = Save.Current;
            _car = CarFactory.BuildPlayer(def, cs, PlateText(), transform, _map.Texture, Save.settings.quality);
            _car.Teleport(pos, rot);
            _vis = _car.GetComponent<CarVisuals>();
            _audio = _car.GetComponent<CarAudio>();
            _car.Crashed += OnCrash;
            var interior = ModelLibrary.Get("interior_" + def.Id);
            _rig.SetCar(_car, _vis, interior);
            _rig.SetMode((CamMode)Mathf.Clamp(Save.settings.camera, 0, 3));
            float comfort = def.Comfort + 0.08f * cs.Level(UpgradeId.Comfort);
            _ps.SetCar(_car, _vis, _audio, interior, comfort);
            ApplyCareer();
            _map.SetTarget(_car.transform);
            if (_traffic != null) _traffic.SetPlayer(_car.transform, _car);
            if (_peds != null) _peds.SetPlayer(_car.transform);
            _broken = false;
        }


        // ------------------------------------------------------------------ test kancaları (PlayMode duman testi)
        public CarController Car => _car;
        public Camera MainCamera => _cam;
        /// <summary>Testler için girdi geçersiz kılma (negatif = kapalı).</summary>
        public float TestThrottle = -1f, TestBrake = -1f, TestSteer = -2f, TestLookYaw = float.NaN;
        public CameraRig Rig => _rig;
        public PassengerSystem Passengers => _ps;
        public CityWorld World => _world;
        public Minimap Map => _map;
        public DayNight Clock => _dn;
        public CarVisuals Visuals => _vis;

        /// <summary>Testler için: menüyü kapat, oyunu başlat (kayıt dosyasına dokunmadan).</summary>
        public void TestBeginPlay()
        {
            Save.tutorialDone = true;
            _menus.Close();
            SetPlaying(true);
        }

        public void TestOpenGarage(int tab = 0) => OpenGarage(tab);
        public void TestCloseMenus() { _menus.Close(); SetPlaying(true); }
        public void TestStartCity(string id) { StartCity(id); SetPlaying(true); }

        public void TestSetTime(float t01)
        {
            _dn.Time01 = t01;
            _dn.Apply();
        }

        /// <summary>Testte arayüzü çizen ayrı kamera (dünyadan uzakta; kokpit tavanı arayüzü örtmesin).</summary>
        public Camera TestUiCamera { get; private set; }

        /// <summary>Ekran-üstü tuvalleri ayrı bir test kamerasına bağla (RenderTexture'a çekilen görüntüde arayüz de görünsün).</summary>
        public void TestUiOnCamera(bool on)
        {
            if (on && TestUiCamera == null)
            {
                var go = new GameObject("TestArayuzKamerasi");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(0f, -5000f, 0f);
                var c = go.AddComponent<Camera>();
                c.clearFlags = CameraClearFlags.Depth;
                c.cullingMask = ~0;     // dünyadan çok uzakta; görüş alanında yalnızca tuvaller var
                c.nearClipPlane = 0.05f;
                c.farClipPlane = 5f;
                c.depth = 50f;
                c.enabled = false;      // yalnızca test elle çizer
                TestUiCamera = c;
            }
            foreach (var cv in GetComponentsInChildren<Canvas>(true))
            {
                if (cv.renderMode == RenderMode.WorldSpace || !cv.isRootCanvas) continue;
                cv.renderMode = on ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
                cv.worldCamera = on ? TestUiCamera : null;
                cv.planeDistance = 1f;
            }
        }

        public bool TestPlaceNearWaitingPassenger()
        {
            foreach (var w in _ps.WaitingList)
            {
                if (w.P == null) continue;
                TestPlaceAtCurb(w.Pickup);
                return true;
            }
            return false;
        }

        /// <summary>Taksiyi yolcunun hedefinin önüne bırakır (duman testi varışı dener).</summary>
        public bool TestPlaceAtDestination()
        {
            if (_ps.Destination == null) return false;
            TestPlaceAtCurb(_ps.Destination);
            return true;
        }

        private void TestPlaceAtCurb(Place pl)
        {
            var pos = new Vector3(pl.Curb.x, 0.5f, pl.Curb.y);
            // bordürden yola 2 m
            var door = new Vector3(pl.Door.x, 0f, pl.Door.y);
            var toRoad = (pos - door);
            toRoad.y = 0f;
            toRoad.Normalize();
            pos += toRoad * 2.0f;
            // sağdan trafik: bordür aracın sağında kalsın
            var dir = new Vector3(toRoad.z, 0f, -toRoad.x);
            _car.Teleport(pos, Quaternion.LookRotation(dir, Vector3.up));
        }

        // ------------------------------------------------------------------ menüler
        private void SetPlaying(bool on)
        {
            _playing = on;
            Time.timeScale = on ? 1f : 0f;
            _controls.gameObject.SetActive(on);
            _hud.gameObject.SetActive(true);
            AudioListener.pause = !on;
        }

        private void ShowMainMenu(bool hadSave)
        {
            SetPlaying(false);
            _hud.gameObject.SetActive(false);
            _menus.MainMenu(hadSave, () =>
            {
                _menus.Close();
                SetPlaying(true);
                if (!Save.tutorialDone) ShowTutorial();
            }, () =>
            {
                _menus.Confirm("Yeni oyun başlasın mı? Mevcut ilerleme silinir.", () =>
                {
                    _saveSvc.Delete();
                    Save = SaveData.CreateNew();
                    ApplySettings();
                    StartCity(Save.currentCity);
                    SetPlaying(true);
                    ShowTutorial();
                }, () => ShowMainMenu(hadSave));
            }, () => _menus.Settings(Save.settings, () => { ApplySettings(); PersistNow(); }, ResetSave, () => ShowMainMenu(hadSave)));
        }

        private void ShowTutorial()
        {
            SetPlaying(false);
            _menus.Message("HOŞ GELDİN USTA!",
                "Haritadaki yeşil noktalar yolcu. Yanında dur, binsin.\nYeşil ışına götür, taksimetre işlesin, parayı al.\n" +
                "Kaza yapma, hız sınırına uy: yolcu memnunsa bahşiş verir.\nKAMERA ile iç / dış görünüm, haritaya dokun: büyüt.",
                () => { Save.tutorialDone = true; SetPlaying(true); });
        }

        private void OpenPause()
        {
            if (!_playing) return;
            SetPlaying(false);
            _menus.Pause(() => SetPlaying(true), () => _menus.Settings(Save.settings, () => { ApplySettings(); PersistNow(); }, ResetSave, () => SetPlaying(true)),
                () => OpenGarage(0), () => { PersistNow(); ShowMainMenu(true); });
        }

        private void ResetSave()
        {
            _saveSvc.Delete();
            Save = SaveData.CreateNew();
            ApplySettings();
            StartCity(Save.currentCity);
            ShowMainMenu(false);
        }

        private void OpenGarage(int tab)
        {
            SetPlaying(false);
            _menus.Garage(Save, tab, id =>
            {
                string msg;
                if (Save.ownedCars.Contains(id))
                {
                    Shop.SelectCar(Save, id);
                    msg = GameData.Car(id).Name + " seçildi.";
                }
                else if (!Shop.BuyCar(Save, id, out msg)) { _hud.Toast(msg); OpenGarage(0); return; }
                _hud.Toast(msg);
                var p = _car.transform.position;
                var r = _car.transform.rotation;
                _ps.ClearAll();
                SpawnCar(p + Vector3.up * 0.3f, r);
                PersistNow();
                OpenGarage(0);
            }, up =>
            {
                string msg;
                Shop.BuyUpgrade(Save, up, out msg);
                _hud.Toast(msg);
                _car.ApplyUpgrades();
                var def = GameData.Car(Save.currentCar);
                _ps.SetCar(_car, _vis, _audio, ModelLibrary.Get("interior_" + def.Id), def.Comfort + 0.08f * Save.Current.Level(UpgradeId.Comfort));
                PersistNow();
                OpenGarage(1);
            }, city =>
            {
                string msg;
                if (!Save.unlockedCities.Contains(city))
                {
                    if (!Shop.UnlockCity(Save, city, out msg)) { _hud.Toast(msg); OpenGarage(2); return; }
                    _hud.Toast(msg);
                }
                _menus.Close();
                StartCity(city);
                PersistNow();
                SetPlaying(true);
            }, () => SetPlaying(true));
        }

        private void OpenRepair()
        {
            SetPlaying(false);
            var cost = Economy.RepairCost(Save.Current.damage, GameData.Car(Save.currentCar));
            _menus.Repair(Save, cost, () =>
            {
                float c;
                string msg;
                if (Shop.Repair(Save, out c, out msg))
                {
                    var def = _car.GetComponentInChildren<MeshDeformer>();
                    if (def != null) def.Repair();
                }
                _hud.Toast(msg);
                PersistNow();
                OpenRepair();
            }, () => SetPlaying(true));
        }

        private void OpenFuel()
        {
            SetPlaying(false);
            var def = GameData.Car(Save.currentCar);
            _menus.Fuel(Save, Save.Current.fuel, _car.FuelCapacity, def.Electric, () =>
            {
                float c;
                string msg;
                Shop.Refuel(Save, 999f, out c, out msg);
                _hud.Toast(msg + (c > 0 ? "  (" + Economy.Money(c) + ")" : ""));
                PersistNow();
                OpenFuel();
            }, () =>
            {
                float c;
                string msg;
                Shop.Refuel(Save, 10f, out c, out msg);
                _hud.Toast(msg + (c > 0 ? "  (" + Economy.Money(c) + ")" : ""));
                PersistNow();
                OpenFuel();
            }, () => SetPlaying(true));
        }

        // ------------------------------------------------------------------ oyun döngüsü
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_menus.IsOpen && _playing == false) { _menus.Close(); SetPlaying(true); }
                else OpenPause();
            }
            if (!_playing || _car == null) return;
            float dt = Time.deltaTime;

            _input.Update(_controls, dt);
            if (_broken)
            {
                _car.Throttle = 0f; _car.Brake = 1f; _car.Steer = 0f;
            }
            else
            {
                _car.Throttle = TestThrottle >= 0f ? TestThrottle : _input.Throttle;
                _car.Brake = TestBrake >= 0f ? TestBrake : _input.Brake;
                _car.Steer = TestSteer > -1.5f ? TestSteer : _input.Steer;
                _car.Handbrake = _input.Handbrake;
            }
            if (_audio != null) _audio.HornHeld = _input.Horn;
            _car.AllowReverse = _ps.Current != PassengerSystem.Phase.Boarding && _ps.Current != PassengerSystem.Phase.Alighting;

            if (Input.GetKeyDown(KeyCode.C)) { _rig.Cycle(); Save.settings.camera = (int)_rig.Mode; }
            if (Input.GetKeyDown(KeyCode.L)) ToggleLights();
            if (Input.GetKeyDown(KeyCode.R)) _car.Recover();
            if (Input.GetKeyDown(KeyCode.E)) DoAction();
            if (Input.GetKeyDown(KeyCode.M)) _hud.ToggleBigMap();

            // kokpitte bakış
            if (_controls.Look != null)
            {
                var d = _controls.Look.Delta;
                _controls.Look.Delta = Vector2.zero;
                _rig.LookHeld = _controls.Look.Held || !float.IsNaN(TestLookYaw);
                if (!float.IsNaN(TestLookYaw)) _rig.LookYaw = TestLookYaw;
                else if (_controls.Look.Held)
                {
                    float k = _rig.Mode == CamMode.Cockpit ? 0.12f : 0.18f;
                    _rig.LookYaw = Mathf.Clamp(_rig.LookYaw + d.x * k, -150f, 150f);
                    if (_rig.Mode == CamMode.Cockpit) _rig.LookPitch = Mathf.Clamp(_rig.LookPitch - d.y * k, -35f, 30f);
                }
            }

            // farlar
            bool autoOn = _dn.Night > 0.45f;
            _vis.HeadlightsOn = _headlightsManual ? _headlightsManualOn : autoOn;

            UpdateZones();
            UpdateHud();
            UpdateWarnings(dt);
            _map.Zoom = _hud.BigMap ? 220f : (_car.SpeedKmh > 60f ? 130f : 105f);

            UpdateCareer(dt);
            CheckRedLight(dt);
            Save.timeOfDay = _dn.Time01;
            Save.stats.distanceKm = Save.stats.distanceKm + Mathf.Abs(_car.ForwardSpeed) * dt / 1000f;
            _saveTimer += dt;
            if (_saveTimer > 20f) PersistNow();
        }

        private void ToggleLights()
        {
            if (!_headlightsManual) { _headlightsManual = true; _headlightsManualOn = !_vis.HeadlightsOn; }
            else _headlightsManualOn = !_headlightsManualOn;
            _hud.Toast(_headlightsManualOn ? "Farlar açık" : "Farlar kapalı");
        }

        private void UpdateZones()
        {
            _zone = "";
            var L = _world.Layout;
            Vector3 p = _car.transform.position;
            bool slow = _car.SpeedKmh < 9f;
            if (slow)
            {
                if (Near(L.GarageLot, p)) _zone = "GARAJ";
                else if (Near(L.RepairLot, p)) _zone = "TAMİRHANE";
                else if (Near(L.GasLot, p)) _zone = GameData.Car(Save.currentCar).Electric ? "ŞARJ ET" : "YAKIT AL";
            }
            if (_zone == "" && (Vector3.Dot(_car.transform.up, Vector3.up) < 0.5f)) _zone = "KURTAR";
            if (_zone == "" && Save.Current.fuel <= 0.01f && _car.SpeedKmh < 2f) _zone = "YAKIT ÇAĞIR (" + Economy.Money(Economy.FuelCost(8f, false) * 2f) + ")";
            if (_zone == "" && _broken) _zone = "ÇEKİCİ ÇAĞIR";
            _controls.SetAction(_zone);
        }

        private static bool Near(Lot lot, Vector3 p)
        {
            if (lot == null) return false;
            float dx = p.x - (lot.CurbPoint.x + lot.Front.x * 2f), dz = p.z - (lot.CurbPoint.y + lot.Front.y * 2f);
            return dx * dx + dz * dz < 15f * 15f;
        }

        private void DoAction()
        {
            if (_zone == "GARAJ") OpenGarage(0);
            else if (_zone == "TAMİRHANE") OpenRepair();
            else if (_zone == "YAKIT AL" || _zone == "ŞARJ ET") OpenFuel();
            else if (_zone == "KURTAR") _car.Recover();
            else if (_zone.StartsWith("YAKIT ÇAĞIR"))
            {
                float cost = Economy.FuelCost(8f, false) * 2f;
                if (Save.money >= cost)
                {
                    Save.money -= cost;
                    Save.Current.fuel = 8f;
                    _hud.Toast("Seyyar yakıt geldi: 8 L (" + Economy.Money(cost) + ")");
                }
                else
                {
                    Save.Current.fuel = 4f;
                    Save.money = 0f;
                    _hud.Toast("Paran yetmedi, iyi kalpli bir esnaf 4 L verdi!");
                }
            }
            else if (_zone == "ÇEKİCİ ÇAĞIR") Tow();
        }

        private void Tow()
        {
            var lot = _world.Layout.RepairLot;
            float fee = Mathf.Min(Save.money, Economy.TowFee * _world.Def.FareMultiplier);
            Save.money -= fee;
            _ps.ClearAll();
            if (lot != null)
            {
                Vector3 pos = new Vector3(lot.CurbPoint.x + lot.Front.x * 1.9f, 0.6f, lot.CurbPoint.y + lot.Front.y * 1.9f);
                var dir = new Vector3(lot.Front.y, 0f, -lot.Front.x);
                _car.Teleport(pos, Quaternion.LookRotation(dir, Vector3.up));
            }
            _broken = false;
            _hud.Toast("Çekici seni tamirhaneye getirdi (" + Economy.Money(fee) + ")");
            OpenRepair();
        }

        private void UpdateWarnings(float dt)
        {
            var cs = Save.Current;
            if (cs.damage >= 0.999f && !_broken)
            {
                _broken = true;
                _hud.Big("ARAÇ ARIZALANDI!", 3f);
                _ps.ClearAll();
            }
            _lowFuelWarnT -= dt;
            if (_car.FuelCapacity > 0f && cs.fuel / _car.FuelCapacity < 0.12f && _lowFuelWarnT <= 0f)
            {
                _lowFuelWarnT = 30f;
                _hud.Toast("Yakıt azaldı! Haritadaki yeşil B: benzinlik");
            }
            _damageWarnT -= dt;
            if (cs.damage > 0.6f && _damageWarnT <= 0f)
            {
                _damageWarnT = 45f;
                _hud.Toast("Araç hasarlı! Kırmızı T: tamirhane");
            }
        }

        private void UpdateHud()
        {
            _hud.Money.text = Economy.Money(Save.money);
            _hud.Clock.text = _dn.ClockText;
            _hud.Speed.text = Mathf.RoundToInt(_car.SpeedKmh).ToString();
            string gear = _car.Gear < 0 ? "R" : (_car.Def.Electric ? "D" : _car.Gear.ToString());
            _hud.Gear.text = "km/s\n" + gear;
            _hud.FuelFill.fillAmount = _car.FuelCapacity > 0f ? Mathf.Clamp01(Save.Current.fuel / _car.FuelCapacity) : 0f;
            _hud.DamageFill.fillAmount = Mathf.Clamp01(Save.Current.damage);
            switch (_ps.Current)
            {
                case PassengerSystem.Phase.Searching:
                    _hud.JobTitle.text = "Yolcu ara";
                    _hud.Meter.text = "";
                    _hud.JobLine.text = "Yeşil noktalı yolcuların yanında dur. Garaj: sarı G";
                    _hud.MoodFill.transform.parent.gameObject.SetActive(false);
                    break;
                case PassengerSystem.Phase.Boarding:
                    _hud.JobTitle.text = "Yolcu biniyor...";
                    _hud.Meter.text = "";
                    _hud.JobLine.text = "Bekle, dörtlüler yanıyor.";
                    _hud.MoodFill.transform.parent.gameObject.SetActive(false);
                    break;
                case PassengerSystem.Phase.Riding:
                {
                    var r = _ps.Ride;
                    if (r == null) break;
                    _hud.JobTitle.text = GameData.PassengerTypeName(r.Type) + ": " + r.PassengerName;
                    _hud.Meter.text = Economy.Money2(r.Fare);
                    string extra = r.Type == PassengerType.Hurry && r.ExpectedSeconds > 0f
                        ? "   Süre: " + Mathf.Max(0, Mathf.CeilToInt(r.ExpectedSeconds - r.Seconds)) + " sn"
                        : "";
                    _hud.JobLine.text = "Hedef: " + r.Destination + "\nKalan: " + Economy.Km(_ps.RouteLength) + extra;
                    _hud.MoodFill.transform.parent.gameObject.SetActive(true);
                    _hud.MoodFill.fillAmount = r.Mood / 100f;
                    _hud.MoodFill.color = Color.Lerp(Pal.Red, Pal.Green, r.Mood / 100f);
                    break;
                }
                case PassengerSystem.Phase.Alighting:
                    _hud.JobTitle.text = "Yolcu iniyor";
                    _hud.Meter.text = _lastTotal > 0f ? "+" + Economy.Money(_lastTotal) : "";
                    _hud.JobLine.text = _lastAborted ? "Yolcu yarı yolda indi." : "Ücret alındı. Sıradaki yolcu haritada yeşil nokta.";
                    _hud.MoodFill.transform.parent.gameObject.SetActive(false);
                    break;
            }
        }

        // ------------------------------------------------------------------ olaylar
        private float _lastTotal;
        private bool _lastAborted;

        private void OnRideFinished(RideResult r, RideState ride)
        {
            _hud.HideChoices();
            var cr = Save.career;
            // şoför yetenekleri: taksimetre ve bahşiş bonusu
            float skillBonus = r.Aborted ? 0f : r.Fare * (CareerLogic.FareMultiplier(cr) - 1f) + r.Tip * (CareerLogic.TipMultiplier(cr) - 1f);
            skillBonus = Mathf.Round(skillBonus);
            _lastTotal = r.Total + skillBonus;
            _lastAborted = r.Aborted;
            Save.money += r.Total + skillBonus;
            var sum = new RideSummary
            {
                Meters = ride.Meters, Stars = r.Stars, Aborted = r.Aborted, Type = ride.Type,
                OnTime = r.Bonus > 0f, Earned = r.Total + skillBonus, Clean = ride.Crashes == 0 && !_ps.Violated
            };
            int xp = CareerLogic.RideXp(sum);
            int levels = CareerLogic.AddXp(cr, xp);
            foreach (var m in CareerLogic.OnRide(cr, sum))
            {
                Save.money += m.reward;
                levels += CareerLogic.AddXp(cr, m.xp);
                _hud.Toast("Görev tamam: " + CareerLogic.MissionText(m) + "  +" + Economy.Money(m.reward) + " +" + m.xp + " XP");
            }
            if (levels > 0)
            {
                _hud.Big("SEVİYE " + cr.level + "!", 2.5f);
                _hud.Toast("Seviye atladın! Garaj > ŞOFÖR'den yetenek seç (" + cr.skillPoints + " puan).");
                if (_audio != null) _audio.PlayOneShot(ProcAudio.Cash, 0.6f);
            }
            var st = Save.stats;
            st.rides++;
            st.earned += r.Total;
            st.tips += r.Tip;
            if (r.Stars >= 5) st.fiveStars++;
            if (r.Total > st.bestFare) st.bestFare = r.Total;
            string text = r.Aborted
                ? "Yolcu yarı yolda indi!\nÜcretin yarısı: " + Economy.Money(r.Fare)
                : (ride.Fare < Economy.MinFare * ride.CityMultiplier ? "Ücret (indi-bindi): " : "Ücret: ") + Economy.Money(r.Fare) + "\nBahşiş: " + Economy.Money(r.Tip) + (r.Bonus > 0 ? "\nZamanında bonus: " + Economy.Money(r.Bonus) : "")
                  + (skillBonus > 0 ? "\nŞoför yetenekleri: +" + Economy.Money(skillBonus) : "") + "\n<b>Toplam: " + Economy.Money(r.Total + skillBonus) + "</b>\n+" + xp + " XP";
            _hud.Summary(text);
            _hud.SetStars(r.Stars);
            PersistNow();
        }

        // ------------------------------------------------------------------ şoför kariyeri (simülasyon RPG)
        private float _careerHudT, _tiredWarnT, _fineCooldown;
        private int _lastNode = -1;
        private float _lastClock;

        /// <summary>Yetenekleri araca ve yolcu sistemine uygula.</summary>
        private void ApplyCareer()
        {
            var c = Save.career;
            if (_car != null)
            {
                _car.FuelUseMultiplier = CareerLogic.FuelMultiplier(c);
                _car.DamageMultiplier = CareerLogic.DamageMultiplier(c);
            }
            if (_ps != null) _ps.ChatSkill = c.Skill(SkillId.Sohbet);
        }

        private void NewDay()
        {
            Save.day++;
            if (CareerLogic.EnsureMissions(Save.career, Save.day))
                _hud.Toast("Yeni gün (Gün " + Save.day + ")! Günlük görevler yenilendi: Garaj > ŞOFÖR");
        }

        private void UpdateCareer(float dt)
        {
            var c = Save.career;
            // gün dönümü
            if (_dn.Time01 < _lastClock - 0.5f) NewDay();
            _lastClock = _dn.Time01;
            CareerLogic.TickFatigue(c, dt, _car.SpeedKmh > 3f);
            _ps.MoodDrain = CareerLogic.FatigueMoodPenalty(c);
            if (CareerLogic.Tired(c))
            {
                _tiredWarnT -= dt;
                if (_tiredWarnT <= 0f)
                {
                    _tiredWarnT = 75f;
                    _hud.Toast("Çok yorgunsun! Yolcular huzursuz. Garajda DİNLEN.");
                }
            }
            _careerHudT -= dt;
            if (_careerHudT <= 0f && _hud.Career != null)
            {
                _careerHudT = 0.5f;
                int fat = Mathf.RoundToInt(c.fatigue);
                string fc = fat >= 75 ? "#FF6B5A" : (fat >= 50 ? "#FFC24B" : "#BBBBBB");
                _hud.Career.text = "Şoför Sv." + c.level + "  " + c.xp + "/" + CareerLogic.XpToNext(c.level) + " XP"
                    + (c.skillPoints > 0 ? "  <color=#FFD21A>+" + c.skillPoints + "</color>" : "")
                    + "   <color=" + fc + ">Yorgunluk %" + fat + "</color>";
            }
        }

        /// <summary>Kırmızı ışıkta kavşağa girersen ceza (ve yolcu tepkisi).</summary>
        private void CheckRedLight(float dt)
        {
            if (_fineCooldown > 0f) _fineCooldown -= dt;
            var g = _world != null && _world.Layout != null ? _world.Layout.Graph : null;
            var lights = _world != null ? _world.Lights : null;
            if (g == null || lights == null || _car == null) return;
            Vector3 p = _car.transform.position;
            int inside = -1;
            for (int i = 0; i < g.Nodes.Count; i++)
            {
                var n = g.Nodes[i];
                if (Mathf.Abs(p.x - n.Pos.x) < n.HalfX && Mathf.Abs(p.z - n.Pos.y) < n.HalfZ) { inside = i; break; }
            }
            if (inside >= 0 && inside != _lastNode && _fineCooldown <= 0f && _car.SpeedKmh > 15f && _car.Gear >= 0)
            {
                var node = g.Nodes[inside];
                if (lights.HasLight(node.Id))
                {
                    Vector3 v = _car.Body.linearVelocity;
                    bool alongX = Mathf.Abs(v.x) > Mathf.Abs(v.z);
                    if (lights.State(node.Id, alongX) == 2)
                    {
                        float fine = CareerLogic.RedLightFine(_world.Def.FareMultiplier);
                        CareerLogic.ApplyFine(Save, fine, 10);
                        _fineCooldown = 6f;
                        _hud.Big("KIRMIZI IŞIK!", 1.8f);
                        _hud.Toast("Trafik cezası: " + Economy.Money(fine) + " (+10 ceza puanı)");
                        if (_audio != null) _audio.PlayOneShot(ProcAudio.Beep, 0.8f);
                        _ps.OnViolation(18f, "Kırmızıda geçtiniz! Dikkatli olun lütfen!");
                    }
                }
            }
            _lastNode = inside;
        }

        private void OnCrash(float dv, Vector3 point)
        {
            _rig.Shake(Mathf.Clamp01(dv / 10f));
            if (_audio != null) _audio.PlayOneShot(ProcAudio.Crash, Mathf.Clamp01(dv / 8f));
            Save.stats.crashes++;
            if (dv > 4f) _hud.Toast("Hasar: %" + Mathf.RoundToInt(Save.Current.damage * 100f));
        }

        private void PersistNow()
        {
            _saveTimer = 0f;
            if (Save != null) _saveSvc.Save(Save);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                PersistNow();
                if (_playing) OpenPause();
            }
        }

        private void OnApplicationQuit() => PersistNow();
    }
}
