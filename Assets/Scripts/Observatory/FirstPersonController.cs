using UnityEngine;

namespace SkywardObservatory
{
    /// <summary>First-person controller: capsule (CharacterController) + child camera at eye level 1.70 m,
    /// FOV 60, near clip 0.15 (Langkah 1, bagian 4.3). WASD / Shift / Space / mouse.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float walkSpeed = 3.0f;
        [SerializeField] private float sprintSpeed = 5.5f;
        [SerializeField] private float jumpHeight = 0.8f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float mouseSensitivity = 2.0f;
        [SerializeField] private float headBobAmount = 0.03f, headBobSpeed = 9f;

        /// <summary>Set by GameManager / telescope while UI or another view mode is active.</summary>
        public bool inputLocked;
        public bool lookLocked;
        public Transform CameraPivot => cameraPivot;

        private CharacterController _cc;
        private Vector3 _velocity;
        private float _pitch, _bob, _camBaseY;
        private Vector3 _spawnPos; private Quaternion _spawnRot;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _spawnPos = transform.position; _spawnRot = transform.rotation;
            if (cameraPivot) _camBaseY = cameraPivot.localPosition.y;
        }

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!inputLocked && !lookLocked)
            {
                float mx = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
                float my = Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
                transform.Rotate(0f, mx, 0f, Space.Self);
                _pitch = Mathf.Clamp(_pitch - my, -80f, 80f);
                if (cameraPivot) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }

            Vector2 move = inputLocked ? Vector2.zero : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (move.sqrMagnitude > 1f) move.Normalize();
            bool grounded = _cc.isGrounded;
            if (grounded && _velocity.y < 0f) _velocity.y = -2f;
            bool sprint = !inputLocked && Input.GetKey(KeyCode.LeftShift);
            Vector3 wish = (transform.right * move.x + transform.forward * move.y) * (sprint ? sprintSpeed : walkSpeed);
            _velocity.x = wish.x; _velocity.z = wish.z;
            if (!inputLocked && grounded && Input.GetKeyDown(KeyCode.Space)) _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            _velocity.y += gravity * dt;
            _cc.Move(_velocity * dt);

            if (cameraPivot)
            {
                float planar = new Vector2(_cc.velocity.x, _cc.velocity.z).magnitude;
                _bob = grounded && planar > 0.5f ? _bob + dt * headBobSpeed * (sprint ? 1.4f : 1f) : Mathf.Lerp(_bob, 0f, dt * 4f);
                var p = cameraPivot.localPosition;
                p.y = _camBaseY + Mathf.Sin(_bob) * headBobAmount * Mathf.Clamp01(planar / walkSpeed);
                cameraPivot.localPosition = p;
            }

            if (transform.position.y < -25f) Respawn();   // fell off an island
        }

        public void Respawn() => Teleport(_spawnPos, _spawnRot);

        public void Teleport(Vector3 pos, Quaternion rot, float pitch = 0f)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rot.eulerAngles.y, 0f));
            _velocity = Vector3.zero; _pitch = pitch;
            if (cameraPivot) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            _cc.enabled = true;
        }
    }
}
