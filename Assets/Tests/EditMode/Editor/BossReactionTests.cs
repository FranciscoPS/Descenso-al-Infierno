using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// La reacción al golpe del Juez (DAI-37): con el golpe ya tirado y antes de que caiga, los objetos de la mano que lo
    /// mejoran se pueden usar sobre él, o se acepta tal cual. Se prueba en el dominio: cuándo se abre (según mano, daño,
    /// escudo, Guardia, protección e inmunidad), qué hace cada objeto solo y combinado, que la previsión coincide con el
    /// golpe real y no cambia el estado, que el objeto no se gasta hasta que el jugador lo confirma (2026-12-03), que se gasta
    /// una vez y el daño cae una vez, y el caso de varios héroes y de varias acciones. El Juez tira 3d8 con las caras fijadas a mano (dados físicos del jefe) y el azar mínimo hace
    /// que siempre golpee al primer héroe vivo; el multiplicador base es ×10 (el golpe de 12 vale 120).
    /// </summary>
    public class BossReactionTests
    {
        // Caras de 3d8: el total por el multiplicador base (×10) es el golpe.
        private static int[] Faces12 => new[] { 4, 4, 4 };   // 12 × 10 = 120
        private static int[] Faces23 => new[] { 8, 8, 7 };   // 23 × 10 = 230
        private static int[] Faces24 => new[] { 8, 8, 8 };   // 24 × 10 = 240

        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        // ------------------------------------------------------------------ ayudas

        /// <summary>
        /// Tres héroes de 1000 PV (la sesión exige tres) y un Juez de 3d8 con dados físicos; juega los turnos de los
        /// héroes hasta el turno del Juez. Con el azar mínimo golpea al primer héroe vivo: <c>Heroes[0]</c>.
        /// </summary>
        private CombatSession AtBossTurn(int chargedStrikeInterval = 1000)
        {
            List<HeroCombatantState> party = Party(Hero("mago", 3), Hero("golem", 2), Hero("ahorcado", 1));
            CombatSession session = Start(_catalog, party, HittingBoss(chargedStrikeInterval), physicalBossRolls: true);
            PlayHeroTurns(session);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn));
            return session;
        }

        /// <summary>Pone al primer héroe con esos PV, deja en la mano solo esos objetos y deja tirado el golpe del Juez con esas caras.</summary>
        private static PendingBossAction JudgeThrows(CombatSession session, int[] faces, int health, params CombatItemKind[] hand)
        {
            session.Heroes[0].SetHealth(health);
            SetHand(session, hand);
            return ThrowJudge(session, faces);
        }

        private static List<CombatEvent> CaptureEvents(CombatSession session)
        {
            var events = new List<CombatEvent>();
            session.EventRaised += events.Add;
            return events;
        }

        // ------------------------------------------------------------------ cuándo se abre (AC-1)

        [Test]
        public void TryOpenBossReaction_OpensWhenTheLightFragmentWouldSaveAHeroWhoFalls()
        {
            // Arrange: 90 PV frente a 120 (12 × 10): cae; con el Fragmento queda con 10
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.True);
            Assert.That(session.IsBossReactionOpen, Is.True);
            Assert.That(session.Reaction.GetOption(CombatItemKind.LightFragment).Helps, Is.True);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn), "La reacción no cambia de fase.");
        }

        [Test]
        public void TryOpenBossReaction_DoesNotOpenForTheLightFragmentWhenTheHitDoesNotKill()
        {
            // Arrange: 220 PV − 120 = 100: no cae, así que el Fragmento no mejora nada
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces12, 220, CombatItemKind.LightFragment);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.False);
            Assert.That(session.Reaction, Is.Null);
            Assert.That(session.IsBossReactionOpen, Is.False);
        }

        [Test]
        public void TryOpenBossReaction_OpensForPoisonWhenTheHitHurts()
        {
            // Arrange: 220 PV: con el veneno el golpe vale 70 (7 × 10) y quedan 150 en vez de 100
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces12, 220, CombatItemKind.Poison);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.True);
            Assert.That(session.Reaction.GetOption(CombatItemKind.Poison).Helps, Is.True);
        }

        [Test]
        public void TryOpenBossReaction_DoesNotOpenWhenTheShieldAbsorbsTheWholeHit()
        {
            // Arrange: 120 de escudo se tragan los 120 del golpe: no pierde PV, y solo cuentan los PV
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces12, 220, CombatItemKind.Poison);
            session.Heroes[0].SetShield(120);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TryOpenBossReaction_DoesNotOpenWithAnEmptyHandOrOnlyTheRewinder(bool withRewinder)
        {
            // Arrange: el Rebobinador no reacciona (no garantiza mejorar el golpe)
            CombatSession session = AtBossTurn();
            CombatItemKind[] hand = withRewinder ? new[] { CombatItemKind.Rewinder } : new CombatItemKind[0];
            JudgeThrows(session, Faces12, 90, hand);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.False);
            Assert.That(session.Reaction, Is.Null);
        }

        [Test]
        public void TryOpenBossReaction_DoesNotOpenForAnImmuneHero()
        {
            // Arrange: la protección ya saltó y lo dejó inmune el resto del turno: el golpe no le hace nada
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            hero.GrantDeathWard(10);
            hero.TryConsumeDeathWard(out _);
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison, CombatItemKind.LightFragment, CombatItemKind.StepBack);
            Assert.That(hero.IsDamageImmune, Is.True);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.False);
        }

        [TestCase(CombatItemKind.LightFragment, false)]
        [TestCase(CombatItemKind.Poison, true)]
        public void TryOpenBossReaction_ReadsTheGuardiaWithoutSpendingIt(CombatItemKind item, bool expectedOpen)
        {
            // Arrange: 90 PV y una Guardia de 5: el golpe sale a ×5 (12 × 5 = 60) y ya no mata (queda con 30);
            // con el veneno valdría 35 ((12 − 5) × 5) y quedaría con 55
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            hero.AddIncomingBossReduction(5);
            JudgeThrows(session, Faces12, 90, item);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.EqualTo(expectedOpen));
            Assert.That(hero.IncomingBossReduction, Is.EqualTo(5), "Mirar el golpe no gasta la Guardia.");
        }

        [TestCase(CombatItemKind.LightFragment, false)]
        [TestCase(CombatItemKind.Poison, true)]
        public void TryOpenBossReaction_TreatsAHeroWhoAlreadyHasAWardByTheSameRule(CombatItemKind item, bool expectedOpen)
        {
            // Arrange: 90 PV con una protección de 10 PV: el golpe de 120 lo deja con 10. Otro Fragmento no cambia nada;
            // el veneno (70) lo deja con 20, sin gastar la protección
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            hero.GrantDeathWard(session.GetItemDefinition(CombatItemKind.LightFragment).SavedHealth);
            JudgeThrows(session, Faces12, 90, item);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.EqualTo(expectedOpen));
        }

        [Test]
        public void TryOpenBossReaction_DoesNotOpenWhenNoCombinationSavesTheHero()
        {
            // Arrange: 240 contra 80 PV: ni con el veneno y Un paso atrás juntos (24 − 15 = 9 → 90) se salva
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces24, 80, CombatItemKind.Poison, CombatItemKind.StepBack);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.False);
        }

        [Test]
        public void TryOpenBossReaction_OpensWhenTwoItemsTogetherSaveAHeroAndBothHelp()
        {
            // Arrange: 230 contra 90 PV: el veneno solo deja 180 y Un paso atrás solo 130 (los dos caen), juntos 80
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            JudgeThrows(session, Faces23, 90, CombatItemKind.Poison, CombatItemKind.StepBack);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.True);
            BossReaction reaction = session.Reaction;
            Assert.That(reaction.GetOption(CombatItemKind.Poison).Helps, Is.True);
            Assert.That(reaction.GetOption(CombatItemKind.StepBack).Helps, Is.True);
            Assert.That(reaction.GetOption(CombatItemKind.Poison).PreviewFor(hero).Falls, Is.True, "El veneno solo no lo salva (180).");
            Assert.That(reaction.GetOption(CombatItemKind.StepBack).PreviewFor(hero).Falls, Is.True, "Un paso atrás solo no lo salva (130).");
        }

        [Test]
        public void TryOpenBossReaction_NeverOpensForAChainAction()
        {
            // Arrange: intervalo 2: el primer turno del Juez es el que encadena. Tras sus dos ataques viene Encadenar (sin dados)
            CombatSession session = AtBossTurn(chargedStrikeInterval: 2);
            SetHand(session, CombatItemKind.Poison, CombatItemKind.LightFragment, CombatItemKind.StepBack);
            ThrowJudge(session, Faces12);
            LandHit(session);
            ThrowJudge(session, Faces12);
            LandHit(session);
            Succeeds(session.PrepareNextBossAction(), "Preparar Encadenar");
            Assert.That(session.PendingBossAction.Kind, Is.EqualTo(BossActionKind.Chain));

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.False);
            Assert.That(session.Reaction, Is.Null);
        }

        [Test]
        public void TryOpenBossReaction_NeverOpensForAQuake()
        {
            // Arrange: el primer ataque mete al Juez en una fase que golpea el suelo; al terminar ese turno la sesión queda
            // en BossTurn con el golpe al suelo preparado (sin dados)
            List<HeroCombatantState> party = Party(Hero("mago", 3), Hero("golem", 2), Hero("ahorcado", 1));
            var board = new QuakeBoard(6);
            for (int i = 0; i < party.Count; i++) board.Put(party[i], i);
            var phase = new BossPhaseDefinition("Fase", 0.9995f, new DiceSpec(3, 8), 1, 0, true);
            var boss = new BossDefinition("jefe_prueba", "Jefe de prueba", 10000, new DiceSpec(3, 8), "Golpe", 1000, 1, "Golpe de prueba", phase);
            CombatSession session = Start(_catalog, party, boss, spatial: board, physicalBossRolls: true);
            SetHand(session, CombatItemKind.Poison, CombatItemKind.LightFragment, CombatItemKind.StepBack);
            AttackAndEndTurn(session);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn));
            Assert.That(session.PendingBossAction, Is.Not.Null, "El golpe al suelo no se preparó.");
            Assert.That(session.PendingBossAction.Kind, Is.EqualTo(BossActionKind.Quake));

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.False);
            Assert.That(session.Reaction, Is.Null);
        }

        [Test]
        public void TryOpenBossReaction_DoesNotOpenBeforeTheJudgesRollIsResolved()
        {
            // Arrange: la acción está preparada pero los dados siguen en el aire
            CombatSession session = AtBossTurn();
            session.Heroes[0].SetHealth(90);
            SetHand(session, CombatItemKind.Poison);
            Succeeds(session.PrepareNextBossAction(), "Preparar la acción del jefe");
            Assert.That(session.PendingBossAction.Roll.IsResolved, Is.False);

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.False);
        }

        [Test]
        public void TryOpenBossReaction_DoesNotOpenOutsideTheBossTurn()
        {
            // Arrange: turno de un héroe
            CombatSession session = Start(_catalog, DefaultParty(), HittingBoss(), physicalBossRolls: true);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));

            // Act
            bool opened = session.TryOpenBossReaction();

            // Assert
            Assert.That(opened, Is.False);
            Assert.That(session.Reaction, Is.Null);
        }

        // ------------------------------------------------------------------ cada objeto, solo y combinado (AC-4, AC-5)

        [Test]
        public void UseReactionItem_PoisonLowersThePendingHitAndLeavesTheNextRollAlone()
        {
            // Arrange: 90 PV contra 120: el veneno lo deja en 70 y quedan 20
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;
            BossHitPreview before = reaction.HitOn(hero);
            BossHitPreview ifUsed = reaction.GetOption(CombatItemKind.Poison).PreviewFor(hero);

            // Act
            UseOnHit(session, CombatItemKind.Poison);
            BossHitPreview after = reaction.HitOn(hero);
            LandHit(session);

            // Assert
            Assert.That(before.Damage, Is.EqualTo(120));
            Assert.That(before.Falls, Is.True);
            Assert.That(ifUsed.Damage, Is.EqualTo(70), "(12 − 5) × 10");
            Assert.That(ifUsed.HealthAfter, Is.EqualTo(20));
            Assert.That(after.Damage, Is.EqualTo(70));
            Assert.That(after.HealthAfter, Is.EqualTo(20));
            Assert.That(hero.Health, Is.EqualTo(20));
            Assert.That(session.NextBossRollModifier, Is.EqualTo(0), "El veneno de la reacción es de esta tirada, no de la siguiente.");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn));
        }

        [Test]
        public void UseReactionItem_StepBackLowersTheHitAndHealsAfterTheImpact()
        {
            // Arrange: 90 PV contra 120: Un paso atrás deja el golpe en 20 ((12 − 10) × 10), quedan 70 y después cura el
            // dato del catálogo (100)
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            int healing = session.GetItemDefinition(CombatItemKind.StepBack).Healing;
            JudgeThrows(session, Faces12, 90, CombatItemKind.StepBack);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;
            BossHitPreview ifUsed = reaction.GetOption(CombatItemKind.StepBack).PreviewFor(hero);

            // Act
            UseOnHit(session, CombatItemKind.StepBack);
            BossHitPreview after = reaction.HitOn(hero);
            var events = CaptureEvents(session);
            LandHit(session);

            // Assert
            Assert.That(ifUsed.Damage, Is.EqualTo(20));
            Assert.That(ifUsed.HealthAfter, Is.EqualTo(70));
            Assert.That(ifUsed.HealAfterImpact, Is.EqualTo(healing));
            Assert.That(ifUsed.FinalHealth, Is.EqualTo(70 + healing));
            Assert.That(after.Damage, Is.EqualTo(20));
            Assert.That(after.HealAfterImpact, Is.EqualTo(healing));
            Assert.That(hero.Health, Is.EqualTo(70 + healing));
            int damageAt = events.FindIndex(e => e.Type == CombatEventType.Damage && e.Target == hero);
            int healAt = events.FindIndex(e => e.Type == CombatEventType.Heal && e.Target == hero);
            Assert.That(damageAt, Is.GreaterThanOrEqualTo(0), "Falta el evento de daño.");
            Assert.That(healAt, Is.GreaterThan(damageAt), "La cura llega después del impacto.");
        }

        [Test]
        public void UseReactionItem_LightFragmentLeavesTheCatalogHealthAndImmunityForTheTurn()
        {
            // Arrange: 90 PV contra 120: cae; con el Fragmento queda con los PV del catálogo (10) e inmune
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            int savedHealth = session.GetItemDefinition(CombatItemKind.LightFragment).SavedHealth;
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;
            BossHitPreview ifUsed = reaction.GetOption(CombatItemKind.LightFragment).PreviewFor(hero);

            // Act
            UseOnHit(session, CombatItemKind.LightFragment);
            BossHitPreview after = reaction.HitOn(hero);
            LandHit(session);

            // Assert
            Assert.That(ifUsed.SavedByWard, Is.True);
            Assert.That(ifUsed.HealthAfter, Is.EqualTo(savedHealth));
            Assert.That(after.SavedByWard, Is.True);
            Assert.That(hero.Health, Is.EqualTo(savedHealth));
            Assert.That(hero.IsDamageImmune, Is.True);
            Assert.That(hero.HasDeathWard, Is.False, "La protección se gasta al saltar.");
        }

        [Test]
        public void UseReactionItem_PoisonStillHelpsAfterTheLightFragmentAndTheWardStays()
        {
            // Arrange: 90 PV contra 120 con la protección ya puesta: deja 10; con el veneno (70) quedarían 20, mejor
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            UseOnHit(session, CombatItemKind.LightFragment);
            bool poisonStillHelps = session.Reaction.GetOption(CombatItemKind.Poison).Helps;

            // Act
            UseOnHit(session, CombatItemKind.Poison);
            LandHit(session);

            // Assert
            Assert.That(poisonStillHelps, Is.True);
            Assert.That(hero.Health, Is.EqualTo(20), "90 − 70: el golpe ya no mata.");
            Assert.That(hero.HasDeathWard, Is.True, "La protección no saltó: queda para un golpe letal.");
            Assert.That(hero.IsDamageImmune, Is.False);
        }

        [Test]
        public void UseReactionItem_PoisonAndStepBackTogetherSaveAHeroNeitherSavesAlone()
        {
            // Arrange: 230 contra 90 PV
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            int healing = session.GetItemDefinition(CombatItemKind.StepBack).Healing;
            JudgeThrows(session, Faces23, 90, CombatItemKind.Poison, CombatItemKind.StepBack);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;

            // Act
            UseOnHit(session, CombatItemKind.Poison);
            bool stillFalls = reaction.HitOn(hero).Falls;
            bool stepBackStillHelps = reaction.GetOption(CombatItemKind.StepBack).Helps;
            UseOnHit(session, CombatItemKind.StepBack);
            BossHitPreview both = reaction.HitOn(hero);
            LandHit(session);

            // Assert
            Assert.That(stillFalls, Is.True, "Con el veneno solo el golpe vale 180.");
            Assert.That(stepBackStillHelps, Is.True);
            Assert.That(both.Damage, Is.EqualTo(80), "(23 − 5 − 10) × 10");
            Assert.That(both.HealthAfter, Is.EqualTo(10));
            Assert.That(both.FinalHealth, Is.EqualTo(10 + healing));
            Assert.That(hero.Health, Is.EqualTo(10 + healing));
        }

        [Test]
        public void ResolvePendingBossAction_DoesNotHealAHeroWhoFell()
        {
            // Arrange: 230 contra 90 PV: solo Un paso atrás (130) no lo salva; la cura solo cae si sigue en pie
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            JudgeThrows(session, Faces23, 90, CombatItemKind.Poison, CombatItemKind.StepBack);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            UseOnHit(session, CombatItemKind.StepBack);
            var events = CaptureEvents(session);

            // Act
            LandHit(session);

            // Assert
            Assert.That(hero.IsAlive, Is.False);
            Assert.That(events.Any(e => e.Type == CombatEventType.Heal), Is.False, "Un héroe caído no recibe la cura.");
        }

        // ------------------------------------------------------------------ la confirmación (AC-5, 2026-12-03)

        [Test]
        public void UseReactionItem_WaitsForTheConfirmationAndChangesNothing()
        {
            // Arrange: 90 PV contra 120
            CombatSession session = AtBossTurn();
            PendingBossAction pending = JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;
            var events = CaptureEvents(session);

            // Act
            Succeeds(session.UseReactionItem(CombatItemKind.Poison), "Usar el veneno");

            // Assert
            Assert.That(reaction.AwaitingConfirmationFor, Is.EqualTo(CombatItemKind.Poison));
            Assert.That(reaction.ItemInUse, Is.EqualTo(CombatItemKind.Poison));
            Assert.That(reaction.AwaitingHeroFor, Is.Null);
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(1));
            Assert.That(reaction.Used, Is.Empty);
            Assert.That(pending.Roll.Total, Is.EqualTo(120), "El golpe no cambia hasta confirmar.");
            Assert.That(reaction.HitOn(session.Heroes[0]).Falls, Is.True);
            Assert.That(events, Is.Empty);
        }

        [Test]
        public void ConfirmReactionItem_SpendsTheItemAndKeepsTheReactionOpen()
        {
            // Arrange: el veneno espera la confirmación
            CombatSession session = AtBossTurn();
            PendingBossAction pending = JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Succeeds(session.UseReactionItem(CombatItemKind.Poison), "Usar el veneno");

            // Act
            CombatCommandResult result = session.ConfirmReactionItem();

            // Assert
            Succeeds(result, "Confirmar el veneno");
            Assert.That(session.IsBossReactionOpen, Is.True);
            Assert.That(session.Reaction.ItemInUse, Is.Null);
            Assert.That(session.Reaction.Used, Is.EqualTo(new[] { CombatItemKind.Poison }));
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(0));
            Assert.That(pending.Roll.Total, Is.EqualTo(70));
        }

        [Test]
        public void ConfirmReactionItem_WithNothingWaitingFails()
        {
            // Arrange: la reacción está abierta, pero nadie usó una carta
            CombatSession session = AtBossTurn();
            PendingBossAction pending = JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);

            // Act
            CombatCommandResult result = session.ConfirmReactionItem();

            // Assert
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Error, Is.Not.Empty);
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(1));
            Assert.That(pending.Roll.Total, Is.EqualTo(120));
        }

        [Test]
        public void CancelReactionItem_WhileTheConfirmationWaitsSpendsNothingAndTheItemCanBeUsedAgain()
        {
            // Arrange: el veneno espera la confirmación
            CombatSession session = AtBossTurn();
            PendingBossAction pending = JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Succeeds(session.UseReactionItem(CombatItemKind.Poison), "Usar el veneno");

            // Act
            CombatCommandResult result = session.CancelReactionItem();

            // Assert
            Succeeds(result, "Cancelar el veneno");
            Assert.That(session.IsBossReactionOpen, Is.True, "Cancelar no acepta el golpe.");
            Assert.That(session.Reaction.ItemInUse, Is.Null);
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(1));
            Assert.That(pending.Roll.Total, Is.EqualTo(120));

            // Act: ahora sí
            UseOnHit(session, CombatItemKind.Poison);

            // Assert
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(0));
            Assert.That(pending.Roll.Total, Is.EqualTo(70));
        }

        [Test]
        public void CancelReactionItem_WithNoItemInUseFails()
        {
            // Arrange
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);

            // Act
            CombatCommandResult result = session.CancelReactionItem();

            // Assert
            Assert.That(result.Succeeded, Is.False);
            Assert.That(session.IsBossReactionOpen, Is.True);
        }

        [Test]
        public void UseReactionItem_WhileAConfirmationWaitsFails()
        {
            // Arrange: el veneno espera la confirmación; Un paso atrás también ayudaría
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison, CombatItemKind.StepBack);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Succeeds(session.UseReactionItem(CombatItemKind.Poison), "Usar el veneno");

            // Act
            CombatCommandResult result = session.UseReactionItem(CombatItemKind.StepBack);

            // Assert
            Assert.That(result.Succeeded, Is.False);
            Assert.That(session.Reaction.AwaitingConfirmationFor, Is.EqualTo(CombatItemKind.Poison));
            Assert.That(session.GetItemUses(CombatItemKind.StepBack), Is.EqualTo(1));
        }

        [Test]
        public void AcceptBossReaction_WhileAConfirmationWaitsLandsTheHitAndSpendsNothing()
        {
            // Arrange: el veneno espera la confirmación
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;
            Succeeds(session.UseReactionItem(CombatItemKind.Poison), "Usar el veneno");

            // Act
            LandHit(session);

            // Assert
            Assert.That(reaction.ItemInUse, Is.Null);
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(1));
            Assert.That(hero.IsAlive, Is.False, "El golpe cayó entero: 90 − 120.");
        }

        [Test]
        public void UserOf_WithOneHeroHitIsHimWhateverTheItem()
        {
            // Arrange: el veneno no va a nadie; el Fragmento va a un héroe
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison, CombatItemKind.LightFragment);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;

            // Act
            HeroCombatantState poison = reaction.UserOf(reaction.GetOption(CombatItemKind.Poison).OnlyRecipient);
            HeroCombatantState fragment = reaction.UserOf(reaction.GetOption(CombatItemKind.LightFragment).OnlyRecipient);

            // Assert
            Assert.That(poison, Is.SameAs(hero));
            Assert.That(fragment, Is.SameAs(hero));
        }

        [Test]
        public void UserOf_WithTwoHeroesHitIsTheOneWhoReceivesTheItemOrNobody()
        {
            // Arrange: uno de 90 PV (cae) y otro de 500: el veneno baja el golpe a los dos, el Fragmento solo puede ir al primero
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            HeroCombatantState first = session.Heroes[0];
            first.Chain();
            session.Heroes[1].Chain();
            session.Heroes[1].SetHealth(500);
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison, CombatItemKind.LightFragment);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;

            // Act
            HeroCombatantState poison = reaction.UserOf(reaction.GetOption(CombatItemKind.Poison).OnlyRecipient);
            HeroCombatantState fragment = reaction.UserOf(reaction.GetOption(CombatItemKind.LightFragment).OnlyRecipient);

            // Assert
            Assert.That(poison, Is.Null);
            Assert.That(fragment, Is.SameAs(first));
        }

        // ------------------------------------------------------------------ las órdenes

        [Test]
        public void UseReactionItem_FailsAndSpendsNothingWhenTheItemDoesNotHelp()
        {
            // Arrange: 220 PV contra 120: el veneno ayuda (abre la reacción) pero el Fragmento no
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            JudgeThrows(session, Faces12, 220, CombatItemKind.Poison, CombatItemKind.LightFragment);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Assert.That(session.Reaction.GetOption(CombatItemKind.LightFragment).Helps, Is.False);

            // Act
            CombatCommandResult result = session.UseReactionItem(CombatItemKind.LightFragment);

            // Assert
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Error, Is.Not.Empty);
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(1));
            Assert.That(hero.HasDeathWard, Is.False);
            Assert.That(session.Reaction.Used, Is.Empty);
        }

        [Test]
        public void UseReactionItem_FailsAndSpendsNothingWhenTheItemDoesNotReact()
        {
            // Arrange: el Fragmento abre la reacción; el Rebobinador está en la mano pero no reacciona
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment, CombatItemKind.Rewinder);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Assert.That(session.Reaction.GetOption(CombatItemKind.Rewinder), Is.Null);

            // Act
            CombatCommandResult result = session.UseReactionItem(CombatItemKind.Rewinder);

            // Assert
            Assert.That(result.Succeeded, Is.False);
            Assert.That(session.GetItemUses(CombatItemKind.Rewinder), Is.EqualTo(1));
            Assert.That(session.Reaction.Used, Is.Empty);
        }

        [Test]
        public void UseReactionItem_SpendsOneUseAndAppliesTheModifierOnce()
        {
            // Arrange: 90 PV contra 120 con una sola pizca de veneno
            CombatSession session = AtBossTurn();
            PendingBossAction pending = JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);

            // Act
            UseOnHit(session, CombatItemKind.Poison);
            int totalAfterFirst = pending.Roll.Total;
            CombatCommandResult second = session.UseReactionItem(CombatItemKind.Poison);

            // Assert
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(0));
            Assert.That(session.Reaction.Used.Count, Is.EqualTo(1));
            Assert.That(second.Succeeded, Is.False, "Ya no quedan usos.");
            Assert.That(pending.Roll.Modifiers.Count(m => m.Label == "Veneno"), Is.EqualTo(1));
            Assert.That(pending.Roll.Total, Is.EqualTo(totalAfterFirst));
            Assert.That(totalAfterFirst, Is.EqualTo(70));
        }

        [Test]
        public void Reaction_StaysOpenWhenNoItemHelpsAnyMoreUntilTheHitIsAccepted()
        {
            // Arrange: 90 PV contra 120 con solo el veneno
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);

            // Act
            UseOnHit(session, CombatItemKind.Poison);

            // Assert: la mano quedó vacía y la pausa no termina sola
            Assert.That(session.Reaction.AnyItemHelps, Is.False);
            Assert.That(session.IsBossReactionOpen, Is.True);

            // Act: aceptar
            Succeeds(session.AcceptBossReaction(), "Aceptar el golpe");

            // Assert
            Assert.That(session.IsBossReactionOpen, Is.False);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn), "Aceptar no cambia de fase.");
        }

        [Test]
        public void AcceptBossReaction_ThenResolveAppliesTheHitExactlyOnce()
        {
            // Arrange: 90 PV contra 120 con el veneno usado: el golpe vale 70
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            PendingBossAction pending = JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            UseOnHit(session, CombatItemKind.Poison);
            var events = CaptureEvents(session);

            // Act
            Succeeds(session.AcceptBossReaction(), "Aceptar el golpe");
            Succeeds(session.ResolvePendingBossAction(pending), "Resolver el golpe");
            CombatCommandResult again = session.ResolvePendingBossAction(pending);

            // Assert
            Assert.That(events.Count(e => e.Type == CombatEventType.Damage && e.Target == hero), Is.EqualTo(1));
            Assert.That(session.PendingBossAction, Is.Null);
            Assert.That(again.Succeeded, Is.False, "La acción ya no está pendiente.");
            Assert.That(hero.Health, Is.EqualTo(20), "90 − 70, una sola vez.");
        }

        [Test]
        public void TryOpenBossReaction_DoesNotReopenAfterTheHitWasAccepted()
        {
            // Arrange: la reacción se abre y el jugador acepta el golpe
            CombatSession session = AtBossTurn();
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Succeeds(session.AcceptBossReaction(), "Aceptar el golpe");

            // Act: el controlador vuelve a presentar el mismo golpe
            bool reopened = session.TryOpenBossReaction();

            // Assert
            Assert.That(reopened, Is.False);
            Assert.That(session.Reaction, Is.Null);
        }

        [Test]
        public void TryOpenBossReaction_IsIdempotentWhenTheControllerPresentsTheHitAgain()
        {
            // Arrange: reacción abierta con el veneno ya usado
            CombatSession session = AtBossTurn();
            PendingBossAction pending = JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction first = session.Reaction;
            UseOnHit(session, CombatItemKind.Poison);
            int[] facesBefore = pending.Roll.Faces.ToArray();
            int totalBefore = pending.Roll.Total;

            // Act: al reactivar el controlador se vuelve a preparar y a abrir, sin que nada ayude ya
            bool reopened = session.TryOpenBossReaction();
            Succeeds(session.PrepareNextBossAction(), "Volver a preparar la acción");
            bool reopenedAfterPrepare = session.TryOpenBossReaction();

            // Assert
            Assert.That(reopened, Is.True);
            Assert.That(reopenedAfterPrepare, Is.True);
            Assert.That(session.Reaction, Is.SameAs(first));
            Assert.That(session.PendingBossAction, Is.SameAs(pending));
            Assert.That(session.Reaction.Used, Is.EqualTo(new[] { CombatItemKind.Poison }));
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(0));
            Assert.That(pending.Roll.Faces.ToArray(), Is.EqualTo(facesBefore), "El golpe no se vuelve a tirar.");
            Assert.That(pending.Roll.Total, Is.EqualTo(totalBefore));
        }

        [Test]
        public void ResolvePendingBossAction_WithTheReactionOpenClosesIt()
        {
            // Arrange: reacción abierta y nadie la acepta
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            PendingBossAction pending = JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;

            // Act: algo resuelve la acción directamente
            Succeeds(session.ResolvePendingBossAction(pending), "Resolver el golpe");

            // Assert: el juego no se queda atascado
            Assert.That(session.Reaction, Is.Null);
            Assert.That(reaction.IsOpen, Is.False);
            Assert.That(session.PendingBossAction, Is.Null);
            Assert.That(hero.IsAlive, Is.False, "El golpe cayó entero: 90 − 120.");
        }

        [Test]
        public void TryOpenBossReactionAndPreview_ChangeNothing()
        {
            // Arrange: 90 PV, escudo 50, Guardia 5 y protección de 10, con tres objetos que reaccionan
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            PendingBossAction pending = JudgeThrows(session, Faces12, 90,
                CombatItemKind.Poison, CombatItemKind.StepBack, CombatItemKind.LightFragment);
            hero.SetShield(50);
            hero.AddIncomingBossReduction(5);
            hero.GrantDeathWard(10);
            int health = hero.Health;
            int shield = hero.Shield;
            int guardia = hero.IncomingBossReduction;
            bool ward = hero.HasDeathWard;
            int wardHealth = hero.DeathWardHealth;
            bool immune = hero.IsDamageImmune;
            int poisonUses = session.GetItemUses(CombatItemKind.Poison);
            int stepBackUses = session.GetItemUses(CombatItemKind.StepBack);
            int fragmentUses = session.GetItemUses(CombatItemKind.LightFragment);
            int total = pending.Roll.Total;
            int modifiers = pending.Roll.Modifiers.Count;
            CombatPhase phase = session.Phase;
            var events = CaptureEvents(session);

            // Act
            session.TryOpenBossReaction();
            session.PreviewPendingBossHit();

            // Assert
            Assert.That(hero.Health, Is.EqualTo(health));
            Assert.That(hero.Shield, Is.EqualTo(shield));
            Assert.That(hero.IncomingBossReduction, Is.EqualTo(guardia));
            Assert.That(hero.HasDeathWard, Is.EqualTo(ward));
            Assert.That(hero.DeathWardHealth, Is.EqualTo(wardHealth));
            Assert.That(hero.IsDamageImmune, Is.EqualTo(immune));
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(poisonUses));
            Assert.That(session.GetItemUses(CombatItemKind.StepBack), Is.EqualTo(stepBackUses));
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(fragmentUses));
            Assert.That(pending.Roll.Total, Is.EqualTo(total));
            Assert.That(pending.Roll.Modifiers.Count, Is.EqualTo(modifiers));
            Assert.That(session.Phase, Is.EqualTo(phase));
            Assert.That(events, Is.Empty, "Mirar el golpe no publica nada.");
        }

        [TestCase(0, 0, false, 0)]    // sin nada: 120 mata a 90 PV
        [TestCase(50, 0, false, 20)]  // escudo 50: absorbe 50, pierde 70 → 20
        [TestCase(0, 5, false, 30)]   // Guardia 5: ×5 → 12 × 5 = 60 → 30
        [TestCase(0, 0, true, 10)]    // protección: cae y queda con los PV del Fragmento (10)
        public void PreviewPendingBossHit_MatchesTheRealHit(int shield, int guardia, bool ward, int expectedHealth)
        {
            // Arrange: 90 PV contra 120, sin objetos
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            JudgeThrows(session, Faces12, 90);
            hero.SetShield(shield);
            if (guardia > 0) hero.AddIncomingBossReduction(guardia);
            if (ward) hero.GrantDeathWard(session.GetItemDefinition(CombatItemKind.LightFragment).SavedHealth);
            IReadOnlyList<BossHitPreview> preview = session.PreviewPendingBossHit();

            // Act
            LandHit(session);

            // Assert
            Assert.That(preview.Count, Is.EqualTo(1));
            Assert.That(preview[0].Hero, Is.SameAs(hero));
            Assert.That(preview[0].FinalHealth, Is.EqualTo(hero.Health), "La previsión coincide con el golpe real.");
            Assert.That(hero.Health, Is.EqualTo(expectedHealth));
            Assert.That(preview[0].Falls, Is.EqualTo(!hero.IsAlive));
        }

        [Test]
        public void ExecuteNextBossAction_NeverOpensAReaction()
        {
            // Arrange: sesión normal (el Juez tira solo: con el azar mínimo 3d8 = 3 → 30), un héroe herido y un veneno que
            // sí ayudaría
            List<HeroCombatantState> party = Party(Hero("mago", 3), Hero("golem", 2), Hero("ahorcado", 1));
            CombatSession session = Start(_catalog, party, HittingBoss());
            PlayHeroTurns(session);
            HeroCombatantState hero = session.Heroes[0];
            hero.SetHealth(100);
            SetHand(session, CombatItemKind.Poison);
            bool reactionSeen = false;
            session.EventRaised += _ => reactionSeen |= session.Reaction != null;

            // Act
            Succeeds(session.ExecuteNextBossAction(), "Acción del jefe");

            // Assert
            Assert.That(reactionSeen, Is.False, "Ningún evento llegó con una reacción abierta.");
            Assert.That(session.Reaction, Is.Null);
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(1), "Sin clic del jugador no se gasta nada.");
            Assert.That(hero.Health, Is.EqualTo(70), "100 − 30: el golpe cayó como siempre.");
        }

        [Test]
        public void Revision_ChangesWhenAnItemIsPutInUseCancelledAndUsed()
        {
            // Arrange: dos héroes golpeados por el golpe cargado: el Fragmento pide elegir héroe
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            session.Heroes[0].Chain();
            session.Heroes[1].Chain();
            session.Heroes[1].SetHealth(90);
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;
            int opened = reaction.Revision;

            // Act
            Succeeds(session.UseReactionItem(CombatItemKind.LightFragment), "Empezar a elegir héroe");
            int waiting = reaction.Revision;
            Succeeds(session.CancelReactionItem(), "Cancelar la elección");
            int cancelled = reaction.Revision;
            Succeeds(session.UseReactionItem(CombatItemKind.Poison), "Usar el veneno");
            int confirming = reaction.Revision;
            Succeeds(session.ConfirmReactionItem(), "Confirmar el veneno");
            int used = reaction.Revision;

            // Assert
            Assert.That(waiting, Is.Not.EqualTo(opened));
            Assert.That(cancelled, Is.Not.EqualTo(waiting));
            Assert.That(confirming, Is.Not.EqualTo(cancelled));
            Assert.That(used, Is.Not.EqualTo(confirming));
        }

        // ------------------------------------------------------------------ varios héroes y varias acciones (AC-7)

        [Test]
        public void ChargedStrike_OnTwoHeroesOpensOneReactionAndPoisonLowersBothHits()
        {
            // Arrange: intervalo 1: el primer turno del Juez abre con el golpe cargado sobre los encadenados (dos héroes,
            // una sola tirada); 220 PV cada uno
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            HeroCombatantState first = session.Heroes[0];
            HeroCombatantState second = session.Heroes[1];
            first.Chain();
            second.Chain();
            second.SetHealth(220);
            PendingBossAction pending = JudgeThrows(session, Faces12, 220, CombatItemKind.Poison);
            Assert.That(pending.Kind, Is.EqualTo(BossActionKind.ChargedStrike));
            Assert.That(pending.Targets.Count, Is.EqualTo(2));

            // Act
            bool opened = session.TryOpenBossReaction();
            BossReaction reaction = session.Reaction;
            int hitsBefore = reaction.Hits.Count;
            UseOnHit(session, CombatItemKind.Poison);
            int firstDamage = reaction.HitOn(first).Damage;
            int secondDamage = reaction.HitOn(second).Damage;
            LandHit(session);

            // Assert
            Assert.That(opened, Is.True);
            Assert.That(hitsBefore, Is.EqualTo(2), "Una sola reacción con una línea por héroe golpeado.");
            Assert.That(firstDamage, Is.EqualTo(70));
            Assert.That(secondDamage, Is.EqualTo(70));
            Assert.That(first.Health, Is.EqualTo(150));
            Assert.That(second.Health, Is.EqualTo(150));
        }

        [Test]
        public void UseReactionItem_WithTwoCandidatesWaitsForTheHeroAndSpendsNothingUntilChosen()
        {
            // Arrange: dos héroes de 90 PV contra 120: los dos caen y el Fragmento salvaría a cualquiera
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            HeroCombatantState first = session.Heroes[0];
            HeroCombatantState second = session.Heroes[1];
            first.Chain();
            second.Chain();
            second.SetHealth(90);
            int savedHealth = session.GetItemDefinition(CombatItemKind.LightFragment).SavedHealth;
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction reaction = session.Reaction;

            // Act
            Succeeds(session.UseReactionItem(CombatItemKind.LightFragment), "Usar el Fragmento de luz");

            // Assert: espera al héroe y no gastó nada
            Assert.That(reaction.AwaitingHeroFor, Is.EqualTo(CombatItemKind.LightFragment));
            Assert.That(reaction.ItemInUse, Is.EqualTo(CombatItemKind.LightFragment));
            Assert.That(reaction.AwaitingConfirmationFor, Is.Null, "Elegir al héroe es la confirmación, como en el turno.");
            Assert.That(reaction.AwaitingHeroCandidates.Count, Is.EqualTo(2));
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(1));
            Assert.That(first.HasDeathWard, Is.False);
            Assert.That(second.HasDeathWard, Is.False);

            // Act: se elige al segundo
            Succeeds(session.SelectReactionHero(second.PartyIndex), "Elegir al héroe");
            LandHit(session);

            // Assert
            Assert.That(reaction.ItemInUse, Is.Null);
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(0));
            Assert.That(second.IsAlive, Is.True);
            Assert.That(second.Health, Is.EqualTo(savedHealth));
            Assert.That(first.IsAlive, Is.False, "El otro cae: 90 − 120.");
        }

        [Test]
        public void ConfirmReactionItem_WithASingleCandidateGoesToHimWithoutChoosing()
        {
            // Arrange: uno de 90 PV (cae) y otro de 500 (queda con 380): el Fragmento solo ayudaría al primero
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            HeroCombatantState first = session.Heroes[0];
            HeroCombatantState second = session.Heroes[1];
            first.Chain();
            second.Chain();
            second.SetHealth(500);
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Assert.That(session.Reaction.GetOption(CombatItemKind.LightFragment).Candidates, Is.EqualTo(new[] { first }));

            // Act
            Succeeds(session.UseReactionItem(CombatItemKind.LightFragment), "Usar el Fragmento de luz");
            CombatItemKind? awaitingHero = session.Reaction.AwaitingHeroFor;
            bool protectedBeforeConfirming = first.HasDeathWard;
            Succeeds(session.ConfirmReactionItem(), "Confirmar el Fragmento de luz");

            // Assert
            Assert.That(awaitingHero, Is.Null, "Con un solo candidato no hay que elegir.");
            Assert.That(protectedBeforeConfirming, Is.False);
            Assert.That(first.HasDeathWard, Is.True);
            Assert.That(second.HasDeathWard, Is.False);
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(0));
        }

        [Test]
        public void CancelReactionItem_SpendsNothingAndKeepsTheReactionOpen()
        {
            // Arrange: dos candidatos y la elección empezada
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            session.Heroes[0].Chain();
            session.Heroes[1].Chain();
            session.Heroes[1].SetHealth(90);
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Succeeds(session.UseReactionItem(CombatItemKind.LightFragment), "Empezar a elegir héroe");

            // Act
            CombatCommandResult result = session.CancelReactionItem();

            // Assert
            Succeeds(result, "Cancelar la elección");
            Assert.That(session.IsBossReactionOpen, Is.True);
            Assert.That(session.Reaction.AwaitingHeroFor, Is.Null);
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(1));
            Assert.That(session.Heroes[0].HasDeathWard, Is.False);
            Assert.That(session.Heroes[1].HasDeathWard, Is.False);
            Assert.That(session.Reaction.Used, Is.Empty);
        }

        [Test]
        public void SelectReactionHero_OnAHeroWhoIsNotACandidateFailsAndKeepsWaiting()
        {
            // Arrange: dos candidatos; el tercer héroe ni siquiera recibe el golpe
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            session.Heroes[0].Chain();
            session.Heroes[1].Chain();
            session.Heroes[1].SetHealth(90);
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Succeeds(session.UseReactionItem(CombatItemKind.LightFragment), "Empezar a elegir héroe");

            // Act
            CombatCommandResult result = session.SelectReactionHero(session.Heroes[2].PartyIndex);

            // Assert
            Assert.That(result.Succeeded, Is.False);
            Assert.That(session.Reaction.AwaitingHeroFor, Is.EqualTo(CombatItemKind.LightFragment));
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(1));
            Assert.That(session.Heroes[2].HasDeathWard, Is.False);
        }

        [Test]
        public void UseReactionItem_WhileAHeroChoiceWaitsFails()
        {
            // Arrange: la elección del Fragmento espera; en la mano también hay veneno, que ayudaría
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            session.Heroes[0].Chain();
            session.Heroes[1].Chain();
            session.Heroes[1].SetHealth(90);
            PendingBossAction pending = JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Succeeds(session.UseReactionItem(CombatItemKind.LightFragment), "Empezar a elegir héroe");

            // Act
            CombatCommandResult result = session.UseReactionItem(CombatItemKind.Poison);

            // Assert
            Assert.That(result.Succeeded, Is.False);
            Assert.That(session.GetItemUses(CombatItemKind.Poison), Is.EqualTo(1));
            Assert.That(pending.Roll.Total, Is.EqualTo(120), "El golpe no cambió.");
            Assert.That(session.Reaction.AwaitingHeroFor, Is.EqualTo(CombatItemKind.LightFragment));
        }

        [Test]
        public void ConfirmReactionItem_WhileAHeroChoiceWaitsFails()
        {
            // Arrange: la elección del Fragmento espera
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            session.Heroes[0].Chain();
            session.Heroes[1].Chain();
            session.Heroes[1].SetHealth(90);
            JudgeThrows(session, Faces12, 90, CombatItemKind.LightFragment);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            Succeeds(session.UseReactionItem(CombatItemKind.LightFragment), "Empezar a elegir héroe");

            // Act
            CombatCommandResult result = session.ConfirmReactionItem();

            // Assert: falta saber a quién va
            Assert.That(result.Succeeded, Is.False);
            Assert.That(session.Reaction.AwaitingHeroFor, Is.EqualTo(CombatItemKind.LightFragment));
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(1));
            Assert.That(session.Heroes[0].HasDeathWard, Is.False);
            Assert.That(session.Heroes[1].HasDeathWard, Is.False);
        }

        [Test]
        public void BossActions_EachOneGetsItsOwnReaction()
        {
            // Arrange: con tres héroes vivos el Juez tiene dos acciones. En la primera (90 PV contra 120) se usa el veneno
            CombatSession session = AtBossTurn();
            HeroCombatantState hero = session.Heroes[0];
            JudgeThrows(session, Faces12, 90, CombatItemKind.Poison);
            Assert.That(session.TryOpenBossReaction(), Is.True);
            BossReaction firstReaction = session.Reaction;
            UseOnHit(session, CombatItemKind.Poison);
            LandHit(session);
            Assert.That(hero.Health, Is.EqualTo(20), "90 − 70.");

            // Act: la segunda acción, primero con la mano vacía y después con un veneno nuevo
            PendingBossAction second = JudgeThrows(session, Faces12, 90);
            bool openedWithEmptyHand = session.TryOpenBossReaction();
            SetHand(session, CombatItemKind.Poison);
            bool openedWithPoison = session.TryOpenBossReaction();

            // Assert
            Assert.That(openedWithEmptyHand, Is.False);
            Assert.That(openedWithPoison, Is.True);
            Assert.That(session.Reaction, Is.Not.SameAs(firstReaction), "Cada acción del Juez se evalúa por separado.");
            Assert.That(session.Reaction.Pending, Is.SameAs(second));
            Assert.That(firstReaction.IsOpen, Is.False);

            // Act: se acepta el segundo golpe
            LandHit(session);

            // Assert: el turno del Juez termina y sigue el juego
            Assert.That(hero.Health, Is.EqualTo(0), "90 − 120: el segundo golpe cayó entero.");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
        }
    }
}
