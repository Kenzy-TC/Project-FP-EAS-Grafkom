using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Volume profiles: global (Langkah 2 values + DOF), one per weather, transition, telescope scope, cinematic DOF.</summary>
    public static class SkywardVolumes
    {
        public static VolumeProfile Global, Transition, Scope, Cinematic;
        public static VolumeProfile[] Weather = new VolumeProfile[3];

        private static VolumeProfile New(string name)
        {
            string path = SkywardUtil.Volumes + "/" + name + ".asset";
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            SkywardUtil.SaveAsset(p, path);
            return p;
        }

        private static T Add<T>(VolumeProfile p) where T : VolumeComponent
        {
            var c = p.Add<T>(false);
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }

        public static void Build()
        {
            SkywardUtil.EnsureFolder(SkywardUtil.Volumes);

            // ---- Global (Langkah 2 bagian 5): ACES, Bloom 1.05/0.45/0.65, ColorAdj 0.1/10/8, Vignette 0.25/0.40
            Global = New("VP_Global");
            var tm = Add<Tonemapping>(Global); tm.mode.Override(TonemappingMode.ACES);
            var bl = Add<Bloom>(Global); bl.threshold.Override(1.05f); bl.intensity.Override(0.45f); bl.scatter.Override(0.65f); bl.highQualityFiltering.Override(true);
            var ca = Add<ColorAdjustments>(Global); ca.postExposure.Override(0.1f); ca.contrast.Override(10f); ca.saturation.Override(8f);
            var vg = Add<Vignette>(Global); vg.intensity.Override(0.25f); vg.smoothness.Override(0.40f);
            // [Tambahan] DOF: soft Gaussian blur of the far sky islands only (does not touch the playable area)
            var dof = Add<DepthOfField>(Global); dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(70f); dof.gaussianEnd.Override(240f); dof.gaussianMaxRadius.Override(0.6f); dof.highQualitySampling.Override(true);
            EditorUtility.SetDirty(Global);

            // ---- per-weather grading (priority 1, weight driven by WeatherLightingSwitcher)
            Weather[0] = New("VP_Weather_Clear");
            var wb0 = Add<WhiteBalance>(Weather[0]); wb0.temperature.Override(8f); wb0.tint.Override(2f);
            var c0 = Add<ColorAdjustments>(Weather[0]); c0.colorFilter.Override(new Color(1f, 0.97f, 0.92f));
            Weather[1] = New("VP_Weather_Rain");
            var wb1 = Add<WhiteBalance>(Weather[1]); wb1.temperature.Override(-14f); wb1.tint.Override(-3f);
            var c1 = Add<ColorAdjustments>(Weather[1]); c1.saturation.Override(-12f); c1.contrast.Override(16f); c1.colorFilter.Override(new Color(0.88f, 0.94f, 1f));
            var b1 = Add<Bloom>(Weather[1]); b1.intensity.Override(0.65f);
            Weather[2] = New("VP_Weather_Wind");
            var wb2 = Add<WhiteBalance>(Weather[2]); wb2.temperature.Override(-5f); wb2.tint.Override(-6f);
            var c2 = Add<ColorAdjustments>(Weather[2]); c2.saturation.Override(14f); c2.colorFilter.Override(new Color(0.93f, 1f, 0.98f));
            var ch2 = Add<ChromaticAberration>(Weather[2]); ch2.intensity.Override(0.08f);
            foreach (var w in Weather) EditorUtility.SetDirty(w);

            // ---- transition exposure dip (lightmap swap)
            Transition = New("VP_Transition");
            var tca = Add<ColorAdjustments>(Transition); tca.postExposure.Override(0f);
            EditorUtility.SetDirty(Transition);

            // ---- telescope view
            Scope = New("VP_TelescopeScope");
            var sv = Add<Vignette>(Scope); sv.intensity.Override(0.62f); sv.smoothness.Override(0.28f); sv.rounded.Override(true); sv.color.Override(Color.black);
            var sl = Add<LensDistortion>(Scope); sl.intensity.Override(-0.22f); sl.scale.Override(1.04f);
            var sc = Add<ChromaticAberration>(Scope); sc.intensity.Override(0.35f);
            var sd = Add<DepthOfField>(Scope); sd.mode.Override(DepthOfFieldMode.Off);
            EditorUtility.SetDirty(Scope);

            // ---- cinematic bokeh DOF (focus distance animated by CinematicCamera)
            Cinematic = New("VP_CinematicDOF");
            var cd = Add<DepthOfField>(Cinematic); cd.mode.Override(DepthOfFieldMode.Bokeh);
            cd.focusDistance.Override(8f); cd.aperture.Override(2.8f); cd.focalLength.Override(55f); cd.bladeCount.Override(6);
            var cv = Add<Vignette>(Cinematic); cv.intensity.Override(0.32f);
            EditorUtility.SetDirty(Cinematic);
            AssetDatabase.SaveAssets();
        }

        public static Volume Create(Transform parent, string name, VolumeProfile p, float priority, float weight, bool global = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = global; v.priority = priority; v.weight = weight; v.sharedProfile = p;
            return v;
        }
    }
}
