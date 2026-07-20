using System.Collections.Generic;
using UnityEngine;

namespace CardDragDrop
{
    /// <summary>
    /// Registra todas las casillas y puede resaltar/apagar las que estan vacias.
    /// </summary>
    public class BoardManager : MonoBehaviour
    {
        private readonly List<GridCell> _cells = new List<GridCell>();
        public IReadOnlyList<GridCell> Cells => _cells;

        public void Register(GridCell cell)
        {
            if (!_cells.Contains(cell)) _cells.Add(cell);
        }

        /// <summary>Enciende el brillo en las casillas vacias (o lo apaga en todas).</summary>
        public void HighlightEmptyCells(bool on)
        {
            for (int i = 0; i < _cells.Count; i++)
                _cells[i].SetHighlight(on && !_cells[i].IsOccupied);
        }
    }
}
