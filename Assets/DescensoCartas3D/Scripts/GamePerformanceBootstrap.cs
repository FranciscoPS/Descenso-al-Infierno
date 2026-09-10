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
            ConfigureFramePacing();
            CreateFramePacingGovernor();
        }

        internal static double ConfigureFramePacing(int target = GamePerformancePolicy.ActiveFps, bool softwareOnly = false)
        {
            double refreshRate = Screen.currentResolution.refreshRateRatio.value;
            // Game View has its own VSync switch; quality VSync alone did not cap the Editor.
            QualitySettings.vSyncCount = GamePerformancePolicy.VSyncDivisor(refreshRate, target,
                Application.isEditor || Application.isMobilePlatform || softwareOnly);
            // Keep a finite fallback even when the Player currently uses hardware pacing.
            Application.targetFrameRate = target;
            OnDemandRendering.renderFrameInterval = 1;
            return refreshRate;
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
            float scale = Mathf.Min(1f, 1920f / width, 1200f / height);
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

    [DisallowMultipleComponent]
    internal sealed class FramePacingGovernor : MonoBehaviour
    {
        private const float InputHoldDuration = 0.5f;
        private const float RefreshCheckInterval = 2f;

        private Vector3 _lastPointerPosition;
        private bool _pointerInitialized;
        private bool _focused;
        private bool _paused;
        private int _appliedTarget;
        private double _refreshRate;
        private float _nextRefreshCheck;
        private float _measurementStarted;
        private int _measurementFrames;
        private bool _softwareOnly;
        private bool _nativeResolution;

        private void Awake()
        {
            _focused = Application.isFocused;
            _refreshRate = Screen.currentResolution.refreshRateRatio.value;
            _lastPointerPosition = Input.mousePosition;
            _pointerInitialized = true;
            _nativeResolution = System.Array.Exists(System.Environment.GetCommandLineArgs(),
                argument => argument == "-descenso-native-resolution");
            PerformanceFrameBudget.RequestFullRate(1f);
            ApplyTarget(GamePerformancePolicy.ActiveFps);
            ApplyResolutionBudget();
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (HasInputActivity()) PerformanceFrameBudget.RequestFullRate(InputHoldDuration);

            int target = !_focused || _paused
                ? GamePerformancePolicy.BackgroundFps
                : PerformanceFrameBudget.NeedsFullRate(now) ? GamePerformancePolicy.ActiveFps : GamePerformancePolicy.IdleFps;
            ApplyTarget(target);
            CheckEffectiveFrameRate(now);

            if (now < _nextRefreshCheck) return;
            _nextRefreshCheck = now + RefreshCheckInterval;
            ApplyResolutionBudget();
            double refreshRate = Screen.currentResolution.refreshRateRatio.value;
            if (System.Math.Abs(refreshRate - _refreshRate) <= 0.1d) return;
            _refreshRate = GamePerformanceBootstrap.ConfigureFramePacing(_appliedTarget, _softwareOnly);
            ResetMeasurement(now);
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            if (focused && !_paused) PerformanceFrameBudget.RequestFullRate(1f);
            ApplyTarget(focused && !_paused ? GamePerformancePolicy.ActiveFps : GamePerformancePolicy.BackgroundFps);
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (!paused && _focused) PerformanceFrameBudget.RequestFullRate(1f);
            ApplyTarget(!paused && _focused ? GamePerformancePolicy.ActiveFps : GamePerformancePolicy.BackgroundFps);
        }

        private void OnDestroy()
        {
            OnDemandRendering.renderFrameInterval = 1;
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

        private void ApplyTarget(int target)
        {
            if (_appliedTarget == target) return;
            _appliedTarget = target;
            _refreshRate = GamePerformanceBootstrap.ConfigureFramePacing(target, _softwareOnly);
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
            if (!_softwareOnly && QualitySettings.vSyncCount > 0 && _measurementFrames / elapsed > _appliedTarget * 1.25f)
            {
                _softwareOnly = true;
                _refreshRate = GamePerformanceBootstrap.ConfigureFramePacing(_appliedTarget, true);
                Debug.LogWarning("[DESCENSO_PERF] VSync no limitó los FPS; se activa el límite por software.");
            }
            ResetMeasurement(now);
        }

        private void ApplyResolutionBudget()
        {
            // Screen.SetResolution does not size the Editor Game View. Leave windowed user sizing alone.
            if (Application.isEditor || !Application.isFocused || _nativeResolution || !Screen.fullScreen) return;
            Vector2Int size = GamePerformancePolicy.FitResolution(Screen.width, Screen.height);
            if (size.x <= 0 || (size.x == Screen.width && size.y == Screen.height)) return;
            Screen.SetResolution(size.x, size.y, Screen.fullScreenMode);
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
