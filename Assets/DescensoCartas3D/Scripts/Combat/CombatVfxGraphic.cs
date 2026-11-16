using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>One textured, rotated quad rebuilt every frame by the feedback actors.</summary>
    internal struct VfxQuad
    {
        public VfxTexture Texture;
        public bool Additive;
        public Vector2 Center;
        public Vector2 Size;
        public float Rotation;
        public Color Color;
    }

    /// <summary>
    /// Collects the quads emitted during a frame. Each (texture, blend) pair is drawn by its
    /// own <see cref="CombatVfxGraphic"/>, so the canvas keeps one material per layer.
    /// </summary>
    internal sealed class VfxQuadBuffer
    {
        private readonly List<VfxQuad>[] _layers = new List<VfxQuad>[CombatVfxLibrary.TextureCount * 2];

        public List<VfxQuad> GetLayer(VfxTexture texture, bool additive) => _layers[(int)texture * 2 + (additive ? 1 : 0)];

        public void Clear()
        {
            for (int i = 0; i < _layers.Length; i++) _layers[i]?.Clear();
        }

        private void Add(VfxQuad quad)
        {
            int layer = (int)quad.Texture * 2 + (quad.Additive ? 1 : 0);
            if (_layers[layer] == null) _layers[layer] = new List<VfxQuad>(64);
            _layers[layer].Add(quad);
        }

        public void Sprite(VfxTexture texture, bool additive, Vector2 center, float size, Color color, float rotation = 0f)
        {
            if (size <= 0f || color.a <= 0.003f) return;
            Add(new VfxQuad { Texture = texture, Additive = additive, Center = center, Size = new Vector2(size, size), Rotation = rotation, Color = color });
        }

        public void Sprite(VfxTexture texture, bool additive, Vector2 center, Vector2 size, Color color, float rotation)
        {
            if (size.x <= 0f || size.y <= 0f || color.a <= 0.003f) return;
            Add(new VfxQuad { Texture = texture, Additive = additive, Center = center, Size = size, Rotation = rotation, Color = color });
        }

        /// <summary>Soft streak from start to end using the spark texture (tapered ends).</summary>
        public void SoftLine(Vector2 start, Vector2 end, float width, Color color, bool additive = true)
        {
            Vector2 delta = end - start;
            float length = delta.magnitude;
            if (length < 0.5f || width <= 0f || color.a <= 0.003f) return;
            Add(new VfxQuad
            {
                Texture = VfxTexture.Spark, Additive = additive, Center = (start + end) * 0.5f,
                Size = new Vector2(length + width * 0.6f, width), Rotation = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, Color = color
            });
        }

        /// <summary>Hard-edged line for brackets, chevrons and leaders.</summary>
        public void Line(Vector2 start, Vector2 end, float width, Color color)
        {
            Vector2 delta = end - start;
            float length = delta.magnitude;
            if (length < 0.5f || width <= 0f || color.a <= 0.003f) return;
            Add(new VfxQuad
            {
                Texture = VfxTexture.Solid, Additive = false, Center = (start + end) * 0.5f,
                Size = new Vector2(length, width), Rotation = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, Color = color
            });
        }

        /// <summary>Segmented arc (degrees, counter-clockwise) built from hard lines.</summary>
        public void Arc(Vector2 center, float radius, float width, float fromDegrees, float toDegrees, Color color, bool additive = false)
        {
            if (radius <= 0f || width <= 0f || color.a <= 0.003f) return;
            float span = toDegrees - fromDegrees;
            int segments = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(span) / 9f));
            Vector2 previous = center + Polar(fromDegrees) * radius;
            for (int i = 1; i <= segments; i++)
            {
                Vector2 next = center + Polar(fromDegrees + span * i / segments) * radius;
                if (additive) SoftLine(previous, next, width, color);
                else Line(previous, next, width, color);
                previous = next;
            }
        }

        /// <summary>Hard thin circle of a fixed pixel width at any radius (the line weight never scales with the size).</summary>
        public void Circle(Vector2 center, float radius, float width, Color color, bool additive = false)
            => Arc(center, radius, width, 0f, 360f, color, additive);

        /// <summary>Dashed circle: arcs of <paramref name="dashDegrees"/> separated by <paramref name="gapDegrees"/>, rotated by <paramref name="offsetDegrees"/>.</summary>
        public void Dashes(Vector2 center, float radius, float width, float dashDegrees, float gapDegrees, float offsetDegrees, Color color)
        {
            float period = Mathf.Max(1f, dashDegrees + gapDegrees);
            for (float start = offsetDegrees; start < offsetDegrees + 360f - 0.01f; start += period)
                Arc(center, radius, width, start, start + dashDegrees, color);
        }

        public static Vector2 Polar(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }
    }

    /// <summary>Draws the quads of one texture/blend layer. No sprites or imported assets.</summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CombatVfxGraphic : MaskableGraphic
    {
        internal VfxQuadBuffer Buffer { get; set; }
        internal VfxTexture Texture { get; private set; }
        internal bool Additive { get; private set; }
        private Texture2D _texture;
        private bool _hadGeometry;

        public override Texture mainTexture => _texture != null ? _texture : s_WhiteTexture;

        internal void ConfigureLayer(VfxTexture texture, bool additive)
        {
            Texture = texture;
            Additive = additive;
            _texture = CombatVfxLibrary.TextureFor(texture);
            material = CombatVfxLibrary.MaterialFor(texture, additive);
            raycastTarget = false;
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (Buffer == null) return;
            List<VfxQuad> quads = Buffer.GetLayer(Texture, Additive);
            if (quads == null) return;
            for (int i = 0; i < quads.Count; i++)
            {
                VfxQuad quad = quads[i];
                Draw(vertices, quad);
            }
        }

        internal void RefreshGeometry()
        {
            bool hasGeometry = Buffer?.GetLayer(Texture, Additive)?.Count > 0;
            // Clear the last visible mesh once, then leave empty layers out of Canvas rebuilds.
            if (hasGeometry || _hadGeometry) SetVerticesDirty();
            _hadGeometry = hasGeometry;
        }

        private static void Draw(VertexHelper mesh, VfxQuad quad)
        {
            float radians = quad.Rotation * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            Vector2 right = new Vector2(cos, sin) * (quad.Size.x * 0.5f);
            Vector2 up = new Vector2(-sin, cos) * (quad.Size.y * 0.5f);
            int first = mesh.currentVertCount;
            Color32 color = quad.Color;
            mesh.AddVert(quad.Center - right - up, color, new Vector2(0f, 0f));
            mesh.AddVert(quad.Center - right + up, color, new Vector2(0f, 1f));
            mesh.AddVert(quad.Center + right + up, color, new Vector2(1f, 1f));
            mesh.AddVert(quad.Center + right - up, color, new Vector2(1f, 0f));
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
