using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    internal enum CombatVfxKind { Target, Aim, Projectile, Beam, Impact, Heal, Shield, Death, Focus, Phase, Leader }

    internal sealed class CombatVfxShape
    {
        public CombatVfxKind Kind;
        public Vector2 Position;
        public Vector2 End;
        public Color Color;
        public float Progress;
        public float Radius;
        public bool Visible;
    }

    /// <summary>Small procedural uGUI mesh: no sprites, shaders, colliders or material instances.</summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CombatVfxGraphic : MaskableGraphic
    {
        internal IReadOnlyList<CombatVfxShape> Shapes { get; set; }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (Shapes == null) return;
            for (int i = 0; i < Shapes.Count; i++)
            {
                CombatVfxShape shape = Shapes[i];
                if (!shape.Visible) continue;
                Draw(vertices, shape);
            }
        }

        private static void Draw(VertexHelper mesh, CombatVfxShape shape)
        {
            Vector2 center = shape.Position;
            float t = shape.Progress;
            float radius = shape.Radius;
            float fade = Mathf.Min(1f, (1f - t) * 4f);
            Color color = Alpha(shape.Color, fade);
            switch (shape.Kind)
            {
                case CombatVfxKind.Leader:
                    Line(mesh, center, shape.End, 1.5f, Alpha(color, 0.45f));
                    break;
                case CombatVfxKind.Target:
                    float pulse = 1f + 0.07f * Mathf.Sin(t * Mathf.PI * 6f);
                    float targetRadius = radius * pulse;
                    Ring(mesh, center, targetRadius, 3.5f, color, t * 55f, true);
                    Ring(mesh, center, targetRadius + 8f, 8f, Alpha(color, 0.13f));
                    for (int corner = 0; corner < 4; corner++)
                    {
                        Vector2 direction = Polar(45f + corner * 90f);
                        Vector2 position = center + direction * (targetRadius + 17f);
                        Diamond(mesh, position, 5f, color);
                    }
                    Crosshair(mesh, center, targetRadius * 0.25f, color);
                    break;
                case CombatVfxKind.Aim:
                    Vector2 aimDelta = shape.End - center;
                    for (int dash = 0; dash < 14; dash++)
                    {
                        float step = (dash + t * 1.5f) / 16f;
                        if (step > 0.96f) continue;
                        Line(mesh, center + aimDelta * step, center + aimDelta * Mathf.Min(0.98f, step + 0.027f),
                            2f, Alpha(color, 0.5f));
                    }
                    break;
                case CombatVfxKind.Projectile:
                    DrawProjectile(mesh, center, shape.End, t, color);
                    break;
                case CombatVfxKind.Beam:
                    float beamAlpha = 1f - t;
                    Line(mesh, center, shape.End, 15f * beamAlpha, Alpha(color, 0.16f * beamAlpha));
                    Line(mesh, center, shape.End, 5f * beamAlpha, Alpha(color, 0.8f * beamAlpha));
                    Line(mesh, center, shape.End, 1.5f, Alpha(Color.white, beamAlpha));
                    break;
                case CombatVfxKind.Impact:
                    Ring(mesh, center, radius * (0.25f + t * 1.1f), 6f * (1f - t), Alpha(color, 0.75f));
                    Ring(mesh, center, radius * (0.3f + t), 16f * (1f - t), Alpha(color, 0.12f));
                    Burst(mesh, center, radius, t, color, 11);
                    float flash = Mathf.Clamp01(1f - t * 5f);
                    Disk(mesh, center, radius * 0.78f, Alpha(color, flash * 0.24f));
                    Vector2 slash = new Vector2(radius * 0.48f, radius * 0.62f);
                    Line(mesh, center - slash, center + slash, 9f * flash, Alpha(Color.white, flash));
                    Line(mesh, center - new Vector2(slash.x, -slash.y), center + new Vector2(slash.x, -slash.y),
                        3f * flash, Alpha(color, flash));
                    break;
                case CombatVfxKind.Heal:
                    Ring(mesh, center, radius * (0.7f + t * 0.4f), 4f, Alpha(color, 0.75f));
                    Disk(mesh, center, radius * 0.75f, Alpha(color, 0.09f * Mathf.Sin(t * Mathf.PI)));
                    for (int i = 0; i < 5; i++)
                    {
                        float x = (i - 2f) * radius * 0.4f;
                        float y = radius * (-0.25f + t * 1.25f) + Mathf.Sin(i * 3f) * 15f;
                        Plus(mesh, center + new Vector2(x, y), 5f + i % 2 * 2f, color);
                    }
                    break;
                case CombatVfxKind.Shield:
                    Shield(mesh, center, radius * (0.7f + 0.09f * Mathf.Sin(t * Mathf.PI)), color);
                    Ring(mesh, center, radius * (0.55f + t * 0.65f), 3f, Alpha(color, 0.55f), t * 30f, true);
                    Disk(mesh, center, radius * 0.7f, Alpha(color, 0.1f));
                    break;
                case CombatVfxKind.Death:
                    Ring(mesh, center, radius * (1f - t * 0.6f), 4f, color, t * 70f, true);
                    Burst(mesh, center, radius * 1.2f, t, color, 14);
                    float crossRadius = radius * 0.32f;
                    Line(mesh, center + new Vector2(-crossRadius, -crossRadius), center + new Vector2(crossRadius, crossRadius), 4f, color);
                    Line(mesh, center + new Vector2(-crossRadius, crossRadius), center + new Vector2(crossRadius, -crossRadius), 4f, color);
                    break;
                case CombatVfxKind.Phase:
                    for (int ring = 0; ring < 3; ring++)
                    {
                        float wave = Mathf.Repeat(t + ring / 3f, 1f);
                        Ring(mesh, center, radius * (0.6f + wave * 1.8f), 4f,
                            Alpha(color, (1f - wave) * 0.85f), t * 90f, true);
                    }
                    Burst(mesh, center, radius * 1.3f, t, color, 12);
                    break;
                case CombatVfxKind.Focus:
                    Ring(mesh, center, radius * (1.25f - 0.25f * Mathf.Sin(t * Mathf.PI)), 3f, color, t * 50f, true);
                    Ring(mesh, center, radius * (1.05f + t * 0.2f), 10f, Alpha(color, 0.1f));
                    break;
            }
        }

        private static void DrawProjectile(VertexHelper mesh, Vector2 start, Vector2 end, float t, Color color)
        {
            float head = Mathf.SmoothStep(0f, 1f, t);
            float tail = Mathf.Max(0f, head - 0.38f);
            Vector2 previous = Arc(start, end, tail);
            for (int i = 1; i <= 16; i++)
            {
                float fraction = i / 16f;
                Vector2 next = Arc(start, end, Mathf.Lerp(tail, head, fraction));
                Line(mesh, previous, next, 20f * fraction, Alpha(color, fraction * 0.11f));
                Line(mesh, previous, next, 7f * fraction, Alpha(color, fraction * 0.9f));
                Line(mesh, previous, next, 2f * fraction, Alpha(Color.white, fraction));
                previous = next;
            }
            Vector2 tip = Arc(start, end, head);
            Disk(mesh, tip, 18f, Alpha(color, 0.13f));
            Disk(mesh, tip, 8f, color);
            Diamond(mesh, tip, 5f, Color.white);
        }

        private static Vector2 Arc(Vector2 start, Vector2 end, float t)
        {
            return Vector2.Lerp(start, end, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 60f);
        }

        private static void Burst(VertexHelper mesh, Vector2 center, float radius, float t, Color color, int count)
        {
            float ease = 1f - (1f - t) * (1f - t);
            for (int i = 0; i < count; i++)
            {
                Vector2 direction = Polar(i * (360f / count) + 17f);
                float distance = radius * (0.22f + ease * (0.85f + (i % 3) * 0.14f));
                Vector2 point = center + direction * distance;
                Line(mesh, point - direction * (16f * (1f - t)), point, 3f * (1f - t), color);
                Diamond(mesh, point, (3f + i % 2 * 2f) * (1f - t), color);
            }
        }

        private static void Shield(VertexHelper mesh, Vector2 center, float radius, Color color)
        {
            Vector2[] points =
            {
                new Vector2(-0.65f, 0.52f), new Vector2(0f, 0.78f), new Vector2(0.65f, 0.52f),
                new Vector2(0.53f, -0.25f), new Vector2(0f, -0.8f), new Vector2(-0.53f, -0.25f)
            };
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 start = center + points[i] * radius;
                Vector2 end = center + points[(i + 1) % points.Length] * radius;
                Line(mesh, start, end, 12f, Alpha(color, 0.12f));
                Line(mesh, start, end, 3.5f, color);
            }
            Line(mesh, center + Vector2.up * radius * 0.3f, center - Vector2.up * radius * 0.32f, 3f, color);
        }

        private static void Plus(VertexHelper mesh, Vector2 center, float radius, Color color)
        {
            Line(mesh, center + Vector2.up * radius, center - Vector2.up * radius, 3f, color);
            Line(mesh, center + Vector2.right * radius, center - Vector2.right * radius, 3f, color);
        }

        private static void Crosshair(VertexHelper mesh, Vector2 center, float radius, Color color)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 direction = Polar(i * 90f);
                Line(mesh, center + direction * radius * 0.4f, center + direction * radius, 2f, Alpha(color, 0.7f));
            }
        }

        private static void Ring(VertexHelper mesh, Vector2 center, float radius, float width, Color color,
            float rotation = 0f, bool broken = false)
        {
            if (radius <= 0f || width <= 0f || color.a <= 0f) return;
            const int segments = 64;
            for (int i = 0; i < segments; i++)
            {
                if (broken && i % 16 > 10) continue;
                Vector2 first = Polar(rotation + i * 360f / segments);
                Vector2 second = Polar(rotation + (i + 1) * 360f / segments);
                Quad(mesh, center + first * (radius - width * 0.5f), center + first * (radius + width * 0.5f),
                    center + second * (radius + width * 0.5f), center + second * (radius - width * 0.5f), color);
            }
        }

        private static void Disk(VertexHelper mesh, Vector2 center, float radius, Color color)
        {
            if (radius <= 0f || color.a <= 0f) return;
            int first = mesh.currentVertCount;
            mesh.AddVert(center, color, Vector2.zero);
            for (int i = 0; i <= 32; i++) mesh.AddVert(center + Polar(i * 360f / 32f) * radius, color, Vector2.zero);
            for (int i = 0; i < 32; i++) mesh.AddTriangle(first, first + i + 1, first + i + 2);
        }

        private static void Diamond(VertexHelper mesh, Vector2 center, float radius, Color color)
        {
            if (radius <= 0f || color.a <= 0f) return;
            Quad(mesh, center + Vector2.left * radius, center + Vector2.up * radius,
                center + Vector2.right * radius, center + Vector2.down * radius, color);
        }

        private static void Line(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color color)
        {
            if (width <= 0f || color.a <= 0f || (end - start).sqrMagnitude < 0.001f) return;
            Vector2 delta = end - start;
            Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (width * 0.5f);
            Quad(mesh, start - normal, start + normal, end + normal, end - normal, color);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        private static Vector2 Polar(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        private static Color Alpha(Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            return color;
        }
    }
}
