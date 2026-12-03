using DescensoCartas3D.Combat;
using DescensoCartas3D.Menus;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Escape abre y cierra la pausa (no hay botón). Primero cierra Opciones, y nunca pausa mientras el combate usa
    /// Escape para otra cosa (detalle de carta, carta en la mano, elección de héroe de un objeto) ni con la derrota o
    /// la victoria en pantalla. En la reacción al golpe del Juez (DAI-37) solo la elección de héroe usa Escape: sin nada
    /// que elegir, Escape queda libre para la pausa o para la ventana de confirmación, si está abierta.
    /// </summary>
    public class MenuEscapeKeyTests
    {
        private CombatCatalog _catalog;

        [TearDown]
        public void TearDown()
        {
            if (_catalog != null) UnityEngine.Object.DestroyImmediate(_catalog);
            _catalog = null;
        }

        /// <summary>
        /// Una partida con la reacción abierta: Juicio Encadenado (12 × 10 = 120 de daño) sobre dos héroes encadenados de
        /// 90 PV y ese objeto en la mano. El Fragmento de luz salvaría a cualquiera de los dos, así que usarlo pide elegir
        /// héroe; el veneno baja el golpe a los dos y pide confirmación.
        /// </summary>
        private CombatSession ReactionOnTwoHeroes(CombatItemKind item = CombatItemKind.LightFragment)
        {
            const int doomedHealth = 90;
            _catalog = CombatCatalog.CreateRuntimeDefaults();
            // Intervalo 1: el primer turno del Juez abre con el golpe cargado, que cae sobre los encadenados.
            CombatSession session = Start(_catalog, DefaultParty(), HittingBoss(chargedStrikeInterval: 1), physicalBossRolls: true);
            PlayHeroTurns(session);
            for (int i = 0; i < 2; i++)
            {
                session.Heroes[i].Chain();
                session.Heroes[i].SetHealth(doomedHealth);
            }
            SetHand(session, item);
            ThrowJudge(session, 4, 4, 4);
            Assert.That(session.TryOpenBossReaction(), Is.True, "El objeto salvaría a cualquiera de los dos.");
            return session;
        }

        [Test]
        public void NothingOpen_OpensThePause()
        {
            // Act
            EscapeAction action = MenuEscapeKey.Decide(optionsOpen: false, hasPause: true, pauseOpen: false, blocked: false, combatUsesEscape: false);

            // Assert
            Assert.That(action, Is.EqualTo(EscapeAction.OpenPause));
        }

        [Test]
        public void PauseOpen_ClosesThePause()
        {
            // Act
            EscapeAction action = MenuEscapeKey.Decide(optionsOpen: false, hasPause: true, pauseOpen: true, blocked: false, combatUsesEscape: false);

            // Assert
            Assert.That(action, Is.EqualTo(EscapeAction.ClosePause));
        }

        [Test]
        public void OptionsOpenOverThePause_ClosesOnlyOptions()
        {
            // Act
            EscapeAction action = MenuEscapeKey.Decide(optionsOpen: true, hasPause: true, pauseOpen: true, blocked: false, combatUsesEscape: false);

            // Assert
            Assert.That(action, Is.EqualTo(EscapeAction.CloseOptions));
        }

        [Test]
        public void CombatUsesEscape_DoesNotPause()
        {
            // Act: detalle de carta abierto, carta sostenida o eligiendo héroe para un objeto.
            EscapeAction action = MenuEscapeKey.Decide(optionsOpen: false, hasPause: true, pauseOpen: false, blocked: false, combatUsesEscape: true);

            // Assert
            Assert.That(action, Is.EqualTo(EscapeAction.None));
        }

        [Test]
        public void EndScreenShown_DoesNotPause()
        {
            // Act: derrota o victoria en pantalla.
            EscapeAction action = MenuEscapeKey.Decide(optionsOpen: false, hasPause: true, pauseOpen: false, blocked: true, combatUsesEscape: false);

            // Assert
            Assert.That(action, Is.EqualTo(EscapeAction.None));
        }

        [Test]
        public void MainMenuWithOptionsOpen_ClosesOptions()
        {
            // Act: en el menú principal no hay pausa.
            EscapeAction action = MenuEscapeKey.Decide(optionsOpen: true, hasPause: false, pauseOpen: false, blocked: false, combatUsesEscape: false);

            // Assert
            Assert.That(action, Is.EqualTo(EscapeAction.CloseOptions));
        }

        [Test]
        public void MainMenuWithNothingOpen_DoesNothing()
        {
            // Act
            EscapeAction action = MenuEscapeKey.Decide(optionsOpen: false, hasPause: false, pauseOpen: false, blocked: false, combatUsesEscape: false);

            // Assert
            Assert.That(action, Is.EqualTo(EscapeAction.None));
        }

        // ------------------------------------------------------------------ qué usa Escape en la partida (DAI-37)

        [Test]
        public void NoSession_LeavesEscapeFree()
        {
            // Act: antes de empezar el combate no hay partida.
            bool usesEscape = MenuEscapeKey.SessionUsesEscape(null);

            // Assert
            Assert.That(usesEscape, Is.False);
        }

        [Test]
        public void ReactionOpenWithoutAChoice_LeavesEscapeFree()
        {
            // Arrange
            CombatSession session = ReactionOnTwoHeroes();

            // Act
            bool usesEscape = MenuEscapeKey.SessionUsesEscape(session);

            // Assert: Escape abre la pausa y el golpe sigue esperando
            Assert.That(usesEscape, Is.False);
            Assert.That(session.Reaction, Is.Not.Null);
        }

        [Test]
        public void ReactionWaitingForAHero_UsesEscape()
        {
            // Arrange: el Fragmento de luz espera a que se elija a uno de los dos
            CombatSession session = ReactionOnTwoHeroes();
            Succeeds(session.UseReactionItem(CombatItemKind.LightFragment), "Usar el Fragmento de luz");
            Assert.That(session.Reaction.AwaitingHeroFor, Is.EqualTo(CombatItemKind.LightFragment));

            // Act
            bool usesEscape = MenuEscapeKey.SessionUsesEscape(session);

            // Assert
            Assert.That(usesEscape, Is.True);
        }

        [Test]
        public void ReactionWaitingForAConfirmation_LeavesEscapeToTheWindow()
        {
            // Arrange: la ventana «¿Usar este objeto?» está abierta. Escape la cierra como su [X] (ModalDismiss), y eso solo
            // pasa si la partida no dice que Escape es suyo.
            CombatSession session = ReactionOnTwoHeroes(CombatItemKind.Poison);
            Succeeds(session.UseReactionItem(CombatItemKind.Poison), "Usar el veneno");
            Assert.That(session.Reaction.AwaitingConfirmationFor, Is.EqualTo(CombatItemKind.Poison));

            // Act
            bool usesEscape = MenuEscapeKey.SessionUsesEscape(session);

            // Assert
            Assert.That(usesEscape, Is.False);
        }

        [Test]
        public void ReactionChoiceCancelled_LeavesEscapeFree()
        {
            // Arrange: se empezó a elegir héroe y se canceló
            CombatSession session = ReactionOnTwoHeroes();
            Succeeds(session.UseReactionItem(CombatItemKind.LightFragment), "Usar el Fragmento de luz");
            Succeeds(session.CancelReactionItem(), "Cancelar la elección");

            // Act
            bool usesEscape = MenuEscapeKey.SessionUsesEscape(session);

            // Assert: cancelar no acepta el golpe
            Assert.That(usesEscape, Is.False);
            Assert.That(session.Reaction, Is.Not.Null);
        }

        [Test]
        public void ChoosingAHeroInTheTurn_UsesEscape()
        {
            // Arrange: el mismo objeto usado en el turno de un héroe (lo que Escape ya cancelaba)
            _catalog = CombatCatalog.CreateRuntimeDefaults();
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            SetHand(session, CombatItemKind.LightFragment);
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.LightFragment)), "Usar el Fragmento de luz");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.ItemTargeting));

            // Act
            bool usesEscape = MenuEscapeKey.SessionUsesEscape(session);

            // Assert
            Assert.That(usesEscape, Is.True);
        }
    }
}
