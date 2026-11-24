using System.Linq;
using System.Reflection;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Dar un objeto a un héroe. Los que piden héroe van directos a elegirlo en el tablero: elegirlo es la
    /// confirmación. Los demás siguen esperando su confirmación. Elegir aplica el objeto y devuelve el turno;
    /// cancelar devuelve el objeto a la mano.
    /// </summary>
    public class CombatItemTargetingTests
    {
        private CombatCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = CombatCatalog.CreateRuntimeDefaults();
            // Exactly three items: the three opening offers hand all of them over, whatever their order.
            KeepStartingItems(_catalog, CombatItemKind.LightFragment, CombatItemKind.LightBoots, CombatItemKind.Poison);
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        [Test]
        public void UseItem_ThatNeedsAHero_GoesStraightToChoosingIt()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());

            // Act
            CombatCommandResult result = session.Execute(new UseItemCommand(CombatItemKind.LightFragment));

            // Assert
            Succeeds(result, "Usar Fragmento de luz");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.ItemTargeting));
            Assert.That(session.PendingTargetItem, Is.EqualTo(CombatItemKind.LightFragment));
            Assert.That(session.PendingItemConfirmation, Is.Null);
        }

        [Test]
        public void UseItem_WithoutAHero_StillWaitsForConfirmation()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());

            // Act
            CombatCommandResult result = session.Execute(new UseItemCommand(CombatItemKind.Poison));

            // Assert
            Succeeds(result, "Usar Una pizca de veneno");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.PendingItemConfirmation, Is.EqualTo(CombatItemKind.Poison));
            Assert.That(session.PendingTargetItem, Is.Null);
        }

        [Test]
        public void SelectItemTarget_GivesTheItemAndReturnsToTheTurn()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.LightFragment)), "Usar Fragmento de luz");
            HeroCombatantState target = session.Heroes[2];

            // Act
            CombatCommandResult result = session.SelectItemTarget(target.PartyIndex);

            // Assert
            Succeeds(result, "Elegir héroe");
            Assert.That(target.HasDeathWard, Is.True);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(0));
        }

        [Test]
        public void CancelItemTargeting_PutsTheItemBackInTheHand()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.LightFragment)), "Usar Fragmento de luz");

            // Act
            CombatCommandResult result = session.CancelItemTargeting();

            // Assert
            Succeeds(result, "Cancelar");
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            Assert.That(session.PendingTargetItem, Is.Null);
            Assert.That(session.GetItemUses(CombatItemKind.LightFragment), Is.EqualTo(1));
        }

        [Test]
        public void LightBoots_OnlyTheActiveHeroCanBeChosen()
        {
            // Arrange
            CombatSession session = Start(_catalog, DefaultParty(), PassiveBoss());

            // Act
            Succeeds(session.Execute(new UseItemCommand(CombatItemKind.LightBoots)), "Usar Botas ligeras");

            // Assert
            foreach (HeroCombatantState hero in session.Heroes)
                Assert.That(session.CanSelectItemTarget(hero.PartyIndex, out _), Is.EqualTo(hero == session.CurrentHero), hero.DisplayName);
        }

        private static void KeepStartingItems(CombatCatalog catalog, params CombatItemKind[] kinds)
        {
            CombatItemDefinition[] kept = catalog.StartingItems.Where(item => kinds.Contains(item.Kind)).ToArray();
            Assert.That(kept.Length, Is.EqualTo(kinds.Length), "El catálogo por defecto no tiene todos esos objetos.");
            FieldInfo field = typeof(CombatCatalog).GetField("startingItems", BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(catalog, kept);
        }
    }
}
