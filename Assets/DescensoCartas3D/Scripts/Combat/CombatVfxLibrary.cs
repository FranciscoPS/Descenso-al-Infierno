using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    internal enum VfxTexture { Solid, Dot, Ring, Spark, Link, Lock }

    internal enum VfxShader { Sunburst, Vignette, Impact, Shockwave, Shield }

    /// <summary>A pooled uGUI Image driven by one of the Resources/Vfx shaders.</summary>
    internal sealed class VfxShaderImage
    {
        public VfxShader Kind;
        public RectTransform Rect;
        public Image Image;
        public Material Material;
        public bool InUse;
    }

    /// <summary>
    /// Runtime-generated textures, materials and pooled shader images shared by the
    /// board feedback. Nothing here is an imported asset: the soft dot, ring and spark
    /// textures are painted procedurally so the effects work in builds without sprites.
    /// </summary>
    internal static class CombatVfxLibrary
    {
        private static Texture2D _dot;
        private static Texture2D _ring;
        private static Texture2D _spark;
        private static Texture2D _link;
        private static Texture2D _lock;
        private static Material _additiveDot;
        private static Material _additiveRing;
        private static Material _additiveSpark;
        private static Material _additiveLink;
        private static Material _additiveLock;
        private static Material _blendSolid;
        private static Material _blendDot;
        private static Material _blendLink;
        private static Material _blendLock;
        private static readonly Dictionary<VfxShader, Shader> Shaders = new Dictionary<VfxShader, Shader>();
        private static readonly List<VfxShaderImage> Pool = new List<VfxShaderImage>();

        public static Texture2D Dot => _dot != null ? _dot : _dot = PaintDot();
        public static Texture2D Ring => _ring != null ? _ring : _ring = PaintRing();
        public static Texture2D Spark => _spark != null ? _spark : _spark = PaintSpark();
        /// <summary>One oval chain link (wider than tall), painted as a soft-edged ring with a highlight.</summary>
        public static Texture2D Link => _link != null ? _link : _link = PaintLink();
        /// <summary>Padlock silhouette: rounded body, shackle and keyhole cut-out.</summary>
        public static Texture2D Lock => _lock != null ? _lock : _lock = PaintLock();

        public static Texture2D TextureFor(VfxTexture texture)
        {
            switch (texture)
            {
                case VfxTexture.Dot: return Dot;
                case VfxTexture.Ring: return Ring;
                case VfxTexture.Spark: return Spark;
                case VfxTexture.Link: return Link;
                case VfxTexture.Lock: return Lock;
                default: return Texture2D.whiteTexture;
            }
        }

        public static Material MaterialFor(VfxTexture texture, bool additive)
        {
            if (!additive)
            {
                switch (texture)
                {
                    case VfxTexture.Dot: return _blendDot != null ? _blendDot : _blendDot = NewMaterial("Vfx/UIBlend", Dot);
                    case VfxTexture.Link: return _blendLink != null ? _blendLink : _blendLink = NewMaterial("Vfx/UIBlend", Link);
                    case VfxTexture.Lock: return _blendLock != null ? _blendLock : _blendLock = NewMaterial("Vfx/UIBlend", Lock);
                    default: return _blendSolid != null ? _blendSolid : _blendSolid = NewMaterial("Vfx/UIBlend", Texture2D.whiteTexture);
                }
            }
            switch (texture)
            {
                case VfxTexture.Ring: return _additiveRing != null ? _additiveRing : _additiveRing = NewMaterial("Vfx/UIAdditive", Ring);
                case VfxTexture.Spark: return _additiveSpark != null ? _additiveSpark : _additiveSpark = NewMaterial("Vfx/UIAdditive", Spark);
                case VfxTexture.Link: return _additiveLink != null ? _additiveLink : _additiveLink = NewMaterial("Vfx/UIAdditive", Link);
                case VfxTexture.Lock: return _additiveLock != null ? _additiveLock : _additiveLock = NewMaterial("Vfx/UIAdditive", Lock);
                default: return _additiveDot != null ? _additiveDot : _additiveDot = NewMaterial("Vfx/UIAdditive", Dot);
            }
        }

        public static VfxShaderImage Acquire(VfxShader kind, RectTransform parent)
        {
            VfxShaderImage image = null;
            for (int i = 0; i < Pool.Count; i++)
            {
                VfxShaderImage candidate = Pool[i];
                if (candidate.InUse || candidate.Kind != kind) continue;
                if (candidate.Rect == null || candidate.Image == null || candidate.Material == null)
                {
                    Pool.RemoveAt(i);
                    i--;
                    continue;
                }
                image = candidate;
                break;
            }

            if (image == null)
            {
                Shader shader = ShaderFor(kind);
                if (shader == null) return null;
                var obj = new GameObject("Vfx_" + kind, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                image = new VfxShaderImage
                {
                    Kind = kind,
                    Rect = (RectTransform)obj.transform,
                    Image = obj.GetComponent<Image>(),
                    Material = new Material(shader) { hideFlags = HideFlags.DontSave }
                };
                image.Image.raycastTarget = false;
                image.Image.material = image.Material;
                image.Image.color = Color.white;
                image.Rect.anchorMin = image.Rect.anchorMax = image.Rect.pivot = new Vector2(0.5f, 0.5f);
                Pool.Add(image);
            }

            image.InUse = true;
            if (image.Rect.parent != parent) image.Rect.SetParent(parent, false);
            image.Rect.SetAsLastSibling();
            image.Rect.localScale = Vector3.one;
            image.Rect.localRotation = Quaternion.identity;
            image.Image.color = Color.white;
            image.Rect.gameObject.SetActive(true);
            return image;
        }

        public static void Release(VfxShaderImage image)
        {
            if (image == null) return;
            image.InUse = false;
            if (image.Rect != null) image.Rect.gameObject.SetActive(false);
        }

        /// <summary>Drop every pooled object; the owning overlay is being destroyed.</summary>
        public static void ReleaseAll()
        {
            for (int i = 0; i < Pool.Count; i++)
            {
                VfxShaderImage image = Pool[i];
                if (image.Material != null) Object.Destroy(image.Material);
                if (image.Rect != null) Object.Destroy(image.Rect.gameObject);
            }
            Pool.Clear();
        }

        private static Shader ShaderFor(VfxShader kind)
        {
            if (Shaders.TryGetValue(kind, out Shader shader) && shader != null) return shader;
            string resource;
            switch (kind)
            {
                case VfxShader.Sunburst: resource = "Vfx/UISunburst"; break;
                case VfxShader.Vignette: resource = "Vfx/UIRadialVignette"; break;
                case VfxShader.Impact: resource = "Vfx/UIImpactBurst"; break;
                case VfxShader.Shockwave: resource = "Vfx/UIShockwave"; break;
                default: resource = "Vfx/UIShieldDome"; break;
            }
            shader = Resources.Load<Shader>(resource);
            if (shader == null) Debug.LogWarning($"[CombatVfx] Falta el shader Resources/{resource}.");
            Shaders[kind] = shader;
            return shader;
        }

        private static Material NewMaterial(string resource, Texture texture)
        {
            Shader shader = Resources.Load<Shader>(resource);
            if (shader == null)
            {
                Debug.LogWarning($"[CombatVfx] Falta el shader Resources/{resource}; se usa UI/Default.");
                shader = Shader.Find("UI/Default");
            }
            var material = new Material(shader) { hideFlags = HideFlags.DontSave, mainTexture = texture };
            return material;
        }

        private static Texture2D PaintDot()
        {
            const int size = 96;
            var texture = NewTexture(size, size, "VfxSoftDot");
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.1f);
                float core = Mathf.Pow(Mathf.Clamp01(1f - distance * 2.6f), 2f);
                byte value = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha + core * 0.5f) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, value);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D PaintRing()
        {
            const int size = 128;
            var texture = NewTexture(size, size, "VfxRing");
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float band = Mathf.Abs(distance - 0.78f);
                float alpha = Mathf.Clamp01(1f - band / 0.16f);
                alpha = alpha * alpha * (3f - 2f * alpha);
                float glow = Mathf.Exp(-band / 0.22f) * 0.28f * (distance < 1f ? 1f : 0f);
                byte value = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha + glow) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, value);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D PaintSpark()
        {
            const int width = 128;
            const int height = 32;
            var texture = NewTexture(width, height, "VfxSpark");
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width * 2f - 1f;
                float v = (y + 0.5f) / height * 2f - 1f;
                float across = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 2.4f);
                float along = Mathf.Pow(Mathf.Clamp01(1f - u * u), 1.3f);
                float core = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v) * 2.4f), 2f) * along;
                byte value = (byte)Mathf.RoundToInt(Mathf.Clamp01(across * along + core * 0.45f) * 255f);
                pixels[y * width + x] = new Color32(255, 255, 255, value);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D PaintLink()
        {
            const int width = 128;
            const int height = 72;
            var texture = NewTexture(width, height, "VfxChainLink");
            var pixels = new Color32[width * height];
            // Stadium outline: a capsule of half-length 0.46 and radius 0.3 (in -1..1 space of the
            // longer side), stroked with a soft edge; a pale highlight along the top edge sells the metal.
            const float halfLength = 0.46f;
            const float radius = 0.30f;
            const float stroke = 0.115f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width * 2f - 1f;
                float v = ((y + 0.5f) / height * 2f - 1f) * (height / (float)width);
                float ax = Mathf.Max(0f, Mathf.Abs(u) - halfLength);
                float capsule = Mathf.Sqrt(ax * ax + v * v) - radius;
                float band = Mathf.Abs(capsule) - stroke;
                float alpha = Mathf.Clamp01(0.5f - band / 0.035f);
                float highlight = Mathf.Clamp01(1f - Mathf.Abs(capsule + stroke * 0.45f) / 0.05f) * Mathf.Clamp01(v * 4f);
                byte value = (byte)Mathf.RoundToInt(alpha * 255f);
                byte tone = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.72f + 0.28f * highlight) * 255f);
                pixels[y * width + x] = new Color32(tone, tone, tone, value);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D PaintLock()
        {
            const int size = 96;
            var texture = NewTexture(size, size, "VfxPadlock");
            var pixels = new Color32[size * size];
            float pixel = 2f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                // Body: rounded box; shackle: half ring above it; keyhole: circle + slot cut out.
                float bx = Mathf.Abs(u) - 0.62f + 0.16f;
                float by = Mathf.Abs(v + 0.36f) - 0.42f + 0.16f;
                float body = new Vector2(Mathf.Max(bx, 0f), Mathf.Max(by, 0f)).magnitude + Mathf.Min(Mathf.Max(bx, by), 0f) - 0.16f;
                float shackleRadius = 0.36f;
                float shackle = Mathf.Abs(new Vector2(u, Mathf.Max(0f, v - 0.2f)).magnitude - shackleRadius) - 0.11f;
                if (v < 0.2f && Mathf.Abs(u) < shackleRadius - 0.11f) shackle = 1f;
                if (v < -0.1f) shackle = 1f;
                float keyhole = Mathf.Min(new Vector2(u, v + 0.22f).magnitude - 0.13f,
                    new Vector2(Mathf.Max(0f, Mathf.Abs(u) - 0.055f), Mathf.Max(0f, Mathf.Abs(v + 0.42f) - 0.2f)).magnitude);
                float distance = Mathf.Max(Mathf.Min(body, shackle), -keyhole);
                float coverage = Mathf.Clamp01(0.5f - distance / pixel);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D NewTexture(int width, int height, string name)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
        }
    }
}
