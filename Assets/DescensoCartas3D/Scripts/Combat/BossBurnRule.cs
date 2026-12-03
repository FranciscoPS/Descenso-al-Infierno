using System;
using System.Collections.Generic;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Pure rule of the Judge's fire (DAI-28): which slots burn, and so stay broken until the end of the combat. Only empty
    /// slots burn (never one with a card, living or fallen) and the special ones are capped per section.
    /// </summary>
    public static class BossBurnRule
    {
        /// <summary>
        /// Picks up to <paramref name="perSection"/> random empty slots of every section, at most
        /// <paramref name="specialsPerSection"/> of them with an effect. A section with fewer candidates burns what it has.
        /// At least <paramref name="keepFree"/> empty slots are left on the whole board: random picks are dropped until that holds.
        /// Fills <paramref name="result"/> with the <see cref="QuakeSlot.Id"/> of each slot; false when nothing burns.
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

            // Sections in the order the board lists them, so the same random sequence always burns the same slots.
            var sections = new List<int>();
            var candidates = new List<List<QuakeSlot>>();
            int free = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                QuakeSlot slot = slots[i];
                if (slot.IsBlocked || slot.Occupant != null) continue;
                free++;
                int index = sections.IndexOf(slot.Section);
                if (index < 0)
                {
                    index = sections.Count;
                    sections.Add(slot.Section);
                    candidates.Add(new List<QuakeSlot>());
                }
                candidates[index].Add(slot);
            }

            for (int s = 0; s < candidates.Count; s++)
            {
                List<QuakeSlot> pool = candidates[s];
                int burned = 0;
                int specials = 0;
                while (burned < perSection && pool.Count > 0)
                {
                    int pick = random.NextInclusive(0, pool.Count - 1);
                    QuakeSlot slot = pool[pick];
                    pool.RemoveAt(pick);
                    if (slot.HasEffect)
                    {
                        if (specials >= specialsPerSection) continue;
                        specials++;
                    }
                    result.Add(slot.Id);
                    burned++;
                }
            }

            int allowed = Math.Max(0, free - Math.Max(0, keepFree));
            while (result.Count > allowed) result.RemoveAt(random.NextInclusive(0, result.Count - 1));
            return result.Count > 0;
        }
    }
}
