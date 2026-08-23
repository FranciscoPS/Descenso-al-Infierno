using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D
{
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
        [SerializeField] private float bossClearance = 3f;

        [Header("Rejilla (ancho perpendicular x profundidad)")]
        [SerializeField] private Vector2Int gridSize = new Vector2Int(3, 2);
        [SerializeField] private Vector2 cellSize = new Vector2(1f, 1f);
        [SerializeField] private float spacing = 0.2f;

        [Header("Aleatoriedad")]
        [SerializeField] private int minCells = 4;
        [SerializeField] private int maxCells = 6;
        [Tooltip("0 = semilla aleatoria por partida; otro valor = patrón reproducible.")]
        [SerializeField] private int seed;

        private void Awake()
        {
            NormalizeSettings();
            if (board == null) board = FindAnyObjectByType<BoardManager3D>();
            Generate();
        }

        private void OnValidate()
        {
            NormalizeSettings();
        }

        public void Configure(GameObject prefab, Transform bossTransform, BoardManager3D boardManager, Side sectionSide)
        {
            slotPrefab = prefab;
            boss = bossTransform;
            board = boardManager;
            side = sectionSide;
        }

        private void Generate()
        {
            if (slotPrefab == null)
            {
                Debug.LogWarning($"[BoardSection] {name}: asigna 'slotPrefab'.");
                return;
            }

            Vector3 bossPosition = boss != null ? boss.position : Vector3.zero;
            Vector3 outward = SideToDirection(side);
            Vector3 perpendicular = new Vector3(-outward.z, 0f, outward.x);
            Quaternion facing = Quaternion.LookRotation(-outward, Vector3.up);
            float y = transform.position.y;

            int resolvedSeed = seed == 0
                ? unchecked(System.Environment.TickCount * 397 ^ GetInstanceID())
                : unchecked(seed * 397 ^ (int)side);
            var random = new System.Random(resolvedSeed);
            List<Vector2Int> cells = GrowPolyomino(random);

            float perpendicularStep = cellSize.x + spacing;
            float outwardStep = cellSize.y + spacing;
            float perpendicularOrigin = -(gridSize.x - 1) * perpendicularStep * 0.5f;

            for (int i = 0; i < cells.Count; i++)
            {
                Vector2Int cell = cells[i];
                float outwardDistance = bossClearance + cell.y * outwardStep;
                float perpendicularDistance = perpendicularOrigin + cell.x * perpendicularStep;
                Vector3 position = bossPosition + outward * outwardDistance + perpendicular * perpendicularDistance;
                position.y = y;

                GameObject instance = Instantiate(slotPrefab, position, facing, transform);
                instance.name = $"Slot_{cell.x}_{cell.y}";

                BoardSlot slot = instance.GetComponent<BoardSlot>();
                if (slot == null) continue;
                slot.Initialize(this, cell);
                if (board != null) board.Register(slot);
            }
        }

        private static Vector3 SideToDirection(Side value)
        {
            switch (value)
            {
                case Side.Left: return Vector3.left;
                case Side.Right: return Vector3.right;
                case Side.Up: return Vector3.forward;
                default: return Vector3.back;
            }
        }

        private List<Vector2Int> GrowPolyomino(System.Random random)
        {
            int target = random.Next(minCells, maxCells + 1);

            var filled = new HashSet<Vector2Int>();
            var frontier = new List<Vector2Int>();
            var frontierSet = new HashSet<Vector2Int>();

            var firstCell = new Vector2Int(random.Next(gridSize.x), 0);
            filled.Add(firstCell);
            AddNeighbors(firstCell, filled, frontier, frontierSet);

            while (filled.Count < target && frontier.Count > 0)
            {
                int index = random.Next(frontier.Count);
                int lastIndex = frontier.Count - 1;
                Vector2Int cell = frontier[index];
                frontier[index] = frontier[lastIndex];
                frontier.RemoveAt(lastIndex);
                frontierSet.Remove(cell);

                if (filled.Contains(cell) || !InBounds(cell)) continue;
                filled.Add(cell);
                AddNeighbors(cell, filled, frontier, frontierSet);
            }

            return new List<Vector2Int>(filled);
        }

        private void AddNeighbors(
            Vector2Int cell,
            HashSet<Vector2Int> filled,
            List<Vector2Int> frontier,
            HashSet<Vector2Int> frontierSet)
        {
            TryAdd(new Vector2Int(cell.x + 1, cell.y), filled, frontier, frontierSet);
            TryAdd(new Vector2Int(cell.x - 1, cell.y), filled, frontier, frontierSet);
            TryAdd(new Vector2Int(cell.x, cell.y + 1), filled, frontier, frontierSet);
            TryAdd(new Vector2Int(cell.x, cell.y - 1), filled, frontier, frontierSet);
        }

        private void TryAdd(
            Vector2Int cell,
            HashSet<Vector2Int> filled,
            List<Vector2Int> frontier,
            HashSet<Vector2Int> frontierSet)
        {
            if (!InBounds(cell) || filled.Contains(cell) || !frontierSet.Add(cell)) return;
            frontier.Add(cell);
        }

        private bool InBounds(Vector2Int cell)
            => cell.x >= 0 && cell.x < gridSize.x && cell.y >= 0 && cell.y < gridSize.y;

        private void NormalizeSettings()
        {
            gridSize.x = Mathf.Max(1, gridSize.x);
            gridSize.y = Mathf.Max(1, gridSize.y);
            cellSize.x = Mathf.Max(0.01f, cellSize.x);
            cellSize.y = Mathf.Max(0.01f, cellSize.y);
            spacing = Mathf.Max(0f, spacing);
            bossClearance = Mathf.Max(0f, bossClearance);

            int capacity = gridSize.x * gridSize.y;
            minCells = Mathf.Clamp(minCells, 1, capacity);
            maxCells = Mathf.Clamp(maxCells, minCells, capacity);
        }
    }
}
