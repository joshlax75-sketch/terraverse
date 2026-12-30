using UnityEngine;

namespace Terraverse.Settings
{
    /// <summary>
    /// Player-facing settings, persisted in PlayerPrefs.
    /// </summary>
    /// <remarks>
    /// PlayerPrefs is the right tool here specifically because these are small,
    /// per-machine preferences rather than game progress. Progress goes through
    /// SaveSystem; settings do not belong in the save file, or copying a save
    /// between machines would drag someone else's sensitivity along with it.
    /// </remarks>
    public static class GameSettings
    {
        private const string KeyMouseSensitivity = "tv.look.mouseSensitivity";
        private const string KeyGamepadSensitivity = "tv.look.gamepadSensitivity";
        private const string KeyInvertY = "tv.look.invertY";
        private const string KeySubtitles = "tv.a11y.subtitles";
        private const string KeyQuality = "tv.gfx.qualityLevel";

        private const float MinSensitivity = 0.05f;
        private const float MaxSensitivity = 5f;

        /// <summary>
        /// Scales raw mouse delta. Unrelated in units to the gamepad value
        /// below -- one scales a delta, the other scales a turn rate -- which
        /// is why they are two separate settings rather than one slider.
        /// </summary>
        public static float MouseSensitivity
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(KeyMouseSensitivity, 1f), MinSensitivity, MaxSensitivity);
            set => PlayerPrefs.SetFloat(KeyMouseSensitivity, Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
        }

        /// <summary>Scales degrees-per-second of stick look.</summary>
        public static float GamepadSensitivity
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(KeyGamepadSensitivity, 1f), MinSensitivity, MaxSensitivity);
            set => PlayerPrefs.SetFloat(KeyGamepadSensitivity, Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
        }

        public static bool InvertLookY
        {
            get => PlayerPrefs.GetInt(KeyInvertY, 0) == 1;
            set => PlayerPrefs.SetInt(KeyInvertY, value ? 1 : 0);
        }

        /// <summary>
        /// Cheap to honour now, expensive to retrofit once a dialogue system
        /// exists. Default on.
        /// </summary>
        public static bool SubtitlesEnabled
        {
            get => PlayerPrefs.GetInt(KeySubtitles, 1) == 1;
            set => PlayerPrefs.SetInt(KeySubtitles, value ? 1 : 0);
        }

        /// <summary>Index into Project Settings > Quality.</summary>
        public static int QualityLevel
        {
            get => PlayerPrefs.GetInt(KeyQuality, QualitySettings.GetQualityLevel());
            set
            {
                PlayerPrefs.SetInt(KeyQuality, value);
                QualitySettings.SetQualityLevel(value, applyExpensiveChanges: true);
            }
        }

        /// <summary>Call once at startup so saved graphics settings actually take effect.</summary>
        public static void Apply()
        {
            QualitySettings.SetQualityLevel(QualityLevel, applyExpensiveChanges: true);
        }

        /// <summary>PlayerPrefs writes lazily; call this when leaving the settings menu.</summary>
        public static void Save() => PlayerPrefs.Save();
    }
}
