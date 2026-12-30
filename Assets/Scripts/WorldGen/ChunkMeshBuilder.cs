using UnityEngine;

namespace ProceduralWorld
{
    /// <summary>
    /// Builds flat-shaded chunk meshes. Pure, and safe to run off the main thread.
    /// </summary>
    /// <remarks>
    /// FLAT SHADING comes from unshared vertices: every triangle owns its own
    /// three, so RecalculateNormals gives each one a single face normal instead
    /// of averaging across neighbours. Sharing vertices and hoping for facets
    /// does not work -- a shared vertex has one normal, and the result is the
    /// smooth look this is specifically not going for. The cost is six vertices
    /// per quad instead of roughly one, which is why resolution is capped at 96:
    /// 96*96*6 is still under the 65535 limit of a 16-bit index buffer, so no
    /// chunk ever needs a 32-bit one.
    ///
    /// EMISSION rides in UV0.x. It is per-vertex rather than per-material, which
    /// is what lets a single mesh hold both dull basalt and glowing lava without
    /// splitting into submeshes or needing a second draw call.
    ///
    /// Nothing in here may touch a UnityEngine.Object. The result is plain
    /// arrays; uploading them to a Mesh happens on the main thread.
    /// </remarks>
    public static class ChunkMeshBuilder
    {
        /// <summary>Plain arrays, ready to be uploaded to a Mesh on the main thread.</summary>
        public sealed class MeshData
        {
            public Vector3[] Vertices;
            public int[] Triangles;
            public Color[] Colors;
            public Vector2[] Uv0;

            /// <summary>Surface height at each grid corner, reused by the prop scatterer.</summary>
            public float[] CornerHeights;
            public int CornerStride;
        }

        public static MeshData Build(
            WorldParams p,
            NoiseGenerator noise,
            BiomeSelector.Snapshot[] biomes,
            int chunkX,
            int chunkZ)
        {
            int res = p.Resolution;
            int stride = res + 1;
            float step = p.ChunkSize / res;

            float originX = chunkX * p.ChunkSize;
            float originZ = chunkZ * p.ChunkSize;

            // Heights are sampled once per grid CORNER and reused by the six
            // vertices that touch it. Sampling per vertex instead would cost six
            // times the noise work and, worse, risks two triangles disagreeing
            // about a shared corner by a float epsilon -- a visible crack.
            var heights = new float[stride * stride];
            for (int z = 0; z < stride; z++)
            {
                for (int x = 0; x < stride; x++)
                {
                    heights[z * stride + x] = SampleHeight(
                        p, noise, biomes, originX + x * step, originZ + z * step);
                }
            }

            int quads = res * res;
            var vertices = new Vector3[quads * 6];
            var triangles = new int[quads * 6];
            var colors = new Color[quads * 6];
            var uv0 = new Vector2[quads * 6];

            int v = 0;
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float x0 = x * step;
                    float x1 = x0 + step;
                    float z0 = z * step;
                    float z1 = z0 + step;

                    // Local space: the chunk GameObject carries the world offset,
                    // so vertices stay small and float precision stays good no
                    // matter how far the player has walked.
                    var c00 = new Vector3(x0, heights[z * stride + x], z0);
                    var c10 = new Vector3(x1, heights[z * stride + x + 1], z0);
                    var c01 = new Vector3(x0, heights[(z + 1) * stride + x], z1);
                    var c11 = new Vector3(x1, heights[(z + 1) * stride + x + 1], z1);

                    v = EmitTriangle(p, noise, biomes, originX, originZ,
                        c00, c11, c10, vertices, triangles, colors, uv0, v);

                    v = EmitTriangle(p, noise, biomes, originX, originZ,
                        c00, c01, c11, vertices, triangles, colors, uv0, v);
                }
            }

