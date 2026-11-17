using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// An item card. Its look lives in the prefab Resources/UI/CartaObjeto: plate, rule, fonts, sizes and
    /// colours are edited there and this component only writes the item's texts, tints the rule with the
    /// item's colour and moves the card. Wherever a card is shown at another size (hand, offer, roll window)
    /// the whole card is scaled, so one change in the prefab changes every card in the game.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatItemCardUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public const string PrefabName = "CartaObjeto";

        [Header("Partes de la carta")]
        [SerializeField] private RectTransform cardRect;
        [SerializeField] private Image background;
        [Tooltip("Filete bajo el título: toma el color del objeto.")]
        [SerializeField] private Image accent;
        [SerializeField] private Text titleText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private Text footerText;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Movimiento")]
        [SerializeField, Min(0f)] private float hoverLift = 62f;
        [SerializeField, Min(1f)] private float hoverScale = 1.12f;
        [SerializeField, Min(1f)] private float transitionSpeed = 16f;

        [Header("Estados")]
        [Tooltip("Opacidad de la carta cuando no se puede usar.")]
        [SerializeField, Range(0f, 1f)] private float disabledAlpha = 0.58f;
        [Tooltip("Tinte de la placa: normal, seleccionada y no disponible.")]
        [SerializeField] private Color plateTint = Color.white;
        [SerializeField] private Color plateSelectedTint = new Color(1.25f, 1.15f, 1.05f, 1f);
        [SerializeField] private Color plateDisabledTint = new Color(0.82f, 0.8f, 0.8f, 1f);
        [SerializeField] private Color titleColor = new Color(0.955f, 0.905f, 0.810f, 1f);
        [SerializeField] private Color selectedColor = new Color(0.965f, 0.850f, 0.540f, 1f);
        [SerializeField] private Color mutedColor = new Color(0.720f, 0.630f, 0.540f, 1f);

        private CombatItemCardMotionUI _motion;
        private CombatItemDefinition _definition;
        private Action<CombatItemCardUI> _clickHandler;
        private Action<CombatItemCardUI, bool> _hoverHandler;
        private Vector2 _restPosition;
        private float _restRotation;
        private Vector3 _restScale = Vector3.one;
        private float _sizeScale = 1f;
        private int _restSiblingIndex;
        private bool _hovered;
        private bool _interactable = true;
        private bool _selected;
        private bool _hasDefinitionBinding;
        private bool _resolved;

        public CombatItemDefinition Definition => _definition;
        public CombatItemKind Kind => _definition != null ? _definition.Kind : default;
        public RectTransform RectTransform => cardRect;
        public bool IsHovered => _hovered;

        private void Awake()
        {
            EnsureView();
        }

        private void OnDisable()
        {
            _hovered = false;
            if (_motion != null) _motion.SetImmediate(_restPosition, _restRotation, _restScale * _sizeScale);
        }

        private void OnValidate()
        {
            hoverLift = Mathf.Max(0f, hoverLift);
            hoverScale = Mathf.Max(1f, hoverScale);
            transitionSpeed = Mathf.Max(1f, transitionSpeed);
        }

        /// <summary>A new card from the prefab, as a child of <paramref name="parent"/>.</summary>
        public static CombatItemCardUI Create(Transform parent, string objectName)
        {
            CombatItemCardUI card = CombatUIViews.Spawn<CombatItemCardUI>(parent, PrefabName);
            if (card != null) card.name = objectName;
            return card;
        }

        public static CombatItemDefinition GetDefaultDefinition(CombatItemKind kind)
            => new CombatItemDefinition(kind);

        public void Bind(CombatItemDefinition definition)
        {
            EnsureView();
            if (_hasDefinitionBinding && ReferenceEquals(_definition, definition)) return;
            _hasDefinitionBinding = true;
            _definition = definition;
            if (titleText != null) titleText.text = definition != null ? definition.DisplayName : "Objeto";
            if (descriptionText != null) descriptionText.text = definition != null ? definition.Description : "Sin descripción.";
            RefreshColors();
        }

        public void Bind(CombatItemKind kind)
        {
            Bind(GetDefaultDefinition(kind));
        }

        public void SetClickHandler(Action<CombatItemCardUI> handler)
        {
            _clickHandler = handler;
        }

        public void SetHoverHandler(Action<CombatItemCardUI, bool> handler)
        {
            _hoverHandler = handler;
        }

        public void SetInteraction(bool interactable, string footer)
        {
            EnsureView();
            string label = footer ?? string.Empty;
            if (_interactable == interactable && footerText != null && footerText.text == label) return;
            _interactable = interactable;
            if (footerText != null) footerText.text = label;
            if (canvasGroup != null) canvasGroup.alpha = interactable ? 1f : disabledAlpha;
            RefreshColors();
        }

        public void SetSelected(bool selected)
        {
            if (_selected == selected) return;
            _selected = selected;
            RefreshColors();
            ApplyTarget(false);
        }

        /// <summary>
        /// Show the card at <paramref name="size"/>. The prefab is never resized: the card is scaled as a whole
        /// from its authored height, so its texts keep the proportions drawn in the prefab.
        /// </summary>
        public void SetCardSize(Vector2 size)
        {
            EnsureView();
            float authored = cardRect != null ? cardRect.rect.height : 0f;
            if (authored < 1f && cardRect != null) authored = cardRect.sizeDelta.y;
            float scale = authored > 1f ? Mathf.Max(0.01f, size.y / authored) : 1f;
            if (Mathf.Approximately(scale, _sizeScale)) return;
            _sizeScale = scale;
            ApplyTarget(true);
        }

        public void SetHoverPresentation(float lift, float scale)
        {
            float nextLift = Mathf.Max(0f, lift);
            float nextScale = Mathf.Max(1f, scale);
            if (Mathf.Approximately(hoverLift, nextLift) && Mathf.Approximately(hoverScale, nextScale)) return;
            hoverLift = nextLift;
            hoverScale = nextScale;
            ApplyTarget(false);
        }

        public void SetRestPose(Vector2 position, float rotation, float scale, bool immediate)
        {
            _restPosition = position;
            _restRotation = rotation;
            _restScale = Vector3.one * Mathf.Max(0.01f, scale);
            ApplyTarget(immediate);
        }

        public void SetRestSiblingIndex(int siblingIndex)
        {
            _restSiblingIndex = Mathf.Max(0, siblingIndex);
            if (!_hovered) RestoreSiblingIndex();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_hovered) return;
            _hovered = true;
            transform.SetAsLastSibling();
            ApplyTarget(false);
            _hoverHandler?.Invoke(this, true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_hovered) return;
            _hovered = false;
            RestoreSiblingIndex();
            ApplyTarget(false);
            _hoverHandler?.Invoke(this, false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_interactable || eventData.button != PointerEventData.InputButton.Left) return;
            _clickHandler?.Invoke(this);
        }

        /// <summary>Pick up the parts the prefab did not wire by hand. Nothing is created or restyled here.</summary>
        private void EnsureView()
        {
            if (_resolved) return;
            _resolved = true;
            if (cardRect == null) cardRect = transform as RectTransform;
            if (background == null) background = GetComponent<Image>();
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            _motion = GetComponent<CombatItemCardMotionUI>();
            if (_motion == null) _motion = gameObject.AddComponent<CombatItemCardMotionUI>();
        }

        private void ApplyTarget(bool immediate)
        {
            EnsureView();
            if (_motion == null) return;
            float lift = _hovered ? hoverLift : _selected ? hoverLift * 0.55f : 0f;
            float scale = _hovered ? hoverScale : _selected ? Mathf.Lerp(1f, hoverScale, 0.45f) : 1f;
            Vector2 position = _restPosition + Vector2.up * lift;
            float rotation = _hovered || _selected ? 0f : _restRotation;
            Vector3 targetScale = _restScale * (scale * _sizeScale);
            if (immediate) _motion.SetImmediate(position, rotation, targetScale);
            else _motion.SetTarget(position, rotation, targetScale, transitionSpeed);
        }

        private void RestoreSiblingIndex()
        {
            if (transform.parent == null) return;
            int maximum = Mathf.Max(0, transform.parent.childCount - 1);
            transform.SetSiblingIndex(Mathf.Clamp(_restSiblingIndex, 0, maximum));
        }

        private void RefreshColors()
        {
            Color color = _definition != null ? _definition.AccentColor : mutedColor;
            // The plate keeps its ink and gold; selection warms it, the item colour sits in the rule and the footer.
            if (background != null) background.color = _selected ? plateSelectedTint : _interactable ? plateTint : plateDisabledTint;
            if (accent != null) accent.color = _selected ? Color.Lerp(color, Color.white, 0.35f) : color;
            if (titleText != null) titleText.color = _selected ? selectedColor : titleColor;
            if (footerText != null) footerText.color = _selected ? selectedColor : Color.Lerp(mutedColor, color, 0.5f);
        }
    }
}
