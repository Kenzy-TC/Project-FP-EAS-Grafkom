using System;
using UnityEngine;

namespace SkywardObservatory
{
    public enum WeatherMode
    {
        GoldenClear = 0,
        MysticRain = 1,
        AetherWind = 2
    }

    [Serializable]
    public struct WeatherPreset
    {
        public string presetName;

        [Header("Directional Light")]
        public Color lightColor;
        [Range(0f, 5f)] public float lightIntensity;

        [Header("Environment Fog")]
        public Color fogColor;
        [Range(0f, 0.05f)] public float fogDensity;

        [Header("Global Shader Parameters")]
        [Range(0f, 1f)] public float rainAmount;
        [Range(0f, 1f)] public float windStrength;

        [Header("Orrery & VFX Multipliers")]
        public float orrerySpeedMultiplier;
        public float rainEmissionRate;
        public float mistEmissionRate;
        public float orreryEnergyEmissionRate;
    }

    public class WeatherController : MonoBehaviour
    {
        [Header("Transition Settings")]
        [SerializeField] private WeatherMode currentMode = WeatherMode.GoldenClear;
        [SerializeField, Range(0.5f, 10f)] private float transitionSpeed = 2.0f;

        [Header("Scene References")]
        [SerializeField] private Light directionalLight;
        [SerializeField] private ParticleSystem rainParticleSystem;
        [SerializeField] private ParticleSystem mistParticleSystem;
        [SerializeField] private ParticleSystem orreryEnergyParticleSystem;

        [Header("Orrery Rings (Optional Auto-Rotation)")]
        [SerializeField] private Transform orreryOuterRing;
        [SerializeField] private Transform orreryMiddleRing;
        [SerializeField] private Transform orreryInnerRing;
        [SerializeField] private Vector3 baseRotationSpeed = new Vector3(12f, 20f, -15f);

        [Header("Weather Presets (Order: Clear, Rain, Wind)")]
        [SerializeField] private WeatherPreset clearPreset = new WeatherPreset
        {
            presetName = "Golden Clear",
            lightColor = new Color(1.0f, 0.706f, 0.412f, 1f), // #FFB469
            lightIntensity = 2.2f,
            fogColor = new Color(0.561f, 0.659f, 0.784f, 1f), // #8FA8C8
            fogDensity = 0.008f,
            rainAmount = 0.08f,
            windStrength = 0.08f,
            orrerySpeedMultiplier = 1.0f,
            rainEmissionRate = 0f,
            mistEmissionRate = 0f,
            orreryEnergyEmissionRate = 30f
        };

        [SerializeField] private WeatherPreset rainPreset = new WeatherPreset
        {
            presetName = "Mystic Rain",
            lightColor = new Color(0.45f, 0.62f, 0.85f, 1f),
            lightIntensity = 1.15f,
            fogColor = new Color(0.32f, 0.44f, 0.58f, 1f),
            fogDensity = 0.022f,
            rainAmount = 0.92f,
            windStrength = 0.16f,
            orrerySpeedMultiplier = 0.65f,
            rainEmissionRate = 450f,
            mistEmissionRate = 18f,
            orreryEnergyEmissionRate = 45f
        };

        [SerializeField] private WeatherPreset windPreset = new WeatherPreset
        {
            presetName = "Aether Wind",
            lightColor = new Color(0.65f, 0.88f, 0.95f, 1f),
            lightIntensity = 1.75f,
            fogColor = new Color(0.46f, 0.64f, 0.72f, 1f),
            fogDensity = 0.014f,
            rainAmount = 0.25f,
            windStrength = 0.42f,
            orrerySpeedMultiplier = 3.2f,
            rainEmissionRate = 40f,
            mistEmissionRate = 8f,
            orreryEnergyEmissionRate = 140f
        };

        // Shader Property IDs (Cached for performance)
        private static readonly int RainAmountID = Shader.PropertyToID("_RainAmount");
        private static readonly int WindStrengthID = Shader.PropertyToID("_WindStrength");

        // Runtime interpolated values
        private float _currentRainAmount;
        private float _currentWindStrength;
        private float _currentOrreryMultiplier;
        private float _currentRainRate;
        private float _currentMistRate;
        private float _currentEnergyRate;

        private ParticleSystem.EmissionModule _rainEmission;
        private ParticleSystem.EmissionModule _mistEmission;
        private ParticleSystem.EmissionModule _energyEmission;

        public WeatherMode CurrentMode => currentMode;

        // [Tambahan] event untuk sistem lain (tukar lightmap/skybox/volume per cuaca, HUD, VFX burst)
        public event Action<WeatherMode, WeatherMode> ModeChanged;
        // [Tambahan] dorongan sementara kecepatan Orrery (interaksi "Sentuh Inti Orrery")
        private float _pulseMultiplier = 1f;
        public WeatherPreset GetPreset(WeatherMode mode) => GetTargetPreset(mode);

        private void Awake()
        {
            RenderSettings.fog = true;

            if (rainParticleSystem != null) _rainEmission = rainParticleSystem.emission;
            if (mistParticleSystem != null) _mistEmission = mistParticleSystem.emission;
            if (orreryEnergyParticleSystem != null) _energyEmission = orreryEnergyParticleSystem.emission;

            ApplyPresetImmediate(GetTargetPreset(currentMode));
        }

