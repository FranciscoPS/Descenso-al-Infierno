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

        // ---- Furia y Guardia (DAI-34) ----

        private SlotEffectDefinition CatalogEffect(string id)
        {
            for (int i = 0; i < _catalog.SlotEffects.Count; i++)
                if (_catalog.SlotEffects[i].Id == id) return _catalog.SlotEffects[i];
            Assert.Fail("El catálogo no tiene la casilla " + id);
            return null;
        }

        /// <summary>Un golpe del Juez de 2d8 con las dos caras en 1 (suma 2), contra los héroes dados.</summary>
        private static PendingBossAction StrikeOn(CombatSession session, params HeroCombatantState[] targets)
        {
            var roll = new DiceRoll(new DiceSpec(2, 8));
            roll.SetBaseMultiplier(CombatCatalog.DefaultBaseMultiplier);
            roll.Roll(new MinRandom());
            return new PendingBossAction(session.Boss, BossActionKind.Attack, targets, roll, "Golpe", 1, 0);
        }

        [Test]
        public void DefaultCatalog_HasFuriaAndGuardiaWithTheirValuesInData()
        {
            // Act
            SlotEffectDefinition furia = CatalogEffect("furia");
            SlotEffectDefinition guardia = CatalogEffect("guardia");

            // Assert
            Assert.That(furia.Effect.Kind, Is.EqualTo(CombatEffectKind.NextRollMultiplier));
            Assert.That(furia.Effect.FixedAmount, Is.EqualTo(5));
            Assert.That(guardia.Effect.Kind, Is.EqualTo(CombatEffectKind.IncomingBossMultiplier));
            Assert.That(guardia.Effect.FixedAmount, Is.EqualTo(5));
            Assert.That(_catalog.SlotEffects.Count, Is.EqualTo(5), "Potencia, Restauración, Escudo, Furia y Guardia entran al reparto.");
        }

        [Test]
        public void FuriaAndGuardia_WithTheDefaultCatalog_DescribeTheirAmountAsAShareOfTheMultiplier()
        {
            // Act: +5 y −5 sobre el multiplicador base del catálogo (×10) son la mitad
            string furia = CatalogEffect("furia").Describe(_catalog.BaseMultiplier);
            string guardia = CatalogEffect("guardia").Describe(_catalog.BaseMultiplier);

            // Assert
            Assert.That(furia, Is.EqualTo("Al entrar o empezar tu turno aquí: agrega un 50% al multiplicador de tu próxima tirada de ataque o habilidad."));
            Assert.That(guardia, Is.EqualTo("Al entrar o empezar tu turno aquí: quita un 50% al multiplicador del próximo golpe del enemigo contra ti."));
        }

        [Test]
        public void SlotDescription_WithAnotherBaseMultiplier_FollowsTheCatalogValues()
        {
            // Act: el mismo +5 sobre una base de ×20 es la cuarta parte
            string furia = CatalogEffect("furia").Describe(20);

            // Assert
            StringAssert.Contains("agrega un 25% al multiplicador", furia);
        }

        [Test]
        public void FuriaSlot_AddsFiveToTheNextAttackRollAndIsSpentWithIt()
        {
            // Arrange
            var board = new SlotBoard();
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss(), spatial: board);
            HeroCombatantState hero = session.CurrentHero;
            board.Place(hero, CatalogEffect("furia"));

            // Act
            Succeeds(session.Execute(new MoveCommand()), "Mover");
            Succeeds(session.CompleteMovement(), "Completar movimiento");
            Assert.That(hero.NextRollMultiplier, Is.EqualTo(5));
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");

            // Assert: 1d6 mínimo (1) × (10 + 5), con el origen en el desglose
            DiceRoll roll = session.PendingRoll.Roll;
            Assert.That(roll.Multiplier, Is.EqualTo(15));
            Assert.That(roll.Total, Is.EqualTo(15));
            Assert.That(roll.MultiplierLabels, Contains.Item("Furia +5"));
            Assert.That(hero.NextRollMultiplier, Is.EqualTo(0), "La Furia se gasta con esa tirada.");
        }

        [Test]
        public void TwoFurias_AddTenToTheMultiplier()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            CombatEffectResolver.Apply(session, hero, hero, CombatEffectKind.NextRollMultiplier, 5);
            CombatEffectResolver.Apply(session, hero, hero, CombatEffectKind.NextRollMultiplier, 5);

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");

            // Assert
            Assert.That(session.PendingRoll.Roll.Multiplier, Is.EqualTo(20));
        }

        [Test]
        public void GuardiaSlot_ReducesOnlyTheNextJudgeStrikeAgainstThatHero()
        {
            // Arrange
            var board = new SlotBoard();
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss(), spatial: board);
            HeroCombatantState hero = session.CurrentHero;
            board.Place(hero, CatalogEffect("guardia"));
            Succeeds(session.Execute(new MoveCommand()), "Mover");
            Succeeds(session.CompleteMovement(), "Completar movimiento");
            Assert.That(hero.IncomingBossReduction, Is.EqualTo(5));

            // Act: 2 × (10 - 5) en el primer golpe, 2 × 10 en el siguiente
            session.ApplyPreparedBossDamage(StrikeOn(session, hero));
            int afterFirst = hero.Health;
            session.ApplyPreparedBossDamage(StrikeOn(session, hero));

            // Assert
            Assert.That(DefaultHeroHealth - afterFirst, Is.EqualTo(10));
            Assert.That(afterFirst - hero.Health, Is.EqualTo(20));
            Assert.That(hero.IncomingBossReduction, Is.EqualTo(0));
        }

        [Test]
        public void Guardia_InAStrikeOnTwoHeroes_OnlyChangesTheWardedHeroPart()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState warded = session.Heroes[0];
            HeroCombatantState bare = session.Heroes[1];
            warded.AddIncomingBossReduction(5);

            // Act
            session.ApplyPreparedBossDamage(StrikeOn(session, warded, bare));

            // Assert
            Assert.That(DefaultHeroHealth - warded.Health, Is.EqualTo(10));
            Assert.That(DefaultHeroHealth - bare.Health, Is.EqualTo(20));
        }

        [Test]
        public void ThreeGuardias_NeverTakeTheStrikeBelowTimesOne()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            for (int i = 0; i < 3; i++) hero.AddIncomingBossReduction(5);

            // Act
            session.ApplyPreparedBossDamage(StrikeOn(session, hero));

            // Assert: 2 × ×1, no ×0 ni negativo
            Assert.That(DefaultHeroHealth - hero.Health, Is.EqualTo(2));
        }

        [Test]
        public void Guardia_SurvivesARoundWhereTheJudgeDoesNotHitThatHero()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            foreach (HeroCombatantState hero in session.Heroes) hero.AddIncomingBossReduction(5);

            // Act
            PlayRound(session);

            // Assert: solo pierde su Guardia quien recibió el golpe
            int hit = 0;
            int kept = 0;
            foreach (HeroCombatantState hero in session.Heroes)
            {
                bool wasHit = hero.Health < hero.MaxHealth;
                if (wasHit) { hit++; Assert.That(hero.IncomingBossReduction, Is.EqualTo(0)); }
                else { kept++; Assert.That(hero.IncomingBossReduction, Is.EqualTo(5)); }
            }

            Assert.That(hit, Is.GreaterThan(0));
            Assert.That(kept, Is.GreaterThan(0), "Algún héroe no recibió golpe y conserva su Guardia.");
        }

        [Test]
        public void HeroWithFuriaAndGuardia_AppliesEachToItsOwn()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            CombatEffectResolver.Apply(session, hero, hero, CombatEffectKind.NextRollMultiplier, 5);
            CombatEffectResolver.Apply(session, hero, hero, CombatEffectKind.IncomingBossMultiplier, 5);

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            session.ApplyPreparedBossDamage(StrikeOn(session, hero));

            // Assert
            Assert.That(session.PendingRoll.Roll.Multiplier, Is.EqualTo(15));
            Assert.That(DefaultHeroHealth - hero.Health, Is.EqualTo(10));
        }

        [Test]
        public void FuriaAndGuardiaActivation_CarryTheirEffectKind()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            var events = new System.Collections.Generic.List<CombatEvent>();
            session.EventRaised += events.Add;

            // Act
            CombatEffectResolver.Apply(session, hero, hero, CombatEffectKind.NextRollMultiplier, 5);
            CombatEffectResolver.Apply(session, hero, hero, CombatEffectKind.IncomingBossMultiplier, 5);

            // Assert
            Assert.That(events.FindAll(e => e.Type == CombatEventType.SlotEffect).ConvertAll(e => e.EffectKind),
                Is.EqualTo(new CombatEffectKind?[] { CombatEffectKind.NextRollMultiplier, CombatEffectKind.IncomingBossMultiplier }));
        }

        [Test]
        public void Guardia_OnAnImmuneHero_IsNotSpentByTheStrike()
        {
            // Arrange: el Fragmento de luz ya salvó al héroe este turno, así que el golpe no le hace nada
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            hero.AddIncomingBossReduction(5);
            hero.GrantDeathWard(DefaultHeroHealth);
            hero.TryConsumeDeathWard(out _);
            var events = new System.Collections.Generic.List<CombatEvent>();
            session.EventRaised += events.Add;

            // Act
            session.ApplyPreparedBossDamage(StrikeOn(session, hero));

            // Assert: la Guardia espera al próximo golpe que sí pueda hacerle daño
            Assert.That(hero.Health, Is.EqualTo(DefaultHeroHealth));
            Assert.That(hero.IncomingBossReduction, Is.EqualTo(5));
            Assert.That(events.Exists(e => e.Type == CombatEventType.Ward), Is.False);
        }

        [TestCase(0, 0)]
        [TestCase(1, 10)]
        [TestCase(2, 18)]
        [TestCase(3, 18)]
        public void BossStrike_PublishesOneWardBeforeTheDamageOnlyWhenThereIsGuardia(int guardias, int expectedSpared)
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            for (int i = 0; i < guardias; i++) hero.AddIncomingBossReduction(5);
            var events = new System.Collections.Generic.List<CombatEvent>();
            session.EventRaised += events.Add;

            // Act
            session.ApplyPreparedBossDamage(StrikeOn(session, hero));

            // Assert
            int wardIndex = events.FindIndex(e => e.Type == CombatEventType.Ward);
            int damageIndex = events.FindIndex(e => e.Type == CombatEventType.Damage);
            Assert.That(events.FindAll(e => e.Type == CombatEventType.Ward).Count, Is.EqualTo(guardias == 0 ? 0 : 1));
            if (guardias == 0) return;
            Assert.That(events[wardIndex].Target, Is.SameAs(hero));
            Assert.That(events[wardIndex].Amount, Is.EqualTo(expectedSpared));
            Assert.That(events[wardIndex].EffectKind, Is.EqualTo(CombatEffectKind.IncomingBossMultiplier));
            Assert.That(wardIndex, Is.LessThan(damageIndex));
        }
    }
}
