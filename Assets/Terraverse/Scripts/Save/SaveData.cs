using System;
using System.Collections.Generic;
using UnityEngine;

namespace Terraverse.Save
{
    /// <summary>
    /// Everything that persists between sessions.
    /// </summary>
    /// <remarks>
    /// Serialized with Unity's JsonUtility, which has two constraints worth
    /// knowing before you add fields:
    ///   - Only public fields (or [SerializeField] private ones) are written.
    ///   - Dictionary and HashSet are NOT supported. Use List instead, which is
    ///     why discovered points of interest are a List of string rather than
    ///     the HashSet it logically is.
    /// </remarks>
    [Serializable]
    public class SaveData
    {
        /// <summary>
        /// Bump whenever the shape below changes in a way an older save cannot
        /// satisfy. Versioning from the first commit costs nothing now; adding
        /// it after players have saves is a migration problem.
        /// </summary>
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;

        /// <summary>UTC, ISO-8601 round-trip format. Shown in the load menu.</summary>
        public string savedAtUtc = string.Empty;

        public string sceneName = string.Empty;

        public Vector3 playerPosition;

        /// <summary>Yaw only -- pitch is a camera concern, not a save concern.</summary>
        public float playerYaw;

        /// <summary>Stable IDs of discovered points of interest.</summary>
        public List<string> discoveredPointsOfInterest = new List<string>();

        /// <summary>Seconds of gameplay, excluding time spent paused.</summary>
        public float playtimeSeconds;

        /// <summary>
        /// False for saves this build cannot read. Migration for older but still
        /// supported versions belongs here, so there is exactly one place that
        /// decides what an old save means.
        /// </summary>
        public bool IsCompatible => version > 0 && version <= CurrentVersion;
    }
}
