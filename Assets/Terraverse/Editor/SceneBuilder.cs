using System.IO;
using Terraverse.Core;
using Terraverse.Player;
using Terraverse.UI;
using Terraverse.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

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

        private const string UxmlPath = "Assets/Terraverse/UI/HUD.uxml";
        private const string PauseUxmlPath = "Assets/Terraverse/UI/PauseMenu.uxml";
        private const string PanelSettingsPath = "Assets/Terraverse/UI/TerraversePanelSettings.asset";

        // Unity's own PanelSettingsCreator writes the runtime theme to exactly
        // this path, with exactly this one line. Matching it means the Create >
        // UI Toolkit > Panel Settings menu finds ours instead of making another.
        private const string ThemeFolder = "Assets/UI Toolkit/UnityThemes";
        private const string ThemePath = ThemeFolder + "/UnityDefaultRuntimeTheme.tss";
        private const string ThemeContent = "@import url(\"unity-theme://default\");";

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

            // Terrain first: everything else is positioned onto its surface.
            Terrain terrain = TerrainBuilder.CreateTerrainObject();

            Transform player = CreatePlayer(inputAsset);
            PlaceOnGround(terrain, player, 0f, 0f, 0.1f);

            CreatePointOfInterest(terrain);
            ConfigureCamera(inputAsset, player);
            CreateHud(player);
            CreateEventSystem();
            CreatePauseMenu(inputAsset);

            if (!Directory.Exists(SceneFolder))
            {
                Directory.CreateDirectory(SceneFolder);
                AssetDatabase.Refresh();
            }

            EditorSceneManager.SaveScene(scene, ScenePath);

            Debug.Log(
                $"[Terraverse] Built {ScenePath}. Press Play: WASD or left stick to move, " +
                "mouse or right stick to look, Space/A to jump, Shift/L3 to sprint, " +
                "E/X to interact at the landmark, Escape/Start to pause.");

            Debug.Log(
                "[Terraverse] Terrain is a generated base, not a finished world. " +
                "Sculpt it with the Terrain tools; Terraverse > Rebuild Terrain Asset " +
                "regenerates it from scratch and DISCARDS hand sculpting.");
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

        /// <summary>Drops a transform onto the terrain surface at an X/Z position.</summary>
        /// <remarks>
        /// The clearance is deliberate. The CharacterController's capsule starts
        /// at the transform origin, so spawning exactly on the surface leaves it
        /// fractionally embedded and the first frame resolves as a penetration
        /// push rather than a clean landing.
        /// </remarks>
        private static void PlaceOnGround(Terrain terrain, Transform target, float x, float z, float clearance)
        {
            target.position = new Vector3(x, TerrainBuilder.SampleGround(terrain, x, z) + clearance, z);
        }

        private static void CreatePointOfInterest(Terrain terrain)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Landmark";

            // On the central plateau, so the ground under it is level -- a slope
            // here would make the interaction probe's reach vary with approach.
            // Half a unit up, because the cube's origin is its centre.
            PlaceOnGround(terrain, cube.transform, 20f, 20f, 0.5f);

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

        private static void CreateHud(Transform player)
        {
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            if (uxml == null)
            {
                Debug.LogWarning($"[Terraverse] No UXML at {UxmlPath}; skipping the HUD.");
                return;
            }

            var go = new GameObject("HUD");
            var document = go.AddComponent<UIDocument>();
            document.visualTreeAsset = uxml;
            document.panelSettings = GetOrCreatePanelSettings();

            var hud = go.AddComponent<HeadsUpDisplay>();

            var so = new SerializedObject(hud);
            so.FindProperty("player").objectReferenceValue =
                player != null ? player.GetComponent<PlayerCharacter>() : null;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// UI Toolkit gets its navigation events from an EventSystem, so a menu
        /// without one cannot be driven by a stick or the arrow keys at all.
        /// </summary>
        /// <remarks>
        /// AssignDefaultActions() uses the Input System's own built-in UI
        /// bindings -- Navigate, Submit, Cancel, Point, Click. That keeps
        /// Terraverse.inputactions holding gameplay bindings only, instead of
        /// growing a UI map that nothing in this project would ever edit.
        /// </remarks>
        private static void CreateEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null)
            {
                return;
            }

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private static void CreatePauseMenu(InputActionAsset inputAsset)
        {
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(PauseUxmlPath);
            if (uxml == null)
            {
                Debug.LogWarning($"[Terraverse] No UXML at {PauseUxmlPath}; skipping the pause menu.");
                return;
            }

            var go = new GameObject("PauseMenu");
            var document = go.AddComponent<UIDocument>();
            document.visualTreeAsset = uxml;
            document.panelSettings = GetOrCreatePanelSettings();

            // Above the HUD, so the dimmed backdrop covers it.
            document.sortingOrder = 10f;

            var menu = go.AddComponent<Terraverse.UI.PauseMenu>();

            var so = new SerializedObject(menu);
            so.FindProperty("inputActions").objectReferenceValue = inputAsset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Reuses the project's PanelSettings if there is one, otherwise makes
        /// it -- along with the runtime theme it needs.
        /// </summary>
        /// <remarks>
        /// A PanelSettings without a theme renders text with no font. The theme
        /// is an ordinary text file, so it can be written here rather than
        /// created by hand through Create > UI Toolkit > Panel Settings.
        /// </remarks>
        private static PanelSettings GetOrCreatePanelSettings()
        {
            var existing = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (existing != null)
            {
                return existing;
            }

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = GetOrCreateRuntimeTheme();

            // Scale with the window instead of staying a fixed pixel size, so
            // the HUD does not shrink to nothing on a high-DPI display.
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);

            AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            AssetDatabase.SaveAssets();

            return settings;
        }

        private static ThemeStyleSheet GetOrCreateRuntimeTheme()
        {
            var existing = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (existing != null)
            {
                return existing;
            }

            Directory.CreateDirectory(ThemeFolder);
            File.WriteAllText(ThemePath, ThemeContent);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            return AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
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
