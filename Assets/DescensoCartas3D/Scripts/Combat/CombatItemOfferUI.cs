using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The item offer after a round. The panel is the prefab Resources/UI/OfertaObjetos
    /// (<see cref="CombatItemOfferView"/>); this component only fills it and reads the choice.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatItemOfferUI : MonoBehaviour
    {
        public const string PrefabName = "OfertaObjetos";
        /// <summary>Nombre del botón VER RECOMPENSA dentro del prefab (lo crea ModalDismissInstaller).</summary>
        public const string ShowButtonName = "VerRecompensa";

        [SerializeField] private CombatController controller;
        [SerializeField] private Canvas canvas;
        [Tooltip("Vista de la oferta. Vacío = se usa la instancia del canvas CombatUI o se instancia Resources/UI/OfertaObjetos.")]
        [SerializeField] private CombatItemOfferView view;

        private readonly List<CombatItemCardUI> _cards = new List<CombatItemCardUI>(3);
        private CombatController _boundController;
        private RectTransform _root;
        private ItemRewardOffer _currentOffer;
        private int _selectedIndex = -1;
        private bool _hidden;
        private Button _showButton;
        private Image _veil;
        private ModalDismiss _dismiss;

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
            if (_root != null) _root.gameObject.SetActive(false);
            _currentOffer = null;
            _selectedIndex = -1;
            _hidden = false;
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
            if (view == null) return;
            CombatSession session = controller != null ? controller.Session : null;
            ItemRewardOffer offer = session != null && session.Phase == CombatPhase.ItemReward
                ? session.ActiveRewardOffer
                : null;
            bool visible = offer != null && !controller.IsPresentationBusy;
            if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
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

            _root.SetAsLastSibling();
            if (changed) _hidden = false;
            ApplyHidden();
            if (view.titleText != null) view.titleText.text = offer.Title;
            if (view.promptText != null) view.promptText.text = offer.Prompt;
            RefreshCards(offer, changed);
            RefreshConfirmButton(offer);
        }

        private void RefreshCards(ItemRewardOffer offer, bool offerChanged)
        {
            IReadOnlyList<CombatItemDefinition> options = offer.Options;
            float half = (options.Count - 1) * 0.5f;
            for (int i = 0; i < options.Count; i++)
            {
                CombatItemCardUI card = AcquireCard(i, out bool newlyVisible);
                if (card == null) break;
                card.Bind(options[i]);
                card.SetCardSize(view.cardSize);
                card.SetHoverPresentation(view.hoverLift, view.hoverScale);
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
                card.SetRestPose(new Vector2((i - half) * view.cardSpacing, 0f), 0f, 1f, newlyVisible || offerChanged);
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

        private void RefreshConfirmButton(ItemRewardOffer offer)
        {
            if (view.confirmButton == null) return;
            bool grantAll = offer.Rule == ItemRewardSelectionRule.GrantAll;
            view.confirmButton.interactable = grantAll || _selectedIndex >= 0;
            if (view.confirmLabel != null) view.confirmLabel.text = grantAll ? "ACEPTAR" : "AGREGAR A LA MANO";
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

        /// <summary>
        /// La [X] de la recompensa (y Escape) la esconde para mirar la mesa: el velo y todo el contenido se apagan, sin
        /// raycasts, y solo queda el botón VER RECOMPENSA. La elección sigue pendiente y el combate espera.
        /// </summary>
        private void OnShow() => SetHidden(false);

        private void OnDismiss() => SetHidden(true);

        private void SetHidden(bool hidden)
        {
            if (_hidden == hidden) return;
            _hidden = hidden;
            ApplyHidden();
        }

        private void ApplyHidden()
        {
            if (_veil != null) _veil.enabled = !_hidden;
            // Escondida, la ventana deja de contar para Escape: Escape abre la pausa. Al volver, vuelve a contar.
            if (_dismiss != null) _dismiss.EscapeSuspended = _hidden;
            for (int i = 0; i < _root.childCount; i++)
            {
                Transform child = _root.GetChild(i);
                bool isShowButton = _showButton != null && child == _showButton.transform;
                bool active = isShowButton ? _hidden : !_hidden;
                if (child.gameObject.activeSelf != active) child.gameObject.SetActive(active);
            }
        }

        private void OnConfirm()
        {
            if (_currentOffer == null || controller == null) return;
            int selection = _currentOffer.Rule == ItemRewardSelectionRule.GrantAll ? -1 : _selectedIndex;
            if (_currentOffer.Rule == ItemRewardSelectionRule.ChooseOne && selection < 0) return;
            controller.AcceptItemReward(selection);
        }

        /// <summary>Find the authored panel (scene instance or Resources prefab) and hook its button. Nothing is built here.</summary>
        private void EnsureView()
        {
            if (_root != null) return;
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();
            if (view == null) view = CombatUIViews.Resolve<CombatItemOfferView>(canvas.transform, PrefabName);
            if (view == null) return;
            _root = (RectTransform)view.transform;
            _veil = _root.GetComponent<Image>();
            Transform show = _root.Find(ShowButtonName);
            if (show != null)
            {
                _showButton = show.GetComponent<Button>();
                if (_showButton != null)
                {
                    _showButton.onClick.RemoveListener(OnShow);
                    _showButton.onClick.AddListener(OnShow);
                }
            }
            _dismiss = _root.GetComponent<ModalDismiss>();
            if (_dismiss != null)
            {
                _dismiss.Dismissed -= OnDismiss;
                _dismiss.Dismissed += OnDismiss;
            }

            if (view.cardsRoot != null)
            {
                CombatItemCardUI[] existingCards = view.cardsRoot.GetComponentsInChildren<CombatItemCardUI>(true);
                for (int i = 0; i < existingCards.Length; i++) _cards.Add(existingCards[i]);
            }

            if (view.confirmButton != null)
            {
                if (view.confirmLabel == null) view.confirmLabel = view.confirmButton.GetComponentInChildren<Text>(true);
                view.confirmButton.onClick.RemoveListener(OnConfirm);
                view.confirmButton.onClick.AddListener(OnConfirm);
            }
            _root.gameObject.SetActive(false);
        }
    }
}
