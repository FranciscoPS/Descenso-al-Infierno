using DescensoCartas3D.Menus;
using UnityEngine;
using UnityEngine.Rendering;

namespace DescensoCartas3D
{
    internal static class GamePerformanceBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            PhysicsQuerySync.Reset();
            BoardPointerHitService.Reset();
            PerformanceFrameBudget.Reset();
            OnDemandRendering.renderFrameInterval = 1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Configure()
        {
            PhysicsQuerySync.Reset();
            BoardPointerHitService.Reset();
            Physics.simulationMode = SimulationMode.Script;
            GameDisplaySettings.ConfigureStartup();
            ApplyPacing(PlanFor(GameSettings.Current, PacingState.Active, false));
            CreateFramePacingGovernor();
        }

        /// <summary>Aplica un plan de FPS (VSync y límite) y devuelve la frecuencia del monitor.</summary>
        internal static double ApplyPacing(FramePacingPlan plan)
        {
            double refreshRate = Screen.currentResolution.refreshRateRatio.value;
            QualitySettings.vSyncCount = plan.VSyncCount;
            // A finite target stays as a fallback even when VSync paces the Player (-1 = the player chose no limit).
            Application.targetFrameRate = plan.TargetFrameRate;
            OnDemandRendering.renderFrameInterval = 1;
            return refreshRate;
        }

        /// <summary>El plan para unas opciones y un momento dados, con la frecuencia actual del monitor.</summary>
        internal static FramePacingPlan PlanFor(GameSettingsData settings, PacingState state, bool vSyncUnreliable)
        {
            double refreshRate = Screen.currentResolution.refreshRateRatio.value;
            return DisplayOptions.Plan(settings, state, refreshRate,
                Application.isEditor || Application.isMobilePlatform, vSyncUnreliable);
        }

