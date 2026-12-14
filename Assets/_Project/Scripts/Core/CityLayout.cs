using System;
using System.Collections.Generic;

namespace Taksi.Core
{
    public enum RoadClass { Street = 0, Avenue = 1 }

    public enum LotKind
    {
        Apartment = 0, ShopApartment = 1, House = 2, Tower = 3, Kenney = 4,
        Garage = 10, Repair = 11, GasStation = 12, TaxiStand = 13, Mosque = 14, ClockTower = 15,
        Mall = 16, Hospital = 17, BusStation = 18, Park = 19,
    }

    public enum BlockKind { Normal = 0, Park = 1, Plaza = 2 }

    /// <summary>Bina parseli. Ön yüz Front yönüne (sokağa) bakar.</summary>
    public sealed class Lot
    {
        public int Id;
        public LotKind Kind;
        public V2 Center;          // ön cephe orta noktası (kaldırım kenarında değil, parsel önünde)
        public V2 Front;           // birim vektör, sokağa doğru
        public float Width;        // cephe genişliği
        public float Depth;
        public int Variant;
        public int BlockIndex;
        public int EdgeId = -1;    // önündeki yol kenarı
        public V2 CurbPoint;       // önündeki kaldırım kenarı (yolcu inip biner)
        public string Name;        // varsa adlı yer
        public uint ColorSeed;
    }

    public sealed class Block
    {
        public int Index;
        public int I, J;           // ızgara hücresi
        public float X0, Z0, X1, Z1; // kaldırım kenarları (bordür çizgisi)
        public BlockKind Kind;
        public string District;
        public readonly List<int> Lots = new List<int>();
        public float CenterX => (X0 + X1) * 0.5f;
        public float CenterZ => (Z0 + Z1) * 0.5f;
    }

    /// <summary>Adlandırılmış varış noktası.</summary>
    public sealed class Place
    {
        public string Name;
        public string District;
        public V2 Curb;            // aracın durması gereken nokta (şeridin sağ kenarı)
        public V2 Door;            // yolcunun yürüyeceği nokta
        public int EdgeId;
        public LotKind Kind;
        public bool Landmark;
    }

    /// <summary>
    /// Izgara tabanlı şehir planı. Tamamen deterministik (aynı seed = aynı şehir) ve Unity'siz test edilebilir.
    /// X çizgileri kuzey-güney giden yollar (sabit x), Z çizgileri doğu-batı giden yollar (sabit z).
    /// </summary>
    public sealed class CityLayout
    {
        public const float LaneWidth = 3.5f;
        public const float StreetSidewalk = 3.0f;
        public const float AvenueSidewalk = 3.5f;
        public const float CurbHeight = 0.15f;

        public CityDef Def;
        public readonly List<float> XLines = new List<float>();
        public readonly List<float> ZLines = new List<float>();
        public readonly List<RoadClass> XClass = new List<RoadClass>();
        public readonly List<RoadClass> ZClass = new List<RoadClass>();
        public readonly List<string> XNames = new List<string>();
        public readonly List<string> ZNames = new List<string>();
        public readonly List<Block> Blocks = new List<Block>();
        public readonly List<Lot> Lots = new List<Lot>();
        public readonly List<Place> Places = new List<Place>();
        public RoadGraph Graph;
        public float MinX, MaxX, MinZ, MaxZ;
        public bool Coastal;
        public int CoastSide;          // 0 kuzey, 1 güney, 2 batı
        public float SeaLine;          // deniz kıyı çizgisi koordinatı
        public Lot GarageLot, RepairLot, GasLot;
        public readonly List<Lot> TaxiStands = new List<Lot>();

        public static float HalfAsphalt(RoadClass c) => c == RoadClass.Avenue ? LaneWidth * 2f : LaneWidth;
        public static int LanesPerDir(RoadClass c) => c == RoadClass.Avenue ? 2 : 1;
        public static float Sidewalk(RoadClass c) => c == RoadClass.Avenue ? AvenueSidewalk : StreetSidewalk;
        public static float SpeedLimitKmh(RoadClass c) => c == RoadClass.Avenue ? 70f : 50f;

        public int Nx => XLines.Count;
        public int Nz => ZLines.Count;

