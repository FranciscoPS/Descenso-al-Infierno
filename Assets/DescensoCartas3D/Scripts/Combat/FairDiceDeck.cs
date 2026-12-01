using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>Tuning of the fair dice (DAI-39). The combat reads it once, when it creates its random streams.</summary>
    [Serializable]
    public sealed class FairDiceSettings
    {
        /// <summary>On: the faces come from a deck per die type. Off: free physics and free random, as before.</summary>
        [Tooltip("Dados justos: las caras salen de un mazo por tipo de dado, así ninguna cara se queda atrás ni se repite de más. "
            + "Apagado, decide la física como antes. Se lee al empezar el combate.")]
        public bool enabled = true;

        /// <summary>How many cards of each face a full pile holds.</summary>
        [Tooltip("Veces que cada cara está en el mazo antes de rellenarlo. Con 2, en 12 tiradas de d6 cada cara sale exactamente dos veces.")]
        [Min(1)] public int copiesPerFace = 2;

        /// <summary>Weight of the face drawn last, relative to any other card (1 = the same, 0 = never while another is left).</summary>
        [Tooltip("Peso de volver a sacar la misma cara que la última: 1 = como cualquier otra, 0,5 = la mitad de probable, "
            + "0 = nunca mientras quede otra cara en el mazo.")]
        [Range(0f, 1f)] public float repeatWeight = 0.5f;
    }

    /// <summary>
    /// A deck of die faces (DAI-39, AC-4), one pile per die type. A full pile holds every face the same number of times,
    /// a drawn card leaves the pile and an empty pile is refilled. Every face therefore comes up exactly that many times
    /// per pass, and the face drawn last is less likely to come straight back.
    /// </summary>
    public sealed class FairDiceDeck
    {
        /// <summary>Weight of a card whose face differs from the last one drawn from its pile.</summary>
        public const int WeightScale = 100;

        private sealed class Pile
        {
            public readonly List<int> Cards = new List<int>();
            // Survives the refill, so a pass cannot open with the face that closed the one before at full weight.
            public int LastFace;
        }

        private readonly IRandomSource _random;
        private readonly int _copiesPerFace;
        private readonly int _repeatWeight;
        private readonly Dictionary<int, Pile> _piles = new Dictionary<int, Pile>();

        /// <summary>Creates an empty deck; each pile is filled the first time its die type is drawn.</summary>
        public FairDiceDeck(IRandomSource random, int copiesPerFace, float repeatWeight)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _copiesPerFace = Mathf.Max(1, copiesPerFace);
            _repeatWeight = Mathf.RoundToInt(WeightScale * Mathf.Clamp01(repeatWeight));
        }

        /// <summary>Draws one card from the pile of that die type and returns its face.</summary>
        public int Draw(int sides)
        {
            if (!_piles.TryGetValue(sides, out Pile pile)) _piles[sides] = pile = new Pile();
            if (pile.Cards.Count == 0)
                for (int face = 1; face <= sides; face++)
                    for (int copy = 0; copy < _copiesPerFace; copy++) pile.Cards.Add(face);

            int repeats = 0;
            for (int i = 0; i < pile.Cards.Count; i++)
                if (pile.Cards[i] == pile.LastFace) repeats++;
            int repeatWeight = _repeatWeight;
            int total = repeats * repeatWeight + (pile.Cards.Count - repeats) * WeightScale;
            if (total == 0)
            {
                // Only the face drawn last is left and it weighs nothing: it has to come out anyway.
                repeatWeight = WeightScale;
                total = repeats * WeightScale;
            }

            // Walk the cards in pile order until the pick is used up; a weightless card is never chosen.
            int pick = _random.NextInclusive(1, total);
            int index = -1;
            while (pick > 0)
            {
                index++;
                pick -= pile.Cards[index] == pile.LastFace ? repeatWeight : WeightScale;
            }
            int drawn = pile.Cards[index];
            pile.Cards.RemoveAt(index);
            pile.LastFace = drawn;
            return drawn;
        }

        /// <summary>Draws one card per die of the throw, all from the pile of its die type.</summary>
        public int[] Draw(DiceSpec spec)
        {
            var faces = new int[spec.Count];
            for (int i = 0; i < faces.Length; i++) faces[i] = Draw(spec.Sides);
            return faces;
        }
    }

    /// <summary>Rolls without physics whose faces come from a <see cref="FairDiceDeck"/> instead of a free random source.</summary>
    public sealed class FairDiceRoller : IDiceRoller
    {
        private readonly FairDiceDeck _deck;

        /// <summary>Creates a roller that draws every face from <paramref name="deck"/>.</summary>
        public FairDiceRoller(FairDiceDeck deck)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
        }

        /// <summary>Creates a resolved roll with one card per die.</summary>
        public DiceRoll Roll(DiceSpec dice)
        {
            var roll = new DiceRoll(dice);
            Reroll(roll);
            return roll;
        }

        /// <summary>Draws new faces for the roll; its modifiers stay.</summary>
        public void Reroll(DiceRoll roll)
        {
            if (roll == null) throw new ArgumentNullException(nameof(roll));
            roll.BeginPhysicalRoll();
            roll.TrySetPhysicalFaces(roll.Revision, _deck.Draw(roll.Spec));
        }
    }

    /// <summary>What a physical throw starts from: the seed of its launch and, with fair dice on, the faces the deck dealt.</summary>
    public readonly struct DiceThrowPlan
    {
        /// <summary>Seed of the launch: where each die starts, how it spins and how fast.</summary>
        public int Seed { get; }

        /// <summary>The face each die has to show at rest, or null for free physics.</summary>
        public IReadOnlyList<int> TargetFaces { get; }

        /// <summary>A throw with that launch seed; without <paramref name="targetFaces"/> the physics decides.</summary>
        public DiceThrowPlan(int seed, IReadOnlyList<int> targetFaces = null)
        {
            Seed = seed;
            TargetFaces = targetFaces;
        }

        /// <summary>Free physics with a launch seed from the system's entropy.</summary>
        public static DiceThrowPlan Free() => new DiceThrowPlan(CombatRandomSeed.FromSystemEntropy());
    }
}
