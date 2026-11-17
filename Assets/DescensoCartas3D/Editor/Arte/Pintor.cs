// Pintor: lienzo, color, ruido, distancias y PNG en C# puro (sin UnityEngine), para poder generar las texturas
// pintadas del juego tanto desde el menú de Unity como desde una consola de .NET durante la iteración de arte.
using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;

namespace DescensoCartas3D.Arte
{
    public struct V2
    {
        public float x, y;
        public V2(float x, float y) { this.x = x; this.y = y; }
        public static V2 operator +(V2 a, V2 b) => new V2(a.x + b.x, a.y + b.y);
        public static V2 operator -(V2 a, V2 b) => new V2(a.x - b.x, a.y - b.y);
        public static V2 operator -(V2 a) => new V2(-a.x, -a.y);
        public static V2 operator *(V2 a, float s) => new V2(a.x * s, a.y * s);
        public static V2 operator *(float s, V2 a) => new V2(a.x * s, a.y * s);
        public static V2 operator /(V2 a, float s) => new V2(a.x / s, a.y / s);
        public float Length => MathF.Sqrt(x * x + y * y);
        public V2 Normalized { get { float l = Length; return l > 1e-8f ? this / l : new V2(0f, 0f); } }
        public V2 Perp => new V2(-y, x);
        public static float Dot(V2 a, V2 b) => a.x * b.x + a.y * b.y;
        public static float Cross(V2 a, V2 b) => a.x * b.y - a.y * b.x;
        public static V2 Lerp(V2 a, V2 b, float t) => new V2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
        public V2 Rotated(float radians)
        {
            float c = MathF.Cos(radians), s = MathF.Sin(radians);
            return new V2(x * c - y * s, x * s + y * c);
        }
        public static V2 Polar(float radians, float radius = 1f) => new V2(MathF.Cos(radians) * radius, MathF.Sin(radians) * radius);
    }

    /// <summary>Color lineal-en-sRGB (se guarda tal cual en el PNG) con alfa sin premultiplicar.</summary>
    public struct Col
    {
        public float r, g, b, a;
        public Col(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static readonly Col Clear = new Col(0f, 0f, 0f, 0f);
        public static readonly Col White = new Col(1f, 1f, 1f, 1f);
        public static readonly Col Black = new Col(0f, 0f, 0f, 1f);

        public static Col Hex(string hex, float alpha = 1f)
        {
            if (hex.StartsWith("#")) hex = hex.Substring(1);
            int v = Convert.ToInt32(hex, 16);
            return new Col(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, alpha);
        }

        public static Col Lerp(Col a, Col b, float t)
        {
            t = M.Sat(t);
            return new Col(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
        }

        public Col WithAlpha(float alpha) => new Col(r, g, b, alpha);
        public Col Mul(float k) => new Col(r * k, g * k, b * k, a);
        public Col Tint(Col c) => new Col(r * c.r, g * c.g, b * c.b, a);

        /// <summary>Mezcla "encima": <paramref name="top"/> sobre este color, con cobertura adicional.</summary>
        public Col Under(Col top, float coverage = 1f)
        {
            float ta = M.Sat(top.a * coverage);
            if (ta <= 0f) return this;
            float outA = ta + a * (1f - ta);
            if (outA <= 1e-6f) return Clear;
            return new Col(
                (top.r * ta + r * a * (1f - ta)) / outA,
                (top.g * ta + g * a * (1f - ta)) / outA,
                (top.b * ta + b * a * (1f - ta)) / outA,
                outA);
        }
    }

    public static class M
    {
        public const float Pi = 3.14159265f;
        public const float Tau = 6.2831853f;
        public static float Sat(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float InvLerp(float a, float b, float v) => Sat((v - a) / (b - a));
        public static float Smooth(float a, float b, float v) { float t = Sat((v - a) / (b - a)); return t * t * (3f - 2f * t); }
        public static float Frac(float v) => v - MathF.Floor(v);
        public static float Mod(float v, float m) => v - m * MathF.Floor(v / m);
        public static float Abs(float v) => v < 0f ? -v : v;
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Sign(float v) => v < 0f ? -1f : 1f;
        /// <summary>Cobertura con antialias de una forma a partir de su distancia con signo (negativa dentro), en píxeles.</summary>
        public static float Fill(float distancePixels) => Sat(0.5f - distancePixels);
        /// <summary>Cobertura de un trazo de <paramref name="halfWidth"/> píxeles alrededor de la distancia cero.</summary>
        public static float Stroke(float distancePixels, float halfWidth) => Sat(halfWidth + 0.5f - Abs(distancePixels));
        /// <summary>Escalón: devuelve el índice de tono para t en [0,1] repartido en <paramref name="levels"/> niveles.</summary>
        public static int Step(float t, int levels) { int i = (int)MathF.Floor(Sat(t) * levels); return i >= levels ? levels - 1 : i; }
    }

    /// <summary>Ruido determinista: hash entero, ruido de valor, fbm y Voronoi con identidad de celda.</summary>
    public static class Ruido
    {
        public static uint HashU(int x, int y, int seed = 0)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        public static float Hash(int x, int y, int seed = 0) => (HashU(x, y, seed) & 0xFFFFFF) / 16777215f;
        public static float Hash1(int n, int seed = 0) => Hash(n, n * 31 + 7, seed);

        public static float Value(V2 p, int seed = 0)
        {
            int ix = (int)MathF.Floor(p.x), iy = (int)MathF.Floor(p.y);
            float fx = p.x - ix, fy = p.y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed), c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
            return M.Lerp(M.Lerp(a, b, ux), M.Lerp(c, d, ux), uy);
        }

        public static float Fbm(V2 p, int octaves = 4, int seed = 0, float gain = 0.5f, float lacunarity = 2f)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value(p, seed + i * 17) * amp;
                norm += amp;
                p = p * lacunarity + new V2(13.7f, -7.3f);
                amp *= gain;
            }
            return sum / norm;
        }

