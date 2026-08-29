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
        private readonly List<HeroCombatantState> _adjacentHeroes = new List<HeroCombatantState>(4);
        private readonly List<BoardSlot> _availableSlots = new List<BoardSlot>();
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

        public IReadOnlyList<HeroCombatantState> GetAdjacentAllies(HeroCombatantState hero)
        {
            _adjacentHeroes.Clear();
            BoardSlot origin = GetSlot(hero);
            if (origin == null) return Array.Empty<HeroCombatantState>();

            IReadOnlyList<BoardSlot> neighbors = _board.GetOrthogonalNeighbors(origin);
            for (int i = 0; i < neighbors.Count; i++)
            {
                Card3D occupant = neighbors[i].Occupant;
                HeroCombatantState adjacent = GetHero(occupant);
                if (adjacent != null && adjacent.IsAlive && adjacent != hero)
                    _adjacentHeroes.Add(adjacent);
            }

            return _adjacentHeroes.ToArray();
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
            _roundSpawns.Clear();
            if (effects == null || effects.Count == 0 || random == null)
                return Array.Empty<SlotEffectSpawn>();

            _availableEffects.Clear();
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] != null) _availableEffects.Add(effects[i]);
            }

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

            if (_availableEffects.Count == 0)
                return Array.Empty<SlotEffectSpawn>();

            foreach (List<BoardSlot> gridSlots in _slotsByGrid.Values)
                SpawnGridEffects(gridSlots, random);
            SpawnGridEffects(_unsectionedSlots, random);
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

        private void SpawnGridEffects(List<BoardSlot> gridSlots, IRandomSource random)
        {
            if (gridSlots == null || gridSlots.Count == 0) return;
            _availableSlots.Clear();
            _availableSlots.AddRange(gridSlots);
            _gridEffects.Clear();
            _gridEffects.AddRange(_availableEffects);
            int count = Math.Min(EffectsPerGrid, _availableSlots.Count);
            for (int i = 0; i < count; i++)
            {
                BoardSlot slot = TakeRandom(_availableSlots, random);
                SlotEffectDefinition effect = TakeRandom(_gridEffects, random);
                if (slot == null || effect == null) continue;

                _activeEffects.Add(slot, effect);
                slot.SetSpecialEffectColor(effect.Color);
                _roundSpawns.Add(new SlotEffectSpawn(effect, Describe(slot)));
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
