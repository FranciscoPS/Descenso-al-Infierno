using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Habilidades del catálogo: Pacto Arcano (El Mago) se inflige daño verdadero, da +6 al próximo
    /// ataque y entra en cooldown 2 al aceptar la tirada; Muralla de Piedra (El Golem) concede la tirada
    /// como escudo. Cooldown 2: el siguiente turno propio sigue bloqueado y el posterior ya no.
    /// </summary>
    public class HeroAbilityTests
    {
        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        private CombatSession StartWithMagoFirst(out HeroCombatantState mago)
        {
            HeroDefinition definition = _catalog.ResolveHero("Carta_1");
            Assert.That(definition, Is.Not.Null, "Carta_1 (El Mago) debe existir en el catálogo por defecto.");
            Assert.That(definition.Ability, Is.Not.Null);
            List<HeroCombatantState> party = Party(definition, Hero("h1", 2), Hero("h2", 1)); // El Mago: velocidad 3
            CombatSession session = Start(_catalog, party, PassiveBoss());
            mago = party[0];
            Assert.That(session.CurrentHero, Is.SameAs(mago));
            return session;
        }

        [Test]
        public void PactoArcano_HurtsSelfGrantsAttackBonusAndStartsCooldownOnAccept()
        {
            // Arrange
            CombatSession session = StartWithMagoFirst(out HeroCombatantState mago);
            int maxHealth = mago.MaxHealth;
            Assert.That(session.CanBeginHeroAbility(out _), Is.True);

            // Act
            Succeeds(session.Execute(new AbilityCommand()), "Habilidad");
            Assert.That(session.PendingRoll, Is.Not.Null);
            Assert.That(mago.AbilityCooldownRemaining, Is.EqualTo(0), "El cooldown empieza al aceptar la tirada, no al lanzarla.");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada"); // 1d6 mínimo = 1, por el multiplicador: 10 de daño verdadero

            // Assert
            Assert.That(mago.Health, Is.EqualTo(maxHealth - 10));
            Assert.That(mago.NextAttackBonus, Is.EqualTo(6));
            Assert.That(mago.AbilityCooldownRemaining, Is.EqualTo(2));
            Assert.That(session.CanBeginHeroAbility(out string reason), Is.False);
            Assert.That(reason, Is.Not.Empty);
        }

        [Test]
        public void AbilityCooldown_BlocksTheNextOwnTurnAndClearsTheOneAfter()
        {
            // Arrange: El Mago usa la habilidad en la ronda 1.
            CombatSession session = StartWithMagoFirst(out HeroCombatantState mago);
            Succeeds(session.Execute(new AbilityCommand()), "Habilidad");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada");
            AcceptRewards(session);
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");
            PlayHeroTurns(session);
            RunBossTurn(session);

            // Ronda 2: sigue bloqueada y el +6 entra en el ataque básico.
            Assert.That(session.Round, Is.EqualTo(2));
            Assert.That(session.CurrentHero, Is.SameAs(mago));
            Assert.That(mago.AbilityCooldownRemaining, Is.EqualTo(1));
            Assert.That(session.CanBeginHeroAbility(out string reason), Is.False);
            StringAssert.Contains("1", reason);

            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            DiceRoll roll = session.PendingRoll.Roll;
            Assert.That(roll.Modifiers.Any(modifier => modifier.Value == 6), Is.True, "El ataque no incorporó el +6 de Pacto Arcano.");
            Assert.That(roll.Total, Is.EqualTo((1 + 6) * 10), "(1d10 mínimo + 6) × 10: el +6 no cambia de valor y se multiplica dentro de la tirada.");
            int bossHealth = session.Boss.Health;
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada");
            Assert.That(session.Boss.Health, Is.EqualTo(bossHealth - 70));
            Assert.That(mago.NextAttackBonus, Is.EqualTo(0), "El bono se gasta con un ataque.");
            AcceptRewards(session);
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");
            PlayHeroTurns(session);
            RunBossTurn(session);

            // Ronda 3: disponible de nuevo.
            Assert.That(session.Round, Is.EqualTo(3));
            Assert.That(session.CurrentHero, Is.SameAs(mago));
            Assert.That(mago.AbilityCooldownRemaining, Is.EqualTo(0));
            Assert.That(session.CanBeginHeroAbility(out _), Is.True);
        }

        [Test]
        public void MurallaDePiedra_GrantsRollTotalAsShieldToSelf()
        {
            // Arrange: El Golem (velocidad 1) actúa después de dos héroes de prueba.
            HeroDefinition golem = _catalog.ResolveHero("Carta_3");
            Assert.That(golem, Is.Not.Null, "Carta_3 (El Golem) debe existir en el catálogo por defecto.");
            List<HeroCombatantState> party = Party(golem, Hero("h1", 3), Hero("h2", 2));
            CombatSession session = Start(_catalog, party, PassiveBoss());
            AttackAndEndTurn(session);
            AttackAndEndTurn(session);
            Assert.That(session.CurrentHero, Is.SameAs(party[0]));

            // Act
            Succeeds(session.Execute(new AbilityCommand()), "Habilidad");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada"); // 1d6 mínimo = 1, por el multiplicador: 10

            // Assert: en un tablero vacío no hay aliado detrás, así que solo se escuda él
            Assert.That(party[0].Shield, Is.EqualTo(10));
            Assert.That(party[0].AbilityCooldownRemaining, Is.EqualTo(2));
        }
    }
}
