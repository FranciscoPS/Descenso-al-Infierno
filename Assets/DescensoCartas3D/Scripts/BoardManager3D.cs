using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D
{
    public class BoardManager3D : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float pulseSpeed = 4f;
        [SerializeField, Min(1f)] private float pulseUpdatesPerSecond = 20f;

        private readonly List<BoardSlot> _slots = new List<BoardSlot>();
        private readonly HashSet<BoardSlot> _slotSet = new HashSet<BoardSlot>();
        private readonly List<BoardSlot> _validSlots = new List<BoardSlot>();
        private readonly HashSet<BoardSlot> _validSlotSet = new HashSet<BoardSlot>();
        private readonly Dictionary<BoardSection, Dictionary<Vector2Int, BoardSlot>> _slotsBySection
            = new Dictionary<BoardSection, Dictionary<Vector2Int, BoardSlot>>();

        public IReadOnlyList<BoardSlot> Slots => _slots;
        public int ValidDestinationCount => _validSlots.Count;
        public event Action OccupancyChanged;
        public event Action<CardPlacementChange> PlacementChanged;

        private Card3D _highlightCard;
        private BoardSlot _hoveredSlot;
        private Predicate<BoardSlot> _highlightFilter;
        private float _nextPulseUpdate;

        private void Start()
        {
            BoardSlot[] found = GetComponentsInChildren<BoardSlot>(true);
            for (int i = 0; i < found.Length; i++) Register(found[i]);
            if (_validSlots.Count == 0 && enabled) enabled = false;
        }

        private void Update()
        {
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.BoardPulse);
            if (_highlightCard == null)
            {
                ClearHighlights();
                return;
            }

            float now = Time.unscaledTime;
            if (now < _nextPulseUpdate) return;
            _nextPulseUpdate = now + 1f / pulseUpdatesPerSecond;
            float blend = (Mathf.Sin(now * pulseSpeed) + 1f) * 0.5f;
            for (int i = _validSlots.Count - 1; i >= 0; i--)
            {
                BoardSlot slot = _validSlots[i];
                if (slot == null)
                {
                    _validSlots.RemoveAt(i);
                    _validSlotSet.Remove(slot);
                    continue;
                }

                if (slot != _hoveredSlot) slot.UpdatePulse(blend);
            }

            if (_validSlots.Count == 0 && enabled) enabled = false;
        }

        private void OnValidate()
        {
            pulseSpeed = Mathf.Max(0f, pulseSpeed);
            pulseUpdatesPerSecond = Mathf.Max(1f, pulseUpdatesPerSecond);
        }

        public void Register(BoardSlot slot)
        {
            if (slot == null || !slot.Attach(this) || !_slotSet.Add(slot)) return;
            _slots.Add(slot);
            IndexSlot(slot);

            if (_highlightCard == null || !CanHighlight(slot)) return;
            AddValidSlot(slot);
            slot.SetHighlight(BoardSlot.Highlight.Valid);
            UpdatePulseState();
        }

        public void Unregister(BoardSlot slot)
        {
            if (ReferenceEquals(slot, null) || !_slotSet.Remove(slot)) return;

            _slots.Remove(slot);
            _validSlotSet.Remove(slot);
            _validSlots.Remove(slot);
            if (_hoveredSlot == slot) _hoveredSlot = null;

            Card3D occupant = slot.Occupant;
            if (occupant != null)
            {
                slot.SetOccupant(null);
                if (occupant.Slot == slot) occupant.Slot = null;
                PlacementChanged?.Invoke(new CardPlacementChange(occupant, slot, null));
                OccupancyChanged?.Invoke();
            }

            RemoveSlotIndex(slot, slot.Section, slot.GridPosition, slot.HasGridPosition);
            slot.Detach(this);
            UpdatePulseState();
        }

        internal void OnSlotCoordinatesChanged(
            BoardSlot slot,
            BoardSection previousSection,
            Vector2Int previousPosition,
            bool previouslyHadGridPosition)
        {
            if (slot == null || !_slotSet.Contains(slot)) return;
            RemoveSlotIndex(slot, previousSection, previousPosition, previouslyHadGridPosition);
            IndexSlot(slot);
        }

        internal void OnSlotAvailabilityChanged(BoardSlot slot)
        {
            if (_highlightCard == null || slot == null || !_slotSet.Contains(slot)) return;

            bool isValid = CanHighlight(slot);
            bool wasValid = _validSlotSet.Contains(slot);
            if (isValid == wasValid) return;

            if (isValid)
            {
                AddValidSlot(slot);
                slot.SetHighlight(BoardSlot.Highlight.Valid);
            }
            else
            {
                _validSlotSet.Remove(slot);
                _validSlots.Remove(slot);
                if (_hoveredSlot == slot) _hoveredSlot = null;
                slot.SetHighlight(BoardSlot.Highlight.Normal);
            }

            UpdatePulseState();
        }

        public bool TryPlace(Card3D card, BoardSlot destination)
        {
            if (card == null || destination == null || !_slotSet.Contains(destination)) return false;

            BoardSlot origin = card.Slot;
            if (origin == destination && destination.Occupant == card) return true;
            if (origin != null && (!_slotSet.Contains(origin) || origin.Occupant != card)) return false;
            if (!destination.CanAccept(card)) return false;

            if (origin != null) origin.SetOccupant(null);
            destination.SetOccupant(card);
            card.Slot = destination;

            if (_highlightCard != null) RebuildHighlights();
            PlacementChanged?.Invoke(new CardPlacementChange(card, origin, destination));
            OccupancyChanged?.Invoke();
            return true;
        }

        public bool Remove(Card3D card)
        {
            if (ReferenceEquals(card, null) || card.Slot == null) return false;

            BoardSlot origin = card.Slot;
            if (!_slotSet.Contains(origin) || origin.Occupant != card) return false;

            origin.SetOccupant(null);
            card.Slot = null;
            if (_highlightCard != null) RebuildHighlights();
            PlacementChanged?.Invoke(new CardPlacementChange(card, origin, null));
            OccupancyChanged?.Invoke();
            return true;
        }

        public void HighlightValidFor(Card3D card, bool on)
            => HighlightValidFor(card, on, null);

        public void HighlightValidFor(Card3D card, bool on, Predicate<BoardSlot> filter)
        {
            if (!on || card == null)
            {
                ClearHighlights();
                return;
            }

            _highlightCard = card;
            _hoveredSlot = null;
            _highlightFilter = filter;
            RebuildHighlights();
        }

        public void SetHover(BoardSlot hovered)
        {
            if (hovered != null && !_validSlotSet.Contains(hovered)) hovered = null;
            if (_hoveredSlot == hovered) return;

            BoardSlot previous = _hoveredSlot;
            _hoveredSlot = hovered;

            if (previous != null && _validSlotSet.Contains(previous))
                previous.SetHighlight(BoardSlot.Highlight.Valid);
            if (_hoveredSlot != null)
                _hoveredSlot.SetHighlight(BoardSlot.Highlight.Hover);

            UpdatePulseState();
        }

        public void ClearHighlights()
        {
            for (int i = 0; i < _validSlots.Count; i++)
            {
                BoardSlot slot = _validSlots[i];
                if (slot != null) slot.SetHighlight(BoardSlot.Highlight.Normal);
            }

            _validSlots.Clear();
            _validSlotSet.Clear();
            _highlightCard = null;
            _hoveredSlot = null;
            _highlightFilter = null;
            if (enabled) enabled = false;
        }

        public IReadOnlyList<BoardSlot> GetOrthogonalNeighbors(BoardSlot origin)
        {
            var neighbors = new List<BoardSlot>(4);
            FillOrthogonalNeighbors(origin, neighbors);
            return neighbors;
        }

        public void FillOrthogonalNeighbors(BoardSlot origin, List<BoardSlot> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));
            results.Clear();
            if (!CanQueryCoordinates(origin)) return;

            AddSlotAt(origin.Section, origin.GridPosition + Vector2Int.left, results);
            AddSlotAt(origin.Section, origin.GridPosition + Vector2Int.right, results);
            AddSlotAt(origin.Section, origin.GridPosition + Vector2Int.down, results);
            AddSlotAt(origin.Section, origin.GridPosition + Vector2Int.up, results);
        }

        public BoardSlot GetBehind(BoardSlot origin)
        {
            if (!CanQueryCoordinates(origin)) return null;
            return GetSlotAt(origin.Section, origin.GridPosition + Vector2Int.up);
        }

        public int CountOccupied()
        {
            int count = 0;
            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                BoardSlot slot = _slots[i];
                if (slot == null)
                {
                    _slots.RemoveAt(i);
                    _slotSet.Remove(slot);
                    _validSlotSet.Remove(slot);
                    _validSlots.Remove(slot);
                    continue;
                }

                if (slot.IsOccupied) count++;
            }

            return count;
        }

        private void RebuildHighlights()
        {
            for (int i = 0; i < _validSlots.Count; i++)
            {
                BoardSlot slot = _validSlots[i];
                if (slot != null) slot.SetHighlight(BoardSlot.Highlight.Normal);
            }

            _validSlots.Clear();
            _validSlotSet.Clear();

            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                BoardSlot slot = _slots[i];
                if (slot == null)
                {
                    _slots.RemoveAt(i);
                    _slotSet.Remove(slot);
                    continue;
                }

                if (!CanHighlight(slot))
                {
                    slot.SetHighlight(BoardSlot.Highlight.Normal);
                    continue;
                }

                AddValidSlot(slot);
                slot.SetHighlight(BoardSlot.Highlight.Valid);
            }

            UpdatePulseState();
        }

        private void AddValidSlot(BoardSlot slot)
        {
            if (_validSlotSet.Add(slot)) _validSlots.Add(slot);
        }

        private bool CanHighlight(BoardSlot slot)
            => slot.CanAccept(_highlightCard) && (_highlightFilter == null || _highlightFilter(slot));

        private bool CanQueryCoordinates(BoardSlot slot)
            => slot != null && _slotSet.Contains(slot) && slot.HasGridPosition && slot.Section != null;

        private BoardSlot GetSlotAt(BoardSection section, Vector2Int gridPosition)
        {
            if (section == null || !_slotsBySection.TryGetValue(section, out Dictionary<Vector2Int, BoardSlot> sectionSlots))
                return null;

            if (!sectionSlots.TryGetValue(gridPosition, out BoardSlot slot) || slot == null)
            {
                sectionSlots.Remove(gridPosition);
                if (sectionSlots.Count == 0) _slotsBySection.Remove(section);
                return null;
            }

            return slot;
        }

        private void AddSlotAt(BoardSection section, Vector2Int gridPosition, List<BoardSlot> results)
        {
            BoardSlot slot = GetSlotAt(section, gridPosition);
            if (slot != null) results.Add(slot);
        }

        private void IndexSlot(BoardSlot slot)
        {
            if (slot == null || !slot.HasGridPosition || slot.Section == null) return;

            if (!_slotsBySection.TryGetValue(slot.Section, out Dictionary<Vector2Int, BoardSlot> sectionSlots))
            {
                sectionSlots = new Dictionary<Vector2Int, BoardSlot>();
                _slotsBySection.Add(slot.Section, sectionSlots);
            }

            sectionSlots[slot.GridPosition] = slot;
        }

        private void RemoveSlotIndex(
            BoardSlot slot,
            BoardSection section,
            Vector2Int gridPosition,
            bool hasGridPosition)
        {
            if (!hasGridPosition || ReferenceEquals(section, null)
                || !_slotsBySection.TryGetValue(section, out Dictionary<Vector2Int, BoardSlot> sectionSlots))
                return;

            if (sectionSlots.TryGetValue(gridPosition, out BoardSlot indexed) && ReferenceEquals(indexed, slot))
                sectionSlots.Remove(gridPosition);
            if (sectionSlots.Count == 0) _slotsBySection.Remove(section);
        }

        private void UpdatePulseState()
        {
            int pulsingCount = _validSlots.Count - (_hoveredSlot != null ? 1 : 0);
            bool shouldPulse = pulsingCount > 0;
            if (enabled == shouldPulse) return;
            if (shouldPulse) _nextPulseUpdate = 0f;
            enabled = shouldPulse;
        }
    }
}
