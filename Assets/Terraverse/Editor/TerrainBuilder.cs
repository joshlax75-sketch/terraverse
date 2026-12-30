using System.IO;
using UnityEditor;
using UnityEngine;

namespace Terraverse.EditorTools
{
    /// <summary>
    /// Generates the playground terrain: a 500m x 500m bowl with a flat middle.
    /// </summary>
    /// <remarks>
    /// This produces a BASE TO SCULPT, not a finished world. Noise alone gives
    /// exactly the large-and-empty result the roadmap warns against -- the
    /// density has to be put in by hand, with the Terrain tools and with things
    /// worth walking to. What this buys is ground that reads as a place rather
    /// than a plane, and a reproducible starting point if the asset is ever
    /// deleted.
    ///
    /// The shape is deliberate rather than uniform noise:
    ///
    ///   * A flat plateau in the middle, so the spawn and the early landmarks
    ///     sit on level ground. Sloped ground under a landmark makes the
    ///     interaction probe's reach inconsistent, and a slope underfoot is the
    ///     hardest place to judge whether movement feels right.
    ///   * Rolling hills from the plateau edge outwards, which is what gives
    ///     sightlines something to break up.
    ///   * A raised rim at the boundary. This is the cheap way to bound a map:
    ///     terrain the player reads as impassable, rather than an invisible wall
    ///     that stops them dead with no explanation. It costs nothing and does
    ///     not need a trigger volume.
    /// </remarks>
    public static class TerrainBuilder
    {
        private const string WorldFolder = "Assets/Terraverse/World";
        public const string TerrainDataPath = WorldFolder + "/PlaygroundTerrain.asset";

        // 500 x 500m, as per M1. 60m of vertical range is generous for hills
        // this size -- the heightmap stores 0..1 and is scaled by this, so a
        // taller setting costs nothing but flattens the precision of the rest.
        private const float WorldSize = 500f;
        private const float WorldHeight = 60f;

        // Must be 2^n + 1. 513 over 500m is a sample just under every metre,
        // which is more than the CharacterController can feel underfoot.
        private const int HeightmapResolution = 513;

        // Ground level for the flat area, as a fraction of WorldHeight (so
        // ~7m up). Not zero: that leaves headroom to carve down for water or a
        // ravine later without having to raise the whole map first.
        private const float BaseHeight = 0.12f;

        private const float PlateauRadius = 0.22f;   // flat out to ~55m
        private const float HillRadius = 0.52f;      // hills fully present past here
        private const float HillAmplitude = 0.22f;
        private const float RimStart = 0.78f;        // boundary ramp begins
        private const float RimHeight = 0.45f;

        private const float NoiseScale = 3.2f;
        private const int Octaves = 4;
        private const int Seed = 20261230;

        [MenuItem("Terraverse/Rebuild Terrain Asset")]
        public static void RebuildTerrainAsset()
        {
            TerrainData data = BuildTerrainData();
            Debug.Log(
                $"[Terraverse] Wrote {TerrainDataPath} -- {WorldSize}m x {WorldSize}m, " +
                $"{HeightmapResolution - 1} quads a side. Scenes referencing it pick this up immediately.");
            Selection.activeObject = data;
        }

        /// <summary>Writes (or overwrites) the terrain asset and returns it.</summary>
        public static TerrainData BuildTerrainData()
        {
            Directory.CreateDirectory(WorldFolder);

            // Reuse the existing asset rather than replacing it. A new asset
            // would mint a new GUID and break every scene already referencing
            // this terrain -- the same breakage as a missing .meta file.
            TerrainData existing = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            TerrainData data = existing != null ? existing : new TerrainData();

            // Resolution before size: setting the resolution reallocates the
            // heightmap and resets size, so the other order silently loses it.
            data.heightmapResolution = HeightmapResolution;
            data.size = new Vector3(WorldSize, WorldHeight, WorldSize);

            data.SetHeights(0, 0, GenerateHeights(HeightmapResolution));

            if (existing != null)
            {
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssets();
                return data;
            }

            AssetDatabase.CreateAsset(data, TerrainDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static float[,] GenerateHeights(int resolution)
        {
            // SetHeights indexes [y, x], where y runs along Z.
            var heights = new float[resolution, resolution];
            float last = resolution - 1;

            for (int z = 0; z < resolution; z++)
            {
                float v = z / last;

                for (int x = 0; x < resolution; x++)
                {
                    float u = x / last;

                    // 0 at the centre, 1 at the middle of an edge.
                    float dx = (u - 0.5f) * 2f;
                    float dz = (v - 0.5f) * 2f;
                    float distance = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz));

                    float hillMask = Mathf.SmoothStep(
                        0f, 1f, Mathf.InverseLerp(PlateauRadius, HillRadius, distance));

                    float rimMask = Mathf.SmoothStep(
                        0f, 1f, Mathf.InverseLerp(RimStart, 1f, distance));

                    float height = BaseHeight
                                   + Fbm(u, v) * HillAmplitude * hillMask
                                   + rimMask * RimHeight;

                    heights[z, x] = Mathf.Clamp01(height);
                }
            }

            return heights;
        }

