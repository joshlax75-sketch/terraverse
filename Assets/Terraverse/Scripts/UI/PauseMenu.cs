using Terraverse.Player;
using Terraverse.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Terraverse.UI
{
    /// <summary>
    /// Pause menu: Resume / Settings / Quit, usable on a stick.
    /// </summary>
    /// <remarks>
    /// Mostly wiring rather than new systems. <see cref="GameSettings"/> has
    /// handled sensitivity, invert-Y and subtitles since M0, and the Pause
    /// action has been bound to Escape and Start just as long. Neither was
    /// reachable by a player until this existed.
    ///
    /// Pausing disables <see cref="PlayerCharacter"/> and
    /// <see cref="ThirdPersonCamera"/> rather than relying on Time.timeScale
    /// alone. Zero timescale stops movement, because movement is scaled by
    /// deltaTime -- but the camera reads RAW mouse delta, so it would keep
    /// turning behind the menu. Disabling the camera component also releases
    /// the cursor through its own OnDisable, and re-locks it on resume, so
    /// cursor handling stays in one place instead of being duplicated here.
    /// </remarks>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(100)]
    public class PauseMenu : MonoBehaviour
    {
        private const string ClosedClass = "is-closed";

        [Tooltip("Assign Assets/Terraverse/Input/Terraverse.inputactions.")]
        [SerializeField] private InputActionAsset inputActions;

        [Tooltip("Leave empty to find them in the scene.")]
        [SerializeField] private PlayerCharacter player;
        [SerializeField] private ThirdPersonCamera cameraRig;

        public bool IsOpen { get; private set; }

        private InputAction _pauseAction;

        // Two different roots, and conflating them is what made this menu
        // invisible the first time round. _documentRoot is the UIDocument's own
        // root; _menuRoot is the "pause-root" element authored in the UXML.
        // Toggling the document root leaves the UXML element's own is-closed
        // class untouched, so the menu opens perfectly and shows nothing.
        private VisualElement _documentRoot;
        private VisualElement _menuRoot;
        private VisualElement _mainButtons;
        private VisualElement _settingsPanel;
        private Button _resumeButton;
        private Button _settingsButton;

        private void OnEnable()
        {
            _documentRoot = GetComponent<UIDocument>().rootVisualElement;
            if (_documentRoot == null)
            {
                Debug.LogError("[Terraverse] Pause menu could not reach its UIDocument root.", this);
                enabled = false;
                return;
            }

            _menuRoot = _documentRoot.Q<VisualElement>("pause-root");
            if (_menuRoot == null)
            {
                Debug.LogError(
                    "[Terraverse] Pause menu found no 'pause-root' element in PauseMenu.uxml. " +
                    "Without it the menu can never be shown.", this);
                enabled = false;
                return;
            }

            _mainButtons = _documentRoot.Q<VisualElement>("main-buttons");
            _settingsPanel = _documentRoot.Q<VisualElement>("settings-panel");
            _resumeButton = _documentRoot.Q<Button>("resume");
            _settingsButton = _documentRoot.Q<Button>("settings");

            BindButton("resume", Close);
            BindButton("settings", ShowSettings);
            BindButton("settings-back", ShowMainButtons);
            BindButton("quit", Quit);

            BindSettings();

            if (player == null)
            {
                player = FindFirstObjectByType<PlayerCharacter>();
            }

            if (cameraRig == null)
            {
                cameraRig = FindFirstObjectByType<ThirdPersonCamera>();
            }

            _pauseAction = inputActions != null
                ? inputActions.FindActionMap("Player", throwIfNotFound: false)?.FindAction("Pause")
                : null;

            if (_pauseAction != null)
            {
                _pauseAction.performed += HandlePausePressed;
            }
            else
            {
                Debug.LogError(
                    "[Terraverse] Pause menu could not find the Player/Pause action. " +
                    "Assign Assets/Terraverse/Input/Terraverse.inputactions to its Input Actions field.",
                    this);
            }

            SetClosed(_menuRoot, true);
            IsOpen = false;
        }

        private void OnDisable()
        {
            if (_pauseAction != null)
            {
                _pauseAction.performed -= HandlePausePressed;
            }

            // Never leave the game frozen because this component went away.
            if (IsOpen)
            {
                Time.timeScale = 1f;
                IsOpen = false;
            }
        }

        // -------------------------------------------------------------------

        private void HandlePausePressed(InputAction.CallbackContext _)
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            Time.timeScale = 0f;

            SetPlayerActive(false);
            SetClosed(_menuRoot, false);
            ShowMainButtons();
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            Time.timeScale = 1f;

            SetClosed(_menuRoot, true);
            SetPlayerActive(true);

            // PlayerPrefs writes lazily; closing the menu is the natural commit
            // point, rather than hitting the disk on every slider tick.
            GameSettings.Save();
        }

        private void SetPlayerActive(bool active)
        {
            if (player != null)
            {
                player.enabled = active;
            }

            // Also releases and re-locks the cursor, via its own OnDisable/OnEnable.
            if (cameraRig != null)
            {
                cameraRig.enabled = active;
            }
        }

        private void ShowMainButtons()
        {
            SetClosed(_settingsPanel, true);
            SetClosed(_mainButtons, false);

            // Focus something immediately. A gamepad has no pointer, so a menu
            // that opens with nothing focused cannot be navigated at all until
            // the player happens to press a direction.
            _resumeButton?.Focus();
        }

        private void ShowSettings()
        {
            SeedSettings();
            SetClosed(_mainButtons, true);
            SetClosed(_settingsPanel, false);

            _settingsPanel?.Q<Slider>("mouse-sensitivity")?.Focus();
        }

        private static void Quit()
        {
            Time.timeScale = 1f;

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // -------------------------------------------------------------------

        private void BindButton(string elementName, System.Action callback)
        {
            var button = _documentRoot.Q<Button>(elementName);
            if (button != null)
            {
                button.clicked += callback;
            }
        }

        private void BindSettings()
        {
            var mouse = _documentRoot.Q<Slider>("mouse-sensitivity");
            if (mouse != null)
            {
                mouse.RegisterValueChangedCallback(evt => GameSettings.MouseSensitivity = evt.newValue);
            }

            var pad = _documentRoot.Q<Slider>("gamepad-sensitivity");
            if (pad != null)
            {
                pad.RegisterValueChangedCallback(evt => GameSettings.GamepadSensitivity = evt.newValue);
            }

            var invert = _documentRoot.Q<Toggle>("invert-y");
            if (invert != null)
            {
                invert.RegisterValueChangedCallback(evt => GameSettings.InvertLookY = evt.newValue);
            }

            var subtitles = _documentRoot.Q<Toggle>("subtitles");
            if (subtitles != null)
            {
                subtitles.RegisterValueChangedCallback(evt => GameSettings.SubtitlesEnabled = evt.newValue);
            }
        }

        /// <summary>Pull current values in before showing the panel.</summary>
        /// <remarks>
        /// SetValueWithoutNotify, or seeding would fire the change callbacks and
        /// write every setting straight back to PlayerPrefs on open.
        /// </remarks>
        private void SeedSettings()
        {
            _documentRoot.Q<Slider>("mouse-sensitivity")?.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            _documentRoot.Q<Slider>("gamepad-sensitivity")?.SetValueWithoutNotify(GameSettings.GamepadSensitivity);
            _documentRoot.Q<Toggle>("invert-y")?.SetValueWithoutNotify(GameSettings.InvertLookY);
            _documentRoot.Q<Toggle>("subtitles")?.SetValueWithoutNotify(GameSettings.SubtitlesEnabled);
        }

        private static void SetClosed(VisualElement element, bool closed)
        {
            if (element == null)
            {
                return;
            }

            if (closed)
            {
                element.AddToClassList(ClosedClass);
            }
            else
            {
                element.RemoveFromClassList(ClosedClass);
            }
        }
    }
}
