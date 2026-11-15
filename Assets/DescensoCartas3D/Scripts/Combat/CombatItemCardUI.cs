using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatItemCardUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private RectTransform cardRect;
        [SerializeField] private Image background;
        [SerializeField] private Image accent;
        [SerializeField] private Text titleText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private Text footerText;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField, Min(0f)] private float hoverLift = 62f;
        [SerializeField, Min(1f)] private float hoverScale = 1.12f;
        [SerializeField, Min(1f)] private float transitionSpeed = 16f;

        private CombatItemCardMotionUI _motion;
        private CombatItemDefinition _definition;
        private Action<CombatItemCardUI> _clickHandler;
        private Action<CombatItemCardUI, bool> _hoverHandler;
        private Vector2 _restPosition;
        private float _restRotation;
        private Vector3 _restScale = Vector3.one;
        private int _restSiblingIndex;
        private bool _hovered;
        private bool _interactable = true;
        private bool _selected;
        private bool _hasDefinitionBinding;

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
            if (_motion != null) _motion.SetImmediate(_restPosition, _restRotation, _restScale);
        }

        private void OnValidate()
        {
            hoverLift = Mathf.Max(0f, hoverLift);
            hoverScale = Mathf.Max(1f, hoverScale);
            transitionSpeed = Mathf.Max(1f, transitionSpeed);
        }

        public static CombatItemCardUI Create(Transform parent, string objectName)
        {
            var cardObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(Image),
                typeof(CanvasGroup),
                typeof(CombatItemCardMotionUI),
                typeof(CombatItemCardUI));
            cardObject.transform.SetParent(parent, false);
            return cardObject.GetComponent<CombatItemCardUI>();
        }

        public static CombatItemDefinition GetDefaultDefinition(CombatItemKind kind)
            => new CombatItemDefinition(kind);

        public void Bind(CombatItemDefinition definition)
        {
            EnsureView();
            if (_hasDefinitionBinding && ReferenceEquals(_definition, definition)) return;
            _hasDefinitionBinding = true;
            _definition = definition;
            titleText.text = definition != null ? definition.DisplayName : "Objeto";
            descriptionText.text = definition != null ? definition.Description : "Sin descripción.";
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
            string label = footer ?? string.Empty;
            if (_interactable == interactable && footerText.text == label) return;
            _interactable = interactable;
            footerText.text = label;
            canvasGroup.alpha = interactable ? 1f : 0.58f;
            RefreshColors();
        }

        public void SetSelected(bool selected)
        {
            if (_selected == selected) return;
            _selected = selected;
            RefreshColors();
            ApplyTarget(false);
        }

        public void SetCardSize(Vector2 size)
        {
            EnsureView();
            if ((cardRect.sizeDelta - size).sqrMagnitude <= 0.0001f) return;
            cardRect.sizeDelta = size;
            bool large = size.y >= 300f;
            titleText.fontSize = large ? 26 : 19;
            titleText.resizeTextMaxSize = titleText.fontSize;
            descriptionText.fontSize = large ? 19 : 14;
            footerText.fontSize = large ? 15 : 12;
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

        private void EnsureView()
        {
            cardRect = cardRect != null ? cardRect : transform as RectTransform;
            background = background != null ? background : GetComponent<Image>();
            canvasGroup = canvasGroup != null ? canvasGroup : GetComponent<CanvasGroup>();
            _motion = _motion != null ? _motion : GetComponent<CombatItemCardMotionUI>();
            if (cardRect == null) cardRect = gameObject.AddComponent<RectTransform>();
            if (background == null) background = gameObject.AddComponent<Image>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            if (_motion == null) _motion = gameObject.AddComponent<CombatItemCardMotionUI>();

            cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            if (cardRect.sizeDelta.sqrMagnitude < 1f) cardRect.sizeDelta = new Vector2(158f, 218f);
            background.raycastTarget = true;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;

            if (accent == null)
            {
                Transform existing = transform.Find("Accent");
                if (existing != null) accent = existing.GetComponent<Image>();
            }

            if (accent == null)
            {
                var accentObject = new GameObject("Accent", typeof(RectTransform), typeof(Image));
                accentObject.transform.SetParent(transform, false);
                accent = accentObject.GetComponent<Image>();
            }

            // Gothic card: dark plate with gold lines; the item colour lives in a gem rule under the title.
            CombatUITheme.SkinPlate(background, PlateStyle.Dark, 0.99f);
            background.raycastTarget = true;
            RectTransform accentRect = accent.rectTransform;
            accentRect.anchorMin = new Vector2(0f, 1f);
            accentRect.anchorMax = Vector2.one;
            accentRect.pivot = new Vector2(0.5f, 1f);
            accentRect.offsetMin = new Vector2(16f, -68f);
            accentRect.offsetMax = new Vector2(-16f, -58f);
            accent.sprite = CombatUITheme.Divider;
            accent.type = Image.Type.Sliced;
            accent.raycastTarget = false;

            titleText = EnsureText(titleText, "Title", 16, FontStyle.Normal, TextAnchor.MiddleCenter);
            CombatUITheme.StyleText(titleText, TextRole.Title);
            CombatUITheme.AddShadow(titleText, 1.5f, 0.9f);
            // Long names ("REBOBINADOR") shrink instead of breaking mid-word in the wide serif.
            titleText.resizeTextForBestFit = true;
            titleText.resizeTextMinSize = 10;
            titleText.resizeTextMaxSize = 16;
            titleText.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(12f, -58f);
            titleRect.offsetMax = new Vector2(-12f, -14f);

            descriptionText = EnsureText(descriptionText, "Description", 12, FontStyle.Normal, TextAnchor.UpperLeft);
            CombatUITheme.StyleText(descriptionText, TextRole.Body);
            RectTransform descriptionRect = descriptionText.rectTransform;
            descriptionRect.anchorMin = Vector2.zero;
            descriptionRect.anchorMax = Vector2.one;
            descriptionRect.offsetMin = new Vector2(14f, 36f);
            descriptionRect.offsetMax = new Vector2(-14f, -74f);

            footerText = EnsureText(footerText, "Footer", 10, FontStyle.Normal, TextAnchor.MiddleCenter);
            CombatUITheme.StyleText(footerText, TextRole.Caption);
            RectTransform footerRect = footerText.rectTransform;
            footerRect.anchorMin = Vector2.zero;
            footerRect.anchorMax = new Vector2(1f, 0f);
            footerRect.pivot = new Vector2(0.5f, 0f);
            footerRect.offsetMin = new Vector2(10f, 9f);
            footerRect.offsetMax = new Vector2(-10f, 34f);
            RefreshColors();
        }

        private Text EnsureText(Text current, string objectName, int fontSize, FontStyle style, TextAnchor alignment)
        {
            if (current == null)
            {
                Transform existing = transform.Find(objectName);
                if (existing != null) current = existing.GetComponent<Text>();
            }

            if (current == null) current = CombatUIFactory.CreateText(objectName, transform, string.Empty);
            current.fontSize = fontSize;
            current.alignment = alignment;
            current.horizontalOverflow = HorizontalWrapMode.Wrap;
            current.verticalOverflow = VerticalWrapMode.Truncate;
            current.raycastTarget = false;
            return current;
        }

        private void ApplyTarget(bool immediate)
        {
            if (_motion == null) return;
            float lift = _hovered ? hoverLift : _selected ? hoverLift * 0.55f : 0f;
            float scale = _hovered ? hoverScale : _selected ? Mathf.Lerp(1f, hoverScale, 0.45f) : 1f;
            Vector2 position = _restPosition + Vector2.up * lift;
            float rotation = _hovered || _selected ? 0f : _restRotation;
            Vector3 targetScale = _restScale * scale;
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
            if (background == null || accent == null) return;
            Color color = _definition != null ? _definition.AccentColor : CombatUITheme.Muted;
            // The plate keeps its ink and gold; selection warms it, the item colour sits in the rule and the footer.
            background.color = _selected ? new Color(1.25f, 1.15f, 1.05f, 1f) : _interactable ? Color.white : new Color(0.82f, 0.8f, 0.8f, 1f);
            accent.color = _selected ? Color.Lerp(color, Color.white, 0.35f) : color;
            if (titleText != null) titleText.color = _selected ? CombatUITheme.GoldLight : CombatUITheme.Ivory;
            if (footerText != null) footerText.color = _selected ? CombatUITheme.GoldLight : Color.Lerp(CombatUITheme.Muted, color, 0.5f);
        }
    }

    internal sealed class CombatItemCardMotionUI : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private Vector2 _targetPosition;
        private Quaternion _targetRotation;
        private Vector3 _targetScale;
        private float _speed = 16f;

        private void Awake()
        {
            _rectTransform = transform as RectTransform;
            _targetPosition = _rectTransform != null ? _rectTransform.anchoredPosition : Vector2.zero;
            _targetRotation = transform.localRotation;
            _targetScale = transform.localScale;
            enabled = false;
        }

        private void Update()
        {
            PerformanceFrameBudget.RequestFullRate(0.1f);
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.ItemMotion);
            if (_rectTransform == null)
            {
                enabled = false;
                return;
            }

            float interpolation = 1f - Mathf.Exp(-_speed * Time.unscaledDeltaTime);
            _rectTransform.anchoredPosition = Vector2.Lerp(_rectTransform.anchoredPosition, _targetPosition, interpolation);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, _targetRotation, interpolation);
            transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, interpolation);

            if (!HasReachedTarget()) return;

            SetImmediate(_targetPosition, _targetRotation.eulerAngles.z, _targetScale);
        }

        public void SetTarget(Vector2 position, float rotation, Vector3 scale, float speed)
        {
            Quaternion targetRotation = Quaternion.Euler(0f, 0f, rotation);
            bool targetChanged = (_targetPosition - position).sqrMagnitude > 0.0001f
                                 || Quaternion.Angle(_targetRotation, targetRotation) > 0.01f
                                 || (_targetScale - scale).sqrMagnitude > 0.000001f;
            _targetPosition = position;
            _targetRotation = targetRotation;
            _targetScale = scale;
            _speed = Mathf.Max(1f, speed);
            if (_rectTransform == null) _rectTransform = transform as RectTransform;
            if (_rectTransform == null)
            {
                enabled = false;
                return;
            }

            if (!targetChanged && enabled) return;
            if (HasReachedTarget())
            {
                enabled = false;
                return;
            }

            PerformanceFrameBudget.RequestFullRate(0.6f);
            enabled = true;
        }

        public void SetImmediate(Vector2 position, float rotation, Vector3 scale)
        {
            _targetPosition = position;
            _targetRotation = Quaternion.Euler(0f, 0f, rotation);
            _targetScale = scale;
            if (_rectTransform == null) _rectTransform = transform as RectTransform;
            if (_rectTransform != null) _rectTransform.anchoredPosition = position;
            transform.localRotation = _targetRotation;
            transform.localScale = scale;
            enabled = false;
        }

        private bool HasReachedTarget()
        {
            return _rectTransform != null
                   && (_rectTransform.anchoredPosition - _targetPosition).sqrMagnitude <= 0.04f
                   && Quaternion.Angle(transform.localRotation, _targetRotation) <= 0.08f
                   && (transform.localScale - _targetScale).sqrMagnitude <= 0.000004f;
        }
    }
}
