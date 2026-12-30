using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Terraverse.InputLayer
{
    public enum ActiveInputDevice
    {
        KeyboardMouse,
        Gamepad
    }

    /// <summary>
    /// Tracks whether the player is currently on gamepad or keyboard+mouse and
    /// raises an event when that flips.
    /// </summary>
    /// <remarks>
    /// The question this answers is "is the player holding a controller", not
    /// "what platform is this". A PC player can pick up a pad mid-session and
    /// expects the button prompts to follow them. Anything drawing a prompt
    /// glyph should subscribe here.
    /// </remarks>
    public class InputDeviceTracker : MonoBehaviour
    {
        public static InputDeviceTracker Instance { get; private set; }

        public ActiveInputDevice Current { get; private set; } = ActiveInputDevice.KeyboardMouse;
        public bool IsGamepad => Current == ActiveInputDevice.Gamepad;

        public event Action<ActiveInputDevice> DeviceChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            InputSystem.onActionChange += HandleActionChange;
        }

        private void OnDisable()
        {
            InputSystem.onActionChange -= HandleActionChange;
        }

        private void HandleActionChange(object obj, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed)
            {
                return;
            }

            if (obj is not InputAction action)
            {
                return;
            }

            var device = action.activeControl?.device;
            if (device == null)
            {
                return;
            }

            SetDevice(device is Gamepad ? ActiveInputDevice.Gamepad : ActiveInputDevice.KeyboardMouse);
        }

        private void SetDevice(ActiveInputDevice device)
        {
            if (device == Current)
            {
                return;
            }

            Current = device;
            DeviceChanged?.Invoke(device);
        }
    }
}
