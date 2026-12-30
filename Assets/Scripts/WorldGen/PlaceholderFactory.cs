using System.Collections.Generic;
using UnityEngine;

namespace ProceduralWorld
{
    /// <summary>
    /// Builds the stand-in prop shapes used until real art exists.
    /// </summary>
    /// <remarks>
    /// These are deliberately crude but distinguishable. The point of a
    /// placeholder is to answer "is the scattering working, and does this biome
    /// read differently from its neighbour" -- a grey capsule everywhere
    /// answers neither.
    ///
    /// Primitives created with CreatePrimitive come with a Collider attached.
    /// They are destroyed here: a few hundred props per chunk, each with a
    /// capsule collider, costs far more than the terrain itself and buys
    /// nothing, since nothing collides with a bush.
    /// </remarks>
    public static class PlaceholderFactory
    {
        private static readonly Dictionary<int, Material> MaterialCache = new Dictionary<int, Material>();

        public static GameObject Build(PlaceholderStyle style, Color tint)
        {
            var root = new GameObject($"Placeholder_{style}");

            switch (style)
            {
                case PlaceholderStyle.ConiferTree:
                    AddCylinder(root, Vector3.up * 0.6f, new Vector3(0.14f, 0.6f, 0.14f), Bark());
                    AddCone(root, Vector3.up * 1.9f, 1.5f, 0.95f, tint);
                    AddCone(root, Vector3.up * 2.7f, 1.2f, 0.7f, tint);
                    AddCone(root, Vector3.up * 3.4f, 0.85f, 0.5f, tint);
                    break;

                case PlaceholderStyle.BroadleafTree:
                    AddCylinder(root, Vector3.up * 0.9f, new Vector3(0.18f, 0.9f, 0.18f), Bark());
                    AddSphere(root, Vector3.up * 2.4f, new Vector3(1.9f, 1.5f, 1.9f), tint);
                    AddSphere(root, new Vector3(0.5f, 2.9f, -0.3f), Vector3.one * 1.2f, tint);
                    break;

                case PlaceholderStyle.CrookedWillow:
                    AddCylinder(root, Vector3.up * 0.8f, new Vector3(0.16f, 0.8f, 0.16f), Bark(), new Vector3(9f, 0f, 6f));
                    AddSphere(root, new Vector3(0.25f, 2.1f, 0.15f), new Vector3(1.7f, 1.0f, 1.7f), tint);
                    AddSphere(root, new Vector3(-0.5f, 1.7f, 0.4f), new Vector3(1.1f, 0.7f, 1.1f), tint);
                    break;

                case PlaceholderStyle.ReedCluster:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f;
                        float r = 0.18f + (i % 3) * 0.09f;
                        AddCylinder(root,
                            new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * r, 0.65f, Mathf.Sin(a * Mathf.Deg2Rad) * r),
                            new Vector3(0.035f, 0.65f, 0.035f), tint,
                            new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 11f, 0f, Mathf.Cos(a * Mathf.Deg2Rad) * 11f));
                    }
                    break;

                case PlaceholderStyle.Boulder:
                case PlaceholderStyle.MossyRock:
                case PlaceholderStyle.SandstoneRock:
                    // Overlapping rotated cubes read as faceted stone, and match
                    // the flat-shaded terrain better than a smooth sphere does.
                    AddCube(root, Vector3.up * 0.35f, new Vector3(1.1f, 0.7f, 0.95f), tint, new Vector3(12f, 24f, 8f));
                    AddCube(root, new Vector3(0.35f, 0.25f, -0.2f), new Vector3(0.7f, 0.5f, 0.6f), tint, new Vector3(-18f, 52f, 14f));
                    break;

                case PlaceholderStyle.Cactus:
                    AddCylinder(root, Vector3.up * 1.0f, new Vector3(0.22f, 1.0f, 0.22f), tint);
                    AddCylinder(root, new Vector3(0.34f, 1.25f, 0f), new Vector3(0.12f, 0.42f, 0.12f), tint, new Vector3(0f, 0f, -34f));
                    AddCylinder(root, new Vector3(-0.32f, 1.5f, 0f), new Vector3(0.11f, 0.36f, 0.11f), tint, new Vector3(0f, 0f, 30f));
                    break;

                case PlaceholderStyle.ObsidianSpike:
                    AddCone(root, Vector3.up * 1.4f, 0.55f, 2.8f, tint, sides: 5);
                    AddCone(root, new Vector3(0.4f, 0.7f, 0.25f), 0.3f, 1.4f, tint, sides: 5, tilt: new Vector3(14f, 0f, -12f));
                    break;

                case PlaceholderStyle.MagmaVent:
                    AddCube(root, Vector3.up * 0.3f, new Vector3(1.2f, 0.55f, 1.1f),
                        new Color(0.10f, 0.09f, 0.11f), new Vector3(6f, 31f, -4f));
                    // Emissive, so Bloom catches it the same way it catches the
                    // lava triangles in the terrain mesh.
                    AddSphere(root, Vector3.up * 0.62f, new Vector3(0.6f, 0.3f, 0.55f), tint, emissive: true);
                    break;

