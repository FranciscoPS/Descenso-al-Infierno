using System;
using System.Collections.Generic;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Pure rule of the Judge's gavels (DAI-28): which slots they break until the end of the combat. Only empty slots break,
    /// never one with a card, living or fallen. The special ones go first: a section that has one free loses it. (The rules
    /// still call it "burn": the first version of the event was a fire.)
    /// </summary>
    public static class BossBurnRule
    {
        /// <summary>
        /// Picks up to <paramref name="perSection"/> random empty slots of every section. Always
        /// <paramref name="specialsPerSection"/> of them have an effect, never more, and fewer only when the section has fewer
        /// free; the rest are normal. A section with fewer candidates loses what it has. At least <paramref name="keepFree"/>
        /// empty slots are left on the whole board: random picks are dropped until that holds, the normal ones first.
        /// Fills <paramref name="result"/> with the <see cref="QuakeSlot.Id"/> of each slot; false when nothing breaks.
        /// </summary>
        public static bool TryPlan(
            IReadOnlyList<QuakeSlot> slots,
            int perSection,
            int specialsPerSection,
            int keepFree,
            IRandomSource random,
            List<int> result)
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (result == null) throw new ArgumentNullException(nameof(result));
            result.Clear();
            if (perSection <= 0) return false;

            // Sections in the order the board lists them, so the same random sequence always breaks the same slots.
            var sections = new List<int>();
            int free = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                if (!IsFree(slots[i])) continue;
                free++;
                if (!sections.Contains(slots[i].Section)) sections.Add(slots[i].Section);
            }

            var specials = new List<int>();
            var normals = new List<int>();
            for (int s = 0; s < sections.Count; s++)
            {
                int special = Pick(slots, sections[s], true, Math.Min(specialsPerSection, perSection), random, specials);
                Pick(slots, sections[s], false, perSection - special, random, normals);
            }

            int allowed = Math.Max(0, free - Math.Max(0, keepFree));
            while (specials.Count + normals.Count > allowed)
            {
                List<int> dropped = normals.Count > 0 ? normals : specials;
                dropped.RemoveAt(random.NextInclusive(0, dropped.Count - 1));
            }
            result.AddRange(specials);
            result.AddRange(normals);
            return result.Count > 0;
        }

        private static bool IsFree(QuakeSlot slot) => !slot.IsBlocked && slot.Occupant == null;

        /// <summary>Adds up to <paramref name="count"/> random free slots of a section, all with an effect or all without, and returns how many.</summary>
        private static int Pick(IReadOnlyList<QuakeSlot> slots, int section, bool withEffect, int count, IRandomSource random, List<int> picked)
        {
            var pool = new List<int>();
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].Section == section && slots[i].HasEffect == withEffect && IsFree(slots[i])) pool.Add(slots[i].Id);

            int added = 0;
            for (; added < count && pool.Count > 0; added++)
            {
                int pick = random.NextInclusive(0, pool.Count - 1);
                picked.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            return added;
        }
    }
}
