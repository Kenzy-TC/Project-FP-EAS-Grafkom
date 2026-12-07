using UnityEngine;

namespace SkywardObservatory
{
    [RequireComponent(typeof(Collider))]
    public class WeatherLeverInteractable : MonoBehaviour, IInteractable   // [Tambahan] IInteractable
    {
        [Header("Weather Target")]
        [SerializeField] private WeatherController weatherController;
        [SerializeField] private WeatherMode targetWeatherMode = WeatherMode.GoldenClear;
        [SerializeField] private string promptMessage = "[E] Aktifkan Mode Cerah";

        [Header("Lever Visual Animation")]
        [SerializeField] private Transform leverPivot;
        [SerializeField] private Vector3 inactiveLocalEuler = new Vector3(-25f, 0f, 0f);
        [SerializeField] private Vector3 activeLocalEuler = new Vector3(25f, 0f, 0f);
        [SerializeField, Range(1f, 15f)] private float leverLerpSpeed = 6f;

        [Header("[Tambahan] Indikator & Efek")]
        [SerializeField] private Renderer indicatorLamp;          // lampu kecil di konsol: menyala saat mode aktif
        [SerializeField] private Color indicatorColor = Color.cyan;
        [SerializeField] private ParticleSystem pullBurst;        // VFX burst saat tuas ditarik

        private MaterialPropertyBlock _mpb;
        private float _glow;
        private static readonly int BaseColorID = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");

        public string PromptMessage => weatherController != null && weatherController.CurrentMode == targetWeatherMode
            ? promptMessage + "  (aktif)" : promptMessage;   // [Tambahan] status pada prompt

        private void Reset()
        {
            if (leverPivot == null)
            {
                leverPivot = transform;
            }
        }

        private void Update()
        {
            if (weatherController == null || leverPivot == null) return;

            bool isActive = weatherController.CurrentMode == targetWeatherMode;
            Quaternion targetRot = Quaternion.Euler(isActive ? activeLocalEuler : inactiveLocalEuler);
            leverPivot.localRotation = Quaternion.Slerp(leverPivot.localRotation, targetRot, 1f - Mathf.Exp(-leverLerpSpeed * Time.deltaTime));

            // [Tambahan] lampu indikator: emisi naik-turun halus
            if (indicatorLamp != null)
            {
                _mpb ??= new MaterialPropertyBlock();
                _glow = Mathf.MoveTowards(_glow, isActive ? 1f : 0.08f, Time.deltaTime * 2f);
                indicatorLamp.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorID, Color.Lerp(Color.gray, indicatorColor, _glow));
                _mpb.SetColor(EmissionColorID, indicatorColor * (_glow * 4f));
                indicatorLamp.SetPropertyBlock(_mpb);
            }
        }

        public void Interact()
        {
            if (weatherController != null)
            {
                if (weatherController.CurrentMode != targetWeatherMode && pullBurst != null) pullBurst.Play(true);   // [Tambahan]
                weatherController.SetWeatherMode(targetWeatherMode);
            }
        }
    }
}
