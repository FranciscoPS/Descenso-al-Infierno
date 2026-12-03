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
        private readonly List<BoardSlot> _brokenSlots = new List<BoardSlot>();
        private readonly List<BoardSection> _quakeSections = new List<BoardSection>();

        private const int EffectsPerGrid = 2;
        private BoardSlot[] _quakeSnapshot;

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

        /// <summary>The slots the Judge's gavels have broken in this combat (DAI-28).</summary>
        public IReadOnlyList<BoardSlot> BrokenSlots => _brokenSlots;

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
                if (slot == null || !slot.isActiveAndEnabled || slot.IsBroken) continue;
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

        /// <summary>Every active slot, with who stands on it and whether it still holds an effect. The id is the index in the board's slot list.</summary>
        public void FillQuakeSlots(List<QuakeSlot> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));
            results.Clear();
            // The board's list is alive and compacts when slots come and go; the ids are positions in this snapshot,
            // which Relocate resolves against even if the strike is resolved seconds later.
            IReadOnlyList<BoardSlot> slots = _board.Slots;
            _quakeSnapshot = new BoardSlot[slots.Count];
            _quakeSections.Clear();
            for (int i = 0; i < slots.Count; i++)
            {
                BoardSlot slot = slots[i];
                _quakeSnapshot[i] = slot;
                if (slot == null || !slot.isActiveAndEnabled) continue;
                HeroCombatantState occupant = GetHero(slot.Occupant);
                bool blocked = slot.IsBroken || (slot.IsOccupied && occupant == null);
                int section = _quakeSections.IndexOf(slot.Section);
                if (section < 0)
                {
                    section = _quakeSections.Count;
                    _quakeSections.Add(slot.Section);
                }
                results.Add(new QuakeSlot(i, occupant, blocked, _activeEffects.ContainsKey(slot), section));
            }
        }

        /// <summary>
        /// Breaks these slots of the last snapshot (DAI-28). One that is gone, already broken or taken by a card meanwhile is
        /// skipped. The effect of a special one is dropped without being consumed. The tiles change look later, when the gavel lands.
        /// </summary>
        public int BreakSlots(IReadOnlyList<int> slotIds)
        {
            if (slotIds == null) throw new ArgumentNullException(nameof(slotIds));
            int broken = 0;
            for (int i = 0; _quakeSnapshot != null && i < slotIds.Count; i++)
            {
                int id = slotIds[i];
                BoardSlot slot = id >= 0 && id < _quakeSnapshot.Length ? _quakeSnapshot[id] : null;
                if (slot == null || slot.IsBroken || slot.IsOccupied) continue;
                _activeEffects.Remove(slot);
                slot.Break();
                _brokenSlots.Add(slot);
                broken++;
            }
            return broken;
        }

        /// <summary>Every broken slot looks broken from here on, whether or not its gavel was shown.</summary>
        public void ShowBrokenSlots()
        {
            for (int i = 0; i < _brokenSlots.Count; i++)
                if (_brokenSlots[i] != null) _brokenSlots[i].ShowBroken();
        }

        /// <summary>
        /// Lifts every moving card off the board first and places them afterwards, so a card can land where
        /// another stood. The cards' transforms are untouched: the flight is the presentation's. If a
        /// placement fails, every card goes back to where it was.
        /// </summary>
        public bool Relocate(IReadOnlyList<HeroRelocation> moves)
        {
            if (moves == null) throw new ArgumentNullException(nameof(moves));
            BoardSlot[] slots = _quakeSnapshot;
            if (slots == null) return false;
            var cards = new Card3D[moves.Count];
            var origins = new BoardSlot[moves.Count];
            var targets = new BoardSlot[moves.Count];
            for (int i = 0; i < moves.Count; i++)
            {
                cards[i] = GetCard(moves[i].Hero);
                int id = moves[i].SlotId;
                if (cards[i] == null || cards[i].Slot == null || id < 0 || id >= slots.Length || slots[id] == null) return false;
                origins[i] = cards[i].Slot;
                targets[i] = slots[id];
            }

            // Revalidate every destination before lifting anything: it must still be active and free
            // (or held by one of the cards that fly, which leave first).
            var landing = new HashSet<BoardSlot>();
            for (int i = 0; i < targets.Length; i++)
            {
                bool free = !targets[i].IsOccupied || Array.IndexOf(cards, targets[i].Occupant) >= 0;
                if (!targets[i].isActiveAndEnabled || targets[i].IsBroken || !free || !landing.Add(targets[i])) return false;
            }

            for (int i = 0; i < cards.Length; i++) _board.Remove(cards[i]);
            bool placed = true;
            for (int i = 0; i < cards.Length && placed; i++) placed = _board.TryPlace(cards[i], targets[i]);
            if (placed) return true;

            for (int i = 0; i < cards.Length; i++) _board.Remove(cards[i]);
            for (int i = 0; i < cards.Length; i++) _board.TryPlace(cards[i], origins[i]);
            return false;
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
