using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkywardObservatory
{
    /// <summary>[Tambahan] Automated before/after measurement (Langkah 4): visits the fixed camera positions
    /// "BenchView_*" in clear and rain weather, warms up, samples frame times and render counters, writes a CSV
    /// row per view + a screenshot, then (when started from the command line) quits.
    /// Command line: Skyward.exe -benchmark [-before] [-benchOut DIR] [-benchSeconds N]
    /// In-game: F9.</summary>
    public class Benchmark : MonoBehaviour
    {
        public static bool Running { get; private set; }
        [SerializeField] private FirstPersonController player;
        [SerializeField] private Camera cam;
        [SerializeField] private WeatherController weather;
        [SerializeField] private WeatherLightingSwitcher lighting;
        [SerializeField] private OptimizationProfile profile;
        [SerializeField] private float warmup = 2f, sampleSeconds = 5f;

        private static bool _cli;
        private const string BeforeScene = "Observatory_Before";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            _cli = args.Contains("-benchmark");
            if (_cli && args.Contains("-before") && SceneManager.GetActiveScene().name != BeforeScene)
                SceneManager.LoadScene(BeforeScene);
        }

        private void Start()
        {
            if (_cli && (SceneManager.GetActiveScene().name == BeforeScene) == Environment.GetCommandLineArgs().Contains("-before"))
                StartCoroutine(Run());
        }

        private void Update()
        {
            if (!Running && Input.GetKeyDown(KeyCode.F9)) StartCoroutine(Run());
        }

        private static string Arg(string key, string def)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, key);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
        }

        private IEnumerator Run()
        {
            Running = true;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            float secs = float.Parse(Arg("-benchSeconds", sampleSeconds.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
            string outDir = Arg("-benchOut", Path.Combine(Application.isEditor ? Directory.GetCurrentDirectory() : Path.GetDirectoryName(Application.dataPath), "Benchmark"));
            Directory.CreateDirectory(outDir);
            string tag = profile && !profile.optimized ? "before" : "after";
            string csv = Path.Combine(outDir, "benchmark_" + tag + ".csv");

            var views = FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t.name.StartsWith("BenchView_")).OrderBy(t => t.name).ToList();
            if (player) { player.inputLocked = true; player.enabled = false; }
            PlayerInteraction.Locked = true;
            Hud.Instance?.SetVisible(false);
            var parent = cam.transform.parent; var lp = cam.transform.localPosition; var lr = cam.transform.localRotation;
            cam.transform.SetParent(null, true);

            var lines = new List<string>
            {
                "profile,weather,view,resolution,frames,avg_fps,avg_ms,low1_fps,batches,setpass,drawcalls,triangles,vertices,shadow_casters,total_mem_mb,gfx_mem_mb,srp_batcher"
            };
            using var stats = new PerfStats();
            var sampler = new PerfStats.FrameSampler();
            // BEFORE: Ultra preset only (the guide's render settings). AFTER: Ultra and the Performance preset.
            var presets = tag == "before" ? new[] { GraphicsPreset.Preset.Ultra } : new[] { GraphicsPreset.Preset.Ultra, GraphicsPreset.Preset.Performance };
            foreach (var preset in presets)
            foreach (var mode in new[] { WeatherMode.GoldenClear, WeatherMode.MysticRain })
            {
                GraphicsPreset.Instance?.Apply(preset);
                string ptag = preset == GraphicsPreset.Preset.Ultra ? tag : tag + "_performance";
                weather.SetWeatherMode(mode);
                lighting?.ApplyImmediate(mode);
                yield return new WaitForSeconds(4f);   // let fog / particles / emission reach the preset
                foreach (var v in views)
                {
                    cam.transform.SetPositionAndRotation(v.position, v.rotation);
                    yield return new WaitForSeconds(warmup);
                    sampler.Clear();
                    for (float t = 0f; t < secs; t += Time.unscaledDeltaTime)
                    {
                        yield return null;
                        sampler.Add(Time.unscaledDeltaTime, stats);
                    }
                    string shot = Path.Combine(outDir, $"{ptag}_{mode}_{v.name}.png");
                    ScreenCapture.CaptureScreenshot(shot);
                    yield return null; yield return null;
                    lines.Add(string.Join(",", ptag, mode, v.name, $"{Screen.width}x{Screen.height}", sampler.Frames,
                        sampler.AvgFps.ToString("0.0", CultureInfo.InvariantCulture), sampler.AvgMs.ToString("0.00", CultureInfo.InvariantCulture),
                        sampler.LowFps.ToString("0.0", CultureInfo.InvariantCulture),
                        sampler.Avg(0), sampler.Avg(1), sampler.Avg(2), sampler.Avg(3), sampler.Avg(4), sampler.Avg(5), sampler.Avg(6), sampler.Avg(7),
                        OptimizationProfile.BatcherOn ? "on" : "off"));
                    File.WriteAllLines(csv, lines);
                    Debug.Log("[Benchmark] " + lines[lines.Count - 1]);
                }
            }
            Debug.Log("[Benchmark] written " + csv);
            cam.transform.SetParent(parent, false); cam.transform.localPosition = lp; cam.transform.localRotation = lr;
            if (player) { player.enabled = true; player.inputLocked = false; }
            PlayerInteraction.Locked = false;
            Hud.Instance?.SetVisible(true);
            Hud.Instance?.Toast("Benchmark selesai: " + csv, 6f);
            Running = false;
            if (_cli) { yield return new WaitForSeconds(0.5f); Application.Quit(); }
        }

        public void Setup(FirstPersonController p, Camera c, WeatherController w, WeatherLightingSwitcher l, OptimizationProfile o)
        { player = p; cam = c; weather = w; lighting = l; profile = o; }
    }
}
