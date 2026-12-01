using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Cañón de cristal (10d10), a escala ×10 (DAI-33): el total modificado por objetos y multiplicador decide si acierta
    /// (más de 500); la tirada base, la suma de los dados antes de objetos, decide el tramo de daño: ≤60 / 61–70 / 71–80 /
    /// 81–90 / ≥91 → 150 / 250 / 350 / 500 / 700. Un fallo (0) cuesta el retroceso (1d6) a todos los héroes. Los números
    /// salen del catálogo por defecto, no del código.
    /// </summary>
    public class GlassCannonResolutionTests
    {
        private CombatCatalog _catalog;
        private GlassCannonRules _rules;

        [SetUp]
        public void SetUp()
        {
            _catalog = CombatCatalog.CreateRuntimeDefaults();
            _rules = _catalog.StartingItems.First(item => item.Kind == CombatItemKind.GlassCannon).GlassCannon;
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        // modifiedTotal = tirada base × multiplicador (×10; ×20 con el Sello del oscuro).
        [TestCase(50, 500, 0, TestName = "ResolveDamage_FiveHundredOrLess_Misses")]
        [TestCase(51, 510, 150, TestName = "ResolveDamage_FiveHundredAndTen_HitsForOneHundredFifty")]
        [TestCase(30, 600, 150, TestName = "ResolveDamage_RescuedMiss_DealsMinimumTier")]
        [TestCase(53, 1060, 150, TestName = "ResolveDamage_DoubledBase53_KeepsOneHundredFifty")]
        [TestCase(60, 600, 150, TestName = "ResolveDamage_Base60_IsOneHundredFifty")]
        [TestCase(61, 610, 250, TestName = "ResolveDamage_Base61_IsTwoHundredFifty")]
        [TestCase(70, 1400, 250, TestName = "ResolveDamage_DoubledBase70_KeepsTwoHundredFifty")]
        [TestCase(71, 710, 350, TestName = "ResolveDamage_Base71_IsThreeHundredFifty")]
        [TestCase(80, 800, 350, TestName = "ResolveDamage_Base80_IsThreeHundredFifty")]
        [TestCase(81, 810, 500, TestName = "ResolveDamage_Base81_IsFiveHundred")]
        [TestCase(90, 900, 500, TestName = "ResolveDamage_Base90_IsFiveHundred")]
        [TestCase(91, 910, 700, TestName = "ResolveDamage_Base91_IsSevenHundred")]
        [TestCase(100, 1000, 700, TestName = "ResolveDamage_Base100_IsSevenHundred")]
        [TestCase(100, 500, 0, TestName = "ResolveDamage_ModifiedDownToFiveHundred_Misses")]
        public void ResolveDamage_HitByModifiedTotalTierByBaseRoll(int baseTotal, int modifiedTotal, int expectedDamage)
        {
            // Act
            int damage = GlassCannonResolution.ResolveDamage(_rules, baseTotal, modifiedTotal);

            // Assert
            Assert.That(damage, Is.EqualTo(expectedDamage));
        }

        [Test]
        public void Rules_DefaultsAreTheScaledNumbersOfTheStory()
        {
            // Assert: umbral 500 y daños 150 / 250 / 350 / 500 / 700 (DAI-33, AC-6), todos datos de la definición del objeto.
            Assert.That(_rules.FailThreshold, Is.EqualTo(500));
            Assert.That(_rules.Tiers.Select(tier => tier.MaxBaseTotal), Is.EqualTo(new[] { 60, 70, 80, 90 }));
            Assert.That(_rules.Tiers.Select(tier => tier.Damage), Is.EqualTo(new[] { 150, 250, 350, 500 }));
            Assert.That(_rules.TopDamage, Is.EqualTo(700));
        }

        [Test]
        public void Description_ShowsTheNumbersOfTheRules()
        {
            // Act
            string description = _catalog.StartingItems.First(item => item.Kind == CombatItemKind.GlassCannon).Description;

            // Assert
            StringAssert.Contains($"Más de {_rules.FailThreshold}", description);
            StringAssert.Contains($"de {_rules.MinimumDamage} a {_rules.TopDamage} de daño", description);
        }
    }
}
