using System.Collections.Generic;
using UnityEngine;

namespace ProceduralWorld
{
    /// <summary>
    /// Scatters biome props deterministically across chunk surfaces, pooled.
    /// </summary>
    /// <remarks>
    /// DETERMINISM IS THE WHOLE POINT. Scatter is driven by a hash of the cell's
    /// integer coordinates, never by UnityEngine.Random. Random carries global
    /// state, so what it returns depends on how many times anything else in the
    /// project called it first -- which means the order chunks happen to load in
    /// would change where the trees are. Walk away, come back, and the forest
    /// has rearranged itself. Hashing the cell makes a prop a pure function of
    /// where it is.
    ///
    /// Heights are read from the chunk's own corner heights rather than
    /// re-sampled from the noise. Re-sampling is not just slower; it would
    /// disagree with the mesh by a fraction wherever the two interpolate
    /// differently, and props would hover or sink.
    /// </remarks>
    [DisallowMultipleComponent]
    [AddComponentMenu("WorldGen/Prop Spawner")]
    public sealed class PropSpawner : MonoBehaviour
    {
        [Tooltip("Separate from the world seed so props can be reshuffled without moving the terrain.")]
        [SerializeField] private int propSeed = 9001;

        [Tooltip("One scatter candidate per cell of this size, in metres.")]
        [Min(1f)] [SerializeField] private float cellSize = 7f;

        [Tooltip("Hard cap per chunk, whatever the biome densities ask for.")]
        [Range(0, 400)] [SerializeField] private int maxPropsPerChunk = 140;

        [Tooltip("Props are skipped on ground steeper than this, so nothing grows out of a cliff face.")]
        [Range(0f, 90f)] [SerializeField] private float maxSlopeDegrees = 38f;

        [Tooltip("Props below this height are skipped -- underwater, in practice.")]
        [SerializeField] private float minimumHeight = 0.2f;

        private readonly Dictionary<TerrainChunk, List<SpawnedProp>> _spawned =
            new Dictionary<TerrainChunk, List<SpawnedProp>>();

        private readonly Dictionary<int, Stack<GameObject>> _pools = new Dictionary<int, Stack<GameObject>>();
        private readonly Dictionary<PlaceholderStyle, GameObject> _templates =
            new Dictionary<PlaceholderStyle, GameObject>();

        private Transform _container;
        private Transform _templateRoot;

        private struct SpawnedProp
        {
            public GameObject Instance;
            public int PoolKey;
        }

        // -------------------------------------------------------------------

