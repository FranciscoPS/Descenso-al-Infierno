using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Which plate a panel wears.</summary>
    public enum PlateStyle
    {
        /// <summary>Near-black crimson plate with a double gold line and corner gems: panels, tooltips, title cards.</summary>
        Dark,
        /// <summary>Crimson plate with gold line: primary buttons and highlighted rows.</summary>
        Crimson,
        /// <summary>Only the gold frame, transparent centre: borders around content that paints its own back.</summary>
        Frame,
        /// <summary>Sunken dark well with a hairline: bars, chips, inner rows.</summary>
        Inset,
        /// <summary>Dark slate plate with a muted line: secondary buttons.</summary>
        Slate
    }

    /// <summary>Typographic role of a label.</summary>
    public enum TextRole
    {
        /// <summary>Headings in the gothic serif, ivory.</summary>
        Title,
        /// <summary>Gold heading for emphasis (names, totals).</summary>
        TitleGold,
        /// <summary>Running text in the book serif.</summary>
        Body,
        /// <summary>Bold running text.</summary>
        BodyBold,
        /// <summary>Small muted annotations.</summary>
        Caption,
        /// <summary>Numbers that pop (damage, totals): gothic serif, no fake bold.</summary>
        Number
    }

    public enum ButtonStyle { Primary, Secondary, Danger }

    /// <summary>
    /// Visual identity of the combat UI, borrowed from Castlevania: Belmont's Curse. Everything is
    /// generated at runtime (no imported sprites): near-black crimson plates with a thin double gold
    /// line and corner gems, ivory serif text, gold for the heroes, crimson for the Judge, teal for
    /// healing, ice for shields, violet for items and special slots. Fonts come from
    /// Resources/Fonts (OFL): Cinzel Decorative for titles and numbers, Alegreya Sans for running text
    /// (descriptions, tooltips, instructions): Almendra read badly at those sizes.
    /// </summary>
    public static class CombatUITheme
    {
        // ------------------------------------------------------------------ palette
        public static readonly Color Ink = new Color(0.040f, 0.018f, 0.035f, 1f);
        public static readonly Color Plate = new Color(0.105f, 0.040f, 0.070f, 1f);
        public static readonly Color PlateLight = new Color(0.170f, 0.065f, 0.105f, 1f);
        public static readonly Color Crimson = new Color(0.700f, 0.070f, 0.185f, 1f);
        public static readonly Color CrimsonDeep = new Color(0.430f, 0.040f, 0.130f, 1f);
        public static readonly Color Salmon = new Color(0.945f, 0.385f, 0.430f, 1f);
        public static readonly Color Gold = new Color(0.850f, 0.640f, 0.255f, 1f);
        public static readonly Color GoldLight = new Color(0.965f, 0.850f, 0.540f, 1f);
        public static readonly Color GoldDark = new Color(0.520f, 0.370f, 0.120f, 1f);
        public static readonly Color Ivory = new Color(0.955f, 0.905f, 0.810f, 1f);
        public static readonly Color Muted = new Color(0.720f, 0.630f, 0.540f, 1f);
        public static readonly Color Teal = new Color(0.230f, 0.900f, 0.700f, 1f);
        public static readonly Color TealLight = new Color(0.700f, 1.000f, 0.900f, 1f);
        public static readonly Color Ice = new Color(0.560f, 0.820f, 1.000f, 1f);
        public static readonly Color Violet = new Color(0.760f, 0.450f, 0.960f, 1f);
        public static readonly Color FireYellow = new Color(1.000f, 0.840f, 0.360f, 1f);
        public static readonly Color FireOrange = new Color(1.000f, 0.560f, 0.160f, 1f);
        public static readonly Color FireRed = new Color(0.920f, 0.250f, 0.140f, 1f);
        public static readonly Color FireCream = new Color(1.000f, 0.970f, 0.840f, 1f);
        public static readonly Color Slate = new Color(0.120f, 0.095f, 0.140f, 1f);

        // ------------------------------------------------------------------- fonts
        private static Font _title;
        private static Font _titleBlack;
        private static Font _body;
        private static Font _bodyBold;
        private static Font _bodyItalic;
        private static Font _fallback;

        /// <summary>Cinzel Decorative Bold: titles, names, numbers.</summary>
        public static Font Title => Load(ref _title, "Fonts/CinzelDecorative-Bold");
        /// <summary>Cinzel Decorative Black: the big announcements.</summary>
        public static Font TitleBlack => Load(ref _titleBlack, "Fonts/CinzelDecorative-Black");
        /// <summary>Alegreya Sans Regular: descriptions, tooltips and instructions.</summary>
        public static Font Body => Load(ref _body, "Fonts/AlegreyaSans-Regular");
        public static Font BodyBold => Load(ref _bodyBold, "Fonts/AlegreyaSans-Bold");
        public static Font BodyItalic => Load(ref _bodyItalic, "Fonts/AlegreyaSans-Italic");

        private static Font Load(ref Font cache, string resource)
        {
            if (cache != null) return cache;
            cache = Resources.Load<Font>(resource);
            if (cache != null) return cache;
            if (_fallback == null) _fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _fallback;
        }

        // ----------------------------------------------------------------- sprites
        private static readonly Dictionary<PlateStyle, Sprite> Plates = new Dictionary<PlateStyle, Sprite>();
        private static Sprite _diamond;
        private static Sprite _divider;
        private static Sprite _round;

        /// <summary>Folder (under Resources) of the exported plate sprites that prefabs and scenes reference.</summary>
        public const string SpriteResources = "UI/Belmont/";

        // Pictogramas de cifras y títulos: PNG editables en Resources/UI/Iconos; el código sólo los pinta si faltan.
        public static string[] IconNames() => CombatVfxIcons.Names();
        public static Texture2D PaintedIcon(string name) => CombatVfxIcons.Painted(name);

        /// <summary>
        /// The plate sprite of a style. The exported asset (Resources/UI/Belmont/Plate_*.png) comes first, so a
        /// prefab keeps a real reference and the PNG can be repainted by hand; it is only painted in code when the
        /// asset is missing.
        /// </summary>
        public static Sprite PlateSprite(PlateStyle style)
        {
            if (Plates.TryGetValue(style, out Sprite sprite) && sprite != null) return sprite;
            sprite = Resources.Load<Sprite>(SpriteResources + "Plate_" + style);
            if (sprite == null) sprite = PaintPlate(style);
            Plates[style] = sprite;
            return sprite;
        }

        /// <summary>The plate painted from scratch, ignoring any exported asset (used to export it the first time).</summary>
        public static Sprite PaintedPlate(PlateStyle style) => PaintPlate(style);
        public static Sprite PaintedDiamond() => PaintDiamond();
        public static Sprite PaintedDivider() => PaintDivider();
        public static Sprite PaintedRound() => PaintRound();

        /// <summary>Small gold gem (rotated square with a dark heart) used as an ornament.</summary>
        public static Sprite Diamond => _diamond != null ? _diamond : _diamond = LoadOrPaint("Diamond", PaintDiamond);
        /// <summary>Thin gold rule with a diamond in the middle.</summary>
        public static Sprite Divider => _divider != null ? _divider : _divider = LoadOrPaint("Divider", PaintDivider);
        /// <summary>Hard-edged disc for chips and dots.</summary>
        public static Sprite Round => _round != null ? _round : _round = LoadOrPaint("Round", PaintRound);

        private static Sprite LoadOrPaint(string name, System.Func<Sprite> paint)
        {
            Sprite sprite = Resources.Load<Sprite>(SpriteResources + name);
            return sprite != null ? sprite : paint();
        }

        // ----------------------------------------------------------------- helpers
        /// <summary>Dress an Image as a plate. The alpha scales the whole plate.</summary>
        public static void SkinPlate(Image image, PlateStyle style, float alpha = 1f)
        {
            if (image == null) return;
            image.sprite = PlateSprite(style);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
            image.color = new Color(1f, 1f, 1f, alpha);
            // The plate paints its own line; a uGUI Outline would double it.
            Outline outline = image.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
        }

        public static void StyleText(Text text, TextRole role) => StyleText(text, role, null);

        public static void StyleText(Text text, TextRole role, Color? color)
        {
            if (text == null) return;
            switch (role)
            {
                // The gothic serif sits taller than the old sans; single-line titles and numbers must never be
                // truncated away by a rect measured for the previous font.
                case TextRole.Title:
                    text.font = Title;
                    text.fontStyle = FontStyle.Normal;
                    text.color = color ?? Ivory;
                    text.verticalOverflow = VerticalWrapMode.Overflow;
                    break;
                case TextRole.TitleGold:
                    text.font = Title;
                    text.fontStyle = FontStyle.Normal;
                    text.color = color ?? GoldLight;
                    text.verticalOverflow = VerticalWrapMode.Overflow;
                    break;
                case TextRole.Number:
                    text.font = TitleBlack;
                    text.fontStyle = FontStyle.Normal;
                    text.color = color ?? Ivory;
                    text.verticalOverflow = VerticalWrapMode.Overflow;
                    text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    break;
                case TextRole.BodyBold:
                    text.font = BodyBold;
                    text.fontStyle = FontStyle.Normal;
                    text.color = color ?? Ivory;
                    break;
                case TextRole.Caption:
                    text.font = BodyItalic;
                    text.fontStyle = FontStyle.Normal;
                    text.color = color ?? Muted;
                    break;
                default:
                    text.font = Body;
                    text.fontStyle = FontStyle.Normal;
                    text.color = color ?? Ivory;
                    break;
            }
        }

        /// <summary>Ink shadow under a label so it reads over any plate or flame.</summary>
        public static Shadow AddShadow(Text text, float distance = 2f, float alpha = 0.85f)
        {
            if (text == null) return null;
            Shadow shadow = text.GetComponent<Shadow>();
            if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(Ink.r, Ink.g, Ink.b, alpha);
            shadow.effectDistance = new Vector2(distance, -distance);
            return shadow;
        }

        public static void StyleButton(Button button, ButtonStyle style)
        {
            if (button == null) return;
            Image image = button.GetComponent<Image>();
            if (image != null)
            {
                SkinPlate(image, style == ButtonStyle.Primary ? PlateStyle.Crimson : style == ButtonStyle.Danger ? PlateStyle.Crimson : PlateStyle.Slate);
                button.targetGraphic = image;
            }
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.12f, 1.0f, 1f);
            colors.pressedColor = new Color(0.78f, 0.74f, 0.74f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.52f, 0.52f, 0.7f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                StyleText(label, TextRole.Title, style == ButtonStyle.Primary ? GoldLight : style == ButtonStyle.Danger ? Salmon : Ivory);
                AddShadow(label, 1.5f, 0.9f);
            }
        }

        /// <summary>A small gem image, for the ends of a title or the corners of a frame.</summary>
        public static Image AddDiamond(Transform parent, Vector2 anchoredPosition, float size, Color color, string name = "Gem")
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            image.sprite = Diamond;
            image.color = color;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = anchoredPosition;
            return image;
        }

        /// <summary>A horizontal gold rule with a diamond in the middle.</summary>
        public static Image AddDivider(Transform parent, Vector2 anchoredPosition, float width, Color color, string name = "Divider")
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            image.sprite = Divider;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, 10f);
            rect.anchoredPosition = anchoredPosition;
            return image;
        }

        // ---------------------------------------------------------------- painting
        private static Sprite PaintPlate(PlateStyle style)
        {
            const int size = 96;
            const int border = 30;
            Color fill, line, lineInner, gem;
            bool hollow = false;
            switch (style)
            {
                case PlateStyle.Crimson:
                    fill = Crimson; line = GoldLight; lineInner = Gold; gem = GoldLight;
                    break;
                case PlateStyle.Frame:
                    fill = Color.clear; line = Gold; lineInner = GoldDark; gem = GoldLight; hollow = true;
                    break;
                case PlateStyle.Inset:
                    fill = Ink; line = GoldDark; lineInner = Color.clear; gem = Color.clear;
                    break;
                case PlateStyle.Slate:
                    fill = Slate; line = Muted; lineInner = new Color(0.4f, 0.34f, 0.3f, 1f); gem = Muted;
                    break;
                default:
                    fill = Plate; line = Gold; lineInner = GoldDark; gem = GoldLight;
                    break;
            }

            var texture = NewTexture(size, size, "UiPlate_" + style);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float edge = Mathf.Min(Mathf.Min(fx, fy), Mathf.Min(size - fx, size - fy));
                Color color = fill;
                if (hollow) color = Color.clear;
                // Outer bevel: a 1px darker rim keeps the plate separated from whatever lies behind.
                if (edge < 1.5f) color = Lerp(Ink, 1f, style == PlateStyle.Frame ? 0f : 0.9f);
                // Main gold line.
                float mainLine = Band(edge, 3.0f, 5.4f);
                color = Color.Lerp(color, line, mainLine);
                // Thin inner line.
                if (lineInner.a > 0f) color = Color.Lerp(color, lineInner, Band(edge, 9.0f, 10.0f) * 0.85f);
                // Corner gems: a rotated square sitting on the inner line at each corner.
                if (gem.a > 0f)
                {
                    float gx = Mathf.Min(fx, size - fx) - 13f;
                    float gy = Mathf.Min(fy, size - fy) - 13f;
                    float diamond = Mathf.Abs(gx) + Mathf.Abs(gy);
                    float gemMask = 1f - Mathf.Clamp01(diamond - 5.5f);
                    color = Color.Lerp(color, gem, gemMask);
                    float heart = 1f - Mathf.Clamp01(diamond - 2.2f);
                    color = Color.Lerp(color, style == PlateStyle.Crimson ? CrimsonDeep : Plate, heart * 0.9f);
                }
                pixels[y * size + x] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }

        private static Sprite PaintDiamond()
        {
            const int size = 32;
            var texture = NewTexture(size, size, "UiDiamond");
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - half);
                float dy = Mathf.Abs(y + 0.5f - half);
                float outer = 1f - Mathf.Clamp01((dx + dy) - (half - 2f));
                float heart = 1f - Mathf.Clamp01((dx + dy) - (half * 0.42f));
                Color color = Color.white;
                color.a = outer;
                color = Color.Lerp(color, new Color(0.25f, 0.12f, 0.1f, outer), heart * 0.85f);
                pixels[y * size + x] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite PaintDivider()
        {
            const int width = 96, height = 10;
            var texture = NewTexture(width, height, "UiDivider");
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float fy = y + 0.5f - height * 0.5f;
                float fx = x + 0.5f - width * 0.5f;
                float line = 1f - Mathf.Clamp01(Mathf.Abs(fy) - 0.6f);
                float diamond = 1f - Mathf.Clamp01((Mathf.Abs(fx) + Mathf.Abs(fy)) - 4f);
                float alpha = Mathf.Max(line * 0.9f, diamond);
                pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect,
                new Vector4(40f, 0f, 40f, 0f));
        }

        private static Sprite PaintRound()
        {
            const int size = 48;
            var texture = NewTexture(size, size, "UiRound");
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude;
                pixels[y * size + x] = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(distance - (half - 1.5f)));
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect,
                new Vector4(20f, 20f, 20f, 20f));
        }

        private static float Band(float value, float from, float to)
        {
            return Mathf.Clamp01(value - from + 0.5f) * Mathf.Clamp01(to - value + 0.5f);
        }

        private static Color Lerp(Color color, float alpha, float mix)
        {
            Color result = color;
            result.a = alpha;
            return Color.Lerp(color, result, mix);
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
