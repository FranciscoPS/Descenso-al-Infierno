using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Visual weight of a title card.</summary>
    internal enum AnnouncementStyle
    {
        /// <summary>Who does what to whom: one line right under the board.</summary>
        Event,
        /// <summary>Turn, round, boss phase, fallen hero: larger.</summary>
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
    /// The three cards (event, major, outcome) are authored in the prefab Resources/UI/Anuncios
    /// (<see cref="CombatAnnouncementCardView"/>): where each sits, how big it is and its fonts are edited there.
    /// This component only writes the line, tints it and plays the entrance and exit.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatAnnouncementUI : MonoBehaviour
    {
        public const string PrefabName = "Anuncios";

        [Header("Tarjetas")]
        [SerializeField] private CombatAnnouncementCardView eventCard;
        [SerializeField] private CombatAnnouncementCardView majorCard;
        [SerializeField] private CombatAnnouncementCardView outcomeCard;

        [Header("Tiempos")]
        [SerializeField, Min(0.05f)] private float enterDuration = 0.34f;
        [SerializeField, Min(0.05f)] private float swapDuration = 0.18f;
        [SerializeField, Min(0.05f)] private float exitDuration = 0.3f;

        [Header("Color")]
        [Tooltip("Las gemas de los extremos mezclan el color del evento con este.")]
        [SerializeField] private Color gemBlend = new Color(0.965f, 0.850f, 0.540f, 1f);

        private CombatAnnouncementCardView _card;
        private int _maxFontSize;
        private bool _active;
        private bool _swap;
        private AnnouncementStyle _style;
        private Color _color;
        private float _start = -100f;
        private float _duration;
        private int _eventFont, _majorFont, _outcomeFont;
        private bool _initialized;

        public bool IsActive => _active;
        /// <summary>A major or outcome card is on screen (input stays blocked while it reads).</summary>
        public bool IsAnnouncing => _active && _style != AnnouncementStyle.Event;
        public bool IsBusy => _active;

        /// <summary>Screen-centred rect (canvas units) the visible card occupies, so floating values can avoid it.</summary>
        public bool TryGetOccupiedRect(out Rect rect)
        {
            if (!_active || _card == null)
            {
                rect = default;
                return false;
            }
            Vector2 size = _card.Rect.rect.size;
            rect = new Rect(_card.Rect.anchoredPosition - size * 0.5f, size);
            return true;
        }

        /// <summary>The announcements layer from the prefab (the instance placed in the scene, if there is one).</summary>
        public static CombatAnnouncementUI Create(Canvas canvas)
        {
            CombatAnnouncementUI ui = CombatUIViews.Resolve<CombatAnnouncementUI>(canvas.transform, PrefabName);
            if (ui == null) return null;
            ui.Initialize();
            return ui;
        }

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            // The font size drawn in the prefab is the largest a title gets; long lines shrink from it.
            _eventFont = eventCard != null && eventCard.title != null ? eventCard.title.fontSize : 42;
            _majorFont = majorCard != null && majorCard.title != null ? majorCard.title.fontSize : 54;
            _outcomeFont = outcomeCard != null && outcomeCard.title != null ? outcomeCard.title.fontSize : 92;
            HideCard(eventCard);
            HideCard(majorCard);
            HideCard(outcomeCard);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        /// <summary>Show one title line. A call while another title is visible swaps the text in place.</summary>
        internal void Show(string title, Color color, VfxIcon icon, float duration, AnnouncementStyle style)
        {
            Initialize();
            if (string.IsNullOrWhiteSpace(title)) return;
            CombatAnnouncementCardView card = CardFor(style);
            if (card == null) return;
            float now = Time.unscaledTime;
            _swap = _active && _style == style && now - _start > enterDuration;
            if (_card != null && _card != card) HideCard(_card);
            _card = card;
            _style = style;
            _color = color;
            _start = now;
            _duration = Mathf.Max(enterDuration + exitDuration + 0.4f, duration);
            _active = true;
            _maxFontSize = style == AnnouncementStyle.Outcome ? _outcomeFont : style == AnnouncementStyle.Major ? _majorFont : _eventFont;
            Fill(card, title, color, icon);
            card.gameObject.SetActive(true);
            PerformanceFrameBudget.RequestFullRate(_duration + 0.1f);
            Apply(now);
        }

        public void Clear()
        {
            _active = false;
            HideCard(_card);
        }

        private void Update()
        {
            if (!_active) return;
            PerformanceFrameBudget.RequestFullRate();
            Apply(Time.unscaledTime);
        }

        private void OnDisable() => Clear();

        private void OnDestroy() => Clear();

        private CombatAnnouncementCardView CardFor(AnnouncementStyle style)
        {
            switch (style)
            {
                case AnnouncementStyle.Major: return majorCard != null ? majorCard : eventCard;
                case AnnouncementStyle.Outcome: return outcomeCard != null ? outcomeCard : majorCard != null ? majorCard : eventCard;
                default: return eventCard != null ? eventCard : majorCard;
            }
        }

        private static void HideCard(CombatAnnouncementCardView card)
        {
            if (card != null && card.gameObject.activeSelf) card.gameObject.SetActive(false);
        }

        // --------------------------------------------------------------- playback
        private void Apply(float now)
        {
            CombatAnnouncementCardView card = _card;
            if (card == null) return;
            float elapsed = now - _start;
            if (elapsed >= _duration)
            {
                Clear();
                return;
            }

            float currentEnter = _swap ? swapDuration : enterDuration;
            float enter = Mathf.Clamp01(elapsed / currentEnter);
            float exit = Mathf.Clamp01((elapsed - (_duration - exitDuration)) / exitDuration);
            float open = BackOut(enter);
            float smoothEnter = Smooth(enter);
            float smoothExit = Smooth(exit);
            float alpha = Mathf.Min(Mathf.Clamp01(enter * 1.8f), 1f - smoothExit);
            if (card.group != null) card.group.alpha = alpha;

            float plateOpen = _swap ? 1f : Mathf.Max(0.001f, open);
            if (card.plate != null) card.plate.localScale = new Vector3(plateOpen, 1f - 0.3f * smoothExit, 1f);
            if (card.content != null)
            {
                card.content.localScale = Vector3.one * (1f + 0.14f * (1f - smoothEnter) + 0.06f * smoothExit);
                card.content.anchoredPosition = new Vector2(0f, 10f * (1f - smoothEnter) + 18f * smoothExit);
            }
            if (card.icon != null)
            {
                float iconPop = BackOut(Mathf.Clamp01((elapsed - 0.05f) / 0.3f));
                card.icon.rectTransform.localScale = Vector3.one * Mathf.Max(0.001f, iconPop) * (1f + 0.04f * Mathf.Sin(elapsed * 3f));
            }
            float lineWidth = _swap ? 1f : Smooth(Mathf.Clamp01(enter * 1.3f - 0.15f));
            if (card.accentTop != null) card.accentTop.rectTransform.localScale = new Vector3(lineWidth, 1f, 1f);
            if (card.accentBottom != null) card.accentBottom.rectTransform.localScale = new Vector3(lineWidth, 1f, 1f);
            if (card.glow != null) card.glow.rectTransform.localScale = new Vector3(0.6f + 0.6f * plateOpen, 1f, 1f);
            if (card.timer != null)
            {
                float remaining = 1f - Mathf.Clamp01(elapsed / _duration);
                card.timer.rectTransform.localScale = new Vector3(remaining, 1f, 1f);
            }
        }

        /// <summary>Write the line into the card and lay icon, title and gems out around the middle of the plate.</summary>
        private void Fill(CombatAnnouncementCardView card, string title, Color color, VfxIcon icon)
        {
            // Thin coloured stripes just inside the plate's gold line repeat the meaning of the words.
            if (card.accentTop != null) card.accentTop.color = color;
            if (card.accentBottom != null) card.accentBottom.color = color;
            if (card.glow != null) card.glow.color = new Color(color.r, color.g, color.b, card.glowAlpha);
            if (card.timer != null) card.timer.color = new Color(color.r, color.g, color.b, 0.9f);

            bool hasIcon = icon != VfxIcon.None && card.icon != null;
            float iconSize = 0f;
            if (card.icon != null)
            {
                card.icon.gameObject.SetActive(hasIcon);
                if (hasIcon)
                {
                    card.icon.texture = CombatVfxIcons.Get(icon);
                    card.icon.color = Color.Lerp(color, Color.white, 0.2f);
                    iconSize = card.icon.rectTransform.rect.width;
                }
            }
            if (card.title == null) return;

            card.title.text = title;
            card.title.color = color;
            float iconSpace = hasIcon ? iconSize + card.iconGap : 0f;
            float available = card.Rect.rect.width - card.padX * 2f - iconSpace;
            card.title.fontSize = _maxFontSize;
            float width = card.title.preferredWidth;
            if (width > available && width > 0f)
            {
                card.title.fontSize = Mathf.Max(card.minFontSize, Mathf.FloorToInt(_maxFontSize * available / width));
                width = card.title.preferredWidth;
            }
            if (card.titleOutline != null)
                card.titleOutline.effectDistance = Vector2.one * Mathf.Clamp(card.title.fontSize * 0.06f, 2f, 5f) * new Vector2(1f, -1f);
            float total = iconSpace + width;
            if (hasIcon) card.icon.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + iconSize * 0.5f, card.icon.rectTransform.anchoredPosition.y);
            RectTransform titleRect = card.title.rectTransform;
            titleRect.sizeDelta = new Vector2(width + 16f, titleRect.sizeDelta.y);
            titleRect.anchoredPosition = new Vector2(-total * 0.5f + iconSpace + width * 0.5f, titleRect.anchoredPosition.y);
            // A gem at each end of the line, in the colour of the event.
            if (card.gemLeft != null && card.gemRight != null)
            {
                float gemSize = card.gemLeft.rectTransform.rect.width;
                float gemOffset = total * 0.5f + gemSize * 1.3f;
                card.gemLeft.rectTransform.anchoredPosition = new Vector2(-gemOffset, card.gemLeft.rectTransform.anchoredPosition.y);
                card.gemRight.rectTransform.anchoredPosition = new Vector2(gemOffset, card.gemRight.rectTransform.anchoredPosition.y);
                card.gemLeft.color = card.gemRight.color = Color.Lerp(color, gemBlend, 0.4f);
            }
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
