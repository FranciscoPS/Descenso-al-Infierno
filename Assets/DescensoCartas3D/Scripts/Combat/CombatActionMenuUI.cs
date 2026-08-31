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

        private Card3D _inspectedCard;
        private Card3D _boundCard;
        private CombatController _boundController;
        private Renderer _inspectedCardRenderer;
        private Button _moveButton;
        private Button _attackButton;
        private Button _abilityButton;
        private RectTransform _abilityButtonRect;
        private float _visibleUntil;
        private bool _ownsPanel;
        private bool _ownsAbilityTooltip;
        private AbilityDefinition _tooltipAbility;
        private int _tooltipCooldown = -1;
        private int _tooltipHealth = -1;
        private int _tooltipMaximumHealth = -1;
        private int _tooltipShield = -1;
        private Card3D _tooltipCard;
        private string _tooltipAvailability;
        private bool _tooltipShowsCardInformation;
        private Vector2 _lastPointerPosition;
        private bool _pointerInitialized;
        private bool _pointerOverCard;
        private bool _poseDirty;
        private bool _viewStateDirty;
        private bool _inspectionEnabled;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (interactionCamera == null) interactionCamera = Camera.main;
            EnsureView();
            BindController();
            Hide();
            SetInspectionEnabled(controller != null && controller.CanInspectHeroCards);
        }

        private void OnValidate()
        {
            hoverGrace = Mathf.Max(0f, hoverGrace);
            maxPickDistance = Mathf.Max(1f, maxPickDistance);
        }

        private void OnDisable()
        {
            Hide();
            SetInspectedCard(null);
        }

        private void Update()
        {
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.ActionMenu);
            if (!_inspectionEnabled || controller == null || !controller.CanInspectHeroCards)
            {
                SetInspectionEnabled(false);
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

            bool isPreparation = controller.Session == null;
            bool overPanel = !isPreparation && IsPointerOverPanel(pointerPosition);
            if (!overPanel && (pointerMoved || _poseDirty || viewStateChanged))
            {
                Card3D hoveredCard = PickHoveredHeroCard(pointerPosition);
                _pointerOverCard = hoveredCard != null;
                if (hoveredCard != null) SetInspectedCard(hoveredCard);
            }
            bool activeCard = IsInspectedCardActive();
            if (overPanel && !activeCard)
            {
                overPanel = false;
                HidePanel();
            }
            bool overCard = !overPanel && _pointerOverCard && _inspectedCard != null;
            bool wasVisible = panel != null && panel.gameObject.activeSelf;

            if (overCard || overPanel)
            {
                _visibleUntil = Time.unscaledTime + hoverGrace;
                if (isPreparation || !activeCard)
                {
                    HidePanel();
                }
                else if (!wasVisible || _poseDirty)
                {
                    if (PositionPanel()) Show();
                    else Hide();
                }
            }
            else if (Time.unscaledTime >= _visibleUntil)
            {
                Hide();
                SetInspectedCard(null);
            }

            bool isVisible = panel != null && panel.gameObject.activeSelf;
            if (overCard && (isPreparation || !activeCard))
            {
                bool tooltipNeedsRefresh = pointerMoved
                                           || viewStateChanged
                                           || _poseDirty
                                           || abilityTooltip == null
                                           || !abilityTooltip.gameObject.activeSelf;
                if (tooltipNeedsRefresh) RefreshCardInformationTooltip(pointerPosition);
            }
            else if (activeCard && (pointerMoved || viewStateChanged || _poseDirty || wasVisible != isVisible))
            {
                RefreshAbilityTooltip(pointerPosition);
            }
            else
            {
                HideAbilityTooltip();
            }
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
            SetInspectionEnabled(controller != null && controller.CanInspectHeroCards);
        }

        public void SetInspectionEnabled(bool active)
        {
            _inspectionEnabled = active;
            if (!active)
            {
                Hide();
                SetInspectedCard(null);
            }
            if (enabled != active) enabled = active;
        }

        private void SetInspectedCard(Card3D card)
        {
            if (_inspectedCard == card) return;
            UnbindCard();
            _inspectedCard = card;
            _inspectedCardRenderer = _inspectedCard != null ? _inspectedCard.GetComponentInChildren<Renderer>() : null;
            if (_inspectedCard != null)
            {
                _boundCard = _inspectedCard;
                _boundCard.PoseChanged += OnActiveCardPoseChanged;
            }
            _visibleUntil = 0f;
            _tooltipAbility = null;
            _tooltipCooldown = -1;
            _tooltipHealth = -1;
            _tooltipMaximumHealth = -1;
            _tooltipShield = -1;
            _tooltipCard = null;
            _tooltipAvailability = null;
            _tooltipShowsCardInformation = false;
            _pointerInitialized = false;
            _poseDirty = true;
            _viewStateDirty = true;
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
            SetInspectionEnabled(controller != null && controller.CanInspectHeroCards);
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

            _moveButton = EnsureButton("Move", "MOVER", new Vector2(-128f, 0f), CombatColorPalette.Shield);
            _attackButton = EnsureButton("Attack", "ATACAR", Vector2.zero, CombatColorPalette.Damage);
            _abilityButton = EnsureButton("Ability", "HABILIDAD", new Vector2(128f, 0f), CombatColorPalette.Utility);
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

        private Card3D PickHoveredHeroCard(Vector2 pointerPosition)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return null;
            if (interactionCamera == null) interactionCamera = Camera.main;
            if (interactionCamera == null) return null;

            BoardPointerHitService.Query(
                interactionCamera,
                pointerPosition,
                maxPickDistance,
                Physics.DefaultRaycastLayers,
                out Card3D card,
                out _);
            return controller != null && controller.CanInspectCard(card) ? card : null;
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

        private bool IsInspectedCardActive()
        {
            if (controller == null || controller.Session == null || _inspectedCard == null) return false;
            CombatPhase phase = controller.Session.Phase;
            return controller.CurrentHeroCard == _inspectedCard
                   && (phase == CombatPhase.PlayerAction || phase == CombatPhase.PostAction);
        }

        private bool PositionPanel()
        {
            if (_inspectedCard == null || canvas == null || panel == null) return false;
            if (interactionCamera == null) interactionCamera = Camera.main;
            if (interactionCamera == null) return false;

            Renderer cardRenderer = _inspectedCardRenderer;
            Vector3 worldPoint = cardRenderer != null
                ? new Vector3(cardRenderer.bounds.center.x, cardRenderer.bounds.max.y, cardRenderer.bounds.center.z)
                : _inspectedCard.transform.position;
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
            HidePanel();
        }

        private void HidePanel()
        {
            if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
        }

        private void RefreshButtons()
        {
            bool canMove = controller != null && controller.CanMove(_inspectedCard, out _);
            bool canAttack = controller != null && controller.CanAttack(_inspectedCard, out _);
            bool canUseAbility = controller != null && controller.CanUseAbility(_inspectedCard, out _);
            if (_moveButton != null) _moveButton.interactable = canMove;
            if (_attackButton != null) _attackButton.interactable = canAttack;
            if (_abilityButton != null) _abilityButton.interactable = canUseAbility;
            ApplyButtonColor(_abilityButton, ResolveAbilityColor(controller?.GetAbility(_inspectedCard)));
        }

        private static void ApplyButtonColor(Button button, Color color)
        {
            if (button == null) return;
            Image image = button.GetComponent<Image>();
            if (image != null) image.color = color;
        }

        private static Color ResolveAbilityColor(AbilityDefinition ability)
        {
            if (ability == null || ability.Effects.Count == 0) return CombatColorPalette.Utility;
            for (int i = 0; i < ability.Effects.Count; i++)
            {
                CombatEffectDefinition effect = ability.Effects[i];
                if (effect != null) return CombatColorPalette.ForEffect(effect.Kind);
            }

            return CombatColorPalette.Utility;
        }

        private void RefreshAbilityTooltip(Vector2 pointerPosition)
        {
            AbilityDefinition ability = controller?.GetAbility(_inspectedCard);
            if (ability == null
                || panel == null
                || !panel.gameObject.activeSelf
                || !IsPointerOverAbilityButton(pointerPosition))
            {
                HideAbilityTooltip();
                return;
            }

            int cooldown = controller.GetAbilityCooldown(_inspectedCard);
            string availability;
            if (controller.Session == null)
            {
                availability = "Disponible al iniciar el combate.";
            }
            else if (controller.CanUseAbility(_inspectedCard, out string reason))
            {
                availability = "Disponible ahora.";
            }
            else
            {
                availability = reason;
            }

            if (_tooltipAbility != ability
                || _tooltipCooldown != cooldown
                || _tooltipCard != _inspectedCard
                || _tooltipAvailability != availability
                || _tooltipShowsCardInformation)
            {
                abilityTooltip.sizeDelta = new Vector2(390f, 130f);
                abilityTooltipText.text =
                    $"<b>{ability.DisplayName}</b>\n{ability.Description}\nEnfriamiento: {FormatTurns(ability.Cooldown)}. {availability}";
                _tooltipAbility = ability;
                _tooltipCooldown = cooldown;
                _tooltipCard = _inspectedCard;
                _tooltipAvailability = availability;
                _tooltipShowsCardInformation = false;
            }
            PositionAbilityTooltip(pointerPosition);
            if (!abilityTooltip.gameObject.activeSelf) abilityTooltip.gameObject.SetActive(true);
        }

        private void RefreshCardInformationTooltip(Vector2 pointerPosition)
        {
            HeroDefinition definition = controller?.GetHeroDefinition(_inspectedCard);
            AbilityDefinition ability = controller?.GetAbility(_inspectedCard);
            if (definition == null || ability == null)
            {
                HideAbilityTooltip();
                return;
            }

            int health = definition.MaxHealth;
            int maximumHealth = definition.MaxHealth;
            int shield = 0;
            int cooldown = 0;
            if (controller.TryGetHero(_inspectedCard, out HeroCombatantState hero))
            {
                health = hero.Health;
                maximumHealth = hero.MaxHealth;
                shield = hero.Shield;
                cooldown = hero.AbilityCooldownRemaining;
            }

            if (_tooltipAbility != ability
                || _tooltipCooldown != cooldown
                || _tooltipHealth != health
                || _tooltipMaximumHealth != maximumHealth
                || _tooltipShield != shield
                || _tooltipCard != _inspectedCard
                || !_tooltipShowsCardInformation)
            {
                string shieldLine = shield > 0
                    ? $"\n<color=#338CFF><b>Escudo:</b> {shield}</color>"
                    : string.Empty;
                string cooldownState = cooldown > 0
                    ? $"{FormatTurns(cooldown)} restantes"
                    : "lista";
                abilityTooltip.sizeDelta = new Vector2(440f, shield > 0 ? 210f : 188f);
                abilityTooltipText.text =
                    $"<b>{definition.DisplayName}</b>\n<color=#33D16B><b>Vida:</b> {health} / {maximumHealth} PV</color>{shieldLine}\n\n<b>{ability.DisplayName}</b>\n{ability.Description}\n<b>Cooldown:</b> {cooldownState} · base {FormatTurns(ability.Cooldown)}";
                _tooltipAbility = ability;
                _tooltipCooldown = cooldown;
                _tooltipHealth = health;
                _tooltipMaximumHealth = maximumHealth;
                _tooltipShield = shield;
                _tooltipCard = _inspectedCard;
                _tooltipAvailability = null;
                _tooltipShowsCardInformation = true;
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
            controller?.ChooseMove(_inspectedCard);
        }

        private void OnAttack()
        {
            controller?.ChooseBasicAttack(_inspectedCard);
        }

        private void OnAbility()
        {
            controller?.ChooseAbility(_inspectedCard);
        }
    }

    internal static class CombatUIFactory
    {
        private const string CanvasName = "CombatUI";

        private static Font _font;
        private static Canvas _canvas;

        public static Canvas FindOrCreateCanvas()
        {
            if (_canvas != null) return _canvas;

            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas candidate = canvases[i];
                if (candidate.name != CanvasName || candidate.transform.parent != null) continue;
                candidate.gameObject.SetActive(true);
                candidate.enabled = true;
                ConfigureCanvas(candidate);
                _canvas = candidate;
                return _canvas;
            }

            var canvasObject = new GameObject(CanvasName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasObject.GetComponent<Canvas>();
            ConfigureCanvas(_canvas);
            return _canvas;
        }

        private static void ConfigureCanvas(Canvas canvas)
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 20;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            EnsureRaycaster(canvas);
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
