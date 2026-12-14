using Taksi.Core;
using UnityEngine;

namespace Taksi.Traffic
{
    /// <summary>
    /// Yapay zekâ aracı: şerit takip eder, kavşakta yön seçer (Bezier dönüş), önündeki araca göre
    /// yavaşlar, kırmızıda durur. Kinematik rigidbody: oyuncu çarparsa oyuncu sekip araç bir süre bekler.
    /// </summary>
    public sealed class TrafficCar : MonoBehaviour
    {
        public TrafficManager Manager;
        public Renderer BodyRenderer;
        public Transform[] Wheels;
        public float WheelRadius = 0.31f;
        public float Length = 4.5f;
        public Color Paint;

        public float Speed { get; private set; }
        public Vector3 Forward => transform.forward;
        public bool Active { get; set; }

        private RoadGraph _g;
        private Rigidbody _rb;
        private MaterialPropertyBlock _mpb;
        private int _edge, _from, _lane;
        private bool _turning;
        private Vector3 _segA, _segB;           // düz şerit
        private Vector3 _b0, _b1, _b2;          // dönüş eğrisi
        private float _t, _segLen, _curveLen;
        private float _targetSpeed, _limit, _drive;
        private int _nextEdge = -1, _nextFrom = -1;
        private float _stuckTimer, _waitTimer;
        private float _wheelAngle;
        private int _blink;   // -1 sol, 0 yok, 1 sağ
        private float _blinkT;
        private bool _reservedNode;
        private int _reservedNodeId = -1;

        public void Setup(TrafficManager m, RoadGraph g, Rigidbody rb)
        {
            Manager = m;
            _g = g;
            _rb = rb;
            _mpb = new MaterialPropertyBlock();
            _drive = Random.Range(0.82f, 1.0f);
        }

        public void Place(int edge, int from, int lane, float t01)
        {
            _edge = edge;
            _from = from;
            _lane = lane;
            _turning = false;
            var e = _g.Edges[edge];
            V2 s, en;
            _g.LaneSegment(e, from, Mathf.Min(lane, e.Lanes - 1), out s, out en);
            _segA = new Vector3(s.x, 0f, s.y);
            _segB = new Vector3(en.x, 0f, en.y);
            _segLen = Vector3.Distance(_segA, _segB);
            _t = Mathf.Clamp01(t01) * _segLen;
            _limit = e.SpeedLimit * _drive;
            Speed = _limit * 0.6f;
            _waitTimer = 0f;
            _stuckTimer = 0f;
            _nextEdge = -1;
            _blink = 0;
            Active = true;
            ReleaseNode();
            Vector3 p = Vector3.Lerp(_segA, _segB, _t / Mathf.Max(_segLen, 0.01f));
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(_segB - _segA, Vector3.up));
            if (_rb != null)
            {
                _rb.position = p;
                _rb.rotation = transform.rotation;
            }
            UpdatePaint();
        }

        public void UpdatePaint()
        {
            if (BodyRenderer == null) return;
            BodyRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(MaterialLibrary.PaintColorId, Paint);
            BodyRenderer.SetPropertyBlock(_mpb);
        }

        public Vector3 Position => transform.position;

