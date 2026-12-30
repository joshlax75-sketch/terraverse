using Terraverse.Player;

namespace Terraverse.World
{
    /// <summary>
    /// Anything the player can walk up to and press Interact on.
    /// </summary>
    /// <remarks>
    /// Keep this interface small. Pickups, doors, NPCs and landmarks all
    /// implement it, and every member added here has to make sense for all of
    /// them.
    /// </remarks>
    public interface IInteractable
    {
        /// <summary>
        /// Short verb for the on-screen prompt, e.g. "Open" or "Rest".
        /// Keep it under about 16 characters so it survives translation into
        /// German without wrapping.
        /// </summary>
        string Prompt { get; }

        /// <summary>False to be skipped by the probe entirely (locked, already looted).</summary>
        bool CanInteract(PlayerCharacter player);

        void Interact(PlayerCharacter player);
    }
}
