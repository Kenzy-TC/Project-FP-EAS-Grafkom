using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Diagnostics: dumps hierarchy, bounds, submesh material names of every model and shader import status.</summary>
    public static class SkywardInspect
    {
        [MenuItem("Skyward/Diagnostics/Inspect Imports")]
        public static void Inspect()
        {
            var sb = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                sb.AppendLine("== " + path);
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    var mf = t.GetComponent<MeshFilter>(); var mr = t.GetComponent<Renderer>();
                    string mats = mr ? string.Join("|", mr.sharedMaterials.Select(m => m ? m.name : "null")) : "";
                    string b = mf && mf.sharedMesh ? $" bounds c={mf.sharedMesh.bounds.center:F2} s={mf.sharedMesh.bounds.size:F2} uv2={mf.sharedMesh.uv2.Length > 0} col={mf.sharedMesh.colors.Length > 0}" : "";
                    sb.AppendLine($"  {Path(t)} lp={t.localPosition:F2} lr={t.localEulerAngles:F0} ls={t.localScale:F2}{b} mats={mats}");
                }
                var lod = go.GetComponent<LODGroup>(); if (lod) sb.AppendLine("  LODGroup lods=" + lod.lodCount);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Shaders" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
                var msgs = ShaderUtil.GetShaderMessages(sh);
                sb.AppendLine($"SHADER {path} name={(sh ? sh.name : "NULL")} supported={(sh && sh.isSupported)} props={(sh ? sh.GetPropertyCount() : 0)} errors={msgs.Count(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)}");
                if (sh) for (int i = 0; i < sh.GetPropertyCount(); i++) sb.AppendLine($"   prop {sh.GetPropertyName(i)} {sh.GetPropertyType(i)}");
                foreach (var m in msgs) sb.AppendLine($"   {m.severity}: {m.message} ({m.file}:{m.line})");
            }
            File.WriteAllText("Logs/inspect.txt", sb.ToString());
            Debug.Log("[Skyward] inspect written");
        }

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
