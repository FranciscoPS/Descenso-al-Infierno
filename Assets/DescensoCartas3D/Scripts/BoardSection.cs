using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// Genera al iniciar un cluster aleatorio (poliominó tipo Tetris) a un lado del jefe.
    /// Las casillas se colocan en MUNDO respecto al jefe: la fila frontal queda a
    /// 'bossClearance' del centro del jefe y el cluster crece hacia afuera, así las 3
    /// secciones (izquierda/derecha/abajo) no se enciman.
    /// </summary>
    public class BoardSection : MonoBehaviour
    {
        public enum Side { Left, Right, Down, Up }

        [Header("Referencias")]
        [SerializeField] private GameObject slotPrefab;
        [SerializeField] private Transform boss;
        [SerializeField] private BoardManager3D board;

        [Header("Colocación")]
        [SerializeField] private Side side = Side.Down;
        [Tooltip("Distancia del centro del jefe a la fila frontal de la sección.")]
        [SerializeField] private float bossClearance = 3.0f;

        [Header("Rejilla (ancho perpendicular x profundidad)")]
        [SerializeField] private Vector2Int gridSize = new Vector2Int(3, 2);
        [SerializeField] private Vector2 cellSize = new Vector2(1.0f, 1.0f);
        [SerializeField] private float spacing = 0.2f;

        [Header("Aleatoriedad")]
        [SerializeField] private int minCells = 4;
        [SerializeField] private int maxCells = 6;
        [Tooltip("0 = semilla aleatoria por partida; otro valor = patrón reproducible.")]
        [SerializeField] private int seed = 0;

        private void Awake()
        {
            if (board == null) board = FindAnyObjectByType<BoardManager3D>();
            Generate();
        }

        private void Generate()
        {
            if (slotPrefab == null) { Debug.LogWarning($"[BoardSection] {name}: asigna 'slotPrefab'."); return; }

            Vector3 bossPos = boss != null ? boss.position : Vector3.zero;
            Vector3 outward = SideToDir(side);                        // desde el jefe hacia afuera
            Vector3 perp = new Vector3(-outward.z, 0f, outward.x);    // perpendicular horizontal
            Quaternion facing = Quaternion.LookRotation(-outward, Vector3.up);   // frente hacia el jefe
            float y = transform.position.y;

            var rng = seed == 0 ? new System.Random() : new System.Random(seed);
            List<Vector2Int> cells = GrowPolyomino(rng);

            float stepPerp = cellSize.x + spacing;
            float stepOut = cellSize.y + spacing;
            float perpOrigin = -(gridSize.x - 1) * stepPerp * 0.5f;

            foreach (var c in cells)
            {
                float outDist = bossClearance + c.y * stepOut;       // c.y = 0 -> fila frontal (junto al jefe)
                float perpDist = perpOrigin + c.x * stepPerp;
                Vector3 pos = bossPos + outward * outDist + perp * perpDist;
                pos.y = y;

                var go = Instantiate(slotPrefab);
                go.transform.SetParent(transform, true);
                go.transform.SetPositionAndRotation(pos, facing);
                go.name = $"Slot_{c.x}_{c.y}";

                var slot = go.GetComponent<BoardSlot>();
                if (slot != null && board != null) board.Register(slot);
            }

            Debug.Log($"[BoardSection] {name} ({side}): {cells.Count} casillas.");
        }

        private static Vector3 SideToDir(Side s)
        {
            switch (s)
            {
                case Side.Left: return Vector3.left;
                case Side.Right: return Vector3.right;
                case Side.Up: return Vector3.forward;
                default: return Vector3.back;   // Down
            }
        }

        // Cluster conectado que arranca de la fila frontal (y = 0, la más cercana al jefe).
        private List<Vector2Int> GrowPolyomino(System.Random rng)
        {
            int cap = Mathf.Max(1, gridSize.x * gridSize.y);
            int target = Mathf.Clamp(rng.Next(minCells, maxCells + 1), 1, cap);

            var filled = new HashSet<Vector2Int>();
            var frontier = new List<Vector2Int>();

            var seedCell = new Vector2Int(rng.Next(gridSize.x), 0);
            filled.Add(seedCell);
            AddNeighbors(seedCell, filled, frontier);

            while (filled.Count < target && frontier.Count > 0)
            {
                int i = rng.Next(frontier.Count);
                Vector2Int cell = frontier[i];
                frontier.RemoveAt(i);
                if (filled.Contains(cell) || !InBounds(cell)) continue;
                filled.Add(cell);
                AddNeighbors(cell, filled, frontier);
            }

            return new List<Vector2Int>(filled);
        }

        private void AddNeighbors(Vector2Int c, HashSet<Vector2Int> filled, List<Vector2Int> frontier)
        {
            TryAdd(new Vector2Int(c.x + 1, c.y), filled, frontier);
            TryAdd(new Vector2Int(c.x - 1, c.y), filled, frontier);
            TryAdd(new Vector2Int(c.x, c.y + 1), filled, frontier);
            TryAdd(new Vector2Int(c.x, c.y - 1), filled, frontier);
        }

        private void TryAdd(Vector2Int c, HashSet<Vector2Int> filled, List<Vector2Int> frontier)
        {
            if (InBounds(c) && !filled.Contains(c)) frontier.Add(c);
        }

        private bool InBounds(Vector2Int c) => c.x >= 0 && c.x < gridSize.x && c.y >= 0 && c.y < gridSize.y;
    }
}