        public void Tick(float dt, float night)
        {
            if (_g == null) return;
            if (_waitTimer > 0f)
            {
                _waitTimer -= dt;
                Speed = Mathf.MoveTowards(Speed, 0f, 12f * dt);
                Lights(night, true);
                return;
            }
            // hedef hız: limit, önündeki araç, kırmızı ışık, dönüş
            float target = _limit;
            float gap = Manager.GapAhead(this, 28f);
            if (gap < 28f) target = Mathf.Min(target, Mathf.Max(0f, (gap - 3.0f) * 0.75f));
            if (!_turning)
            {
                float toEnd = _segLen - _t;
                var e = _g.Edges[_edge];
                int nodeId = e.Other(_from);
                if (toEnd < 30f)
                {
                    bool canGo = Manager.MayEnter(this, nodeId, e.AlongX, toEnd);
                    if (!canGo) target = Mathf.Min(target, Mathf.Max(0f, (toEnd - 0.5f) * 0.9f));
                    else if (_nextEdge >= 0 && _blink != 0) target = Mathf.Min(target, 6.5f + toEnd * 0.4f);
                }
            }
            else target = Mathf.Min(target, _blink != 0 ? 6.5f : _limit);

            float acc = target > Speed ? 2.6f : 7.5f;
            Speed = Mathf.MoveTowards(Speed, target, acc * dt);
            if (Speed < 0.2f && target < 0.2f) _stuckTimer += dt; else _stuckTimer = 0f;

            Advance(Speed * dt);
            Lights(night, target < Speed - 0.5f || Speed < 0.3f);
            // tekerlek dönüşü
            _wheelAngle += Speed * dt / Mathf.Max(WheelRadius, 0.2f) * Mathf.Rad2Deg;
            if (Wheels != null)
            {
                for (int i = 0; i < Wheels.Length; i++)
                    if (Wheels[i] != null) Wheels[i].localRotation = Quaternion.Euler(_wheelAngle, 0f, 0f);
            }
        }

