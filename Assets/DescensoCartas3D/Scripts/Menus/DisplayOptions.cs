using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DescensoCartas3D.Menus
{
    /// <summary>Una resolución que se puede elegir en Opciones.</summary>
    public readonly struct ResolutionChoice : IEquatable<ResolutionChoice>
    {
        public readonly int Width;
        public readonly int Height;
        /// <summary>La del monitor. Se guarda como "nativa", no como un tamaño, para servir en otra pantalla.</summary>
        public readonly bool IsNative;

        public ResolutionChoice(int width, int height, bool isNative)
        {
            Width = width;
            Height = height;
            IsNative = isNative;
        }

        public Vector2Int Size => new Vector2Int(Width, Height);

        public bool Equals(ResolutionChoice other) => Width == other.Width && Height == other.Height && IsNative == other.IsNative;
        public override bool Equals(object obj) => obj is ResolutionChoice other && Equals(other);
        public override int GetHashCode() => (Width * 397) ^ Height ^ (IsNative ? 1 << 30 : 0);
        public override string ToString() => DisplayOptions.SizeLabel(Width, Height) + (IsNative ? " (nativa)" : string.Empty);
    }

    /// <summary>En qué momento está el juego, para elegir los FPS.</summary>
    public enum PacingState
    {
        /// <summary>Algo se mueve o el jugador acaba de tocar el ratón o el teclado.</summary>
        Active,
        /// <summary>La mesa está quieta.</summary>
        Idle,
        /// <summary>La ventana no tiene el foco o la aplicación está pausada.</summary>
        Background
    }

    /// <summary>Cómo se limitan los FPS en un momento dado.</summary>
    public readonly struct FramePacingPlan : IEquatable<FramePacingPlan>
    {
        /// <summary>Valor para <c>QualitySettings.vSyncCount</c> (0 = sin VSync).</summary>
        public readonly int VSyncCount;
        /// <summary>Valor para <c>Application.targetFrameRate</c> (-1 = sin límite). Con VSync queda como respaldo.</summary>
        public readonly int TargetFrameRate;
        /// <summary>FPS que se esperan (0 = sin tope conocido). Es la referencia de color del contador.</summary>
        public readonly int ExpectedFps;

        public FramePacingPlan(int vSyncCount, int targetFrameRate, int expectedFps)
        {
            VSyncCount = vSyncCount;
            TargetFrameRate = targetFrameRate;
            ExpectedFps = expectedFps;
        }

        public bool Equals(FramePacingPlan other) => VSyncCount == other.VSyncCount && TargetFrameRate == other.TargetFrameRate && ExpectedFps == other.ExpectedFps;
        public override bool Equals(object obj) => obj is FramePacingPlan other && Equals(other);
        public override int GetHashCode() => (VSyncCount * 397) ^ (TargetFrameRate * 31) ^ ExpectedFps;
        public override string ToString() => $"vSync={VSyncCount}, target={TargetFrameRate}, esperado={ExpectedFps}";
    }

    /// <summary>
    /// Reglas puras de Opciones (sin tocar la pantalla): qué resoluciones ofrecer y cómo se llaman, qué límites de FPS
    /// ofrecer, qué tamaño de render corresponde a unas opciones y cómo se limitan los FPS en cada momento.
    /// Probadas en EditMode (<c>DisplayOptionsTests</c>).
    /// </summary>
    public static class DisplayOptions
    {
        /// <summary>Por debajo de esto la mesa y la UI no caben: esos modos no se ofrecen.</summary>
        public const int MinWidth = 1024;
        public const int MinHeight = 600;

        /// <summary>Límites de FPS que siempre se ofrecen (más la frecuencia del monitor y "Sin límite").</summary>
        public static readonly int[] StandardFpsLimits = { 30, 60, 90, 120, 144, 165, 240 };

        // ------------------------------------------------------------ resolución
        /// <summary>
        /// La lista del selector: primero la nativa; después el resto sin repetir (los modos que solo cambian la
        /// frecuencia son el mismo tamaño), de más alto a más bajo y, a igual alto, de más ancho a más estrecho.
        /// Se descartan los más pequeños que <see cref="MinWidth"/> × <see cref="MinHeight"/> y los que no caben en el
        /// monitor. 1920 × 1080 (la resolución por defecto) se ofrece siempre que quepa.
        /// </summary>
        public static List<ResolutionChoice> BuildResolutionChoices(IEnumerable<Vector2Int> available, Vector2Int native)
        {
            var result = new List<ResolutionChoice>();
            bool hasNative = native.x > 0 && native.y > 0;
            var seen = new HashSet<long>();
            if (hasNative)
            {
                result.Add(new ResolutionChoice(native.x, native.y, true));
                seen.Add(Key(native.x, native.y));
            }

            var others = new List<Vector2Int>();
            void Consider(Vector2Int size)
            {
                if (size.x < MinWidth || size.y < MinHeight) return;
                if (hasNative && (size.x > native.x || size.y > native.y)) return;
                if (!seen.Add(Key(size.x, size.y))) return;
                others.Add(size);
            }

            if (available != null)
                foreach (Vector2Int size in available) Consider(size);
            Consider(new Vector2Int(GameSettingsData.DefaultWidth, GameSettingsData.DefaultHeight));

            others.Sort((a, b) => a.y != b.y ? b.y.CompareTo(a.y) : b.x.CompareTo(a.x));
            foreach (Vector2Int size in others) result.Add(new ResolutionChoice(size.x, size.y, false));
            return result;
        }

        /// <summary>
        /// Qué entrada de la lista corresponde a las opciones: la nativa si se eligió "nativa"; si no, la del mismo
        /// tamaño (también la nativa, si mide lo mismo); si el tamaño guardado no está, 1920 × 1080; y si tampoco, la
        /// primera. -1 si la lista está vacía.
        /// </summary>
        public static int IndexOf(IReadOnlyList<ResolutionChoice> choices, GameSettingsData settings)
        {
            if (choices == null || choices.Count == 0) return -1;
            if (settings.nativeResolution)
                for (int i = 0; i < choices.Count; i++)
                    if (choices[i].IsNative) return i;
            for (int i = 0; i < choices.Count; i++)
                if (choices[i].Width == settings.width && choices[i].Height == settings.height) return i;
            for (int i = 0; i < choices.Count; i++)
                if (choices[i].Width == GameSettingsData.DefaultWidth && choices[i].Height == GameSettingsData.DefaultHeight) return i;
            return 0;
        }

        /// <summary>Las opciones con la resolución elegida.</summary>
        public static GameSettingsData WithResolution(GameSettingsData settings, ResolutionChoice choice)
        {
            settings.nativeResolution = choice.IsNative;
            settings.width = choice.Width;
            settings.height = choice.Height;
            return settings;
        }

        /// <summary>
        /// El tamaño de render que piden unas opciones en un monitor de tamaño <paramref name="native"/>:
        /// <list type="bullet">
        /// <item>pantalla completa y "nativa": la del monitor;</item>
        /// <item>ventana y "nativa": una ventana de 1920 × 1080 (una ventana del tamaño del monitor no cabe con su barra);</item>
        /// <item>un tamaño elegido: ese tamaño.</item>
        /// </list>
        /// Nunca más grande que el monitor: a pantalla completa se queda en la nativa; en ventana, se reduce
        /// conservando la proporción.
        /// </summary>
        public static Vector2Int TargetSize(GameSettingsData settings, Vector2Int native)
        {
            settings = settings.Sanitized();
            bool knowsNative = native.x > 0 && native.y > 0;
            if (settings.fullscreen && settings.nativeResolution && knowsNative) return native;

            Vector2Int size = settings.nativeResolution
                ? new Vector2Int(GameSettingsData.DefaultWidth, GameSettingsData.DefaultHeight)
                : new Vector2Int(settings.width, settings.height);
            if (!knowsNative || (size.x <= native.x && size.y <= native.y)) return size;
            if (settings.fullscreen) return native;
            float scale = Mathf.Min(native.x / (float)size.x, native.y / (float)size.y);
            return new Vector2Int(Mathf.Max(1, Mathf.FloorToInt(size.x * scale)), Mathf.Max(1, Mathf.FloorToInt(size.y * scale)));
        }

        /// <summary>"3440 × 1440".</summary>
        public static string SizeLabel(int width, int height) => width + " × " + height;

        private static readonly (float ratio, float tolerance, string label)[] Aspects =
        {
            (32f / 9f, 0.10f, "32:9"),
            (2.37f, 0.08f, "21:9"),     // 2560 × 1080 (2,370), 3440 × 1440 (2,389), 3840 × 1600 (2,4)
            (16f / 9f, 0.02f, "16:9"),
            (16f / 10f, 0.02f, "16:10"),
            (3f / 2f, 0.02f, "3:2"),
            (4f / 3f, 0.02f, "4:3"),
            (5f / 4f, 0.02f, "5:4")
        };

        /// <summary>El nombre comercial de la proporción ("16:9", "21:9", "32:9"…); vacío si no es una conocida.</summary>
        public static string AspectLabel(int width, int height)
        {
            if (width <= 0 || height <= 0) return string.Empty;
            float ratio = width / (float)height;
            string best = string.Empty;
            float bestDistance = float.MaxValue;
            foreach ((float target, float tolerance, string label) in Aspects)
            {
                float distance = Mathf.Abs(ratio - target);
                if (distance > tolerance || distance >= bestDistance) continue;
                best = label;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>La línea pequeña bajo la resolución: "Nativa · 21:9", "16:9" o "Nativa".</summary>
        public static string ResolutionDetail(ResolutionChoice choice)
        {
            string aspect = AspectLabel(choice.Width, choice.Height);
            if (!choice.IsNative) return aspect;
            return string.IsNullOrEmpty(aspect) ? "Nativa" : "Nativa · " + aspect;
        }

        private static long Key(int width, int height) => ((long)width << 32) | (uint)height;

        // ------------------------------------------------------------------- FPS
        /// <summary>La frecuencia del monitor en FPS enteros (59,94 → 60); 0 si no se conoce.</summary>
        public static int MonitorFps(double refreshRate)
        {
            if (double.IsNaN(refreshRate) || double.IsInfinity(refreshRate) || refreshRate < 24d) return 0;
            return (int)Math.Round(Math.Min(refreshRate, GameSettingsData.MaxFpsLimit));
        }

        /// <summary>Los límites del selector: los estándar más la frecuencia del monitor, de menor a mayor, y "Sin límite" (0) al final.</summary>
        public static List<int> BuildFpsChoices(double refreshRate)
        {
            var list = new List<int>(StandardFpsLimits);
            int monitor = MonitorFps(refreshRate);
            if (monitor > 0 && !list.Contains(monitor)) list.Add(monitor);
            list.Sort();
            list.Add(0);
            return list;
        }

        /// <summary>La entrada del límite guardado; si no está, la más cercana (0 solo coincide con "Sin límite").</summary>
        public static int IndexOfFps(IReadOnlyList<int> choices, int limit)
        {
            if (choices == null || choices.Count == 0) return -1;
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i] == limit) return i;
                if (limit <= 0 || choices[i] <= 0) continue;
                int distance = Math.Abs(choices[i] - limit);
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best >= 0 ? best : 0;
        }

        /// <summary>"60" o "Sin límite".</summary>
        public static string FpsLabel(int fps) => fps > 0 ? fps.ToString(CultureInfo.InvariantCulture) : "Sin límite";

        /// <summary>
        /// Cuántos FPS y con qué mecanismo, según las opciones y el momento:
        /// <list type="bullet">
        /// <item><b>Activo:</b> con VSync, la frecuencia del monitor (<c>vSyncCount</c> 1); sin VSync, el límite elegido
        /// por software (0 = sin límite).</item>
        /// <item><b>Reposo:</b> con "Ahorro en reposo", 30 FPS (o menos si el límite es menor); sin él, como activo.</item>
        /// <item><b>Segundo plano:</b> 15 FPS.</item>
        /// </list>
        /// En el editor el VSync de calidad no limita la vista Game, así que ahí se ignora y manda el límite. Si el
        /// controlador ignoró el VSync (<paramref name="vSyncUnreliable"/>), se limita por software a la frecuencia del
        /// monitor. Al bajar de ritmo con VSync se usa un divisor de la frecuencia cuando da justo el objetivo; si no, software.
        /// </summary>
        public static FramePacingPlan Plan(GameSettingsData settings, PacingState state, double refreshRate, bool editor, bool vSyncUnreliable)
        {
            settings = settings.Sanitized();
            int monitor = MonitorFps(refreshRate);
            bool vSyncWanted = settings.vSync && !editor;
            bool hardware = vSyncWanted && !vSyncUnreliable;
            int active = vSyncWanted ? (monitor > 0 ? monitor : GameSettingsData.DefaultFpsLimit) : settings.fpsLimit;

            int expected;
            switch (state)
            {
                case PacingState.Background:
                    expected = GamePerformancePolicy.BackgroundFps;
                    break;
                case PacingState.Idle when settings.idleSaver:
                    expected = active > 0 ? Math.Min(GamePerformancePolicy.IdleFps, active) : GamePerformancePolicy.IdleFps;
                    break;
                default:
                    expected = active;
                    break;
            }
            if (active > 0 && expected > active) expected = active;

            int vSyncCount = 0;
            if (hardware && expected > 0)
                vSyncCount = expected == active ? 1 : GamePerformancePolicy.VSyncDivisor(refreshRate, expected, false);
            return new FramePacingPlan(vSyncCount, expected > 0 ? expected : -1, expected);
        }
    }
}
