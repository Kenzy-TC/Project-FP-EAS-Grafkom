using UnityEditor;
using UnityEngine;

namespace SkywardObservatory.EditorTools
{
    /// <summary>Particle systems from Langkah 3 (values as specified) + [Tambahan] burst effects.
    /// "optimized" applies the Langkah 4 overdraw caps (spores <=150, rain <=1200, mist <=25).</summary>
    public static class SkywardVfx
    {
        private static Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(SkywardUtil.Mats + "/" + n + ".mat");

        private static ParticleSystem New(string name, Transform parent, Vector3 worldPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            var sh = ps.shape; sh.enabled = false;
            return ps;
        }

        private static Gradient Fade(Color c, float inT = 0.2f, float outT = 0.75f, float peak = 1f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, inT), new GradientAlphaKey(peak, outT), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>VFX_GlowingSpores (ambient) at (0,2.5,0).</summary>
        public static ParticleSystem Spores(Transform parent, bool optimized)
        {
            var ps = New("VFX_GlowingSpores", parent, new Vector3(0f, 2.5f, 0f), M("M_Particle_SoftGlow"));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 1f, 0.9f), new Color(0.8f, 0.6f, 1f));
            main.maxParticles = optimized ? 150 : 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true; main.loop = true; main.playOnAwake = true;
            var em = ps.emission; em.rateOverTime = 25f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(14f, 5f, 14f);
            var no = ps.noise; no.enabled = true; no.strength = 0.35f; no.frequency = 0.4f; no.scrollSpeed = 0.15f; no.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.2f, 0.75f);
            return ps;
        }

        /// <summary>VFX_WeatherRain at (0,14,0) + child VFX_GroundMist. Rain is killed by a trigger sphere around the dome.</summary>
        public static ParticleSystem Rain(Transform parent, bool optimized, Collider domeShield, out ParticleSystem mist)
        {
            var ps = New("VFX_WeatherRain", parent, new Vector3(0f, 14f, 0f), M("M_Particle_Rain"));
            var main = ps.main;
            main.startLifetime = 1.8f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            main.startColor = new Color(0.75f, 0.85f, 0.95f, 0.45f);
            main.gravityModifier = 1.5f;
            main.maxParticles = optimized ? 1200 : 1500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false; main.loop = true;
            var em = ps.emission; em.rateOverTime = 450f;
            // box 24 x 1 x 24 in world space: the shape is rotated 90 deg about X so that its emission axis (+Z) points down,
            // therefore the local scale is (24, 24, 1) -> world (24, 1, 24)
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(24f, 24f, 1f);
            sh.rotation = new Vector3(90f, 0f, 0f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 4.5f; r.velocityScale = 0.05f;
            if (domeShield)
            {
                var tr = ps.trigger; tr.enabled = true; tr.AddCollider(domeShield);
                tr.inside = ParticleSystemOverlapAction.Kill; tr.enter = ParticleSystemOverlapAction.Kill; tr.outside = ParticleSystemOverlapAction.Ignore;
            }

            mist = New("VFX_GroundMist", ps.transform, new Vector3(0f, 0.2f, 0f), M("M_Particle_Mist"));
            var mm = mist.main;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            mm.startSpeed = 0.1f;
            mm.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            mm.startColor = new Color(0.8f, 0.88f, 0.95f, 0.08f);
            mm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            mm.maxParticles = optimized ? 25 : 60;
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            mm.playOnAwake = false;
            var me = mist.emission; me.rateOverTime = 15f;
            var ms = mist.shape; ms.enabled = true; ms.shapeType = ParticleSystemShapeType.Box; ms.scale = new Vector3(14f, 0.3f, 14f);
            var mc = mist.colorOverLifetime; mc.enabled = true; mc.color = Fade(Color.white, 0.3f, 0.6f);
            return ps;
        }

        /// <summary>VFX_OrreryEnergy, child of the SunCore, local space orbit.</summary>
        public static ParticleSystem OrreryEnergy(Transform sunCore, bool optimized)
        {
            var ps = New("VFX_OrreryEnergy", sunCore, sunCore.position, M("M_Particle_Energy"));
            ps.transform.localPosition = Vector3.zero;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = 0.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startColor = Color.white;
            main.maxParticles = optimized ? 220 : 300;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.playOnAwake = true; main.loop = true;
            var em = ps.emission; em.rateOverTime = 35f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1.2f; sh.radiusThickness = 0f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalX = 0f; vel.orbitalY = 1.5f; vel.orbitalZ = 0f; vel.radial = -0.2f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 1.8f; r.velocityScale = 0f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.15f, 0.7f);
            return ps;
        }

        /// <summary>[Tambahan] burst: sparks when a weather lever is pulled.</summary>
        public static ParticleSystem LeverBurst(Transform parent, Vector3 worldPos, Color c)
        {
            var ps = New("VFX_LeverBurst", parent, worldPos, M("M_Particle_Spark"));
            var main = ps.main;
            main.duration = 0.5f; main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = c * 2f;
            main.gravityModifier = 0.6f; main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.05f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.01f, 0.5f);
            return ps;
        }

        /// <summary>[Tambahan] burst: energy shockwave when the Orrery core is touched.</summary>
        public static ParticleSystem OrreryPulse(Transform parent, Vector3 worldPos)
        {
            var ps = New("VFX_OrreryPulse", parent, worldPos, M("M_Particle_Energy"));
            var main = ps.main;
            main.duration = 1f; main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.maxParticles = 160; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 90), new ParticleSystem.Burst(0.25f, 50) });
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.5f; sh.radiusThickness = 0f;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.4f; lim.dampen = 0.08f;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.08f; r.lengthScale = 1.2f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.02f, 0.5f);
            return ps;
        }
    }
}
