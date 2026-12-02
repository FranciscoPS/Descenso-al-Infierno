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
        public void DefaultCatalog_HasHealthScaledByTen()
        {
            // Assert: DAI-33, AC-5
            Assert.That(_catalog.Boss.MaxHealth, Is.EqualTo(1000));
            Assert.That(_catalog.ResolveHero("Carta_1").MaxHealth, Is.EqualTo(220), "El Mago.");
            Assert.That(_catalog.ResolveHero("Carta_2").MaxHealth, Is.EqualTo(200), "El Ahorcado.");
            Assert.That(_catalog.ResolveHero("Carta_3").MaxHealth, Is.EqualTo(260), "El Golem.");
            Assert.That(_catalog.ResolveHero("Carta_4").MaxHealth, Is.EqualTo(240), "Pecador 1.");
            Assert.That(_catalog.ResolveHero("Carta_5").MaxHealth, Is.EqualTo(240), "Pecador 2.");
        }

        [Test]
        public void DefaultCatalogAsset_MatchesTheRuntimeDefaults()
        {
            // Arrange: el asset que juega el juego y los valores por defecto del código deben quedar idénticos (AC-5, AC-6, AC-11).
            CombatCatalog asset = CombatCatalog.LoadDefault();
            Assert.That(asset, Is.Not.Null, "No se encontró Resources/CombatData/DefaultCombatCatalog.");

            // Assert
            Assert.That(asset.BaseMultiplier, Is.EqualTo(_catalog.BaseMultiplier));
            Assert.That(asset.Boss.MaxHealth, Is.EqualTo(_catalog.Boss.MaxHealth));
            foreach (HeroDefinition expected in _catalog.Heroes)
                Assert.That(asset.ResolveHero(expected.CardKey).MaxHealth, Is.EqualTo(expected.MaxHealth), expected.CardKey);
            foreach (CombatItemDefinition expected in _catalog.StartingItems)
            {
                CombatItemDefinition actual = null;
                foreach (CombatItemDefinition candidate in asset.StartingItems)
                    if (candidate.Kind == expected.Kind) actual = candidate;
                Assert.That(actual, Is.Not.Null, expected.Kind.ToString());
                Assert.That(actual.SavedHealth, Is.EqualTo(expected.SavedHealth), expected.Kind + " PV al salvar");
                Assert.That(actual.Healing, Is.EqualTo(expected.Healing), expected.Kind + " curación");
                Assert.That(actual.GlassCannon.FailThreshold, Is.EqualTo(expected.GlassCannon.FailThreshold), expected.Kind + " umbral");
                Assert.That(actual.GlassCannon.TopDamage, Is.EqualTo(expected.GlassCannon.TopDamage), expected.Kind + " daño máximo");
                Assert.That(actual.GlassCannon.Tiers.Count, Is.EqualTo(expected.GlassCannon.Tiers.Count), expected.Kind + " tramos");
                for (int i = 0; i < expected.GlassCannon.Tiers.Count; i++)
                {
                    Assert.That(actual.GlassCannon.Tiers[i].MaxBaseTotal, Is.EqualTo(expected.GlassCannon.Tiers[i].MaxBaseTotal));
                    Assert.That(actual.GlassCannon.Tiers[i].Damage, Is.EqualTo(expected.GlassCannon.Tiers[i].Damage));
                }
            }

            // DAI-34: las casillas especiales del asset, una a una, son las del código (sus entradas se escriben a mano en el YAML).
            Assert.That(asset.SlotEffects.Count, Is.EqualTo(_catalog.SlotEffects.Count), "Número de casillas especiales");
            for (int i = 0; i < _catalog.SlotEffects.Count; i++)
            {
                SlotEffectDefinition expected = _catalog.SlotEffects[i];
                SlotEffectDefinition actual = asset.SlotEffects[i];
                Assert.That(actual.Id, Is.EqualTo(expected.Id));
                Assert.That(actual.DisplayName, Is.EqualTo(expected.DisplayName), expected.Id + " nombre");
                Assert.That(actual.Effect.Kind, Is.EqualTo(expected.Effect.Kind), expected.Id + " tipo");
                Assert.That(actual.Effect.AmountMode, Is.EqualTo(expected.Effect.AmountMode), expected.Id + " modo");
                Assert.That(actual.Effect.FixedAmount, Is.EqualTo(expected.Effect.FixedAmount), expected.Id + " cantidad");
                Assert.That(actual.Dice.Notation, Is.EqualTo(expected.Dice.Notation), expected.Id + " dado");
                Assert.That(actual.Describe(asset.BaseMultiplier), Is.EqualTo(expected.Describe(_catalog.BaseMultiplier)), expected.Id + " texto del tooltip");
            }
        }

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
            // Arrange: dos héroes de 1 PV caen en el primer turno del jefe (2d8 mínimo = 2 × 10 = 20 por acción).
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
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada"); // 1d6 máximo = 6, por el multiplicador: 60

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
