using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ProceduralWorld
{
    /// <summary>
    /// Streams chunks around the player across an endless world.
    /// </summary>
    /// <remarks>
    /// The loop is: work out which chunk the player is standing in, decide which
    /// chunks should exist around them, build the missing ones on worker threads
    /// nearest-first, upload a bounded number per frame, and recycle whatever
    /// fell outside the radius.
    ///
    /// Two rules hold the whole thing together.
    ///
    /// NOTHING UNITY ON A WORKER THREAD. Only WorldParams, NoiseGenerator and
    /// BiomeSelector.Snapshot cross the boundary -- all plain managed data. The
    /// moment a ScriptableObject or a Transform is captured by one of these
    /// tasks the editor starts crashing in ways that look like driver bugs.
    ///
    /// UPLOADS ARE BOUNDED PER FRAME. Mesh.vertices and friends are main-thread
    /// native uploads, and doing twenty in one frame undoes the entire point of
    /// building them off-thread. The queue drains at maxUploadsPerFrame, so a
    /// fast-moving player sees terrain arrive slightly late rather than the game
    /// stuttering.
    /// </remarks>
    /// <remarks>
    /// Runs early. A player standing on streamed terrain needs a baked collider
    /// under them on the very first frame, and chunks arrive asynchronously --
    /// so without priming the player spends the first second falling through an
    /// empty world and lands wherever the first chunk happens to appear.
    /// </remarks>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    [AddComponentMenu("WorldGen/World Manager")]
    public sealed class WorldManager : MonoBehaviour
    {
        [Header("World")]
        [SerializeField] private WorldSettings settings = new WorldSettings();

        [Tooltip("Run Tools > WorldGen > Create 8 Default Biomes, then drag them here.")]
        [SerializeField] private BiomeData[] biomes = Array.Empty<BiomeData>();

        [Tooltip("Leave empty and a material using ProceduralWorld/VertexColorLit is created at runtime.")]
        [SerializeField] private Material terrainMaterial;

        [Header("Streaming")]
        [Tooltip("Leave empty to follow Camera.main.")]
        [SerializeField] private Transform playerTransform;

        [Range(1, 24)] [SerializeField] private int viewDistanceInChunks = 6;

        [Tooltip("Chunks within this radius get a MeshCollider. Keep it small -- baking one is expensive.")]
        [Range(0, 8)] [SerializeField] private int colliderDistanceInChunks = 2;

        [Range(1, 16)] [SerializeField] private int maxConcurrentBuilds = 4;

        [Tooltip("Meshes uploaded to the GPU per frame. Raising this trades smoothness for pop-in.")]
        [Range(1, 16)] [SerializeField] private int maxUploadsPerFrame = 2;

        [Header("Spawn")]
        [Tooltip("Build the chunks under the player synchronously on Start, so there is ground on frame one.")]
        [SerializeField] private bool primeOnStart = true;

        [Range(0, 3)] [SerializeField] private int primeRadiusInChunks = 1;

        [Header("Props")]
        [SerializeField] private PropSpawner propSpawner;

        private readonly Dictionary<Vector2Int, TerrainChunk> _active = new Dictionary<Vector2Int, TerrainChunk>();
        private readonly Stack<TerrainChunk> _pool = new Stack<TerrainChunk>();
        private readonly HashSet<Vector2Int> _pending = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> _desired = new HashSet<Vector2Int>();
        private readonly List<Vector2Int> _missing = new List<Vector2Int>();
        private readonly List<Vector2Int> _stale = new List<Vector2Int>();

        private readonly ConcurrentQueue<BuiltChunk> _completed = new ConcurrentQueue<BuiltChunk>();
        private readonly ConcurrentQueue<string> _failures = new ConcurrentQueue<string>();

        private NoiseGenerator _noise;
        private BiomeSelector.Snapshot[] _biomeTable;
        private WorldParams _params;
        private Transform _container;
        private int _inFlight;
        private Vector2Int _lastPlayerChunk = new Vector2Int(int.MinValue, int.MinValue);
        private bool _ready;

        public float ChunkSize => settings.chunkSize;
        public WorldSettings Settings => settings;

        private readonly struct BuiltChunk
        {
            public readonly Vector2Int Coord;
            public readonly ChunkMeshBuilder.MeshData Data;

            public BuiltChunk(Vector2Int coord, ChunkMeshBuilder.MeshData data)
            {
                Coord = coord;
                Data = data;
            }
        }

        private void OnEnable()
        {
            Rebuild();
        }

        private void OnDisable()
        {
            _ready = false;
        }

        /// <summary>Re-reads settings and biomes, and discards everything generated.</summary>
        public void Rebuild()
        {
            ClearAll();

            _params = settings.ToParams();
            _noise = new NoiseGenerator(_params.Seed);
            _biomeTable = BiomeSelector.BuildTable(biomes);

            if (_biomeTable.Length == 0)
            {
                Debug.LogWarning(
                    "[WorldGen] No biomes assigned. The world will generate as flat magenta. " +
                    "Run Tools > WorldGen > Create 8 Default Biomes and assign them to this component.",
                    this);
            }

            EnsureMaterial();
            EnsureContainer();

            _lastPlayerChunk = new Vector2Int(int.MinValue, int.MinValue);
            _ready = true;
        }

        private void Start()
        {
            if (!primeOnStart)
            {
                return;
            }

            Transform target = ResolveTarget();
            PrimeAt(target != null ? target.position : Vector3.zero, primeRadiusInChunks);
        }

        /// <summary>
        /// Builds and colliders the chunks around a position synchronously.
        /// </summary>
        /// <remarks>
        /// Blocks, deliberately. This runs once at startup, where a few frames
        /// of hitch is invisible behind a loading screen and the alternative is
        /// the player falling out of the world.
        /// </remarks>
        public void PrimeAt(Vector3 worldPosition, int radiusInChunks = 1)
        {
            if (!_ready)
            {
                Rebuild();
            }

            Vector2Int centre = WorldToChunk(worldPosition);

            for (int dz = -radiusInChunks; dz <= radiusInChunks; dz++)
            {
                for (int dx = -radiusInChunks; dx <= radiusInChunks; dx++)
                {
                    var coord = new Vector2Int(centre.x + dx, centre.y + dz);
                    if (_active.ContainsKey(coord))
                    {
                        continue;
                    }

                    ChunkMeshBuilder.MeshData data =
                        ChunkMeshBuilder.Build(_params, _noise, _biomeTable, coord.x, coord.y);

                    TerrainChunk chunk = Rent();
                    chunk.Apply(coord, _params.ChunkSize, data);
                    chunk.SetColliderEnabled(true);
                    _active[coord] = chunk;

                    if (propSpawner != null)
                    {
                        propSpawner.Populate(chunk, _params, _noise, biomes, _biomeTable);
                    }
                }
            }
        }

        /// <summary>Ground height at an X/Z, in metres relative to sea level.</summary>
        /// <remarks>
        /// Pure arithmetic over the noise -- no collider, no chunk and no
        /// physics needed, so it answers before anything has been generated.
        /// That is what makes it usable for placing things at edit time.
        /// </remarks>
        public float SampleGroundHeight(float x, float z)
        {
            if (!_ready)
            {
                Rebuild();
            }

            return ChunkMeshBuilder.SampleHeight(_params, _noise, _biomeTable, x, z);
        }

        /// <summary>Finds dry, reasonably flat ground near a position.</summary>
        /// <remarks>
        /// With the archipelago mask on, roughly half the world is ocean, so the
        /// origin is as likely as not to be underwater. Searching outward in
        /// rings keeps the spawn as close to the requested point as the terrain
        /// allows, rather than jumping somewhere arbitrary.
        /// </remarks>
        public bool TryFindLandSpawn(Vector3 near, float searchRadius, float minimumHeight, out Vector3 spawn)
        {
            if (!_ready)
            {
                Rebuild();
            }

            const int Samples = 16;
            float step = Mathf.Max(4f, _params.ChunkSize * 0.25f);

            for (float radius = 0f; radius <= searchRadius; radius += step)
            {
                int count = radius <= 0f ? 1 : Samples;

                for (int i = 0; i < count; i++)
                {
                    float angle = i / (float)count * Mathf.PI * 2f;
                    float x = near.x + Mathf.Cos(angle) * radius;
                    float z = near.z + Mathf.Sin(angle) * radius;

                    float height = SampleGroundHeight(x, z);
                    if (height < minimumHeight)
                    {
                        continue;
                    }

                    // Reject slopes. Spawning on a steep face means sliding the
                    // moment control is handed over.
                    float probe = 2f;
                    float dx = SampleGroundHeight(x + probe, z) - height;
                    float dz = SampleGroundHeight(x, z + probe) - height;

                    if (Mathf.Abs(dx) > probe || Mathf.Abs(dz) > probe)
                    {
                        continue;
                    }

                    spawn = new Vector3(x, height, z);
                    return true;
                }
            }

            spawn = new Vector3(near.x, SampleGroundHeight(near.x, near.z), near.z);
            return false;
        }

        private void Update()
        {
            if (!_ready)
            {
                return;
            }

            ReportFailures();

            Transform target = ResolveTarget();
            if (target == null)
            {
                return;
            }

            Vector2Int current = WorldToChunk(target.position);

            if (current != _lastPlayerChunk)
            {
                _lastPlayerChunk = current;
                RefreshDesiredSet(current);
                RecycleOutOfRange();
            }

            DispatchBuilds(current);
            DrainCompleted();
            RefreshColliders(current);
        }

        // -------------------------------------------------------------------

        public Vector2Int WorldToChunk(Vector3 worldPosition)
        {
            // FloorToInt, not a cast. A cast truncates towards zero, so every
            // chunk straddling a negative axis maps to the wrong coordinate and
            // the world is subtly mirrored on two sides of the origin.
            return new Vector2Int(
                Mathf.FloorToInt(worldPosition.x / _params.ChunkSize),
                Mathf.FloorToInt(worldPosition.z / _params.ChunkSize));
        }

        private void RefreshDesiredSet(Vector2Int centre)
        {
            _desired.Clear();

            int r = viewDistanceInChunks;
            int rSquared = r * r;

            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    // Circular, not square. A square radius generates ~27% more
                    // chunks than are ever visible, all of them in the corners
                    // where the player is least likely to look.
                    if (dx * dx + dz * dz > rSquared)
                    {
                        continue;
                    }

                    _desired.Add(new Vector2Int(centre.x + dx, centre.y + dz));
                }
            }
        }

        private void DispatchBuilds(Vector2Int centre)
        {
            if (_inFlight >= maxConcurrentBuilds)
            {
                return;
            }

            _missing.Clear();

            foreach (Vector2Int coord in _desired)
            {
                if (!_active.ContainsKey(coord) && !_pending.Contains(coord))
                {
                    _missing.Add(coord);
                }
            }

            if (_missing.Count == 0)
            {
                return;
            }

            // Nearest first. The chunk under the player's feet matters more than
            // one at the edge of view, and on a fast traverse the far ones are
            // often discarded before they are ever needed.
            _missing.Sort((a, b) =>
                SquaredChunkDistance(a, centre).CompareTo(SquaredChunkDistance(b, centre)));

            int slots = maxConcurrentBuilds - _inFlight;
            for (int i = 0; i < _missing.Count && slots > 0; i++, slots--)
            {
                RequestChunk(_missing[i]);
            }
        }

        private void RequestChunk(Vector2Int coord)
        {
            _pending.Add(coord);
            Interlocked.Increment(ref _inFlight);

            // Captured by value into locals first. Reading the fields from
            // inside the task would race with Rebuild() replacing them.
            WorldParams p = _params;
            NoiseGenerator noise = _noise;
            BiomeSelector.Snapshot[] table = _biomeTable;

            Task.Run(() =>
            {
                try
                {
                    ChunkMeshBuilder.MeshData data = ChunkMeshBuilder.Build(p, noise, table, coord.x, coord.y);
                    _completed.Enqueue(new BuiltChunk(coord, data));
                }
                catch (Exception e)
                {
                    // An exception inside Task.Run is swallowed by default --
                    // it surfaces nowhere, and the symptom is a chunk that
                    // simply never appears. Queue it for the main thread, which
                    // is the only place Debug.Log is reliable.
                    _failures.Enqueue($"Chunk {coord.x},{coord.y} failed: {e}");
                }
                finally
                {
                    Interlocked.Decrement(ref _inFlight);
                }
            });
        }

        private void DrainCompleted()
        {
            int uploaded = 0;

            while (uploaded < maxUploadsPerFrame && _completed.TryDequeue(out BuiltChunk built))
            {
                _pending.Remove(built.Coord);

                // The player may have walked away while this was building.
                if (!_desired.Contains(built.Coord))
                {
                    continue;
                }

                TerrainChunk chunk = Rent();
                chunk.Apply(built.Coord, _params.ChunkSize, built.Data);
                _active[built.Coord] = chunk;

                if (propSpawner != null)
                {
                    propSpawner.Populate(chunk, _params, _noise, biomes, _biomeTable);
                }

                uploaded++;
            }
        }

        private void RecycleOutOfRange()
        {
            _stale.Clear();

            foreach (KeyValuePair<Vector2Int, TerrainChunk> entry in _active)
            {
                if (!_desired.Contains(entry.Key))
                {
                    _stale.Add(entry.Key);
                }
            }

            for (int i = 0; i < _stale.Count; i++)
            {
                TerrainChunk chunk = _active[_stale[i]];
                _active.Remove(_stale[i]);

                if (propSpawner != null)
                {
                    propSpawner.Release(chunk);
                }

                chunk.Recycle();
                _pool.Push(chunk);
            }
        }

        private void RefreshColliders(Vector2Int centre)
        {
            int r = colliderDistanceInChunks;
            int rSquared = r * r;

            foreach (KeyValuePair<Vector2Int, TerrainChunk> entry in _active)
            {
                entry.Value.SetColliderEnabled(SquaredChunkDistance(entry.Key, centre) <= rSquared);
            }
        }

        private static int SquaredChunkDistance(Vector2Int a, Vector2Int b)
        {
            int dx = a.x - b.x;
            int dz = a.y - b.y;
            return dx * dx + dz * dz;
        }

        // -------------------------------------------------------------------

        private TerrainChunk Rent()
        {
            if (_pool.Count > 0)
            {
                TerrainChunk pooled = _pool.Pop();
                pooled.gameObject.SetActive(true);
                return pooled;
            }

            var go = new GameObject("Chunk");
            go.transform.SetParent(_container, false);

            var chunk = go.AddComponent<TerrainChunk>();
            chunk.Configure(terrainMaterial);
            return chunk;
        }

        private Transform ResolveTarget()
        {
            if (playerTransform != null)
            {
                return playerTransform;
            }

            Camera main = Camera.main;
            if (main != null)
            {
                playerTransform = main.transform;
                return playerTransform;
            }

            return null;
        }

        private void EnsureMaterial()
        {
            if (terrainMaterial != null)
            {
                return;
            }

            Shader shader = Shader.Find("ProceduralWorld/VertexColorLit");
            if (shader == null)
            {
                Debug.LogError(
                    "[WorldGen] Shader 'ProceduralWorld/VertexColorLit' not found. " +
                    "Terrain will render with the error shader.", this);
                return;
            }

            terrainMaterial = new Material(shader) { name = "WorldGen Terrain (generated)" };
        }

        private void EnsureContainer()
        {
            if (_container != null)
            {
                return;
            }

            var go = new GameObject("Chunks");
            go.transform.SetParent(transform, false);
            _container = go.transform;
        }

        private void ReportFailures()
        {
            while (_failures.TryDequeue(out string message))
            {
                Debug.LogError($"[WorldGen] {message}", this);
            }
        }

        /// <summary>Destroys every generated object and empties the pool.</summary>
        public void ClearAll()
        {
            _active.Clear();
            _pool.Clear();
            _pending.Clear();
            _desired.Clear();

            while (_completed.TryDequeue(out _)) { }

            if (propSpawner != null)
            {
                propSpawner.ReleaseAll();
            }

            if (_container != null)
            {
                DestroyObject(_container.gameObject);
                _container = null;
            }

            // Anything left from a previous session or a domain reload.
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name == "Chunks")
                {
                    DestroyObject(child.gameObject);
                }
            }
        }

        private static void DestroyObject(GameObject go)
        {
            if (Application.isPlaying)
            {
                Destroy(go);
            }
            else
            {
                DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Builds a block of chunks around the origin synchronously, for the
        /// Edit Mode preview button.
        /// </summary>
        /// <remarks>
        /// Synchronous on purpose. Update does not run in Edit Mode, so there is
        /// nothing to drain an async queue -- the chunks would be built and then
        /// sit in the queue forever while the Inspector reported success.
        /// </remarks>
        public void GeneratePreview(int radiusInChunks)
        {
            Rebuild();

            for (int dz = -radiusInChunks; dz <= radiusInChunks; dz++)
            {
                for (int dx = -radiusInChunks; dx <= radiusInChunks; dx++)
                {
                    var coord = new Vector2Int(dx, dz);
                    ChunkMeshBuilder.MeshData data =
                        ChunkMeshBuilder.Build(_params, _noise, _biomeTable, coord.x, coord.y);

                    TerrainChunk chunk = Rent();
                    chunk.Apply(coord, _params.ChunkSize, data);
                    _active[coord] = chunk;

                    if (propSpawner != null)
                    {
                        propSpawner.Populate(chunk, _params, _noise, biomes, _biomeTable);
                    }
                }
            }

            Debug.Log(
                $"[WorldGen] Previewed {(radiusInChunks * 2 + 1) * (radiusInChunks * 2 + 1)} chunks " +
                $"around the origin at seed {_params.Seed}.", this);
        }
    }
}