        public static CityLayout Generate(CityDef def)
        {
            var c = new CityLayout { Def = def };
            c.Build();
            return c;
        }

        private void Build()
        {
            var rng = new Rng(Def.Seed);
            int nx = Def.BlocksX + 1, nz = Def.BlocksZ + 1;
            // çizgi aralıkları: 70-92 m
            float x = 0f;
            for (int i = 0; i < nx; i++)
            {
                XLines.Add(x);
                x += rng.Range(70f, 92f);
            }
            float z = 0f;
            for (int j = 0; j < nz; j++)
            {
                ZLines.Add(z);
                z += rng.Range(70f, 92f);
            }
            // merkeze göre kaydır
            float ox = XLines[nx - 1] * 0.5f, oz = ZLines[nz - 1] * 0.5f;
            for (int i = 0; i < nx; i++) XLines[i] -= ox;
            for (int j = 0; j < nz; j++) ZLines[j] -= oz;
            // yol sınıfları: kenar halkası + her 2-3 çizgide bir cadde
            for (int i = 0; i < nx; i++) XClass.Add((i == 0 || i == nx - 1 || i == nx / 2 || (nx > 6 && i == nx / 4)) ? RoadClass.Avenue : RoadClass.Street);
            for (int j = 0; j < nz; j++) ZClass.Add((j == 0 || j == nz - 1 || j == nz / 2 || (nz > 6 && j == (3 * nz) / 4)) ? RoadClass.Avenue : RoadClass.Street);
            NameStreets(rng);

            MinX = XLines[0] - 120f; MaxX = XLines[nx - 1] + 120f;
            MinZ = ZLines[0] - 120f; MaxZ = ZLines[nz - 1] + 120f;
            Coastal = Def.Coastal;
            CoastSide = Def.CoastSide;
            if (Coastal)
            {
                if (CoastSide == 0) SeaLine = ZLines[nz - 1] + HalfAsphalt(ZClass[nz - 1]) + 28f;
                else if (CoastSide == 1) SeaLine = ZLines[0] - HalfAsphalt(ZClass[0]) - 28f;
                else SeaLine = XLines[0] - HalfAsphalt(XClass[0]) - 28f;
            }

            Graph = RoadGraph.FromGrid(this);
            BuildBlocks(rng);
            BuildLots(rng);
            BuildPlaces();
        }

        private void NameStreets(Rng rng)
        {
            var av = new List<string>(Names.Avenues);
            var st = new List<string>(Names.Streets);
            Shuffle(av, rng);
            Shuffle(st, rng);
            int ai = 0, si = 0;
            for (int i = 0; i < XLines.Count; i++)
                XNames.Add(XClass[i] == RoadClass.Avenue ? av[ai++ % av.Count] : st[si++ % st.Count] + " Sokak");
            for (int j = 0; j < ZLines.Count; j++)
                ZNames.Add(ZClass[j] == RoadClass.Avenue ? av[ai++ % av.Count] : st[si++ % st.Count] + " Sokak");
        }

        private static void Shuffle<T>(List<T> list, Rng rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int k = rng.Range(0, i + 1);
                T t = list[i];
                list[i] = list[k];
                list[k] = t;
            }
        }

        private void BuildBlocks(Rng rng)
        {
            int nb = 0;
            int bx = XLines.Count - 1, bz = ZLines.Count - 1;
            int parkA = rng.Range(0, bx * bz), parkB = rng.Range(0, bx * bz);
            int plaza = (bz / 2) * bx + bx / 2;              // merkez meydan
            if (parkA == plaza) parkA = (parkA + 1) % (bx * bz);
            if (parkB == plaza || parkB == parkA) parkB = (parkB + bx + 1) % (bx * bz);
            for (int j = 0; j < bz; j++)
            {
                for (int i = 0; i < bx; i++)
                {
                    var b = new Block
                    {
                        Index = nb,
                        I = i,
                        J = j,
                        X0 = XLines[i] + HalfAsphalt(XClass[i]),
                        X1 = XLines[i + 1] - HalfAsphalt(XClass[i + 1]),
                        Z0 = ZLines[j] + HalfAsphalt(ZClass[j]),
                        Z1 = ZLines[j + 1] - HalfAsphalt(ZClass[j + 1]),
                    };
                    b.Kind = nb == plaza ? BlockKind.Plaza : (nb == parkA || nb == parkB) ? BlockKind.Park : BlockKind.Normal;
                    b.District = Def.Districts[(i * 7 + j * 3 + Def.Seed) % Def.Districts.Length];
                    Blocks.Add(b);
                    nb++;
                }
            }
        }