        private static void CreateFramePacingGovernor()
        {
            if (Object.FindAnyObjectByType<FramePacingGovernor>() != null) return;
            var governorObject = new GameObject("FramePacingGovernor");
            Object.DontDestroyOnLoad(governorObject);
            governorObject.AddComponent<FramePacingGovernor>();
        }
    }

    public static class GamePerformancePolicy
    {
        public const int ActiveFps = 60;
        public const int IdleFps = 30;
        public const int BackgroundFps = 15;

        public static int VSyncDivisor(double refreshRate, int target, bool softwareOnly)
        {
            if (softwareOnly || target <= 0 || double.IsNaN(refreshRate) || double.IsInfinity(refreshRate) || refreshRate <= 0)
                return 0;
            int divisor = Mathf.RoundToInt((float)(refreshRate / target));
            if (divisor < 1 || divisor > 4) return 0;
            return System.Math.Abs(refreshRate / divisor - target) <= 0.5d ? divisor : 0;
        }

        public static Vector2Int FitResolution(int width, int height)
        {
            if (width <= 0 || height <= 0) return Vector2Int.zero;
            float scale = Mathf.Min(1f, GameDisplaySettings.RenderWidth / (float)width,
                GameDisplaySettings.RenderHeight / (float)height);
            return new Vector2Int(Mathf.Max(1, Mathf.FloorToInt(width * scale)),
                Mathf.Max(1, Mathf.FloorToInt(height * scale)));
        }
    }

    internal static class PerformanceFrameBudget
    {
        private static float _fullRateUntil;

        public static void Reset()
        {
            _fullRateUntil = 0f;
        }

        public static void RequestFullRate(float duration = 0.5f)
        {
            float deadline = Time.realtimeSinceStartup + Mathf.Max(0.05f, duration);
            if (deadline > _fullRateUntil) _fullRateUntil = deadline;
        }

        public static bool NeedsFullRate(float now)
        {
            return now < _fullRateUntil;
        }
    }

    /// <summary>
    /// Ajusta los FPS cada cuadro según Opciones y el momento: activo (lo elegido en Opciones), reposo (30 si
    /// "Ahorro en reposo" está activo) y segundo plano (15). El movimiento del puntero, el teclado o una animación
    /// que lo pida (<see cref="PerformanceFrameBudget"/>) devuelven el ritmo activo. Si el controlador ignora el
    /// VSync, pasa al límite por software durante la sesión.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class FramePacingGovernor : MonoBehaviour
    {
        private const float InputHoldDuration = 0.5f;
        private const float RefreshCheckInterval = 2f;

        private Vector3 _lastPointerPosition;
        private bool _pointerInitialized;
        private bool _focused;
        private bool _paused;
        private bool _hasPlan;
        private PacingState _state;
        private FramePacingPlan _plan;
        private double _refreshRate;
        private float _nextRefreshCheck;
        private float _measurementStarted;
        private int _measurementFrames;
        private bool _vSyncUnreliable;

        /// <summary>FPS que se esperan ahora mismo (0 = sin tope conocido). El contador de FPS colorea según esto.</summary>
        public static int ExpectedFps { get; private set; }

        /// <summary>El momento en que está el juego (activo, reposo o segundo plano).</summary>
        public static PacingState CurrentState { get; private set; }

        private void Awake()
        {
            _focused = Application.isFocused;
            _refreshRate = Screen.currentResolution.refreshRateRatio.value;
            _lastPointerPosition = Input.mousePosition;
            _pointerInitialized = true;
            PerformanceFrameBudget.RequestFullRate(1f);
            GameSettings.Changed += OnSettingsChanged;
            Apply(PacingState.Active, true);
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (!Application.isEditor && Input.GetKeyDown(KeyCode.F11)) GameDisplaySettings.ToggleFullscreen();
            if (HasInputActivity()) PerformanceFrameBudget.RequestFullRate(InputHoldDuration);

            Apply(CurrentStateAt(now), false);
            CheckEffectiveFrameRate(now);

            if (now < _nextRefreshCheck) return;
            _nextRefreshCheck = now + RefreshCheckInterval;
            GameDisplaySettings.ApplyResolutionBudget();
            double refreshRate = Screen.currentResolution.refreshRateRatio.value;
            if (System.Math.Abs(refreshRate - _refreshRate) <= 0.1d) return;
            _refreshRate = refreshRate;
            Apply(_state, true);
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            if (focused && !_paused) PerformanceFrameBudget.RequestFullRate(1f);
            Apply(CurrentStateAt(Time.realtimeSinceStartup), false);
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (!paused && _focused) PerformanceFrameBudget.RequestFullRate(1f);
            Apply(CurrentStateAt(Time.realtimeSinceStartup), false);
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= OnSettingsChanged;
            OnDemandRendering.renderFrameInterval = 1;
        }

        private void OnSettingsChanged(GameSettingsData settings)
        {
            // Un cambio en Opciones se ve al momento, a ritmo completo.
            PerformanceFrameBudget.RequestFullRate(1f);
            Apply(CurrentStateAt(Time.realtimeSinceStartup), true);
        }

        private PacingState CurrentStateAt(float now)
        {
            if (!_focused || _paused) return PacingState.Background;
            return PerformanceFrameBudget.NeedsFullRate(now) ? PacingState.Active : PacingState.Idle;
        }

        private bool HasInputActivity()
        {
            Vector3 pointerPosition = Input.mousePosition;
            bool pointerMoved = !_pointerInitialized
                                || (pointerPosition - _lastPointerPosition).sqrMagnitude > 0.01f;
            _pointerInitialized = true;
            _lastPointerPosition = pointerPosition;
            return pointerMoved
                   || Input.anyKey
                   || Input.mouseScrollDelta.sqrMagnitude > 0f
                   || Input.touchCount > 0;
        }

        private void Apply(PacingState state, bool force)
        {
            FramePacingPlan plan = GamePerformanceBootstrap.PlanFor(GameSettings.Current, state, _vSyncUnreliable);
            CurrentState = state;
            if (!force && _hasPlan && state == _state && plan.Equals(_plan)) return;
            _hasPlan = true;
            _state = state;
            _plan = plan;
            ExpectedFps = plan.ExpectedFps;
            _refreshRate = GamePerformanceBootstrap.ApplyPacing(plan);
            ResetMeasurement(Time.realtimeSinceStartup);
        }

        private void ResetMeasurement(float now)
        {
            _measurementStarted = now;
            _measurementFrames = 0;
        }

        private void CheckEffectiveFrameRate(float now)
        {
            _measurementFrames++;
            float elapsed = now - _measurementStarted;
            if (elapsed < 1f) return;
            // Some display/driver combinations ignore VSync. Detect actual runaway work.
            int expected = _plan.ExpectedFps > 0 ? _plan.ExpectedFps : Application.targetFrameRate;
            if (!_vSyncUnreliable && QualitySettings.vSyncCount > 0 && expected > 0
                && _measurementFrames / elapsed > expected * 1.25f)
            {
                _vSyncUnreliable = true;
                Apply(_state, true);
                Debug.LogWarning("[DESCENSO_PERF] VSync no limitó los FPS; se activa el límite por software.");
            }
            ResetMeasurement(now);
        }
    }

    internal static class PhysicsQuerySync
    {
        private static uint _transformRevision;
        private static uint _synchronizedRevision;

        public static void Reset()
        {
            _transformRevision = 0;
            _synchronizedRevision = uint.MaxValue;
        }

        public static void MarkTransformsDirty()
        {
            unchecked
            {
                _transformRevision++;
            }
            BoardPointerHitService.Invalidate();
        }

        public static void BeforeQuery()
        {
            if (_synchronizedRevision == _transformRevision) return;
            Physics.SyncTransforms();
            RuntimePerformanceCounters.RecordPhysicsSync();
            _synchronizedRevision = _transformRevision;
        }
    }
}
