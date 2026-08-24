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

        private BoardSlot _effectSlot;
        private SlotEffectDefinition _activeEffect;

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

        public bool HasActiveSlotEffect => _effectSlot != null && _activeEffect != null;

        public bool HasLivingHeroOnActiveSlot
        {
            get
            {
                if (!HasActiveSlotEffect) return false;
                Card3D occupant = _effectSlot.Occupant;
                return occupant != null
                    && _heroesByCard.TryGetValue(occupant, out HeroCombatantState hero)
                    && hero.IsAlive;
            }
        }

        public bool TryGetSlotEffect(BoardSlot slot, out SlotEffectDefinition effect)
        {
            bool matches = slot != null && slot == _effectSlot && _activeEffect != null;
            effect = matches ? _activeEffect : null;
            return matches;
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

        public SlotEffectSpawn SpawnRoundEffect(IReadOnlyList<SlotEffectDefinition> effects, IRandomSource random)
        {
            ClearEffects();
            if (effects == null || effects.Count == 0 || random == null)
                return default;

            _availableEffects.Clear();
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] != null) _availableEffects.Add(effects[i]);
            }

            _availableSlots.Clear();
            IReadOnlyList<BoardSlot> slots = _board.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                BoardSlot slot = slots[i];
                if (slot != null && slot.isActiveAndEnabled) _availableSlots.Add(slot);
            }

            if (_availableEffects.Count == 0 || _availableSlots.Count == 0)
                return default;

            _activeEffect = _availableEffects[random.NextInclusive(0, _availableEffects.Count - 1)];
            _effectSlot = _availableSlots[random.NextInclusive(0, _availableSlots.Count - 1)];
            _effectSlot.SetSpecialEffect(_activeEffect.Color);
            return new SlotEffectSpawn(_activeEffect, Describe(_effectSlot));
        }

        public SlotEffectDefinition ConsumeEffect(HeroCombatantState hero)
        {
            if (_activeEffect == null || _effectSlot == null || GetSlot(hero) != _effectSlot)
                return null;

            SlotEffectDefinition consumed = _activeEffect;
            ClearEffects();
            return consumed;
        }

        public string GetLocation(HeroCombatantState hero)
            => Describe(GetSlot(hero));

        public void ClearEffects()
        {
            if (_effectSlot != null) _effectSlot.SetSpecialEffect(null);
            _effectSlot = null;
            _activeEffect = null;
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
