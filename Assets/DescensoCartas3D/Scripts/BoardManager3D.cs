using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// Reúne las casillas (hijas y las generadas por las secciones) y coordina el
    /// resaltado: solo las VÁLIDAS para la carta activa pulsan, y la que está bajo el
    /// cursor se marca como hover.
    /// </summary>
    public class BoardManager3D : MonoBehaviour
    {
        private readonly List<BoardSlot> _slots = new List<BoardSlot>();
        public IReadOnlyList<BoardSlot> Slots => _slots;

        private Card3D _highlightCard;

        private void Start()
        {
            Debug.Log($"[BoardManager3D] {name}: {_slots.Count} casillas registradas.");
            // Las secciones generan sus casillas en Awake; aquí ya existen.
            var found = GetComponentsInChildren<BoardSlot>(true);
            for (int i = 0; i < found.Length; i++) Register(found[i]);
        }

        public void Register(BoardSlot slot)
        {
            if (slot != null && !_slots.Contains(slot)) _slots.Add(slot);
        }

        public void HighlightValidFor(Card3D card, bool on)
        {
            _highlightCard = on ? card : null;
            Refresh(null);
        }

        public void SetHover(BoardSlot hovered) => Refresh(hovered);

        public void ClearHighlights()
        {
            _highlightCard = null;
            Refresh(null);
        }

        public int CountOccupied()
        {
            int n = 0;
            for (int i = 0; i < _slots.Count; i++)
                if (_slots[i].IsOccupied) n++;
            return n;
        }

        private void Refresh(BoardSlot hovered)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                if (_highlightCard != null && slot.CanAccept(_highlightCard))
                    slot.SetHighlight(slot == hovered ? BoardSlot.Highlight.Hover : BoardSlot.Highlight.Valid);
                else
                    slot.SetHighlight(BoardSlot.Highlight.Normal);
            }
        }
    }
}
