using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Step 4: Lighting Settings asset (Langkah 2 + 4) and baking of one LightmapScenario per weather mode,
    /// so switching the weather at runtime also switches the baked indirect light, probes and reflections.</summary>
    public static class SkywardLighting
    {
        public const string ScenarioFolder = SkywardUtil.Lighting + "/Scenarios";
        private static readonly string[] Hdr = { "qwantani_sunset_puresky_2k", "kloofendal_overcast_puresky_2k", "kloofendal_28d_misty_puresky_2k" };
        // baked lamp intensity per weather (rain: lamps turned up, wind: slightly cooler)
        private static readonly float[] LampIntensity = { 3.5f, 4.6f, 3.2f };
        private static readonly float[] AmbientIntensity = { 0.8f, 0.7f, 0.8f };

        public static Texture[] SkyTextures() => Hdr.Select(h => (Texture)AssetDatabase.LoadAssetAtPath<Texture2D>($"{SkywardUtil.Hdri}/{h}.hdr")).ToArray();

        public static LightmapScenario[] ScenarioAssets()
        {
            SkywardUtil.EnsureFolder(ScenarioFolder);
            var arr = new LightmapScenario[3];
            for (int i = 0; i < 3; i++)
            {
                string p = $"{ScenarioFolder}/LS_{SkywardUtil.WeatherNames[i]}.asset";
                arr[i] = AssetDatabase.LoadAssetAtPath<LightmapScenario>(p);
                if (arr[i] == null)
                {
                    arr[i] = ScriptableObject.CreateInstance<LightmapScenario>();
                    arr[i].mode = (WeatherMode)i;
                    AssetDatabase.CreateAsset(arr[i], p);
                }
            }
            return arr;
        }

        public static LightingSettings LightingSettingsAsset()
        {
            string path = SkywardUtil.Lighting + "/LS_Observatory_LightingSettings.lighting";
            SkywardUtil.EnsureFolder(SkywardUtil.Lighting);
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (ls == null) { ls = new LightingSettings { name = "LS_Observatory_LightingSettings" }; AssetDatabase.CreateAsset(ls, path); }
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.mixedBakeMode = MixedLightingMode.IndirectOnly;          // Baked Indirect
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU; // Intel UHD 620 has no supported GPU baking path
            ls.lightmapResolution = 16f;
            ls.lightmapMaxSize = 1024;
            ls.lightmapPadding = 2;
            ls.lightmapCompression = LightmapCompression.NormalQuality;
            ls.directionalityMode = LightmapsMode.NonDirectional;
            ls.ao = true; ls.aoMaxDistance = 1.0f; ls.aoExponentIndirect = 1f; ls.aoExponentDirect = 0f;
            ls.directSampleCount = 32; ls.indirectSampleCount = 256; ls.environmentSampleCount = 256;
            ls.maxBounces = 2;
            ls.filteringMode = LightingSettings.FilterMode.Advanced;
            ls.denoiserTypeDirect = LightingSettings.DenoiserType.OpenImage;
            ls.denoiserTypeIndirect = LightingSettings.DenoiserType.OpenImage;
            ls.denoiserTypeAO = LightingSettings.DenoiserType.OpenImage;
            ls.filterTypeDirect = LightingSettings.FilterType.Gaussian; ls.filterTypeIndirect = LightingSettings.FilterType.Gaussian; ls.filterTypeAO = LightingSettings.FilterType.Gaussian;
            ls.prioritizeView = false;
            ls.autoGenerate = false;
            EditorUtility.SetDirty(ls);
            return ls;
        }

        /// <summary>Fog, ambient, sky material and light values for a weather mode (edit-time; runtime does the same through WeatherController).</summary>
        public static void ApplyEnvironment(int mode, Light sun, IEnumerable<Light> hangingLamps)
        {
            var wc = Object.FindAnyObjectByType<WeatherController>();
            WeatherPreset p = wc ? wc.GetPreset((WeatherMode)mode) : default;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = wc ? p.fogColor : SkywardScene.Hex("8FA8C8");
            RenderSettings.fogDensity = wc ? p.fogDensity : 0.008f;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = AmbientIntensity[mode];
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>($"{SkywardUtil.Mats}/M_Sky_{SkywardUtil.WeatherNames[mode]}.mat");
            if (sun)
            {
                sun.color = wc ? p.lightColor : SkywardScene.Hex("FFB469");
                sun.intensity = wc ? p.lightIntensity : 2.2f;
                RenderSettings.sun = sun;
            }
            if (hangingLamps != null) foreach (var l in hangingLamps) l.intensity = LampIntensity[mode];
            Shader.SetGlobalFloat("_RainAmount", wc ? p.rainAmount : 0.08f);
            Shader.SetGlobalFloat("_WindStrength", wc ? p.windStrength : 0.08f);
        }

        private static Light Sun() => Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        private static List<Light> Hanging() => Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(l => l.name.StartsWith("Light_HangingLamp")).ToList();

        [MenuItem("Skyward/4 Bake Lighting Scenarios")]
        public static void BakeAll()
        {
            var scene = EditorSceneManager.OpenScene(SkywardUtil.ScenePath, OpenSceneMode.Single);
            Lightmapping.lightingSettings = LightingSettingsAsset();
            var scenarios = ScenarioAssets();
            var sun = Sun(); var lamps = Hanging();
            var probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.InstanceID);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            // rain + wind first (copied to their own folder), clear last so the scene's own LightingData = clear
            foreach (int m in new[] { 1, 2, 0 })
            {
                ApplyEnvironment(m, sun, lamps);
                Lightmapping.Clear();
                Debug.Log($"[Skyward] baking scenario {SkywardUtil.WeatherNames[m]} ...");
                if (!Lightmapping.Bake()) { Debug.LogError("[Skyward] bake failed for " + SkywardUtil.WeatherNames[m]); return; }
                Capture(scenarios[m], m != 0, probes);
                Debug.Log($"[Skyward] baked {SkywardUtil.WeatherNames[m]}: {LightmapSettings.lightmaps.Length} lightmaps, {(LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0)} probes, t={sw.Elapsed.TotalSeconds:0}s");
            }
            // runtime state: clear weather values, blend sky material
            ApplyEnvironment(0, sun, lamps);
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>($"{SkywardUtil.Mats}/M_SkyboxBlend.mat");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/bake_time.txt", $"total bake seconds: {sw.Elapsed.TotalSeconds:0}\n");
        }

        private static void Capture(LightmapScenario s, bool copy, ReflectionProbe[] probes)
        {
            string dir = $"{ScenarioFolder}/{SkywardUtil.WeatherNames[(int)s.mode]}";
            if (copy) { if (AssetDatabase.IsValidFolder(dir)) AssetDatabase.DeleteAsset(dir); SkywardUtil.EnsureFolder(dir); }
            Texture2D Keep(Texture2D t)
            {
                if (t == null || !copy) return t;
                string src = AssetDatabase.GetAssetPath(t);
                string dst = dir + "/" + Path.GetFileName(src);
                AssetDatabase.CopyAsset(src, dst);
                return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
            }
            Texture KeepTex(Texture t)
            {
                if (t == null || !copy) return t;
                string src = AssetDatabase.GetAssetPath(t);
                if (string.IsNullOrEmpty(src)) return t;
                string dst = dir + "/" + Path.GetFileName(src);
                AssetDatabase.CopyAsset(src, dst);
                return AssetDatabase.LoadAssetAtPath<Texture>(dst);
            }
            var lm = LightmapSettings.lightmaps;
            s.lightmapColor = lm.Select(d => Keep(d.lightmapColor)).ToArray();
            s.lightmapDir = lm.Select(d => Keep(d.lightmapDir)).ToArray();
            s.shadowMask = lm.Select(d => Keep(d.shadowMask)).ToArray();
            var lp = LightmapSettings.lightProbes;
            if (lp != null)
            {
                var b = lp.bakedProbes; var f = new float[b.Length * 27];
                for (int i = 0; i < b.Length; i++) System.Array.Copy(LightmapScenario.Pack(b[i]), 0, f, i * 27, 27);
                s.probeSH = f;
            }
            s.ambientSH = LightmapScenario.Pack(RenderSettings.ambientProbe);
            s.reflectionProbeTextures = probes.Select(p => KeepTex(p.bakedTexture)).ToArray();
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
        }
    }
}
