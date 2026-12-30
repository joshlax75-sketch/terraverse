using Terraverse.InputLayer;
using Terraverse.Save;
using Terraverse.Settings;
using UnityEngine;

namespace Terraverse.Core
{
    /// <summary>
    /// Single entry point that brings the persistent services up in a known
    /// order, then restores the player's save.
    /// </summary>
    /// <remarks>
    /// Put one of these in your starting scene. It creates the services it
    /// needs rather than requiring you to wire them up by hand, so a scene
    /// opened straight from the Project window still works -- which matters a
    /// lot when you are iterating on one corner of a large world.
    /// </remarks>
    [DefaultExecutionOrder(-100)]
    public class GameBootstrap : MonoBehaviour
    {
        [Tooltip("Restore the save on start. Turn off while iterating on a specific part of the map, " +
                 "or you will be teleported back to your last save every time you press Play.")]
        [SerializeField] private bool loadSaveOnStart = true;

        private void Awake()
        {
            EnsureService<SaveSystem>("Terraverse.SaveSystem");
            EnsureService<InputDeviceTracker>("Terraverse.InputDeviceTracker");

            GameSettings.Apply();
        }

        private async void Start()
        {
            if (!loadSaveOnStart || SaveSystem.Instance == null)
            {
                return;
            }

            await SaveSystem.Instance.LoadAsync();
        }

        private static void EnsureService<T>(string objectName) where T : Component
        {
            if (FindFirstObjectByType<T>() != null)
            {
                return;
            }

            var go = new GameObject(objectName);
            go.AddComponent<T>();
            DontDestroyOnLoad(go);
        }
    }
}
