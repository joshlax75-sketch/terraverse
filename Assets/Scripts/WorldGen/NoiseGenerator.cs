using UnityEngine;

namespace ProceduralWorld
{
    /// <summary>
    /// Seeded, deterministic gradient noise sampled in continuous world space.
    /// </summary>
    /// <remarks>
    /// Two properties matter here and both are easy to get wrong.
    ///
    /// SEAMLESS TILING. Chunks do not each generate "their own" noise and try to
    /// stitch at the edges -- that is where visible seams come from. Every
    /// sample is a pure function of an absolute world coordinate, so a vertex
    /// on the shared edge of two chunks is literally the same arithmetic in
    /// both. The seam cannot exist because there is nothing to line up.
    ///
    /// THREAD SAFETY. Mesh building runs off the main thread, so this type
    /// holds no mutable state after construction and calls nothing from
    /// UnityEngine beyond Mathf, whose arithmetic helpers are plain managed
    /// code. Never add a cache, a scratch array, or a Unity object lookup to
    /// this class -- it is called concurrently from several worker tasks.
    ///
    /// Not Mathf.PerlinNoise, for the same reason the Terraverse terrain is
    /// not: it is a native binding with no guarantee of staying identical
    /// across editor versions, and a seed that produces a different world after
    /// an upgrade is not a seed.
    /// </remarks>
    public sealed class NoiseGenerator
    {
        // Distinct channels so elevation, moisture and temperature are
        // decorrelated. Sampling one function at three offsets correlates them
        // and you get moisture that tracks height everywhere.
        public const int ChannelElevation = 0;
        public const int ChannelMoisture = 1;
        public const int ChannelTemperature = 2;
        public const int ChannelIslandA = 3;
        public const int ChannelIslandB = 4;
        public const int ChannelWarpX = 5;
        public const int ChannelWarpZ = 6;
        public const int ChannelDetail = 7;

        private readonly int _seed;

        public NoiseGenerator(int seed)
        {
            _seed = seed;
        }

        /// <summary>Fractional Brownian motion. Returns roughly -1..1.</summary>
        public float Fbm(float x, float y, int channel, int octaves, float persistence, float lacunarity, float scale)
        {
            if (scale <= 0f)
            {
                scale = 0.0001f;
            }

            float total = 0f;
            float amplitude = 1f;
            float frequency = 1f / scale;
            float normalisation = 0f;

            for (int octave = 0; octave < octaves; octave++)
            {
                total += Gradient(x * frequency, y * frequency, channel + octave * 31) * amplitude;
                normalisation += amplitude;
                amplitude *= persistence;
                frequency *= lacunarity;
            }

            return normalisation > 0f ? total / normalisation : 0f;
        }

        /// <summary>Same as <see cref="Fbm"/> but remapped to 0..1.</summary>
        public float Fbm01(float x, float y, int channel, int octaves, float persistence, float lacunarity, float scale)
        {
            return Mathf.Clamp01(Fbm(x, y, channel, octaves, persistence, lacunarity, scale) * 0.5f + 0.5f);
        }

        /// <summary>Widens a 0..1 field around its midpoint.</summary>
        /// <remarks>
        /// NOT cosmetic -- without this most of the biome table is unreachable.
        ///
        /// Fbm01 divides by the sum of the octave amplitudes, which is the
        /// theoretical maximum. Gradient noise almost never reaches its own
        /// extremes, and summing several octaves averages them further, so the
        /// result piles up around 0.5: measured over a 6km square the standard
        /// deviation is about 0.05 and nothing ever leaves 0.34..0.67.
        ///
        /// A biome asking for elevation above 0.76 therefore never appears, and
        /// nothing says so -- the world just quietly lacks mountains. Expanding
        /// the deviation from the midpoint restores a usable spread.
        /// </remarks>
        public static float Expand(float value, float contrast)
        {
            return Mathf.Clamp01((value - 0.5f) * contrast + 0.5f);
        }

        /// <summary>
        /// Low-frequency, domain-warped mask that breaks the world into clusters
        /// of islands separated by ocean.
        /// </summary>
        /// <remarks>
        /// A single global falloff -- the usual "distance from the middle of the
        /// map" trick -- cannot work on an infinite world: there is no middle.
        /// So the mask is itself noise. Two low-frequency fields are multiplied
        /// through a ridge so that land forms in clumps with open water between
        /// them, rather than as evenly-spread blobs.
        ///
        /// The domain warp (sampling the mask at coordinates displaced by yet
        /// more noise) is what stops the coastlines looking like soap bubbles.
        /// It is the cheapest possible upgrade from "obviously procedural" to
        /// "plausibly geological".
        /// </remarks>
        public float IslandMask(float x, float y, float scale, float warpStrength, float coverage, float contrast)
        {
            float warpX = Gradient(x / (scale * 0.5f), y / (scale * 0.5f), ChannelWarpX) * warpStrength;
            float warpZ = Gradient(x / (scale * 0.5f), y / (scale * 0.5f), ChannelWarpZ) * warpStrength;

            float wx = x + warpX;
            float wy = y + warpZ;

            float a = Fbm01(wx, wy, ChannelIslandA, 3, 0.5f, 2f, scale);
            float b = Fbm01(wx, wy, ChannelIslandB, 2, 0.5f, 2f, scale * 1.7f);

            // Two scales mixed so island clusters are not all the same size,
            // then widened for the same reason every other field is.
            float field = Expand(a * 0.65f + b * 0.35f, contrast);

            // Land where the low-frequency field is HIGH. An earlier version
            // used a ridge, 1-|2c-1|, which peaks at c=0.5 -- precisely the most
            // common value -- so the mask sat near 1 everywhere and produced no
            // ocean at all. A threshold is both simpler and correct.
            float threshold = 1f - Mathf.Clamp01(coverage);

            // Smoothstepped over a band rather than a hard cut, so coastlines
            // shelve into the water instead of ending in a vertical wall.
            return Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(threshold - 0.13f, threshold + 0.13f, field));
        }

        // -------------------------------------------------------------------
        // Gradient noise. Classic Perlin construction with a hashed lattice,
        // so there is no permutation table to allocate or share between threads.

        private float Gradient(float x, float y, int channel)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);

            float xf = x - xi;
            float yf = y - yi;

            // 6t^5 - 15t^4 + 10t^3. Its first AND second derivatives are zero at
            // 0 and 1, which is why Perlin replaced the older smoothstep --
            // smoothstep leaves second-order discontinuities that show up as
            // faint grid lines once the result drives a normal.
            float u = Fade(xf);
            float v = Fade(yf);

            float n00 = Dot(Hash(xi, yi, channel), xf, yf);
            float n10 = Dot(Hash(xi + 1, yi, channel), xf - 1f, yf);
            float n01 = Dot(Hash(xi, yi + 1, channel), xf, yf - 1f);
            float n11 = Dot(Hash(xi + 1, yi + 1, channel), xf - 1f, yf - 1f);

            return Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v);
        }

        private static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        /// <summary>Dot product with one of eight unit-ish gradient directions.</summary>
        private static float Dot(int hash, float x, float y)
        {
            switch (hash & 7)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }

        /// <summary>Deterministic integer hash of a lattice point.</summary>
        /// <remarks>
        /// Overflow is intended and well-defined: C# wraps in an unchecked
        /// context, which is the default.
        /// </remarks>
        private int Hash(int x, int y, int channel)
        {
            int n = x * 73856093 ^ y * 19349663 ^ channel * 83492791 ^ _seed;
            n = (n << 13) ^ n;
            return (n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff;
        }
    }
}
