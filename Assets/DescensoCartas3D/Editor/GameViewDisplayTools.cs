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
#if UNITY_EDITOR_OSX
        private static bool _vSyncWarningLogged;
#endif

        static GameViewDisplayTools()
        {
#if UNITY_EDITOR_OSX
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.delayCall += EnableMacGameViewVSync;
#endif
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
#if UNITY_EDITOR_OSX
            EnableMacGameViewVSync(view);
#endif
            SessionState.SetBool(FitKey, true);
            TrackFit(view);
            view.Focus();
            return view;
        }

#if UNITY_EDITOR_OSX
        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                EnableMacGameViewVSync();
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            // Unity also configures the HostView when entering Play. Apply after that,
            // including when domain reload is disabled or Game opens on entering Play.
            EditorApplication.delayCall -= EnableMacGameViewVSync;
            EditorApplication.delayCall += EnableMacGameViewVSync;
        }

        private static void EnableMacGameViewVSync()
        {
            if (Application.isBatchMode) return;
            Type type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (type == null) return;
            // Reuse existing views and preserve their resolution, layout and focus.
            foreach (UnityEngine.Object view in Resources.FindObjectsOfTypeAll(type))
                EnableMacGameViewVSync((EditorWindow)view);
        }

        private static void EnableMacGameViewVSync(EditorWindow view)
        {
            if (Application.isBatchMode || view == null) return;
            try
            {
                PropertyInfo vSync = view.GetType().GetProperty("vSyncEnabled", Members);
                if (vSync == null || vSync.PropertyType != typeof(bool) || !vSync.CanRead || !vSync.CanWrite)
                    throw new MissingMemberException("UnityEditor.GameView.vSyncEnabled");
                // The property setter updates native presentation as well as the saved flag.
                // Keep the runtime's separate 60/30/15 FPS governor in place.
                if (!(bool)vSync.GetValue(view)) vSync.SetValue(view, true);
            }
            catch (Exception exception)
            {
                if (_vSyncWarningLogged) return;
                _vSyncWarningLogged = true;
                Debug.LogWarning("No se pudo activar VSync de Game View automáticamente en Mac. "
                    + "Activa 'VSync (Game view only)' en el selector de resolución de Game. "
                    + exception.GetBaseException().Message);
            }
        }
#endif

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
