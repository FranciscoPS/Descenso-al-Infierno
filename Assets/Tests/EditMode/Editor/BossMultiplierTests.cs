using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Las tiradas del Juez valen un porcentaje más desde su segunda fase y otro mayor desde la última (DAI-28). Es un
    /// porcentaje de su multiplicador, se aplica al final, no se suma al anterior ni baja, y no toca las tiradas de los héroes.
    /// </summary>
    public class BossMultiplierTests
    {
        private const int JudgeHealth = 1000;
        private const int PhaseHealth = 500;
        private const int EventHealth = 300;
        private const int PhasePercent = 20;
        private const int EventPercent = 25;
        private const int Sections = 3;
        private const int PerSection = 5;
        /// <summary>Tres caras que suman 12.</summary>
        private static readonly int[] Faces12 = { 4, 4, 4 };

        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_catalog);

        /// <summary>Un Juez de 3d8 que solo ataca: sus umbrales no golpean el suelo ni encadenan.</summary>
        private static BossDefinition Judge(int phasePercent = PhasePercent, int eventPercent = EventPercent, int gavelsPerSection = 0)
            => new BossDefinition("jefe_prueba", "Jefe de prueba", JudgeHealth, new DiceSpec(3, 8), "Golpe", 1000, 1, "Golpe de prueba",
                    new BossPhaseDefinition("Fase", PhaseHealth / (float)JudgeHealth, new DiceSpec(3, 8), 1, multiplierPercent: phasePercent))
                .WithLifeEvents(new BossLifeEventDefinition("Sentencia de prueba", EventHealth / (float)JudgeHealth, false, gavelsPerSection, 0,
                    multiplierPercent: eventPercent));

        private CombatSession StartCombat(BossDefinition judge, ICombatSpatialService board = null, IReadOnlyList<HeroCombatantState> party = null)
            => Start(_catalog, party ?? DefaultParty(), judge, spatial: board, physicalBossRolls: true);

        /// <summary>Un golpe del héroe activo que deja al Juez justo en esa vida. Con toda la vida no hace nada.</summary>
        private static void BringTo(CombatSession session, int health)
        {
            if (health >= JudgeHealth) return;
            session.Boss.SetHealth(health + 1);
            session.ApplyDamage(session.CurrentHero, session.Boss, 1, DamageType.True);
        }

        private static void EndHeroTurns(CombatSession session)
        {
            for (int guard = 0; session.Phase == CombatPhase.PlayerAction && guard < 10; guard++)
                Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn));
        }

        // ------------------------------------------------------------------ cuánto vale cada tirada

        [TestCase(JudgeHealth, 0, 120)]
        [TestCase(PhaseHealth + 1, 0, 120)]
        [TestCase(PhaseHealth, PhasePercent, 144)]
        [TestCase(EventHealth + 1, PhasePercent, 144)]
        [TestCase(EventHealth, EventPercent, 150)]
        public void JudgeRoll_AtEachHealth_IsWorthWhatThatStretchSays(int health, int expectedPercent, int expectedTotal)
        {
            // Arrange
            CombatSession session = StartCombat(Judge());

            // Act
            BringTo(session, health);
            EndHeroTurns(session);
            PendingBossAction strike = ThrowJudge(session, Faces12);
            LandHit(session);

            // Assert
            Assert.That(session.Boss.MultiplierPercent, Is.EqualTo(expectedPercent));
            Assert.That(strike.Roll.Multiplier, Is.EqualTo(_catalog.BaseMultiplier), "El porcentaje no cambia la base.");
            Assert.That(strike.Roll.Total, Is.EqualTo(expectedTotal));
            Assert.That(DefaultHeroHealth - session.Heroes[0].Health, Is.EqualTo(expectedTotal), "El golpe hace lo que dice la tirada.");
        }

        [Test]
        public void JudgeRolls_OfEveryTurnAfterThePhase_KeepThePercentage()
        {
            // Arrange
            CombatSession session = StartCombat(Judge());
            BringTo(session, PhaseHealth);

            for (int round = 0; round < 2; round++)
            {
                // Act
                EndHeroTurns(session);
                var totals = new List<int>();
                while (session.Phase == CombatPhase.BossTurn)
                {
                    totals.Add(ThrowJudge(session, Faces12).Roll.Total);
                    LandHit(session);
                    // Cierra el turno del Juez si ya no le quedan acciones.
                    if (session.Phase == CombatPhase.BossTurn && totals.Count == 2) Succeeds(session.PrepareNextBossAction(), "Cerrar el turno");
                }

                // Assert
                Assert.That(totals, Is.EqualTo(new[] { 144, 144 }), "Ronda " + (round + 1));
            }
        }

        [Test]
        public void OneBlowThatCrossesBothThresholds_LeavesTheHighestPercentageNotTheSum()
        {
            // Arrange
            CombatSession session = StartCombat(Judge());
            session.Boss.SetHealth(PhaseHealth + 1);

            // Act
            session.ApplyDamage(session.CurrentHero, session.Boss, PhaseHealth + 1 - EventHealth, DamageType.True);

            // Assert
            Assert.That(session.Boss.MultiplierPercent, Is.EqualTo(EventPercent));
        }

        [Test]
        public void EventWithASmallerPercentage_DoesNotLowerThePhases()
        {
            // Arrange
            CombatSession session = StartCombat(Judge(eventPercent: 5));

            // Act
            BringTo(session, PhaseHealth);
            BringTo(session, EventHealth);

            // Assert
            Assert.That(session.Boss.MultiplierPercent, Is.EqualTo(PhasePercent));
        }

        [Test]
        public void HeroRoll_WithTheJudgeInHisLastPhase_StaysAtTheCatalogMultiplier()
        {
            // Arrange
            CombatSession session = StartCombat(Judge());
            BringTo(session, EventHealth);

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");

            // Assert: 1d6 mínimo × 10
            Assert.That(session.PendingRoll.Roll.MultiplierPercent, Is.EqualTo(0));
            Assert.That(session.PendingRoll.Roll.Total, Is.EqualTo(_catalog.BaseMultiplier));
        }

        // ------------------------------------------------------------------ con lo que ya cambiaba el golpe

        [TestCase(JudgeHealth, 60)]
        [TestCase(PhaseHealth, 72)]
        [TestCase(EventHealth, 75)]
        public void Guardia_InEveryStretch_SparesHalfOfTheStrike(int health, int expectedDamage)
        {
            // Arrange: Guardia quita 5 al ×10 de la base.
            CombatSession session = StartCombat(Judge());
            BringTo(session, health);
            EndHeroTurns(session);
            HeroCombatantState hero = session.Heroes[0];
            hero.AddIncomingBossReduction(5);

            // Act
            PendingBossAction strike = ThrowJudge(session, Faces12);
            LandHit(session);

            // Assert
            Assert.That(DefaultHeroHealth - hero.Health, Is.EqualTo(expectedDamage));
            Assert.That(strike.Roll.Total, Is.EqualTo(expectedDamage * 2));
        }

        [TestCase(JudgeHealth, false)]
        [TestCase(PhaseHealth, true)]
        public void Reaction_WithAHeroWhoOnlyFallsToTheStrongerStrike_OpensOnlyThen(int health, bool expectedOpen)
        {
            // Arrange: 130 PV aguantan 120 y no 144; solo entonces el Fragmento de luz sirve de algo.
            CombatSession session = StartCombat(Judge());
            BringTo(session, health);
            EndHeroTurns(session);
            session.Heroes[0].SetHealth(130);
            SetHand(session, CombatItemKind.LightFragment);
            ThrowJudge(session, Faces12);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.EqualTo(expectedOpen));
        }

        // ------------------------------------------------------------------ lo que se lee

        [TestCase(0, "×10 = 80")]
        [TestCase(PhasePercent, "×12 = 96")]
        [TestCase(EventPercent, "×12,5 = 100")]
        public void MultiplierLine_OnAJudgeRoll_ShowsWhatItIsReallyWorth(int percent, string expected)
        {
            // Arrange
            DiceRoll roll = RollOf(percent, 2, 3, 3);

            // Act + Assert
            Assert.That(CombatDiceStageUI.MultiplierLine(roll), Is.EqualTo(expected));
            Assert.That(CombatDiceStageUI.ResultLabel(roll), Is.EqualTo("RESULTADO  8"), "El número grande sigue siendo la suma de las caras.");
        }

        [TestCase(3, 38)]    // 37,5
        [TestCase(13, 163)]  // 162,5
        [TestCase(14, 175)]
        [TestCase(24, 300)]
        public void Total_WithHalfAPoint_RoundsUp(int faces, int expected)
        {
            // Arrange
            int low = faces / 3, high = faces - 2 * low;
            DiceRoll roll = RollOf(EventPercent, low, low, high);

            // Act + Assert: la bandeja y el golpe dicen lo mismo
            Assert.That(roll.FaceTotal, Is.EqualTo(faces));
            Assert.That(roll.Total, Is.EqualTo(expected));
            Assert.That(roll.FaceResult, Is.EqualTo(expected));
        }

        private static DiceRoll RollOf(int percent, params int[] faces)
        {
            var roll = new DiceRoll(new DiceSpec(faces.Length, 8));
            roll.SetBaseMultiplier(CombatCatalog.DefaultBaseMultiplier);
            roll.SetMultiplierPercent(percent);
            roll.Roll(new SequenceRandom(faces));
            return roll;
        }

        [Test]
        public void Log_WhenThePhaseAndTheEventArrive_SaysHowMuchMoreHisRollsAreWorth()
        {
            // Arrange: un héroe al principio de cada sección.
            List<HeroCombatantState> party = DefaultParty();
            var board = new QuakeBoard(Sections * PerSection, PerSection);
            for (int i = 0; i < party.Count; i++) board.Put(party[i], i * PerSection);
            CombatSession session = StartCombat(Judge(gavelsPerSection: 2), board, party);
            var events = new List<CombatEvent>();
            session.EventRaised += events.Add;

            // Act
            BringTo(session, PhaseHealth);
            BringTo(session, EventHealth);
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");
            Succeeds(session.PrepareNextBossAction(), "Preparar la sentencia");
            Succeeds(session.ResolvePendingBossAction(session.PendingBossAction), "Sentencia");

            // Assert
            Assert.That(events.Single(e => e.Type == CombatEventType.PhaseChange).Message, Does.EndWith("Sus tiradas valen un 20% más."));
            string sentence = events.Single(e => e.Type == CombatEventType.BossGavel).Message;
            Assert.That(sentence, Does.Contain("dicta Sentencia de prueba: 6 casilla(s) rotas"));
            Assert.That(sentence, Does.EndWith("Sus tiradas valen un 25% más."));
        }

        [Test]
        public void Log_OfAPhaseWithoutPercentage_DoesNotMentionTheRolls()
        {
            // Arrange
            CombatSession session = StartCombat(Judge(phasePercent: 0));
            var events = new List<CombatEvent>();
            session.EventRaised += events.Add;

            // Act
            BringTo(session, PhaseHealth);

            // Assert
            Assert.That(events.Single(e => e.Type == CombatEventType.PhaseChange).Message, Does.Not.Contain("Sus tiradas"));
        }

        // ------------------------------------------------------------------ datos

        [Test]
        public void DefaultCatalog_TheJudgesPercentages_AreTheSameInCodeAndAsset()
        {
            // Arrange
            CombatCatalog asset = CombatCatalog.LoadDefault();
            Assert.That(asset, Is.Not.Null, "No se encontró Resources/CombatData/DefaultCombatCatalog.");

            foreach (BossDefinition judge in new[] { _catalog.Boss, asset.Boss })
            {
                // Act + Assert
                Assert.That(judge.Phases.Single().HealthThreshold, Is.EqualTo(0.5f));
                Assert.That(judge.Phases.Single().MultiplierPercent, Is.EqualTo(PhasePercent));
                Assert.That(judge.LifeEvents.Single().MultiplierPercent, Is.EqualTo(EventPercent));
            }
        }
    }
}
