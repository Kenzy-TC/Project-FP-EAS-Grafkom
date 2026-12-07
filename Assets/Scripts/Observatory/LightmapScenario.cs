using UnityEngine;
using UnityEngine.Rendering;

namespace SkywardObservatory
{
    /// <summary>[Tambahan] One baked lighting result (lightmaps + light-probe SH + ambient SH + reflection cubemaps)
    /// for one weather mode. Filled by the editor baker (Skyward > 5 Bake Lighting Scenarios) and swapped at runtime
    /// by <see cref="WeatherLightingSwitcher"/> so each weather condition has correct baked indirect light.</summary>
    [CreateAssetMenu(menuName = "Skyward/Lightmap Scenario")]
    public class LightmapScenario : ScriptableObject
    {
        public WeatherMode mode;
        public Texture2D[] lightmapColor = new Texture2D[0];
        public Texture2D[] lightmapDir = new Texture2D[0];
        public Texture2D[] shadowMask = new Texture2D[0];
        [Tooltip("27 floats (RGB x 9 coefficients) per light probe, in LightmapSettings.lightProbes order")]
        public float[] probeSH = new float[0];
        public float[] ambientSH = new float[27];
        public Texture[] reflectionProbeTextures = new Texture[0];

        public LightmapData[] ToLightmapData()
        {
            var data = new LightmapData[lightmapColor.Length];
            for (int i = 0; i < data.Length; i++)
                data[i] = new LightmapData
                {
                    lightmapColor = lightmapColor[i],
                    lightmapDir = i < lightmapDir.Length ? lightmapDir[i] : null,
                    shadowMask = i < shadowMask.Length ? shadowMask[i] : null
                };
            return data;
        }

        public static float[] Pack(SphericalHarmonicsL2 sh)
        {
            var f = new float[27];
            for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) f[c * 9 + k] = sh[c, k];
            return f;
        }

        public static SphericalHarmonicsL2 Unpack(float[] f, int offset = 0)
        {
            var sh = new SphericalHarmonicsL2();
            for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) sh[c, k] = f[offset + c * 9 + k];
            return sh;
        }

        public SphericalHarmonicsL2[] GetProbes()
        {
            int n = probeSH.Length / 27;
            var arr = new SphericalHarmonicsL2[n];
            for (int i = 0; i < n; i++) arr[i] = Unpack(probeSH, i * 27);
            return arr;
        }
    }
}
