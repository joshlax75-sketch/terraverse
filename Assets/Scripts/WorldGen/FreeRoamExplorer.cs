using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ProceduralWorld
{
    /// <summary>
    /// Free-flying WASD + mouse look camera, for travelling the world quickly.
    /// </summary>
    /// <remarks>
    /// Reads Keyboard.current and Mouse.current directly rather than going
    /// through an .inputactions asset. This project's Active Input Handling is
    /// "Input System Package (New)", which means the legacy UnityEngine.Input
    /// class COMPILES AND THEN THROWS at runtime -- so the obvious
    /// Input.GetAxis("Horizontal") version of this script would look correct in
    /// review and fail the moment you pressed Play.
    ///
    /// Direct device reads keep this self-contained: it does not need bindings
    /// added to Terraverse.inputactions, which stays gameplay-only.
    ///
    /// Mouse delta is NOT multiplied by deltaTime. A mouse reports movement
    /// since the last frame, so it is already frame-rate independent; scaling it
    /// again makes sensitivity depend on frame rate, which feels like input lag
    /// that comes and goes.
    /// </remarks>
    [AddComponentMenu("WorldGen/Free Roam Explorer")]
    public sealed class FreeRoamExplorer : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 24f;
        [SerializeField] private float boostMultiplier = 5f;
        [SerializeField] private float acceleration = 12f;

        [Header("Look")]
        [SerializeField] private float lookSensitivity = 0.12f;
        [SerializeField] private bool invertY = false;
        [Range(60f, 89f)] [SerializeField] private float pitchLimit = 87f;

        [Header("Cursor")]
        [Tooltip("Lock and hide the cursor while this is enabled.")]
        [SerializeField] private bool captureCursor = true;

        private float _yaw;
        private float _pitch;
        private Vector3 _velocity;

        private void OnEnable()
        {
            Vector3 euler = transform.eulerAngles;
            _yaw = euler.y;
            _pitch = NormalisePitch(euler.x);

            SetCursorCaptured(captureCursor);
        }

        private void OnDisable()
        {
            SetCursorCaptured(false);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (keyboard == null)
            {
                return;
            }

            HandleCursorToggle(keyboard, mouse);
            HandleLook(mouse);
            HandleMove(keyboard);
        }

        private void HandleCursorToggle(Keyboard keyboard, Mouse mouse)
        {
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                SetCursorCaptured(false);
                return;
            }

            // Click to get control back after Escape -- without this the only
            // way to resume looking is to toggle Play mode.
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && captureCursor)
            {
                SetCursorCaptured(true);
            }
        }

        private void HandleLook(Mouse mouse)
        {
            if (mouse == null || Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            Vector2 delta = mouse.delta.ReadValue();

            _yaw += delta.x * lookSensitivity;
            _pitch += (invertY ? delta.y : -delta.y) * lookSensitivity;
            _pitch = Mathf.Clamp(_pitch, -pitchLimit, pitchLimit);

            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        private void HandleMove(Keyboard keyboard)
        {
            var input = new Vector3(
                Axis(keyboard.dKey, keyboard.aKey),
                Axis(keyboard.eKey, keyboard.qKey),
                Axis(keyboard.wKey, keyboard.sKey));

            if (input.sqrMagnitude > 1f)
            {
                input.Normalize();
            }

            float speed = moveSpeed * (keyboard.leftShiftKey.isPressed ? boostMultiplier : 1f);

            // Horizontal movement follows the camera; vertical stays world-up,
            // so looking down does not drag you into the ground while flying.
            Vector3 target =
                (transform.right * input.x + transform.forward * input.z) * speed
                + Vector3.up * (input.y * speed);

            _velocity = Vector3.Lerp(_velocity, target, 1f - Mathf.Exp(-acceleration * Time.deltaTime));

            transform.position += _velocity * Time.deltaTime;
        }

        private static float Axis(ButtonControl positive, ButtonControl negative)
        {
            float value = 0f;
            if (positive != null && positive.isPressed) { value += 1f; }
            if (negative != null && negative.isPressed) { value -= 1f; }
            return value;
        }

        private void SetCursorCaptured(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        private static float NormalisePitch(float pitch)
        {
            return pitch > 180f ? pitch - 360f : pitch;
        }
    }
}
