using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Dados justos (DAI-39). El mazo: cada cara sale las mismas veces por pasada, la carta sacada deja el montón, el
    /// montón vacío se rellena y la última cara pesa menos. El lanzador automático que saca de él. Y las simetrías del
    /// dado, con las que la bandeja gira los números (no el dado) para que caiga en la cara del mazo.
    /// </summary>
    public class FairDiceDeckTests
    {
        private const int CopiesPerFace = 2;
        private const float RepeatWeight = 0.5f;
        private const int HalfWeight = FairDiceDeck.WeightScale / 2;
        private const int D6 = 6;
        private const int D8 = 8;
        private const int FullD6Pile = D6 * CopiesPerFace;
        // Tras la primera carta de un d6 quedan diez de otras caras, a peso entero, y una de la misma, a la mitad.
        private const int SecondDrawTotal = 10 * FairDiceDeck.WeightScale + HalfWeight;
        private const int ModifierValue = 2;

        // Peticiones dispares para que las cartas no salgan en el orden del montón (SequenceRandom las recorta al rango).
        private static readonly int[] ScatteredPicks =
        {
            700, 3, 450, 999, 120, 640, 15, 380, 200, 90, 60, 1, 830, 77, 510, 260, 940, 33, 170, 405, 580, 22, 310, 8
        };

        /// <summary>Azar del test: devuelve los valores dados (después, el mínimo) y apunta el máximo que le piden cada vez.</summary>
        private sealed class RecordingRandom : IRandomSource
        {
            private readonly Queue<int> _picks;

            public List<int> Maximums { get; } = new List<int>();

            public RecordingRandom(params int[] picks) => _picks = new Queue<int>(picks);

            public int NextInclusive(int minimum, int maximum)
            {
                Maximums.Add(maximum);
                return _picks.Count > 0 ? _picks.Dequeue() : minimum;
            }
        }

        private static FairDiceDeck Deck(IRandomSource random, float repeatWeight = RepeatWeight)
            => new FairDiceDeck(random, CopiesPerFace, repeatWeight);

        private static List<int> DrawMany(FairDiceDeck deck, int sides, int draws)
        {
            var faces = new List<int>(draws);
            for (int i = 0; i < draws; i++) faces.Add(deck.Draw(sides));
            return faces;
        }

        private static void AssertEveryFaceComesUp(IEnumerable<int> faces, int sides, int times)
        {
            for (int face = 1; face <= sides; face++)
                Assert.That(faces.Count(drawn => drawn == face), Is.EqualTo(times), $"Cara {face}");
        }

        [Test]
        public void Draw_OnePassThroughTheD6Pile_GivesEachFaceExactlyTwice()
        {
            // Arrange
            FairDiceDeck deck = Deck(new SequenceRandom(ScatteredPicks));

            // Act
            List<int> faces = DrawMany(deck, D6, FullD6Pile);

            // Assert
            AssertEveryFaceComesUp(faces, D6, CopiesPerFace);
        }

        [Test]
        public void Draw_SecondDraw_WeighsTheFaceJustDrawnAtHalf()
        {
            // Arrange
            var random = new RecordingRandom();
            FairDiceDeck deck = Deck(random);

            // Act
            deck.Draw(D6);
            deck.Draw(D6);

            // Assert: primero doce cartas a peso entero; después diez enteras y la que repite cara, a la mitad.
            Assert.That(random.Maximums, Is.EqualTo(new[] { FullD6Pile * FairDiceDeck.WeightScale, SecondDrawTotal }));
        }

        [Test]
        public void Draw_FaceJustDrawn_WinsInHalfTheValuesOfAnotherCard()
        {
            // Arrange
            int repeated = 0;
            int anotherFace = 0;

            // Act: la misma primera carta cada vez y, después, cada valor que el mazo puede pedir.
            for (int pick = 1; pick <= SecondDrawTotal; pick++)
            {
                FairDiceDeck deck = Deck(new SequenceRandom(1, pick));
                int first = deck.Draw(D6);
                int second = deck.Draw(D6);
                if (second == first) repeated++;
                else if (second == first % D6 + 1) anotherFace++;
            }

            // Assert: queda una carta de la cara repetida (a la mitad) y dos de cualquier otra (enteras).
            Assert.That(repeated, Is.EqualTo(HalfWeight));
            Assert.That(anotherFace, Is.EqualTo(CopiesPerFace * FairDiceDeck.WeightScale));
        }

        [Test]
        public void Draw_PileRunsOut_RefillsWithEveryFace()
        {
            // Arrange
            FairDiceDeck deck = Deck(new SequenceRandom(ScatteredPicks));

            // Act
            List<int> faces = DrawMany(deck, D6, 2 * FullD6Pile);

            // Assert: dos pasadas completas, cada una con cada cara dos veces.
            AssertEveryFaceComesUp(faces.Take(FullD6Pile), D6, CopiesPerFace);
            AssertEveryFaceComesUp(faces.Skip(FullD6Pile), D6, CopiesPerFace);
        }

        [Test]
        public void Draw_FaceThatClosedThePile_StillWeighsHalfAfterTheRefill()
        {
            // Arrange
            var random = new RecordingRandom();
            FairDiceDeck deck = Deck(random);

            // Act: una pasada entera y la primera carta de la siguiente.
            DrawMany(deck, D6, FullD6Pile + 1);

            // Assert: el montón recién rellenado tiene dos cartas de la última cara, las dos a la mitad.
            int expected = (FullD6Pile - CopiesPerFace) * FairDiceDeck.WeightScale + CopiesPerFace * HalfWeight;
            Assert.That(random.Maximums[FullD6Pile], Is.EqualTo(expected));
        }

        [Test]
        public void Draw_OnlyTheFaceJustDrawnLeftAtZeroWeight_StillDrawsIt()
        {
            // Arrange: repetir no pesa nada. Estas peticiones sacan 1, 2, 3, 1, 2, 3, 4, 5, 4, 5, 6 y dejan solo el otro 6.
            var random = new RecordingRandom(1, 1, FairDiceDeck.WeightScale + 1);
            FairDiceDeck deck = Deck(random, repeatWeight: 0f);

            // Act
            List<int> faces = DrawMany(deck, D6, FullD6Pile);

            // Assert
            Assert.That(faces[FullD6Pile - 1], Is.EqualTo(faces[FullD6Pile - 2]), "La última carta repite cara: no quedaba otra.");
            Assert.That(random.Maximums[FullD6Pile - 1], Is.EqualTo(FairDiceDeck.WeightScale), "Sin otra carta, la repetida pesa como una normal.");
            AssertEveryFaceComesUp(faces, D6, CopiesPerFace);
        }

        [Test]
        public void Draw_AnotherDieType_UsesItsOwnPile()
        {
            // Arrange
            var random = new RecordingRandom();
            FairDiceDeck deck = Deck(random);

            // Act
            deck.Draw(D6);
            deck.Draw(D8);
            deck.Draw(D6);

            // Assert: el d8 abre su montón entero y sin cara anterior; el d6 sigue donde estaba.
            Assert.That(random.Maximums, Is.EqualTo(new[]
            {
                FullD6Pile * FairDiceDeck.WeightScale, D8 * CopiesPerFace * FairDiceDeck.WeightScale, SecondDrawTotal
            }));
        }

        [Test]
        public void Draw_Spec_GivesOneFacePerDieWithinTheDie()
        {
            // Arrange
            var spec = new DiceSpec(10, 10);
            FairDiceDeck deck = Deck(new SequenceRandom(ScatteredPicks));

            // Act
            int[] faces = deck.Draw(spec);

            // Assert
            Assert.That(faces.Length, Is.EqualTo(spec.Count));
            Assert.That(faces, Is.All.InRange(1, spec.Sides));
        }

        [Test]
        public void FairDiceRoller_Roll_TakesTheFacesFromTheDeck()
        {
            // Arrange: dos mazos gemelos con el mismo azar; uno hace de testigo.
            var spec = new DiceSpec(3, D6);
            var roller = new FairDiceRoller(Deck(new SequenceRandom(ScatteredPicks)));
            FairDiceDeck witness = Deck(new SequenceRandom(ScatteredPicks));

            // Act
            DiceRoll roll = roller.Roll(spec);

            // Assert
            Assert.That(roll.IsResolved, Is.True);
            Assert.That(roll.Faces, Is.EqualTo(witness.Draw(spec)));
        }

        [Test]
        public void FairDiceRoller_Reroll_DrawsNewFacesAndKeepsTheModifiers()
        {
            // Arrange
            var spec = new DiceSpec(3, D6);
            var roller = new FairDiceRoller(Deck(new SequenceRandom(ScatteredPicks)));
            FairDiceDeck witness = Deck(new SequenceRandom(ScatteredPicks));
            witness.Draw(spec);
            DiceRoll roll = roller.Roll(spec);
            roll.AddModifier("Prueba", ModifierValue);
            int revision = roll.Revision;

            // Act
            roller.Reroll(roll);

            // Assert
            Assert.That(roll.IsResolved, Is.True);
            Assert.That(roll.Revision, Is.GreaterThan(revision));
            Assert.That(roll.Faces, Is.EqualTo(witness.Draw(spec)));
            Assert.That(roll.ModifierTotal, Is.EqualTo(ModifierValue));
        }

        [TestCase(6, 24)]
        [TestCase(8, 24)]
        [TestCase(10, 10)]
        public void Symmetries_OfEachDie_AreAllItsRotations(int sides, int expected)
        {
            // Arrange / Act
            DiceGeometry geometry = DiceGeometry.Create(sides);

            // Assert
            Assert.That(geometry.Symmetries.Count, Is.EqualTo(expected));
        }

        [TestCase(6)]
        [TestCase(8)]
        [TestCase(10)]
        public void SymmetryMapping_EveryPairOfFaces_ShowsTheWantedNumberOnTheLandedFace(int sides)
        {
            // Arrange
            DiceGeometry geometry = DiceGeometry.Create(sides);

            for (int wanted = 1; wanted <= sides; wanted++)
            {
                for (int landed = 1; landed <= sides; landed++)
                {
                    // Act
                    Quaternion symmetry = geometry.SymmetryMapping(wanted, landed);

                    // Assert
                    Assert.That(geometry.LabelOn(landed, symmetry), Is.EqualTo(wanted), $"d{sides}: el {wanted} sobre la cara {landed}");
                }
            }
        }

        [TestCase(6)]
        [TestCase(8)]
        [TestCase(10)]
        public void Symmetries_TurnedLabels_KeepOppositeFacesAddingSidesPlusOne(int sides)
        {
            // Arrange
            DiceGeometry geometry = DiceGeometry.Create(sides);

            foreach (Quaternion symmetry in geometry.Symmetries)
            {
                // Act
                var labels = new HashSet<int>();
                for (int face = 1; face <= sides; face++) labels.Add(geometry.LabelOn(face, symmetry));

                // Assert: siguen siendo los números del dado, y cada cara con su opuesta suma lados + 1.
                Assert.That(labels.Count, Is.EqualTo(sides), "Las etiquetas giradas repiten o pierden un número.");
                for (int face = 1; face <= sides; face++)
                    Assert.That(geometry.LabelOn(face, symmetry) + geometry.LabelOn(sides + 1 - face, symmetry), Is.EqualTo(sides + 1));
            }
        }
    }
}
