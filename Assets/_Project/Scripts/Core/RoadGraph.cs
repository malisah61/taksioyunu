using System;
using System.Collections.Generic;

namespace Taksi.Core
{
    public sealed class RoadNode
    {
        public int Id;
        public int I, J;
        public V2 Pos;
        public bool HasLight;          // trafik ışığı var mı
        public float HalfX;            // kavşak kutusunun yarı genişliği (x yönünde) = kuzey-güney yolunun yarı asfaltı
        public float HalfZ;
        public readonly List<int> Edges = new List<int>();
    }

    public sealed class RoadEdge
    {
        public int Id;
        public int A, B;
        public RoadClass Class;
        public float Length;
        public V2 Dir;                 // A'dan B'ye birim vektör
        public bool AlongX;            // true: doğu-batı yönünde uzanır
        public string Name;
        public int Lanes => CityLayout.LanesPerDir(Class);
        public float SpeedLimit => CityLayout.SpeedLimitKmh(Class) / 3.6f;
        public int Other(int node) => node == A ? B : A;
    }

    /// <summary>Kavşak ızgarası: düğümler kavşaklar, kenarlar iki kavşak arasındaki yollar. A* ile rota bulur.</summary>
    public sealed class RoadGraph
    {
        public const float CrosswalkDepth = 4.0f;

        public readonly List<RoadNode> Nodes = new List<RoadNode>();
        public readonly List<RoadEdge> Edges = new List<RoadEdge>();
        private int _nx, _nz;

        public RoadNode Node(int i, int j) => Nodes[j * _nx + i];

        public static RoadGraph FromGrid(CityLayout c)
        {
            var g = new RoadGraph { _nx = c.Nx, _nz = c.Nz };
            for (int j = 0; j < c.Nz; j++)
            {
                for (int i = 0; i < c.Nx; i++)
                {
                    bool border = i == 0 || j == 0 || i == c.Nx - 1 || j == c.Nz - 1;
                    bool avenueX = c.XClass[i] == RoadClass.Avenue, avenueZ = c.ZClass[j] == RoadClass.Avenue;
                    g.Nodes.Add(new RoadNode
                    {
                        Id = j * c.Nx + i,
                        I = i,
                        J = j,
                        Pos = new V2(c.XLines[i], c.ZLines[j]),
                        HalfX = CityLayout.HalfAsphalt(c.XClass[i]),
                        HalfZ = CityLayout.HalfAsphalt(c.ZClass[j]),
                        HasLight = !border && (avenueX || avenueZ),
                    });
                }
            }
            for (int j = 0; j < c.Nz; j++)
            {
                for (int i = 0; i < c.Nx; i++)
                {
                    if (i + 1 < c.Nx) g.AddEdge(g.Node(i, j), g.Node(i + 1, j), c.ZClass[j], true, c.ZNames[j]);
                    if (j + 1 < c.Nz) g.AddEdge(g.Node(i, j), g.Node(i, j + 1), c.XClass[i], false, c.XNames[i]);
                }
            }
            return g;
        }

        private void AddEdge(RoadNode a, RoadNode b, RoadClass cls, bool alongX, string name)
        {
            var e = new RoadEdge
            {
                Id = Edges.Count,
                A = a.Id,
                B = b.Id,
                Class = cls,
                Length = V2.Distance(a.Pos, b.Pos),
                Dir = (b.Pos - a.Pos).Normalized,
                AlongX = alongX,
                Name = name,
            };
            Edges.Add(e);
            a.Edges.Add(e.Id);
            b.Edges.Add(e.Id);
        }

        /// <summary>Düğümün, verilen yönden gelen bir aracın durması gereken yarı mesafesi (kavşak + yaya geçidi).</summary>
        public float StopDistance(RoadNode n, bool travelAlongX) => (travelAlongX ? n.HalfX : n.HalfZ) + CrosswalkDepth;

        /// <summary>from düğümünden to düğümüne giden araç için şerit (0 = orta çizgiye yakın) üzerindeki başlangıç ve bitiş noktaları.</summary>
        public void LaneSegment(RoadEdge e, int from, int lane, out V2 start, out V2 end)
        {
            var a = Nodes[from];
            var b = Nodes[e.Other(from)];
            V2 dir = (b.Pos - a.Pos).Normalized;
            V2 off = dir.Right * (CityLayout.LaneWidth * (lane + 0.5f));
            start = a.Pos + dir * StopDistance(a, e.AlongX) + off;
            end = b.Pos - dir * StopDistance(b, e.AlongX) + off;
        }

        public int NearestEdge(V2 p, out float t, out float dist)
        {
            int best = -1;
            dist = float.MaxValue;
            t = 0f;
            foreach (var e in Edges)
            {
                V2 a = Nodes[e.A].Pos, b = Nodes[e.B].Pos;
                V2 ab = b - a;
                float tt = MathF2.Clamp01(V2.Dot(p - a, ab) / Math.Max(ab.SqrLength, 1e-4f));
                float d = V2.Distance(p, a + ab * tt);
                if (d < dist)
                {
                    dist = d;
                    best = e.Id;
                    t = tt;
                }
            }
            return best;
        }

