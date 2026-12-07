using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Step 6: preview renders (for checking the scene without opening the editor), player build, batch entry points.</summary>
    public static class SkywardBuild
    {
        public static string BuildDir => Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "Skyward_Build"));

        [MenuItem("Skyward/6 Build Player (Windows)")]
        public static void BuildPlayer() => Build(false);

        [MenuItem("Skyward/Diagnostics/Build Development Player (profiler counters)")]
        public static void BuildDev() => Build(true);

        private static void Build(bool dev)
        {
            string dir = dev ? BuildDir + "_Dev" : BuildDir;
            Directory.CreateDirectory(dir);
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { SkywardUtil.ScenePath, SkywardUtil.BeforeScenePath },
                locationPathName = Path.Combine(dir, "SkywardObservatory.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = dev ? BuildOptions.Development : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            string msg = $"[Skyward] build {s.result}: {s.outputPath} size {s.totalSize / 1048576f:0.0} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:0}s";
            Debug.Log(msg);
            File.WriteAllText("Logs/build_result.txt", msg + "\n");
            if (s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Renders every BenchView / cinematic marker of a scene to PNG (clear + rain) into Logs/previews.</summary>
        [MenuItem("Skyward/Diagnostics/Render Previews")]
        public static void RenderPreviews()
        {
            string outDir = "Logs/previews";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene(SkywardUtil.ScenePath, OpenSceneMode.Single);
            var sw = Object.FindAnyObjectByType<WeatherLightingSwitcher>();
            var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(l => l.type == LightType.Directional);
            var markers = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t => t.name.StartsWith("BenchView_") || t.name.EndsWith("_From")).OrderBy(t => t.name).ToList();
            var go = new GameObject("PreviewCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.15f; cam.farClipPlane = 450f; cam.allowHDR = true; cam.allowMSAA = true;
            var data = cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = true;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var sky = AssetDatabase.LoadAssetAtPath<Material>($"{SkywardUtil.Mats}/M_SkyboxBlend.mat");
            var skyTex = SkywardLighting.SkyTextures();
            var scenarios = SkywardLighting.ScenarioAssets();
            foreach (int m in new[] { 0, 1 })
            {
                SkywardLighting.ApplyEnvironment(m, sun, null);
                var skyCopy = new Material(sky);
                skyCopy.SetTexture("_TexA", skyTex[m]); skyCopy.SetTexture("_TexB", skyTex[m]); skyCopy.SetFloat("_Blend", 0f);
                skyCopy.SetFloat("_RotationA", new[] { 40f, 0f, 120f }[m]); skyCopy.SetFloat("_ExposureA", new[] { 0.7f, 0.55f, 0.65f }[m]);
                RenderSettings.skybox = skyCopy;
                if (scenarios[m] != null && scenarios[m].lightmapColor.Length > 0) LightmapSettings.lightmaps = scenarios[m].ToLightmapData();
                foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
                    if (v.name.StartsWith("Volume_Weather_")) v.weight = v.name.EndsWith(SkywardUtil.WeatherNames[m]) ? 1f : 0f;
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                {
                    bool rainy = ps.name == "VFX_WeatherRain" || ps.name == "VFX_GroundMist";
                    if (rainy && m != 1) { ps.Clear(); continue; }
                    if (ps.main.loop) ps.Simulate(4f, false, true);
                }
                foreach (var t in markers)
                {
                    cam.transform.SetPositionAndRotation(t.position, t.rotation);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes($"{outDir}/{SkywardUtil.WeatherNames[m]}_{t.name}.png", tex.EncodeToPNG());
                }
            }
            Object.DestroyImmediate(go);
            Debug.Log("[Skyward] previews written to " + outDir);
        }

        public static UnityEngine.Rendering.Universal.ScriptableRendererFeature SsaoFeature() =>
            AssetDatabase.LoadAllAssetsAtPath(SkywardUtil.Settings + "/PC_Renderer.asset")
                .OfType<UnityEngine.Rendering.Universal.ScriptableRendererFeature>()
                .FirstOrDefault(f => f.GetType().Name == "ScreenSpaceAmbientOcclusion");

        /// <summary>Adds GraphicsPreset to both scenes and turns off shadow casting of the floating islands in AFTER
        /// (no re-bake needed: realtime shadows only).</summary>
        [MenuItem("Skyward/Diagnostics/Patch Scenes (graphics preset)")]
        public static void PatchScenes()
        {
            foreach (var path in new[] { SkywardUtil.ScenePath, SkywardUtil.BeforeScenePath })
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var gm = Object.FindAnyObjectByType<GameManager>();
                var gp = gm.GetComponent<GraphicsPreset>() ?? gm.gameObject.AddComponent<GraphicsPreset>();
                var global = Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None).First(v => v.name == "Global Volume");
                gp.Setup(SsaoFeature(), global, Camera.main);
                EditorUtility.SetDirty(gp);
                if (path == SkywardUtil.ScenePath)
                    foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.name.Contains("FloatingIsland")))
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log("[Skyward] scenes patched");
        }

        public static void BatchPatchAndBuild() { PatchScenes(); BuildPlayer(); }

        // ------------------------------------------------------------------ batch entry points
        public static void BatchSetupAndMaterials()
        {
            SkywardSetup.Run();
            // re-run the import rules (SkywardImport) on everything that was imported before the postprocessor existed
            AssetDatabase.ImportAsset("Assets/Art", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            SkywardMaterials.Run();
        }
        public static void BatchScene() { SkywardScene.Build(); }
        public static void BatchBake() { SkywardLighting.BakeAll(); }
        public static void BatchOptimize() { SkywardOptimization.Run(); }
        public static void BatchPreviews() { RenderPreviews(); }
        public static void BatchSceneAndPreviews() { SkywardScene.Build(); RenderPreviews(); }
        public static void BatchMaterialsSceneAndPreviews() { SkywardMaterials.Run(); SkywardScene.Build(); RenderPreviews(); }
        public static void BatchFull()
        {
            SkywardMaterials.Run();
            SkywardScene.Build();
            SkywardLighting.BakeAll();
            SkywardOptimization.Run();
            RenderPreviews();
        }
    }
}
