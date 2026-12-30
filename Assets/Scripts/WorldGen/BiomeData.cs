using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProceduralWorld
{
    /// <summary>One prop that a biome can scatter, with its relative weight.</summary>
    [Serializable]
    public struct BiomePropEntry
    {
        [Tooltip("Leave empty to use the generated placeholder for this biome.")]
        public GameObject prefab;

        [Tooltip("Relative chance against the other entries in this biome. Not an absolute count.")]
        public float densityWeight;

        [Tooltip("Uniform scale is picked between these, seeded by position.")]
        public Vector2 scaleRange;

        [Tooltip("Tilt to match the slope. Wrong for trees, right for rocks and debris.")]
        public bool alignToSurfaceNormal;

        [Tooltip("Lifts the prop along its up axis. Negative sinks it in, which hides the seam at the base.")]
        public float verticalOffset;

        [Tooltip("Placeholder style used when no prefab is assigned.")]
        public PlaceholderStyle placeholderStyle;

        [Tooltip("Placeholder tint. Also the emissive colour when the style is a glowing one.")]
        public Color placeholderColor;
    }

    /// <summary>Shapes the generated stand-in props use until real art exists.</summary>
    public enum PlaceholderStyle
    {
        ConiferTree,
        BroadleafTree,
        CrookedWillow,
        ReedCluster,
        Boulder,
        MossyRock,
        Cactus,
        SandstoneRock,
        ObsidianSpike,
        MagmaVent,
        CloudPuff,
        SkyCrystal,
        Bush
    }

    /// <summary>
    /// A biome: how its ground looks, where in elevation/moisture/temperature
    /// space it lives, and what it scatters.
    /// </summary>
    /// <remarks>
    /// The three ranges are a box in a 3D parameter space, not a priority list.
    /// Biomes whose boxes overlap are genuinely ambiguous, and
    /// <see cref="BiomeSelector"/> resolves that by distance to the box centre
    /// rather than by declaration order -- so reordering the assets cannot
    /// silently change the world.
    ///
    /// Every value here is read on a worker thread during mesh building, which
    /// is why <see cref="BiomeSelector.Snapshot"/> exists. Do not reach for a
    /// ScriptableObject from the mesh builder directly.
    /// </remarks>
    [CreateAssetMenu(menuName = "WorldGen/Biome", fileName = "Biome")]
    public sealed class BiomeData : ScriptableObject
    {
        [Header("Identity")]
        public string biomeName = "Unnamed";

        [Header("Colour")]
        [Tooltip("Base colour, written into the mesh's vertex colours.")]
        public Color vertexColor = Color.magenta;

        [Tooltip("Accent for vein/patch triangles -- lava cracks, mineral seams, mud.")]
        public Color secondaryAccentColor = Color.magenta;

        [Tooltip("HDR multiplier for accent triangles. 0 means the accent is just a colour.")]
        [Min(0f)] public float emissiveIntensity = 0f;

        [Tooltip("When true, accent triangles glow at emissiveIntensity instead of being flat colour.")]
        public bool secondaryAccentIsEmissive = false;

        [Tooltip("How much of the surface the accent covers, 0..1.")]
        [Range(0f, 1f)] public float accentCoverage = 0f;

        [Tooltip("Scale of the accent pattern in metres. Small values give tight cracks.")]
        [Min(0.01f)] public float accentPatternScale = 18f;

        [Header("Placement (all normalised 0..1)")]
        [Range(0f, 1f)] public float minElevation = 0f;
        [Range(0f, 1f)] public float maxElevation = 1f;
        [Range(0f, 1f)] public float minMoisture = 0f;
        [Range(0f, 1f)] public float maxMoisture = 1f;
        [Range(0f, 1f)] public float minTemperature = 0f;
        [Range(0f, 1f)] public float maxTemperature = 1f;

        [Header("Terrain")]
        [Tooltip("Multiplies the world height scale here. Below 1 flattens, above 1 exaggerates.")]
        [Min(0f)] public float terrainHeightScaleModifier = 1f;

        [Header("Props")]
        [Tooltip("Roughly how many props per 100 square metres.")]
        [Min(0f)] public float propDensity = 1f;

        public List<BiomePropEntry> props = new List<BiomePropEntry>();

        private void OnValidate()
        {
            // A min above its max is a silent dead biome: it matches nothing and
            // never appears, with no error anywhere.
            maxElevation = Mathf.Max(minElevation, maxElevation);
            maxMoisture = Mathf.Max(minMoisture, maxMoisture);
            maxTemperature = Mathf.Max(minTemperature, maxTemperature);
        }
    }
}
