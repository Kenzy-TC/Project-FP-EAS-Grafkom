using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SkywardObservatory
{
    /// <summary>[Tambahan] Cinematic camera mode (key C): plays a loop of authored dolly shots with eased motion,
    /// FOV change, letterbox and a Bokeh depth-of-field Volume whose focus distance tracks the shot's subject.
    /// Each shot can also switch the weather, so the video can show all three lighting conditions.</summary>
    public class CinematicCamera : MonoBehaviour
    {
        [Serializable]
        public class Shot
        {
            public string name;
            public Transform from, to, focus;
            public float duration = 8f;
            public float fovFrom = 50f, fovTo = 42f;
            public int weather = -1;          // -1 = keep current
        }

        [SerializeField] private Camera cam;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private WeatherController weather;
        [SerializeField] private Volume dofVolume;
        [SerializeField] private float aperture = 2.8f;
        public Shot[] shots = new Shot[0];

        public bool Active { get; private set; }
        public static bool IsPlaying;
        private int _index; private float _t;
        private Transform _camParent; private Vector3 _camLocalPos; private Quaternion _camLocalRot; private float _fov;
        private DepthOfField _dof;

        private void Awake()
        {
            if (dofVolume)
            {
                dofVolume.profile = Instantiate(dofVolume.profile);
                dofVolume.profile.TryGet(out _dof);
                dofVolume.weight = 0f;
            }
        }

        public void Play(int startShot = 0)
        {
            if (Active || shots.Length == 0 || cam == null) return;
            Active = IsPlaying = true;
            _camParent = cam.transform.parent; _camLocalPos = cam.transform.localPosition; _camLocalRot = cam.transform.localRotation; _fov = cam.fieldOfView;
            cam.transform.SetParent(null, true);
            if (player) player.inputLocked = true;
            PlayerInteraction.Locked = true;
            Hud.Instance?.SetLetterbox(true);
            Begin(startShot);
        }

        public void Stop()
        {
            if (!Active) return;
            Active = IsPlaying = false;
            cam.transform.SetParent(_camParent, false);
            cam.transform.localPosition = _camLocalPos; cam.transform.localRotation = _camLocalRot; cam.fieldOfView = _fov;
            if (player) player.inputLocked = false;
            PlayerInteraction.Locked = false;
            if (dofVolume) dofVolume.weight = 0f;
            Hud.Instance?.SetLetterbox(false);
            Hud.Instance?.SetFade(0f);
        }

        private void Begin(int i)
        {
            _index = (i % shots.Length + shots.Length) % shots.Length; _t = 0f;
            var s = shots[_index];
            if (s.weather >= 0 && weather) weather.SetWeatherMode((WeatherMode)s.weather);
        }

        private void LateUpdate()
        {
            if (!Active) return;
            var s = shots[_index];
            _t += Time.deltaTime;
            float u = Mathf.Clamp01(_t / Mathf.Max(0.1f, s.duration));
            float e = u * u * (3f - 2f * u);   // smoothstep ease in/out
            Vector3 pos = Vector3.Lerp(s.from.position, s.to.position, e);
            Vector3 focus = s.focus ? s.focus.position : pos + Vector3.Slerp(s.from.forward, s.to.forward, e);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(focus - pos, Vector3.up));
            cam.fieldOfView = Mathf.Lerp(s.fovFrom, s.fovTo, e);

            if (_dof != null)
            {
                dofVolume.weight = 1f;
                _dof.mode.value = DepthOfFieldMode.Bokeh;
                _dof.focusDistance.value = Vector3.Distance(pos, focus);
                _dof.aperture.value = aperture;
            }
            // fade through black between shots
            float fade = Mathf.Max(1f - Mathf.Clamp01(_t / 0.6f), Mathf.Clamp01((_t - (s.duration - 0.6f)) / 0.6f));
            Hud.Instance?.SetFade(fade);
            if (_t >= s.duration) Begin(_index + 1);
        }

        public void Setup(Camera c, FirstPersonController p, WeatherController w, Volume dof, Shot[] s)
        { cam = c; player = p; weather = w; dofVolume = dof; shots = s; }
    }
}
