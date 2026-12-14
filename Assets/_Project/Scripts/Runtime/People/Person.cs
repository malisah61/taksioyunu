using UnityEngine;

namespace Taksi.People
{
    /// <summary>İnsan hareketleri (hareket yakalama tabanlı klipler, yumuşak geçişli).</summary>
    public enum PersonPose
    {
        Idle, Walk, Wave, Sit, Run, Talk, SitTalk, SitEnter, SitExit, Drive, Interact, Hit, Fix, Dance, Push, Sprint, CarSit, CarSitTalk
    }

    /// <summary>
    /// Bir insanı oynatır: her kemik için klipten örnek alır, klipler arasında çapraz geçiş (crossfade) yapar.
    /// Yürürken oynatma hızı gerçek yürüme hızına göre ayarlanır (ayak kaymaz). Uzaktaki ve görünmeyen
    /// insanlar daha seyrek güncellenir (düşük-orta Android için).
    /// </summary>
    public sealed class Person : MonoBehaviour
    {
        public PersonPose Pose = PersonPose.Idle;
        /// <summary>Gerçek hareket hızı (m/sn). Yürüme/koşma kliplerinin oynatma hızını belirler.</summary>
        public float WalkSpeed = 1.2f;
        /// <summary>Yaşlılar için hafif kambur duruş (derece).</summary>
        public float Hunch;
        /// <summary>Tek seferlik klip (bin/in, kapı açma...) bitti mi?</summary>
        public bool OneShotDone { get; private set; }
        /// <summary>Şu anki klibin başından beri geçen süre (sn).</summary>
        public float PoseTime { get; private set; }
        public bool Female { get; private set; }
        /// <summary>El hedefleri (ör. direksiyon simidindeki tutma noktaları). Atanırsa kollar her karede uzanır (iki kemikli IK).</summary>
        public Transform HandTargetL, HandTargetR;

        private HumanBody _body;
        private Transform[] _b;
        private SkinnedMeshRenderer _renderer;
        private HumanClip _cur, _prev;
        private float _tCur, _tPrev, _fade = 1f, _fadeDur = 0.25f;
        private PersonPose _applied = (PersonPose)(-1);
        private readonly Quaternion[] _qa = new Quaternion[32];
        private readonly Quaternion[] _qb = new Quaternion[32];
        private int _skip;
        private bool _force = true;
        private int _spine2 = -1;
        private int _uaL = -1, _laL = -1, _hL = -1, _uaR = -1, _laR = -1, _hR = -1;
        private static Camera _cam;

        public void Init(HumanBody body, Transform[] bones, SkinnedMeshRenderer r, bool female)
        {
            _body = body;
            _b = bones;
            _renderer = r;
            Female = female;
            _spine2 = HumanLibrary.BoneIndex("spine_02");
            _uaL = HumanLibrary.BoneIndex("upperarm_l"); _laL = HumanLibrary.BoneIndex("lowerarm_l"); _hL = HumanLibrary.BoneIndex("hand_l");
            _uaR = HumanLibrary.BoneIndex("upperarm_r"); _laR = HumanLibrary.BoneIndex("lowerarm_r"); _hR = HumanLibrary.BoneIndex("hand_r");
            _skip = Random.Range(0, 3);
            Apply(Pose, 0f, true);
            _tCur = Random.value * (_cur != null ? _cur.Length : 1f);
            Sample(0f, true);
        }

        public void SetVisible(bool v)
        {
            if (_renderer != null) _renderer.enabled = v;
        }

