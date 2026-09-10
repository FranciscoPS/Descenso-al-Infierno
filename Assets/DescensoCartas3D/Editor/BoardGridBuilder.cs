using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Builds the scene grid of slots: a "Rejilla" object under the board with one Casilla
    /// prefab instance per cell (7 × 7, 1.2 apart). The cells that fall on each section's
    /// 3 × 2 area get that section and local coordinate assigned, so the section only has to
    /// choose which of them to show at play time. Everything is a real scene object you can
    /// move, delete or reassign afterwards; run the command again to start over.
    /// </summary>
    public static class BoardGridBuilder
    {
        public const int Columns = 7;
        public const int Rows = 7;
        public const float Pitch = 1.2f;
        public const string GridName = "Rejilla";
        private const string SlotPrefabPath = "Assets/DescensoCartas3D/Prefabs/Casilla.prefab";

        [MenuItem("Tools/Descenso al Infierno/Generar rejilla de casillas (7 × 7) en escena")]
        public static void BuildInOpenScene()
        {
            BoardManager3D board = Object.FindAnyObjectByType<BoardManager3D>();
            BoardSection[] sections = Object.FindObjectsByType<BoardSection>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var slotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath);
            if (board == null || sections.Length == 0 || slotPrefab == null)
            {
                Debug.LogWarning("[BoardGridBuilder] Hacen falta un BoardManager3D, al menos una BoardSection y el prefab Casilla.");
                return;
            }
            GameObject bossObject = GameObject.Find("Jefe");
            Transform boss = bossObject != null ? bossObject.transform : null;
            BoardGrid grid = Build(board.transform, slotPrefab, sections, boss, true);
            Selection.activeGameObject = grid.gameObject;
            Debug.Log($"[BoardGridBuilder] Rejilla de {Columns} × {Rows} generada; guarda la escena para conservarla.");
        }

        public static BoardGrid Build(Transform boardRoot, GameObject slotPrefab, BoardSection[] sections, Transform boss, bool withUndo)
        {
            Transform existing = boardRoot.Find(GridName);
            if (existing != null)
            {
                if (withUndo) Undo.DestroyObjectImmediate(existing.gameObject);
                else Object.DestroyImmediate(existing.gameObject);
            }

            var gridObject = new GameObject(GridName, typeof(BoardGrid));
            if (withUndo) Undo.RegisterCreatedObjectUndo(gridObject, "Generar rejilla de casillas");
            gridObject.transform.SetParent(boardRoot, false);
            Vector3 origin = boss != null ? boss.position : Vector3.zero;
            origin.y = boardRoot.position.y;
            gridObject.transform.position = origin;
            var grid = gridObject.GetComponent<BoardGrid>();

            // Which grid cell belongs to which section, using the section's own layout math
            // with the front row two pitches away from the boss centre.
            var owners = new Dictionary<Vector2Int, (BoardSection section, Vector2Int cell, Quaternion facing)>();
            for (int s = 0; s < sections.Length; s++)
            {
                BoardSection section = sections[s];
                Vector3 outward = BoardSection.SideToDirection(section.SectionSide);
                Vector3 perpendicular = new Vector3(-outward.z, 0f, outward.x);
                Quaternion facing = Quaternion.LookRotation(-outward, Vector3.up);
                Vector2Int size = section.GridSize;
                float perpendicularOrigin = -(size.x - 1) * Pitch * 0.5f;
                for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                {
                    Vector3 world = origin + outward * (Pitch * 2f + y * Pitch) + perpendicular * (perpendicularOrigin + x * Pitch);
                    int column = Mathf.RoundToInt((world.x - origin.x) / Pitch + (Columns - 1) * 0.5f);
                    int row = Mathf.RoundToInt((world.z - origin.z) / Pitch + (Rows - 1) * 0.5f);
                    if (column < 0 || column >= Columns || row < 0 || row >= Rows) continue;
                    owners[new Vector2Int(column, row)] = (section, new Vector2Int(x, y), facing);
                }
                AlignSectionSettings(section, withUndo);
            }

            Scene scene = boardRoot.gameObject.scene;
            for (int row = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab, scene);
                if (withUndo) Undo.RegisterCreatedObjectUndo(instance, "Generar rejilla de casillas");
                instance.name = $"Casilla_{column}_{row}";
                instance.transform.SetParent(gridObject.transform, false);
                instance.transform.position = grid.CellCenter(column, row);
                bool owned = owners.TryGetValue(new Vector2Int(column, row), out var owner);
                instance.transform.rotation = owned ? owner.facing : Quaternion.identity;
                BoardSlot slot = instance.GetComponent<BoardSlot>();
                if (slot == null) continue;
                var serialized = new SerializedObject(slot);
                serialized.FindProperty("section").objectReferenceValue = owned ? owner.section : null;
                serialized.FindProperty("gridPosition").vector2IntValue = owned ? owner.cell : Vector2Int.zero;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            return grid;
        }

        /// <summary>Keep the section's fallback generator consistent with the grid (front row at two pitches).</summary>
        private static void AlignSectionSettings(BoardSection section, bool withUndo)
        {
            var serialized = new SerializedObject(section);
            serialized.FindProperty("bossClearance").floatValue = Pitch * 2f;
            serialized.FindProperty("cellSize").vector2Value = new Vector2(0.8f, 0.8f);
            serialized.FindProperty("spacing").floatValue = Pitch - 0.8f;
            if (withUndo) serialized.ApplyModifiedProperties();
            else serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
