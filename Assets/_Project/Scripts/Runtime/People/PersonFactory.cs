using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Taksi.People
{
    /// <summary>Yaya modeli: tek SkinnedMeshRenderer (1 draw call), 7 kemik, renkler varyanta göre.</summary>
    public static class PersonFactory
    {
        public static readonly string[] BoneNames = { "hips", "spine", "head", "armL", "armR", "legL", "legR" };
        private static readonly string[] Skin = { "#f1c9a5", "#e0b18a", "#c78f62", "#9b6844" };
        private static readonly string[] Shirt = { "#c0392b", "#2980b9", "#27ae60", "#f39c12", "#8e44ad", "#ecf0f1", "#34495e", "#16a085", "#d35400", "#7f8c8d", "#e84393", "#2d3436" };
        private static readonly string[] Pants = { "#2c3e50", "#34495e", "#5d4037", "#212121", "#1f3a60", "#6d6d6d", "#8d6e63" };
        private static readonly string[] Hair = { "#2b1d14", "#4a3223", "#121212", "#8a6a4a", "#b5b5b5" };
        private static readonly string[] Shoes = { "#1a1a1a", "#5d4037", "#ecf0f1", "#2c3e50" };
        private static readonly Dictionary<int, Mesh> Cache = new Dictionary<int, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Cache.Clear();

        private static Color32 Hex(string h)
        {
            Color c;
            ColorUtility.TryParseHtmlString(h, out c);
            return c;
        }

        /// <summary>Yeni bir yaya. seed aynı ise aynı görünüm.</summary>
        public static Person Build(int seed, Transform parent, bool elderly = false)
        {
            ModelLibrary.EnsureLoaded("people");
            var rng = new System.Random(seed);
            int body = rng.Next(2);
            int skin = rng.Next(Skin.Length), shirt = rng.Next(Shirt.Length), pants = rng.Next(Pants.Length);
            int hair = elderly ? Hair.Length - 1 : rng.Next(Hair.Length - 1), shoes = rng.Next(Shoes.Length);
            int key = (((((body * 8 + skin) * 16 + shirt) * 8 + pants) * 8 + hair) * 8 + shoes);
            var md = ModelLibrary.Get("ped_" + body);
            var root = new GameObject("Yaya");
            root.transform.SetParent(parent, false);
            var bones = new Transform[BoneNames.Length];
            var bindPoses = new Matrix4x4[BoneNames.Length];
            for (int i = 0; i < BoneNames.Length; i++)
            {
                var a = md.GetAnchor("bone_" + BoneNames[i]);
                int parentIdx = Mathf.RoundToInt(a.Euler.x);
                var b = new GameObject(BoneNames[i]).transform;
                bones[i] = b;
                Transform par = parentIdx >= 0 ? bones[parentIdx] : root.transform;
                b.SetParent(par, false);
                Vector3 parentPos = parentIdx >= 0 ? md.GetAnchor("bone_" + BoneNames[parentIdx]).Pos : Vector3.zero;
                b.localPosition = a.Pos - parentPos;
                bindPoses[i] = Matrix4x4.Translate(-a.Pos);
            }
            Mesh mesh;
            if (!Cache.TryGetValue(key, out mesh))
            {
                mesh = md.BuildMesh();
                mesh.name = "Yaya_" + key;
                var cols = new Color32[md.Col.Length];
                var weights = new BoneWeight[md.Col.Length];
                Color32[] slotCol = { new Color32(20, 20, 20, 40), Hex(Skin[skin]), Hex(Shirt[shirt]), Hex(Pants[pants]), Hex(Hair[hair]), Hex(Shoes[shoes]) };
                for (int i = 0; i < cols.Length; i++)
                {
                    Vector2 uv = md.Uv != null ? md.Uv[i] : Vector2.zero;
                    int bone = Mathf.Clamp((int)uv.x, 0, BoneNames.Length - 1);
                    int slot = Mathf.Clamp((int)uv.y, 0, 5);
                    var c = slot == 0 ? md.Col[i] : slotCol[slot];
                    c.a = slot == 4 ? (byte)70 : (byte)40;
                    cols[i] = c;
                    weights[i] = new BoneWeight { boneIndex0 = bone, weight0 = 1f };
                }
                mesh.colors32 = cols;
                mesh.boneWeights = weights;
                mesh.bindposes = bindPoses;
                Cache[key] = mesh;
            }
            var smrGo = new GameObject("Model");
            smrGo.transform.SetParent(root.transform, false);
            var smr = smrGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[0];
            smr.sharedMaterial = MaterialLibrary.Vertex;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(new Vector3(0f, 0f, 0f), new Vector3(1.6f, 2.4f, 1.6f));
            smr.shadowCastingMode = ShadowCastingMode.On;
            smr.quality = SkinQuality.Bone1;
            var p = root.AddComponent<Person>();
            p.Init(bones, smr);
            return p;
        }
    }
}
