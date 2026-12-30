using UnityEngine;

namespace ProceduralWorld
{
    /// <summary>
    /// One pooled chunk: a GameObject, a reused Mesh, and an optional collider.
    /// </summary>
    /// <remarks>
    /// The Mesh is created once and refilled, never replaced. Allocating a new
    /// Mesh per chunk is the single biggest source of hitching in a streaming
    /// world: meshes are native allocations that only the GC can release, so a
    /// player walking in a straight line produces a steady drip of garbage and
    /// a collection spike every few seconds. Clear-and-refill keeps the native
    /// buffer and costs nothing.
    ///
    /// MarkDynamic tells Unity this mesh is rewritten often, so it keeps it in a
    /// buffer suited to frequent CPU writes rather than re-optimising for static
    /// GPU residency on every upload.
    /// </remarks>
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class TerrainChunk : MonoBehaviour
    {
        public Vector2Int Coord { get; private set; }

        private Mesh _mesh;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private MeshCollider _collider;
        private bool _colliderActive;

        public ChunkMeshBuilder.MeshData LatestData { get; private set; }

        private void EnsureComponents()
        {
            if (_mesh != null)
            {
                return;
            }

            _filter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();

            _mesh = new Mesh { name = "ChunkMesh" };
            _mesh.MarkDynamic();

            _filter.sharedMesh = _mesh;
        }

        public void Configure(Material material)
        {
            EnsureComponents();
            _renderer.sharedMaterial = material;
        }

        /// <summary>Uploads built geometry. Main thread only.</summary>
        public void Apply(Vector2Int coord, float chunkSize, ChunkMeshBuilder.MeshData data)
        {
            EnsureComponents();

            Coord = coord;
            LatestData = data;

            transform.position = new Vector3(coord.x * chunkSize, 0f, coord.y * chunkSize);
            gameObject.name = $"Chunk {coord.x},{coord.y}";

            // Clear before assigning. Writing a smaller vertex array over a
            // larger existing one while the old triangle array is still bound
            // throws "index out of bounds" from inside Unity, which reads like
            // a corrupt mesh rather than an ordering mistake.
            _mesh.Clear();
            _mesh.vertices = data.Vertices;
            _mesh.triangles = data.Triangles;
            _mesh.colors = data.Colors;
            _mesh.uv = data.Uv0;

            // Unshared vertices plus RecalculateNormals is what produces flat
            // shading: each triangle's three vertices get that triangle's face
            // normal, with nothing to average against.
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();

            if (_colliderActive)
            {
                RefreshCollider();
            }
        }

        /// <summary>
        /// Colliders are only worth cooking near the player.
        /// </summary>
        /// <remarks>
        /// Baking a MeshCollider is far more expensive than building the mesh
        /// itself, and a chunk eight hundred metres away has nothing to collide
        /// with. Assigning sharedMesh is what triggers the bake, so it is done
        /// once on the way in and the collider is disabled rather than
        /// reassigned on the way out.
        /// </remarks>
        public void SetColliderEnabled(bool enable)
        {
            if (enable == _colliderActive)
            {
                return;
            }

            _colliderActive = enable;

            if (enable)
            {
                if (_collider == null)
                {
                    _collider = gameObject.AddComponent<MeshCollider>();
                }

                RefreshCollider();
                _collider.enabled = true;
                return;
            }

            if (_collider != null)
            {
                _collider.enabled = false;
            }
        }

        private void RefreshCollider()
        {
            if (_collider == null)
            {
                return;
            }

            _collider.sharedMesh = null;
            _collider.sharedMesh = _mesh;
        }

        public void Recycle()
        {
            SetColliderEnabled(false);
            LatestData = null;
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_mesh == null)
            {
                return;
            }

            // The mesh is created in code, so nothing else will ever free it.
            if (Application.isPlaying)
            {
                Destroy(_mesh);
            }
            else
            {
                DestroyImmediate(_mesh);
            }
        }
    }
}
