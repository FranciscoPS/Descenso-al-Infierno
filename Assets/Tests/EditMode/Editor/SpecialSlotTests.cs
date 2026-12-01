using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Casillas especiales: se reparten una sola vez antes de la ronda 1 y nunca más (la regresión
    /// del +2 infinito), su efecto se consume una vez al entrar, y Restauración cura con sobrecuración.
    /// </summary>
    public class SpecialSlotTests
    {
        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        private static SlotEffectDefinition Potencia() => new SlotEffectDefinition(
            "potencia_test", "Potencia", Color.magenta, new DiceSpec(1, 2),
            new CombatEffectDefinition(CombatEffectKind.NextRollBonus, EffectAmountMode.Fixed, 2));

        private static SlotEffectDefinition Restauracion() => new SlotEffectDefinition(
            "restauracion_test", "Restauración", Color.green, new DiceSpec(1, 6),
            new CombatEffectDefinition(CombatEffectKind.Heal, EffectAmountMode.RollTotal));

        [Test]
        public void SlotEffects_SpawnOnceBeforeRoundOneAndNeverAgain()
        {
            // Arrange
            var board = new SlotBoard();
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss(), spatial: board);
            Assert.That(board.SpawnCallCount, Is.EqualTo(1));

            // Act
            for (int i = 0; i < 3; i++) PlayRound(session);

            // Assert
            Assert.That(session.Round, Is.EqualTo(4));
            Assert.That(board.SpawnCallCount, Is.EqualTo(1), "Ninguna ronda posterior vuelve a repartir casillas.");
        }

        [Test]
        public void PotenciaSlot_GrantsPlusTwoOnceWhenEnteredByMovement()
        {
            // Arrange
            var board = new SlotBoard();
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss(), spatial: board);
            HeroCombatantState hero = session.CurrentHero;
            board.Place(hero, Potencia());

            // Act: moverse a la casilla
            Succeeds(session.Execute(new MoveCommand()), "Mover");
            Succeeds(session.CompleteMovement(), "Completar movimiento");

            // Assert: el bono queda pendiente y entra en la siguiente tirada
            Assert.That(hero.NextRollBonus, Is.EqualTo(2));
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            DiceRoll roll = session.PendingRoll.Roll;
            Assert.That(roll.Modifiers.Count, Is.EqualTo(1));
            Assert.That(roll.Modifiers[0].Value, Is.EqualTo(2));
            Assert.That(roll.Total, Is.EqualTo(30), "(1d6 mínimo + 2 de la casilla) × 10.");
            int bossHealth = session.Boss.Health;
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada");
            Assert.That(session.Boss.Health, Is.EqualTo(bossHealth - 30));
            Assert.That(hero.NextRollBonus, Is.EqualTo(0), "El bono se gasta con la tirada.");
            AcceptRewards(session);
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");

            // Nadie empieza un turno posterior con un bono que no pisó.
            for (int round = 0; round < 2; round++)
            {
                while (session.Phase == CombatPhase.PlayerAction)
                {
                    Assert.That(session.CurrentHero.NextRollBonus, Is.EqualTo(0),
                        session.CurrentHero.Id + " empezó su turno con un bono de casilla sin haberla pisado.");
                    AttackAndEndTurn(session);
                }

                RunBossTurn(session);
            }
        }

        [Test]
        public void RestauracionSlot_HealsRollTotalAndAllowsOverheal()
        {
            // Arrange
            var board = new SlotBoard();
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss(), spatial: board);
            HeroCombatantState hero = session.CurrentHero;
            board.Place(hero, Restauracion());

            // Act
            Succeeds(session.Execute(new MoveCommand()), "Mover");
            Succeeds(session.CompleteMovement(), "Completar movimiento");

            // Assert: 1d6 mínimo (1) × 10 sobre la vida completa
            Assert.That(hero.Health, Is.EqualTo(DefaultHeroHealth + 10));
            Assert.That(hero.MaxHealth, Is.EqualTo(DefaultHeroHealth));
        }

        // El latido de las casillas especiales: una respiración lenta, apagada al empezar el ciclo, arriba a la mitad,
        // y la misma fase cada período (todas las casillas leen el mismo reloj).
        [TestCase(0f, 0f)]
        [TestCase(2.25f, 1f)]
        [TestCase(1.125f, 0.5f)]
        [TestCase(4.5f, 0f)]
        public void LatidoEn_PeriodOfFourAndAHalf_BreathesFromOffToFullAndBack(float time, float expected)
        {
            // Act
            float wave = BoardSlot.LatidoEn(time, 4.5f);

            // Assert
            Assert.That(wave, Is.EqualTo(expected).Within(1e-4f));
        }

        [Test]
        public void LatidoEn_OnePeriodLater_RepeatsTheSamePhase()
        {
            // Act
            float now = BoardSlot.LatidoEn(1.7f, 4.5f);
            float later = BoardSlot.LatidoEn(1.7f + 4.5f * 3f, 4.5f);

            // Assert
            Assert.That(later, Is.EqualTo(now).Within(1e-4f));
        }
    }
}
