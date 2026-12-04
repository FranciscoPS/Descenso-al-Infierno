using DescensoCartas3D.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// Una pantalla de menú (principal, pausa, derrota, victoria u Opciones) y lo que hacen sus botones.
    /// <para><b>Al aparecer</b> (cada vez que se activa): el velo se funde, el panel cae con un resorte, el título se
    /// asienta cerrando el espaciado de sus letras, los ornamentos crecen y los botones entran uno tras otro.
    /// <b>Al cerrar</b> hace lo inverso, corto, y se desactiva. <b>Al cambiar de escena</b> funde a negro antes de
    /// cargar. El ambiente (viñeta o resplandor) respira mientras está abierta.</para>
    /// <para>Los botones del prefab llaman a <see cref="Play"/>, <see cref="Resume"/>, <see cref="Restart"/>,
    /// <see cref="GoToMenu"/>, <see cref="OpenOptions"/> o <see cref="Quit"/>. Todo va con tiempo real y los tiempos
    /// se editan en el prefab.</para>
    /// <para>Desde el 03-12-2026 el menú principal está encima de la mesa (<c>MesaAuto</c>): Jugar avisa a
    /// <see cref="MainMenuIntro"/> (<see cref="PlayRequested"/>) y no cambia de escena; Menú principal recarga
    /// <c>MesaAuto</c> con el menú, y Reiniciar la recarga entrando directo a la partida.</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuScreen : MonoBehaviour
    {
        [Header("Piezas")]
        [Tooltip("Velo oscuro a pantalla completa: se funde hasta la opacidad que tiene en el prefab.")]
        [SerializeField] private Graphic veil;
        [Tooltip("Viñeta o resplandor de ambiente que respira mientras la pantalla está abierta (opcional).")]
        [SerializeField] private Graphic ambience;
        [Tooltip("El panel que cae con un resorte (opcional).")]
        [SerializeField] private RectTransform panel;
        [Tooltip("El título: entra con las letras separadas y se asienta.")]
        [SerializeField] private TMP_Text title;
        [Tooltip("Ornamentos del título (divisor, gemas): crecen a lo ancho tras él.")]
        [SerializeField] private RectTransform[] ornaments = new RectTransform[0];
        [Tooltip("Botones y filas que entran uno tras otro, en este orden.")]
        [SerializeField] private RectTransform[] items = new RectTransform[0];
        [Tooltip("Negro a pantalla completa para salir a otra escena (encima de todo; opcional). En el prefab va transparente: al salir se funde hasta opaco.")]
        [SerializeField] private Graphic fade;

        [Header("Entrada")]
        [SerializeField, Range(0.05f, 1.5f)] private float veilSeconds = 0.35f;
        [SerializeField, Range(0.05f, 1.5f)] private float panelSeconds = 0.55f;
        [Tooltip("Desde cuánto más arriba cae el panel (unidades del canvas).")]
        [SerializeField, Range(0f, 300f)] private float panelDrop = 80f;
        [SerializeField, Range(0.5f, 1f)] private float panelFromScale = 0.86f;
        [Tooltip("Espaciado extra de las letras del título al empezar.")]
        [SerializeField, Range(0f, 80f)] private float titleSpacingFrom = 36f;
        [SerializeField, Range(0.05f, 2f)] private float titleSeconds = 0.7f;
        [SerializeField, Range(0f, 1.5f)] private float ornamentDelay = 0.18f;
        [SerializeField, Range(0.05f, 1.5f)] private float ornamentSeconds = 0.4f;
        [SerializeField, Range(0f, 1.5f)] private float itemsDelay = 0.2f;
        [Tooltip("Separación entre la entrada de un botón y la del siguiente.")]
        [SerializeField, Range(0f, 0.5f)] private float itemsStagger = 0.07f;
        [SerializeField, Range(0.05f, 1.5f)] private float itemSeconds = 0.42f;
        [Tooltip("Desde cuánto a la izquierda entran los botones.")]
        [SerializeField, Range(0f, 300f)] private float itemsTravel = 60f;

        [Header("Salida")]
        [SerializeField, Range(0.05f, 1f)] private float closeSeconds = 0.18f;
        [SerializeField, Range(0.05f, 2f)] private float fadeSeconds = 0.4f;

        [Header("Ambiente")]
        [SerializeField, Range(0.5f, 12f)] private float ambiencePeriod = 4f;
        [SerializeField, Range(0f, 1f)] private float ambienceMin = 0.55f;
        [SerializeField, Range(0f, 1f)] private float ambienceMax = 1f;

        [Header("Escenas")]
        [Tooltip("Escena de la partida (Jugar y Reiniciar).")]
        [SerializeField] private string gameScene = "MesaAuto";
        [Tooltip("Escena del menú principal (botón Menú principal). Es la misma mesa: MesaAuto se abre con el menú encima.")]
        [SerializeField] private string menuScene = "MesaAuto";

        [Header("Opciones")]
        [Tooltip("El panel de Opciones que abre el botón Opciones. Vacío = el que haya en la escena.")]
        [SerializeField] private OptionsPanel options;

        private CanvasGroup _group;
        private CanvasGroup _panelGroup;
        private CanvasGroup[] _itemGroups = new CanvasGroup[0];
        private bool _captured;
        private Color _veilColor;
        private Color _ambienceColor;
        private Color _fadeColor;
        private Vector2 _panelPosition;
        private Vector3 _panelScale = Vector3.one;
        private float _titleSpacing;
        private Vector3[] _ornamentScales = new Vector3[0];
        private Vector2[] _itemPositions = new Vector2[0];

        private float _openedAt = -1f;
        private float _closingAt = -1f;
        private float _leavingAt = -1f;
        private string _leaveTo;
        private bool _directStart;
        private bool _quitting;

        /// <summary>Si está abierta y no se está cerrando.</summary>
        public bool IsOpen => isActiveAndEnabled && _closingAt < 0f;

        /// <summary>
        /// Jugar con el menú encima de la partida: quien escucha (<see cref="MainMenuIntro"/>) entra a la mesa sin cambiar
        /// de escena. Sin nadie escuchando, Jugar carga la escena de la partida y entra directo.
        /// </summary>
        public event System.Action PlayRequested;

        private void Capture()
        {
            if (_captured) return;
            _captured = true;
            // [X] y clic afuera (pausa y Opciones) cierran como el botón Continuar / Volver.
            ModalDismiss dismiss = GetComponentInChildren<ModalDismiss>(true);
            if (dismiss != null) dismiss.Dismissed += Close;
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            if (veil != null) _veilColor = veil.color;
            if (ambience != null) _ambienceColor = ambience.color;
            if (fade != null) _fadeColor = fade.color;
            if (panel != null)
            {
                _panelPosition = panel.anchoredPosition;
                _panelScale = panel.localScale;
                _panelGroup = panel.GetComponent<CanvasGroup>();
                if (_panelGroup == null) _panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            }
            if (title != null) _titleSpacing = title.characterSpacing;
            _ornamentScales = new Vector3[ornaments.Length];
            for (int i = 0; i < ornaments.Length; i++)
                if (ornaments[i] != null) _ornamentScales[i] = ornaments[i].localScale;
            _itemPositions = new Vector2[items.Length];
            _itemGroups = new CanvasGroup[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                _itemPositions[i] = items[i].anchoredPosition;
                _itemGroups[i] = items[i].GetComponent<CanvasGroup>();
                if (_itemGroups[i] == null) _itemGroups[i] = items[i].gameObject.AddComponent<CanvasGroup>();
            }
        }

        private void OnEnable()
        {
            Capture();
            _openedAt = Time.unscaledTime;
            _closingAt = -1f;
            _leavingAt = -1f;
            _leaveTo = null;
            _directStart = false;
            _quitting = false;
            _group.alpha = 1f;
            _group.interactable = true;
            _group.blocksRaycasts = true;
            if (fade != null)
            {
                fade.color = WithAlpha(_fadeColor, 0f);
                fade.raycastTarget = false;
            }
            Step(0f);
        }

        private void OnDisable()
        {
            if (!_captured) return;
            _openedAt = -1f;
            _closingAt = -1f;
            _leavingAt = -1f;
            Restore();
        }

        /// <summary>Muestra la pantalla (con su entrada).</summary>
        public void Open()
        {
            if (gameObject.activeSelf && _closingAt < 0f) return;
            if (gameObject.activeSelf) OnEnable();
            else gameObject.SetActive(true);
        }

        /// <summary>Cierra la pantalla con una salida corta y la desactiva.</summary>
        public void Close()
        {
            if (!isActiveAndEnabled || _closingAt >= 0f || _leavingAt >= 0f) return;
            _closingAt = Time.unscaledTime;
            _group.interactable = false;
        }

        /// <summary>Botón Continuar: cierra la pausa.</summary>
        public void Resume() => Close();

        /// <summary>
        /// Botón Jugar: con el menú encima de la mesa, la cámara baja a la partida (<see cref="PlayRequested"/>); si no,
        /// carga la escena de la partida y entra directo, sin su menú.
        /// </summary>
        public void Play()
        {
            if (!isActiveAndEnabled || _closingAt >= 0f || _leavingAt >= 0f) return;
            if (PlayRequested != null)
            {
                PlayRequested.Invoke();
                return;
            }
            Leave(gameScene, true);
        }

        /// <summary>Botón Reiniciar: recarga la partida y entra directo, sin el menú principal.</summary>
        public void Restart() => Leave(gameScene, true);

        /// <summary>Botón Menú principal: recarga la mesa con el menú encima.</summary>
        public void GoToMenu() => Leave(menuScene);

        /// <summary>Botón Salir: funde a negro y cierra el juego (en el editor, sale de Play).</summary>
        public void Quit()
        {
            if (_leavingAt >= 0f) return;
            _quitting = true;
            Leave(null);
        }

        /// <summary>Botón Opciones: abre el panel de Opciones encima de esta pantalla.</summary>
        public void OpenOptions()
        {
            OptionsPanel target = options != null ? options : FindAnyObjectByType<OptionsPanel>(FindObjectsInactive.Include);
            if (target == null)
            {
                Debug.LogWarning("[Menús] No hay panel de Opciones en la escena.");
                return;
            }
            target.Open();
        }

        private void Leave(string scene, bool directStart = false)
        {
            if (!isActiveAndEnabled || _leavingAt >= 0f) return;
            _leaveTo = scene;
            _directStart = directStart;
            _group.interactable = false;
            if (fade == null)
            {
                Finish();
                return;
            }
            _leavingAt = Time.unscaledTime;
            fade.raycastTarget = true;
        }

        private void Finish()
        {
            if (_quitting)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                return;
            }
            if (string.IsNullOrEmpty(_leaveTo)) return;
            if (_directStart) MainMenuIntro.RequestDirectStart();
            SceneManager.LoadScene(_leaveTo);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (_leavingAt >= 0f)
            {
                float t = Mathf.Clamp01((now - _leavingAt) / Mathf.Max(0.01f, fadeSeconds));
                // The fade is authored transparent (so the prefab reads in the editor): it goes to fully opaque.
                if (fade != null) fade.color = WithAlpha(_fadeColor, t * t * (3f - 2f * t));
                PerformanceFrameBudget.RequestFullRate(0.2f);
                if (t >= 1f)
                {
                    _leavingAt = -1f;
                    Finish();
                }
                return;
            }
            if (_closingAt >= 0f)
            {
                float t = Mathf.Clamp01((now - _closingAt) / Mathf.Max(0.01f, closeSeconds));
                _group.alpha = 1f - t;
                if (panel != null) panel.localScale = _panelScale * Mathf.Lerp(1f, 0.94f, t);
                PerformanceFrameBudget.RequestFullRate(0.2f);
                if (t >= 1f) gameObject.SetActive(false);
                return;
            }
            if (_openedAt >= 0f)
            {
                float elapsed = now - _openedAt;
                bool done = Step(elapsed);
                PerformanceFrameBudget.RequestFullRate(0.2f);
                if (done) _openedAt = -1f;
            }
            Breathe(now);
        }

        /// <summary>Coloca todo en el instante <paramref name="elapsed"/> de la entrada; true cuando terminó.</summary>
        private bool Step(float elapsed)
        {
            float last = 0f;
            if (veil != null)
            {
                float t = Progress(elapsed, 0f, veilSeconds, ref last);
                veil.color = WithAlpha(_veilColor, _veilColor.a * EaseOutCubic(t));
            }
            if (panel != null)
            {
                float t = Progress(elapsed, 0.04f, panelSeconds, ref last);
                float back = EaseOutBack(t);
                panel.anchoredPosition = _panelPosition + Vector2.up * (panelDrop * (1f - back));
                panel.localScale = _panelScale * Mathf.LerpUnclamped(panelFromScale, 1f, back);
                if (_panelGroup != null) _panelGroup.alpha = EaseOutCubic(Mathf.Clamp01(t * 1.8f));
            }
            if (title != null)
            {
                float t = Progress(elapsed, 0.08f, titleSeconds, ref last);
                title.characterSpacing = _titleSpacing + titleSpacingFrom * (1f - EaseOutCubic(t));
            }
            for (int i = 0; i < ornaments.Length; i++)
            {
                if (ornaments[i] == null) continue;
                float t = Progress(elapsed, ornamentDelay + i * 0.05f, ornamentSeconds, ref last);
                Vector3 scale = _ornamentScales[i];
                ornaments[i].localScale = new Vector3(scale.x * EaseOutBack(t), scale.y, scale.z);
            }
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                float t = Progress(elapsed, itemsDelay + i * itemsStagger, itemSeconds, ref last);
                items[i].anchoredPosition = _itemPositions[i] + Vector2.left * (itemsTravel * (1f - EaseOutBack(t)));
                if (_itemGroups[i] != null) _itemGroups[i].alpha = EaseOutCubic(Mathf.Clamp01(t * 1.6f));
            }
            return elapsed >= last;
        }

        private void Breathe(float now)
        {
            if (ambience == null) return;
            float wave = 0.5f + 0.5f * Mathf.Sin(now * Mathf.PI * 2f / Mathf.Max(0.1f, ambiencePeriod));
            float intro = _openedAt >= 0f ? EaseOutCubic(Mathf.Clamp01((now - _openedAt) / Mathf.Max(0.01f, veilSeconds))) : 1f;
            ambience.color = WithAlpha(_ambienceColor, _ambienceColor.a * intro * Mathf.Lerp(ambienceMin, ambienceMax, wave));
        }

        private void Restore()
        {
            if (_group != null) _group.alpha = 1f;
            if (veil != null) veil.color = _veilColor;
            if (ambience != null) ambience.color = _ambienceColor;
            if (fade != null) fade.color = WithAlpha(_fadeColor, 0f);
            if (panel != null)
            {
                panel.anchoredPosition = _panelPosition;
                panel.localScale = _panelScale;
                if (_panelGroup != null) _panelGroup.alpha = 1f;
            }
            if (title != null) title.characterSpacing = _titleSpacing;
            for (int i = 0; i < ornaments.Length; i++)
                if (ornaments[i] != null) ornaments[i].localScale = _ornamentScales[i];
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                items[i].anchoredPosition = _itemPositions[i];
                if (_itemGroups[i] != null) _itemGroups[i].alpha = 1f;
            }
        }

        private static float Progress(float elapsed, float delay, float duration, ref float last)
        {
            last = Mathf.Max(last, delay + duration);
            return Mathf.Clamp01((elapsed - delay) / Mathf.Max(0.01f, duration));
        }

        private static float EaseOutCubic(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
