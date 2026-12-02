using System.Collections.Generic;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// La tirada: caras, bono de la especificación, modificadores, mínimo y multiplicador. Desde DAI-33 el multiplicador es
    /// (×10 base + sumas) × factores, nunca menor que ×1, y toda tirada que crea la sesión parte de la base del catálogo.
    /// </summary>
    public class DiceRollTests
    {
        // La escala de DAI-33: con el catálogo por defecto toda tirada parte de ×10.
        private const int ExpectedBaseMultiplier = 10;

        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        /// <summary>Un d10 que muestra <paramref name="face"/>, con el multiplicador base del catálogo.</summary>
        private DiceRoll CatalogRoll(int face)
        {
            var roll = new DiceRoll(new DiceSpec(1, 10));
            roll.Roll(new SequenceRandom(face));
            roll.SetBaseMultiplier(_catalog.BaseMultiplier);
            return roll;
        }

        private static List<string> CaptureRolls(CombatSession session)
        {
            var messages = new List<string>();
            session.EventRaised += combatEvent =>
            {
                if (combatEvent.Type == CombatEventType.Roll) messages.Add(combatEvent.Message);
            };
            return messages;
        }

        [Test]
        public void Roll_UsesOneFacePerDieAndAddsSpecBonus()
        {
            // Arrange
            var roll = new DiceRoll(new DiceSpec(2, 8, 2));

            // Act
            roll.Roll(new SequenceRandom(3, 5));

            // Assert
            Assert.That(roll.IsResolved, Is.True);
            Assert.That(roll.Faces, Is.EqualTo(new[] { 3, 5 }));
            Assert.That(roll.FaceTotal, Is.EqualTo(8));
            Assert.That(roll.BaseTotal, Is.EqualTo(10));
            Assert.That(roll.Total, Is.EqualTo(10));
        }

        [Test]
        public void Total_NeverDropsBelowZero()
        {
            // Arrange
            var roll = new DiceRoll(new DiceSpec(2, 6));
            roll.Roll(new MinRandom()); // [1,1]

            // Act
            roll.AddModifier("veneno", -10);

            // Assert
            Assert.That(roll.Subtotal, Is.EqualTo(-8));
            Assert.That(roll.Total, Is.EqualTo(0));
        }

        [Test]
        public void Total_AppliesMinimumBeforeMultiplier()
        {
            // Arrange
            var roll = new DiceRoll(new DiceSpec(2, 6));
            roll.Roll(new MinRandom()); // [1,1]
            roll.AddModifier("veneno", -10);

            // Act
            roll.SetMinimum(5, "piso");
            roll.Multiply(2, "sello");

            // Assert
            Assert.That(roll.AdjustedSubtotal, Is.EqualTo(5));
            Assert.That(roll.Multiplier, Is.EqualTo(2));
            Assert.That(roll.Total, Is.EqualTo(10));
        }

        [Test]
        public void Multiply_IgnoresFactorsBelowOne()
        {
            // Arrange
            var roll = new DiceRoll(new DiceSpec(1, 6));
            roll.Roll(new MaxRandom()); // [6]

            // Act
            roll.Multiply(0, "nulo");
            roll.Multiply(-3, "negativo");

            // Assert
            Assert.That(roll.Multiplier, Is.EqualTo(1));
            Assert.That(roll.Total, Is.EqualTo(6));
            Assert.That(roll.MultiplierLabels, Is.Empty);
        }

        [Test]
        public void Describe_ShowsFacesModifiersMultiplierAndTotal()
        {
            // Arrange
            var roll = new DiceRoll(new DiceSpec(2, 6));
            roll.Roll(new SequenceRandom(2, 4));
            roll.AddModifier("casilla", 2);
            roll.Multiply(2, "sello");

            // Act
            string text = roll.Describe();

            // Assert
            StringAssert.Contains("2d6 [2,4]", text);
            StringAssert.Contains("+2 (casilla)", text);
            StringAssert.Contains("x2", text);
            StringAssert.Contains("= 16", text);
        }

        [Test]
        public void DiceSpec_ClampsCountAndSidesAndFormatsNotation()
        {
            Assert.That(new DiceSpec(0, 1).Notation, Is.EqualTo("1d2"));
            Assert.That(new DiceSpec(3, 8).Notation, Is.EqualTo("3d8"));
            Assert.That(new DiceSpec(1, 6, -1).Notation, Is.EqualTo("1d6-1"));
            Assert.That(new DiceSpec(2, 8, 3).Notation, Is.EqualTo("2d8+3"));
        }

        [Test]
        public void StageResult_ShowsOnlyTheDice_TheCalculationWaitsForTheResultWindow()
        {
            // Arrange
            var roll = new DiceRoll(new DiceSpec(2, 6, 1));
            roll.Roll(new CombatTestKit.SequenceRandom(3, 5));
            roll.AddModifier("Casilla", 2);
            roll.Multiply(2);

            // Act
            string result = CombatDiceStageUI.ResultLabel(roll);
            string dice = CombatDiceStageUI.DiceLabel(roll);

            // Assert
            Assert.That(result, Is.EqualTo("RESULTADO  8"));
            Assert.That(dice, Is.EqualTo("2D6"));
            Assert.That(roll.Total, Is.EqualTo(22), "El total con bonos sigue siendo otro número: lo muestra la ventana de resultado.");
        }

        // ------------------------------------------------------------------ DAI-33: escala ×10 y multiplicador

        [Test]
        public void Total_StartsAtTheCatalogBaseMultiplier()
        {
            // Arrange: un d10 que muestra 1 y Dado trucado (+4)
            DiceRoll roll = CatalogRoll(face: 1);
            roll.AddModifier("Dado trucado", 4);

            // Assert
            Assert.That(_catalog.BaseMultiplier, Is.EqualTo(ExpectedBaseMultiplier), "El catálogo por defecto parte de ×10.");
            Assert.That(roll.Multiplier, Is.EqualTo(ExpectedBaseMultiplier));
            Assert.That(roll.Total, Is.EqualTo(50), "(1 + 4) × 10.");
            Assert.That(roll.MultiplierLabels, Is.Empty, "Nada lo cambió: no hay origen que mostrar.");
        }

        [Test]
        public void Multiply_DarkSealDoublesTheMultiplierAndKeepsItsOrigin()
        {
            // Arrange
            DiceRoll roll = CatalogRoll(face: 1);
            roll.AddModifier("Dado trucado", 4);

            // Act
            roll.Multiply(2, "Sello del oscuro");

            // Assert
            Assert.That(roll.Multiplier, Is.EqualTo(20), "×10 por ×2.");
            Assert.That(roll.Total, Is.EqualTo(100), "(1 + 4) × 20.");
            Assert.That(roll.MultiplierLabels, Is.EqualTo(new[] { "Sello del oscuro ×2" }));
        }

        [TestCase(true, TestName = "Multiplier_SumThenFactor_IsThirty")]
        [TestCase(false, TestName = "Multiplier_FactorThenSum_IsThirty")]
        public void Multiplier_SumsAndFactorsDoNotDependOnTheOrder(bool sumFirst)
        {
            // Arrange
            DiceRoll roll = CatalogRoll(face: 1);
            roll.AddModifier("Dado trucado", 4);

            // Act
            if (sumFirst)
            {
                roll.AddMultiplier(5, "Furia");
                roll.Multiply(2, "Sello del oscuro");
            }
            else
            {
                roll.Multiply(2, "Sello del oscuro");
                roll.AddMultiplier(5, "Furia");
            }

            // Assert
            Assert.That(roll.Multiplier, Is.EqualTo(30), "(10 + 5) × 2.");
            Assert.That(roll.Total, Is.EqualTo(150), "(1 + 4) × 30.");
        }

        [Test]
        public void Multiplier_NeverDropsBelowOne()
        {
            // Arrange
            DiceRoll roll = CatalogRoll(face: 1);
            roll.AddModifier("Dado trucado", 4);

            // Act: una suma que dejaría el multiplicador en −5
            roll.AddMultiplier(-15, "Debilidad");

            // Assert
            Assert.That(roll.Multiplier, Is.EqualTo(1));
            Assert.That(roll.Total, Is.EqualTo(5), "(1 + 4) × 1: el multiplicador se queda en ×1, no en −5.");

            // Act: un factor no lo rescata ni lo hunde más
            roll.Multiply(2, "Sello del oscuro");

            // Assert
            Assert.That(roll.Multiplier, Is.EqualTo(1));
            Assert.That(roll.Total, Is.EqualTo(5));
        }

        [Test]
        public void AddMultiplier_KeepsTheOriginOfEachChangeInOrder()
        {
            // Arrange
            DiceRoll roll = CatalogRoll(face: 1);

            // Act
            roll.AddMultiplier(5, "Furia");
            roll.Multiply(2, "Sello del oscuro");
            roll.AddMultiplier(-3, "Pesadilla");
            roll.AddMultiplier(0, "Nada");

            // Assert
            Assert.That(roll.MultiplierLabels, Is.EqualTo(new[] { "Furia +5", "Sello del oscuro ×2", "Pesadilla −3" }));
            Assert.That(roll.BaseMultiplier, Is.EqualTo(ExpectedBaseMultiplier));
            Assert.That(roll.MultiplierSum, Is.EqualTo(2));
            Assert.That(roll.MultiplierFactor, Is.EqualTo(2));
        }

        [Test]
        public void Describe_ShowsTheMultiplierEvenWhenNothingChangedIt()
        {
            // Arrange
            DiceRoll roll = CatalogRoll(face: 1);

            // Act
            string text = roll.Describe();

            // Assert
            StringAssert.Contains("x10", text);
            StringAssert.Contains("= 10", text);
        }

        [Test]
        public void ProjectTotal_AnswersWhatAnItemWouldDoWithoutChangingTheRoll()
        {
            // Arrange: 3 en el dado y +2 de una casilla
            DiceRoll roll = CatalogRoll(face: 3);
            roll.AddModifier("Casilla", 2);

            // Act + Assert
            Assert.That(roll.ProjectTotal(), Is.EqualTo(roll.Total));
            Assert.That(roll.ProjectTotal(extraModifier: 4), Is.EqualTo(90), "(3 + 2 + 4) × 10.");
            Assert.That(roll.ProjectTotal(extraFactor: 2), Is.EqualTo(100), "(3 + 2) × 20.");
            Assert.That(roll.ProjectTotal(extraModifier: -10), Is.EqualTo(0), "Nunca por debajo de cero.");
            Assert.That(roll.Total, Is.EqualTo(50), "Proyectar no cambia la tirada.");
            Assert.That(roll.Modifiers.Count, Is.EqualTo(1));
        }

        [Test]
        public void MultiplierLine_ShowsTheMultiplierAndTheFacesTimesIt()
        {
            // Arrange
            var roll = new DiceRoll(new DiceSpec(2, 6, 1));
            roll.Roll(new SequenceRandom(3, 5));
            roll.SetBaseMultiplier(_catalog.BaseMultiplier);
            roll.AddModifier("Casilla", 2);

            // Act + Assert: solo las caras (8) por el multiplicador vigente, sin bonos ni mínimos
            Assert.That(CombatDiceStageUI.MultiplierLine(roll), Is.EqualTo("×10 = 80"));
            roll.Multiply(2, "Sello del oscuro");
            Assert.That(CombatDiceStageUI.MultiplierLine(roll), Is.EqualTo("×20 = 160"));
            Assert.That(CombatDiceStageUI.ResultLabel(roll), Is.EqualTo("RESULTADO  8"), "El número grande sigue siendo la suma de las caras.");
        }

        // ------------------------------------------- toda tirada que crea la sesión parte de la base del catálogo

        [Test]
        public void SessionRoll_BasicAttackStartsAtTheCatalogMultiplier()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");

            // Assert
            Assert.That(session.PendingRoll.Roll.Multiplier, Is.EqualTo(ExpectedBaseMultiplier));
        }

        [Test]
        public void SessionRoll_AbilityStartsAtTheCatalogMultiplier()
        {
            // Arrange: El Mago (velocidad 3) actúa primero
            List<HeroCombatantState> party = Party(_catalog.ResolveHero("Carta_1"), Hero("h1", 2), Hero("h2", 1));
            CombatSession session = Start(_catalog, party, PassiveBoss());

            // Act
            Succeeds(session.Execute(new AbilityCommand()), "Pacto Arcano");

            // Assert
            Assert.That(session.PendingRoll.Roll.Multiplier, Is.EqualTo(ExpectedBaseMultiplier));
        }

        [Test]
        public void SessionRoll_SlotEffectStartsAtTheCatalogMultiplier()
        {
            // Arrange: Restauración bajo el héroe activo
            var board = new SlotBoard();
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss(), spatial: board);
            HeroCombatantState hero = session.CurrentHero;
            board.Place(hero, new SlotEffectDefinition("restauracion_test", "Restauración", Color.green, new DiceSpec(1, 6),
                new CombatEffectDefinition(CombatEffectKind.Heal, EffectAmountMode.RollTotal)));
            List<string> rolls = CaptureRolls(session);

            // Act
            Succeeds(session.Execute(new MoveCommand()), "Mover");
            Succeeds(session.CompleteMovement(), "Completar movimiento");

            // Assert: 1d6 mínimo (1) por el multiplicador base
            Assert.That(rolls.Exists(text => text.Contains($"x{ExpectedBaseMultiplier} = {ExpectedBaseMultiplier}")), Is.True,
                "La tirada de la casilla no llevó el multiplicador base: " + string.Join(" | ", rolls));
            Assert.That(hero.Health, Is.EqualTo(DefaultHeroHealth + ExpectedBaseMultiplier));
        }

        [Test]
        public void SessionRoll_GlassCannonAndItsBacklashStartAtTheCatalogMultiplier()
        {
            // Arrange
            KeepStartingItems(_catalog, CombatItemKind.GlassCannon, CombatItemKind.ExtraTurn, CombatItemKind.Poison);
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            List<string> rolls = CaptureRolls(session);

            // Act: 10d10 al mínimo (10) por el multiplicador queda por debajo del umbral y falla
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.GlassCannon)), "Usar Cañón de cristal");
            Succeeds(session.ConfirmItemUse(), "Confirmar Cañón de cristal");
            Assert.That(session.PendingRoll.Roll.Multiplier, Is.EqualTo(ExpectedBaseMultiplier), "La tirada del cañón.");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar la tirada");

            // Assert: el retroceso es otra tirada y lleva el mismo multiplicador
            Assert.That(rolls.Exists(text => text.Contains($"Retroceso compartido: 1d6 [1] x{ExpectedBaseMultiplier} = {ExpectedBaseMultiplier}")), Is.True,
                "La tirada del retroceso no llevó el multiplicador base: " + string.Join(" | ", rolls));
            foreach (HeroCombatantState hero in session.Heroes)
                Assert.That(hero.Health, Is.EqualTo(DefaultHeroHealth - ExpectedBaseMultiplier), hero.Id);
        }

        [Test]
        public void SessionRoll_BossAttackStartsAtTheCatalogMultiplier()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            PlayHeroTurns(session);

            // Act
            Succeeds(session.PrepareNextBossAction(), "Preparar la acción del jefe");

            // Assert
            Assert.That(session.PendingBossAction.Roll.Multiplier, Is.EqualTo(ExpectedBaseMultiplier));
        }

        [Test]
        public void StepBack_HealsTheCatalogAmountAfterTheMultipliedRoll()
        {
            // Arrange: un ataque pendiente
            KeepStartingItems(_catalog, CombatItemKind.StepBack, CombatItemKind.ExtraTurn, CombatItemKind.Poison);
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            HeroCombatantState hero = session.CurrentHero;
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");

            // Act
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.StepBack)), "Usar Un paso atrás");
            Succeeds(session.ConfirmItemUse(), "Confirmar Un paso atrás");

            // Assert: −10 a la tirada (el bono no cambia de valor) y la curación diferida de la escala nueva
            Assert.That(session.PendingRoll.HealAfterResolution, Is.EqualTo(100));
            Assert.That(session.PendingRoll.Roll.Total, Is.EqualTo(0), "(1 − 10) × 10 no baja de cero.");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar la tirada");
            Assert.That(hero.Health, Is.EqualTo(DefaultHeroHealth + 100), "Un paso atrás cura 100 y puede pasar del máximo.");
        }

        // ------- los textos del juego solo nombran el multiplicador donde algo lo cambia (decisión de Francisco, DAI-33 y DAI-34)

        [Test]
        public void Descriptions_WithTheDefaultCatalog_NameTheMultiplierOnlyWhereSomethingChangesIt()
        {
            // Arrange: todo lo que el catálogo por defecto describe; aparte, lo que cambia el multiplicador
            // (el Sello del oscuro y las casillas Furia y Guardia)
            var descriptions = new List<string>();
            var changesTheMultiplier = new List<string>();
            foreach (HeroDefinition hero in _catalog.Heroes) descriptions.Add(hero.Ability.Description);
            foreach (SlotEffectDefinition slot in _catalog.SlotEffects)
            {
                bool changes = slot.Effect.Kind == CombatEffectKind.NextRollMultiplier
                               || slot.Effect.Kind == CombatEffectKind.IncomingBossMultiplier;
                (changes ? changesTheMultiplier : descriptions).Add(slot.Describe(_catalog.BaseMultiplier));
            }
            foreach (CombatItemDefinition item in _catalog.StartingItems)
                (item.Kind == CombatItemKind.DarkSeal ? changesTheMultiplier : descriptions).Add(item.Description);

            // Assert: ni «×» ni la palabra; los dados salen con su notación sola ("Cura 1d8 PV")
            Assert.That(descriptions.Count, Is.GreaterThan(0));
            foreach (string description in descriptions)
            {
                StringAssert.DoesNotContain("×", description);
                Assert.That(description, Does.Not.Contain("multiplic").IgnoreCase, description);
            }
            StringAssert.Contains("Cura 1d8 PV", _catalog.ResolveHero("Carta_2").Ability.Description);
            StringAssert.Contains("Se hace 1d6 de daño", _catalog.ResolveHero("Carta_1").Ability.Description);
            foreach (SlotEffectDefinition slot in _catalog.SlotEffects)
                if (slot.Id == "restauracion") StringAssert.Contains("cura 1d6 PV", slot.Describe(_catalog.BaseMultiplier));

            // Lo que cambia el multiplicador lo nombra, con palabras y sin «×»
            Assert.That(changesTheMultiplier.Count, Is.GreaterThan(0));
            foreach (string description in changesTheMultiplier)
            {
                StringAssert.Contains("multiplicador", description);
                StringAssert.DoesNotContain("×", description);
            }
        }
    }
}
