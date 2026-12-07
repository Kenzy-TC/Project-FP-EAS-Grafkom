using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Step 3: builds Assets/Scenes/Observatory.unity from the imported models (layout of Langkah 1 bagian 4).
    /// Unity +Z = north. Zones: arrival dock + bridge (south, spawn) -> main hall (dome, Orrery at centre,
    /// console on the north side facing the Orrery) -> observation balcony behind the dome (north).</summary>
    public static class SkywardScene
    {
        public const StaticEditorFlags Full = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                                              StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
                                              StaticEditorFlags.ReflectionProbeStatic;
        public const StaticEditorFlags NoGI = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;

        private static System.Random _rng;
        private static float Rnd(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        private static GameObject OwnModel(string n) => SkywardUtil.Load<GameObject>($"{SkywardUtil.OwnModels}/{n}.fbx");
        private static GameObject ExtModel(string id) => SkywardUtil.Load<GameObject>($"{SkywardUtil.External}/{id}/{id}.fbx");
        private static Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{SkywardUtil.Mats}/{n}.mat");

        private static Transform Root(string name) => new GameObject(name).transform;

        private static GameObject Inst(GameObject model, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation);
            go.transform.localScale = go.transform.localScale * scale;
            if (name != null) go.name = name;
            return go;
        }

        // ------------------------------------------------------------------ static / dynamic helpers
        public static void Static(GameObject go, float lightmapScale = 1f, StaticEditorFlags flags = Full)
        {
            SkywardUtil.SetFlagsRecursive(go, flags);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool lod0 = !System.Text.RegularExpressions.Regex.IsMatch(r.name, "_LOD[1-9]");
                bool gi = (flags & StaticEditorFlags.ContributeGI) != 0 && lod0;
                r.receiveGI = gi ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
                if (gi) r.scaleInLightmap = lightmapScale;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }
        }

        public static void Dynamic(GameObject go, bool castShadows)
        {
            SkywardUtil.SetFlagsRecursive(go, 0);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void Shadows(GameObject go, bool on)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private static void MeshColliders(GameObject go)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.name.Contains("_LOD1") || mf.name.Contains("_LOD2") || mf.sharedMesh == null) continue;
                if (!mf.GetComponent<Collider>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
        }

        private static BoxCollider BoxFromBounds(GameObject host, GameObject measure, float pad = 0f)
        {
            var b = SkywardUtil.WorldBounds(measure);
            var bc = host.AddComponent<BoxCollider>();
            bc.center = host.transform.InverseTransformPoint(b.center);
            var s = host.transform.InverseTransformVector(b.size);
            bc.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)) + Vector3.one * pad;
            return bc;
        }

        /// <summary>LOD Group (Langkah 4): 45% / 20% / 5%, cross-fade; keepLast = never cull (main island).</summary>
        public static void SetupLOD(GameObject go, bool keepLast)
        {
            var g = go.GetComponentInChildren<LODGroup>();
            if (g == null) return;
            var lods = g.GetLODs();
            float[] t = { 0.45f, 0.20f, keepLast ? 0f : 0.05f };
            for (int i = 0; i < lods.Length && i < 3; i++) lods[i].screenRelativeTransitionHeight = i == lods.Length - 1 ? t[2] : t[i];
            if (lods.Length == 2) lods[1].screenRelativeTransitionHeight = keepLast ? 0f : 0.05f;
            for (int i = 0; i < lods.Length; i++) lods[i].fadeTransitionWidth = 0.15f;
            g.SetLODs(lods);
            g.fadeMode = LODFadeMode.CrossFade;
            g.animateCrossFading = true;
            g.RecalculateBounds();
        }

        /// <summary>Drop an object so its renderer bounds rest on whatever collider is below (or on y if nothing is hit).</summary>
        private static void Ground(GameObject go, float fallbackY, float sink = 0f)
        {
            Physics.SyncTransforms();
            var b = SkywardUtil.WorldBounds(go);
            float y = fallbackY;
            var start = new Vector3(b.center.x, b.max.y + 30f, b.center.z);
            // ignore everything above the intended height (dome glass / ribs / lamps) and the object itself
            var hits = Physics.RaycastAll(start, Vector3.down, 80f)
                .Where(h => !h.collider.transform.IsChildOf(go.transform) && !h.collider.isTrigger && h.point.y <= fallbackY + 0.6f)
                .OrderBy(h => h.distance);
            foreach (var h in hits) { y = h.point.y; break; }
            go.transform.position += Vector3.up * (y - b.min.y - sink);
        }

        private static GameObject Prop(string id, Transform parent, Vector3 pos, float yaw, float scale, bool isStatic, bool castShadows, bool collider, bool ground = true)
        {
            var m = ExtModel(id);
            if (m == null) return null;
            var go = Inst(m, parent, pos, yaw, scale, id);
            if (ground) Ground(go, pos.y);
            if (isStatic) Static(go, 0.5f, castShadows ? Full : NoGI | StaticEditorFlags.ReflectionProbeStatic); else Dynamic(go, castShadows);
            if (!castShadows) Shadows(go, false);
            if (collider) BoxFromBounds(go, go);
            return go;
        }

        private static Light PointLight(Transform parent, string name, Vector3 pos, Color c, float intensity, float range, LightmapBakeType mode, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
            l.lightmapBakeType = mode;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowRadius = 0.15f;
            return l;
        }

        private static Vector3 Polar(float r, float deg, float y) => new Vector3(r * Mathf.Cos(deg * Mathf.Deg2Rad), y, r * Mathf.Sin(deg * Mathf.Deg2Rad));

        private static float YawTowards(Vector3 from, Vector3 to) { var d = to - from; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }

        // ================================================================== BUILD
        [MenuItem("Skyward/3 Build Scene")]
        public static void Build()
        {
            _rng = new System.Random(1234);
            SkywardVolumes.Build();
            SkywardUtil.EnsureFolder(SkywardUtil.Scenes);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var env = Root("Environment"); var structure = Root("Structure"); var plants = Root("Plants"); var props = Root("Props");
            var lighting = Root("Lighting"); var vfx = Root("VFX"); var sys = Root("_Systems"); var cine = Root("_Cinematic"); var bench = Root("_BenchViews");

            // ---------------------------------------------------------- islands (sky) + structure
            var island = Inst(OwnModel("SM_FloatingIsland_Base"), env, Vector3.zero);
            Static(island, 0.25f); SetupLOD(island, true); MeshColliders(island); Shadows(island, false);
            var islandS = Inst(OwnModel("SM_FloatingIsland_Small"), env, new Vector3(0f, -0.05f, -22.5f));
            Static(islandS, 0.3f); SetupLOD(islandS, true); MeshColliders(islandS); Shadows(islandS, false);
            // [Tambahan] distant floating islets for the vista (same mesh, scaled)
            var far = new[] { (new Vector3(-34f, -9f, 18f), 0.8f, 30f), (new Vector3(38f, -5f, -8f), 0.65f, 110f), (new Vector3(14f, 7f, 48f), 0.5f, 200f), (new Vector3(-22f, 4f, -44f), 0.55f, 300f) };
            foreach (var (p, s, y) in far)
            {
                var isl = Inst(OwnModel("SM_FloatingIsland_Small"), env, p, y, s, "SM_FloatingIsland_Far");
                Static(isl, 0.1f); SetupLOD(isl, false); Shadows(isl, false);
            }

            var floor = Inst(OwnModel("SM_Floor_Tiles"), structure, Vector3.zero); Static(floor, 1f); MeshColliders(floor);
            var dome = Inst(OwnModel("SM_Dome_Structure"), structure, Vector3.zero); Static(dome, 0.5f); SetupLOD(dome, true); MeshColliders(dome);
            var glass = Inst(OwnModel("SM_Dome_Glass"), structure, Vector3.zero);
            Static(glass, 1f, NoGI); Shadows(glass, false); MeshColliders(glass);   // glass: no GI contribution, no shadows
            for (int k = 0; k < 4; k++)
            {
                var pl = Inst(OwnModel("SM_Planter_Bed"), structure, Vector3.zero, 45f + 90f * k, 1f, "SM_Planter_Bed_" + k);
                Static(pl, 1f); MeshColliders(pl);
            }
            var bridge = Inst(OwnModel("SM_Walkway_Bridge"), structure, new Vector3(0f, 0f, -14.5f)); Static(bridge, 0.7f); MeshColliders(bridge);
            var dock = Inst(OwnModel("SM_Dock_Platform"), structure, new Vector3(0f, 0f, -22.5f)); Static(dock, 0.7f); MeshColliders(dock);
            var balcony = Inst(OwnModel("SM_Balcony_Observation"), structure, new Vector3(0f, 0f, 9.6f)); Static(balcony, 0.7f); MeshColliders(balcony);

            // ---------------------------------------------------------- Orrery (static pedestal, dynamic rings)
            var orrery = Inst(OwnModel("SM_Orrery_Core_01"), structure, Vector3.zero, 0f, 1f, "SM_Orrery_Core_01");
            Dynamic(orrery, true);
            var pedestal = SkywardUtil.FindDeep(orrery.transform, "Orrery_BasePedestal");
            Static(pedestal.gameObject, 1f); MeshColliders(pedestal.gameObject);
            var ringO = SkywardUtil.FindDeep(orrery.transform, "Orrery_Ring_Outer");
            var ringM = SkywardUtil.FindDeep(orrery.transform, "Orrery_Ring_Middle");
            var ringI = SkywardUtil.FindDeep(orrery.transform, "Orrery_Ring_Inner");
            var sun = SkywardUtil.FindDeep(orrery.transform, "Orrery_SunCore");
            Shadows(sun.gameObject, false);
            var corePos = sun.GetComponent<Renderer>().bounds.center;

            // ---------------------------------------------------------- console (north side, operator faces the Orrery)
            var console = Inst(OwnModel("SM_Weather_Console"), structure, new Vector3(0f, 0f, 5.6f), 0f, 1f, "SM_Weather_Console");
            Dynamic(console, false);
            var desk = SkywardUtil.FindDeep(console.transform, "Console_Desk");
            Static(desk.gameObject, 1f); Shadows(desk.gameObject, true); MeshColliders(desk.gameObject);

            // ---------------------------------------------------------- plants (dynamic: vertex wind -> light probes)
            var fern = OwnModel("SM_BioPlant_Fern"); var tree = OwnModel("SM_BioPlant_Tree");
            for (int k = 0; k < 4; k++)
            {
                float c = 45f + 90f * k;
                if (k % 2 == 0)
                {
                    var t = Inst(tree, plants, Polar(5.6f, c, 0.38f), Rnd(0, 360), Rnd(0.95f, 1.1f), "SM_BioPlant_Tree");
                    Dynamic(t, false); SetupLOD(t, false);
                    var cap = t.AddComponent<CapsuleCollider>(); cap.radius = 0.22f; cap.height = 2.4f; cap.center = new Vector3(0, 1.2f, 0);
                }
                else Dynamic(Inst(fern, plants, Polar(5.6f, c, 0.38f), Rnd(0, 360), Rnd(1.2f, 1.4f), "SM_BioPlant_Fern"), false);
                foreach (var (r, a) in new[] { (5.0f, -17f), (6.2f, -9f), (5.0f, 17f), (6.2f, 10f), (4.9f, 0f) })
                {
                    if (k % 2 == 0 && Mathf.Abs(a) < 1f) continue;
                    Dynamic(Inst(fern, plants, Polar(r, c + a, 0.38f), Rnd(0, 360), Rnd(0.75f, 1.15f), "SM_BioPlant_Fern"), false);
                }
            }
            foreach (float a in new[] { 0f, 35f, 145f, 180f, 215f, 325f })
            {
                var pot = Inst(OwnModel("SM_Pot_Stone"), structure, Polar(9.0f, a, 0f), Rnd(0, 360), 1f, "SM_Pot_Stone");
                Static(pot, 1f); MeshColliders(pot);
                float top = SkywardUtil.WorldBounds(pot).max.y - 0.06f;
                Dynamic(Inst(fern, plants, Polar(9.0f, a, top), Rnd(0, 360), 0.6f, "SM_BioPlant_Fern_Potted"), false);
            }

            // ---------------------------------------------------------- props (own)
            var lampModel = OwnModel("SM_HangingLamp");
            var hanging = new List<Light>();
            var lightsHang = new GameObject("Lights_HangingLamps").transform; lightsHang.SetParent(lighting, false);
            for (int k = 0; k < 4; k++)
            {
                float a = 45f + 90f * k, r = 7.0f, top = Mathf.Sqrt(100f - r * r) - 0.1f;
                var lamp = Inst(lampModel, props, Polar(r, a, top), a, 1f, "SM_HangingLamp");
                Static(lamp, 1f, NoGI); Shadows(lamp, false);
                hanging.Add(PointLight(lightsHang, "Light_HangingLamp_" + k, Polar(r, a, top - 2.82f), Hex("FFD29D"), 3.5f, 8f, LightmapBakeType.Baked, true));
            }
            var lightsBio = new GameObject("Lights_BioAccent").transform; lightsBio.SetParent(lighting, false);
            for (int k = 0; k < 4; k++)
                PointLight(lightsBio, "Light_Bio_" + k, Polar(5.6f, 45f + 90f * k + 20f, 1.1f), k % 2 == 0 ? Hex("4DEEEA") : Hex("B565FF"), 2f, 4.5f, LightmapBakeType.Baked, false);

            var lightsLantern = new GameObject("Lights_Lanterns").transform; lightsLantern.SetParent(lighting, false);
            var lantern = ExtModel("Lantern_01");
            foreach (var p in new[] { new Vector3(-3.4f, 0, -19.6f), new Vector3(3.4f, 0, -19.6f), new Vector3(-3.4f, 0, -25.4f), new Vector3(3.4f, 0, -25.4f), new Vector3(-4.2f, 0, 13.0f), new Vector3(4.2f, 0, 13.0f) })
            {
                float yaw = p.x < 0 ? 180f : 0f;   // the lantern arm points to local -X: turn it towards the walkway
                var post = Inst(OwnModel("SM_LampPost"), props, p, yaw, 1f, "SM_LampPost");
                Static(post, 0.5f); BoxFromBounds(post, post);
                var socket = SkywardUtil.FindDeepStartsWith(post.transform, "LanternSocket");
                Vector3 sp = socket ? socket.position : post.transform.TransformPoint(new Vector3(-0.62f, 2.48f, 0f));
                if (lantern)
                {
                    var l = Inst(lantern, props, sp, yaw, 1.8f, "Lantern_01");
                    var lb = SkywardUtil.WorldBounds(l);
                    l.transform.position += new Vector3(0f, sp.y - lb.max.y, 0f);   // hang from the socket
                    Static(l, 0.5f, NoGI); Shadows(l, false);
                    PointLight(lightsLantern, "Light_Lantern", SkywardUtil.WorldBounds(l).center, Hex("FFC98A"), 2.4f, 6f, LightmapBakeType.Baked, true);
                }
            }

            // ---------------------------------------------------------- props (external, CC0)
            var research = new GameObject("ResearchCorner").transform; research.SetParent(props, false);
            var crate = Prop("wooden_crate_01", research, Polar(8.4f, 180f, 0f), 90f, 1f, true, true, true);
            if (crate)
            {
                float top = SkywardUtil.WorldBounds(crate).max.y;
                var cb = SkywardUtil.WorldBounds(crate).center;
                var mic = Prop("vintage_microscope", research, new Vector3(cb.x, top, cb.z - 0.15f), 100f, 1f, false, false, false, false);
                if (mic) mic.transform.position += Vector3.up * (top - SkywardUtil.WorldBounds(mic).min.y);
                var books = Prop("book_encyclopedia_set_01", research, new Vector3(cb.x + 0.05f, top, cb.z + 0.2f), 80f, 1f, false, false, false, false);
                if (books) books.transform.position += Vector3.up * (top - SkywardUtil.WorldBounds(books).min.y);
            }
            Prop("watering_can_metal_01", props, Polar(8.4f, 240f, 0f), 30f, 1f, false, false, true);
            Prop("potted_plant_01", props, new Vector3(-1.9f, 0f, 9.15f), 0f, 1f, false, false, true);
            Prop("potted_plant_02", props, new Vector3(1.9f, 0f, 9.15f), 0f, 1f, false, false, true);
            Prop("potted_plant_01", props, new Vector3(3.2f, 0f, -25.3f), 70f, 1f, false, false, true);
            Prop("painted_wooden_bench", props, new Vector3(2.6f, 0f, 14.2f), 180f, 1f, true, true, true);
            Prop("painted_wooden_bench", props, new Vector3(-3.0f, 0f, -24.9f), 0f, 1f, true, true, true);
            Prop("wooden_crate_01", props, new Vector3(-2.9f, 0f, -20.3f), 10f, 1f, true, true, true);
            Prop("wooden_crate_01", props, new Vector3(-2.0f, 0f, -20.5f), -15f, 0.9f, true, true, true);
            var rocks = new GameObject("Rocks").transform; rocks.SetParent(env, false);
            foreach (var (r, a, s) in new[] { (12.0f, 20f, 0.95f), (12.4f, 140f, 0.8f), (12.0f, 235f, 1.1f), (12.6f, 320f, 0.75f) })
                Prop("boulder_01", rocks, Polar(r, a, 0f), Rnd(0, 360), s, true, true, false);
            // the moss-rock set is ~6 m x 4 m: turn its long side along the rim (local X = tangent) so it stays outside the dome
            foreach (var (r, a) in new[] { (12.2f, 40f), (12.2f, 195f), (12.4f, 300f) })
                Prop("rock_moss_set_01", rocks, Polar(r, a, 0f), -a - 90f, 0.8f, true, true, false);

            // ---------------------------------------------------------- lights
            var sunGo = new GameObject("Directional Light_Sun");
            sunGo.transform.SetParent(lighting, false);
            sunGo.transform.rotation = Quaternion.Euler(28f, -45f, 0f);
            var sunL = sunGo.AddComponent<Light>();
            sunL.type = LightType.Directional; sunL.lightmapBakeType = LightmapBakeType.Mixed;
            sunL.color = Hex("FFB469"); sunL.intensity = 2.2f; sunL.shadows = LightShadows.Soft; sunL.shadowStrength = 0.85f;
            RenderSettings.sun = sunL;
            var coreLight = PointLight(orrery.transform, "Light_OrreryCore", corePos, Hex("7DF9FF"), 4f, 6f, LightmapBakeType.Realtime, false);

            // light probes along walkways at 0.5 m and 1.8 m (+ plant height and dome volume)
            var probes = new GameObject("LightProbes").AddComponent<LightProbeGroup>();
            probes.transform.SetParent(lighting, false);
            probes.probePositions = ProbePositions().ToArray();
            // reflection probe: baked, 3.5 m high, box 22 x 16 x 22, 256 px
            var rpGo = new GameObject("ReflectionProbe_Hall"); rpGo.transform.SetParent(lighting, false); rpGo.transform.position = new Vector3(0f, 3.5f, 0f);
            var rp = rpGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked; rp.size = new Vector3(22f, 16f, 22f); rp.resolution = 256; rp.boxProjection = true; rp.hdr = true;
            rp.importance = 1;

            // ---------------------------------------------------------- VFX
            var shieldGo = new GameObject("RainShield_DomeTrigger"); shieldGo.transform.SetParent(vfx, false); shieldGo.layer = 2;
            var shield = shieldGo.AddComponent<SphereCollider>(); shield.isTrigger = true; shield.radius = 10.6f;
            var spores = SkywardVfx.Spores(vfx, true);
            var rain = SkywardVfx.Rain(vfx, true, shield, out var mist);
            var energy = SkywardVfx.OrreryEnergy(sun, true);
            var pulse = SkywardVfx.OrreryPulse(orrery.transform, corePos);

            // ---------------------------------------------------------- player
            var player = new GameObject("Player");
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -24.6f), Quaternion.identity);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.3f; cc.slopeLimit = 45f; cc.skinWidth = 0.04f;
            var pivot = new GameObject("CameraPivot").transform; pivot.SetParent(player.transform, false); pivot.localPosition = new Vector3(0f, 1.70f, 0f);
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera"; camGo.transform.SetParent(pivot, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.15f; cam.farClipPlane = 450f; cam.allowMSAA = true; cam.allowHDR = true;
            cam.useOcclusionCulling = true;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true; camData.antialiasing = AntialiasingMode.None; camData.renderShadows = true;
            var fpc = player.AddComponent<FirstPersonController>();
            SkywardUtil.Set(fpc, "cameraPivot", pivot);
            var pi = player.AddComponent<PlayerInteraction>();

            // ---------------------------------------------------------- HUD (Canvas, PromptContainer/PromptText, crosshair)
            var hud = Hud.Build(null, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"));
            SkywardUtil.Set(pi, "playerCamera", cam);
            SkywardUtil.Set(pi, "interactionDistance", 3.0f);
            SkywardUtil.Set(pi, "interactableLayer", (LayerMask)(1 << SkywardUtil.InteractableLayer));
            SkywardUtil.Set(pi, "promptContainer", hud.promptContainer);
            SkywardUtil.Set(pi, "promptText", hud.promptText);

            // ---------------------------------------------------------- weather system
            var wm = new GameObject("WeatherManager"); wm.transform.SetParent(sys, false);
            var weather = wm.AddComponent<WeatherController>();
            SkywardUtil.Set(weather, "directionalLight", sunL);
            SkywardUtil.Set(weather, "rainParticleSystem", rain);
            SkywardUtil.Set(weather, "mistParticleSystem", mist);
            SkywardUtil.Set(weather, "orreryEnergyParticleSystem", energy);
            SkywardUtil.Set(weather, "orreryOuterRing", ringO);
            SkywardUtil.Set(weather, "orreryMiddleRing", ringM);
            SkywardUtil.Set(weather, "orreryInnerRing", ringI);

            var volRoot = new GameObject("Volumes").transform; volRoot.SetParent(lighting, false);
            var globalVol = SkywardVolumes.Create(volRoot, "Global Volume", SkywardVolumes.Global, 0f, 1f);
            var wv = new Volume[3];
            for (int i = 0; i < 3; i++) wv[i] = SkywardVolumes.Create(volRoot, "Volume_Weather_" + SkywardUtil.WeatherNames[i], SkywardVolumes.Weather[i], 1f, i == 0 ? 1f : 0f);
            var transVol = SkywardVolumes.Create(volRoot, "Volume_Transition", SkywardVolumes.Transition, 10f, 0f);
            var scopeVol = SkywardVolumes.Create(volRoot, "Volume_TelescopeScope", SkywardVolumes.Scope, 20f, 0f);
            var cineVol = SkywardVolumes.Create(volRoot, "Volume_CinematicDOF", SkywardVolumes.Cinematic, 15f, 0f);

            var switcher = wm.AddComponent<WeatherLightingSwitcher>();
            switcher.Setup(weather, SkywardLighting.ScenarioAssets(), new[] { rp }, Mat("M_SkyboxBlend"), SkywardLighting.SkyTextures(), wv, transVol);

            // ---------------------------------------------------------- interactions
            // (1) weather levers on the console
            string[] lever = { "Lever_Clear", "Lever_Rain", "Lever_Wind" };
            string[] lampNames = { "Lamp_Clear", "Lamp_Rain", "Lamp_Wind" };
            string[] prompt = { "[E] Aktifkan Mode Cerah (Golden Clear)", "[E] Aktifkan Hujan Mistis (Mystic Rain)", "[E] Aktifkan Angin Aether (Aether Wind)" };
            Color[] ind = { Hex("FFB469"), Hex("6FA8FF"), Hex("4DEEEA") };
            for (int i = 0; i < 3; i++)
            {
                var lv = SkywardUtil.FindDeep(console.transform, lever[i]);
                var lp = SkywardUtil.FindDeep(console.transform, lampNames[i]);
                lv.gameObject.layer = SkywardUtil.InteractableLayer;
                var lb = lv.GetComponent<Renderer>().bounds;
                var col = lv.gameObject.AddComponent<BoxCollider>();
                col.center = lv.InverseTransformPoint(lb.center);
                col.size = new Vector3(0.28f, Mathf.Max(0.3f, lb.size.y * 1.2f), 0.28f);
                var li = lv.gameObject.AddComponent<WeatherLeverInteractable>();
                SkywardUtil.Set(li, "weatherController", weather);
                SkywardUtil.Set(li, "targetWeatherMode", i);
                SkywardUtil.Set(li, "promptMessage", prompt[i]);
                SkywardUtil.Set(li, "leverPivot", lv);
                SkywardUtil.Set(li, "inactiveLocalEuler", new Vector3(-25f, 0f, 0f));
                SkywardUtil.Set(li, "activeLocalEuler", new Vector3(25f, 0f, 0f));
                if (lp) SkywardUtil.Set(li, "indicatorLamp", lp.GetComponent<Renderer>());
                SkywardUtil.Set(li, "indicatorColor", ind[i]);
                SkywardUtil.Set(li, "pullBurst", SkywardVfx.LeverBurst(console.transform, new Vector3(lb.center.x, lb.max.y, lb.center.z), ind[i]));
            }
            // (2) Orrery core touch
            sun.gameObject.layer = SkywardUtil.InteractableLayer;
            var sc = sun.gameObject.AddComponent<SphereCollider>(); sc.radius = 0.62f;
            sc.center = sun.InverseTransformPoint(corePos);
            sun.gameObject.AddComponent<OrreryCoreInteractable>().Setup(weather, pulse, coreLight);
            // (3) telescope on the balcony
            var scope = Inst(OwnModel("SM_Telescope"), props, new Vector3(-2.5f, 0f, 14f), 0f, 1f, "SM_Telescope");
            Dynamic(scope, true);
            var tripod = SkywardUtil.FindDeep(scope.transform, "Telescope_Tripod");
            if (tripod) Static(tripod.gameObject, 1f);
            var tube = SkywardUtil.FindDeep(scope.transform, "Telescope_Tube");
            var tubeB = tube.GetComponent<Renderer>().bounds;
            var eye = new GameObject("Eyepiece").transform; eye.SetParent(tube, false);
            var backLocal = tube.InverseTransformPoint(tubeB.center); backLocal.z = tube.InverseTransformPoint(tubeB.min).z - 0.12f;
            eye.localPosition = new Vector3(0f, backLocal.y + 0.06f, backLocal.z);
            eye.localRotation = Quaternion.identity;
            scope.layer = SkywardUtil.InteractableLayer;
            BoxFromBounds(scope, scope, 0.1f);
            scope.AddComponent<TelescopeInteractable>().Setup(tube, eye, fpc, cam, scopeVol);
            // (4) info plaques
            var lect = OwnModel("SM_InfoLectern");
            void Plaque(Vector3 pos, Vector3 readerPos, string title, string body)
            {
                var go = Inst(lect, props, pos, YawTowards(pos, readerPos), 1f, "SM_InfoLectern");
                Static(go, 1f); go.layer = SkywardUtil.InteractableLayer;
                BoxFromBounds(go, go, 0.08f);
                go.AddComponent<InfoPlaqueInteractable>().Setup(title, body, null);
            }
            Plaque(new Vector3(2.6f, 0f, -21.0f), new Vector3(0f, 0f, -22.5f), "Dermaga Kedatangan", InfoText.Dock);
            Plaque(Polar(3.9f, 300f, 0f), Polar(6f, 300f, 0f), "Orrery Inti Surya", InfoText.Orrery);
            Plaque(Polar(8.2f, 0f, 0f), Vector3.zero, "Flora Bioluminesen", InfoText.Flora);
            Plaque(new Vector3(2.4f, 0f, 11.4f), new Vector3(1f, 0f, 10.2f), "Balkon Observasi", InfoText.Balcony);

            // ---------------------------------------------------------- systems
            var gmGo = new GameObject("GameManager"); gmGo.transform.SetParent(sys, false);
            var prof = gmGo.AddComponent<OptimizationProfile>(); prof.optimized = true;
            var cinematic = gmGo.AddComponent<CinematicCamera>();
            cinematic.Setup(cam, fpc, weather, cineVol, Shots(cine));
            gmGo.AddComponent<GameManager>().Setup(fpc, weather, cinematic, prof);
            gmGo.AddComponent<GraphicsPreset>().Setup(SkywardBuild.SsaoFeature(), globalVol, cam);
            gmGo.AddComponent<Benchmark>().Setup(fpc, cam, weather, switcher, prof);
            BenchViews(bench);

            // ---------------------------------------------------------- environment / lighting settings
            SkywardLighting.ApplyEnvironment(0, sunL, hanging);
            RenderSettings.skybox = Mat("M_SkyboxBlend");
            Lightmapping.lightingSettings = SkywardLighting.LightingSettingsAsset();

            EditorSceneManager.SaveScene(scene, SkywardUtil.ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SkywardUtil.ScenePath, true), new EditorBuildSettingsScene(SkywardUtil.BeforeScenePath, true) };
            Debug.Log("[Skyward] scene built: " + SkywardUtil.ScenePath);
        }

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        private static IEnumerable<Vector3> ProbePositions()
        {
            var pts = new List<Vector3>();
            foreach (float y in new[] { 0.5f, 1.8f })
            {
                foreach (float r in new[] { 3.2f, 7.6f, 9.5f }) for (int a = 0; a < 360; a += 20) pts.Add(Polar(r, a + (r > 5 ? 10 : 0), y));
                for (float z = -10.5f; z >= -19f; z -= 1.7f) { pts.Add(new Vector3(-0.9f, y, z)); pts.Add(new Vector3(0.9f, y, z)); }
                for (float x = -3f; x <= 3.01f; x += 2f) for (float z = -19.6f; z >= -25.6f; z -= 2f) pts.Add(new Vector3(x, y, z));
                for (float x = -5f; x <= 5.01f; x += 2f) for (float z = 10.4f; z <= 15.6f; z += 1.8f)
                    if (new Vector2(x, z - 9.6f).magnitude < 6.1f) pts.Add(new Vector3(x, y, z));
            }
            for (int k = 0; k < 4; k++) for (int a = -24; a <= 24; a += 12) foreach (float y in new[] { 1.0f, 2.4f, 3.8f }) pts.Add(Polar(5.6f, 45f + 90f * k + a, y));
            for (int a = 0; a < 360; a += 30) { pts.Add(Polar(5f, a, 5.5f)); pts.Add(Polar(8f, a, 3.5f)); }
            pts.Add(new Vector3(0f, 6.5f, 0f)); pts.Add(new Vector3(0f, 4.2f, 0f));
            for (int a = 0; a < 360; a += 45) pts.Add(Polar(1.6f, a, 2.9f));   // around the Orrery rings
            return pts;
        }

        private static Transform Marker(Transform parent, string name, Vector3 pos, Vector3 lookAt)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false);
            t.position = pos; t.rotation = Quaternion.LookRotation(lookAt - pos, Vector3.up);
            return t;
        }

        private static CinematicCamera.Shot[] Shots(Transform root)
        {
            var list = new List<CinematicCamera.Shot>();
            void S(string n, Vector3 a, Vector3 b, Vector3 focus, float dur, float f0, float f1, int w)
            {
                var focusT = Marker(root, n + "_Focus", focus, focus + Vector3.forward);
                list.Add(new CinematicCamera.Shot { name = n, from = Marker(root, n + "_From", a, focus), to = Marker(root, n + "_To", b, focus), focus = focusT, duration = dur, fovFrom = f0, fovTo = f1, weather = w });
            }
            S("01_SkyArrival", new Vector3(-30f, 12f, -34f), new Vector3(-18f, 8f, -30f), new Vector3(0f, 3f, -4f), 9f, 50f, 44f, 0);
            S("02_Dock", new Vector3(-2.2f, 1.1f, -27.5f), new Vector3(1.6f, 1.6f, -20.5f), new Vector3(0f, 3.5f, -8f), 8f, 55f, 48f, -1);
            S("03_OrreryOrbit", new Vector3(4.6f, 1.9f, -2.6f), new Vector3(3.2f, 3.4f, 3.6f), new Vector3(0f, 2.9f, 0f), 9f, 46f, 40f, 2);
            S("04_Garden", new Vector3(-7.4f, 0.8f, -2.2f), new Vector3(-6.4f, 1.3f, 3.0f), new Vector3(-4.0f, 1.6f, 4.0f), 9f, 50f, 44f, 1);
            S("05_Console", new Vector3(1.9f, 1.55f, 7.4f), new Vector3(-1.6f, 1.45f, 7.3f), new Vector3(0f, 1.05f, 5.6f), 8f, 42f, 38f, -1);
            S("06_Balcony", new Vector3(0.5f, 1.7f, 10.8f), new Vector3(2.5f, 2.6f, 15.2f), new Vector3(-2.5f, 1.3f, 14f), 8f, 52f, 46f, 0);
            S("07_GrandWide", new Vector3(26f, 9f, 26f), new Vector3(30f, 14f, -18f), new Vector3(0f, 2f, 0f), 10f, 45f, 40f, 1);
            return list.ToArray();
        }

        private static void BenchViews(Transform root)
        {
            Marker(root, "BenchView_01_Dock", new Vector3(0f, 1.75f, -24.6f), new Vector3(0f, 2.5f, 0f));
            Marker(root, "BenchView_02_HallEntrance", new Vector3(0f, 1.75f, -9.0f), new Vector3(0f, 2.5f, 0f));
            Marker(root, "BenchView_03_Console", new Vector3(0f, 1.75f, 6.6f), new Vector3(0f, 2.2f, -4f));
            Marker(root, "BenchView_04_Garden", new Vector3(-7.6f, 1.75f, -3.0f), new Vector3(-3.5f, 1.5f, 4f));
            Marker(root, "BenchView_05_Exterior", new Vector3(-24f, 9f, -26f), new Vector3(0f, 2f, 0f));
        }
    }

    public static class InfoText
    {
        public const string Dock =
            "Skyward Botanical Observatory berdiri di atas pulau batu yang melayang di antara awan. Kubah kaca dibangun di sini " +
            "agar tanaman bioluminesen mendapat cahaya matahari penuh dan embun dari awan.\n\n" +
            "Ikuti jembatan ke utara menuju kubah. Di dalam, Orrery berada di tengah aula, dan konsol cuaca di sisi utara " +
            "dapat mengubah iklim kubah: Cerah Keemasan, Hujan Mistis, atau Angin Aether.";
        public const string Orrery =
            "Orrery adalah model mekanis tata surya. Tiga cincin kuningan berputar pada sumbu yang berbeda mengelilingi inti surya " +
            "yang bercahaya. Kecepatannya mengikuti cuaca: lambat saat hujan, sangat cepat saat Angin Aether.\n\n" +
            "Partikel energi (VFX_OrreryEnergy) mengorbit inti dalam ruang lokal. Sentuh inti surya [E] untuk memicu resonansi.";
        public const string Flora =
            "Pakis dan pohon di bedeng ini memakai shader SG_FoliageWindGlow. Warna vertex R (0 di akar, 1 di ujung daun) " +
            "menjadi masker angin: ujung daun bergoyang paling kuat, akar tetap diam. Tepi daun memancarkan cahaya Fresnel yang berdenyut pelan.\n\n" +
            "Kekuatan angin berasal dari parameter global _WindStrength yang diatur oleh konsol cuaca.";
        public const string Balcony =
            "Dari balkon ini terlihat kepulauan langit di sekitar observatorium. Gunakan teleskop kuningan [E] untuk memperbesar " +
            "pandangan, lalu gerakkan mouse untuk membidik.\n\n" +
            "Saat hujan, kaca kubah tampak basah: parameter global _RainAmount menguatkan normal map embun dan menurunkan " +
            "smoothness kaca (SG_ObservatoryGlass).";
    }
}
