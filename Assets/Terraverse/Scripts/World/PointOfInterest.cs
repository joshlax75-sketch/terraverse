using System;
using Terraverse.Player;
using Terraverse.Save;
using UnityEngine;

namespace Terraverse.World
{
    /// <summary>
    /// A landmark the player can find and rest at: the smallest unit of
    /// "there is something out there" that makes an open world worth walking
    /// across.
    /// </summary>
    /// <remarks>
    /// Discovery (walk near it) and interaction (press the button) are
    /// deliberately separate beats. Finding a place and using it are different
    /// moments and usually want different feedback.
    ///
    /// Requires a trigger collider for the discovery radius, plus a solid
    /// collider somewhere in the hierarchy for the interaction probe to hit.
    /// </remarks>
    [RequireComponent(typeof(SphereCollider))]
    public class PointOfInterest : MonoBehaviour, IInteractable
    {
        [Header("Identity")]
        [Tooltip("Stable ID used by the save file. Must never change once anyone has a save.")]
        [SerializeField] private string pointOfInterestId;

        [SerializeField] private string displayName = "Unnamed Landmark";
        [SerializeField] private string prompt = "Rest";

        [Header("Behaviour")]
        [Tooltip("Resting here writes a save. Landmarks make natural save points: the player chose to stop.")]
        [SerializeField] private bool savesOnInteract = true;

        public string Prompt => prompt;
        public string DisplayName => displayName;
        public string Id => pointOfInterestId;
        public bool IsDiscovered { get; private set; }

        public event Action<PointOfInterest> Discovered;

        private void Reset()
        {
            // Make the attached collider a discovery trigger by default, so a
            // freshly added component behaves sensibly without configuration.
            var sphere = GetComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 15f;
        }

        private void Start()
        {
            if (string.IsNullOrWhiteSpace(pointOfInterestId))
            {
                // Silent persistence failures are the worst kind -- invisible
                // until someone reloads a save hours later.
                Debug.LogWarning(
                    $"[Terraverse] Point of interest '{name}' has no ID; its discovery will not be saved.",
                    this);
            }

            // Restore discovery so a landmark found hours ago does not
            // re-announce itself on every scene load.
            RefreshFromSave();

            // ...but reading it once here is not enough. GameBootstrap kicks off
            // an ASYNC load, which awaits a file read and therefore has not
            // finished by the time this Start runs -- the save is still the
            // default empty one. Without this subscription every landmark
            // re-announces itself on load, which is the exact bug the line above
            // was meant to prevent.
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.LoadCompleted += HandleLoadCompleted;
            }
        }

        private void OnDestroy()
        {
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.LoadCompleted -= HandleLoadCompleted;
            }
        }

        private void HandleLoadCompleted(bool success)
        {
            if (success)
            {
                RefreshFromSave();
            }
        }

        private void RefreshFromSave()
        {
            if (SaveSystem.Instance != null)
            {
                IsDiscovered = SaveSystem.Instance.IsDiscovered(pointOfInterestId);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsDiscovered)
            {
                return;
            }

            if (other.GetComponentInParent<PlayerCharacter>() == null)
            {
                return;
            }

            IsDiscovered = true;
            SaveSystem.Instance?.MarkDiscovered(pointOfInterestId);
            Discovered?.Invoke(this);
        }

        public bool CanInteract(PlayerCharacter player) => player != null;

        public void Interact(PlayerCharacter player)
        {
            Debug.Log($"[Terraverse] Rested at '{displayName}'.");

            if (savesOnInteract)
            {
                SaveSystem.Instance?.RequestSave();
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            var sphere = GetComponent<SphereCollider>();
            if (sphere == null)
            {
                return;
            }

            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.35f);
            Gizmos.DrawWireSphere(transform.position + sphere.center, sphere.radius);
        }
#endif
    }
}
