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
        [SerializeField] private RectTransform inspectionTooltip;
        [SerializeField] private Text inspectionTooltipText;
        [SerializeField] private RectTransform detailRoot;
        [SerializeField] private Text detailNameText;
        [SerializeField] private Text detailRoleText;
        [SerializeField] private Text detailVitalsText;
        [SerializeField] private Text detailShieldText;
        [SerializeField] private Text detailAttackText;
        [SerializeField] private Text detailAbilityNameText;
        [SerializeField] private Text detailAbilityDescriptionText;
        [SerializeField] private Text detailCooldownText;
        [SerializeField] private Button attackButton;
        [SerializeField] private Button abilityButton;
        [SerializeField] private Button moveButton;
        [SerializeField] private Button returnButton;
        [SerializeField, Min(1f)] private float maxPickDistance = 2000f;
        [SerializeField, Range(0.1f, 1f)] private float unavailableActionAlpha = 0.42f;

        private static readonly Color UnavailableActionColor = new Color(0.34f, 0.36f, 0.4f, 1f);

        private CombatController _boundController;
        private Card3D _hoveredCard;
        private Card3D _boundHoveredCard;
        private Card3D _selectedCard;
        private Vector2 _lastPointerPosition;
        private bool _pointerInitialized;
        private bool _poseDirty;
        private bool _viewStateDirty;
        private bool _inspectionEnabled;
        private bool _viewReady;
        private int _displayedHealth = -1;
        private int _displayedMaximumHealth = -1;
        private int _displayedShield = -1;
        private int _displayedCooldown = -1;
        private bool _displayedActive;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (interactionCamera == null) interactionCamera = Camera.main;
            ResolveSceneView();
            _viewReady = HasCompleteView();
            if (!_viewReady)
            {
                Debug.LogError("La UI de acciones no está creada en la escena. Ejecuta Tools/Descenso al Infierno/Crear UI de carta y acciones.", this);
                enabled = false;
                return;
            }

            BindButtons();
            BindController();
            HideInspection();
            CloseDetail();
            SetInspectionEnabled(controller != null && controller.CanInspectHeroCards);
        }

        private void OnValidate()
        {
            maxPickDistance = Mathf.Max(1f, maxPickDistance);
            unavailableActionAlpha = Mathf.Clamp(unavailableActionAlpha, 0.1f, 1f);
        }

        private void OnDisable()
        {
            HideInspection();
            CloseDetail();
            SetHoveredCard(null);
        }

        private void OnDestroy()
        {
            UnbindController();
            UnbindHoveredCard();
            UnbindButtons();
        }

        private void Update()
        {
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.ActionMenu);
            if (!_viewReady || !_inspectionEnabled || controller == null || !controller.CanInspectHeroCards)
            {
                SetInspectionEnabled(false);
                return;
            }

            bool viewStateChanged = _viewStateDirty;
            _viewStateDirty = false;
            if (detailRoot.gameObject.activeSelf)
            {
                if (!IsCardActionable(_selectedCard))
                {
                    CloseDetail();
                }
                else
                {
                    if (viewStateChanged) RefreshDetail();
                    if (Input.GetKeyDown(KeyCode.Escape)) CloseDetail();
                    return;
                }
            }

            Vector2 pointerPosition = Input.mousePosition;
            bool pointerMoved = !_pointerInitialized
                                || (pointerPosition - _lastPointerPosition).sqrMagnitude > 0.01f;
            if (pointerMoved)
            {
                _pointerInitialized = true;
                _lastPointerPosition = pointerPosition;
            }

            bool hoverChanged = false;
            if (pointerMoved || _poseDirty || viewStateChanged)
                hoverChanged = SetHoveredCard(PickHoveredHeroCard(pointerPosition));

            if (_hoveredCard == null)
            {
                HideInspection();
            }
            else
            {
                if (hoverChanged || viewStateChanged) RefreshInspectionContent();
                if (pointerMoved || hoverChanged) PositionInspection(pointerPosition);
                if (!inspectionTooltip.gameObject.activeSelf) inspectionTooltip.gameObject.SetActive(true);
                if (Input.GetMouseButtonDown(0) && IsCardActionable(_hoveredCard)) OpenDetail(_hoveredCard);
            }

            _poseDirty = false;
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
            _inspectionEnabled = active && _viewReady;
            if (!_inspectionEnabled)
            {
                HideInspection();
                CloseDetail();
                SetHoveredCard(null);
            }
            if (_viewReady && enabled != _inspectionEnabled) enabled = _inspectionEnabled;
        }

        private void ResolveSceneView()
        {
            if (canvas == null)
            {
                GameObject canvasObject = GameObject.Find("CombatUI");
                if (canvasObject != null) canvas = canvasObject.GetComponent<Canvas>();
            }

            if (canvas == null) return;
            if (inspectionTooltip == null)
                inspectionTooltip = canvas.transform.Find("CardInspectionTooltip") as RectTransform;
            if (inspectionTooltipText == null && inspectionTooltip != null)
                inspectionTooltipText = inspectionTooltip.Find("Content")?.GetComponent<Text>();
            if (detailRoot == null)
                detailRoot = canvas.transform.Find("CombatCardDetailUI") as RectTransform;
            if (detailRoot == null) return;

            detailNameText = ResolveText(detailNameText, "Content/CardColumn/Name");
            detailRoleText = ResolveText(detailRoleText, "Content/CardColumn/Role");
            detailVitalsText = ResolveText(detailVitalsText, "Content/CardColumn/Vitals");
            detailShieldText = ResolveText(detailShieldText, "Content/CardColumn/Shield");
            detailAttackText = ResolveText(detailAttackText, "Content/CardColumn/Attack");
            detailAbilityNameText = ResolveText(detailAbilityNameText, "Content/CardColumn/AbilityName");
            detailAbilityDescriptionText = ResolveText(detailAbilityDescriptionText, "Content/CardColumn/AbilityDescription");
            detailCooldownText = ResolveText(detailCooldownText, "Content/CardColumn/Cooldown");
            attackButton = ResolveButton(attackButton, "Content/ActionsColumn/Attack");
            abilityButton = ResolveButton(abilityButton, "Content/ActionsColumn/Ability");
            moveButton = ResolveButton(moveButton, "Content/ActionsColumn/Move");
            returnButton = ResolveButton(returnButton, "Content/ActionsColumn/Return");
        }

        private Text ResolveText(Text current, string path)
        {
            if (current != null) return current;
            return detailRoot.Find(path)?.GetComponent<Text>();
        }

        private Button ResolveButton(Button current, string path)
        {
            if (current != null) return current;
            return detailRoot.Find(path)?.GetComponent<Button>();
        }

        private bool HasCompleteView()
        {
            return canvas != null
                   && inspectionTooltip != null
                   && inspectionTooltipText != null
                   && detailRoot != null
                   && detailNameText != null
                   && detailRoleText != null
                   && detailVitalsText != null
                   && detailShieldText != null
                   && detailAttackText != null
                   && detailAbilityNameText != null
                   && detailAbilityDescriptionText != null
                   && detailCooldownText != null
                   && attackButton != null
                   && abilityButton != null
                   && moveButton != null
                   && returnButton != null;
        }

        private void BindButtons()
        {
            attackButton.onClick.RemoveListener(OnAttack);
            abilityButton.onClick.RemoveListener(OnAbility);
            moveButton.onClick.RemoveListener(OnMove);
            returnButton.onClick.RemoveListener(CloseDetail);
            attackButton.onClick.AddListener(OnAttack);
            abilityButton.onClick.AddListener(OnAbility);
            moveButton.onClick.AddListener(OnMove);
            returnButton.onClick.AddListener(CloseDetail);
        }

        private void UnbindButtons()
        {
            if (attackButton != null) attackButton.onClick.RemoveListener(OnAttack);
            if (abilityButton != null) abilityButton.onClick.RemoveListener(OnAbility);
            if (moveButton != null) moveButton.onClick.RemoveListener(OnMove);
            if (returnButton != null) returnButton.onClick.RemoveListener(CloseDetail);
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

        private void OnViewStateChanged()
        {
            _viewStateDirty = true;
            SetInspectionEnabled(controller != null && controller.CanInspectHeroCards);
        }

        private bool SetHoveredCard(Card3D card)
        {
            if (_hoveredCard == card) return false;
            UnbindHoveredCard();
            _hoveredCard = card;
            if (_hoveredCard != null)
            {
                _boundHoveredCard = _hoveredCard;
                _boundHoveredCard.PoseChanged += OnHoveredCardPoseChanged;
            }
            InvalidateInspection();
            return true;
        }

        private void UnbindHoveredCard()
        {
            if (_boundHoveredCard != null) _boundHoveredCard.PoseChanged -= OnHoveredCardPoseChanged;
            _boundHoveredCard = null;
        }

        private void OnHoveredCardPoseChanged()
        {
            _poseDirty = true;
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

        private bool IsCardActionable(Card3D card)
        {
            if (card == null || controller == null || controller.Session == null) return false;
            CombatPhase phase = controller.Session.Phase;
            return controller.CurrentHeroCard == card
                   && (phase == CombatPhase.PlayerAction || phase == CombatPhase.PostAction);
        }

        private void RefreshInspectionContent()
        {
            if (!TryGetCardData(
                    _hoveredCard,
                    out HeroDefinition definition,
                    out AbilityDefinition ability,
                    out int health,
                    out int maximumHealth,
                    out int shield,
                    out int cooldown))
            {
                HideInspection();
                return;
            }

            bool active = IsCardActionable(_hoveredCard);
            if (_displayedHealth == health
                && _displayedMaximumHealth == maximumHealth
                && _displayedShield == shield
                && _displayedCooldown == cooldown
                && _displayedActive == active)
                return;

            string shieldLine = shield > 0
                ? $"\n<color=#338CFF><b>Escudo:</b> {shield}</color>"
                : string.Empty;
            string cooldownState = cooldown > 0 ? $"{FormatTurns(cooldown)} restantes" : "lista";
            string interaction = active ? "<color=#E8A84A>Haz clic para elegir una acción.</color>" : "Espera su turno para actuar.";
            inspectionTooltip.sizeDelta = new Vector2(440f, shield > 0 ? 232f : 210f);
            inspectionTooltipText.text =
                $"<b>{definition.DisplayName}</b>\n<color=#33D16B><b>Vida:</b> {health} / {maximumHealth} PV</color>{shieldLine}\n\n<b>{ability.DisplayName}</b>\n{ability.Description}\n<b>Cooldown:</b> {cooldownState} · base {FormatTurns(ability.Cooldown)}\n{interaction}";
            _displayedHealth = health;
            _displayedMaximumHealth = maximumHealth;
            _displayedShield = shield;
            _displayedCooldown = cooldown;
            _displayedActive = active;
        }

        private void PositionInspection(Vector2 pointerPosition)
        {
            RectTransform canvasRect = (RectTransform)canvas.transform;
            Vector2 screenPoint = pointerPosition + new Vector2(18f, 18f);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out Vector2 localPoint))
                return;

            float width = inspectionTooltip.sizeDelta.x;
            float height = inspectionTooltip.sizeDelta.y;
            localPoint.x = Mathf.Clamp(localPoint.x, canvasRect.rect.xMin + 4f, canvasRect.rect.xMax - width - 4f);
            localPoint.y = Mathf.Clamp(localPoint.y, canvasRect.rect.yMin + 4f, canvasRect.rect.yMax - height - 4f);
            inspectionTooltip.anchoredPosition = localPoint;
        }

        private void OpenDetail(Card3D card)
        {
            if (!IsCardActionable(card)) return;
            _selectedCard = card;
            HideInspection();
            RefreshDetail();
            detailRoot.gameObject.SetActive(true);
            PerformanceFrameBudget.RequestFullRate(0.5f);
        }

        private void RefreshDetail()
        {
            if (!TryGetCardData(
                    _selectedCard,
                    out HeroDefinition definition,
                    out AbilityDefinition ability,
                    out int health,
                    out int maximumHealth,
                    out int shield,
                    out int cooldown))
            {
                CloseDetail();
                return;
            }

            detailNameText.text = definition.DisplayName;
            detailRoleText.text = definition.Role;
            detailVitalsText.text = $"VIDA\n{health} / {maximumHealth} PV";
            detailShieldText.text = shield > 0 ? $"ESCUDO\n{shield}" : string.Empty;
            detailShieldText.gameObject.SetActive(shield > 0);
            detailAttackText.text = $"ATAQUE BÁSICO\n{definition.BasicAttackDice.Notation}";
            detailAbilityNameText.text = ability.DisplayName;
            detailAbilityDescriptionText.text = ability.Description;
            detailCooldownText.text = cooldown > 0
                ? $"COOLDOWN · {FormatTurns(cooldown)} RESTANTES · BASE {FormatTurns(ability.Cooldown)}"
                : $"COOLDOWN · LISTA · BASE {FormatTurns(ability.Cooldown)}";

            SetActionButtonState(
                attackButton,
                controller.CanAttack(_selectedCard, out _),
                CombatColorPalette.Damage);
            SetActionButtonState(
                abilityButton,
                controller.CanUseAbility(_selectedCard, out _),
                ResolveAbilityColor(ability));
            moveButton.interactable = controller.CanMove(_selectedCard, out _);
        }

        private void SetActionButtonState(Button button, bool available, Color availableColor)
        {
            if (button == null) return;

            Graphic background = button.targetGraphic;
            if (background != null) background.color = available ? availableColor : UnavailableActionColor;

            CanvasGroup group = button.GetComponent<CanvasGroup>();
            if (group == null) group = button.gameObject.AddComponent<CanvasGroup>();
            group.alpha = available ? 1f : unavailableActionAlpha;

            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.interactable = available;
        }

        private bool TryGetCardData(
            Card3D card,
            out HeroDefinition definition,
            out AbilityDefinition ability,
            out int health,
            out int maximumHealth,
            out int shield,
            out int cooldown)
        {
            definition = controller?.GetHeroDefinition(card);
            ability = definition?.Ability;
            health = definition?.MaxHealth ?? 0;
            maximumHealth = definition?.MaxHealth ?? 0;
            shield = 0;
            cooldown = 0;
            if (controller != null && controller.TryGetHero(card, out HeroCombatantState hero))
            {
                health = hero.Health;
                maximumHealth = hero.MaxHealth;
                shield = hero.Shield;
                cooldown = hero.AbilityCooldownRemaining;
            }
            return definition != null && ability != null;
        }

        private void CloseDetail()
        {
            _selectedCard = null;
            if (detailRoot != null && detailRoot.gameObject.activeSelf) detailRoot.gameObject.SetActive(false);
        }

        private void HideInspection()
        {
            if (inspectionTooltip != null && inspectionTooltip.gameObject.activeSelf)
                inspectionTooltip.gameObject.SetActive(false);
        }

        private void InvalidateInspection()
        {
            _displayedHealth = -1;
            _displayedMaximumHealth = -1;
            _displayedShield = -1;
            _displayedCooldown = -1;
            _displayedActive = false;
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

        private static string FormatTurns(int turns)
        {
            return $"{turns} {(turns == 1 ? "turno" : "turnos")}";
        }

        private void OnAttack()
        {
            Card3D card = _selectedCard;
            CloseDetail();
            controller?.ChooseBasicAttack(card);
        }

        private void OnAbility()
        {
            Card3D card = _selectedCard;
            CloseDetail();
            controller?.ChooseAbility(card);
        }

        private void OnMove()
        {
            Card3D card = _selectedCard;
            CloseDetail();
            controller?.ChooseMove(card);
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