        /// <summary>Merkeze uzaklık (0 = merkez, 1 = kenar).</summary>
        public float Centrality(float px, float pz)
        {
            float hx = (XLines[XLines.Count - 1] - XLines[0]) * 0.5f;
            float hz = (ZLines[ZLines.Count - 1] - ZLines[0]) * 0.5f;
            float d = Math.Max(Math.Abs(px) / Math.Max(hx, 1f), Math.Abs(pz) / Math.Max(hz, 1f));
            return MathF2.Clamp01(d);
        }

        private void BuildLots(Rng rng)
        {
            // özel binalar hangi bloklarda?
            int nBlocks = Blocks.Count;
            var normal = new List<int>();
            foreach (var b in Blocks) if (b.Kind == BlockKind.Normal) normal.Add(b.Index);
            Shuffle(normal, rng);
            int pick = 0;
            int Next() => normal.Count == 0 ? 0 : normal[(pick++) % normal.Count];
            int garageBlock = Next(), repairBlock = Next(), gasBlock = Next(), mallBlock = Next(), hospBlock = Next(), busBlock = Next();
            int standA = Next(), standB = Next();
            foreach (var b in Blocks)
            {
                if (b.Kind == BlockKind.Park || b.Kind == BlockKind.Plaza)
                {
                    LayoutPlaza(b, rng);
                    continue;
                }
                var specials = new List<LotKind>();
                if (b.Index == garageBlock) specials.Add(LotKind.Garage);
                if (b.Index == repairBlock) specials.Add(LotKind.Repair);
                if (b.Index == gasBlock) specials.Add(LotKind.GasStation);
                if (b.Index == mallBlock) specials.Add(LotKind.Mall);
                if (b.Index == hospBlock) specials.Add(LotKind.Hospital);
                if (b.Index == busBlock) specials.Add(LotKind.BusStation);
                if (b.Index == standA || b.Index == standB) specials.Add(LotKind.TaxiStand);
                LayoutBlock(b, rng, specials);
            }
        }

        private static float SpecialWidth(LotKind k)
        {
            switch (k)
            {
                case LotKind.Garage: return 24f;
                case LotKind.Repair: return 20f;
                case LotKind.GasStation: return 22f;
                case LotKind.Mall: return 48f;
                case LotKind.Hospital: return 28f;
                case LotKind.BusStation: return 42f;
                case LotKind.TaxiStand: return 8f;
                default: return 14f;
            }
        }

        private static float SpecialDepth(LotKind k)
        {
            switch (k)
            {
                case LotKind.Garage: return 15f;
                case LotKind.Repair: return 14f;
                case LotKind.GasStation: return 20f;
                case LotKind.Mall: return 31f;
                case LotKind.Hospital: return 19f;
                case LotKind.BusStation: return 17f;
                case LotKind.TaxiStand: return 4f;
                default: return 14f;
            }
        }

