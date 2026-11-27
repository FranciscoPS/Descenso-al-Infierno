using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// Contador de FPS de la esquina superior izquierda. Se crea una sola vez al arrancar, desde el prefab
    /// <c>Resources/UI/ContadorFPS</c> (canvas propio por encima de todo, sin bloquear clics), y sobrevive a los
    /// cambios de escena. Se enciende y se apaga en Opciones → Mostrar FPS.
    /// <para>Mide con tiempo real (no le afecta la escala de tiempo): la cifra grande son los FPS medios del último
    /// intervalo y la línea pequeña el tiempo por cuadro y la resolución de render. El color compara con los FPS
    /// que se esperan en ese momento (el límite, el monitor con VSync, 30 en reposo): verde si los alcanza, ámbar si
    /// se queda corto y rojo si cae mucho. Mientras está visible escribe en el registro una línea
    /// <c>[DESCENSO_FPS]</c> cada <see cref="logSeconds"/> con la media, el mínimo y el máximo.</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FpsCounter : MonoBehaviour
    {
        /// <summary>Ruta del prefab dentro de Resources.</summary>
        public const string PrefabPath = "UI/ContadorFPS";

        [Header("Piezas")]
        [Tooltip("Lo que se muestra u oculta (la placa). La raíz queda activa para seguir midiendo.")]
        [SerializeField] private GameObject panel;
        [Tooltip("La cifra grande (FPS).")]
        [SerializeField] private TMP_Text valueLabel;
        [Tooltip("La palabra FPS junto a la cifra (toma el mismo color).")]
        [SerializeField] private TMP_Text unitLabel;
        [Tooltip("Las dos líneas pequeñas: milisegundos por cuadro y resolución de render.")]
        [SerializeField] private TMP_Text detailLabel;
        [Tooltip("Barra fina de color bajo la cifra (opcional).")]
        [SerializeField] private Graphic accent;

        [Header("Medición")]
        [Tooltip("Cada cuántos segundos se actualiza la cifra.")]
        [SerializeField, Range(0.1f, 2f)] private float refreshSeconds = 0.25f;
        [Tooltip("Cada cuántos segundos se escribe [DESCENSO_FPS] en el registro mientras se ve el contador (0 = nunca).")]
        [SerializeField, Range(0f, 120f)] private float logSeconds = 10f;

        [Header("Colores")]
        [SerializeField] private Color good = new Color(0.23f, 0.9f, 0.7f, 1f);
        [SerializeField] private Color fair = new Color(0.965f, 0.85f, 0.54f, 1f);
        [SerializeField] private Color poor = new Color(0.945f, 0.385f, 0.43f, 1f);
        [Tooltip("Desde esta fracción de los FPS esperados la cifra va en verde.")]
        [SerializeField, Range(0.5f, 1f)] private float goodFraction = 0.9f;
        [Tooltip("Desde esta fracción, ámbar; por debajo, rojo.")]
        [SerializeField, Range(0.1f, 1f)] private float fairFraction = 0.6f;

        private static FpsCounter _instance;

        private float _windowStarted;
        private int _windowFrames;
        private float _logStarted;
        private int _logFrames;
        private float _logMin = float.MaxValue;
        private float _logMax;
        private bool _visible;

        /// <summary>El contador de la sesión (null hasta que arranca la primera escena).</summary>
        public static FpsCounter Instance => _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateOnStartup()
        {
            if (_instance != null) return;
            var prefab = Resources.Load<FpsCounter>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[DESCENSO_FPS] Falta Resources/" + PrefabPath + ": no hay contador de FPS. "
                                 + "Créalo con Tools → Descenso al Infierno → UI → Menús, Opciones y contador de FPS.");
                return;
            }
            FpsCounter counter = Instantiate(prefab);
            counter.name = prefab.name;
            DontDestroyOnLoad(counter.gameObject);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void OnEnable()
        {
            GameSettings.Changed += OnSettingsChanged;
            SetVisible(GameSettings.Current.showFps);
        }

        private void OnDisable() => GameSettings.Changed -= OnSettingsChanged;

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void OnSettingsChanged(GameSettingsData settings) => SetVisible(settings.showFps);

        private void SetVisible(bool visible)
        {
            if (panel != null && panel.activeSelf != visible) panel.SetActive(visible);
            if (visible == _visible) return;
            _visible = visible;
            float now = Time.realtimeSinceStartup;
            _windowStarted = now;
            _windowFrames = 0;
            ResetLog(now);
            if (visible) Refresh(0f, 0f);
        }

        private void Update()
        {
            if (!_visible) return;
            float now = Time.realtimeSinceStartup;
            _windowFrames++;
            _logFrames++;
            float elapsed = now - _windowStarted;
            if (elapsed < refreshSeconds) return;

            float fps = _windowFrames / elapsed;
            float milliseconds = elapsed * 1000f / Mathf.Max(1, _windowFrames);
            _windowStarted = now;
            _windowFrames = 0;
            _logMin = Mathf.Min(_logMin, fps);
            _logMax = Mathf.Max(_logMax, fps);
            Refresh(fps, milliseconds);

            if (logSeconds <= 0f || now - _logStarted < logSeconds) return;
            float average = _logFrames / Mathf.Max(0.001f, now - _logStarted);
            Debug.Log("[DESCENSO_FPS] media " + Format(average) + " FPS (mín " + Format(_logMin) + " · máx " + Format(_logMax)
                      + ") · " + Format(1000f / Mathf.Max(0.001f, average)) + " ms · render " + Screen.width + "×" + Screen.height
                      + " · esperado " + (FramePacingGovernor.ExpectedFps > 0 ? FramePacingGovernor.ExpectedFps.ToString(CultureInfo.InvariantCulture) : "sin límite")
                      + " (" + FramePacingGovernor.CurrentState + ") · VSync " + (QualitySettings.vSyncCount > 0 ? "sí" : "no"));
            ResetLog(now);
        }

        private void ResetLog(float now)
        {
            _logStarted = now;
            _logFrames = 0;
            _logMin = float.MaxValue;
            _logMax = 0f;
        }

        private void Refresh(float fps, float milliseconds)
        {
            Color color = ColorFor(fps);
            if (valueLabel != null)
            {
                valueLabel.text = fps > 0f ? Mathf.RoundToInt(fps).ToString(CultureInfo.InvariantCulture) : "--";
                valueLabel.color = color;
            }
            if (unitLabel != null) unitLabel.color = color;
            if (accent != null) accent.color = color;
            if (detailLabel != null)
                detailLabel.text = (milliseconds > 0f ? Format(milliseconds) + " ms" : "-- ms") + "\n"
                                   + Screen.width + " × " + Screen.height;
        }

        private Color ColorFor(float fps)
        {
            if (fps <= 0f) return fair;
            int expected = FramePacingGovernor.ExpectedFps;
            if (expected <= 0)
            {
                int monitor = DisplayOptions.MonitorFps(Screen.currentResolution.refreshRateRatio.value);
                expected = monitor > 0 ? monitor : GameSettingsData.AssumedMonitorFps;
            }
            float fraction = fps / expected;
            if (fraction >= goodFraction) return good;
            return fraction >= fairFraction ? fair : poor;
        }

        /// <summary>Un decimal con coma, como el resto del juego ("16,7").</summary>
        private static string Format(float value) => value.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