        /// <summary>Fractional Brownian motion: octaves of noise, each finer and quieter.</summary>
        /// <returns>Roughly 0..1.</returns>
        private static float Fbm(float u, float v)
        {
            float total = 0f;
            float amplitude = 1f;
            float frequency = NoiseScale;
            float normalisation = 0f;

            for (int octave = 0; octave < Octaves; octave++)
            {
                total += ValueNoise(u * frequency, v * frequency) * amplitude;
                normalisation += amplitude;
                amplitude *= 0.5f;
                frequency *= 2f;
            }

            return total / normalisation * 0.5f + 0.5f;
        }

        /// <summary>Smoothly interpolated value noise, in -1..1.</summary>
        /// <remarks>
        /// Deliberately not Mathf.PerlinNoise. Unity's implementation is a
        /// native binding -- it does not even appear in the published C#
        /// reference -- and carries no guarantee of staying identical between
        /// editor versions. Since the whole point of generating the terrain in
        /// code is that it can be regenerated reproducibly, the noise has to be
        /// reproducible too. This is about thirty lines and is fixed forever.
        ///
        /// Value noise rather than gradient noise: at four octaves over a 500m
        /// map the difference is not visible, and this has no gradient table to
        /// get wrong.
        /// </remarks>
        private static float ValueNoise(float x, float y)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);

            float fx = x - x0;
            float fy = y - y0;

            // Smoothstep the cell fraction, or the result is visibly gridded.
            float sx = fx * fx * (3f - 2f * fx);
            float sy = fy * fy * (3f - 2f * fy);

            float bottom = Mathf.Lerp(Hash(x0, y0), Hash(x0 + 1, y0), sx);
            float top = Mathf.Lerp(Hash(x0, y0 + 1), Hash(x0 + 1, y0 + 1), sx);

            return Mathf.Lerp(bottom, top, sy);
        }

        /// <summary>Deterministic -1..1 hash of a lattice point.</summary>
        private static float Hash(int x, int y)
        {
            // Integer overflow is intended and well-defined here: C# wraps in
            // an unchecked context, which is the default.
            int n = x * 73856093 ^ y * 19349663 ^ Seed;
            n = (n << 13) ^ n;
            int hashed = (n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff;
            return 1f - hashed / 1073741824f;
        }

        /// <summary>Creates the terrain GameObject, centred on the world origin.</summary>
        /// <remarks>
        /// Reuses the existing terrain asset if there is one, and only generates
        /// when there is not. Rebuilding the SCENE must not throw away hand
        /// sculpting -- the scene builder is run often, and losing an hour of
        /// terrain work to a routine rebuild would be unforgivable. Regenerating
        /// is the explicit job of Terraverse > Rebuild Terrain Asset.
        /// </remarks>
        public static Terrain CreateTerrainObject()
        {
            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (data == null)
            {
                data = BuildTerrainData();
            }

            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";

            // A terrain's origin is its CORNER, not its centre, so it has to be
            // pulled back by half its size for the world origin to be the middle
            // of the map.
            go.transform.position = new Vector3(-WorldSize * 0.5f, 0f, -WorldSize * 0.5f);

            return go.GetComponent<Terrain>();
        }

        /// <summary>World-space ground height at an X/Z position.</summary>
        public static float SampleGround(Terrain terrain, float x, float z)
        {
            return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        }
    }
}
