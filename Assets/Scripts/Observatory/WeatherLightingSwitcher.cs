using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkywardObservatory
{
    /// <summary>[Tambahan] Makes each weather mode a complete lighting condition:
    /// - swaps the baked lightmaps / light probes / ambient / reflection probe texture (LightmapScenario) at runtime,
    /// - cross-fades the sky (SkyboxBlend shader, 3 HDRIs) and per-weather post-processing Volumes,
    /// - hides the lightmap swap inside a short exposure dip (plus lightning flashes when switching to rain).
    /// The realtime part (directional light colour, fog, shader globals, particles) is driven by WeatherController.</summary>
    public class WeatherLightingSwitcher : MonoBehaviour
    {
        [SerializeField] private WeatherController weather;
        [SerializeField] private LightmapScenario[] scenarios = new LightmapScenario[3];   // index = (int)WeatherMode
        [SerializeField] private ReflectionProbe[] reflectionProbes = new ReflectionProbe[0];

        [Header("Sky")]
        [SerializeField] private Material skyboxBlend;
        [SerializeField] private Texture[] skyTextures = new Texture[3];
        [SerializeField] private float[] skyExposure = { 0.7f, 0.55f, 0.65f };
        [SerializeField] private Color[] skyTint = { Color.white, new Color(0.8f, 0.86f, 0.95f), new Color(0.88f, 0.97f, 1f) };
        [SerializeField] private float[] skyRotation = { 40f, 0f, 120f };

        [Header("Post-processing")]
        [SerializeField] private Volume[] weatherVolumes = new Volume[3];
        [SerializeField] private Volume transitionVolume;          // ColorAdjustments.postExposure animated
        [SerializeField] private float transitionTime = 2.5f;

        private static readonly int TexA = Shader.PropertyToID("_TexA"), TexB = Shader.PropertyToID("_TexB"),
            Blend = Shader.PropertyToID("_Blend"), ExpA = Shader.PropertyToID("_ExposureA"), ExpB = Shader.PropertyToID("_ExposureB"),
            TintA = Shader.PropertyToID("_TintA"), TintB = Shader.PropertyToID("_TintB"),
            RotA = Shader.PropertyToID("_RotationA"), RotB = Shader.PropertyToID("_RotationB");

        private Coroutine _co;
        private UnityEngine.Rendering.Universal.ColorAdjustments _transAdj;
        public int AppliedScenario { get; private set; } = -1;

        private void Awake()
        {
            if (skyboxBlend != null)
            {
                skyboxBlend = new Material(skyboxBlend);   // runtime copy, the asset stays untouched
                RenderSettings.skybox = skyboxBlend;
            }
            if (transitionVolume != null && transitionVolume.profile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments ca))
            {
                transitionVolume.profile = Instantiate(transitionVolume.profile);
                transitionVolume.profile.TryGet(out _transAdj);
                transitionVolume.weight = 0f;
            }
        }

        private void OnEnable() { if (weather) weather.ModeChanged += OnModeChanged; }
        private void OnDisable() { if (weather) weather.ModeChanged -= OnModeChanged; }

        private void Start() => ApplyImmediate(weather ? weather.CurrentMode : WeatherMode.GoldenClear);

        public void ApplyImmediate(WeatherMode mode)
        {
            if (_co != null) StopCoroutine(_co);
            int m = (int)mode;
            SetSky(m, m, 1f);
            for (int i = 0; i < weatherVolumes.Length; i++) if (weatherVolumes[i]) weatherVolumes[i].weight = i == m ? 1f : 0f;
            ApplyScenario(m);
            if (transitionVolume) transitionVolume.weight = 0f;
        }

        private void OnModeChanged(WeatherMode from, WeatherMode to)
        {
            if (_co != null) StopCoroutine(_co);
            _co = StartCoroutine(Transition((int)from, (int)to));
        }

        private IEnumerator Transition(int from, int to)
        {
            var startW = new float[weatherVolumes.Length];
            for (int i = 0; i < startW.Length; i++) startW[i] = weatherVolumes[i] ? weatherVolumes[i].weight : 0f;
            bool swapped = false;
            for (float t = 0f; t < transitionTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / transitionTime);
                SetSky(from, to, k);
                for (int i = 0; i < weatherVolumes.Length; i++)
                    if (weatherVolumes[i]) weatherVolumes[i].weight = Mathf.Lerp(startW[i], i == to ? 1f : 0f, k);

                // exposure dip centred at 35% of the transition; the baked lighting is swapped at its lowest point
                float dip = Mathf.Exp(-Mathf.Pow((t / transitionTime - 0.35f) / 0.12f, 2f));
                float exposure = -1.6f * dip;
                if (to == (int)WeatherMode.MysticRain)   // two lightning flashes after the swap
                {
                    float u = t / transitionTime;
                    exposure += 2.2f * Mathf.Exp(-Mathf.Pow((u - 0.47f) / 0.015f, 2f)) + 1.4f * Mathf.Exp(-Mathf.Pow((u - 0.55f) / 0.02f, 2f));
                }
                SetTransitionExposure(exposure);
                if (!swapped && t / transitionTime >= 0.35f) { ApplyScenario(to); swapped = true; }
                yield return null;
            }
            if (!swapped) ApplyScenario(to);
            SetSky(to, to, 1f);
            for (int i = 0; i < weatherVolumes.Length; i++) if (weatherVolumes[i]) weatherVolumes[i].weight = i == to ? 1f : 0f;
            SetTransitionExposure(0f);
            _co = null;
        }

        private void SetTransitionExposure(float ev)
        {
            if (transitionVolume == null || _transAdj == null) return;
            transitionVolume.weight = Mathf.Abs(ev) > 0.001f ? 1f : 0f;
            _transAdj.postExposure.value = ev;
        }

        private void SetSky(int a, int b, float blend)
        {
            if (skyboxBlend == null) return;
            skyboxBlend.SetTexture(TexA, skyTextures[a]); skyboxBlend.SetTexture(TexB, skyTextures[b]);
            skyboxBlend.SetFloat(ExpA, skyExposure[a]); skyboxBlend.SetFloat(ExpB, skyExposure[b]);
            skyboxBlend.SetColor(TintA, skyTint[a]); skyboxBlend.SetColor(TintB, skyTint[b]);
            skyboxBlend.SetFloat(RotA, skyRotation[a]); skyboxBlend.SetFloat(RotB, skyRotation[b]);
            skyboxBlend.SetFloat(Blend, blend);
        }

        /// <summary>Swap baked data. Renderer lightmap indices / scale-offsets are identical in every scenario
        /// because all scenarios are baked from the same geometry and lightmap parameters.</summary>
        public void ApplyScenario(int m)
        {
            if (m < 0 || m >= scenarios.Length || scenarios[m] == null) return;
            var s = scenarios[m];
            if (s.lightmapColor.Length > 0) LightmapSettings.lightmaps = s.ToLightmapData();
            var lp = LightmapSettings.lightProbes;
            if (lp != null && s.probeSH.Length == lp.count * 27) lp.bakedProbes = s.GetProbes();
            if (s.ambientSH != null && s.ambientSH.Length == 27) RenderSettings.ambientProbe = LightmapScenario.Unpack(s.ambientSH);
            for (int i = 0; i < reflectionProbes.Length && i < s.reflectionProbeTextures.Length; i++)
                if (reflectionProbes[i] && s.reflectionProbeTextures[i]) reflectionProbes[i].bakedTexture = s.reflectionProbeTextures[i];
            AppliedScenario = m;
        }

        public void Setup(WeatherController w, LightmapScenario[] sc, ReflectionProbe[] rp, Material sky, Texture[] skies, Volume[] vols, Volume trans)
        { weather = w; scenarios = sc; reflectionProbes = rp; skyboxBlend = sky; skyTextures = skies; weatherVolumes = vols; transitionVolume = trans; }
    }
}
