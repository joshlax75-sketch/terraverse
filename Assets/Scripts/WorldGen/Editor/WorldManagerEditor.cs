using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProceduralWorld.EditorTools
{
    /// <summary>Preview and clear buttons for <see cref="WorldManager"/>.</summary>
    /// <remarks>
    /// Everything these buttons make is generated, so none of it should be
    /// saved into the scene file. The chunk container is created at runtime and
    /// cleared by ClearAll; the scene is marked dirty afterwards only so the
    /// editor does not claim there is nothing to save when the hierarchy has
    /// visibly changed.
    /// </remarks>
    [CustomEditor(typeof(WorldManager))]
    public sealed class WorldManagerEditor : Editor
    {
        private int _previewRadius = 2;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var manager = (WorldManager)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Edit Mode Tools", EditorStyles.boldLabel);

            _previewRadius = EditorGUILayout.IntSlider(
                new GUIContent("Preview Radius", "Chunks either side of the origin. 2 gives a 5x5 block."),
                _previewRadius, 0, 5);

            int count = (_previewRadius * 2 + 1) * (_previewRadius * 2 + 1);
            EditorGUILayout.HelpBox(
                $"Preview builds {count} chunks synchronously around the origin. " +
                "It will block the editor for a moment -- that is expected, since Update does not " +
                "run in Edit Mode to drain an async queue.",
                MessageType.None);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button($"Preview {count} Chunks", GUILayout.Height(26f)))
                {
                    manager.GeneratePreview(_previewRadius);
                    MarkDirty(manager);
                }

                if (GUILayout.Button("Clear Generated", GUILayout.Height(26f)))
                {
                    manager.ClearAll();
                    MarkDirty(manager);
                }
            }

            if (GUILayout.Button("Reseed and Preview"))
            {
                manager.Settings.seed = Random.Range(int.MinValue, int.MaxValue);
                manager.GeneratePreview(_previewRadius);
                MarkDirty(manager);
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Clear Generated before saving the scene. Chunks are rebuilt from the seed on Play, " +
                "so there is no reason to keep thousands of generated objects in the scene file.",
                MessageType.Info);
        }

        private static void MarkDirty(WorldManager manager)
        {
            EditorUtility.SetDirty(manager);

            if (!Application.isPlaying)
            {
                EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            }
        }
    }
}
