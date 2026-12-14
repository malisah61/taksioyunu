using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Taksi.Gameplay;
using UnityEngine;
using UnityEngine.TestTools;

namespace Taksi.Tests
{
    /// <summary>
    /// Duman testi: oyunu gerçekten açar, sürer, yolcu alır, kamera ve gece modlarını dener, tüm illeri kurar
    /// ve ekran görüntülerini artifacts/screens altına kaydeder (CI'da indirilip incelenir).
    /// İstisna (exception) oluşursa test kırmızıya döner.
    /// </summary>
    public class SmokeTests
    {
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _exceptions = new List<string>();
        private string _dir;

        private void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception) _exceptions.Add(msg + "\n" + stack);
            else if (type == LogType.Error || type == LogType.Assert) _errors.Add(msg);
        }

        private void Shot(Camera cam, string name, int w = 1280, int h = 720)
        {
            // Kamera normalde LateUpdate'te araca yerleşir; eşyordam ondan önce çalıştığı için
            // görüntüden önce kamerayı aracın şimdiki konumuna oturt (yoksa hızlı giderken geride kalır).
            var gm = GameManager.Instance;
            if (gm != null && gm.Rig != null && gm.Rig.enabled) gm.Rig.Snap();
            var rt = new RenderTexture(w, h, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            var ui = gm != null ? gm.TestUiCamera : null;
            if (ui != null)
            {
                Canvas.ForceUpdateCanvases();
                ui.targetTexture = rt;
                ui.Render();
                ui.targetTexture = null;
            }
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
        }

        /// <summary>Arka koltuktaki yolcunun saçı tavan döşemesine girmesin; şoförün bilekleri simitte olsun.</summary>
        private static void CheckCabin(GameManager gm)
        {
            var car = gm.Car;
            var interior = ModelLibrary.Get("interior_" + car.Def.Id);
            Taksi.People.Person passenger = null, driver = null;
            foreach (var p in car.GetComponentsInChildren<Taksi.People.Person>(true))
            {
                if (p.Pose == Taksi.People.PersonPose.Drive) driver = p;
                else if (p.Pose == Taksi.People.PersonPose.CarSit || p.Pose == Taksi.People.PersonPose.CarSitTalk) passenger = p;
            }
            Assert.IsNotNull(passenger, "Arka koltukta oturan yolcu yok");
            float head = car.transform.InverseTransformPoint(passenger.BoneWorld("Head")).y;
            float foot = car.transform.InverseTransformPoint(passenger.BoneWorld("foot_l")).y;
            float hair = head + (passenger.Female ? 0.21f : 0.23f);
            if (interior != null && interior.HasAnchor("liner_rear_R"))
            {
                float liner = interior.GetAnchor("liner_rear_R").Pos.y;
                float floor = interior.HasAnchor("floor_rear") ? interior.GetAnchor("floor_rear").Pos.y : 0f;
                Debug.Log("[Duman] Yolcu saç üstü " + hair.ToString("0.000") + " m, tavan döşemesi " + liner.ToString("0.000") +
                          " m; ayak bileği " + foot.ToString("0.000") + " m, taban " + floor.ToString("0.000") + " m");
                Assert.Less(hair, liner + 0.02f, "Yolcunun başı tavandan çıkıyor");
                Assert.Greater(foot, floor - 0.03f, "Yolcunun ayakları tabandan aşağı iniyor");
            }
            if (driver != null && driver.HandTargetL != null && driver.HandTargetR != null)
            {
                float dl = Vector3.Distance(driver.BoneWorld("hand_l"), driver.HandTargetL.position);
                float dr = Vector3.Distance(driver.BoneWorld("hand_r"), driver.HandTargetR.position);
                Debug.Log("[Duman] Şoför bilek-simit uzaklığı: sol " + dl.ToString("0.000") + " m, sağ " + dr.ToString("0.000") + " m");
                Assert.Less(Mathf.Max(dl, dr), 0.09f, "Şoförün elleri direksiyona yetişmiyor");
            }
        }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Game_Boots_Drives_PicksUp_AndRenders()
        {
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += OnLog;
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "artifacts", "screens"));
            Directory.CreateDirectory(_dir);
            try
            {
                GameManager gm = null;
                for (int i = 0; i < 200 && (gm == null || !gm.Ready); i++)
                {
                    gm = GameManager.Instance;
                    if (gm == null && i == 5) new GameObject("TaksiOyunu").AddComponent<GameManager>();
                    yield return null;
                }
                Assert.IsNotNull(gm, "GameManager kurulmadı");
                Assert.IsTrue(gm.Ready, "Oyun hazır olmadı");
                Assert.IsNotNull(gm.Car, "Taksi oluşmadı");

                var cam = gm.MainCamera;
                gm.TestUiOnCamera(true);
                gm.TestSetTime(0.40f);
                yield return Frames(5);
                Shot(cam, "01_ana_menu");

                gm.TestBeginPlay();
                gm.Rig.SetMode(CamMode.Chase);
                yield return Frames(20);
                Shot(cam, "02_dis_kamera");

                // sür: gaz 3 saniye (oyun zamanı)
                Vector3 start = gm.Car.transform.position;
                float t0 = Time.time;
                gm.TestThrottle = 1f;
                while (Time.time - t0 < 4f) yield return new WaitForFixedUpdate();
                Debug.Log("[Duman] Gaz sonrası hız " + gm.Car.SpeedKmh.ToString("0") + " km/s, vites " + gm.Car.Gear + ", devir " + gm.Car.Rpm.ToString("0") + ", yerde " + gm.Car.Grounded);
                gm.TestThrottle = 0f;
                yield return Frames(2);
                Shot(cam, "03_surus");
                float moved = Vector3.Distance(start, gm.Car.transform.position);
                Debug.Log("[Duman] Gidilen mesafe: " + moved.ToString("0.0") + " m, hız " + gm.Car.SpeedKmh.ToString("0") + " km/s");
                Assert.Greater(moved, 2f, "Araç gaza basınca hareket etmedi");

                gm.Rig.SetMode(CamMode.Cockpit);
                yield return Frames(10);
                Shot(cam, "04_kokpit");
                gm.TestLookYaw = 150f;
                yield return Frames(3);
                Shot(cam, "05_kokpit_arka");
                gm.TestLookYaw = float.NaN;

                // yolcu al
                gm.Rig.SetMode(CamMode.Chase);
                bool placed = false;
                for (int i = 0; i < 60 && !placed; i++)
                {
                    placed = gm.TestPlaceNearWaitingPassenger();
                    yield return null;
                }
                Assert.IsTrue(placed, "Bekleyen yolcu oluşmadı");
                yield return Frames(3);
                Shot(cam, "06_yolcu_bekliyor");
                float tb = Time.time;
                gm.TestBrake = 0f;
                gm.TestThrottle = 0f;
                bool doorShot = false;
                while (Time.time - tb < 14f && gm.Passengers.Current != PassengerSystem.Phase.Riding)
                {
                    // biniş sırasında kapı açıkken bir kare (yolcu oturuyor)
                    if (!doorShot && gm.Visuals != null && gm.Visuals.RearDoorOpen > 0.85f)
                    {
                        doorShot = true;
                        yield return Frames(8);
                        Shot(cam, "06b_kapi_acik_biniyor");
                    }
                    yield return null;
                }
                Debug.Log("[Duman] Kapı açıldı mı: " + doorShot);
                Debug.Log("[Duman] Yolcu durumu: " + gm.Passengers.Current + ", hedef: " + (gm.Passengers.Destination != null ? gm.Passengers.Destination.Name : "-"));
                Assert.AreEqual(PassengerSystem.Phase.Riding, gm.Passengers.Current, "Yolcu binmedi");
                yield return Frames(5);
                Shot(cam, "07_yolculuk");
                // araç içi: yolcunun başı tavanın altında, şoförün elleri direksiyonda mı?
                CheckCabin(gm);
                gm.Rig.enabled = false;
                var ct = gm.Car.transform;
                cam.transform.position = ct.TransformPoint(new Vector3(2.4f, 1.3f, -0.35f));
                cam.transform.LookAt(ct.TransformPoint(new Vector3(0f, 0.95f, -0.45f)));
                yield return Frames(3);
                Shot(cam, "07b_icerisi_yandan");
                cam.transform.position = ct.TransformPoint(new Vector3(-1.5f, 1.35f, 2.7f));
                cam.transform.LookAt(ct.TransformPoint(new Vector3(-0.3f, 1.0f, -0.3f)));
                yield return Frames(3);
                Shot(cam, "07c_sofor_onden");
                gm.Rig.enabled = true;
                gm.Rig.SetMode(CamMode.Cockpit);
                yield return Frames(5);
                Shot(cam, "08_yolculuk_kokpit");

                // hedefe bırak: yolcu inmeli, para artmalı
                float money0 = gm.Save.money;
                gm.Rig.SetMode(CamMode.Chase);
                Assert.IsTrue(gm.TestPlaceAtDestination(), "Yolculuğun hedefi yok");
                float td = Time.time;
                while (Time.time - td < 8f && gm.Passengers.Current == PassengerSystem.Phase.Riding) yield return null;
                Debug.Log("[Duman] Varış sonrası durum: " + gm.Passengers.Current + ", para " + money0.ToString("0") + " -> " + gm.Save.money.ToString("0"));
                Assert.AreNotEqual(PassengerSystem.Phase.Riding, gm.Passengers.Current, "Yolcu hedefte inmedi");
                Assert.Greater(gm.Save.money, money0, "Yolculuktan para kazanılmadı");
                yield return Frames(6);
                Shot(cam, "08b_varis");
                float ta = Time.time;
                while (Time.time - ta < 2.6f) yield return null;
                Shot(cam, "08c_yolcu_indi");
                // özet paneli ve konuşma balonu kaybolsun (gerçek zamanla 4,5 sn)
                float tw = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - tw < 5f) yield return null;

                // gece
                gm.TestSetTime(0.93f);
                gm.Rig.SetMode(CamMode.Chase);
                yield return Frames(10);
                Shot(cam, "09_gece");
                gm.Rig.SetMode(CamMode.Cockpit);
                yield return Frames(5);
                Shot(cam, "10_gece_kokpit");

                // kuşbakışı şehir
                gm.TestSetTime(0.42f);
                gm.Rig.enabled = false;
                var p = gm.Car.transform.position;
                cam.transform.position = p + new Vector3(-70f, 85f, -90f);
                cam.transform.LookAt(p + new Vector3(30f, 0f, 40f));
                yield return Frames(3);
                Shot(cam, "11_sehir_havadan");
                gm.Rig.enabled = true;

                // mini harita dokusu
                var mapRt = gm.Map.Texture;
                if (mapRt != null)
                {
                    var old = RenderTexture.active;
                    RenderTexture.active = mapRt;
                    var tex = new Texture2D(mapRt.width, mapRt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, mapRt.width, mapRt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = old;
                    File.WriteAllBytes(Path.Combine(_dir, "12_mini_harita.png"), tex.EncodeToPNG());
                }

                // garaj menüsü
                gm.TestOpenGarage(0);
                yield return Frames(3);
                Shot(cam, "13_garaj");
                gm.TestOpenGarage(1);
                yield return Frames(3);
                Shot(cam, "13b_garaj_yukseltmeler");
                gm.TestOpenGarage(2);
                yield return Frames(3);
                Shot(cam, "13c_garaj_iller");
                gm.TestOpenGarage(3);
                yield return Frames(3);
                Shot(cam, "13d_garaj_sofor");
                gm.TestCloseMenus();
                // yakın çekim: bir insanın yüzü ve vücudu
                var person = Object.FindAnyObjectByType<Taksi.People.Person>();
                if (person != null)
                {
                    gm.Rig.enabled = false;
                    Vector3 pp = person.transform.position;
                    Vector3 fwd = person.transform.forward;
                    cam.transform.position = pp + fwd * 2.3f + Vector3.up * 1.45f + person.transform.right * 0.4f;
                    cam.transform.LookAt(pp + Vector3.up * 1.05f);
                    yield return Frames(3);
                    Shot(cam, "15_insan_yakin");
                    gm.Rig.enabled = true;
                }

                // tüm iller kuruluyor mu?
                string[] cities = { "antalya", "izmir", "ankara", "istanbul" };
                foreach (var id in cities)
                {
                    float tc = Time.realtimeSinceStartup;
                    gm.TestStartCity(id);
                    Debug.Log("[Duman] " + id + " kuruldu: " + (Time.realtimeSinceStartup - tc).ToString("0.00") + " sn");
                    gm.Rig.SetMode(CamMode.Chase);
                    yield return Frames(8);
                    gm.Rig.enabled = false;
                    var cp = gm.Car.transform.position;
                    cam.transform.position = cp + new Vector3(-60f, 55f, -75f);
                    cam.transform.LookAt(cp + new Vector3(10f, 0f, 20f));
                    yield return Frames(2);
                    Shot(cam, "14_il_" + id);
                    gm.Rig.enabled = true;
                }
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                File.WriteAllText(Path.Combine(_dir ?? ".", "log_hatalar.txt"),
                    "HATALAR (" + _errors.Count + "):\n" + string.Join("\n", _errors) + "\n\nİSTİSNALAR (" + _exceptions.Count + "):\n" + string.Join("\n\n", _exceptions));
            }
            Assert.AreEqual(0, _exceptions.Count, "Çalışma anında istisna: " + (_exceptions.Count > 0 ? _exceptions[0] : ""));
        }
    }
}
