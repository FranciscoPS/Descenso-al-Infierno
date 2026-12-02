using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// El ciclo del jefe: cadenas en el turno anterior al golpe cargado, golpe en el turno del
    /// intervalo, el encadenado no se mueve; y la fase 2 del Juez al 50 % (3d8, dos cadenas en el
    /// acto y el golpe cargado en su siguiente turno, DAI-45).
    /// </summary>
    public class BossCycleTests
    {
        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        [Test]
        public void ChargedStrikeCycle_ChainsOnTurnTwoAndStrikesOnTurnThree()
        {
            // Arrange
            BossDefinition boss = PassiveBoss(health: 10000, chargedStrikeInterval: 3, chainTargets: 1);
            CombatSession session = Start(_catalog, DefaultParty(), boss);

            // Ronda 1: sin cadenas.
            PlayHeroTurns(session);
            Assert.That(session.Boss.TurnsTaken, Is.EqualTo(1));
            Assert.That(session.Boss.IsChainTurn, Is.False);
            RunBossTurn(session);
            Assert.That(CountChained(session), Is.EqualTo(0));

            // Ronda 2: el jefe cierra su turno encadenando a un pecador.
            PlayHeroTurns(session);
            Assert.That(session.Boss.TurnsTaken, Is.EqualTo(2));
            Assert.That(session.Boss.IsChainTurn, Is.True);
            Assert.That(session.Boss.TurnsUntilStrike, Is.EqualTo(1));
            RunBossTurn(session);
            Assert.That(CountChained(session), Is.EqualTo(1));
            HeroCombatantState victim = session.Heroes.First(h => h.IsChained);

            // Ronda 3: el encadenado no puede moverse, los demás sí.
            while (session.Phase == CombatPhase.PlayerAction)
            {
                HeroCombatantState acting = session.CurrentHero;
                if (acting == victim)
                {
                    Assert.That(session.CanCurrentHeroMove, Is.False);
                    Assert.That(session.Execute(new MoveCommand()).Succeeded, Is.False);
                    Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
                }
                else
                {
                    Assert.That(session.CanCurrentHeroMove, Is.True);
                }

                AttackAndEndTurn(session);
            }

            Assert.That(session.Boss.IsStrikeTurn, Is.True);
            Assert.That(session.Boss.TurnsUntilStrike, Is.EqualTo(0));
            int healthBeforeStrike = victim.Health;

            // Act: el turno del golpe cargado
            RunBossTurn(session);

            // Assert
            Assert.That(victim.IsChained, Is.False, "El golpe rompe las cadenas.");
            Assert.That(CountChained(session), Is.EqualTo(0));
            Assert.That(victim.Health, Is.LessThan(healthBeforeStrike));
        }

        [Test]
        public void SecondPhase_AtHalfHealthRollsThreeD8ChainsTwoAtOnceAndStrikesOnTheJudgesNextTurn()
        {
            // Arrange: El Juez del catálogo (1000 PV, 2d8, intervalo 3) y un héroe que le quita 600 de un golpe (1d60 × 10).
            BossDefinition juez = _catalog.Boss;
            Assert.That(juez.Phases.Count, Is.GreaterThanOrEqualTo(1), "El catálogo por defecto define la fase Veredicto final.");
            List<HeroCombatantState> party = Party(
                Hero("golpeador", 3, 200, new DiceSpec(1, 60)),
                Hero("h1", 2, 200),
                Hero("h2", 1, 200));
            // Solo la primera tirada sale alta (60); todo lo demás cae al mínimo.
            CombatSession session = Start(_catalog, party, juez, random: new SequenceRandom(60));
            Assert.That(session.Boss.PhaseIndex, Is.EqualTo(-1));
            Assert.That(session.Boss.AttackDice.Count, Is.EqualTo(2));
            Assert.That(session.Boss.ChainTargets, Is.EqualTo(1));

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada");
            AcceptRewards(session); // cruza los umbrales de recompensa de camino al 40 %

            // Assert: la fase cambia en cuanto la vida cruza el umbral
            Assert.That(session.Boss.Health, Is.EqualTo(400));
            Assert.That(session.Boss.PhaseIndex, Is.EqualTo(0));
            Assert.That(session.Boss.AttackDice.Count, Is.EqualTo(3));
            Assert.That(session.Boss.AttackDice.Sides, Is.EqualTo(8));
            Assert.That(session.Boss.ChainTargets, Is.EqualTo(2));

            // DAI-45: al terminar ese turno ata a dos pecadores en el acto (el tablero vacío no deja golpe al suelo)...
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn), "Las cadenas van entre dos turnos de héroe.");
            RunBossTurn(session); // solo las cadenas; después sigue la ronda
            Assert.That(CountChained(session), Is.EqualTo(2));
            Assert.That(session.CurrentHero, Is.SameAs(party[1]));

            // ...y su primer turno abre con el Juicio Encadenado sobre los dos, que rompe las cadenas.
            PlayHeroTurns(session);
            Assert.That(session.Boss.TurnsTaken, Is.EqualTo(1));
            Assert.That(session.Boss.IsStrikeTurn, Is.True);
            Succeeds(session.PrepareNextBossAction(), "Primera acción del turno 1");
            Assert.That(session.PendingBossAction.Kind, Is.EqualTo(BossActionKind.ChargedStrike));
            Assert.That(session.PendingBossAction.Targets.Count, Is.EqualTo(2));
            RunBossTurn(session);
            Assert.That(CountChained(session), Is.EqualTo(0));
        }
    }
}
