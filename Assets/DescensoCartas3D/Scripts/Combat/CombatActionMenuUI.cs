using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatActionMenuUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private Camera interactionCamera;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform panel;
        [SerializeField] private RectTransform abilityTooltip;
        [SerializeField] private Text abilityTooltipText;
        [SerializeField, Min(0f)] private float hoverGrace = 0.18f;
        [SerializeField, Min(1f)] private float maxPickDistance = 2000f;

        private Card3D _activeCard;
        private Card3D _boundCard;
        private CombatController _boundController;
        private Renderer _activeCardRenderer;
        private Button _moveButton;
        private Button _attackButton;
        private Button _abilityButton;
        private RectTransform _abilityButtonRect;
        private float _visibleUntil;
        private bool _ownsPanel;
        private bool _ownsAbilityTooltip;
        private AbilityDefinition _tooltipAbility;
        private int _tooltipCooldown = -1;
        private Vector2 _lastPointerPosition;
        private bool _pointerInitialized;
        private bool _pointerOverCard;
        private bool _poseDirty;
        private bool _viewStateDirty;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (interactionCamera == null) interactionCamera = Camera.main;
            EnsureView();
            BindController();
            Hide();
            enabled = false;
        }

        private void OnValidate()
        {
            hoverGrace = Mathf.Max(0f, hoverGrace);
            maxPickDistance = Mathf.Max(1f, maxPickDistance);
        }

        private void OnDisable()
        {
            Hide();
        }

        private void Update()
        {
            if (_activeCard == null || controller == null || !controller.CanChoosePrimaryAction)
            {
                SetActiveCard(null);
                return;
            }

            bool viewStateChanged = _viewStateDirty;
            if (viewStateChanged)
            {
                _viewStateDirty = false;
                RefreshButtons();
            }

            Vector2 pointerPosition = Input.mousePosition;
            bool pointerMoved = !_pointerInitialized
                                || (pointerPosition - _lastPointerPosition).sqrMagnitude > 0.01f;
            if (pointerMoved)
            {
                _pointerInitialized = true;
                _lastPointerPosition = pointerPosition;
            }

            bool overPanel = IsPointerOverPanel(pointerPosition);
            if (!overPanel && (pointerMoved || _poseDirty))
                _pointerOverCard = IsPointerOverActiveCard(pointerPosition);
            bool overCard = !overPanel && _pointerOverCard;
            bool wasVisible = panel != null && panel.gameObject.activeSelf;

            if (overCard || overPanel)
            {
                _visibleUntil = Time.unscaledTime + hoverGrace;
                if (!wasVisible || _poseDirty)
                {
                    if (PositionPanel()) Show();
                    else Hide();
                }
            }
            else if (Time.unscaledTime >= _visibleUntil)
            {
                Hide();
            }

            bool isVisible = panel != null && panel.gameObject.activeSelf;
            if (pointerMoved || viewStateChanged || _poseDirty || wasVisible != isVisible)
                RefreshAbilityTooltip(pointerPosition);
            _poseDirty = false;
        }

        private void OnDestroy()
        {
            UnbindController();
            UnbindCard();
            if (_moveButton != null) _moveButton.onClick.RemoveListener(OnMove);
            if (_attackButton != null) _attackButton.onClick.RemoveListener(OnAttack);
            if (_abilityButton != null) _abilityButton.onClick.RemoveListener(OnAbility);
            if (_ownsPanel && panel != null) Destroy(panel.gameObject);
            if (_ownsAbilityTooltip && abilityTooltip != null) Destroy(abilityTooltip.gameObject);
        }

        public void Configure(CombatController combatController)
        {
            if (controller == combatController) return;
            UnbindController();
            controller = combatController;
            BindController();
            _viewStateDirty = true;
        }

        public void SetActiveCard(Card3D card)
        {
            if (_activeCard == card) return;
            UnbindCard();
            _activeCard = card;
            _activeCardRenderer = _activeCard != null ? _activeCard.GetComponentInChildren<Renderer>() : null;
            if (_activeCard != null)
            {
                _boundCard = _activeCard;
                _boundCard.PoseChanged += OnActiveCardPoseChanged;
            }
            _visibleUntil = 0f;
            _tooltipAbility = null;
            _tooltipCooldown = -1;
            _pointerInitialized = false;
            _pointerOverCard = false;
            _poseDirty = true;
            _viewStateDirty = true;
            Hide();
            enabled = _activeCard != null;
        }

        private void BindController()
        {
            if (_boundController == controller || controller == null) return;
            UnbindController();
            _boundController = controller;
            _boundController.ViewStateChanged += OnViewStateChanged;
        }

        private void UnbindController()
        {
            if (_boundController != null) _boundController.ViewStateChanged -= OnViewStateChanged;
            _boundController = null;
        }

        private void UnbindCard()
        {
            if (_boundCard != null) _boundCard.PoseChanged -= OnActiveCardPoseChanged;
            _boundCard = null;
        }

        private void OnViewStateChanged()
        {
            _viewStateDirty = true;
        }

        private void OnActiveCardPoseChanged()
        {
            _poseDirty = true;
        }

        private void EnsureView()
        {
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();

            if (panel == null)
            {
                Transform existing = canvas.transform.Find("CombatActionMenu");
                if (existing != null) panel = existing as RectTransform;
            }

            if (panel == null)
            {
                var panelObject = new GameObject("CombatActionMenu", typeof(RectTransform), typeof(Image));
                panelObject.transform.SetParent(canvas.transform, false);
                panel = (RectTransform)panelObject.transform;
                _ownsPanel = true;
            }

            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(390f, 58f);
            Image background = panel.GetComponent<Image>();
            if (background == null) background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.025f, 0.025f, 0.04f, 0.94f);
            background.raycastTarget = true;

            _moveButton = EnsureButton("Move", "MOVER", new Vector2(-128f, 0f), new Color(0.18f, 0.42f, 0.7f));
            _attackButton = EnsureButton("Attack", "ATACAR", Vector2.zero, new Color(0.72f, 0.2f, 0.18f));
            _abilityButton = EnsureButton("Ability", "HABILIDAD", new Vector2(128f, 0f), new Color(0.48f, 0.24f, 0.68f));
            _abilityButtonRect = _abilityButton.GetComponent<RectTransform>();

            _moveButton.onClick.RemoveListener(OnMove);
            _attackButton.onClick.RemoveListener(OnAttack);
            _abilityButton.onClick.RemoveListener(OnAbility);
            _moveButton.onClick.AddListener(OnMove);
            _attackButton.onClick.AddListener(OnAttack);
            _abilityButton.onClick.AddListener(OnAbility);
            EnsureAbilityTooltip();
            RefreshButtons();
        }

        private void EnsureAbilityTooltip()
        {
            if (abilityTooltip == null)
            {
                Transform existing = canvas.transform.Find("AbilityTooltip");
                if (existing != null) abilityTooltip = existing as RectTransform;
            }

            if (abilityTooltip == null)
            {
                var tooltipObject = new GameObject("AbilityTooltip", typeof(RectTransform), typeof(Image));
                tooltipObject.transform.SetParent(canvas.transform, false);
                abilityTooltip = (RectTransform)tooltipObject.transform;
                _ownsAbilityTooltip = true;
            }

            abilityTooltip.anchorMin = abilityTooltip.anchorMax = new Vector2(0.5f, 0.5f);
            abilityTooltip.pivot = Vector2.zero;
            abilityTooltip.sizeDelta = new Vector2(370f, 116f);
            Image background = abilityTooltip.GetComponent<Image>();
            if (background == null) background = abilityTooltip.gameObject.AddComponent<Image>();
            background.color = new Color(0.025f, 0.025f, 0.04f, 0.96f);
            background.raycastTarget = false;

            if (abilityTooltipText == null) abilityTooltipText = abilityTooltip.GetComponentInChildren<Text>(true);
            if (abilityTooltipText == null)
                abilityTooltipText = CombatUIFactory.CreateText("Description", abilityTooltip, string.Empty);

            RectTransform textRect = abilityTooltipText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 9f);
            textRect.offsetMax = new Vector2(-12f, -9f);
            abilityTooltipText.fontSize = 14;
            abilityTooltipText.alignment = TextAnchor.UpperLeft;
            abilityTooltipText.supportRichText = true;
            abilityTooltipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            abilityTooltipText.verticalOverflow = VerticalWrapMode.Truncate;
            abilityTooltipText.raycastTarget = false;
            abilityTooltip.gameObject.SetActive(false);
        }

        private Button EnsureButton(string objectName, string label, Vector2 position, Color color)
        {
            Transform existing = panel.Find(objectName);
            Button button = existing != null ? existing.GetComponent<Button>() : null;
            if (button == null) button = CombatUIFactory.CreateButton(objectName, panel, label);

            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(118f, 44f);

            Image image = button.GetComponent<Image>();
            image.color = color;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;

            Text text = button.GetComponentInChildren<Text>(true);
            text.text = label;
            text.fontSize = 16;
            text.fontStyle = FontStyle.Bold;
            return button;
        }

        private bool IsPointerOverActiveCard(Vector2 pointerPosition)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
            if (interactionCamera == null) interactionCamera = Camera.main;
            if (interactionCamera == null) return false;

            Ray ray = interactionCamera.ScreenPointToRay(pointerPosition);
            PhysicsQuerySync.BeforeQuery();
            if (!Physics.Raycast(ray, out RaycastHit hit, maxPickDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            return hit.collider.GetComponentInParent<Card3D>() == _activeCard;
        }

        private bool IsPointerOverPanel(Vector2 pointerPosition)
        {
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return panel != null
                   && panel.gameObject.activeSelf
                   && RectTransformUtility.RectangleContainsScreenPoint(panel, pointerPosition, canvasCamera);
        }

        private bool IsPointerOverAbilityButton(Vector2 pointerPosition)
        {
            if (_abilityButton == null || _abilityButtonRect == null || !_abilityButton.gameObject.activeInHierarchy)
                return false;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(
                _abilityButtonRect,
                pointerPosition,
                canvasCamera);
        }

        private bool PositionPanel()
        {
            if (_activeCard == null || canvas == null || panel == null) return false;
            if (interactionCamera == null) interactionCamera = Camera.main;
            if (interactionCamera == null) return false;

            Renderer cardRenderer = _activeCardRenderer;
            Vector3 worldPoint = cardRenderer != null
                ? new Vector3(cardRenderer.bounds.center.x, cardRenderer.bounds.max.y, cardRenderer.bounds.center.z)
                : _activeCard.transform.position;
            Vector3 screenPoint = interactionCamera.WorldToScreenPoint(worldPoint);
            if (screenPoint.z <= 0f) return false;

            RectTransform canvasRect = (RectTransform)canvas.transform;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, canvasCamera, out Vector2 localPoint))
                return false;

            localPoint.y += 48f;
            Vector2 halfSize = panel.sizeDelta * 0.5f;
            localPoint.x = Mathf.Clamp(localPoint.x, canvasRect.rect.xMin + halfSize.x, canvasRect.rect.xMax - halfSize.x);
            localPoint.y = Mathf.Clamp(localPoint.y, canvasRect.rect.yMin + halfSize.y, canvasRect.rect.yMax - halfSize.y);
            panel.anchoredPosition = localPoint;
            return true;
        }

        private void Show()
        {
            if (panel != null && !panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
        }

        private void Hide()
        {
            HideAbilityTooltip();
            if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
        }

        private void RefreshButtons()
        {
            if (_moveButton != null) _moveButton.interactable = controller != null && controller.CanMoveActiveCard;
            if (_abilityButton != null)
                _abilityButton.interactable = controller != null
                                             && controller.ActiveAbility != null
                                             && controller.ActiveAbilityCooldownRemaining == 0;
        }

        private void RefreshAbilityTooltip(Vector2 pointerPosition)
        {
            AbilityDefinition ability = controller?.ActiveAbility;
            if (ability == null
                || panel == null
                || !panel.gameObject.activeSelf
                || !IsPointerOverAbilityButton(pointerPosition))
            {
                HideAbilityTooltip();
                return;
            }

            int cooldown = controller.ActiveAbilityCooldownRemaining;
            if (_tooltipAbility != ability || _tooltipCooldown != cooldown)
            {
                string availability = cooldown > 0
                    ? $"Disponible en {FormatTurns(cooldown)}."
                    : "Disponible ahora.";
                abilityTooltipText.text =
                    $"<b>{ability.DisplayName}</b>\n{ability.Description}\nEnfriamiento: {FormatTurns(ability.Cooldown)}. {availability}";
                _tooltipAbility = ability;
                _tooltipCooldown = cooldown;
            }
            PositionAbilityTooltip(pointerPosition);
            if (!abilityTooltip.gameObject.activeSelf) abilityTooltip.gameObject.SetActive(true);
        }

        private void PositionAbilityTooltip(Vector2 pointerPosition)
        {
            RectTransform canvasRect = (RectTransform)canvas.transform;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 screenPoint = pointerPosition + new Vector2(18f, 18f);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect,
                    screenPoint,
                    canvasCamera,
                    out Vector2 localPoint))
                return;

            float width = abilityTooltip.sizeDelta.x;
            float height = abilityTooltip.sizeDelta.y;
            localPoint.x = Mathf.Clamp(localPoint.x, canvasRect.rect.xMin + 4f, canvasRect.rect.xMax - width - 4f);
            localPoint.y = Mathf.Clamp(localPoint.y, canvasRect.rect.yMin + 4f, canvasRect.rect.yMax - height - 4f);
            abilityTooltip.anchoredPosition = localPoint;
        }

        private void HideAbilityTooltip()
        {
            if (abilityTooltip != null && abilityTooltip.gameObject.activeSelf)
                abilityTooltip.gameObject.SetActive(false);
        }

        private static string FormatTurns(int turns)
        {
            return $"{turns} {(turns == 1 ? "turno" : "turnos")}";
        }

        private void OnMove()
        {
            controller?.ChooseMove();
        }

        private void OnAttack()
        {
            controller?.ChooseBasicAttack();
        }

        private void OnAbility()
        {
            controller?.ChooseAbility();
        }
    }

    internal static class CombatUIFactory
    {
        private static Font _font;

        public static Canvas FindOrCreateCanvas()
        {
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    EnsureRaycaster(canvases[i]);
                    return canvases[i];
                }
            }

            var canvasObject = new GameObject("CombatUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        public static Button CreateButton(string objectName, Transform parent, string label)
        {
            var buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonObject.GetComponent<Image>();

            Text text = CreateText("Label", buttonObject.transform, label);
            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            text.alignment = TextAnchor.MiddleCenter;
            return button;
        }

        public static Text CreateText(string objectName, Transform parent, string value)
        {
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(parent, false);
            Text text = textObject.GetComponent<Text>();
            text.font = _font;
            text.text = value;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static void EnsureRaycaster(Canvas canvas)
        {
            if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
        }
    }
}
