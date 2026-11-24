using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The player's hand of items, the context button (end turn) and the target chooser. The panel is the prefab
    /// Resources/UI/ManoObjetos (<see cref="CombatItemHandView"/>): sizes, positions, fonts and the fan of cards
    /// are edited there. This component only decides what is visible and writes the texts.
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
        private readonly List<Button> _targetButtons = new List<Button>();
        private readonly List<Text> _targetLabels = new List<Text>();
        private CombatController _boundController;
        private RectTransform _root;
        private int _visibleCardCount;
        private Coroutine _contextAttentionRoutine;
        private Image _contextButtonImage;
        private Color _contextButtonBaseColor;
        private WaitForSecondsRealtime _contextAttentionDelay;
        private bool _contextAttentionActive;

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
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Unbind();
            SetContextAttention(false);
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

        private void RefreshCards(CombatSession session)
        {
            int cardIndex = 0;
            IReadOnlyList<CombatItemKind> items = session.Items;
            for (int itemIndex = 0; itemIndex < items.Count; itemIndex++)
            {
                CombatItemKind kind = items[itemIndex];
                bool canUse = session.CanUseItem(kind, out string reason);
                string footer = canUse ? "CLIC PARA USAR" : FormatUnavailable(reason);
                CombatItemCardUI card = AcquireCard(cardIndex, out bool newlyVisible);
                if (card == null) break;
                card.Bind(ResolveDefinition(kind));
                card.SetInteraction(canUse, footer);
                card.SetSelected(false);
                card.SetClickHandler(OnItemClicked);
                card.SetHoverHandler(null);
                card.SetCardSize(view.cardSize);
                card.SetHoverPresentation(view.hoverLift, view.hoverScale);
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
            else if (session.Phase == CombatPhase.PostAction) label = "TERMINAR TURNO";

            bool visible = label != null;
            if (view.contextPanel.gameObject.activeSelf != visible) view.contextPanel.gameObject.SetActive(visible);
            if (!visible)
            {
                SetContextAttention(false);
                return;
            }
            if (view.contextLabel != null) view.contextLabel.text = label;
            SetContextAttention(session.ShouldSuggestEndTurn);
        }

        private void RefreshTargets(CombatSession session)
        {
            if (view.targetPanel == null) return;
            bool visible = session.Phase == CombatPhase.ItemTargeting;
            if (view.targetPanel.gameObject.activeSelf != visible) view.targetPanel.gameObject.SetActive(visible);
            if (!visible) return;

            CombatItemKind? pending = session.PendingTargetItem;
            if (view.targetTitle != null)
                view.targetTitle.text = pending.HasValue
                    ? $"ELIGE OBJETIVO · {ResolveDefinition(pending.Value).DisplayName}"
                    : "ELIGE OBJETIVO";

            int livingCount = 0;
            IReadOnlyList<HeroCombatantState> heroes = session.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                HeroCombatantState hero = heroes[i];
                if (hero != null && hero.IsAlive) livingCount++;
            }

            EnsureTargetButtons(livingCount);
            int visibleIndex = 0;
            int totalButtons = livingCount + 1;
            float half = (totalButtons - 1) * 0.5f;
            for (int i = 0; i < heroes.Count; i++)
            {
                HeroCombatantState hero = heroes[i];
                if (hero == null || !hero.IsAlive || visibleIndex >= _targetButtons.Count) continue;
                Button button = _targetButtons[visibleIndex];
                button.gameObject.SetActive(true);
                bool canSelect = session.CanSelectItemTarget(hero.PartyIndex, out string reason);
                button.interactable = canSelect;
                ((RectTransform)button.transform).anchoredPosition = new Vector2((visibleIndex - half) * view.targetSpacing, view.targetRowY);
                Text label = _targetLabels[visibleIndex];
                if (label != null)
                    label.text = canSelect
                        ? $"{hero.DisplayName}\n{hero.Health}/{hero.MaxHealth} PV"
                        : $"{hero.DisplayName}\n{FormatTargetReason(reason)}";
                int partyIndex = hero.PartyIndex;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => controller?.SelectItemTarget(partyIndex));
                visibleIndex++;
            }

            for (int i = visibleIndex; i < _targetButtons.Count; i++)
                _targetButtons[i].gameObject.SetActive(false);

            if (view.cancelTargetButton != null)
                ((RectTransform)view.cancelTargetButton.transform).anchoredPosition = new Vector2((visibleIndex - half) * view.targetSpacing, view.targetRowY);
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

            if (view.cancelTargetButton != null)
            {
                view.cancelTargetButton.onClick.RemoveListener(OnCancelTargeting);
                view.cancelTargetButton.onClick.AddListener(OnCancelTargeting);
            }
            if (view.targetButtonTemplate != null) view.targetButtonTemplate.gameObject.SetActive(false);
            if (view.targetPanel != null) view.targetPanel.gameObject.SetActive(false);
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

        private void EnsureTargetButtons(int count)
        {
            if (view.targetButtonTemplate == null) return;
            while (_targetButtons.Count < count)
            {
                Button button = CombatUIViews.Clone(view.targetButtonTemplate, $"Objetivo_{_targetButtons.Count}");
                _targetButtons.Add(button);
                _targetLabels.Add(button.GetComponentInChildren<Text>(true));
            }
        }

        private void OnItemClicked(CombatItemCardUI card)
        {
            if (card == null) return;
            controller?.UseItem(card.Kind);
        }

        private void OnCancelTargeting()
        {
            controller?.CancelItemTargeting();
        }

        private void OnContextAction()
        {
            CombatSession session = controller != null ? controller.Session : null;
            if (session == null) return;
            if (session.Phase == CombatPhase.RollDecision) controller.ConfirmRoll();
            else if (session.Phase == CombatPhase.PostAction) controller.EndTurn();
        }

        private static string FormatUnavailable(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return "NO DISPONIBLE";
            return reason.Length <= 42 ? reason.ToUpperInvariant() : "NO DISPONIBLE AHORA";
        }

        private static string FormatTargetReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return "NO DISPONIBLE";
            return reason.Length <= 24 ? reason.ToUpperInvariant() : "NO DISPONIBLE";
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
