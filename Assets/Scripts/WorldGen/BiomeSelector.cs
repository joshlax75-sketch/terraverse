using UnityEngine;

namespace ProceduralWorld
{
    /// <summary>
    /// Picks a biome from elevation, moisture and temperature, using data
    /// copied out of the ScriptableObjects so it is safe off the main thread.
    /// </summary>
    /// <remarks>
    /// UNITY OBJECTS MUST NOT BE TOUCHED OFF THE MAIN THREAD. Even reading a
    /// field of a ScriptableObject goes through a managed wrapper whose native
    /// counterpart can be unloaded, and `== null` on a UnityEngine.Object is an
    /// overloaded operator that calls into the engine. From a worker task that
    /// is somewhere between "works until it doesn't" and an editor crash.
    ///
    /// So the biome table is flattened into plain structs on the main thread
    /// once, and the mesh builder only ever sees those. This is the single most
    /// important rule in this system and the easiest one to break by accident.
    /// </remarks>
    public static class BiomeSelector
    {
        /// <summary>Plain-data copy of a <see cref="BiomeData"/>. No Unity objects.</summary>
        public readonly struct Snapshot
        {
            public readonly Color VertexColor;
            public readonly Color AccentColor;
            public readonly float EmissiveIntensity;
            public readonly bool AccentIsEmissive;
            public readonly float AccentCoverage;
            public readonly float AccentPatternScale;
            public readonly float MinElevation, MaxElevation;
            public readonly float MinMoisture, MaxMoisture;
            public readonly float MinTemperature, MaxTemperature;
            public readonly float HeightScaleModifier;

            public Snapshot(BiomeData source)
            {
                VertexColor = source.vertexColor;
                AccentColor = source.secondaryAccentColor;
                EmissiveIntensity = source.emissiveIntensity;
                AccentIsEmissive = source.secondaryAccentIsEmissive;
                AccentCoverage = source.accentCoverage;
                AccentPatternScale = Mathf.Max(0.01f, source.accentPatternScale);
                MinElevation = source.minElevation;
                MaxElevation = source.maxElevation;
                MinMoisture = source.minMoisture;
                MaxMoisture = source.maxMoisture;
                MinTemperature = source.minTemperature;
                MaxTemperature = source.maxTemperature;
                HeightScaleModifier = source.terrainHeightScaleModifier;
            }
        }

        /// <summary>Flattens a biome list on the main thread, ready to hand to workers.</summary>
        /// <remarks>Named BuildTable, not Snapshot: a nested type and a method cannot share a name.</remarks>
        public static Snapshot[] BuildTable(BiomeData[] biomes)
        {
            if (biomes == null || biomes.Length == 0)
            {
                return new Snapshot[0];
            }

            int valid = 0;
            for (int i = 0; i < biomes.Length; i++)
            {
                if (biomes[i] != null)
                {
                    valid++;
                }
            }

            var result = new Snapshot[valid];
            int w = 0;
            for (int i = 0; i < biomes.Length; i++)
            {
                if (biomes[i] != null)
                {
                    result[w++] = new Snapshot(biomes[i]);
                }
            }

            return result;
        }

        /// <summary>
        /// Index of the biome matching these conditions. Never returns -1 for a
        /// non-empty table.
        /// </summary>
        /// <remarks>
        /// Containment wins; otherwise the nearest box by squared distance. The
        /// fallback is not a nicety -- gaps in a hand-tuned biome table are
        /// routine, and a -1 here would be a null dereference once per triangle
        /// in the middle of a worker thread, which is a miserable thing to
        /// debug.
        /// </remarks>
        public static int Select(Snapshot[] table, float elevation, float moisture, float temperature)
        {
            if (table == null || table.Length == 0)
            {
                return -1;
            }

            int bestContained = -1;
            float bestContainedSlack = float.PositiveInfinity;

            int bestNear = 0;
            float bestNearDistance = float.PositiveInfinity;

            for (int i = 0; i < table.Length; i++)
            {
                Snapshot b = table[i];

                bool contained =
                    elevation >= b.MinElevation && elevation <= b.MaxElevation &&
                    moisture >= b.MinMoisture && moisture <= b.MaxMoisture &&
                    temperature >= b.MinTemperature && temperature <= b.MaxTemperature;

                if (contained)
                {
                    // Among overlapping boxes, prefer the tighter fit: the one
                    // whose ranges are smallest is the more specific claim.
                    float slack = (b.MaxElevation - b.MinElevation)
                                  + (b.MaxMoisture - b.MinMoisture)
                                  + (b.MaxTemperature - b.MinTemperature);

                    if (slack < bestContainedSlack)
                    {
                        bestContainedSlack = slack;
                        bestContained = i;
                    }

                    continue;
                }

                if (bestContained >= 0)
                {
                    continue;
                }

                float de = AxisDistance(elevation, b.MinElevation, b.MaxElevation);
                float dm = AxisDistance(moisture, b.MinMoisture, b.MaxMoisture);
                float dt = AxisDistance(temperature, b.MinTemperature, b.MaxTemperature);
                float distance = de * de + dm * dm + dt * dt;

                if (distance < bestNearDistance)
                {
                    bestNearDistance = distance;
                    bestNear = i;
                }
            }

            return bestContained >= 0 ? bestContained : bestNear;
        }

        private static float AxisDistance(float value, float min, float max)
        {
            if (value < min) { return min - value; }
            if (value > max) { return value - max; }
            return 0f;
        }
    }
}
