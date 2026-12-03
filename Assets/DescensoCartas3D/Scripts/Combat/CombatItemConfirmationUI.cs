using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The "use this item?" gate, in a hero's turn and while the Judge's hit waits for the player (DAI-37,
    /// <see cref="CombatController.IsReactionPaused"/>). The panel is the prefab Resources/UI/ConfirmacionObjeto
    /// (<see cref="CombatItemConfirmationView"/>); this component only fills it and reads the answer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatItemConfirmationUI : MonoBehaviour
    {
        public const string PrefabName = "ConfirmacionObjeto";

        [SerializeField] private CombatController controller;
        [SerializeField] private Canvas canvas;
        [Tooltip("Vista de la confirmación. Vacío = se usa la instancia del canvas CombatUI o se instancia Resources/UI/ConfirmacionObjeto.")]
        [SerializeField] private CombatItemConfirmationView view;

        private CombatController _boundController;
        private CombatReactionNoticeUI _notice;
        private RectTransform _root;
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
        }

        private void OnDestroy()
        {
            Unbind();
        }

        /// <summary>Sets the combat the window asks for and the notice that writes what an item does to the Judge's hit (DAI-37).</summary>
        public void Configure(CombatController combatController, CombatReactionNoticeUI reactionNotice)
        {
            Unbind();
            controller = combatController;
            _notice = reactionNotice;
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
            BossReaction reaction = controller != null && controller.IsReactionPaused ? session.Reaction : null;
            CombatItemKind? pending = reaction != null ? reaction.AwaitingConfirmationFor : session?.PendingItemConfirmation;
            bool visible = pending.HasValue && !session.IsTerminal;
            if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
            if (!visible) return;

            CombatItemKind kind = pending.Value;
            CombatItemDefinition definition = ResolveDefinition(kind);
            BossReactionOption option = reaction?.GetOption(kind);
            HeroCombatantState actor = reaction != null ? reaction.UserOf(option.OnlyRecipient) : session.CurrentHero;
            _root.SetAsLastSibling();
            if (view.actorText != null)
                view.actorText.text = actor != null
                    ? $"{actor.DisplayName} · {actor.Health}/{actor.MaxHealth} PV"
                    : reaction != null ? view.contraElGolpe : "HÉROE ACTIVO";
            if (view.itemNameText != null) view.itemNameText.text = definition.DisplayName.ToUpperInvariant();
            if (view.descriptionText != null) view.descriptionText.text = definition.Description;
            if (view.impactText != null)
                view.impactText.text = reaction != null ? _notice.ComposeLines(reaction, option) : BuildImpactText(session, kind);
            CombatItemCardUI itemCard = view.itemCard;
            if (itemCard != null)
            {
                itemCard.Bind(definition);
                itemCard.SetCardSize(view.cardSize);
                itemCard.SetHoverPresentation(0f, 1f);
                itemCard.SetInteraction(true, $"{session.GetItemUses(kind)} DISPONIBLE(S)");
                itemCard.SetSelected(true);
                itemCard.SetClickHandler(null);
                itemCard.SetHoverHandler(null);
                itemCard.SetRestSiblingIndex(0);
                itemCard.SetRestPose(Vector2.zero, 0f, 1f, true);
            }
            SetButtonsInteractable(true);
        }

        /// <summary>Find the authored panel (scene instance or Resources prefab) and hook its buttons. Nothing is built here.</summary>
        private void EnsureView()
        {
            if (_root != null) return;
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();
            if (view == null) view = CombatUIViews.Resolve<CombatItemConfirmationView>(canvas.transform, PrefabName);
            if (view == null) return;
            _root = (RectTransform)view.transform;
            if (view.confirmButton != null)
            {
                view.confirmButton.onClick.RemoveListener(OnConfirm);
                view.confirmButton.onClick.AddListener(OnConfirm);
            }
            if (view.cancelButton != null)
            {
                view.cancelButton.onClick.RemoveListener(OnCancel);
                view.cancelButton.onClick.AddListener(OnCancel);
            }
            _dismiss = _root.GetComponent<ModalDismiss>();
            if (_dismiss != null)
            {
                _dismiss.Dismissed -= OnCancel;
                _dismiss.Dismissed += OnCancel;
            }
            _root.gameObject.SetActive(false);
        }

        private void OnConfirm()
        {
            SetButtonsInteractable(false);
            if (controller == null) return;
            if (controller.IsReactionPaused) controller.ConfirmReactionItem();
            else controller.ConfirmItemUse();
        }

        /// <summary>Cancelar (también con [X], clic afuera y Escape): el objeto no se gasta.</summary>
        private void OnCancel()
        {
            if (view.cancelButton != null && !view.cancelButton.interactable) return;
            SetButtonsInteractable(false);
            if (controller == null) return;
            if (controller.IsReactionPaused) controller.CancelReactionItem();
            else controller.CancelItemUse();
        }

        private void SetButtonsInteractable(bool interactable)
        {
            if (view == null) return;
            if (view.confirmButton != null) view.confirmButton.interactable = interactable;
            if (view.cancelButton != null) view.cancelButton.interactable = interactable;
            if (_dismiss != null) _dismiss.Interactable = interactable;
        }

        private CombatItemDefinition ResolveDefinition(CombatItemKind kind)
        {
            IReadOnlyList<CombatItemDefinition> definitions = controller != null ? controller.ItemDefinitions : null;
            int count = definitions?.Count ?? 0;
            for (int i = 0; i < count; i++)
            {
                CombatItemDefinition definition = definitions[i];
                if (definition != null && definition.Kind == kind) return definition;
            }

            return CombatItemCardUI.GetDefaultDefinition(kind);
        }

        private static string BuildImpactText(CombatSession session, CombatItemKind kind)
        {
            DiceRoll roll = session.PendingRoll?.Roll;
            if (roll != null)
            {
                switch (kind)
                {
                    case CombatItemKind.Rewinder:
                        return $"{session.PendingRoll.Purpose}: se repite la tirada ({roll.Total}).";
                    case CombatItemKind.DarkSeal:
                        return BuildModifiedRollImpact(session, roll.ProjectTotal(extraFactor: 2));
                    case CombatItemKind.LoadedDie:
                        return BuildModifiedRollImpact(session, roll.ProjectTotal(extraModifier: 4));
                    case CombatItemKind.StepBack:
                        return BuildModifiedRollImpact(session, roll.ProjectTotal(extraModifier: -10))
                            + $"\nDespués: +{session.GetItemDefinition(CombatItemKind.StepBack).Healing} PV a quien tiró.";
                }
            }

            switch (kind)
            {
                case CombatItemKind.LightFragment:
                    return "Elige al héroe que quieres proteger.";
                case CombatItemKind.ExtraTurn:
                    return session.CurrentHero != null
                        ? $"{session.CurrentHero.DisplayName}: una acción y un movimiento más este turno."
                        : "El héroe activo gana una acción y un movimiento más.";
                case CombatItemKind.GlassCannon:
                    return "Se tiran 10d10.";
                default:
                    return "Se usa al instante.";
            }
        }

        private static string BuildModifiedRollImpact(CombatSession session, int projectedTotal)
        {
            PendingRoll pending = session.PendingRoll;
            return $"{pending.Purpose}: {pending.Roll.Total} → {projectedTotal}\n"
                + pending.BuildPreview(session, projectedTotal);
        }
    }
}
