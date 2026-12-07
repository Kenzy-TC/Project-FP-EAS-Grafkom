using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkywardObservatory
{
    /// <summary>[Tambahan] Global input and state: pause menu, help, perf overlay, weather shortcuts,
    /// cinematic toggle, SRP-batcher toggle, screenshot, respawn, weather label on the HUD.</summary>
    public class GameManager : MonoBehaviour
    {
        public static int EscConsumedFrame = -1;

        [SerializeField] private FirstPersonController player;
        [SerializeField] private WeatherController weather;
        [SerializeField] private CinematicCamera cinematic;
        [SerializeField] private OptimizationProfile profile;

        public bool Paused { get; private set; }
        private PerfStats _stats;
        private float _fpsSmooth = 60f, _perfTimer;

        private static readonly string[] Names = { "Golden Clear - Cerah Keemasan", "Mystic Rain - Hujan Mistis", "Aether Wind - Angin Aether" };
        private static readonly Color[] Colors = { new Color(1f, 0.8f, 0.5f), new Color(0.6f, 0.78f, 1f), new Color(0.6f, 1f, 0.92f) };

        private void Start()
        {
            FirstPersonController.SetCursorLocked(true);
            if (weather) { weather.ModeChanged += OnWeather; OnWeather(weather.CurrentMode, weather.CurrentMode); }
            Hud.Instance?.Toast("Selamat datang di Skyward Botanical Observatory  -  tekan [H] untuk bantuan", 6f);
        }

        private void OnDestroy() { if (weather) weather.ModeChanged -= OnWeather; _stats?.Dispose(); }

        private void OnWeather(WeatherMode from, WeatherMode to)
        {
            Hud.Instance?.SetWeather("Cuaca: " + Names[(int)to], Colors[(int)to]);
            if (from != to) Hud.Instance?.Toast("Cuaca berganti: " + Names[(int)to]);
        }

        private void Update()
        {
            if (Benchmark.Running) return;
            bool modal = (Hud.Instance && Hud.Instance.InfoOpen) || TelescopeInteractable.Active;

            if (Input.GetKeyDown(KeyCode.Escape) && EscConsumedFrame != Time.frameCount && !modal)
            {
                if (cinematic && cinematic.Active) cinematic.Stop();
                else SetPaused(!Paused);
            }
            if (Paused)
            {
                if (Input.GetKeyDown(KeyCode.Q)) Quit();
                return;
            }

            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked && !modal) FirstPersonController.SetCursorLocked(true);
            if (Input.GetKeyDown(KeyCode.H)) Hud.Instance?.ToggleHelp();
            if (Input.GetKeyDown(KeyCode.F3)) Hud.Instance?.TogglePerf();
            if (Input.GetKeyDown(KeyCode.F4))
            {
                OptimizationProfile.SetBatcher(!OptimizationProfile.BatcherOn);
                Hud.Instance?.Toast("SRP Batcher: " + (OptimizationProfile.BatcherOn ? "ON" : "OFF"));
            }
            if (Input.GetKeyDown(KeyCode.F5) && GraphicsPreset.Instance)
            {
                GraphicsPreset.Instance.Toggle();
                Hud.Instance?.Toast("Preset grafis: " + GraphicsPreset.Current + (GraphicsPreset.Current == GraphicsPreset.Preset.Ultra ? " (MSAA 4x, SSAO, 4 cascade)" : " (FXAA, skala 0.8, tanpa SSAO)"));
            }
            if (Input.GetKeyDown(KeyCode.F12)) Screenshot();
            if (!modal && !(cinematic && cinematic.Active))
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) weather?.SetWeatherMode(WeatherMode.GoldenClear);
                if (Input.GetKeyDown(KeyCode.Alpha2)) weather?.SetWeatherMode(WeatherMode.MysticRain);
                if (Input.GetKeyDown(KeyCode.Alpha3)) weather?.SetWeatherMode(WeatherMode.AetherWind);
                if (Input.GetKeyDown(KeyCode.R)) player?.Respawn();
            }
            if (Input.GetKeyDown(KeyCode.C) && !modal && cinematic)
            {
                if (cinematic.Active) cinematic.Stop(); else cinematic.Play();
            }
            UpdatePerf();
        }

        private void UpdatePerf()
        {
            float dt = Time.unscaledDeltaTime;
            _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / Mathf.Max(dt, 1e-5f), 0.05f);
            if (Hud.Instance == null || !Hud.Instance.PerfVisible) return;
            _stats ??= new PerfStats();
            _perfTimer -= dt; if (_perfTimer > 0f) return; _perfTimer = 0.25f;
            var sb = new System.Text.StringBuilder();
            sb.AppendFormat("<b>{0:0.0} FPS</b>  ({1:0.00} ms)\n", _fpsSmooth, 1000f / _fpsSmooth);
            sb.AppendFormat("{0}x{1}  preset {2}\n", Screen.width, Screen.height, GraphicsPreset.Current);
            sb.AppendFormat("Profil: {0}\nSRP Batcher: {1}\n", profile ? profile.Label : "-", GraphicsSettings.useScriptableRenderPipelineBatching ? "ON" : "OFF");
            for (int i = 0; i < PerfStats.Counters.Length; i++)
            {
                double v = _stats.Value(i);
                sb.AppendFormat("{0}: {1}\n", PerfStats.Counters[i].label, double.IsNaN(v) ? "n/a (release)" : v.ToString(PerfStats.Counters[i].mem ? "0.0" : "0"));
            }
            Hud.Instance.SetPerf(sb.ToString());
        }

        public void SetPaused(bool p)
        {
            Paused = p;
            Time.timeScale = p ? 0f : 1f;
            AudioListener.pause = p;
            FirstPersonController.SetCursorLocked(!p);
            if (player) player.lookLocked = p;
            PlayerInteraction.Locked = p;
            Hud.Instance?.ShowPause(p);
        }

        public static void Screenshot()
        {
            string dir = Path.Combine(Application.isEditor ? Directory.GetCurrentDirectory() : Path.GetDirectoryName(Application.dataPath), "Screenshots");
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, "Skyward_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(f);
            Hud.Instance?.Toast("Screenshot: " + f);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void Setup(FirstPersonController p, WeatherController w, CinematicCamera c, OptimizationProfile o)
        { player = p; weather = w; cinematic = c; profile = o; }
    }
}
