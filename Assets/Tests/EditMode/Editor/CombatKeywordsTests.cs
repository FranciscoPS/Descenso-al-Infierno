using System.Collections.Generic;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Las palabras clave de las descripciones: cuáles se reconocen, dónde empiezan y acaban, y cómo se
    /// colorean (o se enlazan, en TextMeshPro) sin tocar el resto del texto.
    /// </summary>
    public class CombatKeywordsTests
    {
        private static readonly Color Red = new Color(1f, 0f, 0f, 1f);
        private readonly List<CombatKeywordMatch> _matches = new List<CombatKeywordMatch>();

        [TestCase("Cura 1d8 PV a los aliados adyacentes.", "adyacentes")]
        [TestCase("Los aliados ortogonalmente adyacentes recuperan vida.", "ortogonalmente adyacentes")]
        [TestCase("Afecta a la casilla ortogonal.", "ortogonal")]
        [TestCase("Una casilla adyacente.", "adyacente")]
        public void Find_AdjacentWording_IsOneAdjacentKeyword(string text, string expected)
        {
            // Act
            CombatKeywords.Find(text, _matches);

            // Assert
            Assert.That(_matches.Count, Is.EqualTo(1));
            Assert.That(_matches[0].Keyword, Is.EqualTo(CombatKeyword.Adjacent));
            Assert.That(text.Substring(_matches[0].Start, _matches[0].Length), Is.EqualTo(expected));
        }

        [TestCase("1d6 de escudo para él y el aliado de detrás.", CombatKeyword.Behind, "detrás")]
        [TestCase("El aliado de DETRAS.", CombatKeyword.Behind, "DETRAS")]
        [TestCase("La fila del frente recibe el golpe.", CombatKeyword.Front, "frente")]
        public void Find_PositionWords_AreRecognised(string text, CombatKeyword keyword, string expected)
        {
            // Act
            CombatKeywords.Find(text, _matches);

            // Assert
            Assert.That(_matches.Count, Is.EqualTo(1));
            Assert.That(_matches[0].Keyword, Is.EqualTo(keyword));
            Assert.That(text.Substring(_matches[0].Start, _matches[0].Length), Is.EqualTo(expected));
        }

        [TestCase("Gana 1d6 de escudo.")]
        [TestCase("Enfrente de la mesa.")]
        [TestCase("")]
        [TestCase(null)]
        public void Find_TextWithoutKeywords_FindsNothing(string text)
        {
            // Act
            CombatKeywords.Find(text, _matches);

            // Assert
            Assert.That(_matches, Is.Empty);
        }

        [Test]
        public void Find_SeveralKeywords_ComeInReadingOrder()
        {
            // Arrange
            const string text = "El frente y los aliados adyacentes; luego el de detrás.";

            // Act
            CombatKeywords.Find(text, _matches);

            // Assert
            Assert.That(_matches.Count, Is.EqualTo(3));
            Assert.That(_matches[0].Keyword, Is.EqualTo(CombatKeyword.Front));
            Assert.That(_matches[1].Keyword, Is.EqualTo(CombatKeyword.Adjacent));
            Assert.That(_matches[2].Keyword, Is.EqualTo(CombatKeyword.Behind));
            Assert.That(_matches[0].End, Is.LessThanOrEqualTo(_matches[1].Start));
            Assert.That(_matches[1].End, Is.LessThanOrEqualTo(_matches[2].Start));
        }

        [Test]
        public void Highlight_WrapsOnlyTheKeyword()
        {
            // Arrange
            const string text = "Cura a los aliados adyacentes.";
            CombatKeywords.Find(text, _matches);

            // Act
            string result = CombatKeywords.Highlight(text, _matches, Red);

            // Assert
            Assert.That(result, Is.EqualTo("Cura a los aliados <color=#FF0000FF>adyacentes</color>."));
        }

        [Test]
        public void Highlight_WithLinks_NamesTheKeywordInTheLink()
        {
            // Arrange
            const string text = "El aliado de detrás.";
            CombatKeywords.Find(text, _matches);

            // Act
            string result = CombatKeywords.Highlight(text, _matches, Red, true);

            // Assert
            Assert.That(result, Is.EqualTo("El aliado de <link=\"2\"><color=#FF0000FF>detrás</color></link>."));
            Assert.That(CombatKeywords.FromLinkId("2"), Is.EqualTo(CombatKeyword.Behind));
        }

        [TestCase("0")]
        [TestCase("9")]
        [TestCase("adyacente")]
        [TestCase(null)]
        public void FromLinkId_UnknownId_IsNone(string id)
        {
            // Act
            CombatKeyword keyword = CombatKeywords.FromLinkId(id);

            // Assert
            Assert.That(keyword, Is.EqualTo(CombatKeyword.None));
        }

        [Test]
        public void Highlight_WithoutKeywords_ReturnsTheSameText()
        {
            // Arrange
            const string text = "Gana 1d6 de escudo.";
            CombatKeywords.Find(text, _matches);

            // Act
            string result = CombatKeywords.Highlight(text, _matches, Red);

            // Assert
            Assert.That(result, Is.EqualTo(text));
        }

        [Test]
        public void HeroAbilities_ThatNamePositions_CarryTheirKeyword()
        {
            // Arrange
            CombatCatalog catalog = CombatCatalog.CreateRuntimeDefaults();
            try
            {
                // Act
                string shield = catalog.ResolveHero("Carta_3").Ability.Description; // El Golem: Muralla de Piedra
                string heal = catalog.ResolveHero("Carta_2").Ability.Description;   // El Ahorcado: Ofrenda

                // Assert
                CombatKeywords.Find(shield, _matches);
                Assert.That(_matches.Exists(m => m.Keyword == CombatKeyword.Behind), Is.True, shield);
                CombatKeywords.Find(heal, _matches);
                Assert.That(_matches.Exists(m => m.Keyword == CombatKeyword.Adjacent), Is.True, heal);
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        // El dibujo del tooltip gira para que "detrás" (hacia abajo en el prefab) apunte adonde se ve en pantalla:
        // sección de abajo → sin giro; derecha → un cuarto (el Juez a la izquierda); izquierda → tres cuartos.
        [TestCase(0f, -1f, 0)]
        [TestCase(1f, 0f, 1)]
        [TestCase(0f, 1f, 2)]
        [TestCase(-1f, 0f, 3)]
        public void QuarterTurns_BehindOnScreen_TurnsTheDrawingToMatch(float x, float y, int expected)
        {
            // Act
            int turns = CombatKeywordTooltipUI.QuarterTurns(new Vector2(x, y));

            // Assert
            Assert.That(turns, Is.EqualTo(expected));
        }

        [TestCase(0.9f, -0.25f, 1)]
        [TestCase(-0.3f, -0.95f, 0)]
        [TestCase(-0.95f, 0.2f, 3)]
        [TestCase(-1f, -0.0001f, 3)]
        public void QuarterTurns_PerspectiveTilt_PicksTheNearestSide(float x, float y, int expected)
        {
            // Act
            int turns = CombatKeywordTooltipUI.QuarterTurns(new Vector2(x, y));

            // Assert
            Assert.That(turns, Is.EqualTo(expected));
        }

        [Test]
        public void QuarterTurns_NoDirection_KeepsTheBossOnTop()
        {
            // Act
            int turns = CombatKeywordTooltipUI.QuarterTurns(Vector2.zero);

            // Assert
            Assert.That(turns, Is.EqualTo(0));
        }
    }
}