                case PlaceholderStyle.CloudPuff:
                    AddSphere(root, Vector3.zero, Vector3.one * 1.9f, tint);
                    AddSphere(root, new Vector3(0.9f, -0.2f, 0.25f), Vector3.one * 1.3f, tint);
                    AddSphere(root, new Vector3(-0.8f, -0.15f, -0.3f), Vector3.one * 1.45f, tint);
                    break;

                case PlaceholderStyle.SkyCrystal:
                    // Two cones base to base: a bipyramid, the cheapest shape
                    // that reads as "crystal" rather than "cone".
                    AddCone(root, Vector3.up * 1.6f, 0.4f, 1.8f, tint, sides: 6, emissive: true);
                    AddCone(root, Vector3.up * 1.5f, 0.4f, -1.5f, tint, sides: 6, emissive: true);
                    break;

                default:
                    AddSphere(root, Vector3.up * 0.4f, new Vector3(0.9f, 0.7f, 0.9f), tint);
                    break;
            }

            return root;
        }

        private static Color Bark()
        {
            return new Color(0.28f, 0.20f, 0.14f);
        }

        // -------------------------------------------------------------------

        private static void AddCylinder(GameObject root, Vector3 position, Vector3 scale, Color tint, Vector3 tilt = default)
        {
            AddPrimitive(root, PrimitiveType.Cylinder, position, scale, tint, tilt, false);
        }

        private static void AddSphere(GameObject root, Vector3 position, Vector3 scale, Color tint, Vector3 tilt = default, bool emissive = false)
        {
            AddPrimitive(root, PrimitiveType.Sphere, position, scale, tint, tilt, emissive);
        }

        private static void AddCube(GameObject root, Vector3 position, Vector3 scale, Color tint, Vector3 tilt = default)
        {
            AddPrimitive(root, PrimitiveType.Cube, position, scale, tint, tilt, false);
        }

        private static void AddPrimitive(
            GameObject root, PrimitiveType type, Vector3 position, Vector3 scale, Color tint, Vector3 tilt, bool emissive)
        {
            GameObject go = GameObject.CreatePrimitive(type);

            // CreatePrimitive attaches a Collider. Hundreds of props per chunk
            // each carrying one is a physics bill for nothing.
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(tilt);
            go.transform.localScale = scale;

            go.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial(tint, emissive);
        }

        private static void AddCone(
            GameObject root, Vector3 position, float radius, float height, Color tint,
            int sides = 7, Vector3 tilt = default, bool emissive = false)
        {
            var go = new GameObject("Cone");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(tilt);

            go.AddComponent<MeshFilter>().sharedMesh = BuildCone(sides, radius, height);
            go.AddComponent<MeshRenderer>().sharedMaterial = GetMaterial(tint, emissive);
        }

        /// <summary>A flat-shaded cone. Unity has no cone primitive.</summary>
        /// <remarks>
        /// Unshared vertices again, for the same reason as the terrain: shared
        /// ones average their normals and the cone comes out looking like a
        /// smooth ice-cream swirl rather than a faceted low-poly shape.
        /// </remarks>
        private static Mesh BuildCone(int sides, float radius, float height)
        {
            sides = Mathf.Max(3, sides);

            var vertices = new List<Vector3>(sides * 6);
            var triangles = new List<int>(sides * 6);

            Vector3 apex = new Vector3(0f, height * 0.5f, 0f);
            Vector3 centre = new Vector3(0f, -height * 0.5f, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2f;
                float a1 = (float)(i + 1) / sides * Mathf.PI * 2f;

                var p0 = new Vector3(Mathf.Cos(a0) * radius, centre.y, Mathf.Sin(a0) * radius);
                var p1 = new Vector3(Mathf.Cos(a1) * radius, centre.y, Mathf.Sin(a1) * radius);

                int baseIndex = vertices.Count;

                // Side.
                vertices.Add(apex);
                vertices.Add(p1);
                vertices.Add(p0);
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 1);
                triangles.Add(baseIndex + 2);

                // Base fan, wound the other way so it faces down.
                vertices.Add(centre);
                vertices.Add(p0);
                vertices.Add(p1);
                triangles.Add(baseIndex + 3);
                triangles.Add(baseIndex + 4);
                triangles.Add(baseIndex + 5);
            }

            var mesh = new Mesh { name = $"Cone{sides}" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material GetMaterial(Color tint, bool emissive)
        {
            int key = tint.GetHashCode() ^ (emissive ? 1 : 0);

            if (MaterialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = emissive ? "Placeholder (emissive)" : "Placeholder" };

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", tint);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", tint);
            }

            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

                // Above 1 so Bloom has something to work with, exactly as the
                // terrain's lava triangles do.
                material.SetColor("_EmissionColor", tint * 3.5f);
            }

            MaterialCache[key] = material;
            return material;
        }
    }
}