        /// <summary>Ruido de valor que se repite cada <paramref name="period"/> celdas (texturas en mosaico).</summary>
        public static float ValueTile(V2 p, int period, int seed = 0)
        {
            int ix = (int)MathF.Floor(p.x), iy = (int)MathF.Floor(p.y);
            float fx = p.x - ix, fy = p.y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            int x0 = Wrap(ix, period), x1 = Wrap(ix + 1, period), y0 = Wrap(iy, period), y1 = Wrap(iy + 1, period);
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return M.Lerp(M.Lerp(a, b, ux), M.Lerp(c, d, ux), uy);
        }

        public static float FbmTile(V2 p, int period, int octaves = 4, int seed = 0)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueTile(p, period, seed + i * 17) * amp;
                norm += amp;
                p = p * 2f;
                period *= 2;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static int Wrap(int v, int period) { int m = v % period; return m < 0 ? m + period : m; }

        /// <summary>
        /// Voronoi: distancia al punto más cercano (f1), distancia al borde de la celda y la identidad de la celda.
        /// <paramref name="jitter"/> en [0,1] controla lo irregular de las celdas.
        /// </summary>
        public static void Voronoi(V2 p, float jitter, int seed, out float f1, out float edge, out int cellX, out int cellY)
        {
            int ix = (int)MathF.Floor(p.x), iy = (int)MathF.Floor(p.y);
            float best = 1e9f, second = 1e9f;
            V2 bestPoint = new V2(0f, 0f);
            cellX = ix; cellY = iy;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = ix + dx, cy = iy + dy;
                V2 point = new V2(cx + 0.5f + (Hash(cx, cy, seed) - 0.5f) * jitter, cy + 0.5f + (Hash(cx, cy, seed + 91) - 0.5f) * jitter);
                float d = (point - p).Length;
                if (d < best) { second = best; best = d; bestPoint = point; cellX = cx; cellY = cy; }
                else if (d < second) second = d;
            }
            f1 = best;
            // Distancia exacta al borde: mínimo sobre las bisectrices con los vecinos.
            edge = 1e9f;
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int cx = cellX + dx, cy = cellY + dy;
                if (dx == 0 && dy == 0) continue;
                V2 point = new V2(cx + 0.5f + (Hash(cx, cy, seed) - 0.5f) * jitter, cy + 0.5f + (Hash(cx, cy, seed + 91) - 0.5f) * jitter);
                V2 mid = (point + bestPoint) * 0.5f;
                V2 dir = (point - bestPoint).Normalized;
                float d = V2.Dot(mid - p, dir);
                if (d < edge) edge = d;
            }
        }
    }

    /// <summary>Distancias con signo (negativas dentro) de las formas con las que se dibuja todo.</summary>
    public static class Sdf
    {
        public static float Circle(V2 p, V2 c, float r) => (p - c).Length - r;

        public static float Box(V2 p, V2 c, V2 half)
        {
            float dx = M.Abs(p.x - c.x) - half.x, dy = M.Abs(p.y - c.y) - half.y;
            float ox = M.Max(dx, 0f), oy = M.Max(dy, 0f);
            return MathF.Sqrt(ox * ox + oy * oy) + M.Min(M.Max(dx, dy), 0f);
        }

        public static float RoundBox(V2 p, V2 c, V2 half, float radius) => Box(p, c, new V2(half.x - radius, half.y - radius)) - radius;

        /// <summary>Distancia a un segmento (sin signo).</summary>
        public static float Segment(V2 p, V2 a, V2 b)
        {
            V2 pa = p - a, ba = b - a;
            float h = M.Sat(V2.Dot(pa, ba) / M.Max(1e-8f, V2.Dot(ba, ba)));
            return (pa - ba * h).Length;
        }

        /// <summary>Segmento con grosor que se afila: radio <paramref name="ra"/> en a, <paramref name="rb"/> en b.</summary>
        public static float Taper(V2 p, V2 a, V2 b, float ra, float rb)
        {
            V2 pa = p - a, ba = b - a;
            float h = M.Sat(V2.Dot(pa, ba) / M.Max(1e-8f, V2.Dot(ba, ba)));
            return (pa - ba * h).Length - M.Lerp(ra, rb, h);
        }

        public static float Triangle(V2 p, V2 a, V2 b, V2 c)
        {
            float d = M.Min(Segment(p, a, b), M.Min(Segment(p, b, c), Segment(p, c, a)));
            float s1 = V2.Cross(b - a, p - a), s2 = V2.Cross(c - b, p - b), s3 = V2.Cross(a - c, p - c);
            bool inside = (s1 >= 0f && s2 >= 0f && s3 >= 0f) || (s1 <= 0f && s2 <= 0f && s3 <= 0f);
            return inside ? -d : d;
        }

        /// <summary>Polígono convexo o cóncavo simple (regla par-impar).</summary>
        public static float Polygon(V2 p, V2[] v)
        {
            float d = 1e9f;
            bool inside = false;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            {
                d = M.Min(d, Segment(p, v[j], v[i]));
                if ((v[i].y > p.y) != (v[j].y > p.y) &&
                    p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x) inside = !inside;
            }
            return inside ? -d : d;
        }

        /// <summary>
        /// Arco apuntado gótico relleno: base de <paramref name="halfWidth"/> a cada lado de <paramref name="baseCenter"/>,
        /// cuerpo recto de <paramref name="bodyHeight"/> y ojiva de dos centros encima (hacia +y).
        /// </summary>
        public static float PointedArch(V2 p, V2 baseCenter, float halfWidth, float bodyHeight)
        {
            V2 q = p - baseCenter;
            float body = Box(q, new V2(0f, bodyHeight * 0.5f), new V2(halfWidth, bodyHeight * 0.5f));
            // Ojiva equilátera: dos círculos de radio 2·halfWidth centrados en los arranques opuestos.
            float r = halfWidth * 2f;
            float left = (q - new V2(-halfWidth, bodyHeight)).Length - r;
            float right = (q - new V2(halfWidth, bodyHeight)).Length - r;
            float ogive = M.Max(M.Max(left, right), bodyHeight - q.y);
            return M.Min(body, ogive);
        }

        public static float Union(float a, float b) => M.Min(a, b);
        public static float Subtract(float a, float b) => M.Max(a, -b);
        public static float Intersect(float a, float b) => M.Max(a, b);

        public static float SmoothUnion(float a, float b, float k)
        {
            float h = M.Sat(0.5f + 0.5f * (b - a) / k);
            return M.Lerp(b, a, h) - k * h * (1f - h);
        }
    }

    /// <summary>Lienzo RGBA de coma flotante que se pinta por píxel en paralelo y se guarda como PNG.</summary>
    public sealed class Lienzo
    {
        public readonly int W, H;
        public readonly Col[] Px;

        public Lienzo(int width, int height)
        {
            W = width; H = height;
            Px = new Col[width * height];
        }

        /// <summary>
        /// Pinta cada píxel con <paramref name="shader"/>(u, v), con u y v en [0,1] y v hacia arriba (la fila 0 del
        /// PNG es la de arriba, así que v = 1 es la primera fila).
        /// </summary>
        public void Paint(Func<float, float, Col> shader)
        {
            Parallel.For(0, H, row =>
            {
                float v = 1f - (row + 0.5f) / H;
                for (int x = 0; x < W; x++) Px[row * W + x] = shader((x + 0.5f) / W, v);
            });
        }

        public byte[] ToRgba()
        {
            var bytes = new byte[W * H * 4];
            for (int i = 0; i < Px.Length; i++)
            {
                Col c = Px[i];
                bytes[i * 4] = (byte)MathF.Round(M.Sat(c.r) * 255f);
                bytes[i * 4 + 1] = (byte)MathF.Round(M.Sat(c.g) * 255f);
                bytes[i * 4 + 2] = (byte)MathF.Round(M.Sat(c.b) * 255f);
                bytes[i * 4 + 3] = (byte)MathF.Round(M.Sat(c.a) * 255f);
            }
            return bytes;
        }

        public void Save(string path)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            Png.Write(path, W, H, ToRgba());
        }
    }

    /// <summary>Escritor PNG mínimo (RGBA de 8 bits, zlib sobre Deflate).</summary>
    public static class Png
    {
        public static void Write(string path, int width, int height, byte[] rgba)
        {
            using (var file = File.Create(path))
            {
                file.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);
                var header = new byte[13];
                WriteInt(header, 0, width);
                WriteInt(header, 4, height);
                header[8] = 8; header[9] = 6; header[10] = 0; header[11] = 0; header[12] = 0;
                Chunk(file, "IHDR", header);

                int stride = width * 4;
                var raw = new byte[(stride + 1) * height];
                for (int y = 0; y < height; y++)
                {
                    raw[y * (stride + 1)] = 0;
                    Buffer.BlockCopy(rgba, y * stride, raw, y * (stride + 1) + 1, stride);
                }
                using (var packed = new MemoryStream())
                {
                    packed.WriteByte(0x78);
                    packed.WriteByte(0x9C);
                    using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, true))
                        deflate.Write(raw, 0, raw.Length);
                    uint adler = Adler32(raw);
                    packed.WriteByte((byte)(adler >> 24));
                    packed.WriteByte((byte)(adler >> 16));
                    packed.WriteByte((byte)(adler >> 8));
                    packed.WriteByte((byte)adler);
                    Chunk(file, "IDAT", packed.ToArray());
                }
                Chunk(file, "IEND", new byte[0]);
            }
        }

        private static void Chunk(Stream stream, string type, byte[] data)
        {
            var length = new byte[4];
            WriteInt(length, 0, data.Length);
            stream.Write(length, 0, 4);
            var typeBytes = new[] { (byte)type[0], (byte)type[1], (byte)type[2], (byte)type[3] };
            stream.Write(typeBytes, 0, 4);
            stream.Write(data, 0, data.Length);
            uint crc = Crc32(typeBytes, data);
            var crcBytes = new byte[4];
            WriteInt(crcBytes, 0, unchecked((int)crc));
            stream.Write(crcBytes, 0, 4);
        }

        private static void WriteInt(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }

        private static uint[] _table;

        private static uint Crc32(byte[] type, byte[] data)
        {
            if (_table == null)
            {
                _table = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    uint c = n;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    _table[n] = c;
                }
            }
            uint crc = 0xFFFFFFFFu;
            for (int i = 0; i < type.Length; i++) crc = _table[(crc ^ type[i]) & 0xFF] ^ (crc >> 8);
            for (int i = 0; i < data.Length; i++) crc = _table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        private static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            for (int i = 0; i < data.Length; i++)
            {
                a = (a + data[i]) % 65521u;
                b = (b + a) % 65521u;
            }
            return (b << 16) | a;
        }
    }
}
