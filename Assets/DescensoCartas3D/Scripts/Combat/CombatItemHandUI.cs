using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatItemHandUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform root;
        [SerializeField] private RectTransform cardsRoot;
        [SerializeField] private RectTransform contextPanel;
        [SerializeField] private Button contextButton;
        [SerializeField] private Button moveButton;
        [SerializeField] private RectTransform targetPanel;
        [SerializeField] private Text targetTitle;
        [SerializeField] private Button cancelTargetButton;

        private readonly List<CombatItemCardUI> _cards = new List<CombatItemCardUI>();
        private readonly List<Button> _targetButtons = new List<Button>();
        private CombatController _boundController;
        private int _visibleCardCount;
        private Coroutine _contextAttentionRoutine;
        private Image _contextButtonImage;
        private Color _contextButtonBaseColor;
        private readonly WaitForSecondsRealtime _contextAttentionDelay = new WaitForSecondsRealtime(0.34f);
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
            SetContextAttention(false);
            if (root != null) root.gameObject.SetActive(false);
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
            CombatSession session = controller != null ? controller.Session : null;
            bool visible = session != null
                           && session.Phase != CombatPhase.Preparation
                           && session.Phase != CombatPhase.RollDecision
                           && session.Phase != CombatPhase.ItemReward
                           && session.Phase != CombatPhase.Victory
                           && session.Phase != CombatPhase.Defeat;
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible)
            {
                SetContextAttention(false);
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
                card.Bind(ResolveDefinition(kind));
                card.SetInteraction(canUse, footer);
                card.SetSelected(false);
                card.SetClickHandler(OnItemClicked);
                card.SetHoverHandler(null);
                card.SetCardSize(new Vector2(158f, 218f));
                card.SetHoverPresentation(66f, 1.13f);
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
            while (_cards.Count <= index)
            {
                CombatItemCardUI created = CombatItemCardUI.Create(cardsRoot, $"ItemCard_{_cards.Count}");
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
                : Mathf.Min(118f, 850f / (_visibleCardCount - 1));
            float maximumOffset = Mathf.Max(1f, half);
            for (int i = 0; i < _visibleCardCount; i++)
            {
                float offset = i - half;
                float normalized = Mathf.Abs(offset) / maximumOffset;
                Vector2 position = new Vector2(offset * spacing, 30f - normalized * normalized * 8f);
                float rotation = -offset * Mathf.Min(5f, 28f / Mathf.Max(1f, half));
                _cards[i].SetRestSiblingIndex(i);
                _cards[i].SetRestPose(position, rotation, 1f, false);
            }
        }

        private void RefreshContext(CombatSession session)
        {
            string label = null;
            if (session.Phase == CombatPhase.RollDecision) label = "CONFIRMAR TIRADA";
            else if (session.Phase == CombatPhase.PostAction) label = "TERMINAR TURNO";

            bool visible = label != null;
            if (contextPanel.gameObject.activeSelf != visible) contextPanel.gameObject.SetActive(visible);
            if (!visible)
            {
                SetContextAttention(false);
                return;
            }
            bool showMove = session.Phase == CombatPhase.PostAction && session.CanCurrentHeroMove;
            contextPanel.sizeDelta = new Vector2(showMove ? 370f : 244f, 58f);
            RectTransform actionRect = contextButton.GetComponent<RectTransform>();
            actionRect.anchorMin = actionRect.anchorMax = new Vector2(1f, 0.5f);
            actionRect.pivot = new Vector2(1f, 0.5f);
            actionRect.sizeDelta = new Vector2(showMove ? 176f : 234f, 48f);
            actionRect.anchoredPosition = new Vector2(-5f, 0f);
            moveButton.gameObject.SetActive(showMove);
            if (showMove)
            {
                RectTransform moveRect = moveButton.GetComponent<RectTransform>();
                moveRect.anchorMin = moveRect.anchorMax = new Vector2(0f, 0.5f);
                moveRect.pivot = new Vector2(0f, 0.5f);
                moveRect.sizeDelta = new Vector2(176f, 48f);
                moveRect.anchoredPosition = new Vector2(5f, 0f);
            }
            Text buttonText = contextButton.GetComponentInChildren<Text>(true);
            if (buttonText != null) buttonText.text = label;
            bool shouldRequestEndTurn = session.Phase == CombatPhase.PostAction
                                        && !session.PendingItemConfirmation.HasValue
                                        && !session.CanCurrentHeroMove
                                        && !session.HasUsableItem;
            SetContextAttention(shouldRequestEndTurn);
        }

        private void RefreshTargets(CombatSession session)
        {
            bool visible = session.Phase == CombatPhase.ItemTargeting;
            if (targetPanel.gameObject.activeSelf != visible) targetPanel.gameObject.SetActive(visible);
            if (!visible) return;

            CombatItemKind? pending = session.PendingTargetItem;
            targetTitle.text = pending.HasValue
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
                if (hero == null || !hero.IsAlive) continue;
                Button button = _targetButtons[visibleIndex];
                button.gameObject.SetActive(true);
                bool canSelect = session.CanSelectItemTarget(hero.PartyIndex, out string reason);
                button.interactable = canSelect;
                RectTransform rect = button.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2((visibleIndex - half) * 166f, -22f);
                Text label = button.GetComponentInChildren<Text>(true);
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

            RectTransform cancelRect = cancelTargetButton.GetComponent<RectTransform>();
            cancelRect.anchoredPosition = new Vector2((visibleIndex - half) * 166f, -22f);
        }

        private void EnsureView()
        {
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();

            if (root == null)
            {
                Transform existing = canvas.transform.Find("CombatItemHand");
                if (existing != null) root = existing as RectTransform;
            }

            if (root == null)
            {
                var rootObject = new GameObject("CombatItemHand", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                rootObject.transform.SetParent(canvas.transform, false);
                root = (RectTransform)rootObject.transform;
            }

            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = new Vector2(1220f, 310f);
            root.anchoredPosition = Vector2.zero;
            Canvas handCanvas = root.GetComponent<Canvas>();
            if (handCanvas == null) handCanvas = root.gameObject.AddComponent<Canvas>();
            handCanvas.overrideSorting = true;
            handCanvas.sortingOrder = 30;
            if (root.GetComponent<GraphicRaycaster>() == null) root.gameObject.AddComponent<GraphicRaycaster>();

            if (cardsRoot == null)
            {
                Transform existing = root.Find("Cards");
                if (existing != null) cardsRoot = existing as RectTransform;
            }

            if (cardsRoot == null)
            {
                var cardsObject = new GameObject("Cards", typeof(RectTransform));
                cardsObject.transform.SetParent(root, false);
                cardsRoot = (RectTransform)cardsObject.transform;
            }

            cardsRoot.anchorMin = Vector2.zero;
            cardsRoot.anchorMax = Vector2.one;
            cardsRoot.offsetMin = Vector2.zero;
            cardsRoot.offsetMax = Vector2.zero;

            if (_cards.Count == 0)
            {
                CombatItemCardUI[] existingCards = cardsRoot.GetComponentsInChildren<CombatItemCardUI>(true);
                for (int i = 0; i < existingCards.Length; i++) _cards.Add(existingCards[i]);
            }

            EnsureContextPanel();
            EnsureTargetPanel();
            root.gameObject.SetActive(false);
        }

        private void EnsureContextPanel()
        {
            if (contextPanel == null)
            {
                Transform existing = root.Find("ContextAction");
                if (existing != null) contextPanel = existing as RectTransform;
            }

            if (contextPanel == null)
            {
                var panelObject = new GameObject("ContextAction", typeof(RectTransform), typeof(Image));
                panelObject.transform.SetParent(root, false);
                contextPanel = (RectTransform)panelObject.transform;
            }

            contextPanel.anchorMin = contextPanel.anchorMax = new Vector2(1f, 0f);
            contextPanel.pivot = new Vector2(1f, 0f);
            contextPanel.sizeDelta = new Vector2(244f, 58f);
            contextPanel.anchoredPosition = new Vector2(-18f, 18f);
            Image background = contextPanel.GetComponent<Image>();
            if (background == null) background = contextPanel.gameObject.AddComponent<Image>();
            background.color = new Color(0.025f, 0.025f, 0.04f, 0.96f);
            background.raycastTarget = true;

            if (contextButton == null)
            {
                Transform existing = contextPanel.Find("Action");
                if (existing != null) contextButton = existing.GetComponent<Button>();
            }

            if (contextButton == null) contextButton = CombatUIFactory.CreateButton("Action", contextPanel, string.Empty);
            SetContextAttention(false);
            RectTransform buttonRect = contextButton.GetComponent<RectTransform>();
            buttonRect.anchorMin = Vector2.zero;
            buttonRect.anchorMax = Vector2.one;
            buttonRect.offsetMin = new Vector2(5f, 5f);
            buttonRect.offsetMax = new Vector2(-5f, -5f);
            Image buttonImage = contextButton.GetComponent<Image>();
            buttonImage.color = new Color(0.72f, 0.23f, 0.16f);
            _contextButtonImage = buttonImage;
            _contextButtonBaseColor = buttonImage.color;
            Text text = contextButton.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.fontSize = 14;
                text.fontStyle = FontStyle.Bold;
            }
            contextButton.onClick.RemoveAllListeners();
            contextButton.onClick.AddListener(OnContextAction);

            if (moveButton == null)
            {
                Transform existing = contextPanel.Find("Move");
                if (existing != null) moveButton = existing.GetComponent<Button>();
            }

            if (moveButton == null) moveButton = CombatUIFactory.CreateButton("Move", contextPanel, "MOVER");
            moveButton.GetComponent<Image>().color = new Color(0.18f, 0.42f, 0.7f);
            Text moveText = moveButton.GetComponentInChildren<Text>(true);
            if (moveText != null)
            {
                moveText.fontSize = 14;
                moveText.fontStyle = FontStyle.Bold;
            }
            moveButton.onClick.RemoveAllListeners();
            moveButton.onClick.AddListener(() => controller?.ChooseMove());
            moveButton.gameObject.SetActive(false);
            contextPanel.gameObject.SetActive(false);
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

            if (_contextButtonImage == null) return;
            _contextAttentionRoutine = StartCoroutine(PulseContextButton());
        }

        private IEnumerator PulseContextButton()
        {
            Color highlight = new Color(1f, 0.64f, 0.18f, _contextButtonBaseColor.a);
            bool highlighted = true;
            while (_contextAttentionActive)
            {
                _contextButtonImage.color = highlighted ? highlight : _contextButtonBaseColor;
                highlighted = !highlighted;
                _contextAttentionDelay.waitTime = 0.34f;
                yield return _contextAttentionDelay;
            }

            _contextAttentionRoutine = null;
            RestoreContextButtonVisual();
        }

        private void RestoreContextButtonVisual()
        {
            if (_contextButtonImage != null) _contextButtonImage.color = _contextButtonBaseColor;
        }

        private void EnsureTargetPanel()
        {
            if (targetPanel == null)
            {
                Transform existing = root.Find("ItemTargeting");
                if (existing != null) targetPanel = existing as RectTransform;
            }

            if (targetPanel == null)
            {
                var panelObject = new GameObject("ItemTargeting", typeof(RectTransform), typeof(Image));
                panelObject.transform.SetParent(root, false);
                targetPanel = (RectTransform)panelObject.transform;
            }

            targetPanel.anchorMin = targetPanel.anchorMax = new Vector2(0.5f, 0f);
            targetPanel.pivot = new Vector2(0.5f, 0f);
            targetPanel.sizeDelta = new Vector2(780f, 128f);
            targetPanel.anchoredPosition = new Vector2(0f, 302f);
            Image background = targetPanel.GetComponent<Image>();
            if (background == null) background = targetPanel.gameObject.AddComponent<Image>();
            background.color = new Color(0.025f, 0.025f, 0.045f, 0.97f);
            background.raycastTarget = true;

            if (targetTitle == null)
            {
                Transform existing = targetPanel.Find("Title");
                if (existing != null) targetTitle = existing.GetComponent<Text>();
            }

            if (targetTitle == null) targetTitle = CombatUIFactory.CreateText("Title", targetPanel, "ELIGE OBJETIVO");
            RectTransform titleRect = targetTitle.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(12f, -39f);
            titleRect.offsetMax = new Vector2(-12f, -8f);
            targetTitle.alignment = TextAnchor.MiddleCenter;
            targetTitle.fontSize = 15;
            targetTitle.fontStyle = FontStyle.Bold;

            if (cancelTargetButton == null)
            {
                Transform existing = targetPanel.Find("Cancel");
                if (existing != null) cancelTargetButton = existing.GetComponent<Button>();
            }

            if (cancelTargetButton == null) cancelTargetButton = CombatUIFactory.CreateButton("Cancel", targetPanel, "CANCELAR");
            ConfigureTargetButton(cancelTargetButton, new Color(0.52f, 0.16f, 0.17f));
            cancelTargetButton.onClick.RemoveAllListeners();
            cancelTargetButton.onClick.AddListener(() => controller?.CancelItemTargeting());
            targetPanel.gameObject.SetActive(false);
        }

        private void EnsureTargetButtons(int count)
        {
            while (_targetButtons.Count < count)
            {
                int index = _targetButtons.Count;
                Transform existing = targetPanel.Find($"Target_{index}");
                Button button = existing != null ? existing.GetComponent<Button>() : null;
                if (button == null) button = CombatUIFactory.CreateButton($"Target_{index}", targetPanel, string.Empty);
                ConfigureTargetButton(button, new Color(0.2f, 0.48f, 0.68f));
                _targetButtons.Add(button);
            }
        }

        private static void ConfigureTargetButton(Button button, Color color)
        {
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(154f, 62f);
            Image image = button.GetComponent<Image>();
            image.color = color;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.fontSize = 12;
                label.fontStyle = FontStyle.Bold;
            }
        }

        private void OnItemClicked(CombatItemCardUI card)
        {
            if (card == null) return;
            controller?.UseItem(card.Kind);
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
