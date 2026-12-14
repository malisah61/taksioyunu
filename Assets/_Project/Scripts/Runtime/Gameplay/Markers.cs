using UnityEngine;

namespace Taksi.Gameplay
{
    /// <summary>Toplamalı (additive) parıltı işaretleri: yolcu elması, hedef ışını, zemin halkası.</summary>
    public static class Markers
    {
        public static GameObject Beam(Transform parent, Color color, float height, float width)
        {
            var kit = new MeshKit();
            var c = (Color32)color;
            // iki çapraz dikey şerit
            for (int k = 0; k < 2; k++)
            {
                float a = k * 90f * Mathf.Deg2Rad;
                Vector3 r = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (width * 0.5f);
                int i0 = kit.AddVertex(-r, Vector3.up, c, new Vector2(0f, 0.5f), Vector4.zero, Vector4.zero);
                int i1 = kit.AddVertex(-r + Vector3.up * height, Vector3.up, new Color32(c.r, c.g, c.b, 0), new Vector2(0f, 0.5f), Vector4.zero, Vector4.zero);
                int i2 = kit.AddVertex(r + Vector3.up * height, Vector3.up, new Color32(c.r, c.g, c.b, 0), new Vector2(1f, 0.5f), Vector4.zero, Vector4.zero);
                int i3 = kit.AddVertex(r, Vector3.up, c, new Vector2(1f, 0.5f), Vector4.zero, Vector4.zero);
                AddTris(kit, "add", i0, i1, i2, i3);
            }
            kit.GlowRect("add", -width * 2.2f, -width * 2.2f, width * 2.2f, width * 2.2f, 0.08f, c);
            var go = Spawn(kit, "Işın", parent);
            return go;
        }

        public static GameObject Diamond(Transform parent, Color color, float size)
        {
            var kit = new MeshKit();
            var c = (Color32)color;
            for (int k = 0; k < 2; k++)
            {
                float a = k * 90f * Mathf.Deg2Rad;
                Vector3 r = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * size;
                Vector3 up = Vector3.up * size;
                int i0 = kit.AddVertex(-r, Vector3.up, c, new Vector2(0f, 0f), Vector4.zero, Vector4.zero);
                int i1 = kit.AddVertex(-r + up * 2f, Vector3.up, c, new Vector2(0f, 1f), Vector4.zero, Vector4.zero);
                int i2 = kit.AddVertex(r + up * 2f, Vector3.up, c, new Vector2(1f, 1f), Vector4.zero, Vector4.zero);
                int i3 = kit.AddVertex(r, Vector3.up, c, new Vector2(1f, 0f), Vector4.zero, Vector4.zero);
                AddTris(kit, "add", i0, i1, i2, i3);
            }
            return Spawn(kit, "Elmas", parent);
        }

        private static void AddTris(MeshKit kit, string slot, int i0, int i1, int i2, int i3)
        {
            kit.Tri(slot, i0, i1, i2);
            kit.Tri(slot, i0, i2, i3);
        }

        private static GameObject Spawn(MeshKit kit, string name, Transform parent)
        {
            Material[] mats;
            var mesh = kit.Build(name, out mats);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var m = MaterialLibrary.NewAdditive(Color.white);
            var arr = new Material[mats.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = m;
            r.sharedMaterials = arr;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }
    }
}
