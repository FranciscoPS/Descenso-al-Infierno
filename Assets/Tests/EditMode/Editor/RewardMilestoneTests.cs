using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Recompensas por vida del jefe: una oferta de 3 al cruzar 80 %, 60 %, 40 % y 20 %; un golpe que
    /// cruza varios umbrales encola varias ofertas; un tipo ya adquirido no vuelve a ofrecerse.
    /// </summary>
    public class RewardMilestoneTests
    {
        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        private CombatSession StartWithStriker(int strikerSides)
        {
            // El primer héroe lleva un dado de `strikerSides` caras y solo su primera tirada sale al máximo.
            List<HeroCombatantState> party = Party(
                Hero("golpeador", 3, 100, new DiceSpec(1, strikerSides)),
                Hero("h1", 2),
                Hero("h2", 1));
            return Start(_catalog, party, _catalog.Boss, random: new SequenceRandom(strikerSides));
        }

        [Test]
        public void BossHealth_CrossingEightyPercentOffersOneItem()
        {
            // Arrange
            CombatSession session = StartWithStriker(30);

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada"); // 1000 -> 700 (30 × 10 = 300)

            // Assert
            Assert.That(session.Boss.Health, Is.EqualTo(700));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.ItemReward));
            ItemRewardOffer offer = session.ActiveRewardOffer;
            Assert.That(offer.Source, Is.Not.EqualTo(ItemRewardSource.CombatStart));
            Assert.That(offer.ThresholdPercent, Is.EqualTo(80));
            Assert.That(offer.Options.Count, Is.EqualTo(3));

            CombatItemKind chosen = offer.Options[0].Kind;
            int usesBefore = session.GetItemUses(chosen);
            Succeeds(session.AcceptItemReward(0), "Aceptar recompensa");
            Assert.That(session.GetItemUses(chosen), Is.GreaterThan(usesBefore));
            Assert.That(session.Phase, Is.Not.EqualTo(CombatPhase.ItemReward));
        }

        [Test]
        public void BossHealth_OneHitAcrossTwoThresholdsQueuesTwoOffersWithoutRepeatingKinds()
        {
            // Arrange
            CombatSession session = StartWithStriker(45);

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada"); // 1000 -> 550 (45 × 10 = 450): cruza 80 % y 60 %

            // Assert: primera oferta (80 %)
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.ItemReward));
            ItemRewardOffer first = session.ActiveRewardOffer;
            Assert.That(first.ThresholdPercent, Is.EqualTo(80));
            CombatItemKind chosen = first.Options[0].Kind;
            Succeeds(session.AcceptItemReward(0), "Aceptar primera recompensa");

            // Segunda oferta (60 %), sin el tipo ya adquirido
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.ItemReward));
            ItemRewardOffer second = session.ActiveRewardOffer;
            Assert.That(second.ThresholdPercent, Is.EqualTo(60));
            Assert.That(second.Options.Select(option => option.Kind), Has.None.EqualTo(chosen));
            Succeeds(session.AcceptItemReward(0), "Aceptar segunda recompensa");
            Assert.That(session.Phase, Is.Not.EqualTo(CombatPhase.ItemReward));
        }
    }
}
