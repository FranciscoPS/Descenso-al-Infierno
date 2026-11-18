using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Habilidades del catálogo: Rabia Temeraria (Filippo) se inflige daño verdadero, da +6 al próximo
    /// ataque y entra en cooldown 2 al aceptar la tirada; Escudo Divino (Nicolás) concede la tirada
    /// como escudo. Cooldown 2: el siguiente turno propio sigue bloqueado y el posterior ya no.
    /// </summary>
    public class HeroAbilityTests
    {
        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        private CombatSession StartWithFilippoFirst(out HeroCombatantState filippo)
        {
            HeroDefinition definition = _catalog.ResolveHero("Carta_1");
            Assert.That(definition, Is.Not.Null, "Carta_1 (Filippo) debe existir en el catálogo por defecto.");
            Assert.That(definition.Ability, Is.Not.Null);
            List<HeroCombatantState> party = Party(definition, Hero("h1", 2), Hero("h2", 1)); // Filippo: velocidad 3
            CombatSession session = Start(_catalog, party, PassiveBoss());
            filippo = party[0];
            Assert.That(session.CurrentHero, Is.SameAs(filippo));
            return session;
        }

        [Test]
        public void RabiaTemeraria_HurtsSelfGrantsAttackBonusAndStartsCooldownOnAccept()
        {
            // Arrange
            CombatSession session = StartWithFilippoFirst(out HeroCombatantState filippo);
            int maxHealth = filippo.MaxHealth;
            Assert.That(session.CanBeginHeroAbility(out _), Is.True);

            // Act
            Succeeds(session.Execute(new AbilityCommand()), "Habilidad");
            Assert.That(session.PendingRoll, Is.Not.Null);
            Assert.That(filippo.AbilityCooldownRemaining, Is.EqualTo(0), "El cooldown empieza al aceptar la tirada, no al lanzarla.");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada"); // 1d6 mínimo = 1 de daño verdadero

            // Assert
            Assert.That(filippo.Health, Is.EqualTo(maxHealth - 1));
            Assert.That(filippo.NextAttackBonus, Is.EqualTo(6));
            Assert.That(filippo.AbilityCooldownRemaining, Is.EqualTo(2));
            Assert.That(session.CanBeginHeroAbility(out string reason), Is.False);
            Assert.That(reason, Is.Not.Empty);
        }

        [Test]
        public void AbilityCooldown_BlocksTheNextOwnTurnAndClearsTheOneAfter()
        {
            // Arrange: Filippo usa la habilidad en la ronda 1.
            CombatSession session = StartWithFilippoFirst(out HeroCombatantState filippo);
            Succeeds(session.Execute(new AbilityCommand()), "Habilidad");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada");
            AcceptRewards(session);
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");
            PlayHeroTurns(session);
            RunBossTurn(session);

            // Ronda 2: sigue bloqueada y el +6 entra en el ataque básico.
            Assert.That(session.Round, Is.EqualTo(2));
            Assert.That(session.CurrentHero, Is.SameAs(filippo));
            Assert.That(filippo.AbilityCooldownRemaining, Is.EqualTo(1));
            Assert.That(session.CanBeginHeroAbility(out string reason), Is.False);
            StringAssert.Contains("1", reason);

            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            DiceRoll roll = session.PendingRoll.Roll;
            Assert.That(roll.Modifiers.Any(modifier => modifier.Value == 6), Is.True, "El ataque no incorporó el +6 de Rabia Temeraria.");
            Assert.That(roll.Total, Is.EqualTo(1 + 6), "1d10 mínimo + 6.");
            int bossHealth = session.Boss.Health;
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada");
            Assert.That(session.Boss.Health, Is.EqualTo(bossHealth - 7));
            Assert.That(filippo.NextAttackBonus, Is.EqualTo(0), "El bono se gasta con un ataque.");
            AcceptRewards(session);
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");
            PlayHeroTurns(session);
            RunBossTurn(session);

            // Ronda 3: disponible de nuevo.
            Assert.That(session.Round, Is.EqualTo(3));
            Assert.That(session.CurrentHero, Is.SameAs(filippo));
            Assert.That(filippo.AbilityCooldownRemaining, Is.EqualTo(0));
            Assert.That(session.CanBeginHeroAbility(out _), Is.True);
        }

        [Test]
        public void EscudoDivino_GrantsRollTotalAsShieldToSelf()
        {
            // Arrange: Nicolás (velocidad 1) actúa después de dos héroes de prueba.
            HeroDefinition nicolas = _catalog.ResolveHero("Carta_2");
            Assert.That(nicolas, Is.Not.Null, "Carta_2 (Nicolás III) debe existir en el catálogo por defecto.");
            List<HeroCombatantState> party = Party(nicolas, Hero("h1", 3), Hero("h2", 2));
            CombatSession session = Start(_catalog, party, PassiveBoss());
            AttackAndEndTurn(session);
            AttackAndEndTurn(session);
            Assert.That(session.CurrentHero, Is.SameAs(party[0]));

            // Act
            Succeeds(session.Execute(new AbilityCommand()), "Habilidad");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada"); // 1d6 mínimo = 1

            // Assert: en un tablero vacío no hay aliado detrás, así que solo se escuda él
            Assert.That(party[0].Shield, Is.EqualTo(1));
            Assert.That(party[0].AbilityCooldownRemaining, Is.EqualTo(2));
        }
    }
}
