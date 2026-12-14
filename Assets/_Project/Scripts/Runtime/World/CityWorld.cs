using System;
using System.Collections.Generic;
using Taksi.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Taksi.World
{
    /// <summary>
    /// CityLayout'tan 3B şehri kurar: yollar, kaldırımlar, binalar, sokak eşyaları, deniz, çarpıştırıcılar
    /// ve mini harita. Statik geometri parçalara (chunk) birleştirilir: az draw call, frustum culling çalışır.
    /// </summary>
    public sealed class CityWorld : MonoBehaviour
    {
        public CityLayout Layout { get; private set; }
        public CityDef Def { get; private set; }
        public TrafficLights Lights { get; private set; }
        public Transform CollidersRoot { get; private set; }
        public Vector3 SpawnPoint { get; private set; }
        public Quaternion SpawnRotation { get; private set; }

        private const float ChunkSize = 160f;
        private readonly Dictionary<long, MeshKit> _chunks = new Dictionary<long, MeshKit>();
        private MeshKit _map;
        private PhysicsMaterial _lowFriction;
        private Rng _rng;

        // renkler (a = pürüzsüzlük)
        private static readonly Color32 Asphalt = MeshKit.C("#33363a", 40);
        private static readonly Color32 AsphaltAve = MeshKit.C("#2d3034", 45);
        private static readonly Color32 Mark = MeshKit.C("#e9e9e4", 70);
        private static readonly Color32 MarkYellow = MeshKit.C("#e8c23a", 70);
        private static readonly Color32 Pave = MeshKit.C("#b4afa6", 30);
        private static readonly Color32 PaveDark = MeshKit.C("#a39e95", 30);
        private static readonly Color32 Curb = MeshKit.C("#d5d2ca", 40);
        private static readonly Color32 CurbSide = MeshKit.C("#8f8c85", 30);
        private static readonly Color32 Grass = MeshKit.C("#5f8f3e", 20);
        private static readonly Color32 GrassDark = MeshKit.C("#557f39", 20);
        private static readonly Color32 Ground = MeshKit.C("#6e8a4a", 15);
        private static readonly Color32 SeaCol = MeshKit.C("#1f5e86", 235);
        private static readonly Color32 Stone = MeshKit.C("#bdb6a6", 30);

        private static readonly string[] FacadeHex =
        {
            "#efe3c2", "#f2c9a5", "#f4e6a1", "#f2f0ea", "#c9dcea", "#e8b4a0", "#cfe0bc", "#e3d2b3", "#e9c6c6",
            "#d4d4cf", "#d9906f", "#f0d7b0", "#bfd3c4", "#e7dcc9",
        };

        public static CityWorld Build(CityDef def, Transform parent)
        {
            var go = new GameObject("Şehir_" + def.Name);
            go.transform.SetParent(parent, false);
            var w = go.AddComponent<CityWorld>();
            w.BuildAll(def);
            return w;
        }

        private void BuildAll(CityDef def)
        {
            Def = def;
            ModelLibrary.EnsureLoaded("city");
            Layout = CityLayout.Generate(def);
            _rng = new Rng(def.Seed * 31 + 7);
            _map = new MeshKit();
            _lowFriction = new PhysicsMaterial("TK_LowFriction") { dynamicFriction = 0.15f, staticFriction = 0.2f, bounciness = 0.05f };
            CollidersRoot = new GameObject("Çarpıştırıcılar").transform;
            CollidersRoot.SetParent(transform, false);
            var lightsGo = new GameObject("TrafikIsiklari");
            lightsGo.transform.SetParent(transform, false);
            Lights = lightsGo.AddComponent<TrafficLights>();
            Lights.Init(Layout.Graph);

            BuildGroundAndSea();
            BuildRoads();
            BuildBlocks();
            BuildOutskirts();
            SpawnChunks();
            BuildMinimap();
            ChooseSpawn();
        }

        // ------------------------------------------------------------------ yardımcılar
        private MeshKit Chunk(float x, float z)
        {
            long cx = (long)Mathf.FloorToInt(x / ChunkSize), cz = (long)Mathf.FloorToInt(z / ChunkSize);
            long key = (cx << 32) ^ (cz & 0xffffffffL);
            MeshKit k;
            if (!_chunks.TryGetValue(key, out k))
            {
                k = new MeshKit();
                _chunks[key] = k;
            }
            return k;
        }

        private void SpawnChunks()
        {
            int i = 0;
            foreach (var kv in _chunks)
            {
                var go = kv.Value.Spawn("Parça_" + (i++), transform, Layers.Default, true);
                if (go != null) go.isStatic = true;
            }
            _chunks.Clear();
        }

        private BoxCollider AddBox(Vector3 center, Vector3 size, float yawDeg = 0f, string name = "Kutu")
        {
            var go = new GameObject(name);
            go.transform.SetParent(CollidersRoot, false);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.isStatic = true;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            bc.sharedMaterial = _lowFriction;
            return bc;
        }

        private static Vector3 P(V2 p, float y = 0f) => new Vector3(p.x, y, p.y);

        private Color32 FacadeColor(uint seed)
        {
            var c = MeshKit.C(FacadeHex[(int)(seed % (uint)FacadeHex.Length)], 30);
            return c;
        }

        private static float Yaw(V2 front) => Mathf.Atan2(front.x, front.y) * Mathf.Rad2Deg;

        // ------------------------------------------------------------------ zemin + deniz
        private void BuildGroundAndSea()
        {
            float pad = 320f;
            float x0 = Layout.MinX - pad, x1 = Layout.MaxX + pad, z0 = Layout.MinZ - pad, z1 = Layout.MaxZ + pad;
            float gx0 = x0, gx1 = x1, gz0 = z0, gz1 = z1;
            if (Layout.Coastal)
            {
                if (Layout.CoastSide == 0) gz1 = Layout.SeaLine;
                else if (Layout.CoastSide == 1) gz0 = Layout.SeaLine;
                else gx0 = Layout.SeaLine;
            }
            // zemin (parçalı, gölge ve culling için 160 m karolar)
            for (float x = gx0; x < gx1; x += ChunkSize)
            {
                for (float z = gz0; z < gz1; z += ChunkSize)
                {
                    float xe = Mathf.Min(x + ChunkSize, gx1), ze = Mathf.Min(z + ChunkSize, gz1);
                    Chunk(x + 1f, z + 1f).FlatRect("vc", x, z, xe, ze, -0.02f, Ground);
                }
            }
            AddBox(new Vector3((gx0 + gx1) * 0.5f, -0.5f, (gz0 + gz1) * 0.5f), new Vector3(gx1 - gx0, 1f, gz1 - gz0), 0f, "Zemin");
            _map.FlatRect("unlit", x0, z0, x1, z1, -1f, MeshKit.C("#283027", 255));

            if (Layout.Coastal)
            {
                float sx0 = x0, sx1 = x1, sz0 = z0, sz1 = z1;
                if (Layout.CoastSide == 0) sz0 = Layout.SeaLine;
                else if (Layout.CoastSide == 1) sz1 = Layout.SeaLine;
                else sx1 = Layout.SeaLine;
                var seaKit = new MeshKit();
                for (float x = sx0; x < sx1; x += ChunkSize)
                    for (float z = sz0; z < sz1; z += ChunkSize)
                        seaKit.FlatRect("sea", x, z, Mathf.Min(x + ChunkSize, sx1), Mathf.Min(z + ChunkSize, sz1), -0.9f, SeaCol);
                var sea = seaKit.Spawn("Deniz", transform, Layers.Default, false);
                if (sea != null) sea.isStatic = true;
                _map.FlatRect("unlit", sx0, sz0, sx1, sz1, -0.9f, MeshKit.C("#2b6a96", 255));
                // rıhtım duvarı + korkuluk + görünmez duvar
                BuildQuay(sx0, sx1, sz0, sz1);
            }
            // dünya sınırı (görünmez duvarlar)
            float h = 6f;
            AddBox(new Vector3((x0 + x1) * 0.5f, h * 0.5f, z0 - 1f), new Vector3(x1 - x0, h, 2f), 0f, "Sınır");
            AddBox(new Vector3((x0 + x1) * 0.5f, h * 0.5f, z1 + 1f), new Vector3(x1 - x0, h, 2f), 0f, "Sınır");
            AddBox(new Vector3(x0 - 1f, h * 0.5f, (z0 + z1) * 0.5f), new Vector3(2f, h, z1 - z0), 0f, "Sınır");
            AddBox(new Vector3(x1 + 1f, h * 0.5f, (z0 + z1) * 0.5f), new Vector3(2f, h, z1 - z0), 0f, "Sınır");
        }

        private void BuildQuay(float sx0, float sx1, float sz0, float sz1)
        {
            float L = Layout.SeaLine;
            bool alongX = Layout.CoastSide != 2;
            float a0 = alongX ? Layout.MinX - 320f : Layout.MinZ - 320f;
            float a1 = alongX ? Layout.MaxX + 320f : Layout.MaxZ + 320f;
            int sideSign = Layout.CoastSide == 0 ? 1 : -1;   // deniz +z (kuzey) veya -z / -x
            for (float a = a0; a < a1; a += 40f)
            {
                float b = Mathf.Min(a + 40f, a1);
                var k = alongX ? Chunk((a + b) * 0.5f, L) : Chunk(L, (a + b) * 0.5f);
                if (alongX)
                {
                    Vector3 p0 = new Vector3(a, -0.9f, L), p1 = new Vector3(b, -0.9f, L), p2 = new Vector3(b, 0.15f, L), p3 = new Vector3(a, 0.15f, L);
                    k.Quad("vc", p0, p3, p2, p1, new Vector3(0, 0, sideSign), Stone);
                }
                else
                {
                    Vector3 p0 = new Vector3(L, -0.9f, a), p1 = new Vector3(L, -0.9f, b), p2 = new Vector3(L, 0.15f, b), p3 = new Vector3(L, 0.15f, a);
                    k.Quad("vc", p0, p3, p2, p1, new Vector3(-1, 0, 0), Stone);
                }
                // korkuluk direkleri
                for (float t = a; t < b; t += 4f)
                {
                    Vector3 basePos = alongX ? new Vector3(t, 0.15f, L - sideSign * 0.4f) : new Vector3(L + 0.4f, 0.15f, t);
                    k.Box("vc", basePos + new Vector3(-0.05f, 0f, -0.05f), basePos + new Vector3(0.05f, 1.0f, 0.05f), MeshKit.C("#2f3236", 120), MeshKit.C("#2f3236", 120));
                }
                Vector3 r0 = alongX ? new Vector3(a, 1.0f, L - sideSign * 0.4f) : new Vector3(L + 0.4f, 1.0f, a);
                Vector3 r1 = alongX ? new Vector3(b, 1.06f, L - sideSign * 0.4f + 0.06f) : new Vector3(L + 0.46f, 1.06f, b);
                k.Box("vc", Vector3.Min(r0, r1) - new Vector3(0.03f, 0, 0.03f), Vector3.Max(r0, r1) + new Vector3(0.03f, 0, 0.03f), MeshKit.C("#3a3e44", 150), MeshKit.C("#3a3e44", 150));
            }
            if (alongX) AddBox(new Vector3((a0 + a1) * 0.5f, 1.5f, L - sideSign * 0.4f), new Vector3(a1 - a0, 3f, 0.8f), 0f, "Rıhtım");
            else AddBox(new Vector3(L + 0.4f, 1.5f, (a0 + a1) * 0.5f), new Vector3(0.8f, 3f, a1 - a0), 0f, "Rıhtım");
        }

        // ------------------------------------------------------------------ yollar
        private void BuildRoads()
        {
            var g = Layout.Graph;
            foreach (var n in g.Nodes)
            {
                var k = Chunk(n.Pos.x, n.Pos.y);
                k.FlatRect("vc", n.Pos.x - n.HalfX, n.Pos.y - n.HalfZ, n.Pos.x + n.HalfX, n.Pos.y + n.HalfZ, 0f, AsphaltAve);
                _map.FlatRect("unlit", n.Pos.x - n.HalfX, n.Pos.y - n.HalfZ, n.Pos.x + n.HalfX, n.Pos.y + n.HalfZ, -0.5f, MeshKit.C("#c3c8cf", 255));
            }
            foreach (var e in g.Edges)
            {
                var a = g.Nodes[e.A];
                var b = g.Nodes[e.B];
                float half = CityLayout.HalfAsphalt(e.Class);
                V2 s, t;
                if (e.AlongX)
                {
                    s = new V2(a.Pos.x + a.HalfX, a.Pos.y);
                    t = new V2(b.Pos.x - b.HalfX, b.Pos.y);
                }
                else
                {
                    s = new V2(a.Pos.x, a.Pos.y + a.HalfZ);
                    t = new V2(b.Pos.x, b.Pos.y - b.HalfZ);
                }
                V2 mid = (s + t) * 0.5f;
                var k = Chunk(mid.x, mid.y);
                float x0 = Mathf.Min(s.x, t.x) - (e.AlongX ? 0f : half), x1 = Mathf.Max(s.x, t.x) + (e.AlongX ? 0f : half);
                float z0 = Mathf.Min(s.y, t.y) - (e.AlongX ? half : 0f), z1 = Mathf.Max(s.y, t.y) + (e.AlongX ? half : 0f);
                k.FlatRect("vc", x0, z0, x1, z1, 0f, e.Class == RoadClass.Avenue ? AsphaltAve : Asphalt);
                _map.FlatRect("unlit", x0, z0, x1, z1, -0.5f, e.Class == RoadClass.Avenue ? MeshKit.C("#d6dade", 255) : MeshKit.C("#aab0b8", 255));
                RoadMarkings(k, e, s, t, half);
            }
        }

        private void RoadMarkings(MeshKit k, RoadEdge e, V2 s, V2 t, float half)
        {
            const float y = 0.012f;
            V2 dir = (t - s).Normalized;
            V2 right = dir.Right;
            float len = V2.Distance(s, t);
            float cw = RoadGraph.CrosswalkDepth;
            // yaya geçitleri (iki uçta)
            for (int end = 0; end < 2; end++)
            {
                V2 baseP = end == 0 ? s : t;
                V2 inward = end == 0 ? dir : -dir;
                V2 c = baseP + inward * (cw * 0.5f);
                for (float off = -half + 0.6f; off <= half - 0.4f; off += 1.0f)
                {
                    V2 sc = c + right * off;
                    k.OrientedRect("vc", P(sc, y), new Vector3(inward.x, 0, inward.y), cw - 0.8f, 0.5f, Mark);
                }
                // dur çizgisi: kavşağa yaklaşan şeritler (o uca giden yönün sağ yarısı)
                V2 travel = -inward;                 // kavşağa doğru
                V2 tr = travel.Right;
                V2 stopC = baseP + inward * (cw + 0.25f) + tr * (half * 0.5f);
                k.OrientedRect("vc", P(stopC, y), new Vector3(tr.x, 0, tr.y), half - 0.3f, 0.4f, Mark);
            }
            // orta çizgi + şerit çizgileri
            float m0 = cw + 0.6f, m1 = len - cw - 0.6f;
            if (m1 <= m0) return;
            if (e.Class == RoadClass.Avenue)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    V2 a = s + dir * m0 + right * (0.12f * side), b = s + dir * m1 + right * (0.12f * side);
                    k.OrientedRect("vc", P((a + b) * 0.5f, y), new Vector3(dir.x, 0, dir.y), m1 - m0, 0.12f, MarkYellow);
                }
                for (int side = -1; side <= 1; side += 2)
                    Dashes(k, s + right * (CityLayout.LaneWidth * side), dir, m0, m1, y, 3f, 4f);
            }
            else
            {
                Dashes(k, s, dir, m0, m1, y, 3f, 3f);
            }
        }

        private static void Dashes(MeshKit k, V2 origin, V2 dir, float m0, float m1, float y, float dash, float gap)
        {
            for (float d = m0; d + dash <= m1; d += dash + gap)
            {
                V2 c = origin + dir * (d + dash * 0.5f);
                k.OrientedRect("vc", P(c, y), new Vector3(dir.x, 0, dir.y), dash, 0.15f, Mark);
            }
        }

        // ------------------------------------------------------------------ bloklar
        private void BuildBlocks()
        {
            foreach (var b in Layout.Blocks)
            {
                var k = Chunk(b.CenterX, b.CenterZ);
                const float h = CityLayout.CurbHeight;
                // kaldırım tablası
                k.Box("vc", new Vector3(b.X0, -0.3f, b.Z0), new Vector3(b.X1, h, b.Z1), Pave, CurbSide);
                // bordür üstü şerit
                float cwid = 0.3f;
                k.FlatRect("vc", b.X0, b.Z0, b.X1, b.Z0 + cwid, h + 0.004f, Curb);
                k.FlatRect("vc", b.X0, b.Z1 - cwid, b.X1, b.Z1, h + 0.004f, Curb);
                k.FlatRect("vc", b.X0, b.Z0 + cwid, b.X0 + cwid, b.Z1 - cwid, h + 0.004f, Curb);
                k.FlatRect("vc", b.X1 - cwid, b.Z0 + cwid, b.X1, b.Z1 - cwid, h + 0.004f, Curb);
                AddBox(new Vector3(b.CenterX, -0.425f, b.CenterZ), new Vector3(b.X1 - b.X0, 1.15f, b.Z1 - b.Z0), 0f, "Kaldırım");
                Color32 mapCol = b.Kind == BlockKind.Park ? MeshKit.C("#3f6e3d", 255) : (b.Kind == BlockKind.Plaza ? MeshKit.C("#5d5a55", 255) : MeshKit.C("#3a4049", 255));
                _map.FlatRect("unlit", b.X0, b.Z0, b.X1, b.Z1, -0.4f, mapCol);

                if (b.Kind == BlockKind.Park) BuildPark(k, b);
                else if (b.Kind == BlockKind.Plaza) BuildPlaza(k, b);
                else
                {
                    // iç avlu: çim + ağaç
                    float sw = 3f;
                    float depth = Mathf.Min(b.X1 - b.X0, b.Z1 - b.Z0) * 0.45f;
                    float ix0 = b.X0 + sw + depth, ix1 = b.X1 - sw - depth, iz0 = b.Z0 + sw + depth, iz1 = b.Z1 - sw - depth;
                    if (ix1 - ix0 > 4f && iz1 - iz0 > 4f)
                    {
                        k.FlatRect("vc", ix0, iz0, ix1, iz1, h + 0.006f, Grass);
                        int nt = Mathf.Clamp((int)((ix1 - ix0) * (iz1 - iz0) / 120f), 1, 8);
                        for (int i = 0; i < nt; i++)
                            Tree(k, new Vector3(_rng.Range(ix0 + 2f, ix1 - 2f), h, _rng.Range(iz0 + 2f, iz1 - 2f)), Def.Palms && _rng.Chance(0.3f) ? 1 : 0, true);
                    }
                    foreach (int lotId in b.Lots) BuildLot(k, Layout.Lots[lotId]);
                }
                SidewalkProps(k, b);
            }
        }

        private void BuildLot(MeshKit k, Lot lot)
        {
            const float h = CityLayout.CurbHeight;
            string model;
            float yaw = Yaw(lot.Front);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 front = P(lot.Center, h);
            bool kenney = false;
            switch (lot.Kind)
            {
                case LotKind.Apartment: model = "apt_r" + (lot.Variant % 6); break;
                case LotKind.ShopApartment: model = "apt_s" + (lot.Variant % 8); break;
                case LotKind.House: model = "house" + (lot.Variant % 4); break;
                case LotKind.Tower: model = "tower" + (lot.Variant % 3); break;
                case LotKind.Kenney:
                    kenney = true;
                    model = "k_building_small_" + "abcd"[lot.Variant % 4];
                    break;
                case LotKind.Garage: model = "b_garaj"; break;
                case LotKind.Repair: model = "b_tamir"; break;
                case LotKind.GasStation: model = "b_benzin"; break;
                case LotKind.TaxiStand: model = "b_durak"; break;
                case LotKind.Mall: model = "b_avm"; break;
                case LotKind.Hospital: model = "b_hastane"; break;
                case LotKind.BusStation: model = "b_otogar"; break;
                default: return;
            }
            var md = ModelLibrary.Get(model);
            if (md == null) return;
            Vector3 size;
            Matrix4x4 trs;
            if (kenney)
            {
                float s = Mathf.Min(lot.Width, lot.Depth) * 0.98f;
                Vector3 c = front - rot * new Vector3(0f, 0f, s * 0.5f);
                trs = Matrix4x4.TRS(c + new Vector3(0f, -0.6f, 0f), rot, new Vector3(s, s * 0.95f, s));
                size = new Vector3(s, md.Bounds.size.y * s, s);
                k.AddModel(md, trs);
                AddBox(c + new Vector3(0f, size.y * 0.5f, 0f), new Vector3(s * 0.9f, size.y, s * 0.9f), yaw, "Bina");
                return;
            }
            Vector3 msize = md.GetAnchor("size").Pos;
            if (msize == Vector3.zero) msize = md.Bounds.size;
            float sx = 1f, sz = 1f;
            bool scalable = lot.Kind == LotKind.Apartment || lot.Kind == LotKind.ShopApartment || lot.Kind == LotKind.House;
            if (scalable)
            {
                sx = Mathf.Clamp(lot.Width / Mathf.Max(msize.x, 1f), 0.75f, 1.3f);
                sz = Mathf.Clamp(lot.Depth / Mathf.Max(msize.z, 1f), 0.75f, 1.3f);
            }
            Vector3 pos = front;
            if (lot.Kind == LotKind.GasStation)
            {
                // kanopi merkezli model: önü yola yakın dursun
                pos = front - rot * new Vector3(0f, 0f, 6.5f);
            }
            trs = Matrix4x4.TRS(pos, rot, new Vector3(sx, 1f, sz));
            Color32? facade = null;
            if (scalable) facade = FacadeColor(lot.ColorSeed);
            k.AddModel(md, trs, facade);
            float height = msize.y;
            if (lot.Kind == LotKind.GasStation)
            {
                // kanopi kolonları + dükkan
                foreach (var col in new[] { new Vector3(-5f, 0, -2.8f), new Vector3(5f, 0, -2.8f), new Vector3(-5f, 0, 2.8f), new Vector3(5f, 0, 2.8f) })
                    AddBox(pos + rot * col + Vector3.up * 2.5f, new Vector3(0.5f, 5f, 0.5f), yaw, "Kolon");
                AddBox(pos + rot * new Vector3(0f, 2f, -9f), new Vector3(12f, 4f, 6f), yaw, "Market");
                AddBox(pos + rot * new Vector3(9.5f, 3.7f, 4.5f), new Vector3(1.8f, 7.5f, 0.5f), yaw, "Pano");
                foreach (var isl in new[] { new Vector3(-5f, 0.6f, 0f), new Vector3(5f, 0.6f, 0f) })
                    AddBox(pos + rot * isl, new Vector3(1.2f, 1.2f, 6.5f), yaw, "Pompa");
                return;
            }
            if (lot.Kind == LotKind.TaxiStand)
            {
                AddBox(pos + rot * new Vector3(0f, 1.4f, -1.3f), new Vector3(4f, 2.8f, 2.6f), yaw, "Durak");
                return;
            }
            Vector3 boxSize = new Vector3(msize.x * sx, height, msize.z * sz);
            AddBox(pos + rot * new Vector3(0f, height * 0.5f, -boxSize.z * 0.5f), boxSize, yaw, "Bina");
            _map.OrientedRect("unlit", pos + rot * new Vector3(0f, 0.3f, -boxSize.z * 0.5f), rot * Vector3.forward, boxSize.z, boxSize.x, MeshKit.C("#565e6b", 255));
        }

        private void BuildPark(MeshKit k, Block b)
        {
            const float h = CityLayout.CurbHeight;
            float sw = 3f;
            float x0 = b.X0 + sw, x1 = b.X1 - sw, z0 = b.Z0 + sw, z1 = b.Z1 - sw;
            k.FlatRect("vc", x0, z0, x1, z1, h + 0.006f, Grass);
            float cx = b.CenterX, cz = b.CenterZ;
            // çapraz yürüyüş yolları
            k.FlatRect("vc", cx - 1.5f, z0, cx + 1.5f, z1, h + 0.012f, PaveDark);
            k.FlatRect("vc", x0, cz - 1.5f, x1, cz + 1.5f, h + 0.012f, PaveDark);
            var f = ModelLibrary.Get("p_fiskiye");
            if (f != null)
            {
                k.AddModel(f, Matrix4x4.TRS(new Vector3(cx, h, cz), Quaternion.identity, Vector3.one));
                AddBox(new Vector3(cx, 0.5f, cz), new Vector3(8f, 1f, 8f), 0f, "Havuz");
            }
            int n = (int)((x1 - x0) * (z1 - z0) / 70f);
            for (int i = 0; i < n; i++)
            {
                float px = _rng.Range(x0 + 2f, x1 - 2f), pz = _rng.Range(z0 + 2f, z1 - 2f);
                if (Mathf.Abs(px - cx) < 3.5f || Mathf.Abs(pz - cz) < 3.5f) continue;
                if (Mathf.Abs(px - cx) < 7f && Mathf.Abs(pz - cz) < 7f) continue;
                int kind = Def.Palms ? (_rng.Chance(0.5f) ? 1 : 0) : (_rng.Chance(0.35f) ? 2 : 0);
                Tree(k, new Vector3(px, h, pz), kind, true);
            }
            // banklar
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f;
                Vector3 p = new Vector3(cx + Mathf.Sin(ang * Mathf.Deg2Rad) * 7.5f, h, cz + Mathf.Cos(ang * Mathf.Deg2Rad) * 7.5f);
                Prop(k, "p_bank", p, ang + 180f, false, 0.0f);
            }
            var kenneyTrees = ModelLibrary.Get("k_grass_trees_tall");
            if (kenneyTrees != null)
            {
                k.AddModel(kenneyTrees, Matrix4x4.TRS(new Vector3(x0 + 6f, h - 0.5f, z1 - 6f), Quaternion.identity, new Vector3(10f, 10f, 10f)));
                k.AddModel(kenneyTrees, Matrix4x4.TRS(new Vector3(x1 - 6f, h - 0.5f, z0 + 6f), Quaternion.Euler(0, 90, 0), new Vector3(10f, 10f, 10f)));
            }
        }

        private void BuildPlaza(MeshKit k, Block b)
        {
            const float h = CityLayout.CurbHeight;
            float sw = 3f;
            float x0 = b.X0 + sw, x1 = b.X1 - sw, z0 = b.Z0 + sw, z1 = b.Z1 - sw;
            k.FlatRect("vc", x0, z0, x1, z1, h + 0.006f, MeshKit.C("#c7bfae", 30));
            // desen
            for (float x = x0 + 4f; x < x1 - 2f; x += 8f)
                k.FlatRect("vc", x, z0, x + 0.6f, z1, h + 0.01f, MeshKit.C("#a99f8c", 30));
            float cx = b.CenterX, cz = b.CenterZ;
            if (Def.Landmark == 1)
            {
                var ct = ModelLibrary.Get("b_saat");
                if (ct != null)
                {
                    k.AddModel(ct, Matrix4x4.TRS(new Vector3(cx, h, cz), Quaternion.identity, Vector3.one));
                    AddBox(new Vector3(cx, 10f, cz), new Vector3(4.6f, 20f, 4.6f), 0f, "Kule");
                }
            }
            else
            {
                var mq = ModelLibrary.Get("b_cami");
                if (mq != null)
                {
                    // cami bloğun kuzeyinde, önü güneye (meydana) baksın
                    Vector3 front = new Vector3(cx, h, cz + 4f);
                    k.AddModel(mq, Matrix4x4.TRS(front + new Vector3(0, 0, 0), Quaternion.identity, Vector3.one));
                    AddBox(front + new Vector3(0f, 6f, -10f), new Vector3(20f, 12f, 20f), 0f, "Cami");
                    AddBox(front + new Vector3(-11.5f, 13f, 1.5f), new Vector3(2.2f, 26f, 2.2f), 0f, "Minare");
                    AddBox(front + new Vector3(11.5f, 13f, 1.5f), new Vector3(2.2f, 26f, 2.2f), 0f, "Minare");
                }
            }
            Prop(k, "p_bayrak", new Vector3(x0 + 4f, h, z0 + 4f), 0f, true, 0.2f);
            Prop(k, "p_simit", new Vector3(cx - 9f, h, z0 + 3f), 20f, true, 0.8f);
            Prop(k, "p_bufe", new Vector3(x1 - 5f, h, z0 + 4f), 180f, true, 1.4f);
            for (int i = 0; i < 4; i++) Tree(k, new Vector3(Mathf.Lerp(x0 + 3f, x1 - 3f, i / 3f), h, z0 + 1.5f), Def.Palms ? 1 : 0, true);
        }

        private void Tree(MeshKit k, Vector3 p, int kind, bool collide)
        {
            string name;
            if (kind == 1) name = "tree_palm" + (5 + _rng.Range(0, 2));
            else if (kind == 2) name = "tree_pine" + (3 + _rng.Range(0, 2));
            else name = "tree_round" + _rng.Range(0, 3);
            var md = ModelLibrary.Get(name);
            if (md == null) return;
            float s = _rng.Range(0.85f, 1.2f);
            k.AddModel(md, Matrix4x4.TRS(p, Quaternion.Euler(0f, _rng.Range(0f, 360f), 0f), new Vector3(s, s, s)));
            if (collide) AddBox(p + Vector3.up * 1.5f, new Vector3(0.4f, 3f, 0.4f), 0f, "Ağaç");
        }

        private void Prop(MeshKit k, string name, Vector3 p, float yaw, bool collide, float radius)
        {
            var md = ModelLibrary.Get(name);
            if (md == null) return;
            k.AddModel(md, Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), Vector3.one));
            if (collide && radius > 0f)
                AddBox(p + Vector3.up * 1f, new Vector3(radius * 2f, 2f, radius * 2f), yaw, name);
        }

        /// <summary>Kaldırım boyunca lamba, ağaç, çöp kutusu, durak, ışık havuzu.</summary>
        private void SidewalkProps(MeshKit k, Block b)
        {
            const float h = CityLayout.CurbHeight;
            var lamp = ModelLibrary.Get("p_lamba");
            // dört kenar: kenar boyunca ilerle
            for (int side = 0; side < 4; side++)
            {
                V2 a, c, inward;
                switch (side)
                {
                    case 0: a = new V2(b.X0, b.Z0); c = new V2(b.X1, b.Z0); inward = new V2(0, 1); break;
                    case 1: a = new V2(b.X1, b.Z1); c = new V2(b.X0, b.Z1); inward = new V2(0, -1); break;
                    case 2: a = new V2(b.X0, b.Z1); c = new V2(b.X0, b.Z0); inward = new V2(1, 0); break;
                    default: a = new V2(b.X1, b.Z0); c = new V2(b.X1, b.Z1); inward = new V2(-1, 0); break;
                }
                V2 dir = (c - a).Normalized;
                float len = V2.Distance(a, c);
                V2 mid = (a + c) * 0.5f;
                bool avenue = IsAvenueAt(mid - inward * 2f);
                float spacing = avenue ? 24f : 30f;
                int idx = 0;
                for (float d = 9f; d < len - 8f; d += spacing, idx++)
                {
                    V2 pos = a + dir * d + inward * 0.75f;
                    if (lamp != null)
                    {
                        // lamba kolu +z'ye uzanır: yola (dışarı) baksın
                        float yaw = Yaw(-inward);
                        k.AddModel(lamp, Matrix4x4.TRS(P(pos, h), Quaternion.Euler(0f, yaw, 0f), Vector3.one));
                        AddBox(P(pos, 1.5f), new Vector3(0.3f, 3f, 0.3f), 0f, "Lamba");
                        // gece ışık havuzu (yolun üstünde)
                        V2 pool = pos - inward * 1.6f;
                        float r = 6.5f;
                        k.GlowRect("pool", pool.x - r, pool.y - r, pool.x + r, pool.y + r, 0.05f, new Color32(255, 196, 120, 110));
                    }
                    // aralara ağaç
                    if (!avenue || idx % 2 == 0)
                    {
                        V2 tp = a + dir * (d + spacing * 0.5f) + inward * 1.3f;
                        if (V2.Distance(tp, a) < len - 6f) Tree(k, P(tp, h), Def.Palms && _rng.Chance(0.5f) ? 1 : 0, true);
                    }
                    else if (_rng.Chance(0.5f))
                    {
                        V2 tp = a + dir * (d + spacing * 0.5f) + inward * 0.6f;
                        Prop(k, "p_cop", P(tp, h), 0f, false, 0f);
                    }
                }
                if (avenue && len > 40f && _rng.Chance(0.6f))
                {
                    V2 bs = a + dir * (len * 0.5f) + inward * 1.8f;
                    Prop(k, "p_durak", P(bs, h), Yaw(-inward), true, 0f);
                    AddBox(P(bs, 1.3f), new Vector3(3.6f, 2.6f, 1.6f), Yaw(-inward), "Durak");
                }
                // köşe babaları
                Prop(k, "p_baba", P(a + dir * 1.2f + inward * 0.5f, h), 0f, false, 0f);
                Prop(k, "p_baba", P(c - dir * 1.2f + inward * 0.5f, h), 0f, false, 0f);
            }
            // ışıksız kavşaklarda DUR levhası (bloğun köşelerinde, kenara bakan)
        }

        private bool IsAvenueAt(V2 p)
        {
            for (int i = 0; i < Layout.Nx; i++)
                if (Layout.XClass[i] == RoadClass.Avenue && Mathf.Abs(p.x - Layout.XLines[i]) < CityLayout.HalfAsphalt(RoadClass.Avenue) + 1f) return true;
            for (int j = 0; j < Layout.Nz; j++)
                if (Layout.ZClass[j] == RoadClass.Avenue && Mathf.Abs(p.y - Layout.ZLines[j]) < CityLayout.HalfAsphalt(RoadClass.Avenue) + 1f) return true;
            return false;
        }

        // ------------------------------------------------------------------ şehir dışı
        private void BuildOutskirts()
        {
            // halka yolun dışına seyrek ev ve ağaçlar (deniz tarafı hariç)
            float x0 = Layout.XLines[0], x1 = Layout.XLines[Layout.Nx - 1];
            float z0 = Layout.ZLines[0], z1 = Layout.ZLines[Layout.Nz - 1];
            for (int i = 0; i < 160; i++)
            {
                float px = _rng.Range(Layout.MinX - 220f, Layout.MaxX + 220f);
                float pz = _rng.Range(Layout.MinZ - 220f, Layout.MaxZ + 220f);
                if (px > x0 - 25f && px < x1 + 25f && pz > z0 - 25f && pz < z1 + 25f) continue;
                if (Layout.Coastal)
                {
                    if (Layout.CoastSide == 0 && pz > Layout.SeaLine - 5f) continue;
                    if (Layout.CoastSide == 1 && pz < Layout.SeaLine + 5f) continue;
                    if (Layout.CoastSide == 2 && px < Layout.SeaLine + 5f) continue;
                }
                var k = Chunk(px, pz);
                if (_rng.Chance(0.25f))
                {
                    var hm = ModelLibrary.Get("house" + _rng.Range(0, 4));
                    if (hm != null)
                    {
                        float yaw = _rng.Range(0, 4) * 90f;
                        k.AddModel(hm, Matrix4x4.TRS(new Vector3(px, 0f, pz), Quaternion.Euler(0, yaw, 0), Vector3.one), FacadeColor(_rng.NextUInt()));
                        var sz = hm.GetAnchor("size").Pos;
                        AddBox(new Vector3(px, sz.y * 0.5f, pz) + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, -sz.z * 0.5f), sz, yaw, "Ev");
                    }
                }
                else
                {
                    Tree(k, new Vector3(px, 0f, pz), Def.Palms ? (_rng.Chance(0.4f) ? 1 : 0) : (_rng.Chance(0.5f) ? 2 : 0), true);
                }
            }
            // sahil şeridi: halka cadde ile rıhtım arası promenad
            if (Layout.Coastal)
            {
                const float h = CityLayout.CurbHeight;
                float a0, a1, b0, b1;
                if (Layout.CoastSide == 0) { a0 = Layout.MinX - 320f; a1 = Layout.MaxX + 320f; b0 = z1 + CityLayout.HalfAsphalt(Layout.ZClass[Layout.Nz - 1]); b1 = Layout.SeaLine; }
                else if (Layout.CoastSide == 1) { a0 = Layout.MinX - 320f; a1 = Layout.MaxX + 320f; b0 = Layout.SeaLine; b1 = z0 - CityLayout.HalfAsphalt(Layout.ZClass[0]); }
                else { a0 = Layout.MinZ - 320f; a1 = Layout.MaxZ + 320f; b0 = Layout.SeaLine; b1 = x0 - CityLayout.HalfAsphalt(Layout.XClass[0]); }
                for (float a = a0; a < a1; a += ChunkSize)
                {
                    float ae = Mathf.Min(a + ChunkSize, a1);
                    if (Layout.CoastSide == 2)
                    {
                        var k = Chunk((b0 + b1) * 0.5f, (a + ae) * 0.5f);
                        k.Box("vc", new Vector3(b0, -0.3f, a), new Vector3(b1, h, ae), MeshKit.C("#cfc4ad", 25), CurbSide);
                    }
                    else
                    {
                        var k = Chunk((a + ae) * 0.5f, (b0 + b1) * 0.5f);
                        k.Box("vc", new Vector3(a, -0.3f, b0), new Vector3(ae, h, b1), MeshKit.C("#cfc4ad", 25), CurbSide);
                    }
                }
                if (Layout.CoastSide == 2) AddBox(new Vector3((b0 + b1) * 0.5f, -0.425f, (a0 + a1) * 0.5f), new Vector3(b1 - b0, 1.15f, a1 - a0), 0f, "Sahil");
                else AddBox(new Vector3((a0 + a1) * 0.5f, -0.425f, (b0 + b1) * 0.5f), new Vector3(a1 - a0, 1.15f, b1 - b0), 0f, "Sahil");
                // palmiye + lamba sırası
                float mid = (b0 + b1) * 0.5f;
                for (float a = Layout.MinX - 100f; a < Layout.MaxX + 100f && Layout.CoastSide != 2; a += 18f)
                {
                    var k = Chunk(a, mid);
                    Tree(k, new Vector3(a, h, mid), Def.Palms ? 1 : 0, true);
                    if (((int)(a / 18f)) % 2 == 0) Prop(k, "p_lamba", new Vector3(a + 9f, h, mid), Layout.CoastSide == 0 ? 180f : 0f, true, 0.15f);
                }
                for (float a = Layout.MinZ - 100f; a < Layout.MaxZ + 100f && Layout.CoastSide == 2; a += 18f)
                {
                    var k = Chunk(mid, a);
                    Tree(k, new Vector3(mid, h, a), Def.Palms ? 1 : 0, true);
                    if (((int)(a / 18f)) % 2 == 0) Prop(k, "p_lamba", new Vector3(mid, h, a + 9f), 90f, true, 0.15f);
                }
            }
        }

        // ------------------------------------------------------------------ mini harita
        private void BuildMinimap()
        {
            // özel yer simgeleri
            foreach (var lot in Layout.Lots)
            {
                Color32 c;
                string letter;
                switch (lot.Kind)
                {
                    case LotKind.Garage: c = MeshKit.C("#ffd21a", 255); letter = "G"; break;
                    case LotKind.Repair: c = MeshKit.C("#e74c3c", 255); letter = "T"; break;
                    case LotKind.GasStation: c = MeshKit.C("#2ecc71", 255); letter = "B"; break;
                    case LotKind.TaxiStand: c = MeshKit.C("#f1c40f", 255); letter = "D"; break;
                    case LotKind.Hospital: c = MeshKit.C("#3498db", 255); letter = "H"; break;
                    default: continue;
                }
                Vector3 p = P(lot.CurbPoint - lot.Front * 6f, 0.5f);
                float r = 9f;
                _map.FlatRect("unlit", p.x - r, p.z - r, p.x + r, p.z + r, 0.4f, MeshKit.C("#101215", 255));
                _map.FlatRect("unlit", p.x - r + 1.2f, p.z - r + 1.2f, p.x + r - 1.2f, p.z + r - 1.2f, 0.45f, c);
                // harf (yukarıdan okunur: yerel XY -> dünya XZ, kuzey yukarı)
                var basis = Matrix4x4.TRS(p + Vector3.up * 0.2f, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                PixelFont.Add(_map, "unlit", letter, 2.0f, basis, MeshKit.C("#101215", 255));
            }
            var go = _map.Spawn("MiniHarita", transform, Layers.Minimap, false);
            if (go != null)
            {
                var r = go.GetComponent<MeshRenderer>();
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            _map = null;
        }

        // ------------------------------------------------------------------ başlangıç noktası
        private void ChooseSpawn()
        {
            var lot = Layout.GarageLot;
            V2 p;
            V2 dir;
            if (lot != null)
            {
                // bordürün hemen önündeki şerit, bordür aracın sağında kalacak yönde
                p = lot.CurbPoint + lot.Front * 1.9f;
                dir = lot.Front.Right;
            }
            else
            {
                var n = Layout.Graph.Nodes[Layout.Graph.Nodes.Count / 2];
                p = n.Pos + new V2(1.8f, 12f);
                dir = new V2(0, 1);
            }
            SpawnPoint = new Vector3(p.x, 0.6f, p.y);
            SpawnRotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y), Vector3.up);
        }

        /// <summary>Verilen konum için yaklaşık hız limiti (m/s).</summary>
        public float SpeedLimitAt(Vector3 pos)
        {
            return IsAvenueAt(new V2(pos.x, pos.z)) ? 70f / 3.6f : 50f / 3.6f;
        }

        public bool OnSidewalk(Vector3 pos)
        {
            var b = Layout.BlockAt(new V2(pos.x, pos.z));
            return b != null;
        }
    }
}
