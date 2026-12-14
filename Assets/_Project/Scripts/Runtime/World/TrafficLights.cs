using System.Collections.Generic;
using Taksi.Core;
using UnityEngine;

namespace Taksi.World
{
    /// <summary>
    /// Işıklı kavşaklar: iki faz (doğu-batı / kuzey-güney), her kavşak farklı ofsetle.
    /// Her direk kendi renderer'ına sahip; renk MaterialPropertyBlock ile değişir.
    /// </summary>
    public sealed class TrafficLights : MonoBehaviour
    {
        public const float Green = 11f;
        public const float Yellow = 2.5f;
        public const float AllRed = 1f;
        public const float Cycle = 2f * (Green + Yellow + AllRed);

        private RoadGraph _graph;
        private readonly Dictionary<int, float> _offset = new Dictionary<int, float>();
        private readonly List<Head> _heads = new List<Head>();
        private MaterialPropertyBlock _mpb;
        private float _time;

        private struct Head
        {
            public int Node;
            public bool AlongX;      // bu ışık doğu-batı yönündeki trafiğe bakar
            public Renderer Renderer;
            public int LastState;
        }

        public void Init(RoadGraph g)
        {
            _graph = g;
            _mpb = new MaterialPropertyBlock();
            var model = ModelLibrary.Get("p_isik");
            foreach (var n in g.Nodes)
            {
                if (!n.HasLight) continue;
                _offset[n.Id] = ((n.I * 5 + n.J * 3) % 8) * (Cycle / 8f);
                if (model == null) continue;
                // dört yaklaşım: +x'e giden (batıdan gelen), -x, +z, -z
                SpawnHead(n, model, new Vector3(1, 0, 0), true);
                SpawnHead(n, model, new Vector3(-1, 0, 0), true);
                SpawnHead(n, model, new Vector3(0, 0, 1), false);
                SpawnHead(n, model, new Vector3(0, 0, -1), false);
            }
        }

        private void SpawnHead(RoadNode n, ModelData model, Vector3 travel, bool alongX)
        {
            // yaklaşan aracın sağ önünde, kavşak köşesinde; lens yaklaşana baksın
            var right = new Vector3(travel.z, 0f, -travel.x);
            float halfAlong = alongX ? n.HalfX : n.HalfZ;     // kavşağın yolculuk yönündeki yarı uzunluğu
            float halfAcross = alongX ? n.HalfZ : n.HalfX;
            Vector3 pos = new Vector3(n.Pos.x, CityLayout.CurbHeight, n.Pos.y) - travel * (halfAlong + 0.8f) + right * (halfAcross + 0.9f);
            var go = new GameObject("Işık");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(-travel, Vector3.up);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = model.Materials();
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 2f, 0f);
            col.size = new Vector3(0.3f, 4f, 0.3f);
            _heads.Add(new Head { Node = n.Id, AlongX = alongX, Renderer = r, LastState = -1 });
        }

        /// <summary>0 yeşil, 1 sarı, 2 kırmızı.</summary>
        public int State(int nodeId, bool alongX)
        {
            float off;
            if (!_offset.TryGetValue(nodeId, out off)) return 0;
            float t = Mathf.Repeat(_time + off, Cycle);
            float phase = Green + Yellow + AllRed;
            bool xPhase = t < phase;
            float local = xPhase ? t : t - phase;
            bool mine = xPhase == alongX;
            if (!mine) return 2;
            if (local < Green) return 0;
            if (local < Green + Yellow) return 1;
            return 2;
        }

        public bool HasLight(int nodeId) => _offset.ContainsKey(nodeId);

        private void Update()
        {
            _time += Time.deltaTime;
            for (int i = 0; i < _heads.Count; i++)
            {
                var h = _heads[i];
                int s = State(h.Node, h.AlongX);
                if (s == h.LastState || h.Renderer == null) continue;
                h.LastState = s;
                _heads[i] = h;
                h.Renderer.GetPropertyBlock(_mpb);
                _mpb.SetVector(MaterialLibrary.LightStateId, new Vector4(s == 2 ? 1f : 0f, s == 1 ? 1f : 0f, s == 0 ? 1f : 0f, 0f));
                h.Renderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
