using UnityEngine;

namespace DescensoCartas3D
{
    internal static class GamePerformanceBootstrap
    {
        private const int TargetFramesPerSecond = 60;
        private const float VSyncTolerance = 5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Configure()
        {
            PhysicsQuerySync.Reset();
            Physics.simulationMode = SimulationMode.Script;
            ConfigureFramePacing();
        }

        private static void ConfigureFramePacing()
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
        }
    }

    internal static class PhysicsQuerySync
    {
        private static int _synchronizedFrame = -1;
        private static uint _transformRevision;
        private static uint _synchronizedRevision;

        public static void Reset()
        {
            _synchronizedFrame = -1;
            _transformRevision = 0;
            _synchronizedRevision = uint.MaxValue;
        }

        public static void MarkTransformsDirty()
        {
            unchecked
            {
                _transformRevision++;
            }
        }

        public static void BeforeQuery()
        {
            int frame = Time.frameCount;
            if (_synchronizedFrame == frame && _synchronizedRevision == _transformRevision) return;
            Physics.SyncTransforms();
            _synchronizedFrame = frame;
            _synchronizedRevision = _transformRevision;
        }
    }
}
