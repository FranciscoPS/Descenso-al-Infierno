using System;
using System.Collections.Generic;

namespace DescensoCartas3D.Combat
{
    /// <summary>One slot of the board as the quake (DAI-27) and slot-breaking (DAI-28) rules see it. <see cref="Id"/> is opaque: only the spatial service reads it.</summary>
    public readonly struct QuakeSlot
    {
        /// <summary>Opaque identifier given by the spatial service.</summary>
        public int Id { get; }
        /// <summary>The hero whose card stands here, or null.</summary>
        public HeroCombatantState Occupant { get; }
        /// <summary>The slot is broken (DAI-28) or something that is not a hero card stands here: nobody can land on it.</summary>
        public bool IsBlocked { get; }
        /// <summary>The slot still holds an unconsumed special effect.</summary>
        public bool HasEffect { get; }
        /// <summary>Which section of the board the slot belongs to; the number only tells sections apart.</summary>
        public int Section { get; }

        public QuakeSlot(int id, HeroCombatantState occupant, bool isBlocked, bool hasEffect, int section = 0)
        {
            Section = section;
            Id = id;
            Occupant = occupant;
            IsBlocked = isBlocked;
            HasEffect = hasEffect;
        }
    }

    /// <summary>One card flying to another slot.</summary>
    public readonly struct HeroRelocation
    {
        public HeroCombatantState Hero { get; }
        /// <summary>The <see cref="QuakeSlot.Id"/> the hero lands on.</summary>
        public int SlotId { get; }

        public HeroRelocation(HeroCombatantState hero, int slotId)
        {
            Hero = hero;
            SlotId = slotId;
        }
    }

    /// <summary>
    /// Pure rule of the Judge's ground strike (DAI-27): where every flying card lands. Each flyer gets a
    /// distinct free slot other than its own; up to <c>cardsOnSpecial</c> of them land on slots that still
    /// hold an effect and the rest on slots without one. No card ever lands on a special slot beyond that
    /// count (DAI-43: the Judge's phases use 0, so every card lands on a plain slot). Slots held by fallen
    /// heroes (or anything else) are never free; the slots the flyers leave are. The effect is not consumed here.
    /// </summary>
    public static class BossQuakeRule
    {
        /// <summary>
        /// Plans the landings. False (and an empty result) when there is no way to give every flyer a
        /// different slot. If the requested split is impossible it is lowered one card at a time, down to
        /// no special slot at all; if even that fails there is no plan (the strike is dropped).
        /// </summary>
        public static bool TryPlan(
            IReadOnlyList<QuakeSlot> slots,
            IReadOnlyList<HeroCombatantState> flyers,
            int cardsOnSpecial,
            IRandomSource random,
            List<HeroRelocation> result)
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            if (flyers == null) throw new ArgumentNullException(nameof(flyers));
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (result == null) throw new ArgumentNullException(nameof(result));
            result.Clear();
            int count = flyers.Count;
            if (count == 0 || count > 20) return false;

            var order = new HeroCombatantState[count];
            for (int i = 0; i < count; i++) order[i] = flyers[i];
            Shuffle(order, random);

            var free = new List<QuakeSlot>();
            var origins = new int[count];
            for (int i = 0; i < count; i++) origins[i] = -1;
            for (int s = 0; s < slots.Count; s++)
            {
                QuakeSlot slot = slots[s];
                if (slot.IsBlocked) continue;
                int flyerIndex = slot.Occupant == null ? -1 : Array.IndexOf(order, slot.Occupant);
                if (slot.Occupant != null && flyerIndex < 0) continue; // a fallen hero's card keeps its slot
                if (flyerIndex >= 0) origins[flyerIndex] = slot.Id;
                free.Add(slot);
            }

            int specialFree = 0;
            for (int i = 0; i < free.Count; i++) if (free[i].HasEffect) specialFree++;
            int special = Math.Max(0, Math.Min(cardsOnSpecial, Math.Min(count, specialFree)));

            for (; special >= 0; special--)
            {
                for (int mask = 0; mask < 1 << count; mask++)
                {
                    if (PopCount(mask) != special) continue;
                    if (TryMatch(order, origins, free, mask, random, result)) return true;
                }
            }

            // No split works. Landing on more special slots than allowed is never an option (DAI-43).
            result.Clear();
            return false;
        }

        // mask: bit i set = flyer i must land on a special slot; clear = on a plain one.
        private static bool TryMatch(HeroCombatantState[] order, int[] origins, List<QuakeSlot> free, int mask,
            IRandomSource random, List<HeroRelocation> result)
        {
            int count = order.Length;
            var candidates = new List<int>[count];
            for (int i = 0; i < count; i++)
            {
                candidates[i] = new List<int>();
                for (int s = 0; s < free.Count; s++)
                {
                    if (free[s].Id == origins[i]) continue;
                    if (free[s].HasEffect != ((mask >> i & 1) == 1)) continue;
                    candidates[i].Add(s);
                }
                Shuffle(candidates[i], random);
            }

            var owner = new int[free.Count];
            for (int s = 0; s < owner.Length; s++) owner[s] = -1;
            for (int i = 0; i < count; i++)
                if (!Augment(i, candidates, owner, new bool[free.Count])) return false;

            result.Clear();
            var landing = new int[count];
            for (int s = 0; s < owner.Length; s++) if (owner[s] >= 0) landing[owner[s]] = free[s].Id;
            for (int i = 0; i < count; i++) result.Add(new HeroRelocation(order[i], landing[i]));
            return true;
        }

        private static bool Augment(int flyer, List<int>[] candidates, int[] owner, bool[] visited)
        {
            List<int> options = candidates[flyer];
            for (int k = 0; k < options.Count; k++)
            {
                int s = options[k];
                if (visited[s]) continue;
                visited[s] = true;
                if (owner[s] < 0 || Augment(owner[s], candidates, owner, visited))
                {
                    owner[s] = flyer;
                    return true;
                }
            }
            return false;
        }

        private static void Shuffle<T>(IList<T> values, IRandomSource random)
        {
            for (int i = values.Count - 1; i > 0; i--)
            {
                int j = random.NextInclusive(0, i);
                T swap = values[i];
                values[i] = values[j];
                values[j] = swap;
            }
        }

        private static int PopCount(int value)
        {
            int n = 0;
            for (; value != 0; value &= value - 1) n++;
            return n;
        }
    }
}
