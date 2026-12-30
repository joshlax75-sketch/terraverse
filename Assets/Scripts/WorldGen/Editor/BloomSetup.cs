using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ProceduralWorld.EditorTools
{
    /// <summary>
    /// Sets up Bloom, without which the emissive lava is bright but does not glow.
    /// </summary>
    /// <remarks>
    /// Three separate things all have to be true, and missing any one of them
    /// produces no error -- just lava that looks like flat orange paint:
    ///
    ///   1. A Volume carrying a Bloom override, in the scene.
    ///   2. Post-processing enabled on the CAMERA. A Volume alone does nothing;
    ///      this is the step people miss.
    ///   3. HDR on the pipeline asset, so emission above 1 survives to be found.
    ///
    /// A dedicated profile is created rather than editing the project's
    /// DefaultVolumeProfile. That one is shared by every scene and already
    /// carries the template's own overrides -- quietly adding to it would be a
    /// project-wide change made on the way past.
    ///
    /// The threshold is 1.0 on purpose. Below that, ordinary brightly-lit
    /// surfaces bloom too and the whole image goes soft; at 1.0 only genuinely
    /// HDR values glow, which here means exactly the emissive triangles.
    /// </remarks>
    public static class BloomSetup
    {
        private const string ProfileFolder = "Assets/Scripts/WorldGen";
        private const string ProfilePath = ProfileFolder + "/WorldGenVolume.asset";

        [MenuItem("Tools/WorldGen/Enable Bloom in Open Scene")]
        public static void EnableBloomMenu()
        {
            VolumeProfile profile = GetOrCreateProfile();
            Volume volume = EnsureGlobalVolume(profile);

            int cameras = 0;
            foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (EnableCameraPostProcessing(camera))
                {
                    cameras++;
                }
            }

            EditorUtility.SetDirty(volume);
            EditorSceneManager.MarkSceneDirty(volume.gameObject.scene);

            Debug.Log(
                $"[WorldGen] Bloom ready: profile at {ProfilePath}, a Global Volume in the scene, " +
                $"and post-processing enabled on {cameras} camera(s). " +
                "Emissive terrain should now glow rather than just being bright.", volume);
        }

        /// <summary>Creates the Bloom profile, or returns the existing one.</summary>
        public static VolumeProfile GetOrCreateProfile()
        {
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (existing != null)
            {
                EnsureBloom(existing);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
                return existing;
            }

            Directory.CreateDirectory(ProfileFolder);

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            EnsureBloom(profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void EnsureBloom(VolumeProfile profile)
        {
            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
            }

            // overrideState must be set on each parameter individually. A value
            // written without it is stored and then ignored, which is the single
            // most confusing thing about the Volume system.
            bloom.active = true;

            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.0f;

            bloom.intensity.overrideState = true;
            bloom.intensity.value = 1.2f;

            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.7f;

            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;
        }

        /// <summary>Adds a global Volume to the open scene if there is not one already.</summary>
        public static Volume EnsureGlobalVolume(VolumeProfile profile)
        {
            foreach (Volume candidate in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (candidate.isGlobal)
                {
                    candidate.sharedProfile = profile;
                    return candidate;
                }
            }

            var go = new GameObject("Global Volume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
            return volume;
        }

        /// <summary>Turns on post-processing for a camera. Returns false if it was already on.</summary>
        public static bool EnableCameraPostProcessing(Camera camera)
        {
            if (camera == null)
            {
                return false;
            }

            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            if (data == null || data.renderPostProcessing)
            {
                return false;
            }

            data.renderPostProcessing = true;
            EditorUtility.SetDirty(data);
            return true;
        }
    }
}
