using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// El ritmo del turno: se puede terminar sin actuar; "Turno extra" hace que el mismo héroe juegue otro turno
    /// (vuelven la acción y el movimiento, la recarga avanza) sin cambiar el orden; Ofrenda cura también al Ahorcado.
    /// </summary>
    public class TurnFlowTests
    {
        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = CombatCatalog.CreateRuntimeDefaults();
            KeepStartingItems(_catalog, CombatItemKind.ExtraTurn, CombatItemKind.Poison, CombatItemKind.LightFragment);
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        [Test]
        public void EndTurn_WithoutActing_PassesToTheNextHero()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState first = session.CurrentHero;

            // Act
            CombatCommandResult result = session.Execute(new EndTurnCommand());

            // Assert
            Succeeds(result, "Terminar el turno sin actuar");
            Assert.That(session.CurrentHero, Is.Not.SameAs(first));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
        }

        [Test]
        public void ExtraTurn_NeedsNoHero_ItWaitsForConfirmation()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());

            // Act
            CombatCommandResult result = session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn));

            // Assert
            Succeeds(result, "Usar Turno extra");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.PendingItemConfirmation, Is.EqualTo(CombatItemKind.ExtraTurn));
            Assert.That(session.PendingTargetItem, Is.Null);
        }

        [Test]
        public void ExtraTurn_AfterActingAndMoving_GivesTheActionAndMovementBack()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            Succeeds(session.Execute(new MoveCommand()), "Mover");
            Succeeds(session.CompleteMovement(), "Completar el movimiento");
            Succeeds(session.Execute(new BasicAttackCommand()), "Atacar");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar la tirada");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PostAction));

            // Act
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn)), "Usar Turno extra");
            Succeeds(session.ConfirmItemUse(), "Confirmar Turno extra");

            // Assert
            Assert.That(session.CurrentHero, Is.SameAs(hero));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.CanBeginBasicAttack(out _), Is.True);
            Assert.That(session.CanCurrentHeroMove, Is.True);
            Assert.That(session.GetItemUses(CombatItemKind.ExtraTurn), Is.EqualTo(0));
        }

        [Test]
        public void ExtraTurn_AdvancesTheAbilityRecharge()
        {
            // Arrange: El Mago (velocidad 3) usa Pacto Arcano, recarga 2.
            HeroDefinition mago = _catalog.ResolveHero("Carta_1");
            CombatSession session = Start(_catalog, Party(mago, Hero("h1", 2), Hero("h2", 1)), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            Succeeds(session.Execute(new AbilityCommand()), "Pacto Arcano");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar la tirada");
            Assert.That(hero.AbilityCooldownRemaining, Is.EqualTo(2));

            // Act
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn)), "Usar Turno extra");
            Succeeds(session.ConfirmItemUse(), "Confirmar Turno extra");

            // Assert
            Assert.That(hero.AbilityCooldownRemaining, Is.EqualTo(1));
        }

        [Test]
        public void ExtraTurn_KeepsTheTurnOrder()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState first = session.CurrentHero;
            HeroCombatantState second = session.Heroes[1];

            // Act
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn)), "Usar Turno extra");
            Succeeds(session.ConfirmItemUse(), "Confirmar Turno extra");
            HeroCombatantState extra = session.CurrentHero;
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar el turno extra");

            // Assert
            Assert.That(extra, Is.SameAs(first));
            Assert.That(session.CurrentHero, Is.SameAs(second));
        }

        [Test]
        public void Ofrenda_HealsTheAhorcadoEvenWithNobodyBeside()
        {
            // Arrange: El Ahorcado (velocidad 2) actúa primero; en un tablero vacío no tiene a nadie al lado.
            HeroDefinition ahorcado = _catalog.ResolveHero("Carta_2");
            CombatSession session = Start(_catalog, Party(ahorcado, Hero("h1", 1), Hero("h2", 0)), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            Assert.That(session.CanBeginHeroAbility(out string reason), Is.True, reason);

            // Act
            Succeeds(session.Execute(new AbilityCommand()), "Ofrenda");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar la tirada");

            // Assert: la curación puede pasar del máximo.
            Assert.That(hero.Health, Is.GreaterThan(hero.MaxHealth));
        }
    }
}
