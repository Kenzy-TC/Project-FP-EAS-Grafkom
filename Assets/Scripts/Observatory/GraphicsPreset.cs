using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SkywardObservatory
{
    /// <summary>[Tambahan] Render-level optimization (Langkah 4): two presets, switchable with F5.
    /// Ultra = the values of the guide (MSAA 4x, SSAO, 4 shadow cascades, render scale 1).
    /// Performance = for integrated GPUs (FXAA instead of MSAA, render scale 0.8, no SSAO, 2 cascades,
    /// no DOF / HQ bloom, LOD bias 0.6). Intel iGPUs start in Performance.
    /// Pipeline-asset changes are restored when the component is destroyed (so play mode does not edit the asset).</summary>
    [DefaultExecutionOrder(-900)]
    public class GraphicsPreset : MonoBehaviour
    {
        public enum Preset { Ultra = 0, Performance = 1 }
        public static Preset Current { get; private set; } = Preset.Ultra;
        public static GraphicsPreset Instance { get; private set; }

        [SerializeField] private ScriptableRendererFeature ssao;
        [SerializeField] private Volume globalVolume;
        [SerializeField] private Camera cam;

        private UniversalRenderPipelineAsset _rp;
        private int _msaa, _cascades; private float _scale, _lodBias; private bool _ssaoOn;
        private DepthOfField _dof; private Bloom _bloom;

        private void Awake()
        {
            Instance = this;
            _rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_rp)
            {
                _msaa = _rp.msaaSampleCount; _cascades = _rp.shadowCascadeCount; _scale = _rp.renderScale;
            }
            _lodBias = QualitySettings.lodBias;
            _ssaoOn = ssao && ssao.isActive;
            if (globalVolume) { globalVolume.profile.TryGet(out _dof); globalVolume.profile.TryGet(out _bloom); }

            string gpu = SystemInfo.graphicsDeviceName ?? "";
            bool igpu = gpu.Contains("Intel") || gpu.Contains("UHD") || gpu.Contains("Iris");
            var args = System.Environment.GetCommandLineArgs();
            bool forceUltra = System.Array.IndexOf(args, "-ultra") >= 0, forcePerf = System.Array.IndexOf(args, "-performance") >= 0;
            Apply(forceUltra ? Preset.Ultra : forcePerf || igpu ? Preset.Performance : Preset.Ultra);
        }

        private void OnDestroy()
        {
            if (_rp) { _rp.msaaSampleCount = _msaa; _rp.shadowCascadeCount = _cascades; _rp.renderScale = _scale; }
            QualitySettings.lodBias = _lodBias;
            if (ssao) ssao.SetActive(_ssaoOn);
            if (Instance == this) Instance = null;
        }

        public void Toggle() => Apply(Current == Preset.Ultra ? Preset.Performance : Preset.Ultra);

        public void Apply(Preset p)
        {
            Current = p;
            bool ultra = p == Preset.Ultra;
            if (_rp)
            {
                _rp.msaaSampleCount = ultra ? 4 : 1;
                _rp.renderScale = ultra ? 1f : 0.8f;
                _rp.shadowCascadeCount = ultra ? 4 : 2;
            }
            if (ssao) ssao.SetActive(ultra);
            QualitySettings.lodBias = ultra ? 1f : 0.6f;
            if (cam)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.antialiasing = ultra ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;
            }
            if (_dof) _dof.active = ultra;
            if (_bloom) _bloom.highQualityFiltering.value = ultra;
        }

        public void Setup(ScriptableRendererFeature s, Volume v, Camera c) { ssao = s; globalVolume = v; cam = c; }
    }

}
