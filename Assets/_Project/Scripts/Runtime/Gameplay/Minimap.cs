using System.Collections.Generic;
using Taksi.Core;
using UnityEngine;

namespace Taksi.Gameplay
{
    /// <summary>
    /// Yukarıdan ortografik kamera, sadece Minimap katmanını (sade harita mesh'i + simgeler + rota) çizer.
    /// Çıktı RenderTexture: HUD'daki yuvarlak harita ve araçtaki GPS ekranı bunu gösterir.
    /// </summary>
    public sealed class Minimap : MonoBehaviour
    {
        public RenderTexture Texture { get; private set; }
        public Camera Cam { get; private set; }
        public float Zoom = 110f;
        public bool RotateWithPlayer = true;

        private Transform _target;
        private Transform _arrow, _dest;
        private readonly List<Transform> _passengerIcons = new List<Transform>();
        private LineRenderer _route;
        private PassengerSystem _ps;
        private Material _iconMat;
        private int _frame;

        public void Init(PassengerSystem ps, int quality)
        {
            _ps = ps;
            int res = quality == 0 ? 256 : 384;
            Texture = new RenderTexture(res, res, 16) { name = "MiniHarita" };
            var camGo = new GameObject("HaritaKamerası");
            camGo.transform.SetParent(transform, false);
            Cam = camGo.AddComponent<Camera>();
            Cam.orthographic = true;
            Cam.orthographicSize = Zoom;
            Cam.cullingMask = Layers.MinimapMask;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.12f, 0.14f, 0.16f);
            Cam.targetTexture = Texture;
            Cam.nearClipPlane = 1f;
            Cam.farClipPlane = 800f;
            Cam.allowHDR = false;
            Cam.allowMSAA = false;
            Cam.enabled = false;
            _iconMat = MaterialLibrary.Unlit;

            _arrow = Icon("Ok", ArrowMesh(), new Color32(255, 214, 30, 255)).transform;
            _dest = Icon("Hedef", RingMesh(9f, 4f, new Color32(255, 70, 60, 255)), Color.white).transform;
            _dest.gameObject.SetActive(false);
            var lineGo = new GameObject("Rota");
            lineGo.layer = Layers.Minimap;
            lineGo.transform.SetParent(transform, false);
            _route = lineGo.AddComponent<LineRenderer>();
            _route.sharedMaterial = MaterialLibrary.Unlit;
            _route.widthMultiplier = 6f;
            _route.startColor = new Color(0.25f, 0.85f, 1f);
            _route.endColor = new Color(0.25f, 0.85f, 1f);
            _route.numCornerVertices = 2;
            _route.numCapVertices = 2;
            _route.alignment = LineAlignment.TransformZ;
            _route.useWorldSpace = true;
            _route.positionCount = 0;
            lineGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            if (ps != null) ps.RouteChanged += UpdateRoute;
        }

        public void SetTarget(Transform t) => _target = t;

