using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// Lo que el jugador elige en Opciones. Solo valores: <see cref="GameSettings"/> los guarda entre sesiones y avisa
    /// a quien los aplica (<see cref="GameDisplaySettings"/> la pantalla y el antialiasing,
    /// <see cref="FramePacingGovernor"/> los FPS, <see cref="FpsCounter"/> el contador).
    /// </summary>
    [Serializable]
    public struct GameSettingsData : IEquatable<GameSettingsData>
    {
        /// <summary>
        /// Tamaño de respaldo: la ventana cuando se elige "nativa" sin pantalla completa, y el tamaño que se ofrece
        /// siempre en el selector. El arranque por defecto es la nativa (<see cref="Defaults"/>).
        /// </summary>
        public const int DefaultWidth = 1920;
        public const int DefaultHeight = 1080;
        /// <summary>FPS por defecto con VSync apagado: 0 = sin límite.</summary>
        public const int DefaultFpsLimit = 0;
        /// <summary>Frecuencia que se supone cuando el monitor no la informa (VSync y color del contador).</summary>
        public const int AssumedMonitorFps = 60;
        public const int MinFpsLimit = 15;
        public const int MaxFpsLimit = 1000;
        /// <summary>Muestras de MSAA por defecto (4×): las cartas y los bordes de la mesa sin dientes de sierra.</summary>
        public const int DefaultAntiAliasing = 4;
        /// <summary>Valores de MSAA que acepta Unity (<c>QualitySettings.antiAliasing</c>), de menos a más: 0 = desactivado.</summary>
        public static readonly int[] AntiAliasingLevels = { 0, 2, 4, 8 };

        /// <summary>Usar la resolución nativa del monitor. Se resuelve en cada arranque, así sirve en cualquier pantalla.</summary>
        public bool nativeResolution;
        /// <summary>Ancho elegido cuando no es la nativa.</summary>
        public int width;
        /// <summary>Alto elegido cuando no es la nativa.</summary>
        public int height;
        /// <summary>Pantalla completa sin bordes; si no, ventana.</summary>
        public bool fullscreen;
        /// <summary>Sincronizar con el monitor. Con VSync el límite de FPS no se usa: manda la frecuencia del monitor.</summary>
        public bool vSync;
        /// <summary>FPS máximos con VSync apagado; 0 = sin límite.</summary>
        public int fpsLimit;
        /// <summary>Bajar a 30 FPS cuando nada se mueve (la mesa quieta, sin ratón ni animaciones).</summary>
        public bool idleSaver;
        /// <summary>Mostrar el contador de FPS arriba a la izquierda.</summary>
        public bool showFps;
        /// <summary>Muestras de MSAA (0, 2, 4 u 8; 0 = sin antialiasing).</summary>
        public int antiAliasing;

        /// <summary>
        /// Lo que usa el juego la primera vez (pedido del 27-11-2026): resolución nativa a pantalla completa, sin VSync,
        /// sin límite de FPS, sin ahorro en reposo, sin contador y con MSAA 4×.
        /// </summary>
        public static GameSettingsData Defaults => new GameSettingsData
        {
            nativeResolution = true,
            width = DefaultWidth,
            height = DefaultHeight,
            fullscreen = true,
            vSync = false,
            fpsLimit = DefaultFpsLimit,
            idleSaver = false,
            showFps = false,
            antiAliasing = DefaultAntiAliasing
        };

        /// <summary>El nivel de MSAA válido más cercano por debajo (3 → 2, 16 → 8); negativo → desactivado.</summary>
        public static int SnapAntiAliasing(int samples)
        {
            int result = AntiAliasingLevels[0];
            foreach (int level in AntiAliasingLevels)
                if (samples >= level) result = level;
            return result;
        }

        /// <summary>Corrige valores imposibles (tamaños nulos, límites negativos o absurdos) sin tocar los válidos.</summary>
        public GameSettingsData Sanitized()
        {
            GameSettingsData s = this;
            if (s.width <= 0 || s.height <= 0)
            {
                s.width = DefaultWidth;
                s.height = DefaultHeight;
            }
            if (s.fpsLimit < 0) s.fpsLimit = DefaultFpsLimit;
            else if (s.fpsLimit > 0) s.fpsLimit = Mathf.Clamp(s.fpsLimit, MinFpsLimit, MaxFpsLimit);
            s.antiAliasing = SnapAntiAliasing(s.antiAliasing);
            return s;
        }

        public bool Equals(GameSettingsData other)
        {
            return nativeResolution == other.nativeResolution && width == other.width && height == other.height
                   && fullscreen == other.fullscreen && vSync == other.vSync && fpsLimit == other.fpsLimit
                   && idleSaver == other.idleSaver && showFps == other.showFps && antiAliasing == other.antiAliasing;
        }

        public override bool Equals(object obj) => obj is GameSettingsData other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = nativeResolution ? 1 : 0;
                hash = hash * 31 + width;
                hash = hash * 31 + height;
                hash = hash * 31 + (fullscreen ? 1 : 0);
                hash = hash * 31 + (vSync ? 1 : 0);
                hash = hash * 31 + fpsLimit;
                hash = hash * 31 + (idleSaver ? 1 : 0);
                hash = hash * 31 + (showFps ? 1 : 0);
                return hash * 31 + antiAliasing;
            }
        }

        public override string ToString()
        {
            string size = nativeResolution ? "nativa" : width + "x" + height;
            return $"{size}, {(fullscreen ? "pantalla completa" : "ventana")}, VSync {(vSync ? "sí" : "no")}, "
                   + $"límite {(fpsLimit > 0 ? fpsLimit.ToString() : "sin límite")}, ahorro {(idleSaver ? "sí" : "no")}, "
                   + $"contador {(showFps ? "sí" : "no")}, MSAA {(antiAliasing > 0 ? antiAliasing + "x" : "no")}";
        }
    }

    /// <summary>Dónde se guardan las opciones. En el juego, PlayerPrefs; en las pruebas, memoria.</summary>
    public interface ISettingsStore
    {
        bool HasKey(string key);
        int GetInt(string key, int fallback);
        void SetInt(string key, int value);
        void Save();
    }

    /// <summary>PlayerPrefs del jugador (en el editor, los del editor: no se mezclan con los del ejecutable).</summary>
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        public bool HasKey(string key) => PlayerPrefs.HasKey(key);
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        public void Save() => PlayerPrefs.Save();
    }

    /// <summary>Almacén en memoria, para pruebas.</summary>
    public sealed class MemorySettingsStore : ISettingsStore
    {
        private readonly Dictionary<string, int> _values = new Dictionary<string, int>();

        /// <summary>Veces que se llamó a <see cref="Save"/>.</summary>
        public int Saves { get; private set; }

        public bool HasKey(string key) => _values.ContainsKey(key);
        public int GetInt(string key, int fallback) => _values.TryGetValue(key, out int value) ? value : fallback;
        public void SetInt(string key, int value) => _values[key] = value;
        public void Save() => Saves++;
    }

    /// <summary>Claves y formato de las opciones guardadas (prefijo <c>Descenso.Opciones.</c>).</summary>
    public static class GameSettingsSerializer
    {
        public const string Prefix = "Descenso.Opciones.";
        public const string NativeKey = Prefix + "ResolucionNativa";
        public const string WidthKey = Prefix + "Ancho";
        public const string HeightKey = Prefix + "Alto";
        public const string FullscreenKey = Prefix + "PantallaCompleta";
        public const string VSyncKey = Prefix + "VSync";
        public const string FpsLimitKey = Prefix + "LimiteFps";
        public const string IdleSaverKey = Prefix + "AhorroReposo";
        public const string ShowFpsKey = Prefix + "MostrarFps";
        public const string AntiAliasingKey = Prefix + "Antialiasing";
        public const string VersionKey = Prefix + "Version";

        /// <summary>
        /// Versión de los valores por defecto. Opciones guarda todos los valores juntos, así que lo guardado con una
        /// versión anterior repite en su mayoría los valores por defecto de entonces: al subir la versión se descarta
        /// una vez y se arranca con los nuevos. 2 = nativa, sin límite, sin ahorro y MSAA 4× (27-11-2026).
        /// </summary>
        public const int CurrentVersion = 2;

        /// <summary>
        /// Lee las opciones; lo que falte toma el valor por defecto y lo imposible se corrige. Lo guardado con una
        /// versión anterior a <see cref="CurrentVersion"/> se ignora: se usan los valores por defecto actuales.
        /// </summary>
        public static GameSettingsData Load(ISettingsStore store)
        {
            GameSettingsData d = GameSettingsData.Defaults;
            if (store == null) return d;
            if (store.GetInt(VersionKey, 1) < CurrentVersion) return d;
            d.nativeResolution = store.GetInt(NativeKey, d.nativeResolution ? 1 : 0) != 0;
            d.width = store.GetInt(WidthKey, d.width);
            d.height = store.GetInt(HeightKey, d.height);
            d.fullscreen = store.GetInt(FullscreenKey, d.fullscreen ? 1 : 0) != 0;
            d.vSync = store.GetInt(VSyncKey, d.vSync ? 1 : 0) != 0;
            d.fpsLimit = store.GetInt(FpsLimitKey, d.fpsLimit);
            d.idleSaver = store.GetInt(IdleSaverKey, d.idleSaver ? 1 : 0) != 0;
            d.showFps = store.GetInt(ShowFpsKey, d.showFps ? 1 : 0) != 0;
            d.antiAliasing = store.GetInt(AntiAliasingKey, d.antiAliasing);
            return d.Sanitized();
        }

        public static void Save(ISettingsStore store, GameSettingsData data)
        {
            if (store == null) return;
            data = data.Sanitized();
            store.SetInt(NativeKey, data.nativeResolution ? 1 : 0);
            store.SetInt(WidthKey, data.width);
            store.SetInt(HeightKey, data.height);
            store.SetInt(FullscreenKey, data.fullscreen ? 1 : 0);
            store.SetInt(VSyncKey, data.vSync ? 1 : 0);
            store.SetInt(FpsLimitKey, data.fpsLimit);
            store.SetInt(IdleSaverKey, data.idleSaver ? 1 : 0);
            store.SetInt(ShowFpsKey, data.showFps ? 1 : 0);
            store.SetInt(AntiAliasingKey, data.antiAliasing);
            store.SetInt(VersionKey, CurrentVersion);
            store.Save();
        }
    }

    /// <summary>
    /// Las opciones en uso. <see cref="Set"/> las guarda y avisa con <see cref="Changed"/>;
    /// <see cref="SetForSession"/> las cambia solo para esta sesión (banderas de línea de comandos, pruebas).
    /// </summary>
    public static class GameSettings
    {
        private static GameSettingsData _current = GameSettingsData.Defaults;
        private static bool _loaded;
        private static ISettingsStore _store;

        /// <summary>Se lanza cada vez que cambia algún valor, con los valores nuevos.</summary>
        public static event Action<GameSettingsData> Changed;

        /// <summary>Las opciones en uso (se leen de PlayerPrefs la primera vez).</summary>
        public static GameSettingsData Current
        {
            get
            {
                EnsureLoaded();
                return _current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _current = GameSettingsData.Defaults;
            _loaded = false;
            _store = null;
            Changed = null;
        }

        /// <summary>Lee las opciones guardadas si aún no se leyeron.</summary>
        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            if (_store == null) _store = new PlayerPrefsSettingsStore();
            _current = GameSettingsSerializer.Load(_store);
        }

        /// <summary>Cambia las opciones, las guarda y avisa si algo cambió.</summary>
        public static void Set(GameSettingsData data)
        {
            EnsureLoaded();
            data = data.Sanitized();
            bool changed = !data.Equals(_current);
            _current = data;
            GameSettingsSerializer.Save(_store, data);
            if (changed) Changed?.Invoke(data);
        }

        /// <summary>Cambia las opciones solo para esta sesión, sin guardarlas.</summary>
        public static void SetForSession(GameSettingsData data)
        {
            EnsureLoaded();
            data = data.Sanitized();
            bool changed = !data.Equals(_current);
            _current = data;
            if (changed) Changed?.Invoke(data);
        }
    }
}
