using System;
using DescensoCartas3D.Menus;
using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// Resolución, modo de ventana y antialiasing según Opciones (<see cref="GameSettings"/>).
    /// Por defecto, la resolución nativa a pantalla completa sin bordes (ultrawide sin bandas). Con un tamaño menor,
    /// Unity escala la imagen al monitor y añade bandas si la proporción difiere.
    /// En el editor la resolución y la ventana no se tocan (las decide la vista Game); el antialiasing sí se aplica.
    /// </summary>
    public static class GameDisplaySettings
    {
        /// <summary>Resolución por defecto (Full HD).</summary>
        public const int RenderWidth = GameSettingsData.DefaultWidth;
        public const int RenderHeight = GameSettingsData.DefaultHeight;
        /// <summary>Intentos seguidos de reponer un tamaño que el sistema no respeta antes de dejar de insistir.</summary>
        private const int MaxEnforceAttempts = 3;

        private static Vector2Int _appliedSize;
        private static FullScreenMode _appliedMode;
        private static bool _hasApplied;
        private static int _enforceAttempts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _hasApplied = false;
            _enforceAttempts = 0;
        }

        internal static void ConfigureStartup()
        {
            GameSettings.EnsureLoaded();
            string[] arguments = Environment.GetCommandLineArgs();
            GameSettingsData settings = GameSettings.Current;
            bool overridden = false;
            // Banderas de prueba: valen para esta sesión y no se guardan.
            if (RequestsNativeResolution(arguments) && !settings.nativeResolution)
            {
                settings.nativeResolution = true;
                overridden = true;
            }
            if (RequestsWindow(arguments) && settings.fullscreen)
            {
                settings.fullscreen = false;
                overridden = true;
            }
            if (overridden) GameSettings.SetForSession(settings);
            GameSettings.Changed -= OnSettingsChanged;
            GameSettings.Changed += OnSettingsChanged;
            ApplyAntiAliasing(GameSettings.Current);
            // Unity recuerda el último modo de ventana; se aplica explícitamente lo elegido en Opciones.
            Apply(GameSettings.Current, true);
        }

        /// <summary>
        /// MSAA elegido en Opciones (<c>QualitySettings.antiAliasing</c>: 0, 2, 4 u 8 muestras). También en el editor,
        /// donde la vista Game lo respeta. Solo alisa lo que dibujan las cámaras con <c>Allow MSAA</c> marcado en la
        /// escena (la cámara principal de MesaAuto y la del fondo del menú).
        /// </summary>
        internal static void ApplyAntiAliasing(GameSettingsData settings)
        {
            int samples = GameSettingsData.SnapAntiAliasing(settings.antiAliasing);
            if (QualitySettings.antiAliasing != samples) QualitySettings.antiAliasing = samples;
        }

        /// <summary><c>-screen-fullscreen 0</c>: arrancar en ventana (útil para capturas automáticas).</summary>
        public static bool RequestsWindow(string[] arguments)
        {
            if (arguments == null) return false;
            for (int i = 0; i + 1 < arguments.Length; i++)
                if (arguments[i] == "-screen-fullscreen" && arguments[i + 1] == "0") return true;
            return false;
        }

        /// <summary><c>-descenso-native-resolution</c>: forzar la resolución nativa en esta sesión.</summary>
        public static bool RequestsNativeResolution(string[] arguments)
        {
            return arguments != null && Array.Exists(arguments, argument => argument == "-descenso-native-resolution");
        }

        private static bool IsDesktop => Application.platform == RuntimePlatform.WindowsPlayer
                                         || Application.platform == RuntimePlatform.OSXPlayer
                                         || Application.platform == RuntimePlatform.LinuxPlayer;

        /// <summary>Si la resolución y el modo de ventana se pueden cambiar aquí (no en el editor ni fuera del escritorio).</summary>
        public static bool CanChangeDisplay => !Application.isEditor && IsDesktop;

        /// <summary>
        /// Resolución nativa de la pantalla donde está la ventana. Si la información de la ventana y la del monitor
        /// principal describen la misma pantalla (misma proporción), se usa la mayor de las dos: en macOS una puede
        /// venir en puntos y la otra en píxeles.
        /// </summary>
        public static Vector2Int NativeSize
        {
            get
            {
                var main = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
                DisplayInfo info = Screen.mainWindowDisplayInfo;
                var window = new Vector2Int(info.width, info.height);
                bool mainValid = main.x > 0 && main.y > 0;
                bool windowValid = window.x > 0 && window.y > 0;
                if (!windowValid) return mainValid ? main : new Vector2Int(RenderWidth, RenderHeight);
                if (!mainValid) return window;
                bool sameScreen = Mathf.Abs(main.x / (float)main.y - window.x / (float)window.y) < 0.01f;
                if (!sameScreen) return window;
                return main.x >= window.x ? main : window;
            }
        }

        /// <summary>Alterna pantalla completa y ventana (F11) y lo guarda en Opciones.</summary>
        public static void ToggleFullscreen()
        {
            GameSettingsData settings = GameSettings.Current;
            settings.fullscreen = !settings.fullscreen;
            GameSettings.Set(settings);
        }

        /// <summary>Pasa a pantalla completa o a ventana (lo guarda) y vuelve a aplicar el tamaño aunque no cambie.</summary>
        public static void SetFullscreen(bool fullscreen)
        {
            GameSettingsData settings = GameSettings.Current;
            if (settings.fullscreen == fullscreen)
            {
                Apply(settings, true);
                return;
            }
            settings.fullscreen = fullscreen;
            GameSettings.Set(settings);
        }

        private static void OnSettingsChanged(GameSettingsData settings)
        {
            ApplyAntiAliasing(settings);
            Apply(settings, false);
        }

        private static void Apply(GameSettingsData settings, bool force)
        {
            if (!CanChangeDisplay) return;
            Vector2Int size = DisplayOptions.TargetSize(settings, NativeSize);
            FullScreenMode mode = settings.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (!force && _hasApplied && size == _appliedSize && mode == _appliedMode) return;
            if (!_hasApplied || size != _appliedSize || mode != _appliedMode) _enforceAttempts = 0;
            _hasApplied = true;
            _appliedSize = size;
            _appliedMode = mode;
            // Sin bordes cubre el monitor; Unity escala el render y añade bandas si la proporción difiere.
            Screen.SetResolution(size.x, size.y, mode);
            PerformanceFrameBudget.RequestFullRate(1f);
        }

        /// <summary>
        /// Repone el tamaño elegido si el sistema lo cambió (al volver de otra aplicación, por ejemplo). Solo a
        /// pantalla completa y con un tamaño concreto: la nativa no se vigila (en macOS puede medirse en puntos o en
        /// píxeles) y tras <see cref="MaxEnforceAttempts"/> intentos sin éxito deja de insistir.
        /// </summary>
        internal static void ApplyResolutionBudget()
        {
            if (!CanChangeDisplay || !Application.isFocused || !Screen.fullScreen) return;
            GameSettingsData settings = GameSettings.Current;
            if (!settings.fullscreen || settings.nativeResolution) return;
            Vector2Int size = DisplayOptions.TargetSize(settings, NativeSize);
            if (Screen.width == size.x && Screen.height == size.y && Screen.fullScreenMode == FullScreenMode.FullScreenWindow)
            {
                _enforceAttempts = 0;
                return;
            }
            if (_enforceAttempts >= MaxEnforceAttempts) return;
            _enforceAttempts++;
            int attempts = _enforceAttempts;
            Apply(settings, true);
            _enforceAttempts = attempts;
        }
    }
}
