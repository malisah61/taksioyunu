using UnityEngine;

namespace Taksi.Vehicles
{
    /// <summary>Çarpışmada gövde mesh'ini göçertir. Tamir orijinal haline döndürür.</summary>
    public sealed class MeshDeformer : MonoBehaviour
    {
        private Mesh _mesh;
        private Vector3[] _orig;
        private Vector3[] _cur;
        private float _maxDent = 0.16f;

        public void Init(Mesh instanceMesh)
        {
            _mesh = instanceMesh;
            _mesh.MarkDynamic();
            _orig = _mesh.vertices;
            _cur = (Vector3[])_orig.Clone();
        }

        public void Dent(Vector3 worldPoint, Vector3 worldDir, float deltaV)
        {
            if (_mesh == null) return;
            Vector3 p = transform.InverseTransformPoint(worldPoint);
            Vector3 d = transform.InverseTransformDirection(worldDir).normalized;
            float radius = Mathf.Clamp(0.35f + deltaV * 0.06f, 0.35f, 0.9f);
            float depth = Mathf.Clamp(deltaV * 0.012f, 0.01f, 0.09f);
            float r2 = radius * radius;
            bool changed = false;
            for (int i = 0; i < _cur.Length; i++)
            {
                Vector3 v = _cur[i];
                float dist2 = (v - p).sqrMagnitude;
                if (dist2 > r2) continue;
                float f = 1f - Mathf.Sqrt(dist2) / radius;
                f *= f;
                Vector3 nv = v + d * (depth * f);
                // aşırı göçmeyi sınırla
                if ((nv - _orig[i]).sqrMagnitude > _maxDent * _maxDent) continue;
                _cur[i] = nv;
                changed = true;
            }
            if (changed)
            {
                _mesh.vertices = _cur;
                _mesh.RecalculateBounds();
            }
        }

        public void Repair()
        {
            if (_mesh == null) return;
            _cur = (Vector3[])_orig.Clone();
            _mesh.vertices = _cur;
            _mesh.RecalculateBounds();
        }

        /// <summary>Kayıttaki hasar oranına göre rastgele birkaç göçük (yeniden yüklemede görsel süreklilik).</summary>
        public void ApplySavedDamage(float damage01, int seed)
        {
            if (damage01 < 0.1f) return;
            var rng = new System.Random(seed);
            int n = Mathf.Clamp((int)(damage01 * 8f), 1, 8);
            for (int i = 0; i < n; i++)
            {
                var b = _mesh.bounds;
                var lp = new Vector3((float)(rng.NextDouble() - 0.5) * b.size.x, b.center.y - 0.1f, (float)(rng.NextDouble() - 0.5) * b.size.z);
                Vector3 dir = new Vector3(-Mathf.Sign(lp.x) * 0.3f, -0.2f, -Mathf.Sign(lp.z));
                Dent(transform.TransformPoint(lp + dir.normalized * -0.6f), transform.TransformDirection(dir.normalized), 4f + 6f * damage01);
            }
        }
    }
}
