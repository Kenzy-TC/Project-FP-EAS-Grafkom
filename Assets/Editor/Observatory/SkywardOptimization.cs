using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Step 5 (Langkah 4): occlusion culling bake for the optimized scene and creation of the BEFORE
    /// (baseline) variant used for the before/after comparison at identical camera positions.</summary>
    public static class SkywardOptimization
    {
        [MenuItem("Skyward/5 Bake Occlusion + Make BEFORE Scene")]
        public static void Run()
        {
            BakeOcclusion();
            MakeBefore();
            Report();
        }

        public static void BakeOcclusion()
        {
            var scene = EditorSceneManager.OpenScene(SkywardUtil.ScenePath, OpenSceneMode.Single);
            StaticOcclusionCulling.smallestOccluder = 2f;
            StaticOcclusionCulling.smallestHole = 0.25f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            StaticOcclusionCulling.Compute();
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Skyward] occlusion baked, size " + StaticOcclusionCulling.umbraDataSize);
        }

        /// <summary>BEFORE = the same scene and lightmaps, without the Langkah 4 optimizations:
        /// no batching/occluder/occludee static flags, every renderer casts shadows, LOD0 only (no LOD Group),
        /// original particle limits, SRP Batcher and camera occlusion culling disabled (OptimizationProfile).</summary>
        public static void MakeBefore()
        {
            var after = EditorSceneManager.OpenScene(SkywardUtil.ScenePath, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(after, SkywardUtil.BeforeScenePath, true);
            var scene = EditorSceneManager.OpenScene(SkywardUtil.BeforeScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject))
            {
                var f = GameObjectUtility.GetStaticEditorFlags(go);
                f &= ~(StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                GameObjectUtility.SetStaticEditorFlags(go, f);
            }
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                r.shadowCastingMode = ShadowCastingMode.On;
            foreach (var g in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var lods = g.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r) r.gameObject.SetActive(false);
                Object.DestroyImmediate(g);
            }
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var main = ps.main;
                switch (ps.name)
                {
                    case "VFX_GlowingSpores": main.maxParticles = 200; break;
                    case "VFX_WeatherRain": main.maxParticles = 1500; break;
                    case "VFX_GroundMist": main.maxParticles = 60; break;
                    case "VFX_OrreryEnergy": main.maxParticles = 300; break;
                }
            }
            var prof = Object.FindAnyObjectByType<OptimizationProfile>();
            if (prof) { prof.optimized = false; EditorUtility.SetDirty(prof); }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Skyward] BEFORE scene written");
        }

        /// <summary>Static numbers for the README: scene triangles at LOD0 vs LOD-weighted, texture memory compressed vs RGBA32.</summary>
        [MenuItem("Skyward/Diagnostics/Optimization Report")]
        public static void Report()
        {
            var sb = new StringBuilder("# Optimization report (editor)\n\n");
            long raw = 0, comp = 0; int n = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (ti == null || tex == null) continue;
                ti.GetSourceTextureWidthAndHeight(out int w, out int h);
                raw += (long)(w * (long)h * 4 * 1.333);
                comp += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
                n++;
            }
            sb.AppendLine($"Textures: {n}, source as RGBA32+mips = {raw / 1048576f:0.0} MB, imported (BC7/BC5/BC6H, capped 1024/2048) = {comp / 1048576f:0.0} MB\n");
            foreach (var path in new[] { SkywardUtil.BeforeScenePath, SkywardUtil.ScenePath })
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var mrs = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
                long tris = 0; int casters = 0, batchStatic = 0;
                foreach (var r in mrs)
                {
                    var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                    bool lodHigher = r.name.Contains("_LOD1") || r.name.Contains("_LOD2");
                    if (!lodHigher) tris += mf.sharedMesh.triangles.Length / 3;
                    if (r.shadowCastingMode != ShadowCastingMode.Off) casters++;
                    if (GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic)) batchStatic++;
                }
                sb.AppendLine($"## {Path.GetFileNameWithoutExtension(path)}\n- mesh renderers: {mrs.Length}\n- triangles (LOD0 of everything): {tris}\n- shadow-casting renderers: {casters}\n- batching-static renderers: {batchStatic}\n- LOD groups: {Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Length}\n");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/optimization_report.md", sb.ToString());
            Debug.Log(sb.ToString());
        }
    }
}
