using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Places the slots of every section in the scene: one Casilla prefab instance per cell
    /// of the section's 3 × 2 grid, as children of the section, with the section and the
    /// local coordinate serialized on each slot. At play time the section only decides which
    /// of them are shown. Everything is a real scene object you can move, delete or reassign
    /// afterwards; run the command again to start over.
    /// </summary>
    public static class BoardGridBuilder
    {
        public const float Pitch = 1.2f;
        public const float FrontRowDistance = 2.4f;
        private const string SlotPrefabPath = "Assets/DescensoCartas3D/Prefabs/Casilla.prefab";

        [MenuItem("Tools/Descenso al Infierno/Generar casillas de las secciones (3 × 2) en escena")]
        public static void BuildInOpenScene()
        {
            BoardSection[] sections = Object.FindObjectsByType<BoardSection>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var slotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath);
            if (sections.Length == 0 || slotPrefab == null)
            {
                Debug.LogWarning("[BoardGridBuilder] Hacen falta al menos una BoardSection y el prefab Casilla.");
                return;
            }
            GameObject bossObject = GameObject.Find("Jefe");
            Transform boss = bossObject != null ? bossObject.transform : null;
            int total = 0;
            for (int i = 0; i < sections.Length; i++) total += Build(sections[i], slotPrefab, boss, true);
            Debug.Log($"[BoardGridBuilder] {total} casillas colocadas en {sections.Length} secciones; guarda la escena para conservarlas.");
        }

        /// <summary>Rebuilds the slots of one section as its children. Returns how many were placed.</summary>
        public static int Build(BoardSection section, GameObject slotPrefab, Transform boss, bool withUndo)
        {
            for (int i = section.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = section.transform.GetChild(i);
                if (child.GetComponent<BoardSlot>() == null) continue;
                if (withUndo) Undo.DestroyObjectImmediate(child.gameObject);
                else Object.DestroyImmediate(child.gameObject);
            }

            Vector3 origin = boss != null ? boss.position : Vector3.zero;
            origin.y = section.transform.position.y;
            Vector3 outward = BoardSection.SideToDirection(section.SectionSide);
            Vector3 perpendicular = new Vector3(-outward.z, 0f, outward.x);
            Vector2Int size = section.GridSize;
            float perpendicularOrigin = -(size.x - 1) * Pitch * 0.5f;
            Scene scene = section.gameObject.scene;
            int placed = 0;
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                Vector3 world = origin + outward * (FrontRowDistance + y * Pitch) + perpendicular * (perpendicularOrigin + x * Pitch);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab, scene);
                if (withUndo) Undo.RegisterCreatedObjectUndo(instance, "Generar casillas de la sección");
                instance.name = $"Casilla_{x}_{y}";
                instance.transform.SetParent(section.transform, false);
                instance.transform.SetPositionAndRotation(world, Quaternion.identity);
                BoardSlot slot = instance.GetComponent<BoardSlot>();
                if (slot != null)
                {
                    var serialized = new SerializedObject(slot);
                    serialized.FindProperty("section").objectReferenceValue = section;
                    serialized.FindProperty("gridPosition").vector2IntValue = new Vector2Int(x, y);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                placed++;
            }

            // Keep the section's fallback generator consistent with what was placed.
            var sectionSerialized = new SerializedObject(section);
            sectionSerialized.FindProperty("bossClearance").floatValue = FrontRowDistance;
            sectionSerialized.FindProperty("cellSize").vector2Value = new Vector2(0.8f, 0.8f);
            sectionSerialized.FindProperty("spacing").floatValue = Pitch - 0.8f;
            if (withUndo) sectionSerialized.ApplyModifiedProperties();
            else sectionSerialized.ApplyModifiedPropertiesWithoutUndo();
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            return placed;
        }
    }
}
