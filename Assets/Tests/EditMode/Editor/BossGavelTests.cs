using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// DAI-28: al 30 % de vida el Juez golpea el suelo otra vez y rompe casillas con sus mazos. Primero la regla pura
    /// (<see cref="BossGavelRule"/>), luego su momento en <see cref="CombatSession"/> sobre un tablero en memoria
    /// (<see cref="QuakeBoard"/>) y por último el tablero de verdad (<see cref="BoardCombatAdapter"/>, <see cref="BoardSlot"/>).
    /// </summary>
    public class BossGavelTests
    {
        private const int Sections = 3;
        private const int PerSection = 5;
        private const int SlotCount = Sections * PerSection;
        private const int JudgeHealth = 1000;
        private const int Threshold = 300;

        private CombatCatalog _catalog;
        private readonly List<GameObject> _objects = new List<GameObject>();

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_catalog);
            for (int i = 0; i < _objects.Count; i++) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
        }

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

        // ------------------------------------------------------------------ regla pura

        private static List<QuakeSlot> Slots(IDictionary<int, HeroCombatantState> occupants, params int[] effects)
        {
            var slots = new List<QuakeSlot>();
            for (int id = 0; id < SlotCount; id++)
                slots.Add(new QuakeSlot(id, occupants.TryGetValue(id, out HeroCombatantState hero) ? hero : null, false,
                    effects.Contains(id), id / PerSection));
            return slots;
        }

        [Test]
        public void TryPlan_AnySeed_BreaksTwoEmptySlotsPerSectionAndExactlyOneIsSpecial()
        {
            for (uint seed = 1; seed <= 100; seed++)
            {
                // Arrange: un héroe en cada sección y dos especiales en cada una.
                List<HeroCombatantState> party = DefaultParty();
                var occupants = new Dictionary<int, HeroCombatantState> { { 0, party[0] }, { 5, party[1] }, { 10, party[2] } };
                List<QuakeSlot> slots = Slots(occupants, 1, 2, 6, 7, 11, 12);
                var broken = new List<int>();

                // Act
                bool planned = BossGavelRule.TryPlan(slots, 2, 1, 3, new SeededRandom(seed), broken);

                // Assert
                Assert.That(planned, Is.True, "semilla " + seed);
                Assert.That(broken, Is.Unique, "semilla " + seed);
                Assert.That(broken.Any(occupants.ContainsKey), Is.False, "semilla " + seed);
                for (int section = 0; section < Sections; section++)
                {
                    List<int> here = broken.Where(id => id / PerSection == section).ToList();
                    Assert.That(here.Count, Is.EqualTo(2), "semilla " + seed);
                    Assert.That(here.Count(id => slots[id].HasEffect), Is.EqualTo(1), "semilla " + seed);
                }
            }
        }

        [Test]
        public void TryPlan_SectionWithoutSpecials_BreaksTwoNormalOnesThere()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                // Arrange: especiales en las secciones 0 y 2; la única de la 1 está bajo una carta.
                var occupants = new Dictionary<int, HeroCombatantState> { { 7, DefaultParty()[0] } };
                List<QuakeSlot> slots = Slots(occupants, 1, 7, 11, 12);
                var broken = new List<int>();

                // Act
                BossGavelRule.TryPlan(slots, 2, 1, 3, new SeededRandom(seed), broken);

                // Assert
                List<int> middle = broken.Where(id => id / PerSection == 1).ToList();
                Assert.That(middle.Count, Is.EqualTo(2), "semilla " + seed);
                Assert.That(middle.Any(id => slots[id].HasEffect), Is.False, "semilla " + seed);
                Assert.That(broken.Count(id => slots[id].HasEffect), Is.EqualTo(2), "semilla " + seed);
            }
        }

        [Test]
        public void TryPlan_WhenRoomMustBeKept_DropsTheNormalOnesBeforeTheSpecialOnes()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                // Arrange: dos secciones con una especial y dos normales libres cada una.
                var slots = new List<QuakeSlot>();
                for (int id = 0; id < 6; id++) slots.Add(new QuakeSlot(id, null, false, id % 3 == 0, id / 3));
                var three = new List<int>();
                var two = new List<int>();
                var one = new List<int>();

                // Act: caben tres, dos y una rotas.
                BossGavelRule.TryPlan(slots, 2, 1, 3, new SeededRandom(seed), three);
                BossGavelRule.TryPlan(slots, 2, 1, 4, new SeededRandom(seed), two);
                BossGavelRule.TryPlan(slots, 2, 1, 5, new SeededRandom(seed), one);

                // Assert
                Assert.That(three.Count, Is.EqualTo(3), "semilla " + seed);
                Assert.That(three.Count(id => slots[id].HasEffect), Is.EqualTo(2), "semilla " + seed);
                Assert.That(two, Is.EquivalentTo(new[] { 0, 3 }), "semilla " + seed);
                Assert.That(one.Count, Is.EqualTo(1), "semilla " + seed);
                Assert.That(slots[one[0]].HasEffect, Is.True, "semilla " + seed);
            }
        }

        [Test]
        public void TryPlan_FallenHeroOrBlockedSlot_NeverBreaks()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                // Arrange: en la sección 0 un caído, dos bloqueadas y una sola libre.
                HeroCombatantState fallen = DefaultParty()[0];
                fallen.SetHealth(0);
                var slots = new List<QuakeSlot>
                {
                    new QuakeSlot(0, fallen, false, false),
                    new QuakeSlot(1, null, true, false),
                    new QuakeSlot(2, null, true, false),
                    new QuakeSlot(3, null, false, false)
                };
                var broken = new List<int>();

                // Act
                BossGavelRule.TryPlan(slots, 2, 1, 0, new SeededRandom(seed), broken);

                // Assert: se rompe la que hay.
                Assert.That(broken, Is.EqualTo(new[] { 3 }), "semilla " + seed);
            }
        }

        [Test]
        public void TryPlan_OnlySpecialSlotsLeft_BreaksOne()
        {
            // Arrange
            var slots = new List<QuakeSlot> { new QuakeSlot(0, null, false, true), new QuakeSlot(1, null, false, true) };
            var broken = new List<int>();

            // Act
            BossGavelRule.TryPlan(slots, 2, 1, 0, new MinRandom(), broken);

            // Assert
            Assert.That(broken.Count, Is.EqualTo(1));
        }

        [Test]
        public void TryPlan_FewEmptySlots_KeepsOnePerLivingHero()
        {
            // Arrange: cuatro libres en dos secciones, tres deben quedar.
            var slots = new List<QuakeSlot>();
            for (int id = 0; id < 4; id++) slots.Add(new QuakeSlot(id, null, false, false, id / 2));
            var broken = new List<int>();

            // Act
            bool planned = BossGavelRule.TryPlan(slots, 2, 1, 3, new MaxRandom(), broken);
            bool none = BossGavelRule.TryPlan(slots, 2, 1, 4, new MaxRandom(), new List<int>());

            // Assert
            Assert.That(planned, Is.True);
            Assert.That(broken.Count, Is.EqualTo(1));
            Assert.That(none, Is.False, "Sin sitio de sobra no se rompe nada.");
        }

        // ------------------------------------------------------------------ sesión

        private static BossLifeEventDefinition Event30(bool quake = true)
            => new BossLifeEventDefinition("Sentencia de prueba", 0.3f, quake, 2, 1);

        private static BossDefinition Judge(params BossPhaseDefinition[] phases)
            => new BossDefinition("jefe_prueba", "Jefe de prueba", JudgeHealth, new DiceSpec(2, 8), "Golpe", 1000, 1, "Golpe de prueba", phases)
                .WithLifeEvents(Event30());

        private static SlotEffectDefinition Potencia() => new SlotEffectDefinition(
            "potencia_test", "Potencia", Color.magenta, new DiceSpec(1, 2),
            new CombatEffectDefinition(CombatEffectKind.NextRollBonus, EffectAmountMode.Fixed, 2));

        private static QuakeBoard BoardFor(IReadOnlyList<HeroCombatantState> party)
        {
            var board = new QuakeBoard(SlotCount, PerSection);
            for (int i = 0; i < party.Count; i++) board.Put(party[i], i * PerSection);
            return board;
        }

        private CombatSession StartCombat(IReadOnlyList<HeroCombatantState> party, ICombatSpatialService board, BossDefinition judge)
            => Start(_catalog, party, judge, random: new MaxRandom(), spatial: board);

        /// <summary>Deja al Juez en <paramref name="from"/> PV y un golpe del héroe activo lo baja a <paramref name="to"/>.</summary>
        private static void Hit(CombatSession session, int from, int to)
        {
            session.Boss.SetHealth(from);
            session.ApplyDamage(session.CurrentHero, session.Boss, from - to, DamageType.True);
        }

        private static void EndTurn(CombatSession session) => Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");

        private static PendingBossAction Prepare(CombatSession session)
        {
            Succeeds(session.PrepareNextBossAction(), "Preparar acción del jefe");
            return session.PendingBossAction;
        }

        /// <summary>Resuelve los pasos del Juez hasta que juega un héroe (o termina el combate) y devuelve la clase de cada uno.</summary>
        private static List<BossActionKind> RunSteps(CombatSession session)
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
        public void JudgeAtExactlyTheThreshold_WhenTheTurnEnds_StrikesThenBreaksThenTheRoundGoesOn()
        {
            // Arrange
            List<HeroCombatantState> party = DefaultParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, Judge());
            var events = new List<CombatEvent>();
            session.EventRaised += events.Add;

            // Act
            Hit(session, Threshold + 1, Threshold);
            CombatPhase duringTheTurn = session.Phase;
            EndTurn(session);
            PendingBossAction quake = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(quake), "Golpe");
            PendingBossAction gavels = Prepare(session);
            Succeeds(session.ResolvePendingBossAction(gavels), "Sentencia");
            PendingBossAction after = Prepare(session);

            // Assert
            Assert.That(duringTheTurn, Is.EqualTo(CombatPhase.PlayerAction), "El evento espera a que termine el turno.");
            Assert.That(quake.Kind, Is.EqualTo(BossActionKind.Quake));
            Assert.That(gavels.Kind, Is.EqualTo(BossActionKind.Gavel));
            Assert.That(gavels.ActionNumber, Is.EqualTo(0));
            Assert.That(gavels.Roll, Is.Null);
            Assert.That(gavels.Purpose, Is.EqualTo("Sentencia de prueba"));
            Assert.That(after, Is.Null);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.CurrentHero, Is.SameAs(party[1]));
            Assert.That(session.Boss.TurnsTaken, Is.EqualTo(0), "No gasta el turno del Juez.");
            Assert.That(session.Boss.PhaseIndex, Is.EqualTo(-1), "No es una fase.");
            Assert.That(events.Any(e => e.Type == CombatEventType.PhaseChange), Is.False);
            Assert.That(events.Single(e => e.Type == CombatEventType.BossGavel).Amount, Is.EqualTo(6));
            Assert.That(board.Broken.Count, Is.EqualTo(6));
            for (int i = 0; i < party.Count; i++)
            {
                Assert.That(board.Broken, Has.No.Member(board.SlotOf(party[i])), "No se rompe una casilla con carta.");
                Assert.That(party[i].Health, Is.EqualTo(party[i].MaxHealth));
                Assert.That(party[i].Shield, Is.EqualTo(0));
            }
        }

        [Test]
        public void JudgeJustAboveTheThreshold_NothingHappens()
        {
            // Arrange
            List<HeroCombatantState> party = DefaultParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, Judge());

            // Act
            Hit(session, Threshold + 2, Threshold + 1);
            EndTurn(session);

            // Assert
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(board.Broken, Is.Empty);
        }

        [Test]
        public void LastHeroOfTheRound_TheEventComesBeforeTheJudgesTurnWhichThenRunsWhole()
        {
            // Arrange
            List<HeroCombatantState> party = DefaultParty();
            CombatSession session = StartCombat(party, BoardFor(party), Judge());
            EndTurn(session);
            EndTurn(session);

            // Act
            Hit(session, Threshold + 1, Threshold - 5);
            EndTurn(session);
            List<BossActionKind> steps = RunSteps(session);

            // Assert
            Assert.That(steps, Is.EqualTo(new[] { BossActionKind.Quake, BossActionKind.Gavel, BossActionKind.Attack, BossActionKind.Attack }));
            Assert.That(session.Round, Is.EqualTo(2));
        }

        [Test]
        public void OneTurnThatCrossesThePhaseAndTheEvent_StrikesOnceThenBreaksThenChains()
        {
            // Arrange: los dos umbrales entre dos de recompensa (40 y 20 %), para que el turno no abra una.
            List<HeroCombatantState> party = DefaultParty();
            CombatSession session = StartCombat(party, BoardFor(party),
                Judge(new BossPhaseDefinition("Fase", 0.35f, new DiceSpec(3, 8), 2, 0, true, 0, chainOnEnter: true)));

            // Act
            Hit(session, 360, 290);
            EndTurn(session);
            List<BossActionKind> steps = RunSteps(session);

            // Assert
            Assert.That(steps, Is.EqualTo(new[] { BossActionKind.Quake, BossActionKind.Gavel, BossActionKind.Chain }));
            Assert.That(session.CurrentHero, Is.SameAs(party[1]));
        }

        [Test]
        public void EventWithNowhereForTheCardsToLand_StillBreaks()
        {
            // Arrange: la única casilla normal libre de cada carta es la suya; las demás son especiales.
            List<HeroCombatantState> party = DefaultParty();
            QuakeBoard board = BoardFor(party);
            for (int id = 0; id < SlotCount; id++)
                if (id % PerSection != 0) board.AddEffect(id, Potencia());
            CombatSession session = StartCombat(party, new StuckBoard(board), Judge());

            // Act
            Hit(session, Threshold + 1, Threshold);
            EndTurn(session);
            List<BossActionKind> steps = RunSteps(session);

            // Assert
            Assert.That(steps, Is.EqualTo(new[] { BossActionKind.Gavel }));
            Assert.That(board.Broken.Count, Is.EqualTo(3), "Una especial por sección.");
        }

        /// <summary>Un tablero en el que, para el golpe, las casillas de las cartas están ocupadas por algo ajeno: nadie puede caer.</summary>
        private sealed class StuckBoard : EmptyBoard
        {
            private readonly QuakeBoard _inner;
            public StuckBoard(QuakeBoard inner) => _inner = inner;

            public override void FillQuakeSlots(List<QuakeSlot> results)
            {
                var all = new List<QuakeSlot>();
                _inner.FillQuakeSlots(all);
                results.Clear();
                foreach (QuakeSlot slot in all)
                    results.Add(new QuakeSlot(slot.Id, null, slot.IsBlocked || slot.Occupant != null, slot.HasEffect, slot.Section));
            }

            public override int BreakSlots(IReadOnlyList<int> slotIds) => _inner.BreakSlots(slotIds);
        }

        [Test]
        public void BlowThatKillsTheJudge_EndsInVictoryWithoutTheEvent()
        {
            // Arrange
            List<HeroCombatantState> party = DefaultParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, Judge());

            // Act
            Hit(session, Threshold + 1, 0);

            // Assert
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.Victory));
            Assert.That(session.PrepareNextBossAction().Succeeded, Is.False);
            Assert.That(board.Broken, Is.Empty);
        }

        [Test]
        public void SecondBlowUnderTheThreshold_TheEventDoesNotRepeat()
        {
            // Arrange
            List<HeroCombatantState> party = DefaultParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, Judge());
            Hit(session, Threshold + 1, Threshold);
            EndTurn(session);
            RunSteps(session);
            int broken = board.Broken.Count;

            // Act
            Hit(session, Threshold + 50, Threshold - 10);
            EndTurn(session);

            // Assert
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(board.Broken.Count, Is.EqualTo(broken));
        }

        [TestCase(1)]
        [TestCase(2)]
        public void ThresholdReachedInTheJudgesOwnTurn_PlaysBeforeHisNextActionAndInTheSameTurn(int afterAction)
        {
            // Arrange: con tres héroes el Juez tiene dos acciones.
            List<HeroCombatantState> party = DefaultParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, Judge());
            for (int i = 0; i < party.Count; i++) EndTurn(session);
            var kinds = new List<BossActionKind>();
            for (int i = 1; i <= afterAction; i++)
            {
                PendingBossAction attack = Prepare(session);
                // El daño llega mientras el ataque está en el aire.
                if (i == afterAction)
                {
                    session.Boss.SetHealth(Threshold + 1);
                    session.ApplyDamage(party[0], session.Boss, 1, DamageType.True);
                }
                kinds.Add(attack.Kind);
                Succeeds(session.ResolvePendingBossAction(attack), "Ataque");
            }

            // Act
            int round = session.Round;
            kinds.AddRange(RunSteps(session));

            // Assert
            var expected = new List<BossActionKind> { BossActionKind.Attack, BossActionKind.Attack };
            expected.InsertRange(afterAction, new[] { BossActionKind.Quake, BossActionKind.Gavel });
            Assert.That(kinds, Is.EqualTo(expected));
            Assert.That(round, Is.EqualTo(1), "El turno del Juez no se cierra con pasos pendientes.");
            Assert.That(session.Round, Is.EqualTo(2));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
        }

        [Test]
        public void SpecialSlotThatBreaks_LosesItsEffectWithoutAnybodyReceivingIt()
        {
            // Arrange: solo hay especiales libres, así que se rompe una por sección.
            List<HeroCombatantState> party = DefaultParty();
            QuakeBoard board = BoardFor(party);
            for (int id = 0; id < SlotCount; id++)
                if (id % PerSection != 0) board.AddEffect(id, Potencia());
            CombatSession session = StartCombat(party, board, Judge());

            // Act
            Hit(session, Threshold + 1, Threshold);
            EndTurn(session);
            RunSteps(session);

            // Assert
            Assert.That(board.Broken, Is.Not.Empty);
            foreach (int slot in board.Broken) Assert.That(board.HasEffectAt(slot), Is.False);
            Assert.That(board.ConsumedCount, Is.EqualTo(0));
        }

        [Test]
        public void JudgeWithoutLifeEvents_PlaysAsBefore()
        {
            // Arrange
            List<HeroCombatantState> party = DefaultParty();
            QuakeBoard board = BoardFor(party);
            CombatSession session = StartCombat(party, board, PassiveBoss(JudgeHealth));

            // Act
            Hit(session, Threshold + 1, Threshold);
            EndTurn(session);

            // Assert
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(board.Broken, Is.Empty);
        }

        [Test]
        public void DefaultCatalog_TheJudgesEventAtThirtyPercent_IsTheSameInCodeAndAsset()
        {
            // Arrange
            CombatCatalog asset = CombatCatalog.LoadDefault();
            Assert.That(asset, Is.Not.Null, "No se encontró Resources/CombatData/DefaultCombatCatalog.");

            foreach (BossDefinition judge in new[] { _catalog.Boss, asset.Boss })
            {
                // Act
                BossLifeEventDefinition lifeEvent = judge.LifeEvents.Single();

                // Assert
                Assert.That(lifeEvent.HealthThreshold, Is.EqualTo(0.3f));
                Assert.That(lifeEvent.Quake, Is.True);
                Assert.That(lifeEvent.CardsOnSpecial, Is.EqualTo(0));
                Assert.That(lifeEvent.GavelsPerSection, Is.EqualTo(2));
                Assert.That(lifeEvent.GavelSpecialsPerSection, Is.EqualTo(1));
                Assert.That(lifeEvent.GavelName, Is.EqualTo("Sentencia"));
            }
        }

        // ------------------------------------------------------------------ el tablero del juego

        private T Make<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _objects.Add(go);
            return go.AddComponent<T>();
        }

        [Test]
        public void BrokenSlot_RefusesCardsIsBlockedForTheStrikeAndNeverGetsAnEffectAgain()
        {
            // Arrange: tres casillas en una sección; todas menos la primera reciben efecto.
            BoardManager3D board = Make<BoardManager3D>("Tablero");
            var slots = new List<BoardSlot>();
            for (int i = 0; i < 3; i++)
            {
                slots.Add(Make<BoardSlot>("Casilla_" + i));
                board.Register(slots[i]);
            }
            Card3D card = Make<BoxCollider>("Carta").gameObject.AddComponent<Card3D>();
            var adapter = new BoardCombatAdapter(board);
            adapter.SpawnRoundEffects(new[] { Potencia() }, new MinRandom());
            var snapshot = new List<QuakeSlot>();
            adapter.FillQuakeSlots(snapshot);
            int special = snapshot.First(s => s.HasEffect).Id;
            bool acceptedBefore = slots[special].CanAccept(card);

            // Act
            int broken = adapter.BreakSlots(new[] { special, special });
            adapter.RegenerateSlotEffects(new[] { Potencia() }, new MinRandom());
            adapter.FillQuakeSlots(snapshot);

            // Assert
            Assert.That(acceptedBefore, Is.True);
            Assert.That(broken, Is.EqualTo(1), "Romper dos veces la misma casilla cuenta una.");
            Assert.That(slots[special].IsBroken, Is.True);
            Assert.That(slots[special].LooksBroken, Is.False, "El aspecto cambia con el mazo, no con la regla.");
            Assert.That(slots[special].CanAccept(card), Is.False);
            Assert.That(board.TryPlace(card, slots[special]), Is.False);
            Assert.That(snapshot.Single(s => s.Id == special).IsBlocked, Is.True);
            Assert.That(adapter.TryGetSlotEffect(slots[special], out _), Is.False);
            Assert.That(snapshot.Count(s => s.HasEffect), Is.EqualTo(2), "Las sanas sí se rellenan.");

            adapter.ShowBrokenSlots();
            slots[special].SetHighlight(BoardSlot.Highlight.Valid);
            slots[special].SetSpecialEffectColor(Color.red);
            Assert.That(slots[special].LooksBroken, Is.True);
            Assert.That(slots[special].HasSpecialEffect, Is.False, "Una casilla rota no vuelve a encenderse.");
            Assert.That(slots.Count(s => s.LooksBroken), Is.EqualTo(1));
        }

        [Test]
        public void AfterTheGavels_MovingToASpecialSlot_LeavesTheOtherSpecialOnesWithTheirEffectAndColour()
        {
            // Arrange: dos secciones de cuatro casillas con dos especiales cada una; se rompen dos por sección.
            BoardManager3D board = Make<BoardManager3D>("Tablero");
            var slots = new List<BoardSlot>();
            foreach (string name in new[] { "Seccion_A", "Seccion_B" })
            {
                BoardSection section = Make<BoardSection>(name);
                for (int i = 0; i < 4; i++)
                {
                    BoardSlot slot = Make<BoardSlot>(name + "_" + i);
                    var serialized = new SerializedObject(slot);
                    serialized.FindProperty("halo").objectReferenceValue = Make<MeshRenderer>("Halo");
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    slot.Initialize(section, new Vector2Int(i, 0));
                    board.Register(slot);
                    slots.Add(slot);
                }
            }
            var adapter = new BoardCombatAdapter(board);
            adapter.SlotEffectSpawned += (slot, effect) => slot.SetSpecialEffectColor(effect.Color);
            adapter.SpawnRoundEffects(new[] { Potencia() }, new MinRandom());
            var snapshot = new List<QuakeSlot>();
            adapter.FillQuakeSlots(snapshot);
            var broken = new List<int>();
            BossGavelRule.TryPlan(snapshot, 2, 1, 1, new MinRandom(), broken);
            adapter.BreakSlots(broken);
            adapter.ShowBrokenSlots();
            List<BoardSlot> special = slots.Where(s => s.HasSpecialEffect).ToList();
            HeroCombatantState hero = DefaultParty()[0];
            Card3D card = Make<BoxCollider>("Carta").gameObject.AddComponent<Card3D>();
            adapter.Register(hero, card);

            // Act
            board.HighlightValidFor(card, true);
            bool moved = board.TryPlace(card, special[0]);
            board.ClearHighlights();
            SlotEffectDefinition taken = adapter.ConsumeEffect(hero);

            // Assert
            Assert.That(special.Count, Is.EqualTo(2), "Una especial por sección sigue entera tras los mazos.");
            Assert.That(moved, Is.True);
            Assert.That(taken, Is.Not.Null);
            Assert.That(special[0].HasSpecialEffect, Is.False);
            Assert.That(special[1].HasSpecialEffect, Is.True);
            Assert.That(special[1].ActiveSpecialEffectColor, Is.EqualTo(Potencia().Color));
            Assert.That(adapter.TryGetSlotEffect(special[1], out _), Is.True);
        }
    }
}
