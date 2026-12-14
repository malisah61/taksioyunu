using UnityEngine;
using UnityEngine.Rendering;

namespace Taksi.People
{
    /// <summary>
    /// İnsan üretir: gerçekçi tek parça gövde (erkek/kadın), kısa/uzun kollu kıyafet, kişiye özel ten, saç,
    /// üst, alt ve ayakkabı rengi. Ağ ve malzeme paylaşılır; renkler MaterialPropertyBlock ile verilir.
    /// </summary>
    public static class PersonFactory
    {
        // Ten (Türkiye çeşitliliği ağırlıklı), saç, kıyafet paletleri (sRGB)
        private static readonly string[] Skin = { "#f3cfb0", "#eac0a0", "#e0b08c", "#d6a27c", "#c99268", "#b47c55", "#8e5c3c", "#f6d9c2" };
        private static readonly string[] Top = { "#b8322a", "#2a6db5", "#2f8f55", "#e0a32c", "#6f3f8f", "#eeeeee", "#2d3a4a", "#178a7a", "#c75a1c", "#7d8487", "#d64e86", "#262626", "#8b1e3f", "#4b6e2e", "#c9b28a", "#1d4e89" };
        private static readonly string[] Bottom = { "#22324a", "#2f3d52", "#4b3a2b", "#1c1c1c", "#2b4a78", "#5d5d5d", "#7a6150", "#3d4f3a", "#a99b84" };
        private static readonly string[] HairCol = { "#1f150f", "#33241a", "#0f0d0c", "#5a3c25", "#7b5634", "#3a1f14", "#8a5d3b" };
        private static readonly string[] GrayHair = { "#9b9792", "#c4c1bc", "#e0ddd8" };
        private static readonly string[] Shoes = { "#151515", "#4a3426", "#e9e9e9", "#27303d", "#6b4a33" };
        private static readonly int SlotsId = Shader.PropertyToID("_Slots");

        private static Vector4 Lin(string hex, float smooth)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            c = c.linear;
            return new Vector4(c.r, c.g, c.b, smooth);
        }

        /// <summary>Yeni bir insan. seed aynı ise aynı görünüm.</summary>
        public static Person Build(int seed, Transform parent, bool elderly = false) => Build(seed, parent, elderly, -1, -1);

        /// <summary>femaleSel / longSel: -1 rastgele, 0 hayır, 1 evet.</summary>
        public static Person Build(int seed, Transform parent, bool elderly, int femaleSel, int longSel)
        {
            HumanLibrary.EnsureLoaded();
            var rng = new System.Random(seed);
            bool female = femaleSel >= 0 ? femaleSel == 1 : rng.NextDouble() < 0.46;
            var body = HumanLibrary.Body(female);
            var go = new GameObject(female ? "Kadın" : "Erkek");
            go.transform.SetParent(parent, false);
            if (body == null || body.OutfitNames.Count == 0)
            {
                var pf = go.AddComponent<Person>();
                return pf;
            }
            bool longSleeves = longSel >= 0 ? longSel == 1 : (elderly || rng.NextDouble() < 0.5);
            string outfit = longSleeves && body.Outfits.ContainsKey("uzun") ? "uzun" : body.OutfitNames[0];

            // kemikler: dinlenme duruşunda, ebeveyne göre yerel
            int nb = HumanLibrary.BoneNames.Length;
            var bones = new Transform[nb];
            for (int i = 0; i < nb; i++)
            {
                var t = new GameObject(HumanLibrary.BoneNames[i]).transform;
                int p = HumanLibrary.Parents[i];
                t.SetParent(p >= 0 ? bones[p] : go.transform, false);
                Quaternion pr = p >= 0 ? body.RestRot[p] : Quaternion.identity;
                Vector3 pp = p >= 0 ? body.RestPos[p] : Vector3.zero;
                Quaternion ipr = Quaternion.Inverse(pr);
                t.localPosition = ipr * (body.RestPos[i] - pp);
                t.localRotation = ipr * body.RestRot[i];
                bones[i] = t;
            }
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = body.Outfits[outfit];
            smr.bones = bones;
            smr.rootBone = bones[0];
            smr.sharedMaterial = body.Material;
            smr.quality = SkinQuality.Bone4;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f);   // kök kemik (kalça) eksenleri dönük olabilir: küp
            smr.shadowCastingMode = ShadowCastingMode.On;
            smr.receiveShadows = true;
            smr.lightProbeUsage = LightProbeUsage.Off;
            smr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            smr.skinnedMotionVectors = false;

            string hair = elderly ? GrayHair[rng.Next(GrayHair.Length)] : HairCol[rng.Next(HairCol.Length)];
            var slots = new Vector4[8];
            slots[0] = Lin(Skin[rng.Next(Skin.Length)], 0.38f);                 // ten
            slots[1] = Lin(Top[rng.Next(Top.Length)], 0.12f);                   // üst
            slots[2] = Lin(Bottom[rng.Next(Bottom.Length)], 0.10f);             // alt
            slots[3] = Lin(Shoes[rng.Next(Shoes.Length)], 0.35f);               // ayakkabı
            slots[4] = Lin(hair, 0.30f);                                        // saç
            slots[5] = new Vector4(1f, 1f, 1f, 0.85f);                          // göz
            slots[6] = new Vector4(1f, 1f, 1f, 0.2f);
            slots[7] = new Vector4(1f, 1f, 1f, 0.2f);
            var mpb = new MaterialPropertyBlock();
            mpb.SetVectorArray(SlotsId, slots);
            smr.SetPropertyBlock(mpb);

            var person = go.AddComponent<Person>();
            person.Hunch = elderly ? 10f : 0f;
            person.WalkSpeed = elderly ? 0.85f : 1.2f;
            person.Init(body, bones, smr, female);
            return person;
        }
    }
}
