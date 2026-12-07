using UnityEngine;
using UnityEngine.UI;

namespace SkywardObservatory
{
    public class PlayerInteraction : MonoBehaviour
    {
        [Header("Raycast Settings")]
        [SerializeField] private Camera playerCamera;
        [SerializeField, Range(1f, 6f)] private float interactionDistance = 3.0f;
        [SerializeField] private LayerMask interactableLayer;

        [Header("Input Settings")]
        [SerializeField] private KeyCode interactKey = KeyCode.E;
        [SerializeField] private bool allowMouseClick = true;

        [Header("UI Prompt Reference")]
        [SerializeField] private GameObject promptContainer;
        [SerializeField] private Text promptText;

        // [Tambahan] IInteractable (bukan hanya WeatherLeverInteractable) agar teleskop, papan info,
        // dan inti Orrery memakai jalur raycast + prompt yang sama.
        private IInteractable _currentTarget;

        /// <summary>[Tambahan] Dikunci saat panel UI / mode teleskop / kamera sinematik aktif.</summary>
        public static bool Locked;

        private void Awake()
        {
            if (playerCamera == null)
            {
                playerCamera = Camera.main;
            }

            HidePrompt();
        }

        private void Update()
        {
            if (Locked) { if (_currentTarget != null) { _currentTarget = null; HidePrompt(); } return; }   // [Tambahan]
            CheckForInteractable();
            HandleInteractionInput();
        }

        private void CheckForInteractable()
        {
            if (playerCamera == null) return;

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

            if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance, interactableLayer, QueryTriggerInteraction.Collide))
            {
                if (hit.collider.TryGetComponent(out IInteractable interactable))
                {
                    if (_currentTarget != interactable)
                    {
                        _currentTarget = interactable;
                    }
                    ShowPrompt(_currentTarget.PromptMessage);   // [Tambahan] diperbarui tiap frame (status "aktif")
                    return;
                }
            }

            if (_currentTarget != null)
            {
                _currentTarget = null;
                HidePrompt();
            }
        }

        private void HandleInteractionInput()
        {
            if (_currentTarget == null) return;

            bool keyPressed = Input.GetKeyDown(interactKey);
            bool mousePressed = allowMouseClick && Input.GetMouseButtonDown(0);

            if (keyPressed || mousePressed)
            {
                _currentTarget.Interact();
            }
        }

        private void ShowPrompt(string message)
        {
            if (promptContainer != null && !promptContainer.activeSelf)
            {
                promptContainer.SetActive(true);
            }

            if (promptText != null)
            {
                promptText.text = message;
            }
        }

        private void HidePrompt()
        {
            if (promptContainer != null && promptContainer.activeSelf)
            {
                promptContainer.SetActive(false);
            }
        }
    }
}