        private void LayoutBlock(Block b, Rng rng, List<LotKind> specials)
        {
            float sw = 3f;
            // dört kenar: 0 güney (ön -z), 1 kuzey (+z), 2 batı (-x), 3 doğu (+x)
            float x0 = b.X0 + sw, x1 = b.X1 - sw, z0 = b.Z0 + sw, z1 = b.Z1 - sw;
            float depthMax = Math.Min((x1 - x0), (z1 - z0)) * 0.45f;
            float cen = Centrality(b.CenterX, b.CenterZ);
            for (int side = 0; side < 4; side++)
            {
                V2 front;
                V2 start, dir;
                float len;
                // köşeleri kuzey/güney kenarları alır; doğu/batı kenarları içeriden başlar
                switch (side)
                {
                    case 0: front = new V2(0, -1); start = new V2(x0, z0); dir = new V2(1, 0); len = x1 - x0; break;
                    case 1: front = new V2(0, 1); start = new V2(x1, z1); dir = new V2(-1, 0); len = x1 - x0; break;
                    case 2: front = new V2(-1, 0); start = new V2(x0, z1 - depthMax); dir = new V2(0, -1); len = (z1 - z0) - 2f * depthMax; break;
                    default: front = new V2(1, 0); start = new V2(x1, z0 + depthMax); dir = new V2(0, 1); len = (z1 - z0) - 2f * depthMax; break;
                }
                float pos = 0f;
                while (len - pos > 9f)
                {
                    LotKind kind;
                    float w;
                    if (specials.Count > 0 && len - pos >= SpecialWidth(specials[0]) && (side == 0 || side == 1))
                    {
                        kind = specials[0];
                        specials.RemoveAt(0);
                        w = SpecialWidth(kind);
                    }
                    else
                    {
                        float r = rng.Value();
                        if (cen < 0.35f) kind = r < 0.25f ? LotKind.Tower : (r < 0.75f ? LotKind.ShopApartment : LotKind.Apartment);
                        else if (cen < 0.75f) kind = r < 0.45f ? LotKind.ShopApartment : (r < 0.8f ? LotKind.Apartment : LotKind.Kenney);
                        else kind = r < 0.45f ? LotKind.House : (r < 0.75f ? LotKind.Apartment : LotKind.Kenney);
                        w = kind == LotKind.Tower ? 20f : kind == LotKind.House ? 12f : kind == LotKind.Kenney ? 13f : rng.Range(12f, 17f);
                        if (pos + w > len) w = len - pos;
                        if (w < 9f) break;
                    }
                    float d = Math.Min(kind == LotKind.Tower ? 18f : SpecialDepth(kind), depthMax);
                    if (kind == LotKind.TaxiStand) d = 4f;
                    var lot = new Lot
                    {
                        Id = Lots.Count,
                        Kind = kind,
                        Front = front,
                        Width = w,
                        Depth = d,
                        Variant = rng.Range(0, 64),
                        BlockIndex = b.Index,
                        ColorSeed = rng.NextUInt(),
                    };
                    lot.Center = start + dir * (pos + w * 0.5f);
                    // kaldırım kenarı (bordür) noktası
                    lot.CurbPoint = lot.Center + front * sw;
                    Lots.Add(lot);
                    b.Lots.Add(lot.Id);
                    if (kind == LotKind.Garage) GarageLot = lot;
                    if (kind == LotKind.Repair) RepairLot = lot;
                    if (kind == LotKind.GasStation) GasLot = lot;
                    if (kind == LotKind.TaxiStand) TaxiStands.Add(lot);
                    pos += w + (kind == LotKind.TaxiStand ? 2f : rng.Range(0.5f, 2.5f));
                }
            }
            // kalan özel binalar (sığmadıysa) bir sonraki fırsatta yok sayılmasın: köşe doldurma
            foreach (var k in specials)
            {
                var lot = new Lot
                {
                    Id = Lots.Count,
                    Kind = k,
                    Front = new V2(0, -1),
                    Width = Math.Min(SpecialWidth(k), (x1 - x0) * 0.9f),
                    Depth = Math.Min(SpecialDepth(k), depthMax),
                    BlockIndex = b.Index,
                    ColorSeed = rng.NextUInt(),
                };
                lot.Center = new V2((x0 + x1) * 0.5f, z0 + depthMax + 2f);
                lot.CurbPoint = new V2(lot.Center.x, b.Z0);
                Lots.Add(lot);
                b.Lots.Add(lot.Id);
                if (k == LotKind.Garage) GarageLot = lot;
                if (k == LotKind.Repair) RepairLot = lot;
                if (k == LotKind.GasStation) GasLot = lot;
            }
        }

