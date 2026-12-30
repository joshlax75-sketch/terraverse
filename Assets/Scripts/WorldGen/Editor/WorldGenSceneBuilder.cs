using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProceduralWorld.EditorTools
{
    /// <summary>
    /// Builds a bare explorer scene for the world generator.
    /// </summary>
    /// <remarks>
    /// Deliberately NOT the game. No player, no save system, no HUD, no pause
    /// menu -- just a flying camera and the world. When the question is "does
    /// this biome read right" or "is the lava glowing", every one of those
    /// systems is noise, and a save file written by a terrain test is actively
    /// unhelpful.
    ///
    /// Terraverse > Build Playground Scene remains the game scene. This is the
    /// sandbox.
    /// </remarks>
    public static class WorldGenSceneBuilder
    {
        private const string SceneFolder = "Assets/Scenes";
        private const string ScenePath = SceneFolder + "/WorldGen_Explorer.unity";

        [MenuItem("Tools/WorldGen/Build Explorer Scene")]
        public static void BuildExplorerScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            BiomeData[] biomes = BiomeDefaultsCreator.LoadOrCreate();

            // Height is pure arithmetic over the noise, so the camera can be
            // placed on dry land before a single chunk has been generated.
            var settings = new WorldSettings();
            WorldParams p = settings.ToParams();
            var noise = new NoiseGenerator(p.Seed);
            BiomeSelector.Snapshot[] table = BiomeSelector.BuildTable(biomes);

            Vector3 ground = FindLand(p, noise, table, Vector3.zero, 1200f);

            Camera camera = ConfigureCamera(ground);
            ConfigureLight();

            GameObject world = CreateWorld(biomes, camera.transform);

            BloomSetup.EnsureGlobalVolume(BloomSetup.GetOrCreateProfile());
            BloomSetup.EnableCameraPostProcessing(camera);

            Directory.CreateDirectory(SceneFolder);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            Selection.activeGameObject = world;

            Debug.Log(
                $"[WorldGen] Built {ScenePath}. Press Play: WASD to move, Q/E down and up, " +
                "mouse to look, Shift to boost, Escape to release the cursor and click to take it back. " +
                $"Seed {p.Seed}; land found at {ground.x:F0}, {ground.z:F0}.", world);
        }

        private static Camera ConfigureCamera(Vector3 ground)
        {
            Camera camera = Camera.main;

            if (camera == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                camera = go.AddComponent<Camera>();
            }

            // Far plane well past the streaming radius, or chunks are generated
            // and then clipped away, which looks exactly like a generation bug.
            camera.farClipPlane = 2000f;
            camera.nearClipPlane = 0.3f;

            camera.transform.position = ground + new Vector3(0f, 18f, -30f);
            camera.transform.rotation = Quaternion.Euler(14f, 0f, 0f);

            if (camera.GetComponent<FreeRoamExplorer>() == null)
            {
                camera.gameObject.AddComponent<FreeRoamExplorer>();
            }

            return camera;
        }

        private static void ConfigureLight()
        {
            Light light = Object.FindFirstObjectByType<Light>();

            if (light == null)
            {
                var go = new GameObject("Directional Light");
                light = go.AddComponent<Light>();
            }

            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.96f, 0.89f);
            light.shadows = LightShadows.Soft;

            // A low sun rakes across the terrain. Flat shading only reads as
            // facets when the faces catch the light at different angles; a light
            // pointing straight down flattens the whole thing out.
            light.transform.rotation = Quaternion.Euler(38f, -41f, 0f);
        }

        private static GameObject CreateWorld(BiomeData[] biomes, Transform follow)
        {
            var go = new GameObject("WorldGen");

            var spawner = go.AddComponent<PropSpawner>();
            var manager = go.AddComponent<WorldManager>();

            var so = new SerializedObject(manager);

            SerializedProperty array = so.FindProperty("biomes");
            array.arraySize = biomes.Length;
            for (int i = 0; i < biomes.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = biomes[i];
            }

            so.FindProperty("playerTransform").objectReferenceValue = follow;
            so.FindProperty("propSpawner").objectReferenceValue = spawner;

            // A flying camera covers ground far faster than a player does, so
            // the sandbox streams a wider radius than the game scene.
            so.FindProperty("viewDistanceInChunks").intValue = 8;

            // Nothing collides with anything here, so colliders are pure cost.
            so.FindProperty("colliderDistanceInChunks").intValue = 0;

            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        private static Vector3 FindLand(
            WorldParams p, NoiseGenerator noise, BiomeSelector.Snapshot[] table, Vector3 near, float searchRadius)
        {
            for (float radius = 0f; radius <= searchRadius; radius += 20f)
            {
                int samples = radius <= 0f ? 1 : 24;

                for (int i = 0; i < samples; i++)
                {
                    float angle = i / (float)samples * Mathf.PI * 2f;
                    float x = near.x + Mathf.Cos(angle) * radius;
                    float z = near.z + Mathf.Sin(angle) * radius;

                    float height = ChunkMeshBuilder.SampleHeight(p, noise, table, x, z);
                    if (height >= 2f)
                    {
                        return new Vector3(x, height, z);
                    }
                }
            }

            return near;
        }
    }
}
