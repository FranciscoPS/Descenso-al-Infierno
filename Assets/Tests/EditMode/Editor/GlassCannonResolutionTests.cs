using DescensoCartas3D.Combat;
using NUnit.Framework;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Cañón de cristal (10d10): el total modificado por objetos decide si acierta (más de 50);
    /// la tirada base, antes de objetos, decide el tramo de daño: ≤60 / 61–70 / 71–80 / 81–90 / ≥91
    /// → 15 / 25 / 35 / 50 / 70. Un fallo (0) cuesta 1d6 de retroceso a todos los héroes.
    /// </summary>
    public class GlassCannonResolutionTests
    {
        [TestCase(50, 50, 0, TestName = "ResolveDamage_FiftyOrLess_Misses")]
        [TestCase(51, 51, 15, TestName = "ResolveDamage_FiftyOne_HitsForFifteen")]
        [TestCase(30, 60, 15, TestName = "ResolveDamage_RescuedMiss_DealsMinimumTier")]
        [TestCase(53, 106, 15, TestName = "ResolveDamage_DoubledBase53_KeepsFifteen")]
        [TestCase(60, 60, 15, TestName = "ResolveDamage_Base60_IsFifteen")]
        [TestCase(61, 61, 25, TestName = "ResolveDamage_Base61_IsTwentyFive")]
        [TestCase(70, 140, 25, TestName = "ResolveDamage_DoubledBase70_KeepsTwentyFive")]
        [TestCase(71, 71, 35, TestName = "ResolveDamage_Base71_IsThirtyFive")]
        [TestCase(80, 80, 35, TestName = "ResolveDamage_Base80_IsThirtyFive")]
        [TestCase(81, 81, 50, TestName = "ResolveDamage_Base81_IsFifty")]
        [TestCase(90, 90, 50, TestName = "ResolveDamage_Base90_IsFifty")]
        [TestCase(91, 91, 70, TestName = "ResolveDamage_Base91_IsSeventy")]
        [TestCase(100, 100, 70, TestName = "ResolveDamage_Base100_IsSeventy")]
        [TestCase(100, 50, 0, TestName = "ResolveDamage_ModifiedDownToFifty_Misses")]
        public void ResolveDamage_HitByModifiedTotalTierByBaseRoll(int baseTotal, int modifiedTotal, int expectedDamage)
        {
            // Act
            int damage = GlassCannonResolution.ResolveDamage(baseTotal, modifiedTotal);

            // Assert
            Assert.That(damage, Is.EqualTo(expectedDamage));
        }
    }
}
