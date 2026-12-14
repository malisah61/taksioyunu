using UnityEngine;

namespace Taksi.Vehicles
{
    /// <summary>Motor, lastik, korna ve tek seferlik sesler (hepsi ProcAudio ile sentezlenir).</summary>
    public sealed class CarAudio : MonoBehaviour
    {
        private CarController _car;
        private AudioSource _engine, _skid, _horn, _fx;
        public bool HornHeld;
        public static float MasterVolume = 0.8f;

        public void Init(CarController car)
        {
            _car = car;
            _engine = Make(car.Def != null && car.Def.Electric ? ProcAudio.Electric : ProcAudio.Engine, true, 0.6f);
            _skid = Make(ProcAudio.Skid, true, 0f);
            _horn = Make(ProcAudio.Horn, true, 0f);
            _fx = Make(null, false, 1f);
            _engine.Play();
            _skid.Play();
        }

        private AudioSource Make(AudioClip clip, bool loop, float vol)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.volume = vol;
            s.spatialBlend = 0f;
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            return s;
        }

        public void PlayOneShot(AudioClip c, float vol = 1f)
        {
            if (_fx != null && c != null) _fx.PlayOneShot(c, vol * MasterVolume);
        }

        private void Update()
        {
            if (_car == null) return;
            bool electric = _car.Def != null && _car.Def.Electric;
            float rpm01 = Mathf.Clamp01((_car.Rpm - 800f) / 6000f);
            if (electric)
            {
                _engine.pitch = 0.5f + Mathf.Clamp01(_car.SpeedKmh / 150f) * 1.4f;
                _engine.volume = (0.05f + 0.25f * Mathf.Abs(_car.Throttle)) * MasterVolume;
            }
            else
            {
                _engine.pitch = 0.75f + rpm01 * 1.9f;
                float load = Mathf.Max(_car.Throttle, _car.Gear < 0 ? _car.Brake : 0f);
                _engine.volume = (_car.EngineOn ? 0.22f + 0.4f * load + 0.15f * rpm01 : 0f) * MasterVolume;
            }
            float slip = Mathf.Clamp01((_car.Slip - 0.35f) * 1.4f) * (_car.SpeedKmh > 8f ? 1f : 0f);
            _skid.volume = Mathf.Lerp(_skid.volume, slip * 0.45f * MasterVolume, 0.2f);
            if (HornHeld && !_horn.isPlaying) _horn.Play();
            _horn.volume = HornHeld ? 0.5f * MasterVolume : 0f;
            if (!HornHeld && _horn.isPlaying) _horn.Stop();
        }
    }
}
