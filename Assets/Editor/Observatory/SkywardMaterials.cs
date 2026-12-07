using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Step 2: PBR materials (URP Lit + 3 Shader Graph materials + particle + sky materials) and
    /// remapping of every imported FBX material slot to them (shared materials -> SRP Batcher friendly).</summary>
    public static class SkywardMaterials
    {
        private const string Lit = "Universal Render Pipeline/Lit";
        private static string P(string name) => SkywardUtil.Mats + "/" + name + ".mat";
        private static string Ext(string id) => SkywardUtil.External + "/" + id;

        [MenuItem("Skyward/2 Build Materials")]
        public static void Run()
        {
            SkywardUtil.EnsureFolder(SkywardUtil.Mats);
            string own = SkywardUtil.OwnTex;

            // ---------- own textures (dibuat sendiri: numpy, lihat tools/process_textures.py)
            var brass = MakeLit("M_Brass_Aged", own + "/BrassAged/T_BrassAged", Color.white, 1f);
            brass.SetTextureScale("_BaseMap", new Vector2(2.5f, 2.5f));   // smaller verdigris patches on thin ribs
            Save(brass);
            MakeLit("M_Floor_Tiles", own + "/FloorTiles/T_FloorTiles", Color.white, 1f);
            // ---------- external CC0 textures (ambientCG) on own meshes
            MakeLit("M_Brass_Polished", Ext("Metal048A") + "/T_Metal048A", new Color(0.82f, 0.66f, 0.42f), 1.1f, metallic: 1f);
            MakeLit("M_Pot_Stone", Ext("Travertine009") + "/T_Travertine009", new Color(0.92f, 0.9f, 0.86f), 1f);
            MakeLit("M_Soil", Ext("Ground068") + "/T_Ground068", new Color(0.75f, 0.7f, 0.65f), 0.8f);
            MakeLit("M_Console_Marble", Ext("Marble016") + "/T_Marble016", Color.white, 1f);
            MakeLit("M_Wood_Deck", Ext("Planks023A") + "/T_Planks023A", new Color(0.95f, 0.88f, 0.8f), 1f);
            // ---------- emissive
            MakeEmissive("M_Orrery_Core", new Color(0.49f, 0.98f, 1f), new Color(0.49f, 0.98f, 1f) * 6f, 0.9f);
            MakeEmissive("M_Lamp_Glow", new Color(1f, 0.85f, 0.65f), new Color(1f, 0.82f, 0.62f) * 5f, 0.5f);
            MakeEmissive("M_Indicator", new Color(0.25f, 0.25f, 0.25f), Color.black, 0.8f);
            MakeEmissive("M_Ext_LanternGlass", new Color(1f, 0.86f, 0.62f), new Color(1f, 0.74f, 0.42f) * 3f, 0.95f);   // glowing lantern pane
            var g = Get(P("M_Ext_Glass"), Shader.Find(Lit));                                                         // clear glass for the microscope
            g.SetColor("_BaseColor", new Color(0.85f, 0.95f, 1f, 0.25f)); g.SetFloat("_Smoothness", 0.95f);
            g.SetFloat("_Surface", 1f); g.SetFloat("_Blend", 0f);
            g.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); g.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            g.SetFloat("_SrcBlendAlpha", 1f); g.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); g.SetFloat("_ZWrite", 0f);
            g.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); g.SetOverrideTag("RenderType", "Transparent"); g.renderQueue = (int)RenderQueue.Transparent;
            Save(g);

            // ---------- Shader Graph materials (Langkah 2)
            var glass = SG("M_ObservatoryGlass", "SG_ObservatoryGlass");
            if (glass)
            {
                glass.SetTexture("_FrostNormalMap", SkywardUtil.Tex(own + "/Frost/T_Frost_Normal.png"));
                glass.SetColor("_BaseTint", new Color(0.75f, 0.9f, 0.95f, 0.08f));
                glass.SetColor("_EdgeColor", new Color(0.55f, 0.72f, 0.78f, 0.32f));
                Save(glass);
            }
            var fol = SG("M_BioPlant_Foliage", "SG_FoliageWindGlow");
            if (fol)
            {
                fol.SetTexture("_BaseMap", SkywardUtil.Tex(own + "/BioPlant/T_BioPlant_Atlas.png"));
                fol.SetColor("_BaseColor", new Color(0.62f, 0.92f, 0.66f));
                fol.SetFloat("_GlowIntensity", 0.35f);     // glow only on the Fresnel rim, not the whole leaf
                fol.SetFloat("_GlowFresnelPower", 4f);
                Save(fol);
            }
            var rock = SG("M_Island_Rock", "SG_TriplanarMossRock");
            if (rock)
            {
                rock.SetTexture("_RockMap", SkywardUtil.FindTex(Ext("Rock051"), "basecolor"));
                rock.SetTexture("_RockNormal", SkywardUtil.FindTex(Ext("Rock051"), "normal"));
                rock.SetTexture("_MossMap", SkywardUtil.FindTex(Ext("Moss002"), "basecolor"));
                Save(rock);
            }

            // ---------- particles (Langkah 3)
            string pt = own + "/Particles/";
            Particle("M_Particle_SoftGlow", pt + "T_Particle_SoftGlow.png", true, new Color(1.6f, 1.6f, 1.6f, 1f));
            Particle("M_Particle_Energy", pt + "T_Particle_SoftGlow.png", true, new Color(0.22f, 0.97f, 1f, 1f) * 2.5f);
            Particle("M_Particle_Spark", pt + "T_Particle_Spark.png", true, new Color(2f, 2f, 2f, 1f));
            Particle("M_Particle_Rain", pt + "T_Particle_RainStreak.png", false, Color.white);
            Particle("M_Particle_Mist", pt + "T_Particle_Mist.png", false, Color.white);

            // ---------- sky: Panoramic (used while baking each scenario) + runtime blend material
            var hdr = new[] { "qwantani_sunset_puresky_2k", "kloofendal_overcast_puresky_2k", "kloofendal_28d_misty_puresky_2k" };
            float[] exp = { 0.7f, 0.55f, 0.65f }; float[] rot = { 40f, 0f, 120f };
            for (int i = 0; i < 3; i++)
            {
                var m = Get(P("M_Sky_" + SkywardUtil.WeatherNames[i]), Shader.Find("Skybox/Panoramic"));
                m.SetTexture("_MainTex", SkywardUtil.Tex(SkywardUtil.Hdri + "/" + hdr[i] + ".hdr"));
                m.SetFloat("_Exposure", exp[i]); m.SetFloat("_Rotation", rot[i]); m.SetFloat("_Mapping", 1f); m.SetFloat("_ImageType", 0f);
                m.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
                Save(m);
            }
            var blend = Get(P("M_SkyboxBlend"), Shader.Find("Skyward/SkyboxBlend"));
            blend.SetTexture("_TexA", SkywardUtil.Tex(SkywardUtil.Hdri + "/" + hdr[0] + ".hdr"));
            blend.SetTexture("_TexB", SkywardUtil.Tex(SkywardUtil.Hdri + "/" + hdr[0] + ".hdr"));
            blend.SetFloat("_RotationA", rot[0]); blend.SetFloat("_RotationB", rot[0]);
            Save(blend);

            // ---------- external models (Poly Haven, CC0): one material per texture set
            foreach (var dir in Directory.GetDirectories(SkywardUtil.External))
            {
                string id = Path.GetFileName(dir);
                if (!File.Exists(Path.Combine(dir, id + ".fbx"))) continue;
                foreach (var set in Sets(id))
                {
                    string baseP = Ext(id) + "/T_" + id + (set == "" ? "" : "_" + set);
                    bool cutout = set.Contains("leaves");
                    MakeLit("M_" + id + (set == "" ? "" : "_" + set), baseP, Color.white, 1f, cutout: cutout);
                }
            }
            AssetDatabase.SaveAssets();
            RemapModels();
            Debug.Log("[Skyward] materials done");
        }

        /// <summary>Texture-set suffixes for an external model ("" = single set).</summary>
        public static List<string> Sets(string id)
        {
            var sets = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Ext(id) }))
            {
                string n = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g));
                if (!n.EndsWith("_BaseColor")) continue;
                string mid = n.Substring(("T_" + id).Length).Replace("_BaseColor", "").TrimStart('_');
                sets.Add(mid);
            }
            return sets;
        }

        // ------------------------------------------------------------------ remap FBX slots
        [MenuItem("Skyward/Diagnostics/Remap Model Materials")]
        public static void RemapModels()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                bool own = path.StartsWith(SkywardUtil.OwnModels);
                string id = Path.GetFileNameWithoutExtension(path);
                var embedded = new HashSet<string>();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Material m) embedded.Add(m.name);
                foreach (var kv in mi.GetExternalObjectMap()) if (kv.Key.type == typeof(Material)) embedded.Add(kv.Key.name);
                bool changed = false;
                foreach (var name in embedded)
                {
                    Material target = own ? OwnSlot(name) : ExternalSlot(id, name);
                    if (target == null) { Debug.LogWarning($"[Skyward] no material for slot '{name}' in {path}"); continue; }
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), target);
                    changed = true;
                }
                if (changed) mi.SaveAndReimport();
            }
        }

        private static Material OwnSlot(string slot)
        {
            string s = slot.Split('.')[0];
            switch (s)
            {
                case "Dome_Glass": return AssetDatabase.LoadAssetAtPath<Material>(P("M_ObservatoryGlass"));
                case "BioPlant_Foliage": return AssetDatabase.LoadAssetAtPath<Material>(P("M_BioPlant_Foliage"));
                case "Island_Rock": return AssetDatabase.LoadAssetAtPath<Material>(P("M_Island_Rock"));
                default: return AssetDatabase.LoadAssetAtPath<Material>(P("M_" + s));
            }
        }

        private static Material ExternalSlot(string id, string slot)
        {
            if (slot.ToLowerInvariant().Contains("glass"))
                return AssetDatabase.LoadAssetAtPath<Material>(P(id.StartsWith("Lantern") ? "M_Ext_LanternGlass" : "M_Ext_Glass"));
            var sets = Sets(id);
            string pick = sets.FirstOrDefault(s => s != "" && slot.ToLowerInvariant().Contains(s.ToLowerInvariant()))
                          ?? (sets.Contains("") ? "" : sets.FirstOrDefault());
            if (pick == null) return null;
            return AssetDatabase.LoadAssetAtPath<Material>(P("M_" + id + (pick == "" ? "" : "_" + pick)));
        }

        // ------------------------------------------------------------------ material helpers
        private static Material Get(string path, Shader shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            return m;
        }

        private static void Save(Material m) => EditorUtility.SetDirty(m);

        private static Material SG(string name, string graph)
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(SkywardUtil.Shaders + "/" + graph + ".shadergraph");
            if (sh == null) { Debug.LogError("[Skyward] shader graph not imported: " + graph); return null; }
            return Get(P(name), sh);
        }

        /// <summary>URP Lit from a "T_x" texture prefix: _BaseColor/_Normal/_MetallicSmoothness/_AO (png or jpg).</summary>
        public static Material MakeLit(string name, string texPrefix, Color tint, float bump, float metallic = 0f, bool cutout = false)
        {
            var m = Get(P(name), Shader.Find(Lit));
            string folder = Path.GetDirectoryName(texPrefix).Replace('\\', '/');
            string stem = Path.GetFileName(texPrefix);
            Texture2D T(string suffix) => SkywardUtil.FindTex(folder, stem + "_" + suffix);
            var bc = T("BaseColor"); var nm = T("Normal"); var ms = T("MetallicSmoothness"); var ao = T("AO");
            m.SetTexture("_BaseMap", bc); m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", nm); m.SetFloat("_BumpScale", bump); Kw(m, "_NORMALMAP", nm);
            m.SetTexture("_MetallicGlossMap", ms); Kw(m, "_METALLICSPECGLOSSMAP", ms);
            m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", ms ? 1f : 0.4f); m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 1f); Kw(m, "_OCCLUSIONMAP", ao);
            m.SetFloat("_AlphaClip", cutout ? 1f : 0f); m.SetFloat("_Cutoff", 0.45f); Kw(m, "_ALPHATEST_ON", cutout);
            m.SetFloat("_Cull", cutout ? 0f : 2f);
            m.renderQueue = cutout ? (int)RenderQueue.AlphaTest : -1;
            m.SetOverrideTag("RenderType", cutout ? "TransparentCutout" : "Opaque");
            m.enableInstancing = true;
            Save(m);
            if (bc == null) Debug.LogWarning("[Skyward] no BaseColor for " + texPrefix);
            return m;
        }

        private static void MakeEmissive(string name, Color baseC, Color emission, float smooth)
        {
            var m = Get(P(name), Shader.Find(Lit));
            m.SetColor("_BaseColor", baseC); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            m.SetColor("_EmissionColor", emission); m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            Save(m);
        }

        private static void Particle(string name, string tex, bool additive, Color color)
        {
            var m = Get(P(name), Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetTexture("_BaseMap", SkywardUtil.Tex(tex)); m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.SetFloat("_SoftParticlesEnabled", 1f); m.SetFloat("_SoftParticlesNearFadeDistance", 0f); m.SetFloat("_SoftParticlesFarFadeDistance", 0.6f);
            m.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 0.6f, 0, 0));
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_SOFTPARTICLES_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            Save(m);
        }

        private static void Kw(Material m, string kw, Object on) { if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw); }
        private static void Kw(Material m, string kw, bool on) { if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw); }
    }
}
