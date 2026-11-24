using System.Collections.Generic;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Creates the camera director of the combat and its shots in the open scene, with Undo:
    /// <c>DirectorCamara</c> (<see cref="CombatCameraDirector"/>) with <c>Plano_Mesa</c>,
    /// <c>Plano_Tactico</c>, <c>Plano_Jefe</c> and <c>Plano_Final</c> as children, plus a
    /// <c>PlanoFoco</c> child inside Carta.prefab. Each pose is a first proposal framed from the
    /// real slots, plates and boss of the scene for 16:9 with the HUD bands free; from then on
    /// the shots are scene objects to move by hand. "Crear" only adds what is missing and never
    /// touches a shot that exists; "Recalcular" overwrites the poses (Undo puts them back).
    /// </summary>
    public static class CameraShotBuilder
    {
        private const string ScenePath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private const string CardPrefabPath = "Assets/DescensoCartas3D/Prefabs/Carta.prefab";
        private const string RootName = "DirectorCamara";
        private const string FocusName = "PlanoFoco";
        private const float FieldOfView = 36f;

        /// <summary>Inclination of each shot, in degrees below the horizon.</summary>
        public const float TablePitch = 50f;
        public const float TacticalPitch = 90f;
        public const float BossPitch = 55f;
        public const float FocusPitch = 50f;
        public const float OutcomePitch = 62f;
        /// <summary>The outcome shot steps back this much from the table so the island shows around the board.</summary>
        public const float OutcomePullBack = 1.35f;
        /// <summary>Seconds each shot takes to arrive (Recalcular also restores them).</summary>
        public const float TableBlend = 0.45f, TacticalBlend = 0.35f, BossBlend = 0.5f, OutcomeBlend = 1f, FocusBlend = 0.35f;

        private struct ShotSpec
        {
            public string Name;
            public string Field;
            public Vector3 Position;
            public Quaternion Rotation;
            public float BlendIn;
            public Color Gizmo;
        }

        [MenuItem("Tools/Descenso al Infierno/Cámara/Crear director y planos de cámara")]
        public static void CrearMenu() => Build(false);

        [MenuItem("Tools/Descenso al Infierno/Cámara/Recalcular encuadre de los planos")]
        public static void RecalcularMenu()
        {
            if (!EditorUtility.DisplayDialog("Recalcular encuadre de los planos",
                    "Se reemplaza la pose de Plano_Mesa, Plano_Tactico, Plano_Jefe, Plano_Final y la PlanoFoco de Carta.prefab " +
                    "por el encuadre calculado. Los cambios de la escena se pueden deshacer con Undo; el prefab se guarda.",
                    "Recalcular", "Cancelar")) return;
            Build(true);
        }

        /// <summary>Batch entry point: opens MesaAuto, creates what is missing and saves the scene.</summary>
        public static void CrearYGuardar()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (Build(false)) EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Batch entry point: opens MesaAuto, recalculates every shot and saves the scene.</summary>
        public static void RecalcularYGuardar()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (Build(true)) EditorSceneManager.SaveScene(scene);
        }

        private static bool Build(bool recalculate)
        {
            Camera main = Camera.main;
            BoardSlot[] slots = Object.FindObjectsByType<BoardSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            GameObject boss = GameObject.Find("Jefe");
            Card3D sample = Object.FindAnyObjectByType<Card3D>(FindObjectsInactive.Include);
            if (main == null || slots.Length == 0 || boss == null || sample == null)
            {
                Debug.LogWarning("[CameraShotBuilder] Hacen falta la Main Camera, las casillas, el Jefe y al menos una carta en la escena abierta.");
                return false;
            }

            List<Vector3> footprint = CameraShotFraming.CardFootprint(sample.transform);
            var board = new List<Vector3>();
            var aroundBoss = new List<Vector3>();
            foreach (BoardSlot slot in slots)
            {
                CameraShotFraming.AddSlotCorners(board, slot);
                CameraShotFraming.AddOffsets(board, slot.PlacePoint, footprint);
                if (slot.GridPosition.y != 0) continue;
                CameraShotFraming.AddSlotCorners(aroundBoss, slot);
                CameraShotFraming.AddOffsets(aroundBoss, slot.PlacePoint, footprint);
            }
            var bossPoints = new List<Vector3>();
            CameraShotFraming.AddRendererCorners(bossPoints, boss);
            AddCanvasCorners(bossPoints, boss);
            // The Judge's braziers (Brasero_Juez_*) are left out on purpose: their flames are the tallest thing on
            // the table and framing them whole pulls every shot back ~20 %. The 55° boss shot keeps them beside the plate.
            board.AddRange(bossPoints);
            aroundBoss.AddRange(bossPoints);

            Rect safe = CameraShotFraming.SafeArea();
            float aspect = CameraShotFraming.Aspect;
            Quaternion tableRotation = Quaternion.Euler(TablePitch, 0f, 0f);
            Quaternion outcomeRotation = Quaternion.Euler(OutcomePitch, 0f, 0f);
            Vector3 outcomeFit = CameraShotFraming.Fit(board, outcomeRotation, FieldOfView, aspect, safe);
            Vector3 outcomePivot = CameraOrbitPose.FromTransform(outcomeFit, outcomeRotation, FieldOfView, 0f, 12f).Pivot;
            var specs = new[]
            {
                new ShotSpec
                {
                    Name = "Plano_Mesa", Field = "tableShot", BlendIn = TableBlend, Gizmo = new Color(1f, 0.8f, 0.3f),
                    Rotation = tableRotation, Position = CameraShotFraming.Fit(board, tableRotation, FieldOfView, aspect, safe)
                },
                Spec("Plano_Tactico", "tacticalShot", TacticalBlend, new Color(0.45f, 0.9f, 1f), TacticalPitch, board, safe),
                Spec("Plano_Jefe", "bossShot", BossBlend, new Color(1f, 0.35f, 0.35f), BossPitch, aroundBoss, safe),
                new ShotSpec
                {
                    Name = "Plano_Final", Field = "outcomeShot", BlendIn = OutcomeBlend, Gizmo = new Color(0.8f, 0.6f, 1f),
                    Rotation = outcomeRotation, Position = outcomePivot + (outcomeFit - outcomePivot) * OutcomePullBack
                },
            };

            Scene scene = main.gameObject.scene;
            GameObject root = FindRoot(scene);
            if (root == null)
            {
                root = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                Undo.RegisterCreatedObjectUndo(root, "Crear director de cámara");
            }
            CombatCameraDirector director = root.GetComponent<CombatCameraDirector>();
            if (director == null) director = Undo.AddComponent<CombatCameraDirector>(root);

            var serialized = new SerializedObject(director);
            if (serialized.FindProperty("targetCamera").objectReferenceValue == null)
                serialized.FindProperty("targetCamera").objectReferenceValue = main;
            if (serialized.FindProperty("controller").objectReferenceValue == null)
                serialized.FindProperty("controller").objectReferenceValue = Object.FindAnyObjectByType<CombatController>(FindObjectsInactive.Include);
            int created = 0, updated = 0;
            foreach (ShotSpec spec in specs)
            {
                SerializedProperty field = serialized.FindProperty(spec.Field);
                CombatCameraShot shot = field.objectReferenceValue as CombatCameraShot;
                if (shot == null)
                {
                    Transform child = root.transform.Find(spec.Name);
                    shot = child != null ? child.GetComponent<CombatCameraShot>() : null;
                }
                if (shot == null)
                {
                    var go = new GameObject(spec.Name);
                    Undo.RegisterCreatedObjectUndo(go, "Crear plano de cámara");
                    Undo.SetTransformParent(go.transform, root.transform, "Crear plano de cámara");
                    shot = Undo.AddComponent<CombatCameraShot>(go);
                    Configure(shot, spec.BlendIn, spec.Gizmo);
                    Place(shot.transform, spec.Position, spec.Rotation);
                    created++;
                }
                else if (recalculate)
                {
                    Place(shot.transform, spec.Position, spec.Rotation);
                    Configure(shot, spec.BlendIn, spec.Gizmo, true);
                    updated++;
                }
                field.objectReferenceValue = shot;
            }
            serialized.ApplyModifiedProperties();

            bool focusChanged = EnsureCardFocus(recalculate, footprint, safe, aspect);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[CameraShotBuilder] Planos creados: {created}, recalculados: {updated}, PlanoFoco de Carta.prefab {(focusChanged ? "escrita" : "sin cambios")}. " +
                      "Guarda la escena para conservarlos; muévelos a mano cuando quieras.");
            return true;
        }

        private static ShotSpec Spec(string name, string field, float blendIn, Color gizmo, float pitch, List<Vector3> points, Rect safe)
        {
            Quaternion rotation = Quaternion.Euler(pitch, 0f, 0f);
            return new ShotSpec
            {
                Name = name, Field = field, BlendIn = blendIn, Gizmo = gizmo, Rotation = rotation,
                Position = CameraShotFraming.Fit(points, rotation, FieldOfView, CameraShotFraming.Aspect, safe)
            };
        }

        /// <summary>
        /// The close shot every hero card carries: a child of Carta.prefab framing the card centred with
        /// its neighbours on every side (a 3 × 3 block of slots with their plates). Relative to the card,
        /// so it follows the card to whatever slot it stands on.
        /// </summary>
        private static bool EnsureCardFocus(bool recalculate, List<Vector3> footprint, Rect safe, float aspect)
        {
            var neighbourhood = new List<Vector3>();
            float step = BoardGridBuilder.Pitch;
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                Vector3 centre = new Vector3(x * step, 0f, z * step);
                const float half = 0.4f;
                neighbourhood.Add(centre + new Vector3(-half, 0.06f, -half));
                neighbourhood.Add(centre + new Vector3(half, 0.06f, -half));
                neighbourhood.Add(centre + new Vector3(-half, 0.06f, half));
                neighbourhood.Add(centre + new Vector3(half, 0.06f, half));
                CameraShotFraming.AddOffsets(neighbourhood, centre, footprint);
            }
            Quaternion rotation = Quaternion.Euler(FocusPitch, 0f, 0f);
            Vector3 position = CameraShotFraming.Fit(neighbourhood, rotation, FieldOfView, aspect, safe);

            GameObject contents = PrefabUtility.LoadPrefabContents(CardPrefabPath);
            try
            {
                CombatCameraShot shot = contents.GetComponentInChildren<CombatCameraShot>(true);
                if (shot != null && !recalculate) return false;
                if (shot == null)
                {
                    var go = new GameObject(FocusName);
                    go.transform.SetParent(contents.transform, false);
                    shot = go.AddComponent<CombatCameraShot>();
                    Configure(shot, FocusBlend, new Color(0.55f, 1f, 0.55f));
                }
                else Configure(shot, FocusBlend, new Color(0.55f, 1f, 0.55f));
                shot.transform.localPosition = Quaternion.Inverse(contents.transform.rotation) * position;
                shot.transform.localRotation = Quaternion.Inverse(contents.transform.rotation) * rotation;
                PrefabUtility.SaveAsPrefabAsset(contents, CardPrefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void Configure(CombatCameraShot shot, float blendIn, Color gizmo, bool withUndo = false)
        {
            var serialized = new SerializedObject(shot);
            serialized.FindProperty("fieldOfView").floatValue = FieldOfView;
            serialized.FindProperty("blendIn").floatValue = blendIn;
            serialized.FindProperty("gizmoColor").colorValue = gizmo;
            if (withUndo) serialized.ApplyModifiedProperties();
            else serialized.ApplyModifiedPropertiesWithoutUndo();
        }



        private static void Place(Transform shot, Vector3 position, Quaternion rotation)
        {
            Undo.RecordObject(shot, "Encuadrar plano de cámara");
            shot.SetPositionAndRotation(position, rotation);
        }

        private static GameObject FindRoot(Scene scene)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == RootName || go.GetComponent<CombatCameraDirector>() != null) return go;
            return null;
        }

        private static void AddCanvasCorners(List<Vector3> points, GameObject root)
        {
            var corners = new Vector3[4];
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.GetComponent<Canvas>() == null) continue;
                rect.GetWorldCorners(corners);
                points.AddRange(corners);
            }
        }
    }
}
