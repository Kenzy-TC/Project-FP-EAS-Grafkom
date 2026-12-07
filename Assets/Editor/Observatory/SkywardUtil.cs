using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Shared paths and helpers for the Skyward editor pipeline.</summary>
    public static class SkywardUtil
    {
        public const string OwnModels = "Assets/Art/Models/Own";
        public const string External = "Assets/Art/External";
        public const string OwnTex = "Assets/Art/Textures/Own";
        public const string Hdri = "Assets/Art/HDRI";
        public const string Mats = "Assets/Art/Materials";
        public const string Shaders = "Assets/Shaders";
        public const string Settings = "Assets/Settings";
        public const string Volumes = "Assets/Settings/Volumes";
        public const string Scenes = "Assets/Scenes";
        public const string ScenePath = "Assets/Scenes/Observatory.unity";
        public const string BeforeScenePath = "Assets/Scenes/Observatory_Before.unity";
        public const string Lighting = "Assets/Lighting";
        public const int InteractableLayer = 6;

        public static readonly string[] WeatherNames = { "Clear", "Rain", "Wind" };

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) Debug.LogWarning("[Skyward] missing asset " + path);
            return a;
        }

        public static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        /// <summary>Find first texture in folder whose file name contains all keys (case-insensitive).</summary>
        public static Texture2D FindTex(string folder, params string[] keys)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                if (keys.All(k => n.Contains(k.ToLowerInvariant()))) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }

        /// <summary>Set a (possibly private) serialized field by name.</summary>
        public static void Set(Object o, string field, object value)
        {
            var so = new SerializedObject(o);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[Skyward] field '{field}' not found on {o.GetType().Name}"); return; }
            switch (value)
            {
                case null: p.objectReferenceValue = null; break;
                case Object uo: p.objectReferenceValue = uo; break;
                case LayerMask lm: p.intValue = lm.value; break;
                case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueIndex = i; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Vector3 v: p.vector3Value = v; break;
                case Color c: p.colorValue = c; break;
                default: Debug.LogError($"[Skyward] unsupported value type for {field}"); break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFlagsRecursive(GameObject go, StaticEditorFlags flags)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        public static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = FindDeep(c, name);
                if (r) return r;
            }
            return null;
        }

        public static Transform FindDeepStartsWith(Transform root, string prefix)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith(prefix)) return t;
            return null;
        }

        public static void SaveAsset(Object o, string path)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var existing = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(o, path);
        }
    }
}
