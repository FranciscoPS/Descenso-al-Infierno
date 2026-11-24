using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>La tirada: caras, bono de la especificación, modificadores, mínimo y multiplicador.</summary>
    public class DiceRollTests
    {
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
    }
}
