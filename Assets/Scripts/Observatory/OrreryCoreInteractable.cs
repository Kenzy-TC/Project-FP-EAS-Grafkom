using System.Collections;
using UnityEngine;

namespace SkywardObservatory
{
    /// <summary>Interaction type 3: touch the Orrery's sun core -> burst VFX, light flash and a temporary
    /// speed-up of the rings / energy particles (WeatherController.PulseOrrery).</summary>
    [RequireComponent(typeof(Collider))]
    public class OrreryCoreInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private WeatherController weather;
        [SerializeField] private ParticleSystem pulseBurst;
        [SerializeField] private Light coreLight;
        [SerializeField] private float cooldown = 2.5f;

        private float _next;
        public string PromptMessage => Time.time < _next ? "Inti Orrery sedang beresonansi..." : "[E] Sentuh Inti Orrery";

        public void Interact()
        {
            if (Time.time < _next) return;
            _next = Time.time + cooldown;
            if (weather) weather.PulseOrrery(4f);
            if (pulseBurst) pulseBurst.Play(true);
            if (coreLight) StartCoroutine(Flash());
            Hud.Instance?.Toast("Inti Orrery beresonansi - cincin berputar lebih cepat!");
        }

        private IEnumerator Flash()
        {
            float baseI = coreLight.intensity;
            for (float t = 0; t < 1.2f; t += Time.deltaTime)
            {
                coreLight.intensity = baseI * (1f + 2.5f * Mathf.Sin(Mathf.Clamp01(t / 1.2f) * Mathf.PI));
                yield return null;
            }
            coreLight.intensity = baseI;
        }

        public void Setup(WeatherController w, ParticleSystem burst, Light l) { weather = w; pulseBurst = burst; coreLight = l; }
    }
}
