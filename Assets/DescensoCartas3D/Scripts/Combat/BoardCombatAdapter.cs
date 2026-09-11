using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    public sealed class BoardCombatAdapter : ICombatSpatialService
    {
        private readonly BoardManager3D _board;
        private readonly Dictionary<HeroCombatantState, Card3D> _cardsByHero
            = new Dictionary<HeroCombatantState, Card3D>();
        private readonly Dictionary<Card3D, HeroCombatantState> _heroesByCard
            = new Dictionary<Card3D, HeroCombatantState>();
        private readonly List<BoardSlot> _neighborSlots = new List<BoardSlot>(4);
        private readonly List<BoardSlot> _availableSlots = new List<BoardSlot>();
        private readonly List<BoardSlot> _fallbackSlots = new List<BoardSlot>();
        private readonly List<SlotEffectDefinition> _availableEffects = new List<SlotEffectDefinition>();
        private readonly Dictionary<BoardSlot, SlotEffectDefinition> _activeEffects
            = new Dictionary<BoardSlot, SlotEffectDefinition>();
        private readonly Dictionary<BoardSection, List<BoardSlot>> _slotsByGrid
            = new Dictionary<BoardSection, List<BoardSlot>>();
        private readonly List<BoardSlot> _unsectionedSlots = new List<BoardSlot>();
        private readonly List<SlotEffectDefinition> _gridEffects = new List<SlotEffectDefinition>();
        private readonly List<SlotEffectSpawn> _roundSpawns = new List<SlotEffectSpawn>();

        private const int EffectsPerGrid = 2;

        public BoardCombatAdapter(BoardManager3D board)
        {
            _board = board != null ? board : throw new ArgumentNullException(nameof(board));
        }

        public void Register(HeroCombatantState hero, Card3D card)
        {
            if (hero == null) throw new ArgumentNullException(nameof(hero));
            if (card == null) throw new ArgumentNullException(nameof(card));

            if (_cardsByHero.TryGetValue(hero, out Card3D previousCard))
                _heroesByCard.Remove(previousCard);
            if (_heroesByCard.TryGetValue(card, out HeroCombatantState previousHero))
                _cardsByHero.Remove(previousHero);

            _cardsByHero[hero] = card;
            _heroesByCard[card] = hero;
        }

        /// <summary>Raised right when a slot is assigned a special effect (initial spawn or a later
        /// phase-change regeneration), with the actual <see cref="BoardSlot"/> so presentation code
        /// can play a birth VFX anchored to its world position.</summary>
        public event Action<BoardSlot, SlotEffectDefinition> SlotEffectSpawned;

        public Card3D GetCard(HeroCombatantState hero)
            => hero != null && _cardsByHero.TryGetValue(hero, out Card3D card) ? card : null;

        public HeroCombatantState GetHero(Card3D card)
            => card != null && _heroesByCard.TryGetValue(card, out HeroCombatantState hero) ? hero : null;

        public bool HasActiveSlotEffect => _activeEffects.Count > 0;

        public bool TryGetSlotEffect(BoardSlot slot, out SlotEffectDefinition effect)
        {
            effect = null;
            return slot != null && _activeEffects.TryGetValue(slot, out effect) && effect != null;
        }

        public void FillAdjacentAllies(HeroCombatantState hero, ICollection<HeroCombatantState> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));
            results.Clear();
            BoardSlot origin = GetSlot(hero);
            if (origin == null) return;

            _board.FillOrthogonalNeighbors(origin, _neighborSlots);
            for (int i = 0; i < _neighborSlots.Count; i++)
            {
                Card3D occupant = _neighborSlots[i].Occupant;
                HeroCombatantState adjacent = GetHero(occupant);
                if (adjacent != null && adjacent.IsAlive && adjacent != hero)
                    results.Add(adjacent);
            }
        }

        public HeroCombatantState GetBehind(HeroCombatantState hero)
        {
            BoardSlot origin = GetSlot(hero);
            BoardSlot behind = origin != null ? _board.GetBehind(origin) : null;
            HeroCombatantState target = behind != null ? GetHero(behind.Occupant) : null;
            return target != null && target.IsAlive ? target : null;
        }

        public IReadOnlyList<SlotEffectSpawn> SpawnRoundEffects(
            IReadOnlyList<SlotEffectDefinition> effects,
            IRandomSource random)
        {
            ClearEffects();
            return DistributeEffects(effects, random);
        }

        /// <summary>
        /// Tops up special slots after a boss phase change: grids that still have an unconsumed
        /// effect are left untouched, and only their empty slots (up to <see cref="EffectsPerGrid"/>)
        /// receive a new one. Never clears effects that are already active.
        /// </summary>
        public IReadOnlyList<SlotEffectSpawn> RegenerateSlotEffects(
            IReadOnlyList<SlotEffectDefinition> effects,
            IRandomSource random)
        {
            return DistributeEffects(effects, random);
        }

        private IReadOnlyList<SlotEffectSpawn> DistributeEffects(
            IReadOnlyList<SlotEffectDefinition> effects,
            IRandomSource random)
        {
            _roundSpawns.Clear();
            if (effects == null || effects.Count == 0 || random == null)
                return Array.Empty<SlotEffectSpawn>();

            _availableEffects.Clear();
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] != null) _availableEffects.Add(effects[i]);
            }

            if (_availableEffects.Count == 0)
                return Array.Empty<SlotEffectSpawn>();

            _slotsByGrid.Clear();
            _unsectionedSlots.Clear();
            IReadOnlyList<BoardSlot> slots = _board.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                BoardSlot slot = slots[i];
                if (slot == null || !slot.isActiveAndEnabled) continue;
                if (slot.Section == null)
                {
                    _unsectionedSlots.Add(slot);
                    continue;
                }

                if (!_slotsByGrid.TryGetValue(slot.Section, out List<BoardSlot> gridSlots))
                {
                    gridSlots = new List<BoardSlot>();
                    _slotsByGrid.Add(slot.Section, gridSlots);
                }

                gridSlots.Add(slot);
            }

            foreach (List<BoardSlot> gridSlots in _slotsByGrid.Values)
                FillGridEffects(gridSlots, random);
            FillGridEffects(_unsectionedSlots, random);
            return _roundSpawns.ToArray();
        }

        public SlotEffectDefinition ConsumeEffect(HeroCombatantState hero)
        {
            BoardSlot slot = GetSlot(hero);
            if (slot == null || !_activeEffects.TryGetValue(slot, out SlotEffectDefinition consumed)) return null;

            _activeEffects.Remove(slot);
            slot.ClearSpecialEffect();
            return consumed;
        }

        public string GetLocation(HeroCombatantState hero)
            => Describe(GetSlot(hero));

        public void ClearEffects()
        {
            foreach (KeyValuePair<BoardSlot, SlotEffectDefinition> entry in _activeEffects)
            {
                if (entry.Key != null) entry.Key.ClearSpecialEffect();
            }

            _activeEffects.Clear();
        }

        private void FillGridEffects(List<BoardSlot> gridSlots, IRandomSource random)
        {
            if (gridSlots == null || gridSlots.Count == 0) return;

            int activeInGrid = 0;
            for (int i = 0; i < gridSlots.Count; i++)
            {
                if (_activeEffects.ContainsKey(gridSlots[i])) activeInGrid++;
            }

            int needed = Math.Min(EffectsPerGrid, gridSlots.Count) - activeInGrid;
            if (needed <= 0) return;

            // A special slot never lands under a character unless every free slot in this
            // grid is already taken - only then may it fall back to an occupied one.
            _availableSlots.Clear();
            _fallbackSlots.Clear();
            for (int i = 0; i < gridSlots.Count; i++)
            {
                BoardSlot slot = gridSlots[i];
                if (slot == null || _activeEffects.ContainsKey(slot)) continue;
                if (slot.IsOccupied) _fallbackSlots.Add(slot);
                else _availableSlots.Add(slot);
            }

            _gridEffects.Clear();
            _gridEffects.AddRange(_availableEffects);
            int count = Math.Min(needed, _availableSlots.Count + _fallbackSlots.Count);
            for (int i = 0; i < count; i++)
            {
                List<BoardSlot> pool = _availableSlots.Count > 0 ? _availableSlots : _fallbackSlots;
                BoardSlot slot = TakeRandom(pool, random);
                SlotEffectDefinition effect = TakeRandom(_gridEffects, random);
                if (slot == null || effect == null) continue;

                _activeEffects.Add(slot, effect);
                // The tile stays visually grey until the presentation layer flips it in step with
                // the birth VFX (see CombatFeedbackVfx.PresentSlotSpawn) - never before it.
                _roundSpawns.Add(new SlotEffectSpawn(effect, Describe(slot)));
                SlotEffectSpawned?.Invoke(slot, effect);
                if (_gridEffects.Count == 0) _gridEffects.AddRange(_availableEffects);
            }
        }

        private static T TakeRandom<T>(List<T> values, IRandomSource random)
        {
            int index = random.NextInclusive(0, values.Count - 1);
            int lastIndex = values.Count - 1;
            T result = values[index];
            values[index] = values[lastIndex];
            values.RemoveAt(lastIndex);
            return result;
        }

        private BoardSlot GetSlot(HeroCombatantState hero)
        {
            Card3D card = GetCard(hero);
            if (card == null || card.Slot == null || card.Slot.Occupant != card) return null;
            return card.Slot;
        }

        private static string Describe(BoardSlot slot)
        {
            if (slot == null) return "sin casilla";
            string section = slot.Section != null ? slot.Section.name : "tablero";
            return slot.HasGridPosition
                ? $"{section} ({slot.GridPosition.x}, {slot.GridPosition.y})"
                : section;
        }
    }
}