        private void LayoutPlaza(Block b, Rng rng)
        {
            var lot = new Lot
            {
                Id = Lots.Count,
                Kind = b.Kind == BlockKind.Plaza ? (Def.Landmark == 1 ? LotKind.ClockTower : LotKind.Mosque) : LotKind.Park,
                Center = new V2(b.CenterX, b.CenterZ),
                Front = new V2(0, -1),
                Width = b.X1 - b.X0,
                Depth = b.Z1 - b.Z0,
                BlockIndex = b.Index,
                ColorSeed = rng.NextUInt(),
            };
            lot.CurbPoint = new V2(b.CenterX, b.Z0);
            Lots.Add(lot);
            b.Lots.Add(lot.Id);
        }

        private void BuildPlaces()
        {
            // her parsel için en yakın yol kenarı + şerit kenarı noktası
            foreach (var lot in Lots)
            {
                var b = Blocks[lot.BlockIndex];
                V2 curb = lot.CurbPoint;
                // bordür noktasını gerçekten bloğun kenarına oturt
                if (lot.Front.y < -0.5f) curb = new V2(lot.Center.x, b.Z0);
                else if (lot.Front.y > 0.5f) curb = new V2(lot.Center.x, b.Z1);
                else if (lot.Front.x < -0.5f) curb = new V2(b.X0, lot.Center.y);
                else curb = new V2(b.X1, lot.Center.y);
                if (lot.Kind == LotKind.Park || lot.Kind == LotKind.Mosque || lot.Kind == LotKind.ClockTower)
                    curb = new V2(MathF2.Clamp(lot.Center.x, b.X0 + 8f, b.X1 - 8f), b.Z0);
                lot.CurbPoint = curb;
                int e = Graph.NearestEdge(curb, out _, out _);
                lot.EdgeId = e;
                string district = b.District;
                string street = StreetNameAt(curb);
                string name;
                bool landmark = true;
                switch (lot.Kind)
                {
                    case LotKind.Garage: name = "Taksi Garajı"; break;
                    case LotKind.Repair: name = "Tamirhane"; break;
                    case LotKind.GasStation: name = "Akaryakıt İstasyonu"; break;
                    case LotKind.TaxiStand: name = district + " Taksi Durağı"; break;
                    case LotKind.Mosque: name = Def.MosqueName; break;
                    case LotKind.ClockTower: name = Def.SquareName; break;
                    case LotKind.Mall: name = Def.MallName; break;
                    case LotKind.Hospital: name = Def.HospitalName; break;
                    case LotKind.BusStation: name = Def.BusStationName; break;
                    case LotKind.Park: name = district + " Parkı"; break;
                    default:
                        landmark = false;
                        name = street + " No:" + (1 + (int)(lot.ColorSeed % 97));
                        break;
                }
                lot.Name = name;
                Places.Add(new Place
                {
                    Name = name,
                    District = district,
                    Curb = curb,
                    Door = lot.Center,
                    EdgeId = e,
                    Kind = lot.Kind,
                    Landmark = landmark,
                });
            }
        }

        public string StreetNameAt(V2 p)
        {
            float best = float.MaxValue;
            string name = "";
            for (int i = 0; i < XLines.Count; i++)
            {
                float d = Math.Abs(p.x - XLines[i]);
                if (d < best) { best = d; name = XNames[i]; }
            }
            for (int j = 0; j < ZLines.Count; j++)
            {
                float d = Math.Abs(p.y - ZLines[j]);
                if (d < best) { best = d; name = ZNames[j]; }
            }
            return name;
        }

        /// <summary>Nokta asfalt üzerinde mi?</summary>
        public bool OnRoad(V2 p)
        {
            for (int i = 0; i < XLines.Count; i++)
                if (Math.Abs(p.x - XLines[i]) <= HalfAsphalt(XClass[i]) && p.y >= ZLines[0] - 10f && p.y <= ZLines[ZLines.Count - 1] + 10f) return true;
            for (int j = 0; j < ZLines.Count; j++)
                if (Math.Abs(p.y - ZLines[j]) <= HalfAsphalt(ZClass[j]) && p.x >= XLines[0] - 10f && p.x <= XLines[XLines.Count - 1] + 10f) return true;
            return false;
        }

        public Block BlockAt(V2 p)
        {
            foreach (var b in Blocks)
                if (p.x >= b.X0 && p.x <= b.X1 && p.y >= b.Z0 && p.y <= b.Z1) return b;
            return null;
        }
    }
}