        private GameObject Icon(string name, Mesh mesh, Color tint)
        {
            var go = new GameObject(name);
            go.layer = Layers.Minimap;
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _iconMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private static Mesh ArrowMesh()
        {
            var k = new MeshKit();
            var c = new Color32(255, 214, 30, 255);
            var dark = new Color32(20, 20, 20, 255);
            int a = k.AddVertex(new Vector3(0f, 0f, 11f), Vector3.up, dark, Vector2.zero, Vector4.zero, Vector4.zero);
            int b = k.AddVertex(new Vector3(8.5f, 0f, -8f), Vector3.up, dark, Vector2.zero, Vector4.zero, Vector4.zero);
            int d = k.AddVertex(new Vector3(-8.5f, 0f, -8f), Vector3.up, dark, Vector2.zero, Vector4.zero, Vector4.zero);
            k.Tri("unlit", a, b, d);
            int a2 = k.AddVertex(new Vector3(0f, 0.5f, 8.5f), Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
            int b2 = k.AddVertex(new Vector3(6.2f, 0.5f, -6f), Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
            int m2 = k.AddVertex(new Vector3(0f, 0.5f, -2.5f), Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
            int d2 = k.AddVertex(new Vector3(-6.2f, 0.5f, -6f), Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
            k.Tri("unlit", a2, b2, m2);
            k.Tri("unlit", a2, m2, d2);
            Material[] mats;
            return k.Build("OkMesh", out mats);
        }

        private static Mesh RingMesh(float r, float thick, Color32 c)
        {
            var k = new MeshKit();
            int seg = 20;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 o0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), o1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                int i0 = k.AddVertex(o0 * r, Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
                int i1 = k.AddVertex(o1 * r, Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
                int i2 = k.AddVertex(o1 * (r - thick), Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
                int i3 = k.AddVertex(o0 * (r - thick), Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
                k.Tri("unlit", i0, i2, i1);
                k.Tri("unlit", i0, i3, i2);
                // iç dolgu (küçük nokta)
                int c0 = k.AddVertex(Vector3.zero, Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
                int c1 = k.AddVertex(o0 * (r * 0.35f), Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
                int c2 = k.AddVertex(o1 * (r * 0.35f), Vector3.up, c, Vector2.zero, Vector4.zero, Vector4.zero);
                k.Tri("unlit", c0, c2, c1);
            }
            Material[] mats;
            return k.Build("Halka", out mats);
        }

        private static Mesh _dot;

        private Mesh Dot()
        {
            if (_dot != null) return _dot;
            var k = new MeshKit();
            var c = new Color32(60, 235, 110, 255);
            var dark = new Color32(15, 30, 20, 255);
            int seg = 14;
            for (int layer = 0; layer < 2; layer++)
            {
                float r = layer == 0 ? 7.5f : 5.5f;
                var col = layer == 0 ? dark : c;
                int center = k.AddVertex(new Vector3(0f, layer * 0.3f, 0f), Vector3.up, col, Vector2.zero, Vector4.zero, Vector4.zero);
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    int v0 = k.AddVertex(new Vector3(Mathf.Cos(a0) * r, layer * 0.3f, Mathf.Sin(a0) * r), Vector3.up, col, Vector2.zero, Vector4.zero, Vector4.zero);
                    int v1 = k.AddVertex(new Vector3(Mathf.Cos(a1) * r, layer * 0.3f, Mathf.Sin(a1) * r), Vector3.up, col, Vector2.zero, Vector4.zero, Vector4.zero);
                    k.Tri("unlit", center, v1, v0);
                }
            }
            Material[] mats;
            _dot = k.Build("Nokta", out mats);
            return _dot;
        }

        private void UpdateRoute()
        {
            if (_route == null || _ps == null) return;
            var r = _ps.Route;
            _route.positionCount = r.Count;
            for (int i = 0; i < r.Count; i++) _route.SetPosition(i, new Vector3(r[i].x, 5f, r[i].y));
        }

        private void LateUpdate()
        {
            if (_target == null || Cam == null) return;
            Vector3 p = _target.position;
            float yaw = RotateWithPlayer ? _target.eulerAngles.y : 0f;
            Cam.orthographicSize = Zoom;
            Cam.transform.position = new Vector3(p.x, 300f, p.z) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, Zoom * 0.35f);
            Cam.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            _arrow.position = new Vector3(p.x, 10f, p.z);
            _arrow.rotation = Quaternion.Euler(0f, _target.eulerAngles.y, 0f);
            float iconScale = Zoom / 110f;
            _arrow.localScale = Vector3.one * iconScale;

            // yolcu simgeleri
            int n = 0;
            if (_ps != null && _ps.Current == PassengerSystem.Phase.Searching)
            {
                foreach (var w in _ps.WaitingList)
                {
                    if (w.P == null) continue;
                    while (_passengerIcons.Count <= n) _passengerIcons.Add(Icon("Yolcu", Dot(), Color.white).transform);
                    var t = _passengerIcons[n++];
                    t.gameObject.SetActive(true);
                    var wp = w.P.transform.position;
                    t.position = new Vector3(wp.x, 8f, wp.z);
                    t.localScale = Vector3.one * iconScale;
                }
            }
            for (int i = n; i < _passengerIcons.Count; i++) _passengerIcons[i].gameObject.SetActive(false);
            bool hasDest = _ps != null && _ps.Destination != null;
            _dest.gameObject.SetActive(hasDest);
            if (hasDest)
            {
                _dest.position = new Vector3(_ps.Destination.Curb.x, 9f, _ps.Destination.Curb.y);
                _dest.localScale = Vector3.one * iconScale * (1f + Mathf.Sin(Time.time * 4f) * 0.12f);
            }
            if (_route != null) _route.widthMultiplier = 6f * iconScale;

            _frame++;
            if (_frame % 2 == 0) Cam.Render();
        }
    }
}
