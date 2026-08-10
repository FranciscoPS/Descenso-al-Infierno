using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// Genera al iniciar un cluster aleatorio (poliominó tipo Tetris) de casillas dentro
    /// de una rejilla acotada. La sección se orienta para que su FRENTE (la fila más
    /// cercana) mire hacia 'boss', y el cluster crece desde esa fila frontal.
    /// Coloca 3 de estos (izquierda, derecha, abajo) alrededor del jefe.
    /// </summary>
    public class BoardSection : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private GameObject slotPrefab;
        [SerializeField] private Transform boss;
        [SerializeField] private BoardManager3D board;

        [Header("Rejilla")]
        [Tooltip("Columnas (X) x filas (Z). La última fila es el frente, hacia el jefe.")]
        [SerializeField] private Vector2Int gridSize = new Vector2Int(4, 4);
        [SerializeField] private Vector2 cellSize = new Vector2(1.2f, 1.6f);
        [SerializeField] private float spacing = 0.15f;

        [Header("Aleatoriedad")]
        [SerializeField] private int minCells = 4;
        [SerializeField] private int maxCells = 7;
        [Tooltip("0 = semilla aleatoria por partida; otro valor = patrón reproducible.")]
        [SerializeField] private int seed = 0;

        private void Awake()
        {
            if (board == null) board = FindAnyObjectByType<BoardManager3D>();
            Debug.Log($"[BoardSection] {name} Awake -> slotPrefab={(slotPrefab ? slotPrefab.name : "NULL")}, boss={(boss ? boss.name : "NULL")}, board={(board ? board.name : "NULL")}");
            OrientTowardBoss();
            Generate();
        }

        private void OrientTowardBoss()
        {
            if (boss == null) return;
            Vector3 dir = boss.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private void Generate()
        {
            if (slotPrefab == null) { Debug.LogWarning($"[BoardSection] {name}: asigna 'slotPrefab'."); return; }

            var rng = seed == 0 ? new System.Random() : new System.Random(seed);
            List<Vector2Int> cells = GrowPolyomino(rng);

            float stepX = cellSize.x + spacing;
            float stepZ = cellSize.y + spacing;
            float originX = -(gridSize.x - 1) * stepX * 0.5f;
            float originZ = -(gridSize.y - 1) * stepZ * 0.5f;

            foreach (var c in cells)
            {
                var go = Instantiate(slotPrefab, transform);
                go.transform.localPosition = new Vector3(originX + c.x * stepX, 0f, originZ + c.y * stepZ);
                go.transform.localRotation = Quaternion.identity;
                go.name = $"Slot_{c.x}_{c.y}";
                var slot = go.GetComponent<BoardSlot>();
                if (slot != null && board != null) board.Register(slot);
            }

            Debug.Log($"[BoardSection] {name}: generadas {cells.Count} casillas.");
        }

        // Cluster conectado que siempre toca la fila frontal (la más cercana al jefe).
        private List<Vector2Int> GrowPolyomino(System.Random rng)
        {
            int cap = Mathf.Max(1, gridSize.x * gridSize.y);
            int target = Mathf.Clamp(rng.Next(minCells, maxCells + 1), 1, cap);
            int frontZ = gridSize.y - 1;

            var filled = new HashSet<Vector2Int>();
            var frontier = new List<Vector2Int>();

            var seedCell = new Vector2Int(rng.Next(gridSize.x), frontZ);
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
