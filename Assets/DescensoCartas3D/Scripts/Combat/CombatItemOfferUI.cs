using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatItemOfferUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text promptText;
        [SerializeField] private RectTransform cardsRoot;
        [SerializeField] private Button confirmButton;

        private readonly List<CombatItemCardUI> _cards = new List<CombatItemCardUI>(3);
        private CombatController _boundController;
        private ItemRewardOffer _currentOffer;
        private int _selectedIndex = -1;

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
            if (root != null) root.gameObject.SetActive(false);
            _currentOffer = null;
            _selectedIndex = -1;
        }

        private void OnDestroy()
        {
            Unbind();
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
            ItemRewardOffer offer = session != null && session.Phase == CombatPhase.ItemReward
                ? session.ActiveRewardOffer
                : null;
            bool visible = offer != null && !controller.IsPresentationBusy;
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible)
            {
                Hide();
                return;
            }

            bool changed = !ReferenceEquals(_currentOffer, offer);
            if (changed)
            {
                _currentOffer = offer;
                _selectedIndex = -1;
            }

            root.SetAsLastSibling();
            titleText.text = offer.Title;
            promptText.text = offer.Prompt;
            RefreshCards(offer, changed);
            RefreshConfirmButton(offer);
        }

        private void RefreshCards(ItemRewardOffer offer, bool offerChanged)
        {
            IReadOnlyList<CombatItemDefinition> options = offer.Options;
            for (int i = 0; i < options.Count; i++)
            {
                CombatItemCardUI card = AcquireCard(i, out bool newlyVisible);
                card.Bind(options[i]);
                card.SetCardSize(new Vector2(244f, 338f));
                card.SetHoverPresentation(28f, 1.07f);
                card.SetRestSiblingIndex(i);
                card.SetSelected(offer.Rule == ItemRewardSelectionRule.ChooseOne && i == _selectedIndex);
                if (offer.Rule == ItemRewardSelectionRule.ChooseOne)
                {
                    card.SetInteraction(true, i == _selectedIndex ? "SELECCIONADO" : "CLIC PARA ELEGIR");
                    card.SetClickHandler(OnCardClicked);
                }
                else
                {
                    card.SetInteraction(true, "INCLUIDO EN TU MANO");
                    card.SetClickHandler(null);
                }

                card.SetHoverHandler(null);
                float half = (options.Count - 1) * 0.5f;
                card.SetRestPose(new Vector2((i - half) * 278f, 0f), 0f, 1f, newlyVisible || offerChanged);
            }

            for (int i = options.Count; i < _cards.Count; i++)
            {
                _cards[i].SetClickHandler(null);
                _cards[i].SetHoverHandler(null);
                if (_cards[i].gameObject.activeSelf) _cards[i].gameObject.SetActive(false);
            }
        }

        private CombatItemCardUI AcquireCard(int index, out bool newlyVisible)
        {
            while (_cards.Count <= index)
            {
                CombatItemCardUI created = CombatItemCardUI.Create(cardsRoot, $"OfferCard_{_cards.Count}");
                created.gameObject.SetActive(false);
                _cards.Add(created);
            }

            CombatItemCardUI card = _cards[index];
            newlyVisible = !card.gameObject.activeSelf;
            if (newlyVisible) card.gameObject.SetActive(true);
            return card;
        }

        private void RefreshConfirmButton(ItemRewardOffer offer)
        {
            bool grantAll = offer.Rule == ItemRewardSelectionRule.GrantAll;
            confirmButton.interactable = grantAll || _selectedIndex >= 0;
            Text label = confirmButton.GetComponentInChildren<Text>(true);
            if (label != null) label.text = grantAll ? "ACEPTAR" : "AGREGAR A LA MANO";
        }

        private void OnCardClicked(CombatItemCardUI card)
        {
            if (_currentOffer == null || _currentOffer.Rule != ItemRewardSelectionRule.ChooseOne) return;
            int index = _cards.IndexOf(card);
            if (index < 0 || index >= _currentOffer.Options.Count) return;
            _selectedIndex = _selectedIndex == index ? -1 : index;
            RefreshCards(_currentOffer, false);
            RefreshConfirmButton(_currentOffer);
        }

        private void OnConfirm()
        {
            if (_currentOffer == null || controller == null) return;
            int selection = _currentOffer.Rule == ItemRewardSelectionRule.GrantAll ? -1 : _selectedIndex;
            if (_currentOffer.Rule == ItemRewardSelectionRule.ChooseOne && selection < 0) return;
            controller.AcceptItemReward(selection);
        }

        private void EnsureView()
        {
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();

            if (root == null)
            {
                Transform existing = canvas.transform.Find("CombatItemOffer");
                if (existing != null) root = existing as RectTransform;
            }

            if (root == null)
            {
                var rootObject = new GameObject(
                    "CombatItemOffer",
                    typeof(RectTransform),
                    typeof(Canvas),
                    typeof(GraphicRaycaster),
                    typeof(Image));
                rootObject.transform.SetParent(canvas.transform, false);
                root = (RectTransform)rootObject.transform;
            }

            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            Canvas offerCanvas = root.GetComponent<Canvas>();
            if (offerCanvas == null) offerCanvas = root.gameObject.AddComponent<Canvas>();
            offerCanvas.overrideSorting = true;
            offerCanvas.sortingOrder = 200;
            if (root.GetComponent<GraphicRaycaster>() == null) root.gameObject.AddComponent<GraphicRaycaster>();
            Image overlay = root.GetComponent<Image>();
            if (overlay == null) overlay = root.gameObject.AddComponent<Image>();
            overlay.color = new Color(0.025f, 0.008f, 0.018f, 0.9f);
            overlay.raycastTarget = true;

            EnsureHeader();
            EnsureCardsRoot();
            EnsureConfirmButton();
            root.gameObject.SetActive(false);
        }

        private void EnsureHeader()
        {
            if (titleText == null)
            {
                Transform existing = root.Find("Title");
                if (existing != null) titleText = existing.GetComponent<Text>();
            }

            if (titleText == null) titleText = CombatUIFactory.CreateText("Title", root, string.Empty);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(120f, -125f);
            titleRect.offsetMax = new Vector2(-120f, -54f);
            titleText.alignment = TextAnchor.MiddleCenter;
            CombatUITheme.StyleText(titleText, TextRole.TitleGold);
            CombatUITheme.AddShadow(titleText, 2.5f, 0.9f);
            titleText.fontSize = 36;
            if (root.Find("TitleRule") == null)
            {
                Image rule = CombatUITheme.AddDivider(root, Vector2.zero, 520f, CombatUITheme.Gold, "TitleRule");
                rule.rectTransform.anchorMin = rule.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                rule.rectTransform.anchoredPosition = new Vector2(0f, -132f);
            }

            if (promptText == null)
            {
                Transform existing = root.Find("Prompt");
                if (existing != null) promptText = existing.GetComponent<Text>();
            }

            if (promptText == null) promptText = CombatUIFactory.CreateText("Prompt", root, string.Empty);
            RectTransform promptRect = promptText.rectTransform;
            promptRect.anchorMin = new Vector2(0f, 1f);
            promptRect.anchorMax = Vector2.one;
            promptRect.offsetMin = new Vector2(160f, -177f);
            promptRect.offsetMax = new Vector2(-160f, -126f);
            promptText.alignment = TextAnchor.MiddleCenter;
            CombatUITheme.StyleText(promptText, TextRole.Body, CombatUITheme.Ivory);
            promptText.fontSize = 21;
        }

        private void EnsureCardsRoot()
        {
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

            cardsRoot.anchorMin = cardsRoot.anchorMax = new Vector2(0.5f, 0.5f);
            cardsRoot.pivot = new Vector2(0.5f, 0.5f);
            cardsRoot.sizeDelta = new Vector2(920f, 380f);
            cardsRoot.anchoredPosition = new Vector2(0f, -12f);

            if (_cards.Count == 0)
            {
                CombatItemCardUI[] existingCards = cardsRoot.GetComponentsInChildren<CombatItemCardUI>(true);
                for (int i = 0; i < existingCards.Length; i++) _cards.Add(existingCards[i]);
            }
        }

        private void EnsureConfirmButton()
        {
            if (confirmButton == null)
            {
                Transform existing = root.Find("Confirm");
                if (existing != null) confirmButton = existing.GetComponent<Button>();
            }

            if (confirmButton == null) confirmButton = CombatUIFactory.CreateButton("Confirm", root, "ACEPTAR");
            RectTransform buttonRect = confirmButton.GetComponent<RectTransform>();
            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 0f);
            buttonRect.sizeDelta = new Vector2(286f, 60f);
            buttonRect.anchoredPosition = new Vector2(0f, 54f);
            CombatUITheme.StyleButton(confirmButton, ButtonStyle.Primary);
            Text label = confirmButton.GetComponentInChildren<Text>(true);
            if (label != null) label.fontSize = 20;
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(OnConfirm);
        }
    }
}
