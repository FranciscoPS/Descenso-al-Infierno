using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Visual weight of a title card.</summary>
    internal enum AnnouncementStyle
    {
        /// <summary>Who does what to whom: one line right under the board.</summary>
        Event,
        /// <summary>Turn, round, boss phase, fallen hero: larger, with a sunburst.</summary>
        Major,
        /// <summary>Victory or defeat: full width, dead centre.</summary>
        Outcome
    }

    /// <summary>
    /// A single centred "title card" channel. Every combat beat shows one descriptive
    /// line with a pictogram, placed right under the board (like a subtitle) so the eye
    /// never has to travel to the screen edge and back. There is deliberately no subtitle: one idea, one line,
    /// held until the next beat replaces it, with a thin timer line showing the remaining
    /// time. The colour and the icon repeat the meaning of the words.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatAnnouncementUI : MonoBehaviour
    {
        /// <summary>
        /// Vertical offset of the title card from the screen centre (1600 × 900 reference).
        /// The card sits directly under the board, where the item hand lives while the player
        /// acts: the hand is hidden during every presentation beat, so this strip is always free,
        /// it never covers the boss, the side sections or the health panels that float above the
        /// cards, and it reads like a subtitle right below the action.
        /// </summary>
        private const float BandOffsetY = -270f;
        private const float EnterDuration = 0.34f;
        private const float SwapDuration = 0.18f;
        private const float ExitDuration = 0.3f;
        private const float PadX = 44f;
        private const float IconGap = 22f;

        private struct Layout
        {
            public float Width, Height, TitleMax, TitleMin, IconSize, OffsetY, SunburstSize, PlateAlpha, SunburstAlpha;
        }

        private RectTransform _root;
        private RectTransform _sunburstHost;
        private RectTransform _bandRoot;
        private CanvasGroup _bandGroup;
        private RectTransform _plate;
        private Image _plateImage;
        private Image _accentTop;
        private Image _accentBottom;
        private RawImage _glow;
        private Image _timer;
        private RectTransform _content;
        private RawImage _icon;
        private Text _title;
        private Outline _titleOutline;
        private Image _gemLeft;
        private Image _gemRight;
        private VfxShaderImage _sunburst;

        private bool _active;
        private bool _swap;
        private AnnouncementStyle _style;
        private Color _color;
        private float _start = -100f;
        private float _duration;
        private float _sunburstAngle;
        private float _sunburstAlpha;

        public bool IsActive => _active;
        /// <summary>A major or outcome card is on screen (input stays blocked while it reads).</summary>
        public bool IsAnnouncing => _active && _style != AnnouncementStyle.Event;
        public bool IsBusy => _active;

        /// <summary>Screen-centred rect (canvas units) the visible card occupies, so floating values can avoid it.</summary>
        public bool TryGetOccupiedRect(out Rect rect)
        {
            if (!_active || _bandRoot == null)
            {
                rect = default;
                return false;
            }
            Vector2 size = _bandRoot.sizeDelta;
            rect = new Rect(_bandRoot.anchoredPosition - size * 0.5f, size);
            return true;
        }

        public static CombatAnnouncementUI Create(Canvas canvas)
        {
            var rootObject = new GameObject("CombatAnnouncements", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(CombatAnnouncementUI));
            rootObject.transform.SetParent(canvas.transform, false);
            CombatAnnouncementUI ui = rootObject.GetComponent<CombatAnnouncementUI>();
            ui._root = (RectTransform)rootObject.transform;
            Stretch(ui._root);
            Canvas overlay = rootObject.GetComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = 118;
            CanvasGroup group = rootObject.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            ui.Build();
            return ui;
        }

        /// <summary>Show one title line. A call while another title is visible swaps the text in place.</summary>
        internal void Show(string title, Color color, VfxIcon icon, float duration, AnnouncementStyle style)
        {
            if (_root == null || string.IsNullOrWhiteSpace(title)) return;
            float now = Time.unscaledTime;
            _swap = _active && _style == style && now - _start > EnterDuration;
            _style = style;
            _color = color;
            _start = now;
            _duration = Mathf.Max(EnterDuration + ExitDuration + 0.4f, duration);
            _active = true;
            Layout layout = LayoutFor(style);
            ApplyLayout(layout, title, color, icon);
            _bandRoot.gameObject.SetActive(true);
            if (layout.SunburstSize > 0f)
            {
                _sunburstAlpha = layout.SunburstAlpha;
                EnsureSunburst(layout.SunburstSize);
            }
            else if (_sunburst != null)
            {
                CombatVfxLibrary.Release(_sunburst);
                _sunburst = null;
            }
            PerformanceFrameBudget.RequestFullRate(_duration + 0.1f);
            Apply(now);
        }

        public void Clear()
        {
            _active = false;
            if (_bandRoot != null) _bandRoot.gameObject.SetActive(false);
            if (_sunburst != null)
            {
                CombatVfxLibrary.Release(_sunburst);
                _sunburst = null;
            }
        }

        private void Update()
        {
            if (!_active) return;
            PerformanceFrameBudget.RequestFullRate();
            Apply(Time.unscaledTime);
        }

        private void OnDisable() => Clear();

        private void OnDestroy() => Clear();

        // --------------------------------------------------------------- playback
        private void Apply(float now)
        {
            float elapsed = now - _start;
            if (elapsed >= _duration)
            {
                Clear();
                return;
            }

            float enterDuration = _swap ? SwapDuration : EnterDuration;
            float enter = Mathf.Clamp01(elapsed / enterDuration);
            float exit = Mathf.Clamp01((elapsed - (_duration - ExitDuration)) / ExitDuration);
            float open = BackOut(enter);
            float smoothEnter = Smooth(enter);
            float smoothExit = Smooth(exit);
            float alpha = Mathf.Min(Mathf.Clamp01(enter * 1.8f), 1f - smoothExit);
            _bandGroup.alpha = alpha;

            float plateOpen = _swap ? 1f : Mathf.Max(0.001f, open);
            _plate.localScale = new Vector3(plateOpen, 1f - 0.3f * smoothExit, 1f);
            _content.localScale = Vector3.one * (1f + 0.14f * (1f - smoothEnter) + 0.06f * smoothExit);
            _content.anchoredPosition = new Vector2(0f, 10f * (1f - smoothEnter) + 18f * smoothExit);
            float iconPop = BackOut(Mathf.Clamp01((elapsed - 0.05f) / 0.3f));
            _icon.rectTransform.localScale = Vector3.one * Mathf.Max(0.001f, iconPop) * (1f + 0.04f * Mathf.Sin(elapsed * 3f));
            float lineWidth = Smooth(Mathf.Clamp01(enter * 1.3f - 0.15f));
            _accentTop.rectTransform.localScale = new Vector3(_swap ? 1f : lineWidth, 1f, 1f);
            _accentBottom.rectTransform.localScale = new Vector3(_swap ? 1f : lineWidth, 1f, 1f);
            _glow.rectTransform.localScale = new Vector3(0.6f + 0.6f * plateOpen, 1f, 1f);
            float remaining = 1f - Mathf.Clamp01(elapsed / _duration);
            _timer.rectTransform.localScale = new Vector3(remaining, 1f, 1f);

            if (_sunburst != null)
            {
                _sunburstAngle += Time.unscaledDeltaTime * 0.45f;
                _sunburst.Material.SetColor("_RayColor", new Color(_color.r, _color.g, _color.b, alpha * _sunburstAlpha));
                _sunburst.Material.SetFloat("_Angle", _sunburstAngle);
                _sunburst.Material.SetFloat("_Fade", 1f);
                _sunburst.Rect.localScale = Vector3.one * (0.85f + 0.25f * open + 0.05f * Mathf.Sin(elapsed * 3f));
            }
        }

        private static Layout LayoutFor(AnnouncementStyle style)
        {
            switch (style)
            {
                case AnnouncementStyle.Major:
                    return new Layout { Width = 1300f, Height = 124f, TitleMax = 54f, TitleMin = 30f, IconSize = 84f, OffsetY = BandOffsetY, SunburstSize = 560f, PlateAlpha = 0.94f, SunburstAlpha = 0.14f };
                case AnnouncementStyle.Outcome:
                    return new Layout { Width = 1800f, Height = 190f, TitleMax = 92f, TitleMin = 48f, IconSize = 132f, OffsetY = 0f, SunburstSize = 1100f, PlateAlpha = 0.96f, SunburstAlpha = 0.3f };
                default:
                    return new Layout { Width = 1240f, Height = 100f, TitleMax = 42f, TitleMin = 26f, IconSize = 64f, OffsetY = BandOffsetY, SunburstSize = 0f, PlateAlpha = 0.92f, SunburstAlpha = 0f };
            }
        }

        private void ApplyLayout(Layout layout, string title, Color color, VfxIcon icon) => ApplyLayout(layout, title, color, icon, _style);

        private void ApplyLayout(Layout layout, string title, Color color, VfxIcon icon, AnnouncementStyle style)
        {
            _bandRoot.sizeDelta = new Vector2(layout.Width, layout.Height);
            _bandRoot.anchoredPosition = new Vector2(0f, layout.OffsetY);
            _sunburstHost.anchoredPosition = new Vector2(0f, layout.OffsetY);
            _plate.sizeDelta = new Vector2(layout.Width, layout.Height);
            _plateImage.color = new Color(1f, 1f, 1f, layout.PlateAlpha);
            // Thin coloured stripes just inside the plate's gold line repeat the meaning of the words.
            _accentTop.rectTransform.sizeDelta = new Vector2(layout.Width - 40f, 2f);
            _accentTop.rectTransform.anchoredPosition = new Vector2(0f, layout.Height * 0.5f - 8f);
            _accentBottom.rectTransform.sizeDelta = new Vector2(layout.Width - 40f, 2f);
            _accentBottom.rectTransform.anchoredPosition = new Vector2(0f, -layout.Height * 0.5f + 8f);
            _accentTop.color = color;
            _accentBottom.color = color;
            _glow.rectTransform.sizeDelta = new Vector2(layout.Width * 1.25f, layout.Height * 2.2f);
            _glow.color = new Color(color.r, color.g, color.b, 0.28f);
            _timer.color = new Color(color.r, color.g, color.b, 0.9f);
            _title.font = style == AnnouncementStyle.Event ? CombatUITheme.Title : CombatUITheme.TitleBlack;

            bool hasIcon = icon != VfxIcon.None;
            _icon.gameObject.SetActive(hasIcon);
            if (hasIcon)
            {
                _icon.texture = CombatVfxIcons.Get(icon);
                _icon.color = Color.Lerp(color, Color.white, 0.2f);
                _icon.rectTransform.sizeDelta = new Vector2(layout.IconSize, layout.IconSize);
            }

            _title.text = title;
            _title.color = color;
            float iconSpace = hasIcon ? layout.IconSize + IconGap : 0f;
            float available = layout.Width - PadX * 2f - iconSpace;
            _title.fontSize = Mathf.RoundToInt(layout.TitleMax);
            float width = _title.preferredWidth;
            if (width > available && width > 0f)
            {
                int fitted = Mathf.Max(Mathf.RoundToInt(layout.TitleMin), Mathf.FloorToInt(layout.TitleMax * available / width));
                _title.fontSize = fitted;
                width = _title.preferredWidth;
            }
            _titleOutline.effectDistance = Vector2.one * Mathf.Clamp(_title.fontSize * 0.06f, 2f, 5f) * new Vector2(1f, -1f);
            float total = iconSpace + width;
            _icon.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + layout.IconSize * 0.5f, 0f);
            _title.rectTransform.sizeDelta = new Vector2(width + 16f, _title.fontSize + 20f);
            _title.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + iconSpace + width * 0.5f, 0f);
            // A gem at each end of the line, in the colour of the event.
            float gemSize = Mathf.Clamp(layout.IconSize * 0.34f, 18f, 40f);
            float gemOffset = total * 0.5f + gemSize * 1.3f;
            _gemLeft.rectTransform.sizeDelta = _gemRight.rectTransform.sizeDelta = new Vector2(gemSize, gemSize);
            _gemLeft.rectTransform.anchoredPosition = new Vector2(-gemOffset, 0f);
            _gemRight.rectTransform.anchoredPosition = new Vector2(gemOffset, 0f);
            _gemLeft.color = _gemRight.color = Color.Lerp(color, CombatUITheme.GoldLight, 0.4f);
        }

        private void EnsureSunburst(float size)
        {
            if (_sunburst == null || !_sunburst.InUse)
                _sunburst = CombatVfxLibrary.Acquire(VfxShader.Sunburst, _sunburstHost);
            if (_sunburst == null) return;
            _sunburst.Rect.SetAsFirstSibling();
            _sunburst.Rect.sizeDelta = new Vector2(size, size);
            _sunburst.Rect.anchoredPosition = Vector2.zero;
            _sunburst.Material.SetFloat("_RaySegments", 16f);
            _sunburst.Material.SetFloat("_RaySharpness", 3.2f);
            _sunburst.Material.SetFloat("_CoreIntensity", 0.35f);
            _sunburst.Material.SetFloat("_HoleRadius", 0f);
            _sunburst.Material.SetColor("_RayColor", Color.clear);
        }

        // --------------------------------------------------------------- building
        private void Build()
        {
            _sunburstHost = CreateRect("SunburstHost", _root, new Vector2(10f, 10f), new Vector2(0f, BandOffsetY));
            _bandRoot = CreateRect("TitleCard", _root, new Vector2(1240f, 100f), new Vector2(0f, BandOffsetY));
            _bandGroup = _bandRoot.gameObject.AddComponent<CanvasGroup>();
            _bandGroup.blocksRaycasts = false;

            var glowObject = new GameObject("Glow", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            glowObject.transform.SetParent(_bandRoot, false);
            _glow = glowObject.GetComponent<RawImage>();
            _glow.texture = CombatVfxLibrary.Dot;
            _glow.material = CombatVfxLibrary.MaterialFor(VfxTexture.Dot, true);
            _glow.raycastTarget = false;
            Center(_glow.rectTransform, new Vector2(1550f, 220f), Vector2.zero);

            _plate = CreatePanel("Plate", _bandRoot, new Vector2(1240f, 100f), Vector2.zero, Color.white);
            _plateImage = _plate.GetComponent<Image>();
            CombatUITheme.SkinPlate(_plateImage, PlateStyle.Dark, 0.92f);
            _accentTop = CreatePanel("AccentTop", _bandRoot, new Vector2(1200f, 2f), new Vector2(0f, 42f), Color.white).GetComponent<Image>();
            _accentBottom = CreatePanel("AccentBottom", _bandRoot, new Vector2(1200f, 2f), new Vector2(0f, -42f), Color.white).GetComponent<Image>();

            _timer = CreatePanel("Timer", _plate, Vector2.zero, Vector2.zero, Color.white).GetComponent<Image>();
            RectTransform timer = _timer.rectTransform;
            timer.anchorMin = new Vector2(0f, 0f);
            timer.anchorMax = new Vector2(1f, 0f);
            timer.pivot = new Vector2(0f, 0f);
            timer.sizeDelta = new Vector2(0f, 4f);
            timer.anchoredPosition = Vector2.zero;

            _content = CreateRect("Content", _bandRoot, Vector2.zero, Vector2.zero);

            var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            iconObject.transform.SetParent(_content, false);
            _icon = iconObject.GetComponent<RawImage>();
            _icon.raycastTarget = false;
            Center(_icon.rectTransform, new Vector2(64f, 64f), Vector2.zero);
            Shadow iconShadow = iconObject.AddComponent<Shadow>();
            iconShadow.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.9f);
            iconShadow.effectDistance = new Vector2(3f, -3f);

            _gemLeft = CombatUITheme.AddDiamond(_content, Vector2.zero, 22f, CombatUITheme.GoldLight, "GemLeft");
            _gemRight = CombatUITheme.AddDiamond(_content, Vector2.zero, 22f, CombatUITheme.GoldLight, "GemRight");

            _title = CombatUIFactory.CreateText("Title", _content, string.Empty);
            CombatUITheme.StyleText(_title, TextRole.Title);
            _title.fontSize = 42;
            _title.alignment = TextAnchor.MiddleCenter;
            _title.horizontalOverflow = HorizontalWrapMode.Overflow;
            _title.verticalOverflow = VerticalWrapMode.Overflow;
            _title.supportRichText = false;
            _title.resizeTextForBestFit = false;
            Center(_title.rectTransform, new Vector2(1100f, 64f), Vector2.zero);
            _titleOutline = _title.gameObject.AddComponent<Outline>();
            _titleOutline.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.95f);
            _titleOutline.effectDistance = new Vector2(3f, -3f);
            _bandRoot.gameObject.SetActive(false);
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            Center(rect, size, position);
            return rect;
        }

        private static RectTransform CreatePanel(string name, Transform parent, Vector2 size, Vector2 position, Color color)
        {
            RectTransform rect = CreateRect(name, parent, size, position);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static void Center(RectTransform rect, Vector2 size, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static float Smooth(float value) => value * value * (3f - 2f * value);

        private static float BackOut(float value)
        {
            const float overshoot = 1.5f;
            float t = value - 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }
    }
}
