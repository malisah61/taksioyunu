using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Taksi
{
    public struct Anchor
    {
        public Vector3 Pos;
        public Vector3 Euler;
        public Quaternion Rot => Quaternion.Euler(Euler);
    }

    /// <summary>Çözülmüş model: Unity Mesh + birleştirme/deforme için ham diziler + bağlama noktaları.</summary>
    public sealed class ModelData
    {
        public string Name;
        public Vector3[] Pos;
        public Vector3[] Nrm;
        public Vector2[] Uv;          // null olabilir
        public Color32[] Col;
        public Vector4[] Ext;
        public Vector4[] Ext2;
        public string[] SubMaterials;
        public int[][] SubIndices;
        public Dictionary<string, Anchor> Anchors = new Dictionary<string, Anchor>();
        public Bounds Bounds;
        private Mesh _mesh;

        public bool HasAnchor(string n) => Anchors.ContainsKey(n);

        public Anchor GetAnchor(string n)
        {
            Anchor a;
            if (Anchors.TryGetValue(n, out a)) return a;
            return new Anchor { Pos = Vector3.zero, Euler = Vector3.zero };
        }

        public Mesh Mesh
        {
            get
            {
                if (_mesh == null) _mesh = BuildMesh();
                return _mesh;
            }
        }

        public Mesh BuildMesh()
        {
            var m = new Mesh { name = Name };
            if (Pos.Length > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(Pos);
            m.SetNormals(Nrm);
            if (Uv != null) m.SetUVs(0, Uv);
            m.SetColors(Col);
            m.SetUVs(2, Ext);
            m.SetUVs(3, Ext2);
            m.subMeshCount = SubIndices.Length;
            for (int i = 0; i < SubIndices.Length; i++) m.SetTriangles(SubIndices[i], i, false);
            m.RecalculateBounds();
            return m;
        }

        public Material[] Materials()
        {
            var mats = new Material[SubMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = MaterialLibrary.ForSlot(SubMaterials[i]);
            return mats;
        }
    }

    /// <summary>
    /// Tools/baker'ın ürettiği TKM3 kütüphanelerini (Resources/Taksi/*.bytes) okur.
    /// Modeller ihtiyaç anında çözülür (tembel), böylece açılış hızlı kalır.
    /// </summary>
    public static class ModelLibrary
    {
        private sealed class Entry
        {
            public byte[] Data;
            public int Offset;
            public ModelData Model;
        }

        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>();
        private static readonly HashSet<string> LoadedLibs = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Entries.Clear();
            LoadedLibs.Clear();
        }

        public static void EnsureLoaded(string lib)
        {
            if (LoadedLibs.Contains(lib)) return;
            LoadedLibs.Add(lib);
            var ta = Resources.Load<TextAsset>("Taksi/" + lib);
            if (ta == null)
            {
                Debug.LogError("[ModelLibrary] Bulunamadı: Resources/Taksi/" + lib + ".bytes");
                return;
            }
            byte[] data = ta.bytes;
            Resources.UnloadAsset(ta);
            Index(data);
        }

        public static void LoadAll()
        {
            EnsureLoaded("cars");
            EnsureLoaded("city");
            Taksi.People.HumanLibrary.EnsureLoaded();
        }

        private static void Index(byte[] data)
        {
            using (var ms = new MemoryStream(data))
            using (var br = new BinaryReader(ms))
            {
                var magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "TKM3")
                {
                    Debug.LogError("[ModelLibrary] Geçersiz dosya başlığı: " + magic);
                    return;
                }
                int count = br.ReadInt32();
                for (int k = 0; k < count; k++)
                {
                    int start = (int)ms.Position;
                    string name = ReadStr(br);
                    int v = br.ReadInt32();
                    int flags = br.ReadInt32();
                    long skip = v * 12L + v * 3L + ((flags & 1) != 0 ? v * 8L : 0) + v * 12L;
                    ms.Position += skip;
                    int subs = br.ReadInt32();
                    for (int s = 0; s < subs; s++)
                    {
                        ReadStr(br);
                        int ic = br.ReadInt32();
                        ms.Position += ic * 4L;
                    }
                    int anchors = br.ReadInt32();
                    for (int a = 0; a < anchors; a++)
                    {
                        ReadStr(br);
                        ms.Position += 24;
                    }
                    Entries[name] = new Entry { Data = data, Offset = start };
                }
            }
        }

        public static bool Has(string name)
        {
            return Entries.ContainsKey(name);
        }

        public static ModelData Get(string name)
        {
            Entry e;
            if (!Entries.TryGetValue(name, out e))
            {
                Debug.LogWarning("[ModelLibrary] Model yok: " + name);
                return null;
            }
            if (e.Model == null) e.Model = Decode(e.Data, e.Offset);
            return e.Model;
        }

        private static string ReadStr(BinaryReader br)
        {
            int len = br.ReadUInt16();
            return Encoding.UTF8.GetString(br.ReadBytes(len));
        }

        private static ModelData Decode(byte[] data, int offset)
        {
            using (var ms = new MemoryStream(data))
            using (var br = new BinaryReader(ms))
            {
                ms.Position = offset;
                var m = new ModelData { Name = ReadStr(br) };
                int v = br.ReadInt32();
                int flags = br.ReadInt32();
                m.Pos = new Vector3[v];
                for (int i = 0; i < v; i++) m.Pos[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                m.Nrm = new Vector3[v];
                for (int i = 0; i < v; i++)
                {
                    float x = br.ReadSByte() / 127f, y = br.ReadSByte() / 127f, z = br.ReadSByte() / 127f;
                    var n = new Vector3(x, y, z);
                    m.Nrm[i] = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.up;
                }
                if ((flags & 1) != 0)
                {
                    m.Uv = new Vector2[v];
                    for (int i = 0; i < v; i++) m.Uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
                }
                m.Col = new Color32[v];
                for (int i = 0; i < v; i++) m.Col[i] = new Color32(br.ReadByte(), br.ReadByte(), br.ReadByte(), br.ReadByte());
                m.Ext = new Vector4[v];
                for (int i = 0; i < v; i++) m.Ext[i] = new Vector4(br.ReadByte() / 255f, br.ReadByte() / 255f, br.ReadByte() / 255f, br.ReadByte() / 255f);
                m.Ext2 = new Vector4[v];
                for (int i = 0; i < v; i++) m.Ext2[i] = new Vector4(br.ReadByte() / 255f, br.ReadByte() / 255f, br.ReadByte() / 255f, br.ReadByte() / 255f);
                int subs = br.ReadInt32();
                m.SubMaterials = new string[subs];
                m.SubIndices = new int[subs][];
                for (int s = 0; s < subs; s++)
                {
                    m.SubMaterials[s] = ReadStr(br);
                    int ic = br.ReadInt32();
                    var idx = new int[ic];
                    for (int i = 0; i < ic; i++) idx[i] = br.ReadInt32();
                    m.SubIndices[s] = idx;
                }
                int anchors = br.ReadInt32();
                for (int a = 0; a < anchors; a++)
                {
                    string an = ReadStr(br);
                    var p = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    var r = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    m.Anchors[an] = new Anchor { Pos = p, Euler = r };
                }
                if (v > 0)
                {
                    var b = new Bounds(m.Pos[0], Vector3.zero);
                    for (int i = 1; i < v; i++) b.Encapsulate(m.Pos[i]);
                    m.Bounds = b;
                }
                return m;
            }
        }
    }
}
