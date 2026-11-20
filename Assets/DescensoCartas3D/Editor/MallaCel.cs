using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Constructor de mallas de caras planas (cada cara con su normal, como pide el sombreado cel) a partir de piezas
    /// sencillas: cajas, prismas, troncos, tornos, arcos apuntados y rocas. Cada cara se orienta sola hacia fuera del
    /// punto <see cref="Dentro"/>, así que el orden de los vértices no importa al construir.
    /// </summary>
    public sealed class MallaCel
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();

        /// <summary>Transformación que se aplica a todo lo que se añada a continuación.</summary>
        public Matrix4x4 Matriz = Matrix4x4.identity;
        /// <summary>Color de vértice (multiplica el tono del material) de lo que se añada a continuación.</summary>
        public Color Tono = Color.white;
        /// <summary>Punto interior de la pieza actual, en el espacio previo a <see cref="Matriz"/>.</summary>
        public Vector3 Dentro;

        public int Triangulos => _triangles.Count / 3;

        public void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(normal, (a + b + c) / 3f - Dentro) < 0f)
            {
                Vector3 swap = b; b = c; c = swap;
                normal = -normal;
            }
            Vector3 wa = Matriz.MultiplyPoint3x4(a), wb = Matriz.MultiplyPoint3x4(b), wc = Matriz.MultiplyPoint3x4(c);
            Vector3 wn = Vector3.Cross(wb - wa, wc - wa).normalized;
            if (Vector3.Dot(wn, Matriz.MultiplyVector(normal)) < 0f)
            {
                // Una matriz con escala negativa invierte el giro de la cara: se corrige aquí.
                Vector3 swap = wb; wb = wc; wc = swap;
                wn = -wn;
            }
            int index = _vertices.Count;
            _vertices.Add(wa); _vertices.Add(wb); _vertices.Add(wc);
            _normals.Add(wn); _normals.Add(wn); _normals.Add(wn);
            _colors.Add(Tono); _colors.Add(Tono); _colors.Add(Tono);
            _uvs.Add(Vector2.zero); _uvs.Add(Vector2.zero); _uvs.Add(Vector2.zero);
            _triangles.Add(index); _triangles.Add(index + 1); _triangles.Add(index + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Tri(a, b, c);
            Tri(a, c, d);
        }

        /// <summary>Cara poligonal convexa (abanico desde su centro).</summary>
        public void Cara(IList<Vector3> points)
        {
            Vector3 center = Vector3.zero;
            for (int i = 0; i < points.Count; i++) center += points[i];
            center /= points.Count;
            for (int i = 0; i < points.Count; i++) Tri(center, points[i], points[(i + 1) % points.Count]);
        }

        public void Caja(Vector3 center, Vector3 size)
        {
            Vector3 previous = Dentro;
            Dentro = center;
            Vector3 h = size * 0.5f;
            Vector3[] p =
            {
                center + new Vector3(-h.x, -h.y, -h.z), center + new Vector3(h.x, -h.y, -h.z), center + new Vector3(h.x, -h.y, h.z), center + new Vector3(-h.x, -h.y, h.z),
                center + new Vector3(-h.x, h.y, -h.z), center + new Vector3(h.x, h.y, -h.z), center + new Vector3(h.x, h.y, h.z), center + new Vector3(-h.x, h.y, h.z)
            };
            Quad(p[0], p[1], p[2], p[3]); Quad(p[4], p[5], p[6], p[7]);
            Quad(p[0], p[1], p[5], p[4]); Quad(p[1], p[2], p[6], p[5]);
            Quad(p[2], p[3], p[7], p[6]); Quad(p[3], p[0], p[4], p[7]);
            Dentro = previous;
        }

        /// <summary>Tronco: el polígono (en XZ) escalado de <paramref name="scale0"/> a <paramref name="scale1"/> entre dos alturas.</summary>
        public void Tronco(IList<Vector2> polygon, Vector3 center, float y0, float y1, float scale0, float scale1, bool capBottom = true, bool capTop = true, Color? capTone = null)
        {
            Vector3 previous = Dentro;
            Dentro = center + new Vector3(0f, (y0 + y1) * 0.5f, 0f);
            int n = polygon.Count;
            var bottom = new Vector3[n];
            var top = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                bottom[i] = center + new Vector3(polygon[i].x * scale0, y0, polygon[i].y * scale0);
                top[i] = center + new Vector3(polygon[i].x * scale1, y1, polygon[i].y * scale1);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Quad(bottom[i], bottom[j], top[j], top[i]);
            }
            Color tone = Tono;
            if (capTone.HasValue) Tono = capTone.Value;
            if (capTop && scale1 > 1e-4f) Cara(top);
            Tono = tone;
            if (capBottom && scale0 > 1e-4f) Cara(bottom);
            Dentro = previous;
        }

        public void Prisma(IList<Vector2> polygon, Vector3 center, float y0, float y1, Color? capTone = null)
            => Tronco(polygon, center, y0, y1, 1f, 1f, true, true, capTone);

        public static Vector2[] Poligono(int sides, float radius, float startDegrees = 0f, float squashZ = 1f)
        {
            var points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = (startDegrees + i * 360f / sides) * Mathf.Deg2Rad;
                points[i] = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * squashZ);
            }
            return points;
        }

        /// <summary>Torno: anillos de radio y altura dados alrededor del eje Y.</summary>
        public void Torno(Vector3 center, float[] radii, float[] heights, int sides, float startDegrees = 0f)
        {
            Vector2[] unit = Poligono(sides, 1f, startDegrees);
            for (int i = 0; i < radii.Length - 1; i++)
                Tronco(unit, center, heights[i], heights[i + 1], radii[i], radii[i + 1], i == 0, i == radii.Length - 2);
        }

        /// <summary>
        /// Arco apuntado (ojiva de dos centros) como dovelas: luz <paramref name="halfSpan"/> a cada lado, arranque a
        /// la altura <paramref name="springY"/>, canto <paramref name="thickness"/> y fondo <paramref name="depth"/> en Z.
        /// </summary>
        public void ArcoApuntado(Vector3 center, float halfSpan, float springY, float thickness, float depth, int steps = 5)
        {
            Vector3 previous = Dentro;
            float radius = halfSpan * 2f;
            for (int side = -1; side <= 1; side += 2)
            {
                // Centro del arco en el arranque opuesto.
                Vector2 pivot = new Vector2(-side * halfSpan, springY);
                for (int i = 0; i < steps; i++)
                {
                    float a0 = Mathf.Lerp(0f, 60f, i / (float)steps) * Mathf.Deg2Rad, a1 = Mathf.Lerp(0f, 60f, (i + 1) / (float)steps) * Mathf.Deg2Rad;
                    Vector2 in0 = pivot + new Vector2(side * Mathf.Cos(a0), Mathf.Sin(a0)) * radius;
                    Vector2 in1 = pivot + new Vector2(side * Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
                    Vector2 out0 = pivot + new Vector2(side * Mathf.Cos(a0), Mathf.Sin(a0)) * (radius + thickness);
                    Vector2 out1 = pivot + new Vector2(side * Mathf.Cos(a1), Mathf.Sin(a1)) * (radius + thickness);
                    Vector3 Front(Vector2 p) => center + new Vector3(p.x, p.y, -depth * 0.5f);
                    Vector3 Back(Vector2 p) => center + new Vector3(p.x, p.y, depth * 0.5f);
                    Vector2 mid = (in0 + in1 + out0 + out1) * 0.25f;
                    Dentro = center + new Vector3(mid.x, mid.y, 0f);
                    Quad(Front(in0), Front(in1), Front(out1), Front(out0));
                    Quad(Back(in0), Back(in1), Back(out1), Back(out0));
                    Quad(Front(in0), Front(in1), Back(in1), Back(in0));
                    Quad(Front(out0), Front(out1), Back(out1), Back(out0));
                }
            }
            Dentro = previous;
        }

        /// <summary>
        /// Roca: icosfera deformada con ruido, de caras planas. <paramref name="flatTop"/> aplana la parte de arriba
        /// (isla flotante) y <paramref name="taper"/> estira y afila la de abajo.
        /// </summary>
        public void Roca(Vector3 center, Vector3 radii, int seed, int subdivisions = 1, float roughness = 0.32f, float flatTop = 2f, float taper = 0f)
        {
            Vector3 previous = Dentro;
            Dentro = center;
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var points = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < points.Count; i++) points[i] = points[i].normalized;
            var faces = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            for (int s = 0; s < subdivisions; s++)
            {
                var cache = new Dictionary<long, int>();
                var next = new List<int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int found)) return found;
                    points.Add(((points[a] + points[b]) * 0.5f).normalized);
                    cache[key] = points.Count - 1;
                    return points.Count - 1;
                }
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = next;
            }
            var random = new System.Random(seed);
            var shaped = new Vector3[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 d = points[i];
                float bump = 1f + ((float)random.NextDouble() - 0.5f) * 2f * roughness;
                Vector3 p = new Vector3(d.x * radii.x, d.y * radii.y, d.z * radii.z) * bump;
                if (p.y > flatTop) p.y = flatTop + (p.y - flatTop) * 0.12f;
                if (taper > 0f && p.y < 0f)
                {
                    float depth = Mathf.Clamp01(-p.y / radii.y);
                    p.x *= 1f - 0.6f * depth * depth;
                    p.z *= 1f - 0.6f * depth * depth;
                    p.y *= 1f + taper * depth;
                }
                shaped[i] = center + p;
            }
            for (int i = 0; i < faces.Count; i += 3) Tri(shaped[faces[i]], shaped[faces[i + 1]], shaped[faces[i + 2]]);
            Dentro = previous;
        }

        /// <summary>Añade un cuadrado con UV (para piezas pintadas): cuatro esquinas en orden y sus coordenadas.</summary>
        public void QuadUv(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 normal)
        {
            int index = _vertices.Count;
            Vector3[] p = { Matriz.MultiplyPoint3x4(a), Matriz.MultiplyPoint3x4(b), Matriz.MultiplyPoint3x4(c), Matriz.MultiplyPoint3x4(d) };
            Vector2[] u = { ua, ub, uc, ud };
            Vector3 wn = Matriz.MultiplyVector(normal).normalized;
            for (int i = 0; i < 4; i++) { _vertices.Add(p[i]); _normals.Add(wn); _colors.Add(Tono); _uvs.Add(u[i]); }
            bool flip = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), wn) < 0f;
            if (flip) _triangles.AddRange(new[] { index, index + 2, index + 1, index, index + 3, index + 2 });
            else _triangles.AddRange(new[] { index, index + 1, index + 2, index, index + 2, index + 3 });
        }

        /// <summary>
        /// Añade un triángulo con UV (para piezas pintadas por shader, como el suelo): tres esquinas en cualquier orden,
        /// sus coordenadas y la normal hacia la que mira. El giro se corrige solo para que la cara dé a esa normal.
        /// </summary>
        public void TriUv(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 normal)
        {
            int index = _vertices.Count;
            Vector3[] p = { Matriz.MultiplyPoint3x4(a), Matriz.MultiplyPoint3x4(b), Matriz.MultiplyPoint3x4(c) };
            Vector2[] u = { ua, ub, uc };
            Vector3 wn = Matriz.MultiplyVector(normal).normalized;
            for (int i = 0; i < 3; i++) { _vertices.Add(p[i]); _normals.Add(wn); _colors.Add(Tono); _uvs.Add(u[i]); }
            bool flip = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), wn) < 0f;
            if (flip) _triangles.AddRange(new[] { index, index + 2, index + 1 });
            else _triangles.AddRange(new[] { index, index + 1, index + 2 });
        }

        public Mesh Crear(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