        public void SetShadows(bool on)
        {
            if (_renderer != null) _renderer.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Kemiğin dünya konumu (ör. başı sürücü göz noktasına hizalamak için).</summary>
        public Vector3 BoneWorld(string name)
        {
            int i = HumanLibrary.BoneIndex(name);
            return i >= 0 && _b != null ? _b[i].position : transform.position;
        }

        /// <summary>Geçişsiz, hemen bu hareketin ilk karesine geç (ör. sürücüyü koltuğa yerleştirmeden önce).</summary>
        public void PlayNow(PersonPose p)
        {
            Pose = p;
            Apply(p, 0f, true);
            if (_b != null) Sample(0f, true);
        }

        /// <summary>Hareketi hemen değiştir (geçiş süresi ile). restart: aynı hareket olsa da baştan başlat.</summary>
        public void Play(PersonPose p, float fade = 0.25f, bool restart = false)
        {
            Pose = p;
            Apply(p, fade, restart);
        }

        private static string ClipName(PersonPose p)
        {
            switch (p)
            {
                case PersonPose.Walk: return "Walk_Loop";
                case PersonPose.Run: return "Jog_Fwd_Loop";
                case PersonPose.Sprint: return "Sprint_Loop";
                case PersonPose.Wave: return "Hail_Loop";
                case PersonPose.Sit: return "Sitting_Idle_Loop";
                case PersonPose.SitTalk: return "Sitting_Talking_Loop";
                case PersonPose.CarSit: return "CarSit_Idle_Loop";
                case PersonPose.CarSitTalk: return "CarSit_Talking_Loop";
                case PersonPose.SitEnter: return "Sitting_Enter";
                case PersonPose.SitExit: return "Sitting_Exit";
                case PersonPose.Talk: return "Idle_Talking_Loop";
                case PersonPose.Drive: return "Driving_Loop";
                case PersonPose.Interact: return "Interact";
                case PersonPose.Hit: return "Hit_Chest";
                case PersonPose.Fix: return "Fixing_Kneeling";
                case PersonPose.Dance: return "Dance_Loop";
                case PersonPose.Push: return "Push_Loop";
                default: return "Idle_Loop";
            }
        }

        private void Apply(PersonPose p, float fade, bool restart)
        {
            if (_body == null) return;
            if (p == _applied && !restart) return;
            HumanClip next;
            if (!_body.Clips.TryGetValue(ClipName(p), out next) && !_body.Clips.TryGetValue("Idle_Loop", out next)) return;
            if (_cur != null && fade > 0f)
            {
                _prev = _cur;
                _tPrev = _tCur;
                _fade = 0f;
                _fadeDur = fade;
            }
            else
            {
                _prev = null;
                _fade = 1f;
            }
            // yürüyüşler arası geçişte adım fazı korunur (ayak sıçraması olmaz)
            bool keepPhase = _cur != null && next != _cur && _cur.Speed > 0f && next.Speed > 0f;
            float phase = keepPhase ? (_tCur / Mathf.Max(_cur.Length, 0.01f)) % 1f : 0f;
            _cur = next;
            _tCur = keepPhase ? phase * next.Length : 0f;
            _applied = p;
            PoseTime = 0f;
            OneShotDone = false;
            _force = true;
        }

        private void LateUpdate()
        {
            if (_b == null || _body == null) return;
            if (Pose != _applied) Apply(Pose, 0.25f, false);
            float dt = Time.deltaTime;
            float rate = 1f;
            if (_cur != null && _cur.Speed > 0.01f) rate = Mathf.Clamp(WalkSpeed / _cur.Speed, 0.55f, 1.8f);
            _tCur += dt * rate;
            if (_prev != null) _tPrev += dt * rate;
            PoseTime += dt;
            if (_cur != null && !_cur.Loop && _tCur >= _cur.Length) OneShotDone = true;
            if (_fade < 1f)
            {
                _fade += dt / Mathf.Max(_fadeDur, 0.01f);
                if (_fade >= 1f) { _fade = 1f; _prev = null; }
            }
            // görünmüyorsa veya uzaktaysa her karede kemik yazma (CPU tasarrufu); hareket değişince hemen yaz
            bool visible = _renderer == null || _renderer.isVisible;
            int every = 1;
            if (!visible) every = 8;
            else
            {
                if (_cam == null) _cam = Camera.main;
                if (_cam != null)
                {
                    float d2 = (_cam.transform.position - transform.position).sqrMagnitude;
                    every = d2 > 45f * 45f ? 3 : (d2 > 25f * 25f ? 2 : 1);
                }
            }
            if (_fade < 1f || _force) every = 1;
            _skip++;
            if (_skip % every != 0) return;
            _force = false;
            Sample(dt, false);
        }

        private void Sample(float dt, bool force)
        {
            if (_cur == null) return;
            int nb = _b.Length;
            Vector3 hipA = SampleInto(_cur, _tCur, _qa, nb);
            Vector3 hip = hipA;
            if (_prev != null && _fade < 1f)
            {
                Vector3 hipB = SampleInto(_prev, _tPrev, _qb, nb);
                float w = Mathf.SmoothStep(0f, 1f, _fade);
                for (int i = 0; i < nb; i++) _qa[i] = Quaternion.Slerp(_qb[i], _qa[i], w);
                hip = Vector3.Lerp(hipB, hipA, w);
            }
            if (Hunch > 0f && _spine2 >= 0) _qa[_spine2] = _qa[_spine2] * Quaternion.Euler(Hunch, 0f, 0f);
            _b[0].localPosition = hip;
            for (int i = 0; i < nb; i++) _b[i].localRotation = _qa[i];
            if (HandTargetL != null) SolveArm(_uaL, _laL, _hL, HandTargetL.position);
            if (HandTargetR != null) SolveArm(_uaR, _laR, _hR, HandTargetR.position);
        }

        /// <summary>
        /// İki kemikli analitik IK: omuz-dirsek-bilek zinciri, bilek hedefe gelsin. Dirsek, klipteki dirseğin
        /// tarafında kalır (kol doğal büküm düzleminde). El, ön kola göre klipteki duruşunu korur.
        /// </summary>
        private void SolveArm(int ua, int la, int hd, Vector3 target)
        {
            if (ua < 0 || la < 0 || hd < 0) return;
            Transform a = _b[ua], b = _b[la], c = _b[hd];
            Vector3 ap = a.position, bp = b.position, cp = c.position;
            float lab = (bp - ap).magnitude, lbc = (cp - bp).magnitude;
            if (lab < 1e-4f || lbc < 1e-4f) return;
            Vector3 d = target - ap;
            float dist = d.magnitude;
            if (dist < 1e-4f) return;
            Vector3 dn = d / dist;
            // bilek, kavrama noktasının biraz gerisinde (yumruk simidi sarar)
            dist = Mathf.Clamp(dist - 0.045f, 0.05f, (lab + lbc) * 0.999f);
            Vector3 pole = (bp - ap) - dn * Vector3.Dot(bp - ap, dn);
            if (pole.sqrMagnitude < 1e-8f) pole = -transform.up;
            pole.Normalize();
            float ca = Mathf.Clamp((lab * lab + dist * dist - lbc * lbc) / (2f * lab * dist), -1f, 1f);
            Vector3 elbow = ap + lab * (ca * dn + Mathf.Sqrt(1f - ca * ca) * pole);
            Vector3 wrist = ap + dn * dist;
            a.rotation = Quaternion.FromToRotation(bp - ap, elbow - ap) * a.rotation;
            Vector3 c1 = c.position;
            b.rotation = Quaternion.FromToRotation(c1 - elbow, wrist - elbow) * b.rotation;
        }

        private static Vector3 SampleInto(HumanClip c, float t, Quaternion[] outQ, int nb)
        {
            float len = c.Length;
            if (c.Loop) { t %= len; if (t < 0f) t += len; }
            else t = Mathf.Clamp(t, 0f, len);
            float f = t * c.Fps;
            int i0 = Mathf.Min((int)f, c.Frames - 1);
            int i1 = Mathf.Min(i0 + 1, c.Frames - 1);
            float a = f - i0;
            int o0 = i0 * nb, o1 = i1 * nb;
            for (int i = 0; i < nb; i++) outQ[i] = Quaternion.Lerp(c.Rot[o0 + i], c.Rot[o1 + i], a);
            return Vector3.Lerp(c.Hips[i0], c.Hips[i1], a);
        }

        /// <summary>Klibin son karesindeki kalça yüksekliği (oturma yüksekliğini koltuğa uydurmak için).</summary>
        public float ClipHipHeight(PersonPose p, bool last = true)
        {
            HumanClip c;
            if (_body == null || !_body.Clips.TryGetValue(ClipName(p), out c)) return 0.9f;
            return last ? c.Hips[c.Frames - 1].y : c.Hips[0].y;
        }

        /// <summary>Klibin ilk/son karesinde kalçanın köke göre konumu.</summary>
        public Vector3 ClipHip(PersonPose p, bool last)
        {
            HumanClip c;
            if (_body == null || !_body.Clips.TryGetValue(ClipName(p), out c)) return new Vector3(0f, 0.9f, 0f);
            return last ? c.Hips[c.Frames - 1] : c.Hips[0];
        }

        public float ClipLength(PersonPose p)
        {
            HumanClip c;
            if (_body == null || !_body.Clips.TryGetValue(ClipName(p), out c)) return 1f;
            return c.Length;
        }
    }
}
