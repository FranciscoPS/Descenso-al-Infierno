using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The player's hand of items and the context button (confirm roll, end turn, cancel). An item that needs a hero
    /// is given on the board: its card turns gold, the heroes that can take it blink (<see cref="CardTurnIndicator"/>)
    /// and a click on one applies it; right click, Escape, the context button or the card itself cancel. The panel is
    /// the prefab Resources/UI/ManoObjetos (<see cref="CombatItemHandView"/>): sizes, positions, the fan of cards and
    /// the blink are edited there. This component only decides what is visible, writes the texts and reads the clicks.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatItemHandUI : MonoBehaviour
    {
        public const string PrefabName = "ManoObjetos";

        [SerializeField] private CombatController controller;
        [SerializeField] private Canvas canvas;
        [Tooltip("Vista de la mano. Vacío = se usa la instancia del canvas CombatUI o se instancia Resources/UI/ManoObjetos.")]
        [SerializeField] private CombatItemHandView view;

        private readonly List<CombatItemCardUI> _cards = new List<CombatItemCardUI>();
        private readonly List<TargetCard> _targets = new List<TargetCard>();
        private CardTurnIndicator _hoveredTarget;
        private CombatController _boundController;
        private RectTransform _root;
        private int _visibleCardCount;
        private Coroutine _contextAttentionRoutine;
        private Image _contextButtonImage;
        private Color _contextButtonBaseColor;
        private WaitForSecondsRealtime _contextAttentionDelay;
        private bool _contextAttentionActive;
        private CanvasGroup _coverGroup;
        private bool _covered;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (controller == null) controller = FindAnyObjectByType<CombatController>();
            EnsureView();
        }

        private void OnEnable()
        {
            Bind();
            Refresh();
        }

        private void OnDisable()
        {
            Unbind();
            Hide();
        }

        public void Hide()
        {
            SetContextAttention(false);
            ClearTargets();
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Unbind();
            SetContextAttention(false);
        }

        /// <summary>
        /// Steps the hand out of the way while a hero card is open (it flies to the front and its detail is a modal),
        /// and brings it back when the card is closed. Only its visibility and clicks change; the hand keeps its state.
        /// How fast is <see cref="CombatItemHandView.coverFadeSeconds"/> on the prefab.
        /// </summary>
        public void SetCovered(bool covered)
        {
            _covered = covered;
            if (_root == null) return;
            if (_coverGroup == null)
            {
                _coverGroup = _root.GetComponent<CanvasGroup>();
                if (_coverGroup == null) _coverGroup = _root.gameObject.AddComponent<CanvasGroup>();
            }
            _coverGroup.blocksRaycasts = !covered;
        }

        private void StepCover()
        {
            if (_coverGroup == null) return;
            float target = _covered ? 0f : 1f;
            if (Mathf.Approximately(_coverGroup.alpha, target)) return;
            float seconds = view != null ? view.coverFadeSeconds : 0.12f;
            _coverGroup.alpha = Mathf.MoveTowards(_coverGroup.alpha, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds));
            PerformanceFrameBudget.RequestFullRate(0.1f);
        }

        public void Configure(CombatController combatController)
        {
            if (_boundController != null) _boundController.ViewStateChanged -= Refresh;
            _boundController = null;
            controller = combatController;
            EnsureView();
            if (Application.isPlaying && isActiveAndEnabled)
            {
                Bind();
                Refresh();
            }
        }

        private void Bind()
        {
            if (_boundController == controller) return;
            Unbind();
            _boundController = controller;
            if (_boundController != null) _boundController.ViewStateChanged += Refresh;
        }

        private void Unbind()
        {
            if (_boundController != null) _boundController.ViewStateChanged -= Refresh;
            _boundController = null;
        }

        private void Refresh()
        {
            if (view == null) return;
            CombatSession session = controller != null ? controller.Session : null;
            bool visible = session != null
                           && !controller.IsPresentationBusy
                           && session.Phase != CombatPhase.Preparation
                           && session.Phase != CombatPhase.RollDecision
                           && session.Phase != CombatPhase.ItemReward
                           && session.Phase != CombatPhase.Victory
                           && session.Phase != CombatPhase.Defeat;
            if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
            if (!visible)
            {
                Hide();
                return;
            }

            RefreshCards(session);
            RefreshContext(session);
            RefreshTargets(session);
        }

        private void Update()
        {
            StepCover();
            if (_targets.Count == 0 || controller == null) return;
            CombatSession session = controller.Session;
            if (session == null || session.Phase != CombatPhase.ItemTargeting)
            {
                ClearTargets();
                return;
            }

            PerformanceFrameBudget.RequestFullRate(0.1f);
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            {
                controller.CancelItemTargeting();
                return;
            }

            int target = PickTarget(Input.mousePosition);
            SetHoveredTarget(target >= 0 ? _targets[target].Glow : null);
            if (target >= 0 && Input.GetMouseButtonDown(0)) controller.SelectItemTarget(_targets[target].PartyIndex);
        }



        private void RefreshCards(CombatSession session)
        {
            int cardIndex = 0;
            IReadOnlyList<CombatItemKind> items = session.Items;
            // The item in use (choosing its hero, or waiting for its confirmation) is the gold card.
            CombatItemKind? chosen = session.PendingTargetItem ?? session.PendingItemConfirmation;
            bool choosingHero = session.Phase == CombatPhase.ItemTargeting;
            for (int itemIndex = 0; itemIndex < items.Count; itemIndex++)
            {
                CombatItemKind kind = items[itemIndex];
                bool selected = chosen.HasValue && chosen.Value == kind;
                CombatItemCardUI card = AcquireCard(cardIndex, out bool newlyVisible);
                if (card == null) break;
                card.Bind(ResolveDefinition(kind));
                if (choosingHero)
                {
                    // While a hero is chosen only the gold card answers: clicking it again puts the item back.
                    card.SetInteraction(selected, selected ? "CLIC PARA CANCELAR" : "ELIGE UN HÉROE");
                }
                else
                {
                    bool canUse = session.CanUseItem(kind, out string reason);
                    card.SetInteraction(canUse, canUse ? "CLIC PARA USAR" : FormatUnavailable(reason));
                }
                card.SetSelected(selected);
                card.SetClickHandler(OnItemClicked);
                card.SetHoverHandler(null);
                card.SetCardSize(view.cardSize);
                card.SetHoverPresentation(view.hoverLift, view.hoverScale);
                card.SetSelectedLift(view.selectedLift);
                card.SetRestSiblingIndex(cardIndex);
                card.SetRestPose(Vector2.zero, 0f, 1f, newlyVisible);
                cardIndex++;
            }

            _visibleCardCount = cardIndex;
            for (int i = cardIndex; i < _cards.Count; i++)
            {
                _cards[i].SetClickHandler(null);
                _cards[i].SetHoverHandler(null);
                if (_cards[i].gameObject.activeSelf) _cards[i].gameObject.SetActive(false);
            }

            PositionCards();
        }

        private CombatItemCardUI AcquireCard(int index, out bool newlyVisible)
        {
            newlyVisible = false;
            while (_cards.Count <= index)
            {
                CombatItemCardUI created = CombatItemCardUI.Create(view.cardsRoot, $"Carta_{_cards.Count}");
                if (created == null) return null;
                created.gameObject.SetActive(false);
                _cards.Add(created);
            }

            CombatItemCardUI card = _cards[index];
            newlyVisible = !card.gameObject.activeSelf;
            if (newlyVisible) card.gameObject.SetActive(true);
            return card;
        }

        private void PositionCards()
        {
            if (_visibleCardCount <= 0) return;
            float half = (_visibleCardCount - 1) * 0.5f;
            float spacing = _visibleCardCount <= 1
                ? 0f
                : Mathf.Min(view.maxSpacing, view.maxSpan / (_visibleCardCount - 1));
            float maximumOffset = Mathf.Max(1f, half);
            for (int i = 0; i < _visibleCardCount; i++)
            {
                float offset = i - half;
                float normalized = Mathf.Abs(offset) / maximumOffset;
                // Cards rest low, peeking from the bottom edge, and lift on hover (Hearthstone hand).
                Vector2 position = new Vector2(offset * spacing, view.restY - normalized * normalized * view.edgeDrop);
                float rotation = -offset * Mathf.Min(view.maxRotationPerCard, view.fanAngle / Mathf.Max(1f, half));
                _cards[i].SetRestSiblingIndex(i);
                _cards[i].SetRestPose(position, rotation, 1f, false);
            }
        }

        private void RefreshContext(CombatSession session)
        {
            if (view.contextPanel == null) return;
            string label = null;
            if (session.Phase == CombatPhase.RollDecision) label = "CONFIRMAR TIRADA";
            // A hero can end its turn without acting (just move, or wait).
            else if (session.Phase == CombatPhase.PostAction || session.Phase == CombatPhase.PlayerAction) label = "TERMINAR TURNO";
            else if (session.Phase == CombatPhase.ItemTargeting) label = "CANCELAR";

            bool visible = label != null;
            if (view.contextPanel.gameObject.activeSelf != visible) view.contextPanel.gameObject.SetActive(visible);
            if (!visible)
            {
                SetContextAttention(false);
                return;
            }
            if (view.contextLabel != null) view.contextLabel.text = label;
            SetContextAttention(session.Phase != CombatPhase.ItemTargeting && session.ShouldSuggestEndTurn);
        }

        /// <summary>
        /// Light the heroes the pending item can go to. Each blinks with the colour of the hand's view; the one under the
        /// pointer stays lit. Called on every change of the combat state, so a hero that stops being valid goes dark.
        /// </summary>
        private void RefreshTargets(CombatSession session)
        {
            ClearTargets();
            if (session.Phase != CombatPhase.ItemTargeting || !session.PendingTargetItem.HasValue) return;

            IReadOnlyList<HeroCombatantState> heroes = session.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                HeroCombatantState hero = heroes[i];
                if (hero == null || !hero.IsAlive || !session.CanSelectItemTarget(hero.PartyIndex, out _)) continue;
                Transform visual = controller.GetCombatantVisual(hero);
                Card3D card = visual != null ? visual.GetComponent<Card3D>() : null;
                if (card == null) continue;
                CardTurnIndicator glow = card.GetComponent<CardTurnIndicator>();
                if (glow == null) glow = card.gameObject.AddComponent<CardTurnIndicator>();
                _targets.Add(new TargetCard(card, glow, hero.PartyIndex));
                ApplyTargetGlow(glow, false);
            }
        }

        private void ApplyTargetGlow(CardTurnIndicator glow, bool hovered)
        {
            if (glow == null) return;
            if (hovered) glow.SetTarget(view.targetHoverTint, view.targetHoverTintAmount, view.targetHoverEmission, view.targetBlinkRate, true);
            else glow.SetTarget(view.targetTint, view.targetTintAmount, view.targetEmission, view.targetBlinkRate, false);
        }

        private void SetHoveredTarget(CardTurnIndicator glow)
        {
            if (_hoveredTarget == glow) return;
            if (_hoveredTarget != null) ApplyTargetGlow(_hoveredTarget, false);
            _hoveredTarget = glow;
            if (_hoveredTarget != null) ApplyTargetGlow(_hoveredTarget, true);
        }

        private void ClearTargets()
        {
            for (int i = 0; i < _targets.Count; i++)
                if (_targets[i].Glow != null) _targets[i].Glow.ClearTarget();
            _targets.Clear();
            _hoveredTarget = null;
        }

        /// <summary>The index in the lit targets of the hero card under the pointer, or -1 (also over the UI).</summary>
        private int PickTarget(Vector2 pointer)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return -1;
            Camera camera = Camera.main;
            if (camera == null) return -1;
            BoardPointerHitService.Query(camera, pointer, view.targetPickDistance, Physics.DefaultRaycastLayers, out Card3D card, out _);
            if (card == null) return -1;
            for (int i = 0; i < _targets.Count; i++)
                if (_targets[i].Card == card) return i;
            return -1;
        }

        private readonly struct TargetCard
        {
            public TargetCard(Card3D card, CardTurnIndicator glow, int partyIndex)
            {
                Card = card;
                Glow = glow;
                PartyIndex = partyIndex;
            }

            public Card3D Card { get; }
            public CardTurnIndicator Glow { get; }
            public int PartyIndex { get; }
        }

        /// <summary>Find the authored panel (scene instance or Resources prefab) and hook its buttons. Nothing is built here.</summary>
        private void EnsureView()
        {
            if (_root != null) return;
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();
            if (view == null) view = CombatUIViews.Resolve<CombatItemHandView>(canvas.transform, PrefabName);
            if (view == null) return;
            _root = (RectTransform)view.transform;

            if (view.cardsRoot != null)
            {
                CombatItemCardUI[] existingCards = view.cardsRoot.GetComponentsInChildren<CombatItemCardUI>(true);
                for (int i = 0; i < existingCards.Length; i++) _cards.Add(existingCards[i]);
            }

            if (view.contextButton != null)
            {
                _contextButtonImage = view.contextButton.GetComponent<Image>();
                CombatButtonFx contextFx = view.contextButton.GetComponent<CombatButtonFx>();
                if (_contextButtonImage != null) _contextButtonBaseColor = contextFx != null ? contextFx.PlateColor : _contextButtonImage.color;
                if (view.contextLabel == null) view.contextLabel = view.contextButton.GetComponentInChildren<Text>(true);
                view.contextButton.onClick.RemoveListener(OnContextAction);
                view.contextButton.onClick.AddListener(OnContextAction);
            }
            if (view.contextPanel != null) view.contextPanel.gameObject.SetActive(false);
            _root.gameObject.SetActive(false);
        }

        private void SetContextAttention(bool active)
        {
            if (_contextAttentionActive == active) return;
            _contextAttentionActive = active;
            if (_contextAttentionRoutine != null)
            {
                StopCoroutine(_contextAttentionRoutine);
                _contextAttentionRoutine = null;
            }

            if (!active)
            {
                RestoreContextButtonVisual();
                return;
            }

            if (_contextButtonImage == null || !isActiveAndEnabled) return;
            _contextAttentionRoutine = StartCoroutine(PulseContextButton());
        }

        private IEnumerator PulseContextButton()
        {
            // The plate is a sprite: a tint above white brightens the crimson towards gold.
            Color highlight = view.attentionTint;
            highlight.a = _contextButtonBaseColor.a;
            if (_contextAttentionDelay == null) _contextAttentionDelay = new WaitForSecondsRealtime(view.attentionInterval);
            bool highlighted = true;
            while (_contextAttentionActive)
            {
                SetContextPlate(highlighted ? highlight : _contextButtonBaseColor);
                highlighted = !highlighted;
                _contextAttentionDelay.waitTime = view.attentionInterval;
                yield return _contextAttentionDelay;
            }

            _contextAttentionRoutine = null;
            RestoreContextButtonVisual();
        }

        private void RestoreContextButtonVisual()
        {
            if (_contextButtonImage != null) SetContextPlate(_contextButtonBaseColor);
        }

        /// <summary>The button's plate colour, through its <see cref="CombatButtonFx"/> when it has one.</summary>
        private void SetContextPlate(Color color)
        {
            CombatButtonFx fx = view.contextButton != null ? view.contextButton.GetComponent<CombatButtonFx>() : null;
            if (fx != null) fx.SetPlateColor(color);
            else _contextButtonImage.color = color;
        }

        private void OnItemClicked(CombatItemCardUI card)
        {
            if (card == null || controller == null) return;
            CombatSession session = controller.Session;
            if (session != null && session.Phase == CombatPhase.ItemTargeting)
            {
                // The gold card clicked again: the item goes back to the hand.
                if (session.PendingTargetItem == card.Kind) controller.CancelItemTargeting();
                return;
            }
            controller.UseItem(card.Kind);
        }

        private void OnContextAction()
        {
            CombatSession session = controller != null ? controller.Session : null;
            if (session == null) return;
            if (session.Phase == CombatPhase.RollDecision) controller.ConfirmRoll();
            else if (session.Phase == CombatPhase.PostAction || session.Phase == CombatPhase.PlayerAction) controller.EndTurn();
            else if (session.Phase == CombatPhase.ItemTargeting) controller.CancelItemTargeting();
        }

        private static string FormatUnavailable(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return "NO DISPONIBLE";
            return reason.Length <= 42 ? reason.ToUpperInvariant() : "NO DISPONIBLE AHORA";
        }

        private CombatItemDefinition ResolveDefinition(CombatItemKind kind)
        {
            IReadOnlyList<CombatItemDefinition> definitions = controller != null
                ? controller.ItemDefinitions
                : null;
            int count = definitions?.Count ?? 0;
            for (int i = 0; i < count; i++)
            {
                CombatItemDefinition definition = definitions[i];
                if (definition != null && definition.Kind == kind) return definition;
            }

            return CombatItemCardUI.GetDefaultDefinition(kind);
        }
    }
}
