using System;
using UnityEditor;
using UnityEngine;

namespace DescensoCartas3D.EditorTools
{
    public static class PerformanceValidation
    {
        private const string DiagnosticsKey = "Descenso.PerformanceDiagnostics";
        private const string DiagnosticsMenu = "Tools/Descenso al Infierno/Rendimiento/Registrar diagnóstico al iniciar Play";

        [MenuItem(DiagnosticsMenu)]
        private static void ToggleDiagnostics()
        {
            EditorPrefs.SetBool(DiagnosticsKey, !EditorPrefs.GetBool(DiagnosticsKey, false));
            Debug.Log("[DESCENSO_PERF] Diagnóstico " + (EditorPrefs.GetBool(DiagnosticsKey) ? "activado" : "desactivado")
                      + " para el próximo Play. Las muestras se guardan en Editor.log.");
        }

        [MenuItem(DiagnosticsMenu, true)]
        private static bool ValidateDiagnosticsMenu()
        {
            Menu.SetChecked(DiagnosticsMenu, EditorPrefs.GetBool(DiagnosticsKey, false));
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        [MenuItem("Tools/Descenso al Infierno/Rendimiento/Validar límites de FPS y resolución")]
        public static void Run()
        {
            foreach (double refresh in new[] { 0d, 59.94d, 60d, 75d, 90d, 120d, 144d, 165d, 239.97d, 360d })
            foreach (int target in new[] { 15, 30, 60 })
            {
                Require(GamePerformancePolicy.VSyncDivisor(refresh, target, true) == 0,
                    "El Editor y el fallback siempre deben usar el límite por software.");
                int divisor = GamePerformancePolicy.VSyncDivisor(refresh, target, false);
                Require(divisor >= 0 && divisor <= 4, "Divisor VSync inválido.");
                Require(divisor == 0 || Math.Abs(refresh / divisor - target) <= 0.5d,
                    "VSync no debe exceder el presupuesto en monitores de alta frecuencia.");
            }
            Require(GamePerformancePolicy.VSyncDivisor(120, 60, false) == 2, "120 Hz debe sincronizar a 60.");
            Require(GamePerformancePolicy.VSyncDivisor(120, 30, false) == 4, "120 Hz debe sincronizar a 30.");
            Require(GamePerformancePolicy.VSyncDivisor(144, 60, false) == 0, "144 Hz requiere fallback a 60.");
            foreach (Vector2Int original in new[] { new Vector2Int(1600, 900), new Vector2Int(1920, 1080),
                         new Vector2Int(3024, 1964), new Vector2Int(3456, 2234), new Vector2Int(3840, 2160),
                         new Vector2Int(5120, 1440), new Vector2Int(1080, 1920) })
            {
                Vector2Int size = GamePerformancePolicy.FitResolution(original.x, original.y);
                Require(size.x > 0 && size.y > 0 && size.x <= 1920 && size.y <= 1080, "Resolución fuera del presupuesto.");
                Require(size.x <= original.x && size.y <= original.y, "No se debe aumentar la resolución.");
                Require(Math.Abs((double)size.x / size.y - (double)original.x / original.y) < 0.005,
                    "La resolución debe conservar la proporción.");
            }
            Require(GamePerformancePolicy.FitResolution(0, 0) == Vector2Int.zero, "Pantalla aún no inicializada.");
            Require(GameDisplaySettings.RenderWidth == 1920 && GameDisplaySettings.RenderHeight == 1080,
                "El render de pantalla completa debe ser Full HD fijo.");
            Require(!GameDisplaySettings.RequestsWindow(Array.Empty<string>())
                    && !GameDisplaySettings.RequestsWindow(new[] { "-screen-fullscreen", "1" })
                    && !GameDisplaySettings.RequestsWindow(new[] { "-screen-fullscreen" })
                    && GameDisplaySettings.RequestsWindow(new[] { "-screen-fullscreen", "0" }),
                "Arranque a pantalla completa salvo petición explícita de ventana.");
            Debug.Log("[PerformanceValidation] PASS: Editor, 15/30/60 FPS, 10 frecuencias y 7 resoluciones.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
