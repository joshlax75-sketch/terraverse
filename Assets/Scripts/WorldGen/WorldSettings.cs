using System;
using UnityEngine;

namespace ProceduralWorld
{
    /// <summary>Tunables for the generated world. Plain C#, no Unity objects.</summary>
    [Serializable]
    public sealed class WorldSettings
    {
        [Header("Identity")]
        [Tooltip("Same seed, same world, forever.")]
        public int seed = 1337;

        [Header("Chunk")]
        [Tooltip("Width of a chunk in metres.")]
        [Min(1f)] public float chunkSize = 64f;

        [Tooltip("Quads per side. Clamped to 96 so a chunk stays under the 16-bit index limit.")]
        [Range(8, 96)] public int resolution = 32;

        [Header("Height")]
        [Min(0f)] public float heightScale = 30f;

        [Tooltip("Normalised elevation that counts as sea level. Below this the ground dips into a basin.")]
        [Range(0f, 1f)] public float waterLevel = 0.34f;

        [Header("Noise")]
        [Min(1f)] public float elevationScale = 420f;
        [Range(1, 8)] public int elevationOctaves = 5;
        [Range(0.1f, 1f)] public float persistence = 0.5f;
        [Range(1f, 4f)] public float lacunarity = 2f;
        [Min(1f)] public float moistureScale = 320f;
        [Min(1f)] public float temperatureScale = 560f;

        [Tooltip("Shifts temperature with height, so peaks are cold. 0 disables it.")]
        [Range(0f, 1f)] public float altitudeCooling = 0.45f;

        [Tooltip("Widens the noise fields. At 1 everything clusters near 0.5 and most biomes never appear.")]
        [Range(1f, 6f)] public float fieldContrast = 3.2f;

        [Header("Archipelago")]
        [Tooltip("Off gives continuous landmass; on gives endless island clusters.")]
        public bool archipelagoMode = true;
        [Min(1f)] public float islandScale = 900f;
        [Min(0f)] public float islandWarp = 140f;
        [Range(0.05f, 1f)] public float islandCoverage = 0.55f;

        [Header("Biome blending")]
        [Tooltip("How softly height blends between biomes. Zero gives hard cliffs at every boundary.")]
        [Range(0.001f, 0.5f)] public float heightBlendSoftness = 0.08f;

        public WorldParams ToParams()
        {
            return new WorldParams(this);
        }
    }

    /// <summary>
    /// Immutable copy of <see cref="WorldSettings"/>, handed to worker threads.
    /// </summary>
    /// <remarks>
    /// Taken by value so that editing a slider in the Inspector mid-generation
    /// cannot change the parameters underneath a chunk that is halfway built --
    /// which would show up as one chunk that does not line up with its
    /// neighbours, long after the slider moved.
    /// </remarks>
    public readonly struct WorldParams
    {
        public readonly int Seed;
        public readonly float ChunkSize;
        public readonly int Resolution;
        public readonly float HeightScale;
        public readonly float WaterLevel;
        public readonly float ElevationScale;
        public readonly int ElevationOctaves;
        public readonly float Persistence;
        public readonly float Lacunarity;
        public readonly float MoistureScale;
        public readonly float TemperatureScale;
        public readonly float AltitudeCooling;
        public readonly float FieldContrast;
        public readonly bool ArchipelagoMode;
        public readonly float IslandScale;
        public readonly float IslandWarp;
        public readonly float IslandCoverage;
        public readonly float HeightBlendSoftness;

        public WorldParams(WorldSettings s)
        {
            Seed = s.seed;
            ChunkSize = Mathf.Max(1f, s.chunkSize);
            Resolution = Mathf.Clamp(s.resolution, 8, 96);
            HeightScale = s.heightScale;
            WaterLevel = s.waterLevel;
            ElevationScale = Mathf.Max(1f, s.elevationScale);
            ElevationOctaves = Mathf.Clamp(s.elevationOctaves, 1, 8);
            Persistence = s.persistence;
            Lacunarity = s.lacunarity;
            MoistureScale = Mathf.Max(1f, s.moistureScale);
            TemperatureScale = Mathf.Max(1f, s.temperatureScale);
            AltitudeCooling = s.altitudeCooling;
            FieldContrast = Mathf.Max(1f, s.fieldContrast);
            ArchipelagoMode = s.archipelagoMode;
            IslandScale = Mathf.Max(1f, s.islandScale);
            IslandWarp = s.islandWarp;
            IslandCoverage = s.islandCoverage;
            HeightBlendSoftness = Mathf.Max(0.001f, s.heightBlendSoftness);
        }
    }
}
