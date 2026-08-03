using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// Recolecta las casillas hijas y coordina el resaltado: solo las VÁLIDAS para la
    /// carta activa pulsan, y la que está bajo el cursor se marca como hover.
    /// Añade o quita casillas hijas en el editor sin recablear nada.
    /// </summary>
    public class BoardManager3D : MonoBehaviour
    {
        private readonly List<BoardSlot> _slots = new List<BoardSlot>();
        public IReadOnlyList<BoardSlot> Slots => _slots;

        private Card3D _highlightCard;

        private void Awake()
        {
            GetComponentsInChildren(true, _slots);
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
