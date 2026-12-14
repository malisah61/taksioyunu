using System.Collections.Generic;
using Taksi.Core;
using Taksi.World;
using UnityEngine;

namespace Taksi.People
{
    /// <summary>
    /// Kaldırımlarda yürüyen yayalar (blok çevresinde döngü). Çarpışmaları yoktur; araç yaklaşınca
    /// binaya doğru kaçarlar (şiddet yok).
    /// </summary>
    public sealed class PedestrianManager : MonoBehaviour
    {
        private sealed class Walker
        {
            public Person P;
            public Block B;
            public float S;          // çevre üzerindeki mesafe
            public float Dir;        // +1 / -1
            public float Speed;
            public float Dodge;      // içeri kaçış miktarı
            public float Inset;
        }

        private readonly List<Walker> _walkers = new List<Walker>();
        private CityLayout _layout;
        private Transform _player;
        private Rigidbody _playerRb;
        private int _target = 16;
        private int _seed = 1000;
        private bool _shadows = true;

        public void Init(CityLayout layout, Transform player, int quality)
        {
            _layout = layout;
            _player = player;
            _playerRb = player != null ? player.GetComponent<Rigidbody>() : null;
            _target = quality == 0 ? 6 : (quality == 1 ? 12 : 18);
            _shadows = quality > 0;
        }

        public void SetPlayer(Transform t)
        {
            _player = t;
            _playerRb = t != null ? t.GetComponent<Rigidbody>() : null;
        }

        public void Clear()
        {
            foreach (var w in _walkers) if (w.P != null) Destroy(w.P.gameObject);
            _walkers.Clear();
        }

        private static float Perimeter(Block b, float inset) => 2f * ((b.X1 - b.X0 - 2f * inset) + (b.Z1 - b.Z0 - 2f * inset));

        private static Vector3 PointOn(Block b, float s, float inset, out Vector3 dir, out Vector3 inward)
        {
            float x0 = b.X0 + inset, x1 = b.X1 - inset, z0 = b.Z0 + inset, z1 = b.Z1 - inset;
            float w = x1 - x0, d = z1 - z0;
            float per = 2f * (w + d);
            s = Mathf.Repeat(s, per);
            const float y = CityLayout.CurbHeight;
            if (s < w) { dir = Vector3.right; inward = Vector3.forward; return new Vector3(x0 + s, y, z0); }
            s -= w;
            if (s < d) { dir = Vector3.forward; inward = Vector3.left; return new Vector3(x1, y, z0 + s); }
            s -= d;
            if (s < w) { dir = Vector3.left; inward = Vector3.back; return new Vector3(x1 - s, y, z1); }
            s -= w;
            dir = Vector3.back;
            inward = Vector3.right;
            return new Vector3(x0, y, z1 - s);
        }

        private void Update()
        {
            if (_layout == null || _player == null) return;
            float dt = Time.deltaTime;
            Vector3 pp = _player.position;
            float pv = _playerRb != null ? _playerRb.linearVelocity.magnitude : 0f;
            for (int i = _walkers.Count - 1; i >= 0; i--)
            {
                var w = _walkers[i];
                if (w.P == null) { _walkers.RemoveAt(i); continue; }
                if ((w.P.transform.position - pp).sqrMagnitude > 130f * 130f)
                {
                    Destroy(w.P.gameObject);
                    _walkers.RemoveAt(i);
                    continue;
                }
                Vector3 dir, inward;
                Vector3 pos = PointOn(w.B, w.S, w.Inset, out dir, out inward);
                // araç yaklaşıyorsa kaç
                float dCar = (pos - pp).sqrMagnitude;
                bool danger = dCar < 36f && pv > 2.5f;
                w.Dodge = Mathf.MoveTowards(w.Dodge, danger ? 2.2f : 0f, (danger ? 6f : 0.8f) * dt);
                float speed = w.Speed * (danger ? 0f : 1f);
                w.S += speed * w.Dir * dt;
                w.P.Pose = danger ? PersonPose.Run : PersonPose.Walk;
                w.P.WalkSpeed = danger ? 3.2f : w.Speed;
                Vector3 target = pos + inward * w.Dodge;
                w.P.transform.position = target;
                Vector3 face = danger ? inward : dir * w.Dir;
                w.P.transform.rotation = Quaternion.Slerp(w.P.transform.rotation, Quaternion.LookRotation(face, Vector3.up), 8f * dt);
            }
            if (_walkers.Count < _target) SpawnNear(pp);
        }

        private void SpawnNear(Vector3 pp)
        {
            // oyuncuya 25-110 m uzaklıkta bir blok
            for (int tries = 0; tries < 8; tries++)
            {
                var b = _layout.Blocks[Random.Range(0, _layout.Blocks.Count)];
                float d = Vector2.Distance(new Vector2(b.CenterX, b.CenterZ), new Vector2(pp.x, pp.z));
                if (d > 120f) continue;
                float inset = Random.Range(1.1f, 2.2f);
                float s = Random.Range(0f, Perimeter(b, inset));
                Vector3 dir, inward;
                Vector3 pos = PointOn(b, s, inset, out dir, out inward);
                if ((pos - pp).sqrMagnitude < 25f * 25f) continue;
                var p = PersonFactory.Build(_seed++, transform);
                p.transform.position = pos;
                p.SetShadows(_shadows);
                _walkers.Add(new Walker { P = p, B = b, S = s, Dir = Random.value < 0.5f ? 1f : -1f, Speed = Random.Range(1.0f, 1.6f), Inset = inset });
                return;
            }
        }
    }
}