        public int NearestNode(V2 p)
        {
            int best = 0;
            float bd = float.MaxValue;
            foreach (var n in Nodes)
            {
                float d = (n.Pos - p).SqrLength;
                if (d < bd) { bd = d; best = n.Id; }
            }
            return best;
        }

        /// <summary>A* ile düğüm yolu. Bulamazsa boş liste.</summary>
        public List<int> FindPath(int from, int to)
        {
            var result = new List<int>();
            if (from < 0 || to < 0 || from >= Nodes.Count || to >= Nodes.Count) return result;
            if (from == to) { result.Add(from); return result; }
            int n = Nodes.Count;
            var g = new float[n];
            var f = new float[n];
            var prev = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { g[i] = float.MaxValue; f[i] = float.MaxValue; prev[i] = -1; }
            g[from] = 0f;
            f[from] = V2.Distance(Nodes[from].Pos, Nodes[to].Pos);
            var open = new List<int> { from };
            while (open.Count > 0)
            {
                int bi = 0;
                for (int k = 1; k < open.Count; k++) if (f[open[k]] < f[open[bi]]) bi = k;
                int cur = open[bi];
                open.RemoveAt(bi);
                if (cur == to) break;
                closed[cur] = true;
                foreach (int eid in Nodes[cur].Edges)
                {
                    var e = Edges[eid];
                    int nb = e.Other(cur);
                    if (closed[nb]) continue;
                    // caddeleri hafifçe tercih et
                    float cost = e.Length * (e.Class == RoadClass.Avenue ? 0.85f : 1f);
                    float ng = g[cur] + cost;
                    if (ng < g[nb])
                    {
                        g[nb] = ng;
                        f[nb] = ng + V2.Distance(Nodes[nb].Pos, Nodes[to].Pos) * 0.85f;
                        prev[nb] = cur;
                        if (!open.Contains(nb)) open.Add(nb);
                    }
                }
            }
            if (prev[to] < 0) return result;
            for (int c = to; c >= 0; c = prev[c]) result.Add(c);
            result.Reverse();
            return result;
        }

        /// <summary>
        /// GPS rotası: konumdan hedef noktaya giden çizgi (dünya XZ). Uzunluğu out ile döner.
        /// Başlangıç ve hedef kenarın iki ucu denenir, en kısa olan seçilir.
        /// </summary>
        public List<V2> Route(V2 from, V2 to, out float length)
        {
            int es = NearestEdge(from, out _, out _);
            int et = NearestEdge(to, out _, out _);
            var best = new List<V2>();
            length = float.MaxValue;
            if (es < 0 || et < 0) return best;
            var E1 = Edges[es];
            var E2 = Edges[et];
            if (es == et)
            {
                best.Add(from);
                best.Add(to);
                length = V2.Distance(from, to);
                return best;
            }
            foreach (int s in new[] { E1.A, E1.B })
            {
                foreach (int t in new[] { E2.A, E2.B })
                {
                    var path = FindPath(s, t);
                    if (path.Count == 0) continue;
                    float len = V2.Distance(from, Nodes[s].Pos) + V2.Distance(Nodes[t].Pos, to);
                    for (int k = 1; k < path.Count; k++) len += V2.Distance(Nodes[path[k - 1]].Pos, Nodes[path[k]].Pos);
                    // hedef kenarda karşı uçtan dolanmayı önle: son düğüm diğer ucu da içeriyorsa kırp
                    if (len < length)
                    {
                        length = len;
                        best.Clear();
                        best.Add(from);
                        foreach (int id in path) best.Add(Nodes[id].Pos);
                        best.Add(to);
                    }
                }
            }
            Simplify(best);
            return best;
        }

        /// <summary>Başlangıçtaki gereksiz geri dönüşleri temizler (konum zaten ilk düğümü geçtiyse).</summary>
        private static void Simplify(List<V2> pts)
        {
            if (pts.Count >= 3)
            {
                V2 a = pts[0], b = pts[1], c = pts[2];
                // a -> b -> c geri dönüş yapıyorsa b'yi at
                if (V2.Dot((b - a).Normalized, (c - b).Normalized) < -0.7f) pts.RemoveAt(1);
            }
            if (pts.Count >= 3)
            {
                int n = pts.Count;
                V2 a = pts[n - 3], b = pts[n - 2], c = pts[n - 1];
                if (V2.Dot((b - a).Normalized, (c - b).Normalized) < -0.7f) pts.RemoveAt(n - 2);
            }
        }

        public static float PolylineLength(List<V2> pts)
        {
            float l = 0f;
            for (int i = 1; i < pts.Count; i++) l += V2.Distance(pts[i - 1], pts[i]);
            return l;
        }
    }
}