            return new MeshData
            {
                Vertices = vertices,
                Triangles = triangles,
                Colors = colors,
                Uv0 = uv0,
                CornerHeights = heights,
                CornerStride = stride,
            };
        }

        private static int EmitTriangle(
            WorldParams p,
            NoiseGenerator noise,
            BiomeSelector.Snapshot[] biomes,
            float originX,
            float originZ,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3[] vertices,
            int[] triangles,
            Color[] colors,
            Vector2[] uv0,
            int v)
        {
            vertices[v] = a;
            vertices[v + 1] = b;
            vertices[v + 2] = c;

            triangles[v] = v;
            triangles[v + 1] = v + 1;
            triangles[v + 2] = v + 2;

            // The biome is evaluated once at the CENTROID, not per corner. That
            // is what keeps a triangle a single flat colour and gives the faceted
            // look; averaging corner colours would reintroduce gradients.
            float cx = originX + (a.x + b.x + c.x) / 3f;
            float cz = originZ + (a.z + b.z + c.z) / 3f;

            EvaluateConditions(p, noise, cx, cz, out float elevation, out float moisture, out float temperature);
            int index = BiomeSelector.Select(biomes, elevation, moisture, temperature);

            Color color;
            float emission;

            if (index < 0)
            {
                // No biomes configured. Magenta is deliberate: silent grey would
                // look like a lighting problem rather than missing data.
                color = Color.magenta;
                emission = 0f;
            }
            else
            {
                BiomeSelector.Snapshot biome = biomes[index];
                bool accent = IsAccent(noise, biome, cx, cz);

                color = accent ? biome.AccentColor : biome.VertexColor;
                emission = accent && biome.AccentIsEmissive ? biome.EmissiveIntensity : 0f;
            }

            var uv = new Vector2(emission, 0f);

            colors[v] = color;
            colors[v + 1] = color;
            colors[v + 2] = color;

            uv0[v] = uv;
            uv0[v + 1] = uv;
            uv0[v + 2] = uv;

            return v + 3;
        }

        /// <summary>Ridged high-frequency noise, thresholded into veins.</summary>
        /// <remarks>
        /// Plain noise above a threshold gives blotches. Taking 1-|n| instead
        /// produces narrow ridges where the field crosses zero, which read as
        /// cracks and lava channels -- winding lines rather than patches.
        /// </remarks>
        private static bool IsAccent(NoiseGenerator noise, BiomeSelector.Snapshot biome, float x, float z)
        {
            if (biome.AccentCoverage <= 0f)
            {
                return false;
            }

            float n = noise.Fbm(x, z, NoiseGenerator.ChannelDetail, 3, 0.5f, 2.2f, biome.AccentPatternScale);
            float ridged = 1f - Mathf.Abs(n);

            return ridged > 1f - biome.AccentCoverage;
        }

        /// <summary>Elevation, moisture and temperature at a world position, all 0..1.</summary>
        public static void EvaluateConditions(
            WorldParams p,
            NoiseGenerator noise,
            float x,
            float z,
            out float elevation,
            out float moisture,
            out float temperature)
        {
            // Every field is widened. Raw fBm clusters so tightly around 0.5
            // that most of the biome table is unreachable -- see
            // NoiseGenerator.Expand.
            elevation = NoiseGenerator.Expand(
                noise.Fbm01(x, z, NoiseGenerator.ChannelElevation,
                    p.ElevationOctaves, p.Persistence, p.Lacunarity, p.ElevationScale),
                p.FieldContrast);

            if (p.ArchipelagoMode)
            {
                // Multiplying by the mask pulls everything outside an island down
                // below water level, which is what turns one continuous landmass
                // into clusters with ocean between them.
                float mask = noise.IslandMask(
                    x, z, p.IslandScale, p.IslandWarp, p.IslandCoverage, p.FieldContrast);
                elevation = Mathf.Clamp01(elevation * mask);
            }

            moisture = NoiseGenerator.Expand(
                noise.Fbm01(x, z, NoiseGenerator.ChannelMoisture, 4, 0.5f, 2f, p.MoistureScale),
                p.FieldContrast);

            temperature = NoiseGenerator.Expand(
                noise.Fbm01(x, z, NoiseGenerator.ChannelTemperature, 3, 0.5f, 2f, p.TemperatureScale),
                p.FieldContrast);

            // Height cools. Without this, snow peaks and deserts are distributed
            // independently of altitude and the world stops reading as a place.
            temperature = Mathf.Clamp01(temperature - Mathf.Max(0f, elevation - p.WaterLevel) * p.AltitudeCooling);
        }

        /// <summary>Surface height in metres, relative to sea level.</summary>
        public static float SampleHeight(
            WorldParams p,
            NoiseGenerator noise,
            BiomeSelector.Snapshot[] biomes,
            float x,
            float z)
        {
            EvaluateConditions(p, noise, x, z, out float elevation, out float moisture, out float temperature);

            float modifier = BlendHeightModifier(biomes, elevation, moisture, temperature, p.HeightBlendSoftness);

            return (elevation - p.WaterLevel) * p.HeightScale * modifier;
        }

        /// <summary>
        /// Weighted average of every biome's height modifier, rather than the
        /// winner's alone.
        /// </summary>
        /// <remarks>
        /// Taking the selected biome's modifier directly produces a vertical
        /// step at every biome boundary: the modifier jumps discontinuously
        /// while the underlying elevation field is smooth, so the terrain tears.
        /// Blending by distance in condition-space keeps the surface continuous
        /// while still honouring per-biome modifiers. Softness controls how wide
        /// the transition is -- at zero this degenerates back into cliffs.
        /// </remarks>
        private static float BlendHeightModifier(
            BiomeSelector.Snapshot[] biomes,
            float elevation,
            float moisture,
            float temperature,
            float softness)
        {
            if (biomes == null || biomes.Length == 0)
            {
                return 1f;
            }

            float weighted = 0f;
            float total = 0f;

            for (int i = 0; i < biomes.Length; i++)
            {
                BiomeSelector.Snapshot b = biomes[i];

                float de = AxisDistance(elevation, b.MinElevation, b.MaxElevation);
                float dm = AxisDistance(moisture, b.MinMoisture, b.MaxMoisture);
                float dt = AxisDistance(temperature, b.MinTemperature, b.MaxTemperature);

                float distance = Mathf.Sqrt(de * de + dm * dm + dt * dt);
                float weight = 1f / (distance + softness);

                weighted += b.HeightScaleModifier * weight;
                total += weight;
            }

            return total > 0f ? weighted / total : 1f;
        }

        private static float AxisDistance(float value, float min, float max)
        {
            if (value < min) { return min - value; }
            if (value > max) { return value - max; }
            return 0f;
        }
    }
}
