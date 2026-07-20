using System.Collections.Generic;
using UnityEngine;

namespace CardDragDrop
{
    /// <summary>
    /// Maneja la mano del jugador: cual carta esta seleccionada y coordina el
    /// resaltado del tablero. Solo puede haber una carta seleccionada a la vez.
    /// </summary>
    public class HandManager : MonoBehaviour
    {
        private BoardManager _board;
        private RectTransform _handRect;
        private Card _selected;
        private readonly List<Card> _cards = new List<Card>();

        public RectTransform HandRect => _handRect;

        public void Init(BoardManager board, RectTransform handRect)
        {
            _board = board;
            _handRect = handRect;
        }

        public void Register(Card card) => _cards.Add(card);

        public void ToggleSelection(Card card)
        {
            if (_selected == card) ClearSelection();
            else EnsureSelected(card);
        }

        public void EnsureSelected(Card card)
        {
            if (_selected == card) return;
            if (_selected != null) _selected.SetSelected(false);
            _selected = card;
            card.SetSelected(true);
            _board.HighlightEmptyCells(true);
        }

        public void ClearSelection()
        {
            if (_selected != null)
            {
                _selected.SetSelected(false);
                _selected = null;
            }
            _board.HighlightEmptyCells(false);
        }
    }
}
