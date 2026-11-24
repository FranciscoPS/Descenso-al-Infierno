using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEngine;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Inspector of a camera shot: a 16:9 preview rendered through the scene's Main Camera (same sky,
    /// ink outline and grading as the game) with the HUD bands shaded, refreshed while you move the
    /// shot, plus two shortcuts to look through it from the Scene view or to drop it where the Scene
    /// view camera is. Rendering for the preview moves the Main Camera for an instant and puts it back.
    /// </summary>
    [CustomEditor(typeof(CombatCameraShot))]
    public sealed class CombatCameraShotEditor : Editor
    {
        private const int PreviewWidth = 640;
        private static bool _showPreview = true;
        private RenderTexture _preview;
        private Vector3 _lastPosition;
        private Quaternion _lastRotation;
        private float _lastFov;
        private bool _dirty = true;

        public override void OnInspectorGUI()
        {
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck()) _dirty = true;
            var shot = (CombatCameraShot)target;

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Mirar por este plano", "Coloca la cámara de la Scene view en este plano.")))
                    SceneView.lastActiveSceneView?.AlignViewToObject(shot.transform);
                if (GUILayout.Button(new GUIContent("Copiar pose de la Scene view", "Mueve este plano a donde está la cámara de la Scene view (con Undo).")))
                    CopyFromSceneView(shot);
            }

            _showPreview = EditorGUILayout.Foldout(_showPreview, "Vista previa 16:9 (bandas oscuras = HUD)", true);
            if (!_showPreview) return;
            Camera main = MainCameraOf(shot);
            if (main == null)
            {
                EditorGUILayout.HelpBox("La vista previa usa la Main Camera de la escena. Dentro del prefab no hay: " +
                                        "selecciona la PlanoFoco de una carta en la escena (se ve desde donde esté esa carta).", MessageType.Info);
                return;
            }
            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox("En Play la cámara la mueve el director; la vista previa se pausa.", MessageType.None);
                return;
            }

            Transform pose = shot.transform;
            if (_dirty || _preview == null || pose.position != _lastPosition || pose.rotation != _lastRotation
                || !Mathf.Approximately(shot.FieldOfView, _lastFov))
                Render(main, shot);

            Rect rect = GUILayoutUtility.GetAspectRect(CombatCameraShot.ReferenceWidth / CombatCameraShot.ReferenceHeight);
            if (_preview != null) GUI.DrawTexture(rect, _preview, ScaleMode.StretchToFill, false);
            float top = rect.height * CombatCameraShot.TopReservePx / CombatCameraShot.ReferenceHeight;
            float bottom = rect.height * CombatCameraShot.BottomReservePx / CombatCameraShot.ReferenceHeight;
            var shade = new Color(0f, 0f, 0f, 0.45f);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, top), shade);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - bottom, rect.width, bottom), shade);
            if (GUILayout.Button("Actualizar vista previa")) _dirty = true;
        }

        private void OnDisable()
        {
            if (_preview == null) return;
            _preview.Release();
            DestroyImmediate(_preview);
            _preview = null;
        }

        private static Camera MainCameraOf(CombatCameraShot shot)
        {
            if (EditorUtility.IsPersistent(shot)) return null;
            Camera main = Camera.main;
            return main != null && main.gameObject.scene == shot.gameObject.scene ? main : null;
        }

        private void Render(Camera camera, CombatCameraShot shot)
        {
            _dirty = false;
            Transform pose = shot.transform;
            _lastPosition = pose.position;
            _lastRotation = pose.rotation;
            _lastFov = shot.FieldOfView;
            int height = Mathf.RoundToInt(PreviewWidth * CombatCameraShot.ReferenceHeight / CombatCameraShot.ReferenceWidth);
            if (_preview == null) _preview = new RenderTexture(PreviewWidth, height, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };

            Transform cameraTransform = camera.transform;
            Vector3 position = cameraTransform.position;
            Quaternion rotation = cameraTransform.rotation;
            float fov = camera.fieldOfView;
            RenderTexture previous = camera.targetTexture;
            try
            {
                cameraTransform.SetPositionAndRotation(pose.position, pose.rotation);
                camera.fieldOfView = shot.FieldOfView;
                camera.targetTexture = _preview;
                camera.Render();
            }
            finally
            {
                camera.targetTexture = previous;
                cameraTransform.SetPositionAndRotation(position, rotation);
                camera.fieldOfView = fov;
            }
        }

        private static void CopyFromSceneView(CombatCameraShot shot)
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null || view.camera == null) return;
            Undo.RecordObject(shot.transform, "Copiar pose de la Scene view");
            shot.transform.SetPositionAndRotation(view.camera.transform.position, view.camera.transform.rotation);
        }
    }
}
