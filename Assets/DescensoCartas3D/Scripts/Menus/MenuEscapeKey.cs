using DescensoCartas3D.Combat;
using UnityEngine;

namespace DescensoCartas3D.Menus
{
    /// <summary>Lo que hace una pulsación de Escape.</summary>
    public enum EscapeAction
    {
        /// <summary>Nada: no hay pausa en la escena, otro sistema usa Escape o hay una pantalla de fin abierta.</summary>
        None,
        /// <summary>Cerrar Opciones (vuelve a la pantalla de debajo).</summary>
        CloseOptions,
        /// <summary>Cerrar la pausa y seguir jugando.</summary>
        ClosePause,
        /// <summary>Abrir la pausa.</summary>
        OpenPause
    }

    /// <summary>
    /// La tecla Escape de los menús: abre la pausa y la vuelve a cerrar (no hay botón de pausa). Si Opciones está
    /// abierto, Escape lo cierra primero y deja la pausa como estaba.
    /// <para>Antes de pausar respeta los usos que Escape ya tenía en el combate: cerrar el detalle de una carta,
    /// soltar la carta que se sostiene (al colocarla o al moverla) y cancelar la elección de héroe de un objeto, también
    /// la de un objeto usado en la reacción al golpe del Juez (DAI-37). En esos casos Escape hace eso y no pausa. Con la
    /// reacción abierta y nada que elegir, Escape abre la pausa: nunca acepta el golpe. Con la derrota, la victoria o el
    /// menú principal en pantalla no hace nada (salvo cerrar Opciones).</para>
    /// <para>Va en un objeto siempre activo (el canvas de la escena) y corre antes que el resto de scripts, para
    /// decidir con el estado de antes de la pulsación. La decisión es <see cref="Decide"/>, probada en EditMode.</para>
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [DisallowMultipleComponent]
    public sealed class MenuEscapeKey : MonoBehaviour
    {
        [Tooltip("La pausa que Escape abre y cierra (vacío en el menú principal: ahí Escape solo cierra Opciones).")]
        [SerializeField] private MenuScreen pauseMenu;
        [Tooltip("El panel de Opciones: si está abierto, Escape lo cierra primero.")]
        [SerializeField] private OptionsPanel options;
        [Tooltip("Pantallas que, abiertas, dejan Escape sin efecto (la derrota, la victoria y el menú principal encima de la mesa); Opciones se sigue cerrando.")]
        [SerializeField] private MenuScreen[] blockers = new MenuScreen[0];

        private bool _searched;
        private CombatController _controller;
        private CombatActionMenuUI _actionMenu;
        private TableInteractionController _table;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Press();
        }

        /// <summary>Hace lo que corresponde a una pulsación de Escape ahora mismo y lo devuelve.</summary>
        public EscapeAction Press()
        {
            bool blocked = false;
            foreach (MenuScreen blocker in blockers)
                if (blocker != null && blocker.isActiveAndEnabled) blocked = true;
            EscapeAction action = Decide(options != null && options.IsOpen, pauseMenu != null,
                pauseMenu != null && pauseMenu.IsOpen, blocked, CombatUsesEscape());
            // Una ventana con [X] (Puerta de Baldur, confirmación, recompensa) usa Escape como su [X], salvo con una
            // pantalla de fin abierta o si el combate ya usa Escape para otra cosa (carta sostenida, detalle, elegir héroe).
            if (action == EscapeAction.None && !blocked && !CombatUsesEscapeOutsideModals()) ModalDismiss.TryEscape();
            switch (action)
            {
                case EscapeAction.CloseOptions:
                    options.Close();
                    break;
                case EscapeAction.ClosePause:
                    pauseMenu.Resume();
                    break;
                case EscapeAction.OpenPause:
                    pauseMenu.Open();
                    break;
            }
            return action;
        }

        /// <summary>
        /// La regla de Escape: primero cierra Opciones; si no, cierra la pausa; si no, la abre, salvo que no haya
        /// pausa, que una pantalla de fin esté abierta o que el combate use Escape para otra cosa.
        /// </summary>
        public static EscapeAction Decide(bool optionsOpen, bool hasPause, bool pauseOpen, bool blocked, bool combatUsesEscape)
        {
            if (optionsOpen) return EscapeAction.CloseOptions;
            if (!hasPause) return EscapeAction.None;
            if (pauseOpen) return EscapeAction.ClosePause;
            if (blocked || combatUsesEscape) return EscapeAction.None;
            return EscapeAction.OpenPause;
        }

        /// <summary>Si el combate tiene abierto algo que Escape cierra o cancela (ventanas con [X] incluidas).</summary>
        private bool CombatUsesEscape() => ModalDismiss.EscapeModalOpen || CombatUsesEscapeOutsideModals();

        /// <summary>Los usos de Escape que no son una ventana con [X]: carta sostenida, detalle abierto, elegir héroe.</summary>
        private bool CombatUsesEscapeOutsideModals()
        {
            if (!_searched)
            {
                _searched = true;
                _controller = FindAnyObjectByType<CombatController>();
                _actionMenu = FindAnyObjectByType<CombatActionMenuUI>();
                _table = FindAnyObjectByType<TableInteractionController>();
            }
            if (_table != null && _table.IsHoldingCard) return true;
            if (_actionMenu != null && _actionMenu.IsDetailOpen) return true;
            return SessionUsesEscape(_controller != null ? _controller.Session : null);
        }

        /// <summary>
        /// Si la partida espera que se elija el héroe de un objeto, que es lo que Escape cancela: en tu turno, o en la
        /// reacción al golpe del Juez (DAI-37). Con la reacción abierta y ninguna elección pendiente, Escape queda libre.
        /// </summary>
        internal static bool SessionUsesEscape(CombatSession session)
        {
            if (session == null) return false;
            return session.Phase == CombatPhase.ItemTargeting
                   || (session.Reaction != null && session.Reaction.AwaitingHeroFor.HasValue);
        }
    }
}
