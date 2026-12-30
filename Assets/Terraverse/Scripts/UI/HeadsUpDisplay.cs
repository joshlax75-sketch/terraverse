using Terraverse.InputLayer;
using Terraverse.Player;
using Terraverse.Save;
using Terraverse.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Terraverse.UI
{
    /// <summary>
    /// Drives the three HUD readouts: stamina, interaction prompt, saving.
    /// </summary>
    /// <remarks>
    /// This class only listens. Every value it shows arrives as an event the
    /// gameplay code already raised -- <see cref="PlayerCharacter.StaminaChanged"/>,
    /// <see cref="PlayerCharacter.FocusChanged"/> and
    /// <see cref="SaveSystem.SaveActivityChanged"/>. Nothing here polls, and
    /// nothing in the gameplay layer knows a HUD exists.
    ///
    /// That is the point of the split: you can delete this component and the
    /// game still runs, or write a second HUD for a different screen size
    /// without touching a line of player code.
    ///
    /// The button glyph follows the device rather than the platform, which is
    /// what <see cref="InputDeviceTracker"/> was built for -- pick up a pad
    /// mid-session and the prompt changes from E to X on the next frame.
    /// </remarks>
    [RequireComponent(typeof(UIDocument))]
    // After UIDocument, which has no execution order of its own: rootVisualElement
    // is not built until its OnEnable has run.
    [DefaultExecutionOrder(100)]
    public class HeadsUpDisplay : MonoBehaviour
    {
        private const string HiddenClass = "is-hidden";

        [Tooltip("Leave empty to find the player in the scene.")]
        [SerializeField] private PlayerCharacter player;

        private VisualElement _prompt;
        private Label _promptButton;
        private Label _promptVerb;
        private VisualElement _staminaTrack;
        private VisualElement _staminaFill;
        private VisualElement _saving;

        private IInteractable _focus;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null)
            {
                Debug.LogError(
                    "[Terraverse] HUD could not reach the UIDocument's root. " +
                    "Check the UIDocument has a Source Asset and Panel Settings assigned.", this);
                enabled = false;
                return;
            }

            // The HUD must never absorb pointer input. The camera reads raw
            // mouse delta, and a pickable full-screen overlay would swallow it
            // -- the look control would simply stop working.
            root.pickingMode = PickingMode.Ignore;
            root.Query<VisualElement>().ForEach(element => element.pickingMode = PickingMode.Ignore);

            _saving = root.Q<VisualElement>("saving");
            _prompt = root.Q<VisualElement>("prompt");
            _promptButton = root.Q<Label>("prompt-button");
            _promptVerb = root.Q<Label>("prompt-verb");
            _staminaTrack = root.Q<VisualElement>("stamina-track");
            _staminaFill = root.Q<VisualElement>("stamina-fill");

            if (player == null)
            {
                player = FindFirstObjectByType<PlayerCharacter>();
            }

            if (player != null)
            {
                player.StaminaChanged += HandleStaminaChanged;
                player.FocusChanged += HandleFocusChanged;

                // Seed from current state. Events only fire on change, so a HUD
                // enabled mid-game would otherwise show nothing until something
                // happened to move.
                HandleStaminaChanged(player.Stamina, player.MaxStamina);
                HandleFocusChanged(player.Focus);
            }
            else
            {
                Debug.LogWarning(
                    "[Terraverse] HUD found no PlayerCharacter; stamina and prompt will stay hidden.",
                    this);
            }

            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.SaveActivityChanged += HandleSaveActivityChanged;
                HandleSaveActivityChanged(SaveSystem.Instance.IsSaving);
            }

            if (InputDeviceTracker.Instance != null)
            {
                InputDeviceTracker.Instance.DeviceChanged += HandleDeviceChanged;
            }
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.StaminaChanged -= HandleStaminaChanged;
                player.FocusChanged -= HandleFocusChanged;
            }

            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.SaveActivityChanged -= HandleSaveActivityChanged;
            }

            if (InputDeviceTracker.Instance != null)
            {
                InputDeviceTracker.Instance.DeviceChanged -= HandleDeviceChanged;
            }
        }

        // -------------------------------------------------------------------

        private void HandleStaminaChanged(float current, float max)
        {
            if (_staminaFill == null || _staminaTrack == null)
            {
                return;
            }

            float fraction = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            _staminaFill.style.width = Length.Percent(fraction * 100f);

            // Hide the bar once it is full. A permanently full meter is noise;
            // the player only needs it while it means something.
            SetHidden(_staminaTrack, current >= max - 0.01f);
        }

        private void HandleFocusChanged(IInteractable focus)
        {
            _focus = focus;

            if (_prompt == null)
            {
                return;
            }

            SetHidden(_prompt, focus == null);

            if (focus != null)
            {
                if (_promptVerb != null)
                {
                    _promptVerb.text = focus.Prompt;
                }

                RefreshGlyph();
            }
        }

        private void HandleSaveActivityChanged(bool isSaving)
        {
            SetHidden(_saving, !isSaving);
        }

        private void HandleDeviceChanged(ActiveInputDevice device)
        {
            RefreshGlyph();
        }

        // -------------------------------------------------------------------

        private void RefreshGlyph()
        {
            if (_promptButton == null)
            {
                return;
            }

            // Matches the bindings in Terraverse.inputactions: Interact is E on
            // the keyboard and buttonWest on a pad -- X on Xbox, Square on
            // PlayStation. A real glyph atlas replaces this later; a letter is
            // honest in the meantime.
            bool gamepad = InputDeviceTracker.Instance != null && InputDeviceTracker.Instance.IsGamepad;
            _promptButton.text = gamepad ? "X" : "E";
        }

        private static void SetHidden(VisualElement element, bool hidden)
        {
            if (element == null)
            {
                return;
            }

            if (hidden)
            {
                element.AddToClassList(HiddenClass);
            }
            else
            {
                element.RemoveFromClassList(HiddenClass);
            }
        }
    }
}