        public void Populate(
            TerrainChunk chunk,
            WorldParams p,
            NoiseGenerator noise,
            BiomeData[] biomes,
            BiomeSelector.Snapshot[] table)
        {
            if (chunk == null || chunk.LatestData == null || biomes == null || biomes.Length == 0)
            {
                return;
            }

            Release(chunk);
            EnsureContainer();

            var list = new List<SpawnedProp>();
            _spawned[chunk] = list;

            int cells = Mathf.Max(1, Mathf.RoundToInt(p.ChunkSize / cellSize));
            float actualCell = p.ChunkSize / cells;

            int originCellX = chunk.Coord.x * cells;
            int originCellZ = chunk.Coord.y * cells;

            float worldOriginX = chunk.Coord.x * p.ChunkSize;
            float worldOriginZ = chunk.Coord.y * p.ChunkSize;

            for (int cz = 0; cz < cells && list.Count < maxPropsPerChunk; cz++)
            {
                for (int cx = 0; cx < cells && list.Count < maxPropsPerChunk; cx++)
                {
                    // Four independent hashed values per cell: two for jitter,
                    // one for the density roll, one to choose the entry.
                    int gx = originCellX + cx;
                    int gz = originCellZ + cz;

                    float jitterX = Hash01(gx, gz, propSeed, 1);
                    float jitterZ = Hash01(gx, gz, propSeed, 2);
                    float roll = Hash01(gx, gz, propSeed, 3);
                    float pick = Hash01(gx, gz, propSeed, 4);
                    float scaleRoll = Hash01(gx, gz, propSeed, 5);
                    float yawRoll = Hash01(gx, gz, propSeed, 6);

                    float localX = (cx + jitterX) * actualCell;
                    float localZ = (cz + jitterZ) * actualCell;

                    float worldX = worldOriginX + localX;
                    float worldZ = worldOriginZ + localZ;

                    ChunkMeshBuilder.EvaluateConditions(
                        p, noise, worldX, worldZ, out float e, out float m, out float t);

                    int index = BiomeSelector.Select(table, e, m, t);
                    if (index < 0 || index >= biomes.Length || biomes[index] == null)
                    {
                        continue;
                    }

                    BiomeData biome = biomes[index];
                    if (biome.props == null || biome.props.Count == 0)
                    {
                        continue;
                    }

                    // propDensity is "props per 100 square metres", converted
                    // into a per-cell probability by the cell's own area.
                    float cellArea = actualCell * actualCell;
                    float probability = Mathf.Clamp01(biome.propDensity * cellArea / 100f);
                    if (roll > probability)
                    {
                        continue;
                    }

                    if (!SampleSurface(chunk.LatestData, p, localX, localZ,
                            out float height, out Vector3 normal))
                    {
                        continue;
                    }

                    if (height < minimumHeight)
                    {
                        continue;
                    }

                    if (Vector3.Angle(normal, Vector3.up) > maxSlopeDegrees)
                    {
                        continue;
                    }

                    BiomePropEntry entry = ChooseEntry(biome, pick);
                    GameObject instance = Rent(entry, out int poolKey);
                    if (instance == null)
                    {
                        continue;
                    }

                    Vector2 range = entry.scaleRange;
                    if (range.y <= 0f)
                    {
                        range = new Vector2(0.9f, 1.3f);
                    }

                    float scale = Mathf.Lerp(range.x, range.y, scaleRoll);

                    Quaternion rotation = entry.alignToSurfaceNormal
                        ? Quaternion.FromToRotation(Vector3.up, normal)
                        : Quaternion.identity;

                    rotation *= Quaternion.Euler(0f, yawRoll * 360f, 0f);

                    Transform tr = instance.transform;
                    tr.SetParent(_container, false);
                    tr.SetPositionAndRotation(
                        new Vector3(worldX, height + entry.verticalOffset, worldZ), rotation);
                    tr.localScale = Vector3.one * scale;

                    instance.SetActive(true);
                    list.Add(new SpawnedProp { Instance = instance, PoolKey = poolKey });
                }
            }
        }

        public void Release(TerrainChunk chunk)
        {
            if (chunk == null || !_spawned.TryGetValue(chunk, out List<SpawnedProp> list))
            {
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                Return(list[i]);
            }

            list.Clear();
            _spawned.Remove(chunk);
        }

        public void ReleaseAll()
        {
            foreach (KeyValuePair<TerrainChunk, List<SpawnedProp>> entry in _spawned)
            {
                for (int i = 0; i < entry.Value.Count; i++)
                {
                    Return(entry.Value[i]);
                }
            }

            _spawned.Clear();
        }

        // -------------------------------------------------------------------

        /// <summary>Bilinear height and a finite-difference normal from the chunk's own grid.</summary>
        private static bool SampleSurface(
            ChunkMeshBuilder.MeshData data,
            WorldParams p,
            float localX,
            float localZ,
            out float height,
            out Vector3 normal)
        {
            height = 0f;
            normal = Vector3.up;

            int stride = data.CornerStride;
            float step = p.ChunkSize / (stride - 1);

            float fx = localX / step;
            float fz = localZ / step;

            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, stride - 2);
            int z0 = Mathf.Clamp(Mathf.FloorToInt(fz), 0, stride - 2);

            float tx = Mathf.Clamp01(fx - x0);
            float tz = Mathf.Clamp01(fz - z0);

            float h00 = data.CornerHeights[z0 * stride + x0];
            float h10 = data.CornerHeights[z0 * stride + x0 + 1];
            float h01 = data.CornerHeights[(z0 + 1) * stride + x0];
            float h11 = data.CornerHeights[(z0 + 1) * stride + x0 + 1];

