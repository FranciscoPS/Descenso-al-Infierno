using UnityEngine;
using UnityEngine.Rendering;

namespace DescensoCartas3D
{
    internal static class GamePerformanceBootstrap
    {
        private const int TargetFramesPerSecond = 60;
        private const int MaximumDesktopRenderHeight = 1080;
        private const float VSyncTolerance = 5f;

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
            ConfigureDesktopResolution();
            ConfigureFramePacing();
            CreateFramePacingGovernor();
        }

        private static void ConfigureDesktopResolution()
        {
            if (Application.isEditor || Application.isMobilePlatform) return;

            int currentWidth = Screen.width;
            int currentHeight = Screen.height;
            if (currentWidth <= 0 || currentHeight <= MaximumDesktopRenderHeight) return;

            float scale = MaximumDesktopRenderHeight / (float)currentHeight;
            int targetWidth = Mathf.Max(2, Mathf.RoundToInt(currentWidth * scale));
            if ((targetWidth & 1) != 0) targetWidth++;
            Screen.SetResolution(targetWidth, MaximumDesktopRenderHeight, Screen.fullScreenMode);
        }

        internal static double ConfigureFramePacing()
        {
            double refreshRate = Screen.currentResolution.refreshRateRatio.value;
            int divisor = refreshRate > 0d
                ? Mathf.Clamp(Mathf.RoundToInt((float)refreshRate / TargetFramesPerSecond), 1, 4)
                : 1;
            float synchronizedRate = refreshRate > 0d ? (float)refreshRate / divisor : 0f;
            bool canUseVSync = !Application.isMobilePlatform
                               && refreshRate > 0d
                               && Mathf.Abs(synchronizedRate - TargetFramesPerSecond) <= VSyncTolerance;

            QualitySettings.vSyncCount = canUseVSync ? divisor : 0;
            Application.targetFrameRate = canUseVSync ? -1 : TargetFramesPerSecond;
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
        private const int IdleRenderInterval = 2;
        private const int BackgroundRenderInterval = 4;
        private const float InputHoldDuration = 0.5f;
        private const float RefreshCheckInterval = 2f;

        private Vector3 _lastPointerPosition;
        private bool _pointerInitialized;
        private bool _focused;
        private bool _paused;
        private int _appliedInterval;
        private double _refreshRate;
        private float _nextRefreshCheck;

        private void Awake()
        {
            _focused = Application.isFocused;
            _refreshRate = Screen.currentResolution.refreshRateRatio.value;
            _lastPointerPosition = Input.mousePosition;
            _pointerInitialized = true;
            PerformanceFrameBudget.RequestFullRate(1f);
            ApplyRenderInterval(1);
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (HasInputActivity()) PerformanceFrameBudget.RequestFullRate(InputHoldDuration);

            int interval = !_focused || _paused
                ? BackgroundRenderInterval
                : PerformanceFrameBudget.NeedsFullRate(now) ? 1 : IdleRenderInterval;
            ApplyRenderInterval(interval);

            if (now < _nextRefreshCheck) return;
            _nextRefreshCheck = now + RefreshCheckInterval;
            double refreshRate = Screen.currentResolution.refreshRateRatio.value;
            if (System.Math.Abs(refreshRate - _refreshRate) <= 0.1d) return;
            _refreshRate = GamePerformanceBootstrap.ConfigureFramePacing();
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            if (focused && !_paused) PerformanceFrameBudget.RequestFullRate(1f);
            ApplyRenderInterval(focused && !_paused ? 1 : BackgroundRenderInterval);
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (!paused && _focused) PerformanceFrameBudget.RequestFullRate(1f);
            ApplyRenderInterval(!paused && _focused ? 1 : BackgroundRenderInterval);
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

        private void ApplyRenderInterval(int interval)
        {
            interval = Mathf.Max(1, interval);
            if (_appliedInterval == interval) return;
            _appliedInterval = interval;
            OnDemandRendering.renderFrameInterval = interval;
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
            _synchronizedRevision = _transformRevision;
        }
    }
}
