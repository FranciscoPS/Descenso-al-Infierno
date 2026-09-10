using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Editor-only helper: computes a camera pose that frames the play area (the full grid
    /// of every <see cref="BoardSection"/> plus the boss) for a 16:9 view and writes it into
    /// the scene camera, with Undo. Nothing runs at play time: the saved pose is the one the
    /// game uses, so what the Scene view shows is what the player sees. Run it again after
    /// changing bossClearance, cellSize, spacing or the boss size; tweak the result by hand
    /// afterwards if you prefer.
    /// </summary>
    public static class CameraFramingTool
    {
        private const float Pitch = 55f;
        private const float FieldOfView = 36f;
        private const float ReferenceWidth = 1600f;
        private const float ReferenceHeight = 900f;
        private const float TopReservePx = 112f;   // phase banner and log
        private const float BottomReservePx = 220f; // item hand and title card
        private const float SideMargin = 0.015f;
        private const float WorldPadding = 0.3f;
        private const float VerticalPadding = 0.7f;

        [MenuItem("Tools/Descenso al Infierno/Encuadrar cámara sobre el tablero")]
        public static void Frame()
        {
            Camera camera = Camera.main;
            if (camera == null) camera = Object.FindAnyObjectByType<Camera>();
            if (camera == null)
            {
                Debug.LogWarning("[CameraFramingTool] No hay cámara en la escena abierta.");
                return;
            }
            if (!TryComputeBounds(out Bounds bounds))
            {
                Debug.LogWarning("[CameraFramingTool] No se encontraron BoardSection ni jefe en la escena abierta.");
                return;
            }

            Quaternion rotation = Quaternion.Euler(Pitch, 0f, 0f);
            Vector3 forward = rotation * Vector3.forward;
            Vector3 up = rotation * Vector3.up;
            Vector3 right = Vector3.right;
            float aspect = ReferenceWidth / ReferenceHeight;
            float tanV = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * aspect;
            float topMargin = TopReservePx / ReferenceHeight;
            float bottomMargin = BottomReservePx / ReferenceHeight;
            float ndcTop = 1f - 2f * topMargin;
            float ndcBottom = -1f + 2f * bottomMargin;
            float ndcLeft = -1f + 2f * SideMargin;
            float ndcRight = 1f - 2f * SideMargin;
            float availableWidth = ndcRight - ndcLeft;
            float availableHeight = ndcTop - ndcBottom;
            float targetX = (ndcLeft + ndcRight) * 0.5f;
            float targetY = (ndcTop + ndcBottom) * 0.5f;

            Vector3 look = bounds.center;
            float distance = 20f;
            for (int iteration = 0; iteration < 10; iteration++)
            {
                Vector3 position = look - forward * distance;
                float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
                float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 world = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                        (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                    Vector3 v = world - position;
                    float z = Mathf.Max(0.01f, Vector3.Dot(v, forward));
                    float x = Vector3.Dot(v, right) / (z * tanH);
                    float y = Vector3.Dot(v, up) / (z * tanV);
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
                float scale = Mathf.Max((maxX - minX) / availableWidth, (maxY - minY) / availableHeight);
                distance *= Mathf.Clamp(scale, 0.25f, 4f);
                float centreX = (minX + maxX) * 0.5f;
                float centreY = (minY + maxY) * 0.5f;
                look += right * ((centreX - targetX) * distance * tanH) + up * ((centreY - targetY) * distance * tanV);
            }

            Undo.RecordObjects(new Object[] { camera.transform, camera }, "Encuadrar cámara sobre el tablero");
            camera.fieldOfView = FieldOfView;
            camera.transform.SetPositionAndRotation(look - forward * distance, rotation);
            EditorUtility.SetDirty(camera);
            EditorUtility.SetDirty(camera.transform);
            Scene scene = camera.gameObject.scene;
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            Vector3 p = camera.transform.position;
            Debug.Log($"[CameraFramingTool] Cámara en ({p.x:F2}, {p.y:F2}, {p.z:F2}), inclinación {Pitch}°, FOV {FieldOfView}°. Guarda la escena para conservarlo.");
        }

        /// <summary>The full 3 × 2 grid of every section (the random polyomino is a subset of it) plus the boss.</summary>
        private static bool TryComputeBounds(out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            BoardSection[] sections = Object.FindObjectsByType<BoardSection>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < sections.Length; i++)
            {
                var serialized = new SerializedObject(sections[i]);
                int side = serialized.FindProperty("side").enumValueIndex;
                float clearance = serialized.FindProperty("bossClearance").floatValue;
                Vector2Int grid = serialized.FindProperty("gridSize").vector2IntValue;
                Vector2 cell = serialized.FindProperty("cellSize").vector2Value;
                float spacing = serialized.FindProperty("spacing").floatValue;
                Transform boss = serialized.FindProperty("boss").objectReferenceValue as Transform;
                Vector3 bossPosition = boss != null ? boss.position : Vector3.zero;
                Vector3 outward = side == 0 ? Vector3.left : side == 1 ? Vector3.right : side == 3 ? Vector3.forward : Vector3.back;
                Vector3 perpendicular = new Vector3(-outward.z, 0f, outward.x);
                float perpendicularStep = cell.x + spacing;
                float outwardStep = cell.y + spacing;
                float perpendicularOrigin = -(grid.x - 1) * perpendicularStep * 0.5f;
                for (int x = 0; x < grid.x; x++)
                for (int y = 0; y < grid.y; y++)
                {
                    Vector3 position = bossPosition + outward * (clearance + y * outwardStep) + perpendicular * (perpendicularOrigin + x * perpendicularStep);
                    position.y = sections[i].transform.position.y;
                    var slot = new Bounds(position, new Vector3(cell.x, 0f, cell.y) + Vector3.one * (WorldPadding * 2f));
                    Encapsulate(ref bounds, ref any, slot);
                }
            }

            GameObject bossObject = GameObject.Find("Jefe");
            if (bossObject == null) bossObject = GameObject.Find("Boss");
            if (bossObject != null)
            {
                Renderer renderer = bossObject.GetComponentInChildren<Renderer>();
                Bounds bossBounds = renderer != null ? renderer.bounds : new Bounds(bossObject.transform.position, new Vector3(1.6f, 0.2f, 2.2f));
                bossBounds.Expand(WorldPadding * 2f);
                Encapsulate(ref bounds, ref any, bossBounds);
            }
            if (!any) return false;
            float top = Mathf.Max(bounds.max.y, VerticalPadding);
            bounds.SetMinMax(new Vector3(bounds.min.x, Mathf.Min(0f, bounds.min.y), bounds.min.z), new Vector3(bounds.max.x, top, bounds.max.z));
            return true;
        }

        private static void Encapsulate(ref Bounds bounds, ref bool any, Bounds other)
        {
            if (!any)
            {
                bounds = other;
                any = true;
            }
            else bounds.Encapsulate(other);
        }
    }
}