        private void Advance(float ds)
        {
            Vector3 pos, fwd;
            if (!_turning)
            {
                _t += ds;
                if (_t >= _segLen)
                {
                    float over = _t - _segLen;
                    BeginTurn();
                    _t = over;
                }
            }
            if (_turning)
            {
                float u = Mathf.Clamp01(_t / Mathf.Max(_curveLen, 0.01f));
                if (u >= 1f)
                {
                    float over = _t - _curveLen;
                    EndTurn();
                    _t = over;
                }
            }
            if (_turning)
            {
                float u = Mathf.Clamp01(_t / Mathf.Max(_curveLen, 0.01f));
                pos = Bezier(u);
                fwd = BezierTangent(u);
            }
            else
            {
                float u = Mathf.Clamp01(_t / Mathf.Max(_segLen, 0.01f));
                pos = Vector3.Lerp(_segA, _segB, u);
                fwd = _segB - _segA;
            }
            if (fwd.sqrMagnitude < 1e-6f) fwd = transform.forward;
            var rot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            if (_rb != null)
            {
                _rb.MovePosition(pos);
                _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, rot, 0.5f));
            }
            else transform.SetPositionAndRotation(pos, rot);
        }

        public void ChooseNextIfNeeded()
        {
            if (_nextEdge < 0 || _nextFrom != _g.Edges[_edge].Other(_from)) ChooseNext();
        }

        /// <summary>Kavşağa girerken sonraki kenarı seç (geri dönüş yok, düz gitmeyi tercih eder).</summary>
        public void ChooseNext()
        {
            var e = _g.Edges[_edge];
            int node = e.Other(_from);
            var n = _g.Nodes[node];
            int best = -1;
            float bestScore = -999f;
            V2 inDir = (n.Pos - _g.Nodes[_from].Pos).Normalized;
            foreach (int eid in n.Edges)
            {
                if (eid == _edge) continue;
                var ne = _g.Edges[eid];
                V2 outDir = (_g.Nodes[ne.Other(node)].Pos - n.Pos).Normalized;
                float straight = V2.Dot(inDir, outDir);
                float score = Random.value + (straight > 0.5f ? 0.9f : 0f);
                if (score > bestScore) { bestScore = score; best = eid; }
            }
            _nextEdge = best;
            _nextFrom = node;
            if (best >= 0)
            {
                var ne = _g.Edges[best];
                V2 outDir = (_g.Nodes[ne.Other(node)].Pos - n.Pos).Normalized;
                float cross = V2.Cross(inDir, outDir);
                _blink = Mathf.Abs(cross) < 0.5f ? 0 : (cross > 0f ? -1 : 1);
            }
            else _blink = 0;
        }

        private void BeginTurn()
        {
            if (_nextEdge < 0) ChooseNext();
            if (_nextEdge < 0)
            {
                // çıkmaz: geri dön
                Place(_edge, _g.Edges[_edge].Other(_from), _lane, 0f);
                return;
            }
            var ne = _g.Edges[_nextEdge];
            int lane = Mathf.Min(_lane, ne.Lanes - 1);
            if (_blink == 1) lane = ne.Lanes - 1;          // sağa dönüş: dış şerit
            else if (_blink == -1) lane = 0;               // sola dönüş: iç şerit
            V2 s, en;
            _g.LaneSegment(ne, _nextFrom, lane, out s, out en);
            _b0 = _segB;
            _b2 = new Vector3(s.x, 0f, s.y);
            Vector3 d0 = (_segB - _segA).normalized;
            Vector3 d1 = (new Vector3(en.x, 0f, en.y) - _b2).normalized;
            // kontrol noktası: iki doğrunun kesişimi; paralel ise orta nokta
            float den = d0.x * d1.z - d0.z * d1.x;
            if (Mathf.Abs(den) < 0.2f) _b1 = (_b0 + _b2) * 0.5f;
            else
            {
                Vector3 w = _b2 - _b0;
                float a = (w.x * d1.z - w.z * d1.x) / den;
                _b1 = _b0 + d0 * a;
            }
            _curveLen = 0f;
            Vector3 prev = _b0;
            for (int i = 1; i <= 8; i++)
            {
                Vector3 p = Bezier(i / 8f);
                _curveLen += Vector3.Distance(prev, p);
                prev = p;
            }
            _turning = true;
            EnterTime = Time.time;
            _lane = lane;
            _reservedNodeId = _g.Edges[_edge].Other(_from);
        }

        private void EndTurn()
        {
            ReleaseNode();
            _edge = _nextEdge;
            _from = _nextFrom;
            _nextEdge = -1;
            _turning = false;
            _blink = 0;
            var e = _g.Edges[_edge];
            V2 s, en;
            _g.LaneSegment(e, _from, _lane, out s, out en);
            _segA = new Vector3(s.x, 0f, s.y);
            _segB = new Vector3(en.x, 0f, en.y);
            _segLen = Vector3.Distance(_segA, _segB);
            _limit = e.SpeedLimit * _drive;
        }

        private void ReleaseNode()
        {
            if (_reservedNode && Manager != null) Manager.Release(_reservedNodeId, this);
            _reservedNode = false;
        }

        public void MarkReserved(int nodeId)
        {
            _reservedNode = true;
            _reservedNodeId = nodeId;
        }

        public bool InIntersection => _turning;
        /// <summary>Kavşağa giriş anı (geçiş önceliği için).</summary>
        public float EnterTime { get; private set; }
        public bool Visible => BodyRenderer != null && BodyRenderer.isVisible;
        public int CurrentNodeAhead => _g.Edges[_edge].Other(_from);
        public float StuckTime => _stuckTimer;

        private Vector3 Bezier(float u)
        {
            float a = 1f - u;
            return a * a * _b0 + 2f * a * u * _b1 + u * u * _b2;
        }

        private Vector3 BezierTangent(float u)
        {
            return 2f * (1f - u) * (_b1 - _b0) + 2f * u * (_b2 - _b1);
        }

        private void Lights(float night, bool braking)
        {
            if (BodyRenderer == null) return;
            _blinkT += Time.deltaTime;
            bool on = Mathf.Repeat(_blinkT, 0.8f) < 0.42f;
            float head = night > 0.4f ? 1f : 0f;
            float tail = Mathf.Max(braking ? 1f : 0f, head * 0.35f);
            float l = _blink == -1 && on ? 1f : 0f, r = _blink == 1 && on ? 1f : 0f;
            if (_waitTimer > 0f) { l = r = on ? 1f : 0f; }
            BodyRenderer.GetPropertyBlock(_mpb);
            _mpb.SetVector(MaterialLibrary.LightStateId, new Vector4(head, tail, l, r));
            BodyRenderer.SetPropertyBlock(_mpb);
        }

        /// <summary>Oyuncu çarptı: dörtlüleri yak, bir süre bekle.</summary>
        public void Bumped()
        {
            _waitTimer = 3.5f;
            Speed = 0f;
            if (Manager != null) Manager.Honk(transform.position);
        }

        private void OnCollisionEnter(Collision c)
        {
            if (c.rigidbody != null && !c.rigidbody.isKinematic) Bumped();
        }
    }
}
