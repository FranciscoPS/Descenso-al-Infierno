using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Pictograms that accompany every number and title so an event can be read at a
    /// glance without a sentence: the same icon always means the same thing.
    /// </summary>
    internal enum VfxIcon
    {
        None,
        Sword,         // ataque, bono de ataque
        HeartBroken,   // PV perdidos
        Cross,         // curación
        Shield,        // escudo ganado, inmunidad
        ShieldCracked, // escudo consumido, golpe bloqueado
        Dice,          // tirada, bono de tirada, turno de héroe
        Target,        // objetivo señalado
        Skull,         // caída, derrota
        Star,          // casilla especial, habilidad, victoria
        Flask,         // objeto
        Boots,         // movimiento
        Flame,         // turno y habilidad del jefe
        Warning,       // fase del jefe, golpe cargado
        Chain,         // pecador encadenado
        Lock,          // cadenas cerradas: sin movimiento
        Hourglass,     // habilidad en cooldown (turnos restantes en la placa)
        Bolt           // acción extra pendiente (Turno extra usado antes de actuar)
    }

    /// <summary>
    /// Runtime-painted icon textures: no imported sprites. Every glyph is a signed distance
    /// field evaluated per pixel with a one-pixel soft edge, painted white so the tint of
    /// the RawImage gives it the colour of the event. Textures are cached for the session.
    /// </summary>
    internal static class CombatVfxIcons
    {
        private const int Size = 96;
        private static readonly Dictionary<VfxIcon, Texture2D> Cache = new Dictionary<VfxIcon, Texture2D>();

        /// <summary>Carpeta de Resources donde vive cada pictograma como PNG editable (Icono_Sword, Icono_Dice...).</summary>
        public const string ResourceFolder = "UI/Iconos/";

        public static Texture2D Get(VfxIcon icon)
        {
            if (icon == VfxIcon.None) return null;
            if (Cache.TryGetValue(icon, out Texture2D cached) && cached != null) return cached;
            // El PNG del proyecto manda: se puede redibujar a mano. Sólo si falta se pinta por código.
            Texture2D texture = Resources.Load<Texture2D>(ResourceFolder + "Icono_" + icon);
            if (texture == null) texture = Paint(icon);
            Cache[icon] = texture;
            return texture;
        }

        /// <summary>Nombres de todos los pictogramas, para exportarlos desde el editor.</summary>
        public static string[] Names()
        {
            var names = new List<string>();
            foreach (VfxIcon icon in System.Enum.GetValues(typeof(VfxIcon)))
                if (icon != VfxIcon.None) names.Add(icon.ToString());
            return names.ToArray();
        }

        /// <summary>El pictograma tal como lo pinta el código (ignora el PNG del proyecto).</summary>
        public static Texture2D Painted(string name)
            => System.Enum.TryParse(name, out VfxIcon icon) && icon != VfxIcon.None ? Paint(icon, true) : null;

        private static Texture2D Paint(VfxIcon icon, bool readable = false)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "VfxIcon_" + icon,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[Size * Size];
            float pixel = 2f / Size;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var point = new Vector2((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f);
                float distance = Distance(icon, point);
                float coverage = Mathf.Clamp01(0.5f - distance / pixel);
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, !readable);
            return texture;
        }

        // ------------------------------------------------------------------ glyphs
        private static float Distance(VfxIcon icon, Vector2 p)
        {
            switch (icon)
            {
                case VfxIcon.Sword: return Sword(p);
                case VfxIcon.HeartBroken: return HeartBroken(p);
                case VfxIcon.Cross: return Cross(p);
                case VfxIcon.Shield: return Shield(p);
                case VfxIcon.ShieldCracked: return ShieldCracked(p);
                case VfxIcon.Dice: return Dice(p);
                case VfxIcon.Target: return Target(p);
                case VfxIcon.Skull: return Skull(p);
                case VfxIcon.Star: return Star(p);
                case VfxIcon.Flask: return Flask(p);
                case VfxIcon.Boots: return Boots(p);
                case VfxIcon.Flame: return Flame(p);
                case VfxIcon.Warning: return Warning(p);
                case VfxIcon.Chain: return ChainLinks(p);
                case VfxIcon.Lock: return Padlock(p);
                case VfxIcon.Hourglass: return Hourglass(p);
                case VfxIcon.Bolt: return Bolt(p);
                default: return 1f;
            }
        }

        private static float Sword(Vector2 p)
        {
            Vector2 q = Rotate(p, 45f); // blade points to the upper right
            float blade = Polygon(q, V(-0.115f, -0.2f), V(0.115f, -0.2f), V(0.115f, 0.56f), V(0f, 0.88f), V(-0.115f, 0.56f));
            float guard = Box(q, V(0f, -0.24f), V(0.38f, 0.06f), 0.04f);
            float grip = Box(q, V(0f, -0.5f), V(0.065f, 0.2f), 0.03f);
            float pommel = Circle(q, V(0f, -0.76f), 0.12f);
            return Mathf.Min(Mathf.Min(blade, guard), Mathf.Min(grip, pommel));
        }

        private static float HeartBroken(Vector2 p)
        {
            float lobes = Mathf.Min(Circle(p, V(-0.33f, 0.26f), 0.4f), Circle(p, V(0.33f, 0.26f), 0.4f));
            float body = Polygon(p, V(-0.7f, 0.24f), V(0.7f, 0.24f), V(0f, -0.82f));
            float heart = Mathf.Min(lobes, body);
            float crack = Chain(0.07f, p, V(0.02f, 0.66f), V(-0.16f, 0.28f), V(0.14f, 0.02f), V(-0.1f, -0.3f), V(0.06f, -0.7f));
            return Mathf.Max(heart, -crack);
        }

        private static float Cross(Vector2 p)
        {
            return Mathf.Min(Box(p, Vector2.zero, V(0.25f, 0.78f), 0.07f), Box(p, Vector2.zero, V(0.78f, 0.25f), 0.07f));
        }

        private static float Shield(Vector2 p)
        {
            return Polygon(p, V(-0.68f, 0.6f), V(0f, 0.82f), V(0.68f, 0.6f), V(0.62f, 0.02f), V(0f, -0.84f), V(-0.62f, 0.02f)) - 0.03f;
        }

        private static float ShieldCracked(Vector2 p)
        {
            float crack = Chain(0.065f, p, V(0.06f, 0.78f), V(-0.14f, 0.34f), V(0.12f, 0f), V(-0.1f, -0.38f), V(0.02f, -0.84f));
            return Mathf.Max(Shield(p), -crack);
        }

        private static float Dice(Vector2 p)
        {
            float body = Box(p, Vector2.zero, V(0.74f, 0.74f), 0.18f);
            float pips = Circle(p, Vector2.zero, 0.105f);
            pips = Mathf.Min(pips, Circle(p, V(-0.37f, 0.37f), 0.105f));
            pips = Mathf.Min(pips, Circle(p, V(0.37f, 0.37f), 0.105f));
            pips = Mathf.Min(pips, Circle(p, V(-0.37f, -0.37f), 0.105f));
            pips = Mathf.Min(pips, Circle(p, V(0.37f, -0.37f), 0.105f));
            return Mathf.Max(body, -pips);
        }

        private static float Target(Vector2 p)
        {
            float ring = Mathf.Abs(Circle(p, Vector2.zero, 0.6f)) - 0.085f;
            float ticks = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                Vector2 direction = i == 0 ? Vector2.right : i == 1 ? Vector2.up : i == 2 ? Vector2.left : Vector2.down;
                ticks = Mathf.Min(ticks, Segment(p, direction * 0.2f, direction * 0.44f, 0.06f));
                ticks = Mathf.Min(ticks, Segment(p, direction * 0.74f, direction * 0.96f, 0.06f));
            }
            float dot = Circle(p, Vector2.zero, 0.1f);
            return Mathf.Min(Mathf.Min(ring, ticks), dot);
        }

        private static float Skull(Vector2 p)
        {
            float head = Circle(p, V(0f, 0.18f), 0.58f);
            float jaw = Box(p, V(0f, -0.42f), V(0.36f, 0.3f), 0.12f);
            float skull = Mathf.Min(head, jaw);
            float eyes = Mathf.Min(Circle(p, V(-0.24f, 0.2f), 0.17f), Circle(p, V(0.24f, 0.2f), 0.17f));
            float nose = Polygon(p, V(-0.1f, -0.02f), V(0.1f, -0.02f), V(0f, -0.22f));
            float teeth = Segment(p, V(-0.18f, -0.74f), V(-0.18f, -0.46f), 0.03f);
            teeth = Mathf.Min(teeth, Segment(p, V(0f, -0.74f), V(0f, -0.46f), 0.03f));
            teeth = Mathf.Min(teeth, Segment(p, V(0.18f, -0.74f), V(0.18f, -0.46f), 0.03f));
            return Mathf.Max(skull, -Mathf.Min(Mathf.Min(eyes, nose), teeth));
        }

        private static float Star(Vector2 p)
        {
            return Polygon(p, V(0f, 0.94f), V(0.2f, 0.2f), V(0.94f, 0f), V(0.2f, -0.2f),
                V(0f, -0.94f), V(-0.2f, -0.2f), V(-0.94f, 0f), V(-0.2f, 0.2f));
        }

        private static float Flask(Vector2 p)
        {
            float neck = Box(p, V(0f, 0.38f), V(0.15f, 0.4f), 0.04f);
            float body = Circle(p, V(0f, -0.3f), 0.52f);
            float lip = Box(p, V(0f, 0.78f), V(0.28f, 0.08f), 0.04f);
            float flask = Mathf.Min(Mathf.Min(neck, body), lip);
            float level = Box(p, V(0f, -0.1f), V(0.7f, 0.025f), 0f);
            return Mathf.Max(flask, -level);
        }

        private static float Boots(Vector2 p)
        {
            return Mathf.Min(Chevron(p, -0.3f), Chevron(p, 0.3f));
        }

        private static float Chevron(Vector2 p, float x)
        {
            float upper = Segment(p, V(x - 0.22f, 0.52f), V(x + 0.2f, 0f), 0.11f);
            float lower = Segment(p, V(x + 0.2f, 0f), V(x - 0.22f, -0.52f), 0.11f);
            return Mathf.Min(upper, lower);
        }

        private static float Flame(Vector2 p)
        {
            float outer = Mathf.Min(Circle(p, V(0f, -0.3f), 0.52f), Polygon(p, V(-0.52f, -0.3f), V(0.52f, -0.3f), V(0.1f, 0.9f)));
            float inner = Mathf.Min(Circle(p, V(0f, -0.44f), 0.22f), Polygon(p, V(-0.22f, -0.44f), V(0.22f, -0.44f), V(0.04f, 0.16f)));
            return Mathf.Max(outer, -inner);
        }

        private static float Warning(Vector2 p)
        {
            float triangle = Polygon(p, V(-0.88f, -0.7f), V(0.88f, -0.7f), V(0f, 0.86f)) - 0.06f;
            float bang = Mathf.Min(Segment(p, V(0f, 0.38f), V(0f, -0.14f), 0.09f), Circle(p, V(0f, -0.42f), 0.1f));
            return Mathf.Max(triangle, -bang);
        }

        /// <summary>Two interlocked oval links on a diagonal.</summary>
        private static float ChainLinks(Vector2 p)
        {
            Vector2 q = Rotate(p, -40f);
            float first = Mathf.Abs(Capsule(q, V(-0.36f, 0f), 0.24f, 0.2f)) - 0.085f;
            float second = Mathf.Abs(Capsule(q, V(0.36f, 0f), 0.24f, 0.2f)) - 0.085f;
            return Mathf.Min(first, second);
        }

        private static float Padlock(Vector2 p)
        {
            float body = Box(p, V(0f, -0.34f), V(0.6f, 0.42f), 0.14f);
            float shackle = Mathf.Abs(Circle(new Vector2(p.x, Mathf.Max(0.16f, p.y)), V(0f, 0.16f), 0.36f)) - 0.1f;
            if (p.y < 0.16f && Mathf.Abs(p.x) < 0.26f) shackle = 1f;
            if (p.y < -0.05f) shackle = 1f;
            float keyhole = Mathf.Min(Circle(p, V(0f, -0.2f), 0.13f), Box(p, V(0f, -0.42f), V(0.06f, 0.2f), 0.02f));
            return Mathf.Max(Mathf.Min(body, shackle), -keyhole);
        }

        /// <summary>Hourglass: two bulbs meeting at a narrow neck, with end caps.</summary>
        private static float Hourglass(Vector2 p)
        {
            float upper = Polygon(p, V(-0.5f, 0.6f), V(0.5f, 0.6f), V(0.07f, 0.04f), V(-0.07f, 0.04f)) - 0.05f;
            float lower = Polygon(p, V(-0.07f, -0.04f), V(0.07f, -0.04f), V(0.5f, -0.6f), V(-0.5f, -0.6f)) - 0.05f;
            float caps = Mathf.Min(Box(p, V(0f, 0.74f), V(0.64f, 0.1f), 0.05f), Box(p, V(0f, -0.74f), V(0.64f, 0.1f), 0.05f));
            return Mathf.Min(Mathf.Min(upper, lower), caps);
        }

        /// <summary>Lightning bolt: an extra action still to be played.</summary>
        private static float Bolt(Vector2 p)
        {
            return Polygon(p, V(0.22f, 0.92f), V(-0.5f, -0.08f), V(-0.06f, -0.08f), V(-0.24f, -0.92f), V(0.52f, 0.14f), V(0.08f, 0.14f)) - 0.03f;
        }

        // -------------------------------------------------------------- primitives
        private static Vector2 V(float x, float y) => new Vector2(x, y);

        private static float Circle(Vector2 p, Vector2 center, float radius) => (p - center).magnitude - radius;

        /// <summary>Stadium (capsule) centred at <paramref name="center"/>, horizontal half-length and radius.</summary>
        private static float Capsule(Vector2 p, Vector2 center, float halfLength, float radius)
        {
            Vector2 q = p - center;
            float ax = Mathf.Max(0f, Mathf.Abs(q.x) - halfLength);
            return Mathf.Sqrt(ax * ax + q.y * q.y) - radius;
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b, float width)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.000001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - width;
        }

        private static float Chain(float width, Vector2 p, params Vector2[] points)
        {
            float distance = float.PositiveInfinity;
            for (int i = 0; i + 1 < points.Length; i++)
                distance = Mathf.Min(distance, Segment(p, points[i], points[i + 1], width));
            return distance;
        }

        private static float Box(Vector2 p, Vector2 center, Vector2 half, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half + Vector2.one * radius;
            float outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(q.x, q.y), 0f);
            return outside + inside - radius;
        }

        /// <summary>Signed distance to a simple polygon (Inigo Quilez's formulation).</summary>
        private static float Polygon(Vector2 p, params Vector2[] v)
        {
            int count = v.Length;
            float distance = Vector2.Dot(p - v[0], p - v[0]);
            float sign = 1f;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(0.000001f, Vector2.Dot(e, e)));
                distance = Mathf.Min(distance, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y;
                bool c2 = p.y < v[j].y;
                bool c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) sign = -sign;
            }
            return sign * Mathf.Sqrt(distance);
        }

        private static Vector2 Rotate(Vector2 p, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(cos * p.x - sin * p.y, sin * p.x + cos * p.y);
        }
    }
}
