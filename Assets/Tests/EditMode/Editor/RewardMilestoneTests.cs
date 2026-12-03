using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Recompensas por vida del jefe: una oferta de 3 al cruzar cada umbral (80 %, 60 %, 40 % y 20 % por defecto); un
    /// golpe que cruza varios umbrales encola varias ofertas; un tipo ya adquirido no vuelve a ofrecerse. Los umbrales
    /// salen del catálogo (DAI-42, AC-3): se corrigen al leerlos y, si la lista está vacía, no se abre ninguna oferta.
    /// </summary>
    public class RewardMilestoneTests
    {
        /// <summary>
        /// Dado del golpe que cruza todos los umbrales de una vez: sale al máximo y pega 900 (90 × 10), así que el Juez
        /// pasa de 1000 a <see cref="HealthAfterBigBlow"/> PV (10 %), por debajo de cualquier umbral de estas pruebas.
        /// </summary>
        private const int BigBlowSides = 90;
        private const int HealthAfterBigBlow = 100;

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

        /// <summary>
        /// El golpeador ataca y se acepta cada oferta que se abre. Devuelve los umbrales de esas ofertas, en el orden en
        /// que el grupo las vio.
        /// </summary>
        private static List<int> OfferedThresholdsAfterTheBlow(CombatSession session)
        {
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada");
            var offered = new List<int>();
            while (session.Phase == CombatPhase.ItemReward)
            {
                offered.Add(session.ActiveRewardOffer.ThresholdPercent);
                Succeeds(session.AcceptItemReward(0), "Aceptar recompensa");
                Assert.That(offered.Count, Is.LessThan(20), "Ofertas de objeto sin fin.");
            }

            return offered;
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

        [Test]
        public void CatalogThresholds_ChangedTo75_50_25_OfferAtThoseThreeOnly()
        {
            // Arrange
            _catalog.SetRewardThresholds(75, 50, 25);
            CombatSession session = StartWithStriker(BigBlowSides);

            // Act
            List<int> offered = OfferedThresholdsAfterTheBlow(session);

            // Assert: la lista exacta descarta una oferta en 80, 60, 40 o 20 % y una cuarta oferta
            Assert.That(session.Boss.Health, Is.EqualTo(HealthAfterBigBlow));
            Assert.That(offered, Is.EqualTo(new[] { 75, 50, 25 }));
        }

        [Test]
        public void DefaultCatalog_OneBlowPastEveryThreshold_OffersAt80_60_40_20()
        {
            // Arrange
            CombatSession session = StartWithStriker(BigBlowSides);

            // Act
            List<int> offered = OfferedThresholdsAfterTheBlow(session);

            // Assert
            Assert.That(session.Boss.Health, Is.EqualTo(HealthAfterBigBlow));
            Assert.That(offered, Is.EqualTo(new[] { 80, 60, 40, 20 }));
        }

        [Test]
        public void CatalogWithoutTheField_KeepsTheDefaultThresholds()
        {
            // Arrange: sin ConfigureDefaults, como un catálogo guardado antes de que existiera el campo
            var bare = UnityEngine.ScriptableObject.CreateInstance<CombatCatalog>();

            // Act
            IReadOnlyList<int> thresholds = bare.RewardThresholds;
            UnityEngine.Object.DestroyImmediate(bare);

            // Assert
            Assert.That(thresholds, Is.EqualTo(new[] { 80, 60, 40, 20 }));
        }

        [Test]
        public void CatalogThresholds_EmptyList_OffersNothing()
        {
            // Arrange
            _catalog.SetRewardThresholds();
            CombatSession session = StartWithStriker(BigBlowSides);

            // Act
            List<int> offered = OfferedThresholdsAfterTheBlow(session);

            // Assert
            Assert.That(session.Boss.Health, Is.EqualTo(HealthAfterBigBlow));
            Assert.That(_catalog.RewardThresholds, Is.Empty);
            Assert.That(offered, Is.Empty);
        }

        [Test]
        public void RewardThresholds_OutOfRangeRepeatedAndUnsorted_ComeOutCleanAndHighestFirst()
        {
            // Arrange: 100 y 0 quedan fuera de 1..99; 60 está repetido; 0 y 1 acaban siendo el mismo
            _catalog.SetRewardThresholds(0, 60, 100, 1, 60, 40);

            // Act
            IReadOnlyList<int> thresholds = _catalog.RewardThresholds;

            // Assert
            Assert.That(thresholds, Is.EqualTo(new[] { 99, 60, 40, 1 }));
        }
    }
}
