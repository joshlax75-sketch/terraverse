using System.IO;
using Terraverse.Core;
using Terraverse.Player;
using Terraverse.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Terraverse.EditorTools
{
    /// <summary>
    /// Builds the playground scene from scratch, in code.
    /// </summary>
    /// <remarks>
    /// This exists because wiring a scene by dragging things in the Inspector is
    /// not reproducible. Delete the scene, run this, and it is back exactly as
    /// it was -- and the "exactly" is version controlled, reviewable and
    /// diffable, which a sequence of mouse gestures never is.
    ///
    /// Two ways to run it:
    ///   Editor : Terraverse > Build Playground Scene
    ///   Headless: Unity.exe -batchmode -quit -projectPath . \
    ///               -executeMethod Terraverse.EditorTools.SceneBuilder.BuildPlaygroundScene
    ///
    /// Headless only works when the project is NOT open in the Editor -- Unity
    /// holds a lock on it.
    ///
    /// Private [SerializeField] fields are assigned through SerializedObject.
    /// That is the supported route: it marks the scene dirty and respects the
    /// serialization system, where reflection would quietly not do either.
    /// </remarks>
    public static class SceneBuilder
    {
        private const string InputAssetPath = "Assets/Terraverse/Input/Terraverse.inputactions";
        private const string SceneFolder = "Assets/Scenes";
        private const string ScenePath = SceneFolder + "/Terraverse_Playground.unity";

        [MenuItem("Terraverse/Build Playground Scene")]
        public static void BuildPlaygroundScene()
        {
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            if (inputAsset == null)
            {
                Debug.LogError(
                    $"[Terraverse] No InputActionAsset at {InputAssetPath}. " +
                    "The scene would be built unplayable, so stopping here.");
                return;
            }

            var scene = EditorSceneManager.NewScene(
                NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            CreateBootstrap();
            Transform player = CreatePlayer(inputAsset);
            CreateGround();
            CreatePointOfInterest();
            ConfigureCamera(inputAsset, player);

            if (!Directory.Exists(SceneFolder))
            {
                Directory.CreateDirectory(SceneFolder);
                AssetDatabase.Refresh();
            }

            EditorSceneManager.SaveScene(scene, ScenePath);

            Debug.Log(
                $"[Terraverse] Built {ScenePath}. Press Play: WASD or left stick to move, " +
                "mouse or right stick to look, Space/A to jump, Shift/L3 to sprint, " +
                "E/X to interact at the landmark.");
        }

        // -------------------------------------------------------------------

        private static void CreateBootstrap()
        {
            var go = new GameObject("Bootstrap");
            go.AddComponent<GameBootstrap>();
        }

        private static Transform CreatePlayer(InputActionAsset inputAsset)
        {
            var go = new GameObject("Player");
            go.transform.position = new Vector3(0f, 0.1f, 0f);

            // Matches docs/SETUP.md 4.2. Radius 0.3 rather than Unity's default
            // 0.5 keeps the capsule clear of the camera's shoulder offset.
            var controller = go.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 1f, 0f);

            var player = go.AddComponent<PlayerCharacter>();

            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Visual";
            visual.transform.SetParent(go.transform, worldPositionStays: false);
            visual.transform.localPosition = new Vector3(0f, 1f, 0f);
            visual.transform.localScale = new Vector3(0.5f, 1f, 0.5f);

            // The primitive ships with its own collider. The CharacterController
            // is the player's collision; a second one just fights it and soaks
            // up probes meant for the world.
            Object.DestroyImmediate(visual.GetComponent<Collider>());

            var so = new SerializedObject(player);
            so.FindProperty("inputActions").objectReferenceValue = inputAsset;
            so.ApplyModifiedPropertiesWithoutUndo();

            return go.transform;
        }

        private static void CreateGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(10f, 1f, 10f);
        }

        private static void CreatePointOfInterest()
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Landmark";
            cube.transform.position = new Vector3(20f, 0.5f, 20f);

            // RequireComponent adds the SphereCollider, but Reset() only runs
            // when a component is added through the Inspector -- not from code.
            // So the discovery trigger is configured explicitly here.
            var poi = cube.AddComponent<PointOfInterest>();
            var sphere = cube.GetComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 15f;

            // The cube's own BoxCollider is what the interaction probe hits.
            // The trigger sphere is discovery only. Both are needed.
            var so = new SerializedObject(poi);
            so.FindProperty("pointOfInterestId").stringValue = "poi_first_landmark";
            so.FindProperty("displayName").stringValue = "First Landmark";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureCamera(InputActionAsset inputAsset, Transform player)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("[Terraverse] No MainCamera in the new scene; skipping camera setup.");
                return;
            }

            var rig = camera.gameObject.AddComponent<ThirdPersonCamera>();

            var so = new SerializedObject(rig);
            so.FindProperty("inputActions").objectReferenceValue = inputAsset;
            so.FindProperty("target").objectReferenceValue = player;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
