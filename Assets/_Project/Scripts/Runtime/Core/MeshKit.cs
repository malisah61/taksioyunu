using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Taksi
{
    /// <summary>
    /// Çalışma zamanında mesh birleştirici. Modelleri dönüşüm + renk değişimiyle tek mesh'te toplar
    /// (bina blokları, yollar, mini harita). Alt mesh'ler malzeme yuvasına göre ayrılır.
    /// </summary>
    public sealed class MeshKit
    {
        public readonly List<Vector3> Pos = new List<Vector3>(4096);
        public readonly List<Vector3> Nrm = new List<Vector3>(4096);
        public readonly List<Vector2> Uv = new List<Vector2>(4096);
        public readonly List<Color32> Col = new List<Color32>(4096);
        public readonly List<Vector4> Ext = new List<Vector4>(4096);
        public readonly List<Vector4> Ext2 = new List<Vector4>(4096);
        private readonly Dictionary<string, List<int>> _subs = new Dictionary<string, List<int>>();
        private readonly List<string> _order = new List<string>();

        public int VertexCount => Pos.Count;

        private List<int> Sub(string slot)
        {
            List<int> l;
            if (!_subs.TryGetValue(slot, out l))
            {
                l = new List<int>(8192);
                _subs[slot] = l;
                _order.Add(slot);
            }
            return l;
        }

        private static readonly Vector4 Zero4 = Vector4.zero;

        public int AddVertex(Vector3 p, Vector3 n, Color32 c, Vector2 uv, Vector4 ext, Vector4 ext2)
        {
            Pos.Add(p);
            Nrm.Add(n);
            Col.Add(c);
            Uv.Add(uv);
            Ext.Add(ext);
            Ext2.Add(ext2);
            return Pos.Count - 1;
        }

        /// <summary>Hazır köşelerle üçgen (sıra olduğu gibi).</summary>
        public void Tri(string slot, int a, int b, int c)
        {
            var s = Sub(slot);
            s.Add(a); s.Add(b); s.Add(c);
        }

        public void Quad(string slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color32 col)
        {
            Quad(slot, a, b, c, d, n, col, Zero4, Zero4);
        }

        /// <summary>a,b,c,d saat yönünde (normal tarafından bakınca) — Unity ön yüz kuralı.</summary>
        public void Quad(string slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color32 col, Vector4 ext, Vector4 ext2)
        {
            var uv = new Vector2(0.5f, 0.5f);
            int i0 = AddVertex(a, n, col, uv, ext, ext2);
            int i1 = AddVertex(b, n, col, uv, ext, ext2);
            int i2 = AddVertex(c, n, col, uv, ext, ext2);
            int i3 = AddVertex(d, n, col, uv, ext, ext2);
            // ön yüz kontrolü: cross(b-a, c-a) normal yönünde olmalı
            var s = Sub(slot);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0f)
            {
                s.Add(i0); s.Add(i1); s.Add(i2);
                s.Add(i0); s.Add(i2); s.Add(i3);
            }
            else
            {
                s.Add(i0); s.Add(i2); s.Add(i1);
                s.Add(i0); s.Add(i3); s.Add(i2);
            }
        }

        /// <summary>Yatay dikdörtgen (yukarı bakan).</summary>
        public void FlatRect(string slot, float x0, float z0, float x1, float z1, float y, Color32 col)
        {
            Quad(slot, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Vector3.up, col);
        }

        public void FlatRect(string slot, float x0, float z0, float x1, float z1, float y, Color32 col, Vector4 ext, Vector4 ext2)
        {
            Quad(slot, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Vector3.up, col, ext, ext2);
        }

        /// <summary>UV'li yatay dikdörtgen (parıltı dokusu için 0..1).</summary>
        public void GlowRect(string slot, float x0, float z0, float x1, float z1, float y, Color32 col)
        {
            var n = Vector3.up;
            int i0 = AddVertex(new Vector3(x0, y, z0), n, col, new Vector2(0f, 0f), Zero4, Zero4);
            int i1 = AddVertex(new Vector3(x0, y, z1), n, col, new Vector2(0f, 1f), Zero4, Zero4);
            int i2 = AddVertex(new Vector3(x1, y, z1), n, col, new Vector2(1f, 1f), Zero4, Zero4);
            int i3 = AddVertex(new Vector3(x1, y, z0), n, col, new Vector2(1f, 0f), Zero4, Zero4);
            var s = Sub(slot);
            s.Add(i0); s.Add(i1); s.Add(i2);
            s.Add(i0); s.Add(i2); s.Add(i3);
        }

        /// <summary>Döndürülmüş yatay dikdörtgen: merkez, yön (uzunluk ekseni), uzunluk, genişlik.</summary>
        public void OrientedRect(string slot, Vector3 center, Vector3 dir, float length, float width, Color32 col)
        {
            dir.y = 0f;
            dir.Normalize();
            var right = new Vector3(dir.z, 0f, -dir.x);
            Vector3 hl = dir * (length * 0.5f), hw = right * (width * 0.5f);
            Quad(slot, center - hl - hw, center + hl - hw, center + hl + hw, center - hl + hw, Vector3.up, col);
        }

        /// <summary>Eksene hizalı kutu (alt yüz hariç).</summary>
        public void Box(string slot, Vector3 min, Vector3 max, Color32 top, Color32 side, bool bottom = false)
        {
            float x0 = min.x, y0 = min.y, z0 = min.z, x1 = max.x, y1 = max.y, z1 = max.z;
            FlatRect(slot, x0, z0, x1, z1, y1, top);
            Quad(slot, new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.back, side);
            Quad(slot, new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), Vector3.forward, side);
            Quad(slot, new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), Vector3.left, side);
            Quad(slot, new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right, side);
            if (bottom) Quad(slot, new Vector3(x0, y0, z1), new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), Vector3.down, side);
        }

        /// <summary>
        /// Model ekle. recolor: boya maskeli köşeler (Ext.x > 0.5) bu renge boyanır (bina cephesi).
        /// </summary>
        public void AddModel(ModelData m, Matrix4x4 trs, Color32? recolor = null)
        {
            if (m == null) return;
            int baseIdx = Pos.Count;
            var nm = trs.inverse.transpose;
            bool mirror = trs.determinant < 0f;
            int v = m.Pos.Length;
            for (int i = 0; i < v; i++)
            {
                Pos.Add(trs.MultiplyPoint3x4(m.Pos[i]));
                Nrm.Add(nm.MultiplyVector(m.Nrm[i]).normalized);
                Uv.Add(m.Uv != null ? m.Uv[i] : new Vector2(0.5f, 0.5f));
                var e = m.Ext[i];
                var c = m.Col[i];
                if (recolor.HasValue && e.x > 0.5f)
                {
                    var rc = recolor.Value;
                    c = new Color32((byte)(rc.r * c.r / 255), (byte)(rc.g * c.g / 255), (byte)(rc.b * c.b / 255), c.a);
                    e.x = 0f;
                }
                Col.Add(c);
                Ext.Add(e);
                Ext2.Add(m.Ext2[i]);
            }
            for (int s = 0; s < m.SubIndices.Length; s++)
            {
                var dst = Sub(m.SubMaterials[s]);
                var src = m.SubIndices[s];
                if (!mirror)
                {
                    for (int k = 0; k < src.Length; k++) dst.Add(src[k] + baseIdx);
                }
                else
                {
                    for (int k = 0; k < src.Length; k += 3)
                    {
                        dst.Add(src[k] + baseIdx);
                        dst.Add(src[k + 2] + baseIdx);
                        dst.Add(src[k + 1] + baseIdx);
                    }
                }
            }
        }

        public Mesh Build(string name, out Material[] materials)
        {
            var mesh = new Mesh { name = name };
            if (Pos.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(Pos);
            mesh.SetNormals(Nrm);
            mesh.SetUVs(0, Uv);
            mesh.SetColors(Col);
            mesh.SetUVs(2, Ext);
            mesh.SetUVs(3, Ext2);
            mesh.subMeshCount = _order.Count;
            materials = new Material[_order.Count];
            for (int i = 0; i < _order.Count; i++)
            {
                mesh.SetTriangles(_subs[_order[i]], i, false);
                materials[i] = SlotMaterial(_order[i]);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material SlotMaterial(string slot)
        {
            switch (slot)
            {
                case "atlas": return MaterialLibrary.Atlas;
                case "unlit": return MaterialLibrary.Unlit;
                case "pool": return MaterialLibrary.LampPool;
                case "sea": return MaterialLibrary.Sea;
                default: return MaterialLibrary.Vertex;
            }
        }

        /// <summary>Mesh'i bir GameObject olarak sahneye koyar.</summary>
        public GameObject Spawn(string name, Transform parent, int layer = 0, bool shadows = true)
        {
            if (Pos.Count == 0) return null;
            Material[] mats;
            var mesh = Build(name, out mats);
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        public void Clear()
        {
            Pos.Clear(); Nrm.Clear(); Uv.Clear(); Col.Clear(); Ext.Clear(); Ext2.Clear();
            _subs.Clear();
            _order.Clear();
        }

        public static Color32 C(string hex, byte alpha = 60)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) c = Color.magenta;
            var c32 = (Color32)c;
            c32.a = alpha;
            return c32;
        }

        public static Color32 C(Color c, float smooth)
        {
            var c32 = (Color32)c;
            c32.a = (byte)(Mathf.Clamp01(smooth) * 255);
            return c32;
        }
    }
}
