using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Terraverse.Save
{
    /// <summary>
    /// The only thing in the project that persists anything.
    /// </summary>
    /// <remarks>
    /// Three rules it exists to enforce:
    ///
    ///  1. Writes never block the main thread. A synchronous File.WriteAllText
    ///     on a slow drive is a visible frame hitch.
    ///
    ///  2. Writes are atomic. We write to a temp file and then swap it into
    ///     place, so a crash or power cut mid-write leaves the previous save
    ///     intact rather than a half-written file. Losing hours of progress to
    ///     a truncated save is the kind of bug players never forgive.
    ///
    ///  3. Only one write is in flight at a time. A second request while one is
    ///     running is queued and coalesced -- saving the latest state once is
    ///     the correct behaviour anyway.
    /// </remarks>
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }

        [Header("Autosave")]
        [Tooltip("Seconds between autosaves. Set to 0 to disable.")]
        [SerializeField] private float autosaveIntervalSeconds = 180f;

        /// <summary>Fires true when a write starts, false when it finishes. Drive the saving indicator from this.</summary>
        public event Action<bool> SaveActivityChanged;

        public event Action<bool> SaveCompleted;
        public event Action<bool> LoadCompleted;

        public SaveData Current { get; private set; } = new SaveData();
        public bool IsSaving { get; private set; }

        private string SavePath => Path.Combine(Application.persistentDataPath, "terraverse.save.json");
        private string TempPath => SavePath + ".tmp";

        private bool _savePending;
        private float _autosaveTimer;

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

        private void Update()
        {
            // Playtime accrues regardless of the autosave setting. It used to sit
            // below the early return, so turning autosave off (a normal thing to
            // do while iterating) silently froze the playtime counter.
            Current.playtimeSeconds += Time.deltaTime;

            if (autosaveIntervalSeconds <= 0f)
            {
                return;
            }

            _autosaveTimer += Time.deltaTime;

            if (_autosaveTimer >= autosaveIntervalSeconds)
            {
                _autosaveTimer = 0f;
                RequestSave();
            }
        }

        // -------------------------------------------------------------------
        // Saving
        // -------------------------------------------------------------------

        /// <summary>Gathers world state and writes it. Safe to call at any time.</summary>
        public void RequestSave()
        {
            if (IsSaving)
            {
                // Queue depth of one: coalescing several pending saves into the
                // newest world state is what we want, not a backlog.
                _savePending = true;
                return;
            }

            _ = SaveAsync();
        }

        private async Task SaveAsync()
        {
            IsSaving = true;
            SaveActivityChanged?.Invoke(true);

            bool success = false;

            try
            {
                GatherState();
                string json = JsonUtility.ToJson(Current, prettyPrint: true);

                // Unity normally creates persistentDataPath for us, but a missing
                // directory turns into a DirectoryNotFoundException on the very
                // first save, which is a miserable thing to debug. This is free.
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));

                // Write to a temp file first, then swap it in. The swap is
                // atomic, so there is never a moment where the real save file
                // exists but is only half written.
                await File.WriteAllTextAsync(TempPath, json);

                if (File.Exists(SavePath))
                {
                    File.Replace(TempPath, SavePath, destinationBackupFileName: null);
                }
                else
                {
                    File.Move(TempPath, SavePath);
                }

                success = true;
                Debug.Log($"[Terraverse] Saved to {SavePath}");
            }
            catch (Exception e)
            {
                // Disk full, permissions, antivirus holding the file open.
                // Surface it rather than swallowing it -- a silent save failure
                // is worse than a loud one.
                Debug.LogError($"[Terraverse] Save FAILED: {e.Message}");
            }
            finally
            {
                IsSaving = false;
                SaveActivityChanged?.Invoke(false);
            }

            SaveCompleted?.Invoke(success);

            if (_savePending)
            {
                _savePending = false;
                RequestSave();
            }
        }

        private void GatherState()
        {
            Current.version = SaveData.CurrentVersion;
            Current.savedAtUtc = DateTime.UtcNow.ToString("o");
            Current.sceneName = SceneManager.GetActiveScene().name;

            var player = FindFirstObjectByType<Player.PlayerCharacter>();
            if (player != null)
            {
                Current.playerPosition = player.transform.position;
                Current.playerYaw = player.transform.eulerAngles.y;
            }

            // discoveredPointsOfInterest and playtimeSeconds accumulate live on
            // Current, so they are already correct here.
        }

        // -------------------------------------------------------------------
        // Loading
        // -------------------------------------------------------------------

        public bool SaveExists() => File.Exists(SavePath);

        public async Task<bool> LoadAsync()
        {
            if (!SaveExists())
            {
                Debug.Log("[Terraverse] No save file; starting fresh.");
                LoadCompleted?.Invoke(false);
                return false;
            }

            try
            {
                string json = await File.ReadAllTextAsync(SavePath);
                var loaded = JsonUtility.FromJson<SaveData>(json);

                if (loaded == null || !loaded.IsCompatible)
                {
                    // Refuse rather than half-apply. A save written by a newer
                    // build must not be partially read by an older one.
                    Debug.LogError($"[Terraverse] Save is version {loaded?.version}, " +
                                   $"this build supports up to {SaveData.CurrentVersion}. Refusing to load.");
                    LoadCompleted?.Invoke(false);
                    return false;
                }

                Current = loaded;
                ApplyState();

                Debug.Log($"[Terraverse] Loaded save from {loaded.savedAtUtc}");
                LoadCompleted?.Invoke(true);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Terraverse] Load FAILED: {e.Message}");
                LoadCompleted?.Invoke(false);
                return false;
            }
        }

        private void ApplyState()
        {
            var player = FindFirstObjectByType<Player.PlayerCharacter>();
            if (player != null)
            {
                player.Teleport(Current.playerPosition, Current.playerYaw);
            }
        }

        public void DeleteSave()
        {
            if (IsSaving)
            {
                Debug.LogWarning("[Terraverse] Refusing to delete a save while a write is in flight.");
                return;
            }

            if (File.Exists(SavePath))
            {
                File.Delete(SavePath);
            }

            Current = new SaveData();
        }

        // -------------------------------------------------------------------
        // World state helpers
        // -------------------------------------------------------------------

        public bool IsDiscovered(string pointOfInterestId)
        {
            return !string.IsNullOrEmpty(pointOfInterestId)
                   && Current.discoveredPointsOfInterest.Contains(pointOfInterestId);
        }

        public void MarkDiscovered(string pointOfInterestId)
        {
            if (string.IsNullOrEmpty(pointOfInterestId) || IsDiscovered(pointOfInterestId))
            {
                return;
            }

            Current.discoveredPointsOfInterest.Add(pointOfInterestId);
            Debug.Log($"[Terraverse] Discovered '{pointOfInterestId}'");
        }
    }
}
