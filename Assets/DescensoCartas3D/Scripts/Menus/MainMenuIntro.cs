using DescensoCartas3D.Combat;
using UnityEngine;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// El menú principal encima de la mesa (pedido del 03-12-2026): <c>MesaAuto</c> se abre con la isla girando despacio
    /// detrás de una cortina gris y el menú encima, sin HUD, sin placas y sin casillas especiales. <b>Jugar</b> no cambia
    /// de escena: el menú se desvanece, la cámara baja hasta la vista de la mesa, aparece el HUD y empieza la preparación
    /// de siempre (el reparto de las casillas especiales).
    /// <para>Mientras dura el menú y la bajada, este componente escribe la cámara después del director de cámara
    /// (<see cref="CombatCameraDirector"/>, que sigue en la pose de preparación) y al llegar se la devuelve en esa misma
    /// pose, así el cambio no se nota. <see cref="CombatController.DeferPreparation"/> retiene las placas y el reparto
    /// hasta entonces, y la mesa queda bloqueada.</para>
    /// <para>Reiniciar recarga la escena y entra directo, sin menú (<see cref="RequestDirectStart"/>). Va en un objeto
    /// siempre activo (<c>MenuInicial</c>); la órbita y los tiempos se editan aquí, la cortina en el velo del menú.</para>
    /// </summary>
    [DefaultExecutionOrder(-55)] // tras CombatCameraDirector (-60), que también escribe la cámara, y antes que la sacudida (-50)
    [DisallowMultipleComponent]
    public sealed class MainMenuIntro : MonoBehaviour
    {
        private enum Stage { Menu, Entering, Playing }

        [Header("Referencias")]
        [Tooltip("El menú principal de la escena (instancia de MenuPrincipal).")]
        [SerializeField] private MenuScreen menu;
        [Tooltip("Controlador del combate. Vacío = el de la escena.")]
        [SerializeField] private CombatController controller;
        [Tooltip("Interacción de la mesa: bloqueada mientras está el menú. Vacío = la de la escena.")]
        [SerializeField] private TableInteractionController table;
        [Tooltip("Cámara de juego. Vacío = Main Camera.")]
        [SerializeField] private Camera targetCamera;
        [Tooltip("El HUD que se esconde con el menú y aparece al entrar (el canvas CombatUI, el contador y READY).")]
        [SerializeField] private CanvasGroup[] hud = new CanvasGroup[0];

        [Header("Órbita del menú")]
        [Tooltip("Punto de la isla al que mira la cámara y alrededor del que gira.")]
        [SerializeField] private Vector3 orbitPivot = new Vector3(0f, -0.5f, -1.5f);
        [Tooltip("Distancia de la cámara a ese punto.")]
        [SerializeField, Range(4f, 60f)] private float orbitDistance = 19f;
        [Tooltip("Grados bajo el horizonte (90 = desde arriba).")]
        [SerializeField, Range(-10f, 80f)] private float orbitPitch = 16f;
        [Tooltip("Campo de visión vertical durante el menú.")]
        [SerializeField, Range(15f, 90f)] private float orbitFieldOfView = 45f;
        [Tooltip("Rumbo al abrir, en grados: 0 mira desde el lado del jugador hacia el Juez.")]
        [SerializeField] private float orbitStartYaw = 35f;
        [Tooltip("Grados por segundo (negativo: gira al otro lado).")]
        [SerializeField, Range(-30f, 30f)] private float orbitDegreesPerSecond = 4f;

        [Header("Entrada a la partida")]
        [Tooltip("Segundos que tarda la cámara en bajar desde la órbita hasta la vista de la mesa.")]
        [SerializeField, Range(0.2f, 6f)] private float glideSeconds = 2.2f;
        [Tooltip("Segundos desde JUGAR hasta que el HUD empieza a aparecer.")]
        [SerializeField, Range(0f, 6f)] private float hudFadeDelay = 1.3f;
        [Tooltip("Segundos que tarda el HUD en aparecer del todo.")]
        [SerializeField, Range(0.05f, 3f)] private float hudFadeSeconds = 0.8f;

        private static bool s_directStart;

        private Stage _stage = Stage.Playing;
        private CameraOrbitPose _tablePose;
        private bool _hasTablePose;
        private CameraOrbitPose _glideFrom;
        private float _orbitStartedAt;
        private float _enteredAt;
        private bool _hudFading;
        private bool _subscribed;

        /// <summary>El menú está en pantalla y la cámara gira alrededor de la isla.</summary>
        public bool IsShowingMenu => _stage == Stage.Menu;

        /// <summary>Se pulsó Jugar y la cámara está bajando hacia la mesa.</summary>
        public bool IsEntering => _stage == Stage.Entering;

        /// <summary>La partida empezó: la cámara es del director y la mesa está en preparación.</summary>
        public bool HasEntered => _stage == Stage.Playing;

        /// <summary>
        /// La próxima vez que se cargue la escena se entra directo a la partida, sin menú (Reiniciar, y Jugar desde otra
        /// escena). Se consume en esa carga.
        /// </summary>
        public static void RequestDirectStart() => s_directStart = true;

        /// <summary>Lee y borra el aviso de <see cref="RequestDirectStart"/>.</summary>
        internal static bool ConsumeDirectStart()
        {
            bool requested = s_directStart;
            s_directStart = false;
            return requested;
        }

        // Sin recarga de dominio al entrar en Play los estáticos sobreviven: el aviso no pasa de una sesión a otra.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_directStart = false;

        private void Awake()
        {
            ResolveReferences();
            if (targetCamera != null)
            {
                // La pose de la Main Camera en la escena es la de preparación, la misma que toma el director.
                Transform pose = targetCamera.transform;
                _tablePose = CameraOrbitPose.FromTransform(pose.position, pose.rotation, targetCamera.fieldOfView, 0f, 12f);
                _hasTablePose = true;
            }
            if (ConsumeDirectStart() || menu == null || !_hasTablePose)
            {
                _stage = Stage.Playing;
                return;
            }
            _stage = Stage.Menu;
            if (controller != null) controller.DeferPreparation = true;
            SetHud(0f, false);
        }

        private void OnEnable()
        {
            if (menu == null || _subscribed) return;
            menu.PlayRequested += OnPlayRequested;
            _subscribed = true;
        }

        private void OnDisable()
        {
            if (menu == null || !_subscribed) return;
            menu.PlayRequested -= OnPlayRequested;
            _subscribed = false;
        }

        private void Start()
        {
            if (_stage != Stage.Menu) return;
            // La mesa pone su política de preparación en su Awake: el bloqueo va aquí, después de todos los Awake.
            if (table != null) table.LockInteraction();
            _orbitStartedAt = Time.unscaledTime;
            menu.Open();
        }

        private void ResolveReferences()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (controller == null) controller = FindAnyObjectByType<CombatController>();
            if (table == null) table = FindAnyObjectByType<TableInteractionController>();
        }

        private void LateUpdate()
        {
            float now = Time.unscaledTime;
            switch (_stage)
            {
                case Stage.Menu:
                    ApplyCamera(CurrentOrbitPose(now));
                    PerformanceFrameBudget.RequestFullRate(0.2f);
                    break;
                case Stage.Entering:
                    float elapsed = now - _enteredAt;
                    ApplyCamera(GlidePose(_glideFrom, _tablePose, elapsed, glideSeconds));
                    UpdateHud(elapsed);
                    PerformanceFrameBudget.RequestFullRate(0.2f);
                    if (elapsed >= glideSeconds) Arrive();
                    break;
                case Stage.Playing:
                    // Si el HUD tarda más que la bajada, termina de aparecer ya con la partida en marcha.
                    if (_hudFading) UpdateHud(now - _enteredAt);
                    break;
            }
        }

        /// <summary>Jugar: el menú se va y la cámara empieza a bajar desde donde está en la órbita.</summary>
        private void OnPlayRequested()
        {
            if (_stage != Stage.Menu) return;
            float now = Time.unscaledTime;
            _glideFrom = CurrentOrbitPose(now);
            _enteredAt = now;
            _hudFading = true;
            _stage = Stage.Entering;
            menu.Close();
        }

        /// <summary>
        /// Sin menú ni bajada: la mesa tal cual, en preparación (las herramientas de captura y de medición entran así).
        /// No hace nada si la partida ya empezó.
        /// </summary>
        public void EnterGameImmediately()
        {
            if (_stage == Stage.Playing) return;
            if (menu != null && menu.gameObject.activeSelf) menu.gameObject.SetActive(false);
            _hudFading = false;
            SetHud(1f, false);
            Arrive();
        }

        /// <summary>La cámara está en la pose de preparación: se la queda el director y la mesa se abre.</summary>
        private void Arrive()
        {
            _stage = Stage.Playing;
            if (_hasTablePose) ApplyCamera(_tablePose);
            SetHudInteractive(true);
            if (table != null) table.UsePreparationPolicy();
            if (controller != null) controller.StartPreparation();
        }

        private CameraOrbitPose CurrentOrbitPose(float now)
            => OrbitPose(orbitPivot, orbitDistance, orbitPitch, orbitFieldOfView,
                OrbitYaw(orbitStartYaw, orbitDegreesPerSecond, now - _orbitStartedAt));

        private void ApplyCamera(CameraOrbitPose pose)
        {
            if (targetCamera == null) return;
            targetCamera.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            targetCamera.fieldOfView = Mathf.Clamp(pose.FieldOfView, 5f, 120f);
        }

        private void UpdateHud(float elapsed)
        {
            float alpha = HudAlpha(elapsed, hudFadeDelay, hudFadeSeconds);
            foreach (CanvasGroup group in hud)
                if (group != null) group.alpha = alpha;
            if (alpha >= 1f) _hudFading = false;
        }

        private void SetHud(float alpha, bool interactive)
        {
            foreach (CanvasGroup group in hud)
                if (group != null) group.alpha = alpha;
            SetHudInteractive(interactive);
        }

        private void SetHudInteractive(bool interactive)
        {
            foreach (CanvasGroup group in hud)
            {
                if (group == null) continue;
                group.interactable = interactive;
                group.blocksRaycasts = interactive;
            }
        }

        // ------------------------------------------------------------------ cuentas (probadas en EditMode)

        /// <summary>La cámara del menú: mira a <paramref name="pivot"/> desde <paramref name="distance"/>, con ese rumbo.</summary>
        internal static CameraOrbitPose OrbitPose(Vector3 pivot, float distance, float pitch, float fieldOfView, float yaw)
            => new CameraOrbitPose
            {
                Pivot = pivot,
                Distance = Mathf.Max(0.01f, distance),
                Yaw = yaw,
                Pitch = pitch,
                Roll = 0f,
                FieldOfView = fieldOfView
            };

        /// <summary>Rumbo de la órbita tras <paramref name="seconds"/> segundos, entre 0 y 360.</summary>
        internal static float OrbitYaw(float startYaw, float degreesPerSecond, float seconds)
            => Mathf.Repeat(startYaw + degreesPerSecond * Mathf.Max(0f, seconds), 360f);

        /// <summary>Avance de la bajada, de 0 a 1, con arranque y llegada suaves.</summary>
        internal static float GlideProgress(float elapsed, float seconds)
        {
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, seconds));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// La cámara durante la bajada: viaja en la órbita de la mesa (punto mirado, distancia, rumbo por el lado corto,
        /// inclinación y campo de visión) y al acabar está exactamente en <paramref name="to"/>.
        /// </summary>
        internal static CameraOrbitPose GlidePose(CameraOrbitPose from, CameraOrbitPose to, float elapsed, float seconds)
            => elapsed >= seconds ? to : CameraOrbitPose.Lerp(from, to, GlideProgress(elapsed, seconds));

        /// <summary>Opacidad del HUD <paramref name="elapsed"/> segundos después de Jugar.</summary>
        internal static float HudAlpha(float elapsed, float delay, float seconds)
        {
            float t = Mathf.Clamp01((elapsed - delay) / Mathf.Max(0.01f, seconds));
            return t * t * (3f - 2f * t);
        }
    }
}