        private void Update()
        {
            WeatherPreset target = GetTargetPreset(currentMode);
            float t = 1f - Mathf.Exp(-transitionSpeed * Time.deltaTime);

            // 1. Lerp Directional Light
            if (directionalLight != null)
            {
                directionalLight.color = Color.Lerp(directionalLight.color, target.lightColor, t);
                directionalLight.intensity = Mathf.Lerp(directionalLight.intensity, target.lightIntensity, t);
            }

            // 2. Lerp Environment Fog
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, target.fogColor, t);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, target.fogDensity, t);

            // 3. Lerp Global Shader Properties
            _currentRainAmount = Mathf.Lerp(_currentRainAmount, target.rainAmount, t);
            _currentWindStrength = Mathf.Lerp(_currentWindStrength, target.windStrength, t);
            Shader.SetGlobalFloat(RainAmountID, _currentRainAmount);
            Shader.SetGlobalFloat(WindStrengthID, _currentWindStrength);

            // 4. Lerp Particle Emissions
            _currentRainRate = Mathf.Lerp(_currentRainRate, target.rainEmissionRate, t);
            _currentMistRate = Mathf.Lerp(_currentMistRate, target.mistEmissionRate, t);
            _currentEnergyRate = Mathf.Lerp(_currentEnergyRate, target.orreryEnergyEmissionRate * _pulseMultiplier, t);

            UpdateParticleEmission(rainParticleSystem, _rainEmission, _currentRainRate);
            UpdateParticleEmission(mistParticleSystem, _mistEmission, _currentMistRate);
            UpdateParticleEmission(orreryEnergyParticleSystem, _energyEmission, _currentEnergyRate);

            // 5. Rotate Orrery Rings Smoothly
            _pulseMultiplier = Mathf.MoveTowards(_pulseMultiplier, 1f, Time.deltaTime * 0.8f); // [Tambahan]
            _currentOrreryMultiplier = Mathf.Lerp(_currentOrreryMultiplier, target.orrerySpeedMultiplier * _pulseMultiplier, t);
            RotateOrreryRings(_currentOrreryMultiplier * Time.deltaTime);
        }

        public void SetWeatherMode(WeatherMode newMode)
        {
            WeatherMode previous = currentMode;   // [Tambahan]
            currentMode = newMode;
            if (previous != newMode) ModeChanged?.Invoke(previous, newMode);   // [Tambahan]
        }

        public void SetWeatherModeByIndex(int modeIndex)
        {
            if (Enum.IsDefined(typeof(WeatherMode), modeIndex))
            {
                SetWeatherMode((WeatherMode)modeIndex);   // [Tambahan] lewat SetWeatherMode agar event terpanggil
            }
        }

        /// <summary>[Tambahan] Percepat cincin + energi Orrery sementara (kembali normal perlahan).</summary>
        public void PulseOrrery(float multiplier)
        {
            _pulseMultiplier = Mathf.Max(_pulseMultiplier, multiplier);
        }

        private WeatherPreset GetTargetPreset(WeatherMode mode)
        {
            switch (mode)
            {
                case WeatherMode.MysticRain:
                    return rainPreset;
                case WeatherMode.AetherWind:
                    return windPreset;
                case WeatherMode.GoldenClear:
                default:
                    return clearPreset;
            }
        }

        private void ApplyPresetImmediate(WeatherPreset preset)
        {
            if (directionalLight != null)
            {
                directionalLight.color = preset.lightColor;
                directionalLight.intensity = preset.lightIntensity;
            }

            RenderSettings.fogColor = preset.fogColor;
            RenderSettings.fogDensity = preset.fogDensity;

            _currentRainAmount = preset.rainAmount;
            _currentWindStrength = preset.windStrength;
            Shader.SetGlobalFloat(RainAmountID, _currentRainAmount);
            Shader.SetGlobalFloat(WindStrengthID, _currentWindStrength);

            _currentOrreryMultiplier = preset.orrerySpeedMultiplier;
            _currentRainRate = preset.rainEmissionRate;
            _currentMistRate = preset.mistEmissionRate;
            _currentEnergyRate = preset.orreryEnergyEmissionRate;

            UpdateParticleEmission(rainParticleSystem, _rainEmission, _currentRainRate);
            UpdateParticleEmission(mistParticleSystem, _mistEmission, _currentMistRate);
            UpdateParticleEmission(orreryEnergyParticleSystem, _energyEmission, _currentEnergyRate);
        }

        private void UpdateParticleEmission(ParticleSystem ps, ParticleSystem.EmissionModule emissionModule, float targetRate)
        {
            if (ps == null) return;

            emissionModule.rateOverTime = targetRate;

            if (targetRate > 0.5f && !ps.isPlaying)
            {
                ps.Play();
            }
            else if (targetRate <= 0.5f && ps.isPlaying && ps.particleCount == 0)
            {
                ps.Stop();
            }
        }

        private void RotateOrreryRings(float delta)
        {
            if (orreryOuterRing != null)
                orreryOuterRing.Rotate(Vector3.up, baseRotationSpeed.y * delta, Space.Self);

            if (orreryMiddleRing != null)
                orreryMiddleRing.Rotate(Vector3.right, baseRotationSpeed.x * delta, Space.Self);

            if (orreryInnerRing != null)
                orreryInnerRing.Rotate(Vector3.forward, baseRotationSpeed.z * delta, Space.Self);
        }
    }
}
