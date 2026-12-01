using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// El ritmo del turno: se puede terminar sin actuar; "Turno extra" da al héroe activo una acción y un movimiento más
    /// en su turno, antes o después de actuar (la recarga avanza, lo que no gaste se pierde al terminar y el orden no
    /// cambia); Ofrenda cura también al Ahorcado.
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
        public void ExtraTurn_BeforeActing_GivesASecondAction()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;

            // Act
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn)), "Usar Turno extra");
            Succeeds(session.ConfirmItemUse(), "Confirmar Turno extra");
            Assert.That(hero.ExtraActions, Is.EqualTo(1), "La acción extra queda pendiente (marca en la placa).");
            Succeeds(session.Execute(new BasicAttackCommand()), "Primer ataque");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar la primera tirada");

            // Assert: vuelve a elegir acción sin terminar el turno; tras la segunda, ya no.
            Assert.That(session.CurrentHero, Is.SameAs(hero));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.CanBeginBasicAttack(out string reason), Is.True, reason);
            Assert.That(hero.ExtraActions, Is.EqualTo(0));
            Succeeds(session.Execute(new BasicAttackCommand()), "Segundo ataque");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar la segunda tirada");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PostAction));
        }

        [Test]
        public void ExtraTurn_BeforeMoving_GivesTwoMoves()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn)), "Usar Turno extra");
            Succeeds(session.ConfirmItemUse(), "Confirmar Turno extra");

            // Act
            Succeeds(session.Execute(new MoveCommand()), "Primer movimiento");
            Succeeds(session.CompleteMovement(), "Completar el primer movimiento");
            bool canMoveAgain = session.CanCurrentHeroMove;
            Succeeds(session.Execute(new MoveCommand()), "Segundo movimiento");
            Succeeds(session.CompleteMovement(), "Completar el segundo movimiento");

            // Assert
            Assert.That(canMoveAgain, Is.True);
            Assert.That(session.CanCurrentHeroMove, Is.False);
        }

        [Test]
        public void ExtraTurn_SecondActionSurvivesARewardOffer()
        {
            // Arrange: con 100 PV, el primer golpe (6 × 10 = 60) cruza umbrales de recompensa del jefe sin matarlo.
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss(health: 100), random: new MaxRandom());
            HeroCombatantState hero = session.CurrentHero;
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn)), "Usar Turno extra");
            Succeeds(session.ConfirmItemUse(), "Confirmar Turno extra");

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar la tirada");
            AcceptRewards(session);

            // Assert
            Assert.That(session.Boss.IsAlive, Is.True);
            Assert.That(session.CurrentHero, Is.SameAs(hero));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.CanBeginBasicAttack(out string reason), Is.True, reason);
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
        public void ExtraTurn_KeepsTheTurnOrder_AndWhatIsNotSpentExpires()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState first = session.CurrentHero;
            HeroCombatantState second = session.Heroes[1];

            // Act
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn)), "Usar Turno extra");
            Succeeds(session.ConfirmItemUse(), "Confirmar Turno extra");
            HeroCombatantState extra = session.CurrentHero;
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar el turno sin gastar nada");

            // Assert
            Assert.That(extra, Is.SameAs(first));
            Assert.That(session.CurrentHero, Is.SameAs(second));
            Assert.That(first.ExtraActions, Is.EqualTo(0));
            Assert.That(first.BonusMoves, Is.EqualTo(0));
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
