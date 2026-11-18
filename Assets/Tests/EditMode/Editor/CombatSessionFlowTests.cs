using System.Collections.Generic;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// El flujo de un combate: tres héroes obligatorios, tres ofertas iniciales, orden por velocidad,
    /// presupuesto de acciones del jefe y las dos salidas (victoria y derrota).
    /// </summary>
    public class CombatSessionFlowTests
    {
        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp() => _catalog = CombatCatalog.CreateRuntimeDefaults();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        [Test]
        public void Start_RequiresExactlyThreeHeroes()
        {
            // Arrange
            var session = new CombatSession(_catalog, new EmptyBoard(), new MinRandom());
            List<HeroCombatantState> two = Party(Hero("a", 1), Hero("b", 2));

            // Act
            CombatCommandResult result = session.Start(two, new BossCombatantState(PassiveBoss()));

            // Assert
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Error, Is.Not.Empty);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.Preparation));
        }

        [Test]
        public void Start_OpensThreeInitialOffersBeforeTheFirstTurn()
        {
            // Arrange
            var session = new CombatSession(_catalog, new EmptyBoard(), new MinRandom(), rewardRandom: new MinRandom());
            Succeeds(session.Start(DefaultParty(), new BossCombatantState(PassiveBoss())), "Start");

            // Act
            int offers = 0;
            while (session.Phase == CombatPhase.ItemReward)
            {
                ItemRewardOffer offer = session.ActiveRewardOffer;
                Assert.That(offer.Source, Is.EqualTo(ItemRewardSource.CombatStart));
                Assert.That(offer.Options.Count, Is.EqualTo(3));
                Succeeds(session.AcceptItemReward(0), "Aceptar oferta inicial");
                offers++;
            }

            // Assert
            Assert.That(offers, Is.EqualTo(3));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.Round, Is.EqualTo(1));
            Assert.That(session.Items.Count, Is.EqualTo(3));
        }

        [Test]
        public void HeroTurns_FollowDescendingSpeed()
        {
            // Arrange
            List<HeroCombatantState> party = Party(Hero("lento", 1), Hero("veloz", 3), Hero("medio", 2));
            CombatSession session = Start(_catalog, party, PassiveBoss());

            // Act
            var order = new List<string>();
            while (session.Phase == CombatPhase.PlayerAction)
            {
                order.Add(session.CurrentHero.Id);
                AttackAndEndTurn(session);
            }

            // Assert
            Assert.That(order, Is.EqualTo(new[] { "veloz", "medio", "lento" }));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn));
        }

        [Test]
        public void BossTurn_BudgetIsLivingHeroesMinusOne()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());

            // Act
            PlayHeroTurns(session);

            // Assert
            Assert.That(session.BossActionBudget, Is.EqualTo(2));
            RunBossTurn(session);
            Assert.That(session.Round, Is.EqualTo(2));
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
        }

        [Test]
        public void BossTurn_WithOneHeroAliveKeepsOneActionAndCanEndTheFight()
        {
            // Arrange: dos héroes de 1 PV caen en el primer turno del jefe (2d8 mínimo = 2 por acción).
            List<HeroCombatantState> party = Party(Hero("fragil0", 3, 1), Hero("fragil1", 2, 1), Hero("firme", 1, 100));
            CombatSession session = Start(_catalog, party, PassiveBoss());
            PlayRound(session);
            Assert.That(party[0].IsAlive, Is.False);
            Assert.That(party[1].IsAlive, Is.False);
            Assert.That(party[2].IsAlive, Is.True);

            // Act
            PlayHeroTurns(session);

            // Assert
            Assert.That(session.BossActionBudget, Is.EqualTo(1), "max(1, vivos - 1) con un solo héroe vivo.");
        }

        [Test]
        public void Boss_DefeatedByLethalHitEndsInVictory()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss(health: 3), random: new MaxRandom());

            // Act
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada"); // 1d6 máximo = 6

            // Assert
            Assert.That(session.Boss.IsAlive, Is.False);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.Victory));
            Assert.That(session.IsTerminal, Is.True);
        }

        [Test]
        public void Party_WipedOutEndsInDefeat()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(health: 1), PassiveBoss());

            // Act
            for (int round = 0; round < 4 && !session.IsTerminal; round++)
                PlayRound(session);

            // Assert
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.Defeat));
            foreach (HeroCombatantState hero in session.Heroes)
                Assert.That(hero.IsAlive, Is.False, hero.Id + " sigue vivo.");
        }
    }
}
