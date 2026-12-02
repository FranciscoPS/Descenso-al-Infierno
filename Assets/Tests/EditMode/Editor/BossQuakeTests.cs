using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// DAI-27 y DAI-43: el golpe del Juez al cambiar de fase reacomoda las cartas. Primero la regla pura de reparto
    /// (<see cref="BossQuakeRule"/>, con azar fijo) y luego su efecto en <see cref="CombatSession"/> sobre un
    /// tablero en memoria (<see cref="QuakeBoard"/>). El golpe cierra el turno del héroe que metió al Juez en la
    /// fase, antes del turno siguiente, y las cartas caen en casillas sin efecto. DAI-45: una fase que encadena al
    /// entrar ata a sus víctimas justo después del golpe, y el siguiente turno del Juez abre con el golpe cargado.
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
        public void TryPlan_NoCardsOnSpecial_NobodyLandsOnASpecialSlot()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                // Arrange
                List<HeroCombatantState> party = DefaultParty();
                List<QuakeSlot> slots = Slots(BoardSlots, party, SpecialA, SpecialB);
                var plan = new List<HeroRelocation>();

                // Act
                bool planned = BossQuakeRule.TryPlan(slots, party, 0, new SeededRandom(seed), plan);

                // Assert
                Assert.That(planned, Is.True, "semilla " + seed);
                Assert.That(plan.Count, Is.EqualTo(3));
                Assert.That(plan.Any(m => slots[m.SlotId].HasEffect), Is.False, "semilla " + seed);
            }
        }

        [Test]
        public void TryPlan_OnlySpecialSlotsLeftToLandOn_ReturnsFalseInsteadOfUsingOne()
        {
            // Arrange: una carta sola; la única casilla libre que no es la suya tiene efecto.
            List<HeroCombatantState> party = Party(Hero("solo", 1));
            List<QuakeSlot> slots = Slots(2, party, 1);
            var plan = new List<HeroRelocation>();

            // Act
            bool planned = BossQuakeRule.TryPlan(slots, party, 0, new SeededRandom(1), plan);

            // Assert
            Assert.That(planned, Is.False);
            Assert.That(plan, Is.Empty);
        }

        [Test]
        public void TryPlan_OneCardOnSpecialRequested_ExactlyOneLandsOnASpecialSlot()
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
                BossQuakeRule.TryPlan(slots, party, 0, new SeededRandom(seed), plan);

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
            bool planned = BossQuakeRule.TryPlan(slots, party, 0, new SeededRandom(7), plan);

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
            bool planned = BossQuakeRule.TryPlan(slots, party, 0, new SeededRandom(1), plan);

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

        [Test]
        public void DefaultCatalog_EveryPhaseThatStrikes_LandsNoCardOnASpecialSlot()
        {
            // Arrange
            BossDefinition judge = _catalog.Boss;

            // Act
            List<BossPhaseDefinition> striking = judge.Phases.Where(p => p != null && p.QuakeOnEnter).ToList();

            // Assert
            Assert.That(striking, Is.Not.Empty, "El Juez del catálogo por defecto golpea el suelo en alguna fase.");
            Assert.That(striking.All(p => p.CardsOnSpecial == 0), Is.True);
        }

        // ------------------------------------------------------------------ sesión

        private static BossDefinition QuakeBoss(int health, int interval, params BossPhaseDefinition[] phases)
            => new BossDefinition("jefe_prueba", "Jefe de prueba", health, new DiceSpec(2, 8), "Golpe", interval, 1, "Golpe de prueba", phases);

        /// <summary>Fase con los valores por defecto del golpe (ninguna carta en casilla especial).</summary>
        private static BossPhaseDefinition QuakePhase(float threshold, bool quake = true)
            => new BossPhaseDefinition("Fase", threshold, new DiceSpec(2, 8), 1, 0, quake);

        private static BossPhaseDefinition QuakePhaseWithCardsOnSpecial(float threshold, int cardsOnSpecial)
            => new BossPhaseDefinition("Fase", threshold, new DiceSpec(2, 8), 1, 0, true, cardsOnSpecial);

        /// <summary>DAI-45: fase que golpea el suelo y encadena a dos al entrar, como Veredicto final.</summary>
        private static BossPhaseDefinition ChainingPhase(float threshold)
            => new BossPhaseDefinition("Fase", threshold, new DiceSpec(2, 8), 2, 0, true, 0, chainOnEnter: true);

        private static SlotEffectDefinition Potencia() => new SlotEffectDefinition(
            "potencia_test", "Potencia", UnityEngine.Color.magenta, new DiceSpec(1, 2),
            new CombatEffectDefinition(CombatEffectKind.NextRollBonus, EffectAmountMode.Fixed, 2));

        /// <summary>
        /// h0 pega 600 (1d60 × 10) con azar máximo; h1 y h2, 60. Contra 10000 PV: la ronda 1 deja al Juez en 94 %,
        /// 93,4 % y 92,8 % tras cada héroe; h0 cruza el 80 % en la ronda 3 y el 75 % en la ronda 4. Salud alta (×10
        /// también) para que nadie caiga.
        /// </summary>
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

        private CombatSession StartCombat(List<HeroCombatantState> party, ICombatSpatialService board, BossDefinition boss)
            => Start(_catalog, party, boss, random: new MaxRandom(), spatial: board);

        /// <summary>
        /// Juega (azar máximo) hasta que el ataque de un héroe mete al Juez en una fase y ese héroe termina su turno.
        /// Devuelve ese héroe.
        /// </summary>
        private static HeroCombatantState PlayUntilATurnEntersAPhase(CombatSession session)
        {
            for (int guard = 0; guard < 60; guard++)
            {
                if (session.Phase == CombatPhase.BossTurn)
                {
                    RunBossTurn(session);
                    continue;
                }

                Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction), "La partida se detuvo antes del cambio de fase.");
                HeroCombatantState hero = session.CurrentHero;
                AttackAndEndTurn(session);
                if (session.Boss.PhaseIndex >= 0) return hero;
            }

            Assert.Fail("El jefe no cambió de fase.");
            return null;
        }

        private static PendingBossAction Prepare(CombatSession session)
        {
            Succeeds(session.PrepareNextBossAction(), "Preparar acción del jefe");
            return session.PendingBossAction;
        }

        /// <summary>
        /// Resuelve paso a paso lo que hace el Juez hasta que vuelve a jugar un héroe (o termina el combate) y devuelve
        /// la clase de cada paso: el golpe entre dos turnos, su turno entero o los dos seguidos.
        /// </summary>
        private static List<BossActionKind> RunBossStepKinds(CombatSession session)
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
        public void HeroTurnThatEntersAStrikingPhase_EndsWithAFreeQuakeBeforeTheNextHeroTurn()
        {
            // Arrange: h0, el más rápido, cruza el 75 % con su ataque de la ronda 4.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));
            var events = new List<CombatEvent>();
            session.EventRaised += events.Add;

            // Act
            HeroCombatantState striker = PlayUntilATurnEntersAPhase(session);
            int round = session.Round;
            HeroCombatantState heroDuringQuake = session.CurrentHero;
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");
            PendingBossAction afterQuake = Prepare(session);

            // Assert
            Assert.That(striker, Is.SameAs(party[0]));
            Assert.That(heroDuringQuake, Is.Null, "Durante el golpe no juega ningún héroe.");
            Assert.That(quake.Kind, Is.EqualTo(BossActionKind.Quake));
            Assert.That(quake.ActionNumber, Is.EqualTo(0));
            Assert.That(quake.Roll, Is.Null);
            Assert.That(afterQuake, Is.Null, "Tras el golpe sigue la ronda, no el turno del Juez.");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.CurrentHero, Is.SameAs(party[1]), "Juega el héroe que venía después.");
            Assert.That(session.Round, Is.EqualTo(round));
            int lastLanding = events.FindLastIndex(e => e.Type == CombatEventType.BossQuake);
            int nextTurn = events.FindLastIndex(e => e.Type == CombatEventType.Turn && e.Source == party[1]);
            Assert.That(lastLanding, Is.GreaterThanOrEqualTo(0));
            Assert.That(lastLanding, Is.LessThan(nextTurn), "Las cartas caen antes de que empiece el turno siguiente.");
        }

        [Test]
        public void Quake_MovesEveryLivingHeroToAnotherPlainSlot_NeverToASpecialOne()
        {
            // Arrange: dos especiales libres (3 y 4); las cartas están en 0, 1 y 2.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));
            PlayUntilATurnEntersAPhase(session);

            // Act
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");

            // Assert
            Assert.That(quake.Targets.Count, Is.EqualTo(3));
            for (int i = 0; i < party.Count; i++) Assert.That(board.SlotOf(party[i]), Is.Not.EqualTo(i), party[i].Id + " no cambió de casilla.");
            Assert.That(party.Select(board.SlotOf).Distinct().Count(), Is.EqualTo(3));
            Assert.That(party.Any(h => board.HasEffectAt(board.SlotOf(h))), Is.False, "Ninguna carta cae en una casilla especial.");
        }

        [Test]
        public void QuakeAfterTheLastHeroOfTheRound_ComesBeforeTheJudgesTurnWhichThenRunsWhole()
        {
            // Arrange: h2, el último de la ronda 1, cruza el 93 % (h0 y h1 lo dejan en 93,4 %).
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, QuakePhase(0.93f)));

            // Act
            HeroCombatantState striker = PlayUntilATurnEntersAPhase(session);
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");
            PendingBossAction first = Prepare(session);
            List<BossActionKind> judgeTurn = RunBossStepKinds(session);

            // Assert
            Assert.That(striker, Is.SameAs(party[2]));
            Assert.That(quake.Kind, Is.EqualTo(BossActionKind.Quake));
            Assert.That(first.Kind, Is.EqualTo(BossActionKind.Attack));
            Assert.That(first.ActionNumber, Is.EqualTo(1), "El turno del Juez empieza entero después del golpe.");
            Assert.That(judgeTurn, Is.EqualTo(new[] { BossActionKind.Attack, BossActionKind.Attack }));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.Round, Is.EqualTo(2));
        }

        [Test]
        public void PhaseEnteredOnARewardThreshold_StrikesOnlyAfterTheRewardIsChosenAndTheTurnEnds()
        {
            // Arrange: el ataque de h0 en la ronda 3 cruza a la vez el 80 % de la recompensa y el de la fase.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, QuakePhase(0.8f)));
            PlayRound(session);
            PlayRound(session);
            Assert.That(session.CurrentHero, Is.SameAs(party[0]));

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada");
            CombatPhase afterAttack = session.Phase;
            AcceptRewards(session);
            CombatPhase afterReward = session.Phase;
            PendingBossAction beforeTurnEnds = session.PendingBossAction;
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");

            // Assert
            Assert.That(session.Boss.PhaseIndex, Is.EqualTo(0));
            Assert.That(afterAttack, Is.EqualTo(CombatPhase.ItemReward));
            Assert.That(afterReward, Is.EqualTo(CombatPhase.PostAction), "Tras elegir el objeto, el turno de h0 sigue.");
            Assert.That(beforeTurnEnds, Is.Null, "El golpe espera a que h0 termine su turno.");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn));
            Assert.That(session.PendingBossAction, Is.Not.Null);
            Assert.That(session.PendingBossAction.Kind, Is.EqualTo(BossActionKind.Quake));
        }

        [Test]
        public void Quake_FallenHero_KeepsItsSlotAndNobodyLandsOnIt()
        {
            // Arrange: h2 cae antes de que el Juez cambie de fase.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));
            party[2].SetHealth(0);
            PlayUntilATurnEntersAPhase(session);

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
        public void Quake_WithOneCardOnSpecialAllowed_LandingThereIsConsumedOnlyWhenThatHeroTurnStarts()
        {
            // Arrange: la fase deja caer una carta en especial, como hacía DAI-27.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, QuakePhaseWithCardsOnSpecial(0.75f, 1)));
            PlayUntilATurnEntersAPhase(session);
            int consumedBefore = board.ConsumedCount;

            // Act: el golpe
            Succeeds(session.ResolvePendingBossAction(Prepare(session)), "Golpe al suelo");
            int consumedOnLanding = board.ConsumedCount;
            HeroCombatantState onSpecial = party.Single(h => board.HasEffectAt(board.SlotOf(h)));
            int specialSlot = board.SlotOf(onSpecial);

            // Act: sigue la ronda y la siguiente, así cada héroe empieza un turno
            Prepare(session);
            PlayHeroTurns(session);
            RunBossTurn(session);
            PlayHeroTurns(session);

            // Assert
            Assert.That(consumedOnLanding, Is.EqualTo(consumedBefore), "Caer no consume el efecto.");
            Assert.That(board.ConsumedCount, Is.EqualTo(consumedBefore + 1));
            Assert.That(board.HasEffectAt(specialSlot), Is.False);
        }

        [Test]
        public void Quake_ChainedHero_FliesKeepsTheChainAndTheStrikeStillReachesIt()
        {
            // Arrange: intervalo 4 -> el jefe encadena en su turno 3 y el Juicio cae en el 4. La fase entra en la ronda 4,
            // con el encadenado ya atado.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 4, QuakePhase(0.75f)));
            PlayUntilATurnEntersAPhase(session);
            HeroCombatantState victim = party.Single(h => h.IsChained);
            int originBefore = board.SlotOf(victim);

            // Act
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");
            bool chainedAfterLanding = victim.IsChained;
            bool canMoveAfterLanding = victim.CanMoveThisTurn;
            Prepare(session);
            PlayHeroTurns(session);
            PendingBossAction strike = Prepare(session);

            // Assert
            Assert.That(quake.Targets, Does.Contain(victim), "Los encadenados también vuelan.");
            Assert.That(board.SlotOf(victim), Is.Not.EqualTo(originBefore));
            Assert.That(chainedAfterLanding, Is.True);
            Assert.That(canMoveAfterLanding, Is.False);
            Assert.That(strike.Kind, Is.EqualTo(BossActionKind.ChargedStrike));
            Assert.That(strike.Targets, Does.Contain(victim));
        }

        [Test]
        public void Quake_DealsNoDamageSpendsNoBossActionAndLeavesTheNextHeroFreeToMove()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f)));
            PlayUntilATurnEntersAPhase(session);
            int[] health = party.Select(h => h.Health).ToArray();
            int[] shield = party.Select(h => h.Shield).ToArray();
            int bossHealth = session.Boss.Health;
            int budget = session.BossActionBudget;

            // Act
            Succeeds(session.ResolvePendingBossAction(Prepare(session)), "Golpe al suelo");
            int[] healthAfter = party.Select(h => h.Health).ToArray();
            int[] shieldAfter = party.Select(h => h.Shield).ToArray();
            int bossHealthAfter = session.Boss.Health;
            int budgetAfter = session.BossActionBudget;
            Prepare(session);
            bool nextHeroCanMove = session.CanCurrentHeroMove;
            PlayHeroTurns(session);
            PendingBossAction first = Prepare(session);

            // Assert
            Assert.That(healthAfter, Is.EqualTo(health));
            Assert.That(shieldAfter, Is.EqualTo(shield));
            Assert.That(bossHealthAfter, Is.EqualTo(bossHealth));
            Assert.That(budgetAfter, Is.EqualTo(budget));
            Assert.That(nextHeroCanMove, Is.True, "Nadie gasta su movimiento.");
            Assert.That(first.Kind, Is.EqualTo(BossActionKind.Attack));
            Assert.That(first.ActionNumber, Is.EqualTo(1), "El golpe no gasta ninguna acción del presupuesto.");
        }

        [Test]
        public void Quake_OnePhaseEnteredAcrossTwoThresholdsInOneBlow_HappensOnlyOnce()
        {
            // Arrange: el primer golpe de h0 (600 de 10000) cruza 0,97 y 0,95 a la vez.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, QuakePhase(0.97f), QuakePhase(0.95f)));
            PlayUntilATurnEntersAPhase(session);

            // Act
            List<BossActionKind> afterTheTurn = RunBossStepKinds(session);
            PlayHeroTurns(session);
            List<BossActionKind> judgeTurn = RunBossStepKinds(session);
            PlayHeroTurns(session);
            List<BossActionKind> nextJudgeTurn = RunBossStepKinds(session);

            // Assert
            Assert.That(session.Boss.PhaseIndex, Is.EqualTo(1));
            Assert.That(afterTheTurn, Is.EqualTo(new[] { BossActionKind.Quake }));
            Assert.That(judgeTurn, Has.No.Member(BossActionKind.Quake));
            Assert.That(nextJudgeTurn, Has.No.Member(BossActionKind.Quake));
        }

        [Test]
        public void Phase_WithoutQuakeFlag_NeverStrikesTheGround()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, QuakePhase(0.75f, quake: false)));
            PlayUntilATurnEntersAPhase(session);

            // Act
            CombatPhase afterTheTurn = session.Phase;
            PlayHeroTurns(session);
            List<BossActionKind> judgeTurn = RunBossStepKinds(session);

            // Assert
            Assert.That(afterTheTurn, Is.EqualTo(CombatPhase.PlayerAction), "Sin golpe, el turno siguiente empieza enseguida.");
            Assert.That(judgeTurn, Has.No.Member(BossActionKind.Quake));
            for (int i = 0; i < party.Count; i++) Assert.That(board.SlotOf(party[i]), Is.EqualTo(i));
        }

        [Test]
        public void Quake_BlowThatKillsTheBossOnTheThreshold_EndsInVictoryWithoutAStrike()
        {
            // Arrange: 50 PV, fase al 50 %, h0 pega 600.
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
        public void Quake_BoardWithNowhereToLand_IsSkippedAndTheNextTurnFollows()
        {
            // Arrange
            List<HeroCombatantState> party = StrongParty();
            CombatSession session = StartCombat(party, new EmptyBoard(), QuakeBoss(10000, 1000, QuakePhase(0.75f)));
            PlayUntilATurnEntersAPhase(session);

            // Act
            CombatPhase afterTheTurn = session.Phase;
            HeroCombatantState next = session.CurrentHero;
            PlayHeroTurns(session);
            List<BossActionKind> judgeTurn = RunBossStepKinds(session);

            // Assert
            Assert.That(afterTheTurn, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(next, Is.SameAs(party[1]));
            Assert.That(judgeTurn, Is.EqualTo(new[] { BossActionKind.Attack, BossActionKind.Attack }));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
        }

        // ------------------------------------------------------------------ DAI-45: cadenas al entrar en la fase

        [Test]
        public void PhaseThatChainsOnEnter_ChainsRightAfterTheQuakeAndTheJudgesNextTurnOpensWithTheChargedStrike()
        {
            // Arrange: intervalo 1000, así el ciclo de siempre nunca golpearía. h0 cruza el 75 % en la ronda 4.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, ChainingPhase(0.75f)));
            var events = new List<CombatEvent>();
            session.EventRaised += events.Add;

            // Act
            PlayUntilATurnEntersAPhase(session);
            int round = session.Round;
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");
            PendingBossAction chain = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(chain), "Cadenas");
            PendingBossAction afterChain = Prepare(session);
            HeroCombatantState next = session.CurrentHero;
            bool nextCanMove = session.CanCurrentHeroMove;
            int roundAfterChain = session.Round;
            int turnsUntilStrike = session.Boss.TurnsUntilStrike;
            PlayHeroTurns(session);
            PendingBossAction first = Prepare(session);

            // Assert
            Assert.That(quake.Kind, Is.EqualTo(BossActionKind.Quake));
            Assert.That(chain.Kind, Is.EqualTo(BossActionKind.Chain));
            Assert.That(chain.ActionNumber, Is.EqualTo(0), "Encadenar no gasta acciones.");
            Assert.That(chain.Targets.Count, Is.EqualTo(2), "Ata a las dos de la fase.");
            int lastLanding = events.FindLastIndex(e => e.Type == CombatEventType.BossQuake);
            int firstChain = events.FindIndex(e => e.Type == CombatEventType.Chain);
            Assert.That(lastLanding, Is.GreaterThanOrEqualTo(0));
            Assert.That(firstChain, Is.GreaterThan(lastLanding), "Encadena cuando las cartas ya cayeron.");
            Assert.That(afterChain, Is.Null, "Tras las cadenas sigue la ronda.");
            Assert.That(next, Is.SameAs(party[1]));
            Assert.That(roundAfterChain, Is.EqualTo(round));
            // Con azar máximo las cadenas caen en h1 y h2: h1 juega encadenado.
            Assert.That(chain.Targets, Does.Contain(party[1]));
            Assert.That(nextCanMove, Is.False, "El encadenado no se mueve en su turno.");
            Assert.That(turnsUntilStrike, Is.EqualTo(1));
            Assert.That(first.Kind, Is.EqualTo(BossActionKind.ChargedStrike));
            Assert.That(first.ActionNumber, Is.EqualTo(1));
            Assert.That(first.Targets, Is.EquivalentTo(chain.Targets));
        }

        [Test]
        public void PhaseThatChainsOnEnter_KeepsWhoeverIsAlreadyChainedAndAddsOthersUpToThePhaseChains()
        {
            // Arrange: intervalo 4 -> el jefe ata a uno al cerrar su turno 3; la fase entra en la ronda 4 con ese ya atado.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 4, ChainingPhase(0.75f)));
            PlayUntilATurnEntersAPhase(session);
            HeroCombatantState alreadyChained = party.Single(h => h.IsChained);

            // Act
            Succeeds(session.ResolvePendingBossAction(Prepare(session)), "Golpe al suelo");
            PendingBossAction chain = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(chain), "Cadenas");
            Prepare(session);
            PlayHeroTurns(session);
            PendingBossAction strike = Prepare(session);

            // Assert
            Assert.That(chain.Kind, Is.EqualTo(BossActionKind.Chain));
            Assert.That(chain.Targets.Count, Is.EqualTo(1), "Solo falta uno para las dos cadenas de la fase.");
            Assert.That(chain.Targets, Has.No.Member(alreadyChained));
            Assert.That(strike.Kind, Is.EqualTo(BossActionKind.ChargedStrike));
            Assert.That(strike.Targets.Count, Is.EqualTo(2));
            Assert.That(strike.Targets, Does.Contain(alreadyChained));
        }

        [Test]
        public void PhaseThatChainsOnEnter_EnteredByTheLastHeroOfTheRound_OpensTheJudgesTurnRightAfterWithTheChargedStrike()
        {
            // Arrange: h2, el último de la ronda 1, cruza el 93 %.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 1000, ChainingPhase(0.93f)));

            // Act
            HeroCombatantState striker = PlayUntilATurnEntersAPhase(session);
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe al suelo");
            PendingBossAction chain = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(chain), "Cadenas");
            PendingBossAction first = Prepare(session);
            List<BossActionKind> judgeTurn = RunBossStepKinds(session);

            // Assert
            Assert.That(striker, Is.SameAs(party[2]));
            Assert.That(quake.Kind, Is.EqualTo(BossActionKind.Quake));
            Assert.That(chain.Kind, Is.EqualTo(BossActionKind.Chain));
            Assert.That(first.Kind, Is.EqualTo(BossActionKind.ChargedStrike), "El Juicio cae en ese mismo turno del Juez.");
            Assert.That(first.ActionNumber, Is.EqualTo(1));
            Assert.That(first.Targets, Is.EquivalentTo(chain.Targets));
            Assert.That(judgeTurn, Is.EqualTo(new[] { BossActionKind.ChargedStrike, BossActionKind.Attack }));
            Assert.That(CountChained(session), Is.EqualTo(0), "El Juicio rompe las cadenas.");
            Assert.That(session.Round, Is.EqualTo(2));
        }

        [Test]
        public void PhaseThatChainsOnEnter_WithNowhereForTheQuakeToLand_StillChainsWhenTheTurnEnds()
        {
            // Arrange: sin casillas no hay golpe al suelo.
            List<HeroCombatantState> party = StrongParty();
            CombatSession session = StartCombat(party, new EmptyBoard(), QuakeBoss(10000, 1000, ChainingPhase(0.75f)));
            PlayUntilATurnEntersAPhase(session);

            // Act
            CombatPhase afterTheTurn = session.Phase;
            PendingBossAction chain = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(chain), "Cadenas");
            Prepare(session);
            HeroCombatantState next = session.CurrentHero;
            PlayHeroTurns(session);
            PendingBossAction first = Prepare(session);

            // Assert
            Assert.That(afterTheTurn, Is.EqualTo(CombatPhase.BossTurn), "Las cadenas van entre dos turnos de héroe.");
            Assert.That(chain.Kind, Is.EqualTo(BossActionKind.Chain));
            Assert.That(chain.Targets.Count, Is.EqualTo(2));
            Assert.That(next, Is.SameAs(party[1]));
            Assert.That(first.Kind, Is.EqualTo(BossActionKind.ChargedStrike));
            Assert.That(first.Targets, Is.EquivalentTo(chain.Targets));
        }

        [Test]
        public void PhaseThatChainsOnEnter_AfterItsChargedStrike_TheCycleRunsOnFromThatStrike()
        {
            // Arrange: intervalo 3. Sin la fase, el jefe encadenaría al cerrar su turno 2 y golpearía en el 3. La fase
            // entra con h2 en la ronda 1, así el turno 1 abre con el Juicio y el ciclo vuelve a contar desde ahí.
            List<HeroCombatantState> party = StrongParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, QuakeBoss(10000, 3, ChainingPhase(0.93f)));
            PlayUntilATurnEntersAPhase(session);
            List<BossActionKind> opening = RunBossStepKinds(session); // golpe al suelo, cadenas y el turno 1

            // Act: los turnos 2, 3 y 4 del Juez
            var turns = new List<List<BossActionKind>>();
            var chainedAfter = new List<int>();
            for (int turn = 2; turn <= 4; turn++)
            {
                PlayHeroTurns(session);
                turns.Add(RunBossStepKinds(session));
                chainedAfter.Add(CountChained(session));
            }

            // Assert
            Assert.That(opening, Is.EqualTo(new[]
                { BossActionKind.Quake, BossActionKind.Chain, BossActionKind.ChargedStrike, BossActionKind.Attack }));
            Assert.That(turns[0], Is.EqualTo(new[] { BossActionKind.Attack, BossActionKind.Attack }), "Turno 2: normal.");
            Assert.That(chainedAfter[0], Is.EqualTo(0));
            Assert.That(turns[1], Is.EqualTo(new[] { BossActionKind.Attack, BossActionKind.Attack, BossActionKind.Chain }),
                "Turno 3: cierra encadenando.");
            Assert.That(chainedAfter[1], Is.EqualTo(2));
            Assert.That(turns[2].First(), Is.EqualTo(BossActionKind.ChargedStrike), "Turno 4: el Juicio.");
            Assert.That(chainedAfter[2], Is.EqualTo(0));
        }

        [Test]
        public void DefaultCatalog_TheJudgesSecondPhase_ChainsOnEnterInCodeAndAsset()
        {
            // Arrange: el asset que juega el juego y los valores por defecto del código (DAI-45).
            CombatCatalog asset = CombatCatalog.LoadDefault();
            Assert.That(asset, Is.Not.Null, "No se encontró Resources/CombatData/DefaultCombatCatalog.");

            // Act
            BossPhaseDefinition inCode = _catalog.Boss.Phases.FirstOrDefault();
            BossPhaseDefinition inAsset = asset.Boss.Phases.FirstOrDefault();

            // Assert
            Assert.That(inCode, Is.Not.Null, "El Juez del código tiene su fase 2.");
            Assert.That(inAsset, Is.Not.Null, "El Juez del asset tiene su fase 2.");
            Assert.That(inCode.ChainOnEnter, Is.True);
            Assert.That(inAsset.ChainOnEnter, Is.True);
            Assert.That(inAsset.ChainTargets, Is.EqualTo(inCode.ChainTargets));
        }
    }
}
