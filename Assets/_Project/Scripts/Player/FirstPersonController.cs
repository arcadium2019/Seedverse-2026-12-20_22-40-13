using Seedverse.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seedverse.Player
{
    /// <summary>Déplacement FPS. Les touches suivent la position physique : ZQSD en AZERTY, WASD en QWERTY.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        public Transform cameraPivot;
        public float walkSpeed = 5f;
        public float sprintSpeed = 8.5f;
        public float jumpHeight = 1.2f;
        public float gravity = -20f;
        public float mouseSensitivity = 0.12f;
        [Tooltip("En dessous de cette hauteur, le joueur revient au point de départ.")]
        public float killY = -25f;

        CharacterController _controller;
        float _pitch;
        float _verticalVelocity;
        Vector3 _spawnPoint;

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (cameraPivot == null && Camera.main != null) cameraPivot = Camera.main.transform;
        }

        /// <summary>Multiplicateur de vitesse (faim ou fatigue = plus lent).</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        public Vector3 SpawnPoint => _spawnPoint;
        public float Yaw => transform.eulerAngles.y;

        public void SetSpawn(Vector3 position)
        {
            _spawnPoint = position;
            Teleport(position);
        }

        /// <summary>Change le point de réapparition sans déplacer le joueur (ex : un lit).</summary>
        public void SetSpawnPoint(Vector3 position) => _spawnPoint = position;

        public void RespawnAtSpawn() => Teleport(_spawnPoint);

        public void Teleport(Vector3 position, float? yaw = null)
        {
            if (_controller == null) _controller = GetComponent<CharacterController>();
            _controller.enabled = false;
            transform.position = position;
            if (yaw.HasValue) transform.rotation = Quaternion.Euler(0f, yaw.Value, 0f);
            _controller.enabled = true;
            _verticalVelocity = 0;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            UIState.KeepCursorLocked();
            bool locked = Cursor.lockState == CursorLockMode.Locked && !UIState.AnyOpen;
            if (kb.escapeKey.wasPressedThisFrame && !UIState.AnyOpen && Time.frameCount > UIState.RelockUntilFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (locked)
            {
                Vector2 look = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(0f, look.x, 0f);
                _pitch = Mathf.Clamp(_pitch - look.y, -85f, 85f);
                if (cameraPivot) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }

            Vector2 input = Vector2.zero;
            if (!UIState.AnyOpen) // pas de déplacement quand un menu est ouvert
            {
                if (kb.wKey.isPressed) input.y += 1;
                if (kb.sKey.isPressed) input.y -= 1;
                if (kb.dKey.isPressed) input.x += 1;
                if (kb.aKey.isPressed) input.x -= 1;
            }
            input = Vector2.ClampMagnitude(input, 1f);

            float speed = (kb.leftShiftKey.isPressed ? sprintSpeed : walkSpeed) * SpeedMultiplier;
            Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;

            if (_controller.isGrounded)
            {
                _verticalVelocity = -2f;
                if (kb.spaceKey.wasPressedThisFrame && !UIState.AnyOpen) _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            _verticalVelocity += gravity * Time.deltaTime;
            move.y = _verticalVelocity;

            _controller.Move(move * Time.deltaTime);

            if (transform.position.y < killY) Teleport(_spawnPoint);
        }
    }
}
