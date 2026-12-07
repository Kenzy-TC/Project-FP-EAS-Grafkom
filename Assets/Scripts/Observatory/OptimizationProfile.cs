using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SkywardObservatory
{
    /// <summary>[Tambahan] Marks a scene as the BEFORE (unoptimized) or AFTER (optimized) variant for the
    /// Langkah 4 comparison. Scene-level differences (static flags, LOD groups, shadow casters, occlusion data,
    /// particle limits) are produced by the editor tool Skyward > 5 Optimization; the runtime-only switches are here.</summary>
    [DefaultExecutionOrder(-1000)]
    public class OptimizationProfile : MonoBehaviour
    {
        public bool optimized = true;
        public string Label => optimized ? "AFTER (optimized)" : "BEFORE (baseline)";
        private bool _assetBatcher = true;

        private IEnumerator Start()
        {
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rp) _assetBatcher = rp.useSRPBatcher;
            SetBatcher(optimized);
            var cam = Camera.main;
            if (cam) cam.useOcclusionCulling = optimized;
            // URP copies asset.useSRPBatcher into GraphicsSettings when the pipeline is created (first frame): apply again after it
            yield return null;
            SetBatcher(optimized);
        }

        private void OnDestroy()
        {
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rp) rp.useSRPBatcher = _assetBatcher;   // do not leave the asset modified after play mode
        }

        public static void SetBatcher(bool on)
        {
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rp) rp.useSRPBatcher = on;
            GraphicsSettings.useScriptableRenderPipelineBatching = on;
        }

        public static bool BatcherOn => GraphicsSettings.useScriptableRenderPipelineBatching;
    }
}
