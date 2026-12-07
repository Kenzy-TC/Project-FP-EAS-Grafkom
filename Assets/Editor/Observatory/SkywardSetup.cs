using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Step 1: project-wide settings (Langkah 2 bagian URP + Langkah 4 SRP Batcher / quality).</summary>
    public static class SkywardSetup
    {
        [MenuItem("Skyward/1 Project Setup")]
        public static void Run()
        {
            // ---- Player
            PlayerSettings.companyName = "Kelompok Grafkom";
            PlayerSettings.productName = "Skyward Botanical Observatory";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            // ---- Layer 6 "Interactable"
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            tm.FindProperty("layers").GetArrayElementAtIndex(SkywardUtil.InteractableLayer).stringValue = "Interactable";
            tm.ApplyModifiedPropertiesWithoutUndo();

            // ---- Quality: use the PC level (PC_RPAsset) on every platform
            int pc = System.Array.IndexOf(QualitySettings.names, "PC");
            if (pc < 0) pc = QualitySettings.names.Length - 1;
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var map = qs.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < map.arraySize; i++) map.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = pc;
            qs.FindProperty("m_CurrentQuality").intValue = pc;
            qs.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(pc, true);
            QualitySettings.vSyncCount = 1;
            QualitySettings.lodBias = 1f;
            QualitySettings.enableLODCrossFade = true;

            // ---- URP asset (Langkah 2: HDR, MSAA 4x, shadow 50 m, 4 cascades, soft shadows High, SRP Batcher)
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SkywardUtil.Settings + "/PC_RPAsset.asset");
            rp.supportsHDR = true;
            rp.msaaSampleCount = 4;
            rp.shadowDistance = 50f;
            rp.shadowCascadeCount = 4;
            rp.useSRPBatcher = true;
            rp.supportsCameraDepthTexture = true;
            rp.supportsCameraOpaqueTexture = false;     // nothing samples scene colour -> save a full-screen copy
            var so = new SerializedObject(rp);
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            so.FindProperty("m_SoftShadowQuality").intValue = 3;            // High
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            so.FindProperty("m_EnableLODCrossFade").boolValue = true;
            so.FindProperty("m_MixedLightingSupported").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);
            GraphicsSettings.defaultRenderPipeline = rp;

            // ---- SSAO renderer feature (the "AO" of the post stack; URP implements it as a renderer feature)
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(SkywardUtil.Settings + "/PC_Renderer.asset"))
            {
                if (o == null || o.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                var f = new SerializedObject(o);
                var s = f.FindProperty("m_Settings");
                s.FindPropertyRelative("Intensity").floatValue = 0.8f;
                s.FindPropertyRelative("DirectLightingStrength").floatValue = 0.2f;
                s.FindPropertyRelative("Radius").floatValue = 0.35f;
                s.FindPropertyRelative("Downsample").boolValue = true;
                s.FindPropertyRelative("Falloff").floatValue = 60f;
                f.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(o);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Skyward] project setup done (quality level " + QualitySettings.names[pc] + ")");
        }
    }
}
