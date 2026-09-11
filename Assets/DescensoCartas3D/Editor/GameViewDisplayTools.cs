using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DescensoCartas3D.EditorTools
{
    [InitializeOnLoad]
    public static class GameViewDisplayTools
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string FitKey = "Descenso.GameView.Fit1080p";
        private static EditorWindow _fittedView;
        private static Rect _lastPosition;

        static GameViewDisplayTools()
        {
            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool(FitKey, false)) return;
                Type type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                if (type == null) return;
                foreach (UnityEngine.Object view in Resources.FindObjectsOfTypeAll(type))
                {
                    TrackFit((EditorWindow)view);
                    break;
                }
            };
        }

        [MenuItem("Tools/Descenso al Infierno/Pantalla/Game a 1080p maximizado _F11")]
        public static void ToggleMaximizedPreview()
        {
            EditorWindow view = Prepare1080p();
            if (view == null) return;
            view.maximized = !view.maximized;
            view.Focus();
        }

        [MenuItem("Tools/Descenso al Infierno/Pantalla/Preparar Game a 1080p al jugar")]
        public static void PreparePreview()
        {
            Prepare1080p();
        }

        public static EditorWindow Prepare1080p()
        {
            // Game View sizing is an Editor API, independent of the standalone Screen settings.
            // Use the existing view so previewing never creates a second rendering window.
            Type type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            MethodInfo setResolution = type?.GetMethod("SetCustomResolution", Members);
            PropertyInfo playBehavior = type?.GetProperty("enterPlayModeBehavior", Members);
            if (setResolution == null || playBehavior == null)
            {
                Debug.LogWarning("No se pudo configurar Game automáticamente en esta versión de Unity. "
                    + "Selecciona Full HD (1920x1080) y Play Maximized en la pestaña Game.");
                return null;
            }
            EditorWindow view = EditorWindow.GetWindow(type);
            setResolution.Invoke(view, new object[] {
                new Vector2(GameDisplaySettings.RenderWidth, GameDisplaySettings.RenderHeight), "Descenso Full HD" });
            playBehavior.SetValue(view, Enum.Parse(playBehavior.PropertyType, "PlayMaximized"));
            SessionState.SetBool(FitKey, true);
            TrackFit(view);
            view.Focus();
            return view;
        }

        private static void TrackFit(EditorWindow view)
        {
            _fittedView = view;
            _lastPosition = default;
            EditorApplication.update -= FitOnResize;
            EditorApplication.update += FitOnResize;
        }

        private static void FitOnResize()
        {
            if (_fittedView == null)
            {
                EditorApplication.update -= FitOnResize;
                return;
            }
            if (_fittedView.position == _lastPosition) return;
            _lastPosition = _fittedView.position;
            FitToView(_fittedView);
        }

        public static void FitToView(EditorWindow view)
        {
            Type type = view.GetType();
            var sizeProperty = type.GetProperty("targetRenderSize", Members);
            var rectProperty = type.GetProperty("viewInWindow", Members);
            var fitMethod = type.GetMethod("ScaleThatFitsTargetInView", Members);
            object zoom = type.GetField("m_ZoomArea", Members)?.GetValue(view);
            var setTransform = zoom?.GetType().GetMethod("SetTransform", Members, null,
                new[] { typeof(Vector2), typeof(Vector2) }, null);
            if (sizeProperty == null || rectProperty == null || fitMethod == null || setTransform == null) return;
            Vector2 size = (Vector2)sizeProperty.GetValue(view);
            // Respect a different resolution selected manually after using this tool.
            if (size != new Vector2(1920, 1080)) return;
            Rect rect = (Rect)rectProperty.GetValue(view);
            float scale = (float)fitMethod.Invoke(view, new object[] { size, rect.size });
            // Unity's default zoom rounds enlargement down to whole numbers. Fit precisely instead.
            setTransform.Invoke(zoom, new object[] { Vector2.zero, Vector2.one * scale });
            view.Repaint();
        }
    }
}
