using UnityEditor;
using UnityEngine;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Import rules (Langkah 1 + Langkah 4): own FBX keep their authored LightmapUV and normals,
    /// external FBX get generated lightmap UVs; textures get type / colour space / max size / compression by name.
    /// 1024 px default, 2048 for hero surfaces, BC7 (CompressedHQ) with mipmaps.</summary>
    public class SkywardImport : AssetPostprocessor
    {
        private static readonly string[] Hero = { "FloorTiles", "BrassAged", "Rock051", "Marble016" };

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Art/")) return;
            var mi = (ModelImporter)assetImporter;
            bool own = assetPath.StartsWith(SkywardUtil.OwnModels);
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = false;
            mi.importNormals = own ? ModelImporterNormals.Import : ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            // own meshes carry their own non-overlapping "LightmapUV" (UV channel 2, margin 0.02)
            mi.generateSecondaryUV = !own;
            if (!own) { mi.secondaryUVMarginMethod = ModelImporterSecondaryUVMarginMethod.Calculate; mi.secondaryUVMinLightmapResolution = 16; }
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            string n = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool hero = System.Array.Exists(Hero, h => assetPath.Contains(h));
            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.maxTextureSize = hero ? 2048 : 1024;
            ti.anisoLevel = 4;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = false;

            if (assetPath.StartsWith(SkywardUtil.Hdri))
            {
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Compressed;   // BC6H
                ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
                ti.anisoLevel = 0;
                return;
            }
            if (n.Contains("_Normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.sRGBTexture = false;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;   // BC5 on desktop
            }
            else if (n.Contains("_MetallicSmoothness") || n.EndsWith("_AO"))
            {
                ti.sRGBTexture = false;
                if (n.EndsWith("_AO")) ti.maxTextureSize = 512;
            }
            else if (assetPath.Contains("/Particles/"))
            {
                ti.alphaIsTransparency = true;
                ti.maxTextureSize = 256;
                ti.wrapMode = TextureWrapMode.Clamp;
            }
            if (n.Contains("BaseColor")) ti.alphaIsTransparency = true;
        }
    }
}
