using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// The full grid of slots that lives in the scene (7 × 7 by default, one cell per
    /// <see cref="pitch"/>). Every slot is a prefab instance you can move, recolour or
    /// reassign by hand; the only thing the code decides at play time is which of them are
    /// shown: each <see cref="BoardSection"/> shows the random polyomino among the slots
    /// assigned to it, and this component hides every slot that no section claims.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoardGrid : MonoBehaviour
    {
        [SerializeField, Min(1)] private int columns = 7;
        [SerializeField, Min(1)] private int rows = 7;
        [Tooltip("Distancia entre centros de casillas vecinas, en unidades de mundo.")]
        [SerializeField, Min(0.01f)] private float pitch = 1.2f;

        public int Columns => columns;
        public int Rows => rows;
        public float Pitch => pitch;

        private void Awake()
        {
            BoardSlot[] slots = GetComponentsInChildren<BoardSlot>(true);
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && slots[i].Section == null && slots[i].gameObject.activeSelf)
                    slots[i].gameObject.SetActive(false);
            }
        }

        /// <summary>World centre of a cell; (0,0) is the corner at −x, −z (nearest the player, on the left).</summary>
        public Vector3 CellCenter(int column, int row)
        {
            float x = (column - (columns - 1) * 0.5f) * pitch;
            float z = (row - (rows - 1) * 0.5f) * pitch;
            return transform.position + new Vector3(x, 0f, z);
        }
    }
}
