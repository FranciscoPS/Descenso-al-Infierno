using System.Text.RegularExpressions;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Las líneas del aviso de la reacción al golpe del Juez (DAI-37): qué le pasa a cada héroe golpeado tal como está el
    /// golpe y con el objeto que está bajo el cursor. Los números salen de partidas reales; aquí se prueba lo que se lee, con
    /// los textos por defecto de la vista y sin las etiquetas de texto enriquecido. El golpe es de 120 (caras 4, 4 y 4 por el
    /// multiplicador base ×10) salvo que el test diga otro y, con el azar mínimo, cae sobre el primer héroe: el mago.
    /// </summary>
    public class ReactionNoticeTests
    {
        private static int[] Faces12 => new[] { 4, 4, 4 };   // 12 × 10 = 120
        private static int[] Faces23 => new[] { 8, 8, 7 };   // 23 × 10 = 230

        private CombatCatalog _catalog;
        private CombatReactionNoticeView _view;

        [SetUp]
        public void SetUp()
        {
            _catalog = CombatCatalog.CreateRuntimeDefaults();
            _view = new GameObject("AvisoObjeto").AddComponent<CombatReactionNoticeView>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_view.gameObject);
            Object.DestroyImmediate(_catalog);
        }

        // ------------------------------------------------------------------ ayudas

        /// <summary>La reacción abierta sobre el mago con esos PV y solo esos objetos en la mano.</summary>
        private CombatSession HitOnTheMage(int health, params CombatItemKind[] hand)
        {
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1000);
            session.Heroes[0].SetHealth(health);
            OpenReaction(session, Faces12, hand);
            return session;
        }

        /// <summary>La reacción abierta con Juicio Encadenado sobre el mago y el golem, los dos con 90 PV y el golem con ese escudo.</summary>
        private CombatSession HitOnMageAndGolem(int golemShield, params CombatItemKind[] hand)
            => HitOnMageAndGolem(golemShield, Faces12, hand);

        private CombatSession HitOnMageAndGolem(int golemShield, int[] faces, params CombatItemKind[] hand)
        {
            // Intervalo 1: el primer turno del Juez abre con el golpe cargado, que cae sobre los encadenados.
            CombatSession session = AtBossTurn(chargedStrikeInterval: 1);
            for (int i = 0; i < 2; i++)
            {
                session.Heroes[i].Chain();
                session.Heroes[i].SetHealth(90);
            }
            session.Heroes[1].SetShield(golemShield);
            OpenReaction(session, faces, hand);
            Assert.That(session.Reaction.Hits.Count, Is.EqualTo(2), "El golpe cae sobre los dos encadenados.");
            return session;
        }

        private CombatSession AtBossTurn(int chargedStrikeInterval)
        {
            CombatSession session = Start(_catalog, Party(Hero("mago", 3), Hero("golem", 2), Hero("ahorcado", 1)),
                HittingBoss(chargedStrikeInterval), physicalBossRolls: true);
            PlayHeroTurns(session);
            return session;
        }

        private static void OpenReaction(CombatSession session, int[] faces, CombatItemKind[] hand)
        {
            SetHand(session, hand);
            ThrowJudge(session, faces);
            Assert.That(session.TryOpenBossReaction(), Is.True, "Algún objeto de la mano mejora el golpe.");
        }

        /// <summary>La línea de ese golpe, en el orden de <see cref="BossReaction.Hits"/>, con un objeto bajo el cursor o sin ninguno.</summary>
        private string RichLine(CombatSession session, int hit, CombatItemKind? inView = null)
        {
            BossReaction reaction = session.Reaction;
            BossReactionOption item = inView.HasValue ? reaction.GetOption(inView.Value) : null;
            Assert.That(item != null, Is.EqualTo(inView.HasValue), "El objeto bajo el cursor tiene que estar en la mano.");
            return CombatReactionNoticeUI.ComposeLine(_view, reaction.Hits[hit], item);
        }

        private string Line(CombatSession session, int hit, CombatItemKind? inView = null)
            => Regex.Replace(RichLine(session, hit, inView), "<[^>]+>", string.Empty);

        private static string ColorTag(Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>";

        // ------------------------------------------------------------------ el golpe tal como está

        [Test]
        public void HitThatKills_SaysHeFalls()
        {
            // Arrange: 90 PV; el Fragmento está en la mano, pero no bajo el cursor
            CombatSession session = HitOnTheMage(90, CombatItemKind.LightFragment);

            // Act
            string line = Line(session, 0);

            // Assert
            Assert.That(line, Is.EqualTo("MAGO · 120 de daño · CAE"));
        }

        [Test]
        public void HitThatDoesNotKill_SaysTheHealthLeft()
        {
            // Arrange: 220 − 120 = 100
            CombatSession session = HitOnTheMage(220, CombatItemKind.Poison);

            // Act
            string line = Line(session, 0);

            // Assert
            Assert.That(line, Is.EqualTo("MAGO · 120 de daño · QUEDA CON 100 PV"));
        }

        [Test]
        public void StepBackAlreadyUsed_SaysTheLoweredHitAndTheHealToCome()
        {
            // Arrange: (12 − 10) × 10 = 20; con un solo héroe golpeado el objeto va a él
            CombatSession session = HitOnTheMage(90, CombatItemKind.StepBack);
            int healing = session.GetItemDefinition(CombatItemKind.StepBack).Healing;
            Succeeds(session.UseReactionItem(CombatItemKind.StepBack), "Usar Un paso atrás");

            // Act
            string line = Line(session, 0);

            // Assert
            Assert.That(line, Is.EqualTo($"MAGO · 20 de daño · QUEDA CON 70 PV +{healing}"));
        }

        // ------------------------------------------------------------------ con el objeto bajo el cursor

        [Test]
        public void PoisonInView_ShowsTheDamageBeforeAndAfter()
        {
            // Arrange: (12 − 5) × 10 = 70; 220 − 70 = 150
            CombatSession session = HitOnTheMage(220, CombatItemKind.Poison);

            // Act
            string line = Line(session, 0, CombatItemKind.Poison);

            // Assert
            Assert.That(line, Is.EqualTo("MAGO · 120 → 70 · QUEDA CON 150 PV"));
        }

        [Test]
        public void LightFragmentInView_KeepsTheDamageAndShowsTheSavedHealth()
        {
            // Arrange
            CombatSession session = HitOnTheMage(90, CombatItemKind.LightFragment);
            int savedHealth = session.GetItemDefinition(CombatItemKind.LightFragment).SavedHealth;

            // Act
            string line = Line(session, 0, CombatItemKind.LightFragment);

            // Assert
            Assert.That(line, Is.EqualTo($"MAGO · 120 de daño · QUEDA CON {savedHealth} PV"));
        }

        [Test]
        public void StepBackInView_ShowsTheLoweredHitAndTheHealToCome()
        {
            // Arrange
            CombatSession session = HitOnTheMage(90, CombatItemKind.StepBack);
            int healing = session.GetItemDefinition(CombatItemKind.StepBack).Healing;

            // Act
            string line = Line(session, 0, CombatItemKind.StepBack);

            // Assert
            Assert.That(line, Is.EqualTo($"MAGO · 120 → 20 · QUEDA CON 70 PV +{healing}"));
        }

        // ------------------------------------------------------------------ dos héroes golpeados

        [Test]
        public void ItemForOneHeroThatTwoCanTake_SaysIfYouChooseHimInBothLines()
        {
            // Arrange: los dos caen y el Fragmento salvaría a cualquiera, pero solo a uno
            CombatSession session = HitOnMageAndGolem(golemShield: 0, CombatItemKind.LightFragment);
            int savedHealth = session.GetItemDefinition(CombatItemKind.LightFragment).SavedHealth;

            // Act
            string mage = Line(session, 0, CombatItemKind.LightFragment);
            string golem = Line(session, 1, CombatItemKind.LightFragment);

            // Assert
            Assert.That(mage, Is.EqualTo($"MAGO · 120 de daño · SI LO ELIGES: {savedHealth} PV"));
            Assert.That(golem, Is.EqualTo($"GOLEM · 120 de daño · SI LO ELIGES: {savedHealth} PV"));
        }

        [Test]
        public void StepBackThatTwoCanTake_AddsTheHealOfTheOneYouChoose()
        {
            // Arrange: la tirada baja para los dos; la cura es solo de quien se elija
            CombatSession session = HitOnMageAndGolem(golemShield: 0, CombatItemKind.StepBack);
            int healing = session.GetItemDefinition(CombatItemKind.StepBack).Healing;

            // Act
            string mage = Line(session, 0, CombatItemKind.StepBack);
            string golem = Line(session, 1, CombatItemKind.StepBack);

            // Assert
            Assert.That(mage, Is.EqualTo($"MAGO · 120 → 20 · SI LO ELIGES: 70 PV +{healing}"));
            Assert.That(golem, Is.EqualTo($"GOLEM · 120 → 20 · SI LO ELIGES: 70 PV +{healing}"));
        }

        [Test]
        public void HeroWhoFallsEvenIfChosen_OnlySaysHeFalls()
        {
            // Arrange: 230 contra 90 PV. Un paso atrás solo deja 130; ayuda porque con el veneno quedan 80
            CombatSession session = HitOnMageAndGolem(golemShield: 0, Faces23, CombatItemKind.Poison, CombatItemKind.StepBack);

            // Act
            string mage = Line(session, 0, CombatItemKind.StepBack);

            // Assert
            Assert.That(mage, Is.EqualTo("MAGO · 230 → 130 · CAE"));
        }

        [Test]
        public void HeroWhoCannotReceiveTheItem_IsNotPromisedItsHeal()
        {
            // Arrange: el escudo del golem absorbe los 120: el golpe no le quita PV y Un paso atrás solo puede ir al mago
            CombatSession session = HitOnMageAndGolem(golemShield: 120, CombatItemKind.StepBack);
            int healing = session.GetItemDefinition(CombatItemKind.StepBack).Healing;

            // Act
            string mage = Line(session, 0, CombatItemKind.StepBack);
            string golem = Line(session, 1, CombatItemKind.StepBack);

            // Assert: la tirada baja para los dos; la cura es solo del mago
            Assert.That(mage, Is.EqualTo($"MAGO · 120 → 20 · QUEDA CON 70 PV +{healing}"));
            Assert.That(golem, Is.EqualTo("GOLEM · 120 → 20 · QUEDA CON 90 PV"));
        }

        // ------------------------------------------------------------------ lo que se edita en la vista

        [Test]
        public void TextEditedInTheView_IsTheOneShown()
        {
            // Arrange
            CombatSession session = HitOnTheMage(90, CombatItemKind.LightFragment);
            _view.cae = "MUERE";

            // Act
            string line = Line(session, 0);

            // Assert
            Assert.That(line, Is.EqualTo("MAGO · 120 de daño · MUERE"));
        }

        [Test]
        public void ResultColour_TellsFallingSurvivingAndWithAnItemApart()
        {
            // Arrange
            CombatSession lethal = HitOnTheMage(90, CombatItemKind.LightFragment);
            CombatSession survivable = HitOnTheMage(220, CombatItemKind.Poison);

            // Act
            string falls = RichLine(lethal, 0);
            string withItem = RichLine(lethal, 0, CombatItemKind.LightFragment);
            string survives = RichLine(survivable, 0);

            // Assert
            Assert.That(falls, Does.Contain(ColorTag(_view.colorCae) + "CAE</color>"));
            Assert.That(withItem, Does.Contain(ColorTag(_view.colorConObjeto) + "QUEDA CON"));
            Assert.That(survives, Does.Contain(ColorTag(_view.colorQueda) + "QUEDA CON"));
        }
    }
}