            height = Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), tz);

            // Central difference across the cell. Good enough for alignment and
            // far cheaper than reconstructing the triangle's true face normal.
            float dhdx = ((h10 - h00) + (h11 - h01)) * 0.5f / step;
            float dhdz = ((h01 - h00) + (h11 - h10)) * 0.5f / step;

            normal = new Vector3(-dhdx, 1f, -dhdz).normalized;
            return true;
        }

        private static BiomePropEntry ChooseEntry(BiomeData biome, float pick)
        {
            float total = 0f;
            for (int i = 0; i < biome.props.Count; i++)
            {
                total += Mathf.Max(0f, biome.props[i].densityWeight);
            }

            if (total <= 0f)
            {
                return biome.props[0];
            }

            float target = pick * total;
            float running = 0f;

            for (int i = 0; i < biome.props.Count; i++)
            {
                running += Mathf.Max(0f, biome.props[i].densityWeight);
                if (target <= running)
                {
                    return biome.props[i];
                }
            }

            return biome.props[biome.props.Count - 1];
        }

        private GameObject Rent(BiomePropEntry entry, out int poolKey)
        {
            GameObject source = entry.prefab != null
                ? entry.prefab
                : GetTemplate(entry.placeholderStyle, entry.placeholderColor);

            if (source == null)
            {
                poolKey = 0;
                return null;
            }

            poolKey = source.GetInstanceID();

            if (_pools.TryGetValue(poolKey, out Stack<GameObject> pool) && pool.Count > 0)
            {
                return pool.Pop();
            }

            GameObject instance = Instantiate(source);
            instance.hideFlags = HideFlags.DontSave;
            return instance;
        }

        private void Return(SpawnedProp prop)
        {
            if (prop.Instance == null)
            {
                return;
            }

            prop.Instance.SetActive(false);

            if (!_pools.TryGetValue(prop.PoolKey, out Stack<GameObject> pool))
            {
                pool = new Stack<GameObject>();
                _pools[prop.PoolKey] = pool;
            }

            pool.Push(prop.Instance);
        }

        private void EnsureContainer()
        {
            if (_container != null)
            {
                return;
            }

            var go = new GameObject("Props");
            go.transform.SetParent(transform, false);
            _container = go.transform;
        }

        // -------------------------------------------------------------------
        // Placeholders.

        private GameObject GetTemplate(PlaceholderStyle style, Color tint)
        {
            if (_templates.TryGetValue(style, out GameObject existing) && existing != null)
            {
                return existing;
            }

            if (_templateRoot == null)
            {
                var root = new GameObject("PropTemplates");
                root.transform.SetParent(transform, false);
                root.SetActive(false);
                root.hideFlags = HideFlags.DontSave;
                _templateRoot = root.transform;
            }

            if (tint.a <= 0f)
            {
                tint = DefaultTint(style);
            }

            GameObject template = PlaceholderFactory.Build(style, tint);
            template.transform.SetParent(_templateRoot, false);
            template.hideFlags = HideFlags.DontSave;

            _templates[style] = template;
            return template;
        }

        private static Color DefaultTint(PlaceholderStyle style)
        {
            switch (style)
            {
                case PlaceholderStyle.ConiferTree: return new Color(0.16f, 0.36f, 0.20f);
                case PlaceholderStyle.BroadleafTree: return new Color(0.24f, 0.46f, 0.20f);
                case PlaceholderStyle.CrookedWillow: return new Color(0.22f, 0.29f, 0.16f);
                case PlaceholderStyle.ReedCluster: return new Color(0.42f, 0.45f, 0.22f);
                case PlaceholderStyle.Boulder: return new Color(0.42f, 0.42f, 0.44f);
                case PlaceholderStyle.MossyRock: return new Color(0.28f, 0.34f, 0.24f);
                case PlaceholderStyle.Cactus: return new Color(0.30f, 0.52f, 0.30f);
                case PlaceholderStyle.SandstoneRock: return new Color(0.72f, 0.57f, 0.36f);
                case PlaceholderStyle.ObsidianSpike: return new Color(0.11f, 0.10f, 0.12f);
                case PlaceholderStyle.MagmaVent: return new Color(1.00f, 0.38f, 0.08f);
                case PlaceholderStyle.CloudPuff: return new Color(0.96f, 0.97f, 1.00f);
                case PlaceholderStyle.SkyCrystal: return new Color(0.68f, 0.86f, 1.00f);
                default: return new Color(0.35f, 0.45f, 0.28f);
            }
        }

        /// <summary>Deterministic 0..1 from three integers and a salt.</summary>
        private static float Hash01(int x, int z, int seed, int salt)
        {
            // 0x9E3779B1 is the golden-ratio constant. Written in hex and cast
            // explicitly because 2654435761 is larger than int.MaxValue: as a
            // decimal literal it types as uint and widens the whole expression
            // to long, which will not compile.
            const int goldenRatio = unchecked((int)0x9E3779B1);

            int n = x * 73856093 ^ z * 19349663 ^ seed * 83492791 ^ salt * goldenRatio;
            n = (n << 13) ^ n;
            int hashed = (n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff;
            return hashed / 2147483647f;
        }
    }
}
