using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// El cierre de una ventana: botón [X], clic afuera y Escape, con la acción que cada ventana le engancha en
    /// <see cref="Dismissed"/> (aceptar, cancelar, cerrar, esconder). Un solo componente para todas.
    /// <para>Va en el objeto que tiene el gráfico a pantalla completa de detrás del panel (el velo): ese gráfico recibe
    /// el clic y lo consume, así que no llega al tablero. Un clic cuenta como "afuera" solo si empieza y termina sobre
    /// ese gráfico y no sobre el panel (<see cref="ShouldDismiss"/>). Una ventana obligatoria
    /// (<see cref="mandatory"/>) nunca se cierra con clic afuera: solo con su [X] o con Escape.</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ModalDismiss : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [Tooltip("Botón [X] de la ventana (prefab BotonCerrar). Pulsarlo hace lo mismo que cerrar con un clic afuera.")]
        [SerializeField] private Button closeButton;
        [Tooltip("Ventana obligatoria (la recompensa): un clic afuera no la cierra; la [X] y Escape sí.")]
        [SerializeField] private bool mandatory;
        [Tooltip("Escape hace lo mismo que la [X]. Apagado en las ventanas cuyo script ya atiende Escape (menú de acciones, pausa, Opciones).")]
        [SerializeField] private bool closeWithEscape;

        private static readonly List<ModalDismiss> EscapeOwners = new List<ModalDismiss>();
        private bool _startedOutside;
        private bool _interactable = true;
        private bool _escapeSuspended;

        /// <summary>Se dispara con la [X], con un clic afuera válido o con Escape. Cada ventana engancha aquí su acción.</summary>
        public event Action Dismissed;

        /// <summary>Si alguna ventana abierta se cierra con Escape (la pausa no debe abrirse entonces).</summary>
        public static bool EscapeModalOpen => TopEscapeOwner() != null;

        /// <summary>
        /// La regla del clic afuera: cierra solo si empezó y terminó afuera, y nunca en una ventana obligatoria.
        /// </summary>
        public static bool ShouldDismiss(bool startedOutside, bool endedOutside, bool mandatory)
            => !mandatory && startedOutside && endedOutside;

        /// <summary>Hace lo que Escape hace en la ventana abierta de más arriba; false si no hay ninguna.</summary>
        public static bool TryEscape()
        {
            ModalDismiss top = TopEscapeOwner();
            if (top == null) return false;
            top.Dismiss();
            return true;
        }

        /// <summary>La ventana abierta de más arriba que se cierra con Escape y no está suspendida.</summary>
        private static ModalDismiss TopEscapeOwner()
        {
            for (int i = EscapeOwners.Count - 1; i >= 0; i--)
                if (!EscapeOwners[i]._escapeSuspended) return EscapeOwners[i];
            return null;
        }

        /// <summary>
        /// Si se puede cerrar ahora. Apagado, la [X] se ve gris (<see cref="CombatButtonFx"/>) y la [X], el clic afuera y
        /// Escape no hacen nada. Cada ventana lo iguala al estado de su botón principal.
        /// </summary>
        public bool Interactable
        {
            get => _interactable;
            set
            {
                _interactable = value;
                if (closeButton != null) closeButton.interactable = value;
            }
        }

        /// <summary>
        /// Mientras es true, la ventana (que sigue abierta) no cuenta para Escape: la oferta escondida deja que Escape
        /// abra la pausa.
        /// </summary>
        public bool EscapeSuspended
        {
            get => _escapeSuspended;
            set => _escapeSuspended = value;
        }

        /// <summary>Cierra la ventana como lo haría la [X]; no hace nada si <see cref="Interactable"/> está apagado.</summary>
        public void Dismiss()
        {
            if (_interactable) Dismissed?.Invoke();
        }

        private void OnEnable()
        {
            if (closeButton != null)
            {
                closeButton.interactable = _interactable;
                closeButton.onClick.AddListener(Dismiss);
            }
            if (closeWithEscape) EscapeOwners.Add(this);
        }

        private void OnDisable()
        {
            if (closeButton != null) closeButton.onClick.RemoveListener(Dismiss);
            EscapeOwners.Remove(this);
            _startedOutside = false;
            _escapeSuspended = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _startedOutside = IsOutside(eventData.pointerPressRaycast.gameObject);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            bool started = _startedOutside;
            _startedOutside = false;
            if (ShouldDismiss(started, IsOutside(eventData.pointerCurrentRaycast.gameObject), mandatory)) Dismiss();
        }

        /// <summary>Afuera = el clic cayó directamente en el velo y no en un hijo (el panel).</summary>
        private bool IsOutside(GameObject hit) => hit == gameObject;
    }
}
