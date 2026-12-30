using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProceduralWorld.EditorTools
{
    /// <summary>
    /// Creates and tunes the eight default biomes.
    /// </summary>
    /// <remarks>
    /// The ranges below are a partition of a 3D space (elevation x moisture x
    /// temperature), not a priority list. They are deliberately allowed to
    /// overlap at the edges -- BiomeSelector resolves an overlap by preferring
    /// the tighter box, so a specific claim like Volcanic beats a broad one like
    /// Grassland without either needing to know the other exists.
    ///
    /// Temperature is reduced with altitude by WorldSettings.altitudeCooling, so
    /// the high-elevation biomes are tuned against COOLED temperature, not raw
    /// noise. That is why Volcanic's minimum is well below 0.75 despite being
    /// the hot biome: at elevation 0.7 the cooling has already taken roughly
    /// 0.16 off the top.
    /// </remarks>
    public static class BiomeDefaultsCreator
    {
        private const string BiomeFolder = "Assets/Scripts/WorldGen/Biomes";

        [MenuItem("Tools/WorldGen/Create 8 Default Biomes")]
        public static void CreateDefaults()
        {
            List<BiomeData> created = CreateAll();

            int assigned = AssignToSceneManager(created);

            Debug.Log(
                $"[WorldGen] Created or updated 8 biomes in {BiomeFolder}. " +
                (assigned > 0
                    ? "Assigned them to the WorldManager in the open scene."
                    : "No WorldManager in the open scene -- drag them onto one yourself."));

            Selection.objects = created.ConvertAll(b => (Object)b).ToArray();
        }

        /// <summary>Returns the eight biomes, creating them if they are absent.</summary>
        /// <remarks>
        /// So that SceneBuilder can assemble a working scene from nothing,
        /// rather than producing one that silently generates magenta terrain
        /// because a menu item was never run.
        /// </remarks>
        public static BiomeData[] LoadOrCreate()
        {
            if (!Directory.Exists(BiomeFolder) ||
                AssetDatabase.FindAssets("t:BiomeData", new[] { BiomeFolder }).Length == 0)
            {
                return CreateAll().ToArray();
            }

            string[] guids = AssetDatabase.FindAssets("t:BiomeData", new[] { BiomeFolder });
            var loaded = new List<BiomeData>(guids.Length);

            foreach (string guid in guids)
            {
                var asset = AssetDatabase.LoadAssetAtPath<BiomeData>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null)
                {
                    loaded.Add(asset);
                }
            }

            // By path, so the numbered filenames keep the ocean-to-peaks order.
            loaded.Sort((a, b) => string.CompareOrdinal(
                AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));

            return loaded.ToArray();
        }

        private static List<BiomeData> CreateAll()
        {
            Directory.CreateDirectory(BiomeFolder);

            var created = new List<BiomeData>
            {
                Build("01_DeepOcean", Configure_DeepOcean),
                Build("02_BeachCoast", Configure_Beach),
                Build("03_SwampMarsh", Configure_Swamp),
                Build("04_GrasslandPlains", Configure_Grassland),
                Build("05_TemperateForest", Configure_Forest),
                Build("06_DesertDunes", Configure_Desert),
                Build("07_VolcanicLavaLands", Configure_Volcanic),
                Build("08_CloudHighlands", Configure_CloudHighlands),
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return created;
        }

        private static BiomeData Build(string fileName, System.Action<BiomeData> configure)
        {
            string path = $"{BiomeFolder}/{fileName}.asset";

            // Reuse the existing asset if there is one. Deleting and recreating
            // would mint a new GUID and silently empty the biome list of any
            // WorldManager already referencing it.
            var asset = AssetDatabase.LoadAssetAtPath<BiomeData>(path);
            bool isNew = asset == null;

            if (isNew)
            {
                asset = ScriptableObject.CreateInstance<BiomeData>();
            }

            asset.props = new List<BiomePropEntry>();
            configure(asset);

            if (isNew)
            {
                AssetDatabase.CreateAsset(asset, path);
            }
            else
            {
                EditorUtility.SetDirty(asset);
            }

            return asset;
        }

        // -------------------------------------------------------------------

        private static void Configure_DeepOcean(BiomeData b)
        {
            b.biomeName = "Deep Ocean";
            b.vertexColor = new Color(0.055f, 0.145f, 0.325f);
            b.secondaryAccentColor = new Color(0.09f, 0.22f, 0.43f);
            b.accentCoverage = 0.12f;
            b.accentPatternScale = 60f;
            b.minElevation = 0f; b.maxElevation = 0.30f;
            b.minMoisture = 0f; b.maxMoisture = 1f;
            b.minTemperature = 0f; b.maxTemperature = 1f;
            // Exaggerated downwards, so the sea floor drops away instead of
            // sitting as a flat plate just under the surface.
            b.terrainHeightScaleModifier = 1.35f;
            b.propDensity = 0f;
        }

        private static void Configure_Beach(BiomeData b)
        {
            b.biomeName = "Beach / Coast";
            b.vertexColor = new Color(0.855f, 0.790f, 0.575f);
            b.secondaryAccentColor = new Color(0.74f, 0.68f, 0.50f);
            b.accentCoverage = 0.10f;
            b.accentPatternScale = 24f;
            b.minElevation = 0.30f; b.maxElevation = 0.385f;
            b.minMoisture = 0f; b.maxMoisture = 1f;
            b.minTemperature = 0f; b.maxTemperature = 1f;
            // Near flat: a shoreline that undulates does not read as a shoreline.
            b.terrainHeightScaleModifier = 0.35f;
            b.propDensity = 0.12f;
            b.props.Add(Prop(PlaceholderStyle.Boulder, 1f, 0.4f, 0.8f, true, -0.1f, new Color(0.66f, 0.62f, 0.52f)));
        }

        private static void Configure_Swamp(BiomeData b)
        {
            b.biomeName = "Swamp / Marsh";
            b.vertexColor = new Color(0.215f, 0.275f, 0.165f);
            b.secondaryAccentColor = new Color(0.255f, 0.205f, 0.135f);
            b.accentCoverage = 0.30f;
            b.accentPatternScale = 22f;
            b.secondaryAccentIsEmissive = false;
            b.minElevation = 0.385f; b.maxElevation = 0.50f;
            b.minMoisture = 0.62f; b.maxMoisture = 1f;
            b.minTemperature = 0.40f; b.maxTemperature = 1f;
            b.terrainHeightScaleModifier = 0.30f;
            b.propDensity = 2.4f;
            b.props.Add(Prop(PlaceholderStyle.CrookedWillow, 1.0f, 0.8f, 1.4f, false, -0.15f, new Color(0.22f, 0.29f, 0.16f)));
            b.props.Add(Prop(PlaceholderStyle.ReedCluster, 1.6f, 0.7f, 1.3f, true, -0.05f, new Color(0.44f, 0.47f, 0.23f)));
            b.props.Add(Prop(PlaceholderStyle.MossyRock, 0.7f, 0.5f, 1.0f, true, -0.12f, new Color(0.27f, 0.33f, 0.22f)));
        }

        private static void Configure_Grassland(BiomeData b)
        {
            b.biomeName = "Grassland / Plains";
            b.vertexColor = new Color(0.355f, 0.555f, 0.240f);
            b.secondaryAccentColor = new Color(0.44f, 0.60f, 0.28f);
            b.accentCoverage = 0.14f;
            b.accentPatternScale = 30f;
            b.minElevation = 0.385f; b.maxElevation = 0.62f;
            b.minMoisture = 0.26f; b.maxMoisture = 0.66f;
            b.minTemperature = 0.32f; b.maxTemperature = 0.78f;
            b.terrainHeightScaleModifier = 0.80f;
            b.propDensity = 0.75f;
            b.props.Add(Prop(PlaceholderStyle.BroadleafTree, 1.0f, 0.8f, 1.3f, false, -0.1f, new Color(0.25f, 0.47f, 0.21f)));
            b.props.Add(Prop(PlaceholderStyle.Bush, 1.4f, 0.5f, 0.9f, false, -0.08f, new Color(0.31f, 0.48f, 0.23f)));
            b.props.Add(Prop(PlaceholderStyle.Boulder, 0.5f, 0.4f, 0.9f, true, -0.15f, new Color(0.45f, 0.45f, 0.47f)));
        }

        private static void Configure_Forest(BiomeData b)
        {
            b.biomeName = "Temperate Forest";
            b.vertexColor = new Color(0.185f, 0.395f, 0.215f);
            b.secondaryAccentColor = new Color(0.24f, 0.45f, 0.26f);
            b.accentCoverage = 0.16f;
            b.accentPatternScale = 26f;
            b.minElevation = 0.42f; b.maxElevation = 0.70f;
            b.minMoisture = 0.60f; b.maxMoisture = 1f;
            b.minTemperature = 0.25f; b.maxTemperature = 0.62f;
            b.terrainHeightScaleModifier = 1.0f;
            b.propDensity = 3.2f;
            b.props.Add(Prop(PlaceholderStyle.ConiferTree, 1.8f, 0.8f, 1.45f, false, -0.15f, new Color(0.15f, 0.34f, 0.19f)));
            b.props.Add(Prop(PlaceholderStyle.BroadleafTree, 1.0f, 0.75f, 1.2f, false, -0.12f, new Color(0.22f, 0.44f, 0.20f)));
            b.props.Add(Prop(PlaceholderStyle.Bush, 0.9f, 0.45f, 0.85f, false, -0.08f, new Color(0.26f, 0.42f, 0.22f)));
        }

        private static void Configure_Desert(BiomeData b)
        {
            b.biomeName = "Desert / Dunes";
            b.vertexColor = new Color(0.865f, 0.725f, 0.425f);
            b.secondaryAccentColor = new Color(0.745f, 0.545f, 0.315f);
            b.accentCoverage = 0.18f;
            b.accentPatternScale = 34f;
            b.minElevation = 0.36f; b.maxElevation = 0.60f;
            b.minMoisture = 0f; b.maxMoisture = 0.30f;
            b.minTemperature = 0.55f; b.maxTemperature = 1f;
            // Below 1 so dunes roll rather than spike.
            b.terrainHeightScaleModifier = 0.70f;
            b.propDensity = 0.35f;
            b.props.Add(Prop(PlaceholderStyle.Cactus, 1.0f, 0.7f, 1.2f, false, -0.1f, new Color(0.29f, 0.51f, 0.29f)));
            b.props.Add(Prop(PlaceholderStyle.SandstoneRock, 1.2f, 0.5f, 1.3f, true, -0.15f, new Color(0.73f, 0.56f, 0.35f)));
        }

        private static void Configure_Volcanic(BiomeData b)
        {
            b.biomeName = "Volcanic / Lava Lands";
            b.vertexColor = new Color(0.115f, 0.105f, 0.120f);
            b.secondaryAccentColor = new Color(1.0f, 0.345f, 0.055f);

            // The spec's headline effect. secondaryAccentIsEmissive routes the
            // accent colour into UV0.x in the mesh, and the shader multiplies it
            // past 1 so Bloom produces a halo rather than just a bright triangle.
            b.secondaryAccentIsEmissive = true;
            b.emissiveIntensity = 3.5f;

            // Tight, winding veins rather than broad patches.
            b.accentCoverage = 0.22f;
            b.accentPatternScale = 14f;

            b.minElevation = 0.58f; b.maxElevation = 0.82f;
            b.minMoisture = 0f; b.maxMoisture = 0.34f;
            b.minTemperature = 0.52f; b.maxTemperature = 1f;
            b.terrainHeightScaleModifier = 1.55f;
            b.propDensity = 1.1f;
            b.props.Add(Prop(PlaceholderStyle.ObsidianSpike, 1.5f, 0.6f, 1.5f, false, -0.2f, new Color(0.10f, 0.09f, 0.11f)));
            b.props.Add(Prop(PlaceholderStyle.MagmaVent, 0.8f, 0.6f, 1.1f, true, -0.1f, new Color(1.0f, 0.38f, 0.08f)));
        }

        private static void Configure_CloudHighlands(BiomeData b)
        {
            b.biomeName = "Cloud Highlands / Sky Peaks";
            b.vertexColor = new Color(0.925f, 0.950f, 1.0f);
            b.secondaryAccentColor = new Color(0.72f, 0.86f, 1.0f);

            // A soft glow rather than lava's blaze -- enough for Bloom to catch
            // at the peaks without washing the whole biome out.
            b.secondaryAccentIsEmissive = true;
            b.emissiveIntensity = 1.2f;
            b.accentCoverage = 0.16f;
            b.accentPatternScale = 28f;

            b.minElevation = 0.76f; b.maxElevation = 1f;
            b.minMoisture = 0.42f; b.maxMoisture = 1f;
            b.minTemperature = 0f; b.maxTemperature = 0.42f;
            b.terrainHeightScaleModifier = 1.95f;
            b.propDensity = 0.9f;
            // Positive offset: cloud puffs hover above the peaks.
            b.props.Add(Prop(PlaceholderStyle.CloudPuff, 1.3f, 0.8f, 1.6f, false, 2.4f, new Color(0.97f, 0.98f, 1.0f)));
            b.props.Add(Prop(PlaceholderStyle.SkyCrystal, 0.9f, 0.7f, 1.3f, true, -0.1f, new Color(0.68f, 0.86f, 1.0f)));
        }

        // -------------------------------------------------------------------

        private static BiomePropEntry Prop(
            PlaceholderStyle style, float weight, float minScale, float maxScale,
            bool alignToNormal, float verticalOffset, Color tint)
        {
            return new BiomePropEntry
            {
                prefab = null,
                densityWeight = weight,
                scaleRange = new Vector2(minScale, maxScale),
                alignToSurfaceNormal = alignToNormal,
                verticalOffset = verticalOffset,
                placeholderStyle = style,
                placeholderColor = tint,
            };
        }

        /// <summary>
        /// Assigns the biomes to a WorldManager in the open scene, if there is one.
        /// </summary>
        /// <remarks>
        /// Through SerializedProperty rather than the field directly, so the
        /// change is recorded as a scene modification and actually survives a
        /// save. Assigning a private serialized field from an editor script any
        /// other way looks like it worked and is gone after a domain reload.
        /// </remarks>
        private static int AssignToSceneManager(List<BiomeData> biomes)
        {
            WorldManager manager = Object.FindFirstObjectByType<WorldManager>();
            if (manager == null)
            {
                return 0;
            }

            var so = new SerializedObject(manager);
            SerializedProperty array = so.FindProperty("biomes");
            array.arraySize = biomes.Count;

            for (int i = 0; i < biomes.Count; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = biomes[i];
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(manager);
            return biomes.Count;
        }
    }
}
