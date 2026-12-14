using Taksi.Core;
using Taksi.People;
using Taksi.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Taksi.Vehicles
{
    /// <summary>Kütüphanedeki modellerden oyuncu taksisini (kokpitli) ve trafik araçlarını kurar.</summary>
    public static class CarFactory
    {
        public static readonly Color TaxiYellow = new Color(1f, 0.76f, 0.04f);

        public static CarController BuildPlayer(CarDef def, CarState state, string plate, Transform parent, Texture gpsTexture, int quality)
        {
            ModelLibrary.EnsureLoaded("cars");
            var body = ModelLibrary.Get("taxi_" + def.Id);
            var interior = ModelLibrary.Get("interior_" + def.Id);
            var root = new GameObject("Taksi_" + def.Id);
            root.transform.SetParent(parent, false);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = def.Mass;

            // çarpıştırıcılar: alt gövde + kabin
            Vector3 dims = body.GetAnchor("dims").Pos;
            float W = dims.x, top = dims.y, L = dims.z;
            float belt = body.GetAnchor("hood").Pos.y;
            var pm = new PhysicsMaterial("TK_Car") { dynamicFriction = 0.2f, staticFriction = 0.25f, bounciness = 0.1f };
            var lower = root.AddComponent<BoxCollider>();
            lower.center = new Vector3(0f, (0.34f + belt) * 0.5f, 0f);
            lower.size = new Vector3(W - 0.06f, belt - 0.34f, L - 0.08f);
            lower.sharedMaterial = pm;
            var cabin = root.AddComponent<BoxCollider>();
            cabin.center = new Vector3(0f, (belt + top) * 0.5f, -0.15f);
            cabin.size = new Vector3(W - 0.32f, top - belt, L * 0.48f);
            cabin.sharedMaterial = pm;

            // gövde (kendi mesh kopyası: göçük için)
            var bodyGo = new GameObject("Gövde");
            bodyGo.transform.SetParent(root.transform, false);
            var mesh = body.BuildMesh();
            bodyGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var bodyR = bodyGo.AddComponent<MeshRenderer>();
            bodyR.sharedMaterials = body.Materials();
            var deformer = bodyGo.AddComponent<MeshDeformer>();
            deformer.Init(mesh);

            var vis = root.AddComponent<CarVisuals>();
            vis.BodyRenderer = bodyR;
            vis.Paint = TaxiYellow;
            vis.TopSpeedKmh = Mathf.Ceil(def.TopSpeedKmh / 20f) * 20f;

            // plakalar
            var plateKit = new MeshKit();
            foreach (var pn in new[] { "plate_front", "plate_rear" })
            {
                if (!body.HasAnchor(pn)) continue;
                var a = body.GetAnchor(pn);
                var basis = Matrix4x4.TRS(a.Pos, a.Rot, Vector3.one);
                PixelFont.Add(plateKit, "vc", plate, 0.0094f, basis, MeshKit.C("#101010", 60));
            }
            plateKit.Spawn("Plaka", root.transform, 0, false);

            // kokpit
            if (interior != null)
            {
                var ir = new GameObject("İç");
                ir.layer = Layers.Interior;
                ir.transform.SetParent(root.transform, false);
                ir.AddComponent<MeshFilter>().sharedMesh = interior.Mesh;
                var irr = ir.AddComponent<MeshRenderer>();
                irr.sharedMaterials = interior.Materials();
                irr.shadowCastingMode = ShadowCastingMode.Off;
                vis.InteriorRoot = ir.transform;
                BuildCockpit(vis, ir.transform, interior, gpsTexture, quality);

                // sürücü (oyuncunun şoförü): direksiyonda, sürüş hareketi
                if (interior.HasAnchor("cam_driver"))
                {
                    var drv = PersonFactory.Build(61, root.transform, false, 0, 1);
                    drv.name = "Şoför";
                    drv.PlayNow(PersonPose.Drive);
                    // baş kemiği: model verisindeki sürücü noktası (koltuğa yaslı, eller simide yetişir);
                    // eski modellerde gözün ~10 cm altı, biraz arkası
                    Vector3 headAt = interior.HasAnchor("driver_head")
                        ? interior.GetAnchor("driver_head").Pos
                        : interior.GetAnchor("cam_driver").Pos - new Vector3(0f, 0.10f, 0.05f);
                    Vector3 head = root.transform.InverseTransformPoint(drv.BoneWorld("Head"));
                    drv.transform.localPosition = headAt - head;
                    drv.transform.localRotation = Quaternion.identity;
                    // eller direksiyon simidinde (simitle birlikte döner, tam kilitte ±85°'de kalır)
                    if (vis.SteeringWheel != null)
                    {
                        var grip = new GameObject("Tutamaklar").transform;
                        grip.SetParent(vis.SteeringWheel.parent, false);
                        grip.localPosition = vis.SteeringWheel.localPosition;
                        grip.localRotation = vis.SteeringBase;
                        vis.GripRoot = grip;
                        drv.HandTargetL = GripPoint(grip, "TutamakSol", -0.155f);
                        drv.HandTargetR = GripPoint(grip, "TutamakSag", 0.155f);
                        drv.PlayNow(PersonPose.Drive);
                    }
                    foreach (var t in drv.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Interior;
                    drv.SetShadows(quality > 0);
                    vis.Driver = drv;
                }
            }

            // sağ arka kapı (yolcu iner-biner)
            if (ModelLibrary.Has("door_" + def.Id) && body.HasAnchor("door_RR_hinge"))
            {
                var dm = ModelLibrary.Get("door_" + def.Id);
                var dgo = new GameObject("KapıSağArka");
                dgo.transform.SetParent(root.transform, false);
                dgo.transform.localPosition = body.GetAnchor("door_RR_hinge").Pos;
                dgo.AddComponent<MeshFilter>().sharedMesh = dm.Mesh;
                var dr = dgo.AddComponent<MeshRenderer>();
                dr.sharedMaterials = dm.Materials();
                vis.RearDoor = dgo.transform;
                vis.RearDoorRenderer = dr;
            }

            // farlar: gece spot ışığı + yerde parıltı
            var hood = body.GetAnchor("head_L").Pos;
            if (quality >= 1)
            {
                var spotGo = new GameObject("FarIşığı");
                spotGo.transform.SetParent(root.transform, false);
                spotGo.transform.localPosition = new Vector3(0f, hood.y, L * 0.5f - 0.1f);
                spotGo.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
                var spot = spotGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 48f;
                spot.spotAngle = 78f;
                spot.intensity = 2.4f;
                spot.color = new Color(1f, 0.95f, 0.86f);
                spot.shadows = LightShadows.None;
                spot.renderMode = LightRenderMode.ForcePixel;
                spot.enabled = false;
                vis.HeadSpot = spot;
            }
            var glowKit = new MeshKit();
            glowKit.GlowRect("pool", -2.6f, L * 0.5f + 0.5f, 2.6f, L * 0.5f + 14f, 0.04f, new Color32(255, 236, 200, 120));
            var glow = glowKit.Spawn("FarParıltısı", root.transform, 0, false);
            if (glow != null)
            {
                var gr = glow.GetComponent<MeshRenderer>();
                gr.enabled = false;
                vis.HeadGlow = gr;
            }

            var car = root.AddComponent<CarController>();
            car.Init(def, state, body, deformer);
            vis.Init(car);
            var audio = root.AddComponent<CarAudio>();
            audio.Init(car);
            vis.DoorSlam += () => audio.PlayOneShot(ProcAudio.Door, 0.75f);
            deformer.ApplySavedDamage(state.damage, def.Id.GetHashCode());
            return car;
        }

        /// <summary>Direksiyon simidinde saat 10:30 / 1:30 konumunda, sürücüye bakan tutma noktası.</summary>
        private static Transform GripPoint(Transform wheel, string name, float x)
        {
            var g = new GameObject(name).transform;
            g.SetParent(wheel, false);
            g.localPosition = new Vector3(x, 0.04f, 0.095f);
            return g;
        }

        private static void BuildCockpit(CarVisuals vis, Transform ir, ModelData interior, Texture gpsTexture, int quality)
        {
            ModelData sw = ModelLibrary.Get("steering_wheel");
            if (sw != null && interior.HasAnchor("steer_pivot"))
            {
                var a = interior.GetAnchor("steer_pivot");
                var go = new GameObject("Direksiyon");
                go.layer = Layers.Interior;
                go.transform.SetParent(ir, false);
                go.transform.localPosition = a.Pos;
                go.transform.localRotation = a.Rot;
                go.AddComponent<MeshFilter>().sharedMesh = sw.Mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = sw.Materials();
                r.shadowCastingMode = ShadowCastingMode.Off;
                vis.SteeringWheel = go.transform;
                vis.SteeringBase = a.Rot;
            }
            var nd = ModelLibrary.Get("needle");
            if (nd != null)
            {
                foreach (var gname in new[] { "gauge_speed", "gauge_rpm" })
                {
                    if (!interior.HasAnchor(gname)) continue;
                    var a = interior.GetAnchor(gname);
                    var go = new GameObject(gname);
                    go.layer = Layers.Interior;
                    go.transform.SetParent(ir, false);
                    go.transform.localPosition = a.Pos;
                    go.transform.localRotation = a.Rot;
                    go.AddComponent<MeshFilter>().sharedMesh = nd.Mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterials = nd.Materials();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (gname == "gauge_speed") { vis.NeedleSpeed = go.transform; vis.NeedleSpeedBase = a.Rot; }
                    else { vis.NeedleRpm = go.transform; vis.NeedleRpmBase = a.Rot; }
                }
                // iki kadran arası dijital hız/vites
                var gs = interior.GetAnchor("gauge_speed");
                var grp = interior.GetAnchor("gauge_rpm");
                var mid = (gs.Pos + grp.Pos) * 0.5f;
                var c = UIKit.WorldCanvas("GöstergeEkranı", ir, mid + gs.Rot * new Vector3(0f, 0f, -0.002f), gs.Rot, new Vector2(120f, 120f), 0.06f, Layers.Interior);
                var t = UIKit.Label(c.transform, "0\n1", 34, new Color(0.85f, 0.93f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold, false);
                t.lineSpacing = 0.9f;
                vis.ClusterText = t;
            }
            if (interior.HasAnchor("taximeter_screen"))
            {
                var a = interior.GetAnchor("taximeter_screen");
                var c = UIKit.WorldCanvas("Taksimetre", ir, a.Pos, a.Rot, new Vector2(280f, 76f), 0.14f, Layers.Interior);
                var t = UIKit.Label(c.transform, "BOŞ", 50, new Color(1f, 0.22f, 0.12f), TextAnchor.MiddleCenter, FontStyle.Bold, false);
                vis.TaximeterText = t;
            }
            if (interior.HasAnchor("gps_screen") && gpsTexture != null)
            {
                var a = interior.GetAnchor("gps_screen");
                var c = UIKit.WorldCanvas("GPS", ir, a.Pos, a.Rot, new Vector2(220f, 130f), 0.22f, Layers.Interior);
                var rt = UIKit.Stretch("Harita", c.transform);
                var raw = rt.gameObject.AddComponent<RawImage>();
                raw.texture = gpsTexture;
                raw.uvRect = new UnityEngine.Rect(0f, 0.2f, 1f, 0.6f);
                raw.raycastTarget = false;
                vis.GpsImage = raw;
            }
            if (interior.HasAnchor("rear_mirror") && quality >= 1)
            {
                var a = interior.GetAnchor("rear_mirror");
                var rtex = new RenderTexture(256, 80, 16) { name = "Dikiz" };
                var camGo = new GameObject("DikizKamerası");
                camGo.transform.SetParent(ir, false);
                camGo.transform.localPosition = a.Pos + new Vector3(0f, 0.05f, -0.2f);
                camGo.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
                var cam = camGo.AddComponent<Camera>();
                cam.targetTexture = rtex;
                cam.fieldOfView = 26f;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 140f;
                cam.cullingMask = Layers.MainCameraMask;
                cam.enabled = false;
                vis.MirrorCamera = cam;
                var c = UIKit.WorldCanvas("Ayna", ir, a.Pos + Quaternion.Euler(6f, 0f, 0f) * new Vector3(0f, 0f, 0.0005f), Quaternion.Euler(6f, 0f, 0f), new Vector2(230f, 60f), 0.23f, Layers.Interior);
                var rt = UIKit.Stretch("Görüntü", c.transform);
                var raw = rt.gameObject.AddComponent<RawImage>();
                raw.texture = rtex;
                raw.uvRect = new UnityEngine.Rect(1f, 0f, -1f, 1f);   // ayna: yatay çevir
                raw.raycastTarget = false;
            }
        }

        /// <summary>Trafik aracı: kinematik gövde, paylaşılan mesh, rengi MPB ile.</summary>
        public static GameObject BuildTrafficVisual(string id, Transform parent, out Renderer bodyRenderer, out Transform[] wheels, out Vector3 dims)
        {
            ModelLibrary.EnsureLoaded("cars");
            var body = ModelLibrary.Get("car_" + id);
            var root = new GameObject("Araç_" + id);
            root.transform.SetParent(parent, false);
            var bgo = new GameObject("Gövde");
            bgo.transform.SetParent(root.transform, false);
            bgo.AddComponent<MeshFilter>().sharedMesh = body.Mesh;
            var r = bgo.AddComponent<MeshRenderer>();
            r.sharedMaterials = body.Materials();
            bodyRenderer = r;
            dims = body.GetAnchor("dims").Pos;
            wheels = new Transform[4];
            var wm = ModelLibrary.Get("wheel_" + id);
            string[] names = { "wheel_FL", "wheel_FR", "wheel_RL", "wheel_RR" };
            for (int i = 0; i < 4; i++)
            {
                var a = body.GetAnchor(names[i]);
                var w = new GameObject(names[i]);
                w.transform.SetParent(root.transform, false);
                w.transform.localPosition = a.Pos;
                var m = new GameObject("Model");
                m.transform.SetParent(w.transform, false);
                if (a.Pos.x < 0f) m.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                if (wm != null)
                {
                    m.AddComponent<MeshFilter>().sharedMesh = wm.Mesh;
                    var wr = m.AddComponent<MeshRenderer>();
                    wr.sharedMaterials = wm.Materials();
                    wr.shadowCastingMode = ShadowCastingMode.Off;
                }
                wheels[i] = w.transform;
            }
            return root;
        }
    }
}
