using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D
{
    public class BoardManager3D : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float pulseSpeed = 4f;

        private readonly List<BoardSlot> _slots = new List<BoardSlot>();
        private readonly HashSet<BoardSlot> _slotSet = new HashSet<BoardSlot>();
        private readonly List<BoardSlot> _validSlots = new List<BoardSlot>();
        private readonly HashSet<BoardSlot> _validSlotSet = new HashSet<BoardSlot>();

        public IReadOnlyList<BoardSlot> Slots => _slots;
        public event Action OccupancyChanged;

        private Card3D _highlightCard;
        private BoardSlot _hoveredSlot;

        private void Start()
        {
            BoardSlot[] found = GetComponentsInChildren<BoardSlot>(true);
            for (int i = 0; i < found.Length; i++) Register(found[i]);
            if (_validSlots.Count == 0 && enabled) enabled = false;
        }

        private void Update()
        {
            if (_highlightCard == null)
            {
                ClearHighlights();
                return;
            }

            float blend = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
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

        private void OnValidate() => pulseSpeed = Mathf.Max(0f, pulseSpeed);

        public void Register(BoardSlot slot)
        {
            if (slot == null || !slot.Attach(this) || !_slotSet.Add(slot)) return;
            _slots.Add(slot);

            if (_highlightCard == null || !slot.CanAccept(_highlightCard)) return;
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
                OccupancyChanged?.Invoke();
            }

            slot.Detach(this);
            UpdatePulseState();
        }

        internal void OnSlotAvailabilityChanged(BoardSlot slot)
        {
            if (_highlightCard == null || slot == null || !_slotSet.Contains(slot)) return;

            bool isValid = slot.CanAccept(_highlightCard);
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
            OccupancyChanged?.Invoke();
            return true;
        }

        public void HighlightValidFor(Card3D card, bool on)
        {
            if (!on || card == null)
            {
                ClearHighlights();
                return;
            }

            _highlightCard = card;
            _hoveredSlot = null;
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
            if (enabled) enabled = false;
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

                if (!slot.CanAccept(_highlightCard))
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

        private void UpdatePulseState()
        {
            int pulsingCount = _validSlots.Count - (_hoveredSlot != null ? 1 : 0);
            bool shouldPulse = pulsingCount > 0;
            if (enabled != shouldPulse) enabled = shouldPulse;
        }
    }
}
