using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Stamps painted at runtime for the board feedback.
    /// The hard ones (Disc, Shard, Flame, Slash, Puff, Star, Ring, Link, Lock) carry a crisp one-pixel edge and
    /// no gradient; they draw lines, chains and marks. The soft ones (Dot, Spark) glow additively.
    /// The field stamps (Blob, Tongue, Cloud, Spike, Crescent, Chunk, Drop, Streak, Splat) store a distance
    /// field in their alpha: drawn with the <c>Descenso/UI/VfxCel</c> material they become the three flat tones
    /// of Belmont's Curse (dark saturated edge, saturated body, near-white core) and erode instead of fading.
    /// </summary>
    internal enum VfxTexture
    {
        Solid,
        Dot,
        Ring,
        Spark,
        Link,
        Lock,
        Disc,
        Shard,
        Flame,
        Slash,
        Puff,
        Star,
        Splat,
        Blob,
        Tongue,
        Cloud,
        Spike,
        Crescent,
        Chunk,
        Drop,
        Streak
    }

    internal enum VfxShader { Sunburst, Vignette, Impact, Shockwave, Shield, FlameRing }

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
    /// board feedback. Nothing here is an imported asset: every stamp is painted
    /// procedurally so the effects work in builds without sprites.
    /// </summary>
    internal static class CombatVfxLibrary
    {
        public static readonly int TextureCount = Enum.GetValues(typeof(VfxTexture)).Length;

        private static readonly Texture2D[] Textures = new Texture2D[32];
        private static readonly Dictionary<int, Material> Materials = new Dictionary<int, Material>();
        private static readonly Dictionary<VfxShader, Shader> Shaders = new Dictionary<VfxShader, Shader>();
        private static readonly List<VfxShaderImage> Pool = new List<VfxShaderImage>();

        public static Texture2D Dot => TextureFor(VfxTexture.Dot);
        public static Texture2D Ring => TextureFor(VfxTexture.Ring);
        public static Texture2D Spark => TextureFor(VfxTexture.Spark);
        public static Texture2D Link => TextureFor(VfxTexture.Link);
        public static Texture2D Lock => TextureFor(VfxTexture.Lock);
        public static Texture2D Disc => TextureFor(VfxTexture.Disc);
        public static Texture2D Shard => TextureFor(VfxTexture.Shard);
        public static Texture2D Flame => TextureFor(VfxTexture.Flame);
        public static Texture2D Slash => TextureFor(VfxTexture.Slash);
        public static Texture2D Puff => TextureFor(VfxTexture.Puff);
        public static Texture2D Star => TextureFor(VfxTexture.Star);
        public static Texture2D Splat => TextureFor(VfxTexture.Splat);

        /// <summary>True for the distance-field stamps that the cel material turns into three flat tones.</summary>
        public static bool IsField(VfxTexture texture)
        {
            switch (texture)
            {
                case VfxTexture.Splat:
                case VfxTexture.Blob:
                case VfxTexture.Tongue:
                case VfxTexture.Cloud:
                case VfxTexture.Spike:
                case VfxTexture.Crescent:
                case VfxTexture.Chunk:
                case VfxTexture.Drop:
                case VfxTexture.Streak:
                    return true;
                default:
                    return false;
            }
        }

        public static Texture2D TextureFor(VfxTexture texture)
        {
            if (texture == VfxTexture.Solid) return Texture2D.whiteTexture;
            int index = (int)texture;
            Texture2D cached = Textures[index];
            if (cached != null) return cached;
            switch (texture)
            {
                case VfxTexture.Dot: cached = PaintDot(); break;
                case VfxTexture.Ring: cached = PaintRing(); break;
                case VfxTexture.Spark: cached = PaintSpark(); break;
                case VfxTexture.Link: cached = PaintLink(); break;
                case VfxTexture.Lock: cached = PaintLock(); break;
                case VfxTexture.Disc: cached = PaintDisc(); break;
                case VfxTexture.Shard: cached = PaintShard(); break;
                case VfxTexture.Flame: cached = PaintFlame(); break;
                case VfxTexture.Slash: cached = PaintSlash(); break;
                case VfxTexture.Puff: cached = PaintPuff(); break;
                case VfxTexture.Star: cached = PaintStar(); break;
                case VfxTexture.Splat: cached = PaintSplat(); break;
                case VfxTexture.Blob: cached = PaintBlob(); break;
                case VfxTexture.Tongue: cached = PaintTongue(); break;
                case VfxTexture.Cloud: cached = PaintCloud(); break;
                case VfxTexture.Spike: cached = PaintSpike(); break;
                case VfxTexture.Crescent: cached = PaintCrescent(); break;
                case VfxTexture.Chunk: cached = PaintChunk(); break;
                case VfxTexture.Drop: cached = PaintDrop(); break;
                case VfxTexture.Streak: cached = PaintStreak(); break;
                default: return Texture2D.whiteTexture;
            }
            Textures[index] = cached;
            return cached;
        }

        /// <summary>
        /// Field stamps drawn without additive blending use the cel material (three tones, erosion); every other
        /// combination keeps the flat blend or additive glow materials.
        /// </summary>
        public static Material MaterialFor(VfxTexture texture, bool additive)
        {
            int key = (int)texture * 2 + (additive ? 1 : 0);
            if (Materials.TryGetValue(key, out Material material) && material != null) return material;
            string resource = additive ? "Vfx/UIAdditive" : IsField(texture) ? "Vfx/UIVfxCel" : "Vfx/UIBlend";
            material = NewMaterial(resource, TextureFor(texture));
            Materials[key] = material;
            return material;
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
                if (image.Material != null) UnityEngine.Object.Destroy(image.Material);
                if (image.Rect != null) UnityEngine.Object.Destroy(image.Rect.gameObject);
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
                case VfxShader.FlameRing: resource = "Vfx/UIFlameRing"; break;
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

        // ------------------------------------------------------------------ soft stamps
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

        // ------------------------------------------------------------------ hard stamps
        /// <summary>Hard circle with a one-pixel edge: dots, cores and orbital markers.</summary>
        private static Texture2D PaintDisc()
        {
            const int size = 64;
            var texture = NewTexture(size, size, "VfxDisc");
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude;
                float coverage = Mathf.Clamp01(half - 1f - distance + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Thin hard ring for small marks; bigger circles are drawn with <see cref="VfxQuadBuffer.Circle"/> so their line stays thin.</summary>
        private static Texture2D PaintRing()
        {
            const int size = 128;
            var texture = NewTexture(size, size, "VfxRing");
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            const float radius = 0.86f;
            const float halfWidth = 0.035f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float distance = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - radius) - halfWidth;
                float coverage = Mathf.Clamp01(0.5f - distance * half);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Kite pointed at both ends, belly near the middle: flying splinters and sparks of fire or ink.</summary>
        private static Texture2D PaintShard()
        {
            const int width = 128;
            const int height = 40;
            var texture = NewTexture(width, height, "VfxShard");
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width * 2f - 1f;
                float v = (y + 0.5f) / height * 2f - 1f;
                float along = Mathf.Clamp01(1f - Mathf.Abs(u + 0.15f) / (u > -0.15f ? 1.15f : 0.85f));
                float halfWidth = Mathf.Pow(along, 0.8f);
                float coverage = Mathf.Clamp01((halfWidth - Mathf.Abs(v)) * (height * 0.5f) + 0.5f);
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>One tongue of flame with a hard edge: wide belly, pointed tip, slight lean. Base at the bottom of the quad.</summary>
        private static Texture2D PaintFlame()
        {
            const int width = 96;
            const int height = 192;
            var texture = NewTexture(width, height, "VfxFlame");
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                float v = (y + 0.5f) / height;
                float center = 0.5f + 0.07f * Mathf.Sin(v * 6.5f) * v + 0.05f * v * v;
                float halfWidth = 0.44f * Mathf.Pow(Mathf.Clamp01(1f - v), 0.75f) * (0.5f + 0.5f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.3f)));
                float coverage = Mathf.Clamp01((halfWidth - Mathf.Abs(u - center)) * width + 0.5f) * Mathf.Clamp01(v * height / 2f);
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Crescent stroke, thick in the middle and tapering to nothing: the swoosh of a blow.</summary>
        private static Texture2D PaintSlash()
        {
            const int size = 192;
            var texture = NewTexture(size, size, "VfxSlash");
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                float t = Mathf.InverseLerp(15f, 165f, angle);
                float inside = angle >= 15f && angle <= 165f ? 1f : 0f;
                float thickness = 0.17f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                float distance = Mathf.Abs(radius - 0.66f) - thickness;
                float coverage = Mathf.Clamp01(0.5f - distance * half) * inside;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Cloud blob made of a few circles with a hard edge: dust and ink puffs.</summary>
        private static Texture2D PaintPuff()
        {
            const int size = 128;
            var texture = NewTexture(size, size, "VfxPuff");
            var pixels = new Color32[size * size];
            Vector3[] circles =
            {
                new Vector3(0.50f, 0.46f, 0.30f), new Vector3(0.31f, 0.42f, 0.21f), new Vector3(0.69f, 0.43f, 0.23f),
                new Vector3(0.40f, 0.62f, 0.21f), new Vector3(0.61f, 0.63f, 0.19f), new Vector3(0.50f, 0.28f, 0.19f)
            };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float v = (y + 0.5f) / size;
                float best = -1f;
                for (int i = 0; i < circles.Length; i++)
                {
                    float distance = circles[i].z - new Vector2(u - circles[i].x, v - circles[i].y).magnitude;
                    best = Mathf.Max(best, distance);
                }
                float coverage = Mathf.Clamp01(best * size + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Four long thin spikes and four short diagonal ones: the white flash of a hit.</summary>
        private static Texture2D PaintStar()
        {
            const int size = 128;
            var texture = NewTexture(size, size, "VfxStar");
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - half) / half;
                float dy = Mathf.Abs(y + 0.5f - half) / half;
                float main = Mathf.Pow(dx, 0.55f) + Mathf.Pow(dy, 0.55f);
                float rx = Mathf.Abs(dx - dy) * 0.70710678f;
                float ry = (dx + dy) * 0.70710678f;
                float diagonal = Mathf.Pow(rx / 0.5f, 0.55f) + Mathf.Pow(ry / 0.5f, 0.55f);
                float coverage = Mathf.Max(Mathf.Clamp01((1f - main) * half * 0.5f + 0.5f), Mathf.Clamp01((1f - diagonal) * half * 0.5f + 0.5f));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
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

        // ------------------------------------------------------------------ field stamps
        // Each stores 1 at the heart of the shape falling to 0 at its silhouette, as 1 - d^2 of a normalised
        // distance, so the cel cuts (0.10 / 0.36 / 0.64) land at 95 % / 80 % / 60 % of the shape: edge, body, core.

        private static float Field(float normalizedDistance)
        {
            float d = Mathf.Clamp01(normalizedDistance);
            return 1f - d * d;
        }

        private static Texture2D Bake(int width, int height, string name, Func<float, float, float> field)
        {
            var texture = NewTexture(width, height, name);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float value = Mathf.Clamp01(field((x + 0.5f) / width, (y + 0.5f) / height));
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(value * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Round blob: fireball heads, motes, embers, flashes.</summary>
        private static Texture2D PaintBlob()
        {
            return Bake(96, 96, "VfxBlob", (u, v) => Field(new Vector2(u - 0.5f, v - 0.5f).magnitude / 0.48f));
        }

        /// <summary>Irregular blot with uneven lobes: a drop of blood or ink hitting a surface.</summary>
        private static Texture2D PaintSplat()
        {
            return Bake(96, 96, "VfxSplat", (u, v) =>
            {
                Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
                float angle = Mathf.Atan2(p.y, p.x);
                float lobes = 0.40f
                              + 0.22f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * 3f + 0.4f)), 3f)
                              + 0.20f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * 5f + 2.1f)), 5f)
                              + 0.14f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * 7f + 4.0f)), 7f);
                return Field(p.magnitude / lobes);
            });
        }

        /// <summary>
        /// Flame tongue as a field: the heart sits low in the belly so the cel core is a short inner tongue,
        /// the body the full tongue and the tip only edge colour, like the painted fire of the reference.
        /// </summary>
        private static Texture2D PaintTongue()
        {
            return Bake(96, 192, "VfxTongue", (u, v) =>
            {
                float center = 0.5f + 0.06f * Mathf.Sin(v * 6.5f) * v + 0.04f * v * v;
                float halfWidth = 0.46f * Mathf.Pow(Mathf.Clamp01(1f - v), 0.7f) * (0.45f + 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.25f)));
                if (halfWidth < 0.001f) return 0f;
                float lateral = Mathf.Abs(u - center) / halfWidth;
                float heart = Field(lateral) * (1f - 0.5f * v) * Mathf.Clamp01(v / 0.05f);
                return heart;
            });
        }

        /// <summary>Cloud of lobes as a field: smoke and dust that keep a lit body and a shaded underside.</summary>
        private static Texture2D PaintCloud()
        {
            Vector3[] circles =
            {
                new Vector3(0.50f, 0.47f, 0.31f), new Vector3(0.30f, 0.42f, 0.22f), new Vector3(0.70f, 0.44f, 0.24f),
                new Vector3(0.39f, 0.63f, 0.21f), new Vector3(0.62f, 0.64f, 0.20f), new Vector3(0.50f, 0.29f, 0.20f)
            };
            return Bake(128, 128, "VfxCloud", (u, v) =>
            {
                float best = 0f;
                for (int i = 0; i < circles.Length; i++)
                    best = Mathf.Max(best, Field(new Vector2(u - circles[i].x, v - circles[i].y).magnitude / circles[i].z));
                // The heart leans up so the core sits in the upper lobes and the underside stays edge-dark.
                return best * (0.82f + 0.18f * v);
            });
        }

        /// <summary>
        /// Irregular hit star: two long opposite spikes, two medium ones and four short diagonals, none the same
        /// length, around a small round heart. The white burst frame of every blow in the reference.
        /// </summary>
        private static Texture2D PaintSpike()
        {
            float[] angles = { 0f, 90f, 180f, 270f, 45f, 135f, 225f, 315f };
            float[] lengths = { 1.0f, 0.78f, 0.86f, 0.64f, 0.42f, 0.36f, 0.48f, 0.32f };
            float[] sharp = { 60f, 48f, 56f, 44f, 70f, 70f, 70f, 70f };
            return Bake(160, 160, "VfxSpike", (u, v) =>
            {
                Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
                float r = p.magnitude;
                float theta = Mathf.Atan2(p.y, p.x);
                float reach = 0.17f;
                for (int i = 0; i < angles.Length; i++)
                {
                    float c = Mathf.Cos(theta - angles[i] * Mathf.Deg2Rad);
                    if (c <= 0f) continue;
                    reach = Mathf.Max(reach, lengths[i] * Mathf.Pow(c, sharp[i]) + 0.17f * c);
                }
                return Field(r / reach);
            });
        }

        /// <summary>Crescent sweep as a field: fat in the middle, torn to nothing at both tips. Stroke over the top of the quad.</summary>
        private static Texture2D PaintCrescent()
        {
            return Bake(192, 192, "VfxCrescent", (u, v) =>
            {
                Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
                float radius = p.magnitude;
                float angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
                if (angle < 12f || angle > 168f) return 0f;
                float t = Mathf.InverseLerp(12f, 168f, angle);
                float thickness = 0.22f * Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.75f);
                if (thickness < 0.001f) return 0f;
                // The heart runs along the leading (outer) edge: the inner side is the shaded one.
                float lateral = Mathf.Abs(radius - 0.64f - thickness * 0.25f) / thickness;
                return Field(lateral) * Mathf.Sin(t * Mathf.PI);
            });
        }

        /// <summary>Broken piece of stone or glass: a lumpy polygon with one lit face and a dark edge.</summary>
        private static Texture2D PaintChunk()
        {
            return Bake(64, 64, "VfxChunk", (u, v) =>
            {
                Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
                float theta = Mathf.Atan2(p.y, p.x);
                float reach = 0.78f + 0.14f * Mathf.Sin(3f * theta + 1f) + 0.07f * Mathf.Sin(5f * theta + 2.5f);
                // Heart pushed up-left: the lit facet sits on one side, the other side keeps the edge tone.
                Vector2 heart = new Vector2(-0.18f, 0.16f);
                return Field((p - heart).magnitude / (reach * 0.9f)) * Mathf.Clamp01((reach - p.magnitude) * 8f + 0.5f);
            });
        }

        /// <summary>Teardrop pointing up the quad: blood and water drops, aligned with their velocity.</summary>
        private static Texture2D PaintDrop()
        {
            return Bake(48, 96, "VfxDrop", (u, v) =>
            {
                // Round belly at the bottom, tapering to a point at the top.
                float belly = 0.34f;
                float halfWidth = v < 0.35f
                    ? Mathf.Sqrt(Mathf.Max(0f, belly * belly - (v - 0.35f) * (v - 0.35f))) * 1.3f
                    : belly * 1.3f * Mathf.Pow(Mathf.Clamp01((1f - v) / 0.65f), 0.9f);
                if (halfWidth < 0.001f) return 0f;
                return Field(Mathf.Abs(u - 0.5f) / halfWidth) * Mathf.Clamp01((1f - v) * 6f) * Mathf.Clamp01(v * 8f);
            });
        }

        /// <summary>Speed line: a long thin streak, sharp at both ends, used behind anything that moves fast.</summary>
        private static Texture2D PaintStreak()
        {
            return Bake(160, 24, "VfxStreak", (u, v) =>
            {
                float along = 1f - Mathf.Pow(Mathf.Abs(u * 2f - 1f), 1.6f);
                if (along <= 0f) return 0f;
                return Field(Mathf.Abs(v * 2f - 1f) / along);
            });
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
