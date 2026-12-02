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
        [Header("Tooltip de inspección")]
        [Tooltip("Desplazamiento del tooltip respecto al puntero.")]
        [SerializeField] private Vector2 tooltipPointerOffset = new Vector2(18f, 18f);
        [Tooltip("Colores del texto del tooltip (se escriben como texto enriquecido).")]
        [SerializeField] private Color tooltipNameColor = new Color(0.949f, 0.824f, 0.478f, 1f);
        [SerializeField] private Color tooltipHealthColor = new Color(0.361f, 0.910f, 0.722f, 1f);
        [SerializeField] private Color tooltipShieldColor = new Color(0.561f, 0.816f, 1f, 1f);
        [SerializeField] private Color tooltipHintColor = new Color(0.722f, 0.627f, 0.533f, 1f);
        [Tooltip("Color de las palabras clave (adyacentes, detrás, frente) en el tooltip que sigue al cursor.")]
        [SerializeField] private Color tooltipKeywordColor = new Color(1f, 0.32f, 0.27f, 1f);
        [Header("Vuelo de la carta al detalle")]
        [Tooltip("Al hacer clic, la carta vuela de la mesa a la carta grande del detalle girando sobre su eje; con Regresar o Esc vuelve a su sitio.")]
        [SerializeField] private bool cardFlight = true;
        [Tooltip("Rectángulo del detalle que la carta ocupa al llegar. Vacío: Content/CardColumn (la carta grande).")]
        [SerializeField] private RectTransform cardFlightLanding;
        [Tooltip("Segundos del vuelo de la mesa al detalle.")]
        [SerializeField, Range(0.15f, 1.5f)] private float cardFlightSeconds = 0.55f;
        [Tooltip("Segundos del vuelo de regreso a la mesa (0 = el detalle se cierra sin animación).")]
        [SerializeField, Range(0f, 1.5f)] private float cardReturnSeconds = 0.4f;
        [Tooltip("Vueltas completas que da la carta sobre su eje en el camino.")]
        [SerializeField, Range(0, 3)] private int cardFlightTurns = 1;
        [Tooltip("Cuánto se arquea el camino hacia arriba en pantalla, como fracción de su alto (0 = en línea recta).")]
        [SerializeField, Range(0f, 0.3f)] private float cardFlightArc = 0.05f;
        [Tooltip("Segundos que tarda el detalle en aparecer sobre la carta que llegó (y en irse cuando vuelve).")]
        [SerializeField, Range(0.05f, 0.5f)] private float detailFadeSeconds = 0.15f;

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
        private float _tooltipPadding;
        private CombatCardDetailView _detailView;
        private CombatKeywordText _abilityKeywords;
        private CanvasGroup _detailGroup;
        private CombatItemHandUI _hand;
        private CombatCardFlight _flight;
        private bool _flightOpens;
        private float _fadeFrom;
        private float _fadeTo;
        private float _fadeStartedAt = -1f;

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

            // The tooltip grows with its text: remember the margin the scene gave it around the text.
            _tooltipPadding = Mathf.Max(0f, inspectionTooltip.rect.height - inspectionTooltipText.rectTransform.rect.height);
            PolishDetail();
            BindButtons();
            BindController();
            HideInspection();
            CloseDetail();
            SetInspectionEnabled(controller != null && controller.CanInspectHeroCards);
        }

        private void OnValidate()
        {
            maxPickDistance = Mathf.Max(1f, maxPickDistance);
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

        /// <summary>Si el detalle de una carta está abierto o la carta está volando hacia él o de vuelta (Escape lo cierra; no pausa).</summary>
        public bool IsDetailOpen => _flight != null || (detailRoot != null && detailRoot.gameObject.activeSelf);

        private void Update()
        {
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.ActionMenu);
            if (!_viewReady || !_inspectionEnabled || controller == null || !controller.CanInspectHeroCards)
            {
                SetInspectionEnabled(false);
                return;
            }

            // A change that arrives while a card flies is kept for the open panel to refresh when it lands.
            if (_flight != null)
            {
                UpdateFlight();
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
                    if (Input.GetKeyDown(KeyCode.Escape)) BeginClose();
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
                // On a mark of the plate only the mark's tooltip speaks; the card stays hovered, so a click still opens it.
                bool showPanel = !controller.IsExplainingMark;
                if (inspectionTooltip.gameObject.activeSelf != showPanel) inspectionTooltip.gameObject.SetActive(showPanel);
                if (Input.GetMouseButtonDown(0) && IsCardActionable(_hoveredCard)) BeginOpen(_hoveredCard);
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

        /// <summary>
        /// The panel shows its buttons with one look (grey when the action is not available, hover and click
        /// motion), opens with a short pop and lets the ability's keywords be hovered. Prefabs made with the UI
        /// tools already carry these components; older scene panels get them here.
        /// </summary>
        private void PolishDetail()
        {
            EnsureComponent<CombatButtonFx>(attackButton);
            EnsureComponent<CombatButtonFx>(abilityButton);
            EnsureComponent<CombatButtonFx>(moveButton);
            EnsureComponent<CombatButtonFx>(returnButton);
            // The root is the full-screen veil: the window inside it is what grows in.
            if (detailRoot.GetComponentInChildren<CombatPanelPop>(true) == null)
            {
                Transform window = detailRoot.Find("Content");
                (window != null ? window : detailRoot).gameObject.AddComponent<CombatPanelPop>();
            }
            _abilityKeywords = EnsureComponent<CombatKeywordText>(detailAbilityDescriptionText);
            // Fades the whole panel (veil included) over the card that flew to it.
            _detailGroup = EnsureComponent<CanvasGroup>(detailRoot);
        }

        private static T EnsureComponent<T>(Component owner) where T : Component
        {
            if (owner == null) return null;
            T component = owner.GetComponent<T>();
            return component != null ? component : owner.gameObject.AddComponent<T>();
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
            returnButton.onClick.RemoveListener(BeginClose);
            attackButton.onClick.AddListener(OnAttack);
            abilityButton.onClick.AddListener(OnAbility);
            moveButton.onClick.AddListener(OnMove);
            returnButton.onClick.AddListener(BeginClose);
            // [X] y clic afuera hacen lo mismo que Regresar (Escape ya lo atiende Update).
            ModalDismiss dismiss = detailRoot.GetComponent<ModalDismiss>();
            if (dismiss != null)
            {
                dismiss.Dismissed -= OnDismissDetail;
                dismiss.Dismissed += OnDismissDetail;
            }
        }

        private void OnDismissDetail() => BeginClose();

        /// <summary>La [X] y el clic afuera no se pueden usar mientras la carta vuela (gris).</summary>
        private void SyncDismissInteractable()
        {
            ModalDismiss dismiss = detailRoot != null ? detailRoot.GetComponent<ModalDismiss>() : null;
            if (dismiss != null) dismiss.Interactable = _flight == null;
        }

        private void UnbindButtons()
        {
            if (attackButton != null) attackButton.onClick.RemoveListener(OnAttack);
            if (abilityButton != null) abilityButton.onClick.RemoveListener(OnAbility);
            if (moveButton != null) moveButton.onClick.RemoveListener(OnMove);
            if (returnButton != null) returnButton.onClick.RemoveListener(BeginClose);
            ModalDismiss dismiss = detailRoot != null ? detailRoot.GetComponent<ModalDismiss>() : null;
            if (dismiss != null) dismiss.Dismissed -= OnDismissDetail;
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

            string nameHex = ColorUtility.ToHtmlStringRGB(tooltipNameColor);
            string shieldPart = shield > 0
                ? $"  <color=#{ColorUtility.ToHtmlStringRGB(tooltipShieldColor)}>Escudo {shield}</color>"
                : string.Empty;
            string interaction = active
                ? $"<color=#{nameHex}>Clic para actuar.</color>"
                : $"<color=#{ColorUtility.ToHtmlStringRGB(tooltipHintColor)}>Espera su turno.</color>";
            // Keywords are only coloured here: the tooltip follows the pointer, so they cannot be hovered.
            string description = CombatKeywords.Highlight(ability.Description, tooltipKeywordColor);
            inspectionTooltipText.text =
                $"<color=#{nameHex}><b>{definition.DisplayName}</b></color>\n<color=#{ColorUtility.ToHtmlStringRGB(tooltipHealthColor)}>PV {health}/{maximumHealth}</color>{shieldPart}\n\n<b>{ability.DisplayName}</b>: {description}\n{CooldownText(cooldown, ability.Cooldown)}\n{interaction}";
            // The width is the one drawn in the scene; the height follows the text.
            inspectionTooltip.sizeDelta = new Vector2(inspectionTooltip.sizeDelta.x, inspectionTooltipText.preferredHeight + _tooltipPadding);
            _displayedHealth = health;
            _displayedMaximumHealth = maximumHealth;
            _displayedShield = shield;
            _displayedCooldown = cooldown;
            _displayedActive = active;
        }

        private void PositionInspection(Vector2 pointerPosition)
        {
            RectTransform canvasRect = (RectTransform)canvas.transform;
            Vector2 screenPoint = pointerPosition + tooltipPointerOffset;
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
            if (_selectedCard == null) return;
            detailRoot.gameObject.SetActive(true);
            CoverHand(true);
            PerformanceFrameBudget.RequestFullRate(0.5f);
        }

        /// <summary>
        /// Opens the hero's actions. With the flight on, the card first travels from the table to the panel's big card,
        /// turning on its axis; the panel, already laid out but invisible, fades in over it when it lands.
        /// </summary>
        private void BeginOpen(Card3D card)
        {
            if (!IsCardActionable(card)) return;
            if (!cardFlight || _detailGroup == null)
            {
                OpenDetail(card);
                return;
            }

            _selectedCard = card;
            HideInspection();
            RefreshDetail();
            if (_selectedCard == null) return;
            SetDetailVisibility(0f, false);
            detailRoot.gameObject.SetActive(true);
            // The hand steps aside so nothing of the interface crosses the card on its way to the front.
            CoverHand(true);
            _flight = CombatCardFlight.Launch(card, FlightCamera(), FlightLanding(), true, cardFlightSeconds, cardFlightTurns, cardFlightArc);
            SyncDismissInteractable();
            _flightOpens = true;
            if (_flight == null) SetDetailVisibility(1f, true);
            PerformanceFrameBudget.RequestFullRate(cardFlightSeconds + detailFadeSeconds + 0.2f);
        }

        /// <summary>Back to the table: the panel fades out over a copy of the card, which flies home turning on its axis.</summary>
        private void BeginClose()
        {
            Card3D card = _selectedCard;
            if (!cardFlight || cardReturnSeconds <= 0f || _detailGroup == null || card == null || !detailRoot.gameObject.activeSelf)
            {
                CloseDetail();
                return;
            }

            _flight = CombatCardFlight.Launch(card, FlightCamera(), FlightLanding(), false, cardReturnSeconds, cardFlightTurns, cardFlightArc);
            SyncDismissInteractable();
            if (_flight == null)
            {
                CloseDetail();
                return;
            }
            _flightOpens = false;
            StartDetailFade(1f, 0f);
            PerformanceFrameBudget.RequestFullRate(cardReturnSeconds + 0.2f);
        }

        /// <summary>While a card flies nothing else is picked; an opening is dropped if the hero can no longer act.</summary>
        private void UpdateFlight()
        {
            PerformanceFrameBudget.RequestFullRate(0.1f);
            if (_flightOpens)
            {
                if (!IsCardActionable(_selectedCard))
                {
                    CloseDetail();
                    return;
                }
                if (!_flight.Arrived) return;
                if (_fadeStartedAt < 0f) StartDetailFade(0f, 1f);
                if (!StepDetailFade()) return;
                EndFlight();
                SetDetailVisibility(1f, true);
                return;
            }

            if (_fadeStartedAt >= 0f && StepDetailFade()) HideDetailPanel();
            if (_flight != null && _flight.Arrived)
            {
                EndFlight();
                HideDetailPanel();
            }
        }

        private void StartDetailFade(float from, float to)
        {
            _fadeFrom = from;
            _fadeTo = to;
            _fadeStartedAt = Time.unscaledTime;
            SetDetailVisibility(from, false);
        }

        /// <summary>Advances the panel fade; true once it is done.</summary>
        private bool StepDetailFade()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - _fadeStartedAt) / Mathf.Max(0.01f, detailFadeSeconds));
            SetDetailVisibility(Mathf.Lerp(_fadeFrom, _fadeTo, t), false);
            if (t < 1f) return false;
            _fadeStartedAt = -1f;
            return true;
        }

        /// <summary>
        /// How much the panel shows and whether it takes clicks. Its buttons stay interactable throughout, so they never
        /// flash grey while it fades.
        /// </summary>
        private void SetDetailVisibility(float alpha, bool takesClicks)
        {
            if (_detailGroup == null) return;
            _detailGroup.alpha = alpha;
            _detailGroup.interactable = true;
            _detailGroup.blocksRaycasts = takesClicks;
        }

        private Camera FlightCamera()
        {
            if (interactionCamera == null) interactionCamera = Camera.main;
            return interactionCamera;
        }

        private RectTransform FlightLanding()
        {
            if (cardFlightLanding == null && detailRoot != null)
                cardFlightLanding = detailRoot.Find("Content/CardColumn") as RectTransform;
            return cardFlightLanding;
        }

        private void EndFlight()
        {
            if (_flight == null) return;
            _flight.Finish();
            _flight = null;
            SyncDismissInteractable();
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

            if (_detailView == null) _detailView = detailRoot.GetComponentInChildren<CombatCardDetailView>(true);
            if (_detailView != null) _detailView.Mostrar(_selectedCard != null ? _selectedCard.CardImage : null);
            // "Frente", "detrás" and "adyacentes" are drawn from where this card stands: the boss is always the front.
            CombatKeywordTooltipUI.UseCard(_selectedCard);
            detailNameText.text = definition.DisplayName;
            detailRoleText.text = definition.Role;
            // The red gem says life and the blue one shield: only the numbers go on them.
            detailVitalsText.text = $"{health}/{maximumHealth}";
            detailShieldText.text = shield > 0 ? shield.ToString() : string.Empty;
            detailShieldText.gameObject.SetActive(shield > 0);
            // One line, so the label's best fit can keep it large.
            detailAttackText.text = $"ATAQUE · {definition.BasicAttackDice.Notation}";
            detailAbilityNameText.text = ability.DisplayName;
            if (_abilityKeywords != null) _abilityKeywords.SetText(ability.Description);
            else detailAbilityDescriptionText.text = ability.Description;
            detailCooldownText.text = CooldownText(cooldown, ability.Cooldown).ToUpperInvariant();

            // Same look for the three actions: CombatButtonFx greys out whichever cannot be used now.
            attackButton.interactable = controller.CanAttack(_selectedCard, out _);
            abilityButton.interactable = controller.CanUseAbility(_selectedCard, out _);
            moveButton.interactable = controller.CanMove(_selectedCard, out _);
            // The ability button carries its own cooldown clock, so the turns left read on the button too.
            if (_detailView != null && _detailView.recargaHabilidad != null) _detailView.recargaHabilidad.Mostrar(cooldown);
            // A chained sinner cannot move: the Move button wears the same chains as the card on the table.
            if (_detailView != null && _detailView.cadenasMover != null)
            {
                bool chained = controller != null && controller.TryGetHero(_selectedCard, out HeroCombatantState chainedHero)
                               && chainedHero.IsAlive && chainedHero.IsChained;
                _detailView.cadenasMover.Mostrar(chained);
            }
        }

        private static string CooldownText(int remaining, int baseTurns)
            => remaining > 0 ? $"Recarga: {FormatTurns(remaining)}" : $"Recarga: lista ({FormatTurns(baseTurns)})";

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

        /// <summary>Closes the panel at once, ending any card flight (the card is back on the table).</summary>
        private void CloseDetail()
        {
            EndFlight();
            HideDetailPanel();
        }

        private void HideDetailPanel()
        {
            _fadeStartedAt = -1f;
            _selectedCard = null;
            CombatKeywordTooltipUI.UseCard(null);
            if (detailRoot != null && detailRoot.gameObject.activeSelf) detailRoot.gameObject.SetActive(false);
            SetDetailVisibility(1f, true);
            // A card still flying home keeps the hand aside until it lands.
            if (_flight == null) CoverHand(false);
        }

        /// <summary>The item hand steps aside while a hero card is open (it is created with the combat, so found late).</summary>
        private void CoverHand(bool covered)
        {
            if (_hand == null)
            {
                if (!covered) return;
                _hand = GetComponent<CombatItemHandUI>();
                if (_hand == null) _hand = FindAnyObjectByType<CombatItemHandUI>();
                if (_hand == null) return;
            }
            _hand.SetCovered(covered);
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
            // Expand: en 16:9 es igual que antes; en ultrawide (21:9, 32:9) la UI escala con el alto y nunca
            // pierde espacio vertical (con un término medio 0,5 el canvas se quedaba en ~640 de alto a 32:9).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.matchWidthOrHeight = 0.5f;
            EnsureRaycaster(canvas);
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        /// <summary>A crimson gothic plate with a gold serif label (see <see cref="CombatUITheme"/>).</summary>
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
            textRect.offsetMin = new Vector2(6f, 2f);
            textRect.offsetMax = new Vector2(-6f, -2f);
            text.alignment = TextAnchor.MiddleCenter;
            CombatUITheme.StyleButton(button, ButtonStyle.Primary);
            buttonObject.AddComponent<CombatButtonFx>();
            return button;
        }

        /// <summary>Ivory book serif by default; callers restyle titles and numbers through <see cref="CombatUITheme"/>.</summary>
        public static Text CreateText(string objectName, Transform parent, string value)
        {
            if (_font == null) _font = CombatUITheme.Body;
            var textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(parent, false);
            Text text = textObject.GetComponent<Text>();
            text.font = _font;
            text.text = value;
            text.color = CombatUITheme.Ivory;
            text.raycastTarget = false;
            return text;
        }

        private static void EnsureRaycaster(Canvas canvas)
        {
            if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
        }
    }
}
