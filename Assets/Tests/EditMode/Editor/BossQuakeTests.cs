using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// DAI-27: el golpe del Juez al cambiar de fase reacomoda las cartas. Primero la regla pura de reparto
    /// (<see cref="BossQuakeRule"/>, con azar fijo) y luego su efecto en <see cref="CombatSession"/> sobre un
    /// tablero en memoria (<see cref="QuakeBoard"/>).
    /// </summary>
    public class BossQuakeTests
    {
        private const int BoardSlots = 6;
        private const int SpecialA = 3;
        private const int SpecialB = 4;

        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        // ------------------------------------------------------------------ regla pura

        /// <summary>Generador congruencial: la misma semilla da siempre la misma secuencia.</summary>
        private sealed class SeededRandom : IRandomSource
        {
            private uint _state;
            public SeededRandom(uint seed) => _state = seed * 2654435761u + 1u;

            public int NextInclusive(int minimum, int maximum)
            {
                _state = _state * 1664525u + 1013904223u;
                return minimum + (int)((_state >> 8) % (uint)(maximum - minimum + 1));
            }
        }

        private static List<QuakeSlot> Slots(int count, IList<HeroCombatantState> occupants, params int[] effects)
        {
            var slots = new List<QuakeSlot>();
            for (int id = 0; id < count; id++)
                slots.Add(new QuakeSlot(id, id < occupants.Count ? occupants[id] : null, false, effects.Contains(id)));
            return slots;
        }

        private static int Origin(IReadOnlyList<QuakeSlot> slots, HeroCombatantState hero)
            => slots.First(s => s.Occupant == hero).Id;

        [Test]
        public void TryPlan_AnySeed_ExactlyOneCardLandsOnASpecialSlot()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                // Arrange
                List<HeroCombatantState> party = DefaultParty();
                List<QuakeSlot> slots = Slots(BoardSlots, party, SpecialA, SpecialB);
                var plan = new List<HeroRelocation>();

                // Act
                bool planned = BossQuakeRule.TryPlan(slots, party, 1, new SeededRandom(seed), plan);

                // Assert
                Assert.That(planned, Is.True, "semilla " + seed);
                Assert.That(plan.Count, Is.EqualTo(3));
                Assert.That(plan.Count(m => m.SlotId == SpecialA || m.SlotId == SpecialB), Is.EqualTo(1), "semilla " + seed);
            }
        }

        [Test]
        public void TryPlan_NoSpecialSlots_EveryCardLandsOnAPlainSlot()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                // Arrange
                List<HeroCombatantState> party = DefaultParty();
                List<QuakeSlot> slots = Slots(BoardSlots, party);
                var plan = new List<HeroRelocation>();

                // Act
                bool planned = BossQuakeRule.TryPlan(slots, party, 1, new SeededRandom(seed), plan);

                // Assert
                Assert.That(planned, Is.True);
                Assert.That(plan.Count, Is.EqualTo(3));
                Assert.That(plan.All(m => !slots[m.SlotId].HasEffect), Is.True);
            }
        }

        [Test]
        public void TryPlan_SlotsHeldByAFallenHeroOrBlocked_AreNeverLandedOn()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                // Arrange: h2 cayó en la casilla 2 y la casilla 5 está tomada por algo que no es un héroe.
                List<HeroCombatantState> party = DefaultParty();
                List<QuakeSlot> slots = Slots(BoardSlots, party, SpecialA);
                slots[5] = new QuakeSlot(5, null, true, false);
                var flyers = new List<HeroCombatantState> { party[0], party[1] };
                var plan = new List<HeroRelocation>();

                // Act
                bool planned = BossQuakeRule.TryPlan(slots, flyers, 1, new SeededRandom(seed), plan);

                // Assert
                Assert.That(planned, Is.True);
                Assert.That(plan.Any(m => m.SlotId == 2 || m.SlotId == 5), Is.False, "semilla " + seed);
            }
        }

        [Test]
        public void TryPlan_AnySeed_NoCardRepeatsItsOwnSlotNorSharesALanding()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                // Arrange
                List<HeroCombatantState> party = DefaultParty();
                List<QuakeSlot> slots = Slots(BoardSlots, party, SpecialA, SpecialB);
                var plan = new List<HeroRelocation>();

                // Act
                BossQuakeRule.TryPlan(slots, party, 1, new SeededRandom(seed), plan);

                // Assert
                Assert.That(plan.All(m => m.SlotId != Origin(slots, m.Hero)), Is.True, "semilla " + seed);
                Assert.That(plan.Select(m => m.SlotId).Distinct().Count(), Is.EqualTo(plan.Count));
            }
        }

        [Test]
        public void TryPlan_OnlyTheirOwnSlotsAreFree_StillMovesEveryoneByRotating()
        {
            // Arrange: tres cartas y exactamente tres casillas libres (las suyas).
            List<HeroCombatantState> party = DefaultParty();
            List<QuakeSlot> slots = Slots(3, party);
            var plan = new List<HeroRelocation>();

            // Act
            bool planned = BossQuakeRule.TryPlan(slots, party, 1, new SeededRandom(7), plan);

            // Assert
            Assert.That(planned, Is.True);
            Assert.That(plan.All(m => m.SlotId != Origin(slots, m.Hero)), Is.True);
            Assert.That(plan.Select(m => m.SlotId).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void TryPlan_NoOtherFreeSlot_ReturnsFalseAndNoMoves()
        {
            // Arrange
            List<HeroCombatantState> party = Party(Hero("solo", 1));
            List<QuakeSlot> slots = Slots(1, party);
            var plan = new List<HeroRelocation>();

            // Act
            bool planned = BossQuakeRule.TryPlan(slots, party, 1, new SeededRandom(1), plan);

            // Assert
            Assert.That(planned, Is.False);
            Assert.That(plan, Is.Empty);
        }

        [Test]
        public void TryPlan_MoreCardsOnSpecialThanSpecialSlots_FillsOnlyTheSpecialSlotsThatExist()
        {
            // Arrange: una sola especial libre y se piden tres cartas en especial.
            List<HeroCombatantState> party = DefaultParty();
            List<QuakeSlot> slots = Slots(BoardSlots, party, SpecialA);
            var plan = new List<HeroRelocation>();

            // Act
            bool planned = BossQuakeRule.TryPlan(slots, party, 3, new SeededRandom(3), plan);

            // Assert
            Assert.That(planned, Is.True);
            Assert.That(plan.Count(m => m.SlotId == SpecialA), Is.EqualTo(1));
        }

        // ------------------------------------------------------------------ sesión

        private static BossDefinition QuakeBoss(int health, int interval, params BossPhaseDefinition[] phases)
            => new BossDefinition("jefe_prueba", "Jefe de prueba", health, new DiceSpec(2, 8), "Golpe", interval, 1, "Golpe de prueba", phases);

        private static BossPhaseDefinition QuakePhase(float threshold, bool quake = true)
            => new BossPhaseDefinition("Fase", threshold, new DiceSpec(2, 8), 1, 0, quake, 1);

        private static SlotEffectDefinition Potencia() => new SlotEffectDefinition(
            "potencia_test", "Potencia", UnityEngine.Color.magenta, new DiceSpec(1, 2),
            new CombatEffectDefinition(CombatEffectKind.NextRollBonus, EffectAmountMode.Fixed, 2));

        /// <summary>h0 pega 600 (1d60 × 10) con azar máximo; los otros dos, 60. Salud alta (×10 también) para que nadie caiga.</summary>
        private static List<HeroCombatantState> StrongParty()
            => Party(Hero("h0", 3, 5000, new DiceSpec(1, 60)), Hero("h1", 2, 5000), Hero("h2", 1, 5000));

        private static QuakeBoard BoardFor(List<HeroCombatantState> party, bool withSpecials = true)
        {
            var board = new QuakeBoard(BoardSlots);
            for (int i = 0; i < party.Count; i++) board.Put(party[i], i);
            if (withSpecials)
            {
                board.AddEffect(SpecialA, Potencia());
                board.AddEffect(SpecialB, Potencia());
            }
            return board;
        }

        /// <summary>Juega rondas (azar máximo) hasta el primer turno del jefe con una fase ya aplicada.</summary>
        private CombatSession StartAtFirstBossTurnOfPhase(List<HeroCombatantState> party, ICombatSpatialService board, BossDefinition boss)
        {
            CombatSession session = Start(_catalog, party, boss, random: new MaxRandom(), spatial: board);
            for (int round = 0; round < 10; round++)
            {
                PlayHeroTurns(session);
                Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn));
                if (session.Boss.PhaseIndex >= 0) return session;
                RunBossTurn(session);
            }

            Assert.Fail("El jefe no cambió de fase.");
            return session;
        }

        private static PendingBossAction Prepare(CombatSession session)
        {
            Succeeds(session.PrepareNextBossAction(), "Preparar acción del jefe");
            return session.PendingBossAction;
        }

        /// <summary>Resuelve un turno entero del jefe paso a paso y devuelve la clase de cada paso.</summary>
        private static List<BossActionKind> RunBossTurnKinds(CombatSession session)
        {
            var kinds = new List<BossActionKind>();
            for (int guard = 0; session.Phase == CombatPhase.BossTurn && guard < 20; guard++)
            {
                PendingBossAction pending = Prepare(session);
                if (pending == null) break;
                kinds.Add(pending.Kind);
                Succeeds(session.ResolvePendingBossAction(pending), "Resolver acción del jefe");
            }
            return kinds;
        }

        [Test]
        public void BossTurnAfterPhaseChange_StartsWithAFreeQuakeThatMovesEveryLivingHero()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartAtFirstBossTurnOfPhase(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));

            // Act
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");

            // Assert
            Assert.That(quake.Kind, Is.EqualTo(BossActionKind.Quake));
            Assert.That(quake.ActionNumber, Is.EqualTo(0));
            Assert.That(quake.Roll, Is.Null);
            Assert.That(quake.Targets.Count, Is.EqualTo(3));
            for (int i = 0; i < party.Count; i++) Assert.That(board.SlotOf(party[i]), Is.Not.EqualTo(i), party[i].Id + " no cambió de casilla.");
            Assert.That(party.Select(board.SlotOf).Distinct().Count(), Is.EqualTo(3));
            Assert.That(Prepare(session).Kind, Is.EqualTo(BossActionKind.Attack), "Después del golpe, el turno sigue con normalidad.");
        }

        [Test]
        public void Quake_WithTwoSpecialSlots_ExactlyOneHeroLandsOnASpecialSlot()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartAtFirstBossTurnOfPhase(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));

            // Act
            Succeeds(session.ResolvePendingBossAction(Prepare(session)), "Golpe al suelo");

            // Assert
            Assert.That(party.Count(h => board.HasEffectAt(board.SlotOf(h))), Is.EqualTo(1));
        }

        [Test]
        public void Quake_WithoutSpecialSlots_StillHappensAndEveryoneLandsOnPlainSlots()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party, withSpecials: false);
            CombatSession session = StartAtFirstBossTurnOfPhase(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));

            // Act
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");

            // Assert
            Assert.That(quake.Kind, Is.EqualTo(BossActionKind.Quake));
            Assert.That(board.HasActiveSlotEffect, Is.False);
            for (int i = 0; i < party.Count; i++) Assert.That(board.SlotOf(party[i]), Is.Not.EqualTo(i));
        }

        [Test]
        public void Quake_FallenHero_KeepsItsSlotAndNobodyLandsOnIt()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartAtFirstBossTurnOfPhase(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));
            party[2].SetHealth(0);

            // Act
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");

            // Assert
            Assert.That(quake.Targets, Has.No.Member(party[2]));
            Assert.That(board.SlotOf(party[2]), Is.EqualTo(2));
            Assert.That(board.SlotOf(party[0]), Is.Not.EqualTo(2).And.Not.EqualTo(0));
            Assert.That(board.SlotOf(party[1]), Is.Not.EqualTo(2).And.Not.EqualTo(1));
        }

        [Test]
        public void Quake_LandingOnASpecialSlot_DoesNotConsumeItUntilThatHeroTurnStarts()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartAtFirstBossTurnOfPhase(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));
            int consumedBefore = board.ConsumedCount;

            // Act: el golpe
            Succeeds(session.ResolvePendingBossAction(Prepare(session)), "Golpe al suelo");

            // Assert: caer no consume el efecto
            Assert.That(board.ConsumedCount, Is.EqualTo(consumedBefore));
            HeroCombatantState onSpecial = party.Single(h => board.HasEffectAt(board.SlotOf(h)));

            // Act: el resto del turno del jefe y una ronda de héroes completa
            RunBossTurn(session);
            PlayHeroTurns(session);

            // Assert: se consumió al empezar el turno del héroe que cayó encima
            Assert.That(board.ConsumedCount, Is.EqualTo(consumedBefore + 1));
            Assert.That(board.HasEffectAt(board.SlotOf(onSpecial)), Is.False);
        }

        [Test]
        public void Quake_ChainedHero_FliesKeepsTheChainAndTheStrikeStillReachesIt()
        {
            // Arrange: intervalo 4 -> el jefe encadena en su turno 3 y el Juicio cae en el 4, ya con la fase aplicada.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartAtFirstBossTurnOfPhase(party, board, QuakeBoss(10000, 4, QuakePhase(0.75f)));
            HeroCombatantState victim = party.Single(h => h.IsChained);
            int originBefore = board.SlotOf(victim);

            // Act
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");

            // Assert
            Assert.That(quake.Targets, Does.Contain(victim), "Los encadenados también vuelan.");
            Assert.That(board.SlotOf(victim), Is.Not.EqualTo(originBefore));
            Assert.That(victim.IsChained, Is.True);
            Assert.That(victim.CanMoveThisTurn, Is.False);
            PendingBossAction strike = Prepare(session);
            Assert.That(strike.Kind, Is.EqualTo(BossActionKind.ChargedStrike));
            Assert.That(strike.Targets, Does.Contain(victim));
        }

        [Test]
        public void Quake_DealsNoDamageAndSpendsNoBossAction()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartAtFirstBossTurnOfPhase(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));
            int[] health = party.Select(h => h.Health).ToArray();
            int[] shield = party.Select(h => h.Shield).ToArray();
            int bossHealth = session.Boss.Health;
            int budget = session.BossActionBudget;

            // Act
            Succeeds(session.ResolvePendingBossAction(Prepare(session)), "Golpe al suelo");

            // Assert
            Assert.That(party.Select(h => h.Health).ToArray(), Is.EqualTo(health));
            Assert.That(party.Select(h => h.Shield).ToArray(), Is.EqualTo(shield));
            Assert.That(session.Boss.Health, Is.EqualTo(bossHealth));
            Assert.That(session.BossActionBudget, Is.EqualTo(budget));
            PendingBossAction first = Prepare(session);
            Assert.That(first.Kind, Is.EqualTo(BossActionKind.Attack));
            Assert.That(first.ActionNumber, Is.EqualTo(1), "El golpe no gasta ninguna acción del presupuesto.");
            Assert.That(party.All(h => !h.HasMovedThisTurn), Is.True, "Nadie gasta su movimiento.");
        }

        [Test]
        public void Quake_OnePhaseEnteredAcrossTwoThresholdsInOneBlow_HappensOnlyOnce()
        {
            // Arrange: el primer golpe de h0 (60 de 1000) cruza 0.97 y 0.95 a la vez.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            BossDefinition boss = QuakeBoss(10000, 1000, QuakePhase(0.97f), QuakePhase(0.95f));
            CombatSession session = StartAtFirstBossTurnOfPhase(party, board, boss);
            Assert.That(session.Boss.PhaseIndex, Is.EqualTo(1));

            // Act
            List<BossActionKind> firstTurn = RunBossTurnKinds(session);
            PlayHeroTurns(session);
            List<BossActionKind> secondTurn = RunBossTurnKinds(session);

            // Assert
            Assert.That(firstTurn.Count(k => k == BossActionKind.Quake), Is.EqualTo(1));
            Assert.That(firstTurn[0], Is.EqualTo(BossActionKind.Quake), "Es lo primero del turno.");
            Assert.That(secondTurn, Has.No.Member(BossActionKind.Quake));
        }

        [Test]
        public void Phase_WithoutQuakeFlag_NeverStrikesTheGround()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartAtFirstBossTurnOfPhase(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f, quake: false)));

            // Act
            List<BossActionKind> turn = RunBossTurnKinds(session);

            // Assert
            Assert.That(turn, Has.No.Member(BossActionKind.Quake));
            for (int i = 0; i < party.Count; i++) Assert.That(board.SlotOf(party[i]), Is.EqualTo(i));
        }

        [Test]
        public void Quake_BlowThatKillsTheBossOnTheThreshold_EndsInVictoryWithoutAStrike()
        {
            // Arrange: 50 PV, fase al 50 %, h0 pega 60.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = Start(_catalog, party, QuakeBoss(50, 1000, QuakePhase(0.5f)), random: new MaxRandom(), spatial: board);

            // Act
            AttackAndEndTurn(session);

            // Assert
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.Victory));
            Assert.That(session.PendingBossAction, Is.Null);
            Assert.That(session.PrepareNextBossAction().Succeeded, Is.False);
            for (int i = 0; i < party.Count; i++) Assert.That(board.SlotOf(party[i]), Is.EqualTo(i));
        }

        [Test]
        public void Quake_BoardWithNowhereToLand_IsSkippedAndTheTurnRunsNormally()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            CombatSession session = StartAtFirstBossTurnOfPhase(party, new EmptyBoard(), QuakeBoss(10000, 1000, QuakePhase(0.75f)));

            // Act
            List<BossActionKind> turn = RunBossTurnKinds(session);

            // Assert
            Assert.That(turn, Has.No.Member(BossActionKind.Quake));
            Assert.That(turn.Count, Is.EqualTo(2));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
        }
    }
}
