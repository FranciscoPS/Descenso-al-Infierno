using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    // One face table drives the mesh, labels, collider and result detection.
    public sealed class DiceGeometry
    {
        public readonly struct Face
        {
            public readonly int Value;
            public readonly Vector3 Normal;
            public readonly Vector3 Center;
            public readonly Vector3 Up;
            public readonly Vector3[] Vertices;

            public Face(int value, Vector3 normal, Vector3 center, Vector3 up, Vector3[] vertices)
            {
                Value = value;
                Normal = normal;
                Center = center;
                Up = up;
                Vertices = vertices;
            }
        }

        public IReadOnlyList<Face> Faces { get; }
        public IReadOnlyList<Vector3> Vertices { get; }
        /// <summary>The rotations that carry the solid onto itself, identity included: 24 for the d6 and the d8, 10 for the d10.</summary>
        public IReadOnlyList<Quaternion> Symmetries { get; }

        private DiceGeometry(List<Face> faces, List<Vector3> vertices, List<Quaternion> symmetries)
        {
            Faces = faces;
            Vertices = vertices;
            Symmetries = symmetries;
        }

        public static bool Supports(int sides) => sides == 6 || sides == 8 || sides == 10;

        public static DiceGeometry Create(int sides)
        {
            var normals = new List<Vector3>();
            if (sides == 6)
            {
                normals.AddRange(new[] { Vector3.up, Vector3.right, Vector3.forward,
                    Vector3.back, Vector3.left, Vector3.down });
            }
            else if (sides == 8)
            {
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                    normals.Add(new Vector3(x, y, z).normalized);
            }
            else if (sides == 10)
            {
                // Intersection of ten alternating planes: a pentagonal trapezohedron,
                // with ten congruent kite faces and a parallel opposite for every face.
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * Mathf.PI / 5f;
                    normals.Add(new Vector3(Mathf.Cos(angle), i % 2 == 0 ? 0.72f : -0.72f,
                        Mathf.Sin(angle)).normalized);
                }
            }
            else throw new ArgumentOutOfRangeException(nameof(sides), "Modelos disponibles: d6, d8 y d10.");

            var vertices = new List<Vector3>();
            for (int a = 0; a < normals.Count - 2; a++)
            for (int b = a + 1; b < normals.Count - 1; b++)
            for (int c = b + 1; c < normals.Count; c++)
            {
                Vector3 cross = Vector3.Cross(normals[b], normals[c]);
                float determinant = Vector3.Dot(normals[a], cross);
                if (Mathf.Abs(determinant) < 0.0001f) continue;
                Vector3 vertex = (cross + Vector3.Cross(normals[c], normals[a])
                    + Vector3.Cross(normals[a], normals[b])) / determinant;
                bool inside = true;
                for (int n = 0; n < normals.Count; n++)
                    if (Vector3.Dot(vertex, normals[n]) > 1.0001f) { inside = false; break; }
                if (!inside) continue;
                bool duplicate = vertices.Exists(v => (v - vertex).sqrMagnitude < 0.00001f);
                if (!duplicate) vertices.Add(vertex);
            }

            float radius = 0f;
            foreach (Vector3 v in vertices) radius = Mathf.Max(radius, v.magnitude);
            float scale = 0.72f / radius;
            var values = new int[sides];
            int nextValue = 1;
            for (int i = 0; i < sides; i++)
            {
                if (values[i] != 0) continue;
                values[i] = nextValue;
                for (int j = i + 1; j < sides; j++)
                    if (Vector3.Dot(normals[i], normals[j]) < -0.999f)
                        values[j] = sides + 1 - nextValue;
                nextValue++;
            }

            var faces = new List<Face>();
            for (int i = 0; i < normals.Count; i++)
            {
                Vector3 normal = normals[i];
                var polygon = vertices.FindAll(v => Mathf.Abs(Vector3.Dot(v, normal) - 1f) < 0.001f);
                Vector3 center = Vector3.zero;
                foreach (Vector3 v in polygon) center += v;
                center /= polygon.Count;
                Vector3 up = Vector3.ProjectOnPlane(Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up,
                    normal).normalized;
                Vector3 right = Vector3.Cross(up, normal);
                polygon.Sort((a, b) => Mathf.Atan2(Vector3.Dot(a - center, up), Vector3.Dot(a - center, right))
                    .CompareTo(Mathf.Atan2(Vector3.Dot(b - center, up), Vector3.Dot(b - center, right))));
                for (int p = 0; p < polygon.Count; p++) polygon[p] *= scale;
                faces.Add(new Face(values[i], normal, center * scale, up, polygon.ToArray()));
            }
            for (int i = 0; i < vertices.Count; i++) vertices[i] *= scale;

            // Symmetries: every rotation that takes one pair of normals to another pair at the same angle and
            // lands every normal on a normal (the last test drops the mirrored pairs of the d10).
            Vector3 axis = normals[0];
            Vector3 guide = normals.Find(candidate => Mathf.Abs(Vector3.Dot(axis, candidate)) < 0.999f);
            float guideDot = Vector3.Dot(axis, guide);
            Quaternion fromFrame = Quaternion.LookRotation(axis, guide);
            var symmetries = new List<Quaternion>();
            for (int i = 0; i < normals.Count; i++)
            for (int j = 0; j < normals.Count; j++)
            {
                if (i == j || Mathf.Abs(Vector3.Dot(normals[i], normals[j]) - guideDot) >= 0.0001f) continue;
                Quaternion rotation = Quaternion.LookRotation(normals[i], normals[j]) * Quaternion.Inverse(fromFrame);
                bool ontoItself = normals.TrueForAll(source =>
                    normals.Exists(target => Vector3.Dot(rotation * source, target) > 0.999f));
                if (ontoItself && !symmetries.Exists(known => Quaternion.Angle(known, rotation) < 0.1f))
                    symmetries.Add(rotation);
            }
            return new DiceGeometry(faces, vertices, symmetries);
        }

        /// <summary>
        /// The symmetry that carries the face numbered <paramref name="fromValue"/> onto the face numbered
        /// <paramref name="toValue"/>. Labels turned by it show <paramref name="fromValue"/> where the die has
        /// <paramref name="toValue"/>, and the solid itself does not change.
        /// </summary>
        public Quaternion SymmetryMapping(int fromValue, int toValue)
        {
            if (fromValue == toValue) return Quaternion.identity;
            Vector3 from = NormalOf(fromValue);
            Vector3 to = NormalOf(toValue);
            foreach (Quaternion symmetry in Symmetries)
                if (Vector3.Dot(symmetry * from, to) > 0.999f) return symmetry;
            throw new InvalidOperationException($"El d{Faces.Count} no tiene una simetría de la cara {fromValue} a la {toValue}.");
        }

        /// <summary>The number seen on the physical face <paramref name="faceValue"/> when the labels are turned by <paramref name="symmetry"/>.</summary>
        public int LabelOn(int faceValue, Quaternion symmetry)
        {
            Vector3 unturned = Quaternion.Inverse(symmetry) * NormalOf(faceValue);
            float best = float.NegativeInfinity;
            int label = 0;
            foreach (Face face in Faces)
            {
                float alignment = Vector3.Dot(face.Normal, unturned);
                if (alignment <= best) continue;
                best = alignment;
                label = face.Value;
            }
            return label;
        }

        private Vector3 NormalOf(int value)
        {
            foreach (Face face in Faces)
                if (face.Value == value) return face.Normal;
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        public Mesh CreateMesh()
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Face face in Faces)
            {
                int first = vertices.Count;
                foreach (Vector3 vertex in face.Vertices)
                {
                    vertices.Add(vertex);
                    normals.Add(face.Normal);
                }
                for (int i = 1; i < face.Vertices.Length - 1; i++)
                {
                    triangles.Add(first);
                    triangles.Add(first + i);
                    triangles.Add(first + i + 1);
                }
            }
            var mesh = new Mesh { name = $"D{Faces.Count}_NumberedHull" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public bool TryReadTopFace(Quaternion rotation, out int value, float minimumAlignment = 0.985f)
        {
            float best = -1f;
            value = 0;
            foreach (Face face in Faces)
            {
                float alignment = Vector3.Dot(rotation * face.Normal, Vector3.up);
                if (alignment <= best) continue;
                best = alignment;
                value = face.Value;
            }
            return best >= minimumAlignment;
        }

        public float LowestPoint(Vector3 position, Quaternion rotation)
        {
            float lowest = float.PositiveInfinity;
            foreach (Vector3 vertex in Vertices)
                lowest = Mathf.Min(lowest, (position + rotation * vertex).y);
            return lowest;
        }
    }
}
