using UnityEngine;

namespace SkywardObservatory
{
    /// <summary>Interaction type 2: read an information plaque (opens a UI panel, closes with E / Esc).</summary>
    [RequireComponent(typeof(Collider))]
    public class InfoPlaqueInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string title = "Papan Info";
        [SerializeField, TextArea(4, 12)] private string body = "";
        [SerializeField] private Light focusLight;

        public string PromptMessage => "[E] Baca: " + title;

        public void Interact()
        {
            if (Hud.Instance == null) return;
            if (focusLight) focusLight.intensity *= 1.6f;
            Hud.Instance.ShowInfo(title, body, () => { if (focusLight) focusLight.intensity /= 1.6f; });
        }

        public void Setup(string t, string b, Light l) { title = t; body = b; focusLight = l; }
    }
}
