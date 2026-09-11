using System;
using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>Desktop presentation size is independent of the display's native pixel count.</summary>
    public static class GameDisplaySettings
    {
        public const int RenderWidth = 1920;
        public const int RenderHeight = 1080;
        private static bool _nativeResolution;

        internal static void ConfigureStartup()
        {
            if (Application.isEditor || !IsDesktop) return;
            string[] arguments = Environment.GetCommandLineArgs();
            _nativeResolution = Array.Exists(arguments, argument => argument == "-descenso-native-resolution");
            // Default explicitly overrides a window mode remembered by an older Player.
            // Keep Unity's explicit command-line window option useful for automated captures.
            SetFullscreen(!RequestsWindow(arguments));
        }

        public static bool RequestsWindow(string[] arguments)
        {
            if (arguments == null) return false;
            for (int i = 0; i + 1 < arguments.Length; i++)
                if (arguments[i] == "-screen-fullscreen" && arguments[i + 1] == "0") return true;
            return false;
        }

        private static bool IsDesktop => Application.platform == RuntimePlatform.WindowsPlayer
                                         || Application.platform == RuntimePlatform.OSXPlayer
                                         || Application.platform == RuntimePlatform.LinuxPlayer;

        public static void ToggleFullscreen()
        {
            SetFullscreen(!Screen.fullScreen);
        }

        public static void SetFullscreen(bool fullscreen)
        {
            if (Application.isEditor || !IsDesktop) return;
            // currentResolution can report the fullscreen render size instead of the monitor size.
            int width = _nativeResolution && fullscreen ? Display.main.systemWidth : RenderWidth;
            int height = _nativeResolution && fullscreen ? Display.main.systemHeight : RenderHeight;
            if (width <= 0 || height <= 0) { width = RenderWidth; height = RenderHeight; }
            // Borderless covers the monitor; Unity scales the render and adds aspect-ratio bars.
            Screen.SetResolution(width, height, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            PerformanceFrameBudget.RequestFullRate(1f);
        }

        internal static void ApplyResolutionBudget()
        {
            if (Application.isEditor || !IsDesktop || !Application.isFocused || _nativeResolution || !Screen.fullScreen) return;
            if (Screen.width == RenderWidth && Screen.height == RenderHeight
                && Screen.fullScreenMode == FullScreenMode.FullScreenWindow) return;
            SetFullscreen(true);
        }
    }
}
