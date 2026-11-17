using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The "use this item?" gate. The panel is the prefab Resources/UI/ConfirmacionObjeto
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
        private RectTransform _root;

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

        public void Configure(CombatController combatController)
        {
            Unbind();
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
            CombatItemKind? pending = session?.PendingItemConfirmation;
            bool visible = pending.HasValue && !session.IsTerminal;
            if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
            if (!visible) return;

            CombatItemKind kind = pending.Value;
            CombatItemDefinition definition = ResolveDefinition(kind);
            HeroCombatantState actor = session.CurrentHero;
            _root.SetAsLastSibling();
            if (view.actorText != null)
                view.actorText.text = actor != null
                    ? $"{actor.DisplayName} · {actor.Health}/{actor.MaxHealth} PV"
                    : "HÉROE ACTIVO";
            if (view.itemNameText != null) view.itemNameText.text = definition.DisplayName.ToUpperInvariant();
            if (view.descriptionText != null) view.descriptionText.text = definition.Description;
            if (view.impactText != null) view.impactText.text = BuildImpactText(session, kind);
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
            if (view.confirmButton != null) view.confirmButton.interactable = true;
            if (view.cancelButton != null) view.cancelButton.interactable = true;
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
            _root.gameObject.SetActive(false);
        }

        private void OnConfirm()
        {
            SetButtonsInteractable(false);
            controller?.ConfirmItemUse();
        }

        private void OnCancel()
        {
            SetButtonsInteractable(false);
            controller?.CancelItemUse();
        }

        private void SetButtonsInteractable(bool interactable)
        {
            if (view == null) return;
            if (view.confirmButton != null) view.confirmButton.interactable = interactable;
            if (view.cancelButton != null) view.cancelButton.interactable = interactable;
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
                        return $"Tirada pendiente: {session.PendingRoll.Purpose}\nSe reemplazará el total actual de {roll.Total} por una nueva tirada.";
                    case CombatItemKind.DarkSeal:
                        return BuildModifiedRollImpact(session, roll.Total * 2);
                    case CombatItemKind.LoadedDie:
                        int loadedTotal = Mathf.Max(0, Mathf.Max(roll.Minimum, roll.Subtotal + 4) * roll.Multiplier);
                        return BuildModifiedRollImpact(session, loadedTotal);
                    case CombatItemKind.StepBack:
                        int stepBackTotal = Mathf.Max(0, Mathf.Max(roll.Minimum, roll.Subtotal - 10) * roll.Multiplier);
                        return BuildModifiedRollImpact(session, stepBackTotal)
                            + "\nSi sobrevive, el usuario recuperará 10 PV después de resolver la tirada, incluso por encima de sus PV máximos.";
                }
            }

            switch (kind)
            {
                case CombatItemKind.LightFragment:
                    return "Elige un héroe tras confirmar. El objeto se consume al elegirlo, pero su protección permanece hasta detener un golpe letal, aunque cambie el turno o la ronda.";
                case CombatItemKind.LightBoots:
                    return "Después de confirmar, elige al héroe activo para darle un movimiento adicional antes de terminar su turno. No recupera la acción principal. El objeto se consume al elegirlo.";
                case CombatItemKind.GlassCannon:
                    return "Al confirmar se abrirá una nueva tirada de 10d10 antes de resolver el efecto.";
                default:
                    return "El efecto se aplicará inmediatamente y se consumirá un uso.";
            }
        }

        private static string BuildModifiedRollImpact(CombatSession session, int projectedTotal)
        {
            PendingRoll pending = session.PendingRoll;
            return $"Tirada pendiente: {pending.Purpose}\nEl resultado cambiará de {pending.Roll.Total} a {projectedTotal}.\n"
                + pending.BuildPreview(session, projectedTotal);
        }
    }
}
