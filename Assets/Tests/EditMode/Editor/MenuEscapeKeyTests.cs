using DescensoCartas3D.Menus;
using NUnit.Framework;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Escape abre y cierra la pausa (no hay botón). Primero cierra Opciones, y nunca pausa mientras el combate usa
    /// Escape para otra cosa (detalle de carta, carta en la mano, elección de héroe de un objeto) ni con la derrota o
    /// la victoria en pantalla.
    /// </summary>
    public class MenuEscapeKeyTests
    {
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
    }
}
