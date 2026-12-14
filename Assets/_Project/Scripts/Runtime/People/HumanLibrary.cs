using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Taksi.People
{
    /// <summary>Bir animasyon klibi: her kare için kalça konumu + 22 kemiğin yerel dönüşü (30 fps).</summary>
    public sealed class HumanClip
    {
        public string Name;
        public int Frames;
        public bool Loop;
        public float Fps;
        /// <summary>Yerinde yürüme/koşma klibinin doğal ilerleme hızı (m/sn); 0 = duran klip.</summary>
        public float Speed;
        public Vector3[] Hips;
        public Quaternion[] Rot;   // Frames * bones
        public float Length => (Frames - 1) / Fps;
    }

    /// <summary>Bir gövde (erkek/kadın): dinlenme iskeleti, kıyafet varyantları (ağ), klipler.</summary>
    public sealed class HumanBody
    {
        public string Name;
        public Vector3[] RestPos;
        public Quaternion[] RestRot;
        public Matrix4x4[] BindPoses;
        public readonly Dictionary<string, Mesh> Outfits = new Dictionary<string, Mesh>();
        public readonly List<string> OutfitNames = new List<string>();
        public readonly Dictionary<string, HumanClip> Clips = new Dictionary<string, HumanClip>();
        public Material Material;
    }

    /// <summary>
    /// Gerçekçi insanlar: Quaternius CC0 "Universal Base Characters" gövdeleri + "Universal Animation Library"
    /// klipleri (Tools/baker/humans.py ile Resources/Taksi/humans.bytes'a pişirilir). Tek parça deri (eklem yok),
    /// 4 kemik ağırlıklı yumuşak deformasyon, dokulu yüz, göz, saç; kıyafet renkleri renk yuvalarından gelir.
    /// </summary>
    public static class HumanLibrary
    {
        public static string[] BoneNames { get; private set; }
        public static int[] Parents { get; private set; }
        public static readonly List<HumanBody> Bodies = new List<HumanBody>();
        private static bool _loaded;

        public static int BoneIndex(string name)
        {
            EnsureLoaded();
            for (int i = 0; i < BoneNames.Length; i++) if (BoneNames[i] == name) return i;
            return -1;
        }

        public static HumanBody Body(bool female)
        {
            EnsureLoaded();
            string n = female ? "kadin" : "erkek";
            foreach (var b in Bodies) if (b.Name == n) return b;
            return Bodies.Count > 0 ? Bodies[0] : null;
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            var ta = Resources.Load<TextAsset>("Taksi/humans");
            if (ta == null)
            {
                Debug.LogError("[HumanLibrary] Resources/Taksi/humans.bytes bulunamadı");
                BoneNames = new string[0];
                Parents = new int[0];
                return;
            }
            byte[] data = ta.bytes;
            Resources.UnloadAsset(ta);
            var shader = Resources.Load<Shader>("Taksi/Shaders/TaksiPerson");
            using (var ms = new MemoryStream(data))
            using (var br = new BinaryReader(ms))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "TKH1") { Debug.LogError("[HumanLibrary] Biçim hatalı: " + magic); return; }
                int nb = br.ReadInt32();
                BoneNames = new string[nb];
                Parents = new int[nb];
                for (int i = 0; i < nb; i++) { BoneNames[i] = Str(br); Parents[i] = br.ReadInt32(); }
                int bodies = br.ReadInt32();
                for (int b = 0; b < bodies; b++)
                {
                    var body = new HumanBody { Name = Str(br), RestPos = new Vector3[nb], RestRot = new Quaternion[nb], BindPoses = new Matrix4x4[nb] };
                    for (int i = 0; i < nb; i++)
                    {
                        body.RestPos[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        body.RestRot[i] = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        body.BindPoses[i] = Matrix4x4.TRS(body.RestPos[i], body.RestRot[i], Vector3.one).inverse;
                    }
                    int outfits = br.ReadInt32();
                    for (int o = 0; o < outfits; o++)
                    {
                        string on = Str(br);
                        var mesh = ReadMesh(br, body.Name + "_" + on);
                        mesh.bindposes = body.BindPoses;
                        body.Outfits[on] = mesh;
                        body.OutfitNames.Add(on);
                    }
                    int clips = br.ReadInt32();
                    for (int c = 0; c < clips; c++)
                    {
                        var clip = new HumanClip { Name = Str(br) };
                        clip.Frames = br.ReadInt32();
                        clip.Loop = br.ReadByte() != 0;
                        clip.Fps = br.ReadSingle();
                        clip.Speed = br.ReadSingle();
                        clip.Hips = new Vector3[clip.Frames];
                        for (int f = 0; f < clip.Frames; f++) clip.Hips[f] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        clip.Rot = new Quaternion[clip.Frames * nb];
                        const float k = 1f / 32767f;
                        for (int i = 0; i < clip.Rot.Length; i++)
                            clip.Rot[i] = new Quaternion(br.ReadInt16() * k, br.ReadInt16() * k, br.ReadInt16() * k, br.ReadInt16() * k);
                        body.Clips[clip.Name] = clip;
                    }
                    var tex = Resources.Load<Texture2D>("Taksi/Textures/people_atlas_" + body.Name);
                    body.Material = new Material(shader != null ? shader : Shader.Find("Standard")) { name = "Insan_" + body.Name, enableInstancing = false };
                    if (tex != null) body.Material.mainTexture = tex;
                    Bodies.Add(body);
                }
            }
        }

        private static Mesh ReadMesh(BinaryReader br, string name)
        {
            int v = br.ReadInt32();
            var pos = new Vector3[v];
            var nrm = new Vector3[v];
            var uv = new Vector2[v];
            var col = new Color32[v];
            var bw = new BoneWeight[v];
            for (int i = 0; i < v; i++) pos[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < v; i++) nrm[i] = new Vector3(br.ReadSByte() / 127f, br.ReadSByte() / 127f, br.ReadSByte() / 127f).normalized;
            for (int i = 0; i < v; i++) uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < v; i++) col[i] = new Color32(br.ReadByte(), 0, 0, 255);
            var j = br.ReadBytes(v * 4);
            var w = br.ReadBytes(v * 4);
            for (int i = 0; i < v; i++)
            {
                int o = i * 4;
                bw[i] = new BoneWeight
                {
                    boneIndex0 = j[o], boneIndex1 = j[o + 1], boneIndex2 = j[o + 2], boneIndex3 = j[o + 3],
                    weight0 = w[o] / 255f, weight1 = w[o + 1] / 255f, weight2 = w[o + 2] / 255f, weight3 = w[o + 3] / 255f
                };
            }
            int ic = br.ReadInt32();
            var idx = new int[ic];
            for (int i = 0; i < ic; i++) idx[i] = br.ReadUInt16();
            var mesh = new Mesh { name = name };
            mesh.indexFormat = v > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = pos;
            mesh.normals = nrm;
            mesh.uv = uv;
            mesh.colors32 = col;
            mesh.boneWeights = bw;
            mesh.SetTriangles(idx, 0, true);
            mesh.UploadMeshData(false);
            return mesh;
        }

        private static string Str(BinaryReader br)
        {
            int n = br.ReadUInt16();
            return Encoding.UTF8.GetString(br.ReadBytes(n));
        }
    }
}
