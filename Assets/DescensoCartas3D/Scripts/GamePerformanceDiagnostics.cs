using System;
using System.Globalization;
using System.Text;
using DescensoCartas3D.Combat;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DescensoCartas3D
{
    internal enum RuntimeUpdateKind
    {
        TableInteraction,
        CardMotion,
        BoardPulse,
        TurnIndicator,
        ItemMotion,
        ActionMenu,
        SlotTooltip,
        MarkTooltip
    }

    internal readonly struct RuntimePerformanceSnapshot
    {
        public readonly long PhysicsSyncs;
        public readonly long Raycasts;
        public readonly long RaycastHits;
        public readonly long TableInteractionTicks;
        public readonly long CardMotionTicks;
        public readonly long BoardPulseTicks;
        public readonly long TurnIndicatorTicks;
        public readonly long ItemMotionTicks;
        public readonly long ActionMenuTicks;
        public readonly long SlotTooltipTicks;
        public readonly long MarkTooltipTicks;

        public RuntimePerformanceSnapshot(
            long physicsSyncs,
            long raycasts,
            long raycastHits,
            long tableInteractionTicks,
            long cardMotionTicks,
            long boardPulseTicks,
            long turnIndicatorTicks,
            long itemMotionTicks,
            long actionMenuTicks,
            long slotTooltipTicks,
            long markTooltipTicks)
        {
            PhysicsSyncs = physicsSyncs;
            Raycasts = raycasts;
            RaycastHits = raycastHits;
            TableInteractionTicks = tableInteractionTicks;
            CardMotionTicks = cardMotionTicks;
            BoardPulseTicks = boardPulseTicks;
            TurnIndicatorTicks = turnIndicatorTicks;
            ItemMotionTicks = itemMotionTicks;
            ActionMenuTicks = actionMenuTicks;
            SlotTooltipTicks = slotTooltipTicks;
            MarkTooltipTicks = markTooltipTicks;
        }
    }

    internal static class RuntimePerformanceCounters
    {
        internal static bool Enabled;
        private static long _physicsSyncs;
        private static long _raycasts;
        private static long _raycastHits;
        private static long _tableInteractionTicks;
        private static long _cardMotionTicks;
        private static long _boardPulseTicks;
        private static long _turnIndicatorTicks;
        private static long _itemMotionTicks;
        private static long _actionMenuTicks;
        private static long _slotTooltipTicks;
        private static long _markTooltipTicks;

        public static void Reset()
        {
            Enabled = false;
            _physicsSyncs = 0;
            _raycasts = 0;
            _raycastHits = 0;
            _tableInteractionTicks = 0;
            _cardMotionTicks = 0;
            _boardPulseTicks = 0;
            _turnIndicatorTicks = 0;
            _itemMotionTicks = 0;
            _actionMenuTicks = 0;
            _slotTooltipTicks = 0;
            _markTooltipTicks = 0;
        }

        public static void RecordPhysicsSync()
        {
            if (!Enabled) return;
            _physicsSyncs++;
        }

        public static void RecordRaycast(int hitCount)
        {
            if (!Enabled) return;
            _raycasts++;
            _raycastHits += Mathf.Max(0, hitCount);
        }

        public static void RecordUpdate(RuntimeUpdateKind kind)
        {
            if (!Enabled) return;
            switch (kind)
            {
                case RuntimeUpdateKind.TableInteraction:
                    _tableInteractionTicks++;
                    break;
                case RuntimeUpdateKind.CardMotion:
                    _cardMotionTicks++;
                    break;
                case RuntimeUpdateKind.BoardPulse:
                    _boardPulseTicks++;
                    break;
                case RuntimeUpdateKind.TurnIndicator:
                    _turnIndicatorTicks++;
                    break;
                case RuntimeUpdateKind.ItemMotion:
                    _itemMotionTicks++;
                    break;
                case RuntimeUpdateKind.ActionMenu:
                    _actionMenuTicks++;
                    break;
                case RuntimeUpdateKind.SlotTooltip:
                    _slotTooltipTicks++;
                    break;
                case RuntimeUpdateKind.MarkTooltip:
                    _markTooltipTicks++;
                    break;
            }
        }

        public static RuntimePerformanceSnapshot Capture()
        {
            return new RuntimePerformanceSnapshot(
                _physicsSyncs,
                _raycasts,
                _raycastHits,
                _tableInteractionTicks,
                _cardMotionTicks,
                _boardPulseTicks,
                _turnIndicatorTicks,
                _itemMotionTicks,
                _actionMenuTicks,
                _slotTooltipTicks,
                _markTooltipTicks);
        }
    }

    internal static class GamePerformanceDiagnosticsBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            RuntimePerformanceCounters.Reset();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            bool requested = Array.Exists(Environment.GetCommandLineArgs(), argument => argument == "-descenso-perf")
                             || Environment.GetEnvironmentVariable("DESCENSO_PERF") == "1";
#if UNITY_EDITOR
            requested |= UnityEditor.EditorPrefs.GetBool("Descenso.PerformanceDiagnostics", false);
#endif
            if (!requested) return;
            RuntimePerformanceCounters.Enabled = true;
            if (UnityEngine.Object.FindAnyObjectByType<GamePerformanceDiagnostics>() != null) return;
            var diagnosticsObject = new GameObject("GamePerformanceDiagnostics");
            UnityEngine.Object.DontDestroyOnLoad(diagnosticsObject);
            diagnosticsObject.AddComponent<GamePerformanceDiagnostics>();
        }
    }

    [DisallowMultipleComponent]
    internal sealed class GamePerformanceDiagnostics : MonoBehaviour
    {
        private struct MetricWindow
        {
            public long Count;
            public double Sum;
            public long Maximum;

            public void Add(long value)
            {
                Count++;
                Sum += value;
                if (value > Maximum) Maximum = value;
            }

            public void Reset()
            {
                Count = 0;
                Sum = 0d;
                Maximum = 0;
            }
        }

        private const float StartupDelay = 1f;
        private const float ReportInterval = 5f;
        private const double NanosecondsToMilliseconds = 0.000001d;

        private readonly StringBuilder _line = new StringBuilder(2048);
        private readonly string _session = Guid.NewGuid().ToString("N").Substring(0, 8);

        private ProfilerRecorder _mainThread;
        private ProfilerRecorder _playerLoop;
        private ProfilerRecorder _editorLoop;
        private ProfilerRecorder _scriptUpdate;
        private ProfilerRecorder _renderThread;
        private ProfilerRecorder _gpuFrame;
        private ProfilerRecorder _waitForPresent;
        private ProfilerRecorder _waitForTarget;
        private ProfilerRecorder _gcAllocated;
        private ProfilerRecorder _batches;
        private ProfilerRecorder _drawCalls;
        private ProfilerRecorder _setPassCalls;
        private ProfilerRecorder _triangles;
        private ProfilerRecorder _canvasBuildBatch;
        private ProfilerRecorder _uiUpdateBatches;
        private ProfilerRecorder _cameraRender;
        private ProfilerRecorder _renderLoopDraw;
        private ProfilerRecorder _physicsSimulate;

        private MetricWindow _mainThreadWindow;
        private MetricWindow _playerLoopWindow;
        private MetricWindow _editorLoopWindow;
        private MetricWindow _scriptUpdateWindow;
        private MetricWindow _renderThreadWindow;
        private MetricWindow _gpuFrameWindow;
        private MetricWindow _waitForPresentWindow;
        private MetricWindow _waitForTargetWindow;
        private MetricWindow _gcAllocatedWindow;
        private MetricWindow _canvasBuildBatchWindow;
        private MetricWindow _uiUpdateBatchesWindow;
        private MetricWindow _cameraRenderWindow;
        private MetricWindow _renderLoopDrawWindow;
        private MetricWindow _physicsSimulateWindow;
        private float _startedAt;
        private float _windowStartedAt;
        private float _startupLogAt;
        private float _deltaTimeSum;
        private float _maximumDeltaTime;
        private int _updateFrames;
        private int _renderFrames;
        private int _inputFrames;
        private int _reportIndex;
        private bool _startupLogged;
        private bool _skipRecorderSample;
        private bool _pointerInitialized;
        private Vector3 _lastPointerPosition;
        private RuntimePerformanceSnapshot _counterBaseline;
        private CombatController _combatController;

        private void Awake()
        {
            _startedAt = Time.realtimeSinceStartup;
            _windowStartedAt = _startedAt;
            _startupLogAt = _startedAt + StartupDelay;
            _lastPointerPosition = Input.mousePosition;
            _pointerInitialized = true;
            _counterBaseline = RuntimePerformanceCounters.Capture();
            _mainThread = StartRecorder(ProfilerCategory.Internal, "Main Thread");
            _playerLoop = StartRecorder(ProfilerCategory.Internal, "PlayerLoop");
            _editorLoop = StartRecorder(ProfilerCategory.Internal, "EditorLoop");
            _scriptUpdate = StartRecorder(ProfilerCategory.Scripts, "Update.ScriptRunBehaviourUpdate");
            if (!_scriptUpdate.Valid) _scriptUpdate = StartRecorder(ProfilerCategory.Scripts, "ScriptRunBehaviourUpdate");
            _renderThread = StartRecorder(ProfilerCategory.Internal, "Render Thread");
            _gpuFrame = StartRecorder(ProfilerCategory.Render, "GPU Frame Time");
            _waitForPresent = StartRecorder(ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread");
            _waitForTarget = StartRecorder(ProfilerCategory.Internal, "WaitForTargetFPS");
            _gcAllocated = StartRecorder(ProfilerCategory.Memory, "GC Allocated In Frame");
            _batches = StartRecorder(ProfilerCategory.Render, "Batches Count");
            _drawCalls = StartRecorder(ProfilerCategory.Render, "Draw Calls Count");
            _setPassCalls = StartRecorder(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = StartRecorder(ProfilerCategory.Render, "Triangles Count");
            _canvasBuildBatch = StartRecorder(ProfilerCategory.Gui, "Canvas.BuildBatch");
            _uiUpdateBatches = StartRecorder(ProfilerCategory.Gui, "UGUI.Rendering.UpdateBatches");
            _cameraRender = StartRecorder(ProfilerCategory.Render, "Camera.Render");
            _renderLoopDraw = StartRecorder(ProfilerCategory.Render, "RenderLoop.Draw");
            _physicsSimulate = StartRecorder(ProfilerCategory.Physics, "Physics.Simulate");
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            float deltaTime = Time.unscaledDeltaTime;
            _updateFrames++;
            _deltaTimeSum += deltaTime;
            if (deltaTime > _maximumDeltaTime) _maximumDeltaTime = deltaTime;
            if (OnDemandRendering.willCurrentFrameRender) _renderFrames++;
            if (HasInputActivity()) _inputFrames++;

            if (_skipRecorderSample)
            {
                _skipRecorderSample = false;
            }
            else
            {
                Accumulate(_mainThread, ref _mainThreadWindow);
                Accumulate(_playerLoop, ref _playerLoopWindow);
                Accumulate(_editorLoop, ref _editorLoopWindow);
                Accumulate(_scriptUpdate, ref _scriptUpdateWindow);
                Accumulate(_renderThread, ref _renderThreadWindow);
                Accumulate(_gpuFrame, ref _gpuFrameWindow);
                Accumulate(_waitForPresent, ref _waitForPresentWindow);
                Accumulate(_waitForTarget, ref _waitForTargetWindow);
                Accumulate(_gcAllocated, ref _gcAllocatedWindow);
                Accumulate(_canvasBuildBatch, ref _canvasBuildBatchWindow);
                Accumulate(_uiUpdateBatches, ref _uiUpdateBatchesWindow);
                Accumulate(_cameraRender, ref _cameraRenderWindow);
                Accumulate(_renderLoopDraw, ref _renderLoopDrawWindow);
                Accumulate(_physicsSimulate, ref _physicsSimulateWindow);
            }

            if (!_startupLogged && now >= _startupLogAt)
            {
                LogStartup();
                _startupLogged = true;
                _skipRecorderSample = true;
            }

            if (now - _windowStartedAt < ReportInterval) return;
            LogReport(now);
            ResetWindow(now);
            _skipRecorderSample = true;
        }

        private void OnDestroy()
        {
            RuntimePerformanceCounters.Enabled = false;
            DisposeRecorder(ref _mainThread);
            DisposeRecorder(ref _playerLoop);
            DisposeRecorder(ref _editorLoop);
            DisposeRecorder(ref _scriptUpdate);
            DisposeRecorder(ref _renderThread);
            DisposeRecorder(ref _gpuFrame);
            DisposeRecorder(ref _waitForPresent);
            DisposeRecorder(ref _waitForTarget);
            DisposeRecorder(ref _gcAllocated);
            DisposeRecorder(ref _batches);
            DisposeRecorder(ref _drawCalls);
            DisposeRecorder(ref _setPassCalls);
            DisposeRecorder(ref _triangles);
            DisposeRecorder(ref _canvasBuildBatch);
            DisposeRecorder(ref _uiUpdateBatches);
            DisposeRecorder(ref _cameraRender);
            DisposeRecorder(ref _renderLoopDraw);
            DisposeRecorder(ref _physicsSimulate);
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

        private void LogStartup()
        {
            Resolution display = Screen.currentResolution;
            Camera camera = Camera.main;
            _combatController = UnityEngine.Object.FindAnyObjectByType<CombatController>();
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Graphic[] graphics = UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            string pipeline = GraphicsSettings.currentRenderPipeline != null
                ? GraphicsSettings.currentRenderPipeline.GetType().Name
                : "BuiltIn";

            _line.Clear();
            _line.Append("[DESCENSO_PERF][START]")
                .Append(" session=").Append(_session)
                .Append(" policy=adaptive-60-30-15")
                .Append(" runtime=").Append(Application.isEditor ? "Editor" : "Player")
                .Append(" development=").Append(Debug.isDebugBuild ? 1 : 0)
                .Append(" platform=").Append(Application.platform)
                .Append(" unity=").Append(Application.unityVersion)
                .Append(" screen=").Append(Screen.width).Append('x').Append(Screen.height)
                .Append(" display=").Append(display.width).Append('x').Append(display.height)
                .Append(" refreshHz=").Append(Format(display.refreshRateRatio.value))
                .Append(" fullscreen=").Append(Screen.fullScreenMode)
                .Append(" dpi=").Append(Format(Screen.dpi))
                .Append(" quality=").Append(QualitySettings.names[QualitySettings.GetQualityLevel()])
                .Append(" vSync=").Append(QualitySettings.vSyncCount)
                .Append(" targetFps=").Append(Application.targetFrameRate)
                .Append(" renderInterval=").Append(OnDemandRendering.renderFrameInterval)
                .Append(" effectiveRenderFps=").Append(OnDemandRendering.effectiveRenderFrameRate)
                .Append(" physics=").Append(Physics.simulationMode)
                .Append(" aa=").Append(QualitySettings.antiAliasing)
                .Append(" pipeline=").Append(pipeline)
                .Append(" canvases=").Append(canvases.Length)
                .Append(" graphics=").Append(graphics.Length)
                .Append(" cpuCores=").Append(SystemInfo.processorCount)
                .Append(" ramMB=").Append(SystemInfo.systemMemorySize)
                .Append(" gpu=\"").Append(SystemInfo.graphicsDeviceName).Append('"')
                .Append(" gpuApi=").Append(SystemInfo.graphicsDeviceType)
                .Append(" gpuMemoryMB=").Append(SystemInfo.graphicsMemorySize)
                .Append(" gpuThreaded=").Append(SystemInfo.graphicsMultiThreaded ? 1 : 0)
                .Append(" instancing=").Append(SystemInfo.supportsInstancing ? 1 : 0)
                .Append(" profilerMarkers=")
                .Append(_mainThread.Valid ? 'M' : '-')
                .Append(_playerLoop.Valid ? 'L' : '-')
                .Append(_editorLoop.Valid ? 'E' : '-')
                .Append(_scriptUpdate.Valid ? 'S' : '-')
                .Append(_renderThread.Valid ? 'R' : '-')
                .Append(_gpuFrame.Valid ? 'G' : '-')
                .Append(_waitForPresent.Valid ? 'P' : '-')
                .Append(_waitForTarget.Valid ? 'T' : '-')
                .Append(_gcAllocated.Valid ? 'A' : '-')
                .Append(_canvasBuildBatch.Valid ? 'C' : '-')
                .Append(_uiUpdateBatches.Valid ? 'U' : '-')
                .Append(_cameraRender.Valid ? 'K' : '-')
                .Append(_renderLoopDraw.Valid ? 'D' : '-')
                .Append(_physicsSimulate.Valid ? 'F' : '-');

            if (camera != null)
            {
                _line.Append(" cameraPixels=").Append(camera.pixelWidth).Append('x').Append(camera.pixelHeight)
                    .Append(" cameraPath=").Append(camera.actualRenderingPath)
                    .Append(" cameraHDR=").Append(camera.allowHDR ? 1 : 0)
                    .Append(" cameraMSAA=").Append(camera.allowMSAA ? 1 : 0)
                    .Append(" cameraDynamicRes=").Append(camera.allowDynamicResolution ? 1 : 0)
                    .Append(" cameraTarget=").Append(camera.targetTexture != null ? "Texture" : "Screen");
            }

            WriteLine();
        }

        private void LogReport(float now)
        {
            float elapsed = Mathf.Max(0.001f, now - _windowStartedAt);
            RuntimePerformanceSnapshot current = RuntimePerformanceCounters.Capture();
            long gcTotal = (long)_gcAllocatedWindow.Sum;
            if (_combatController == null) _combatController = UnityEngine.Object.FindAnyObjectByType<CombatController>();
            CombatSession session = _combatController != null ? _combatController.Session : null;

            _line.Clear();
            _line.Append("[DESCENSO_PERF][SAMPLE]")
                .Append(" session=").Append(_session)
                .Append(" n=").Append(++_reportIndex)
                .Append(" t=").Append(Format(now - _startedAt))
                .Append(" phase=").Append(session != null ? session.Phase.ToString() : "Preparation")
                .Append(" round=").Append(session != null ? session.Round : 0)
                .Append(" heroes=").Append(session != null ? session.Heroes.Count : 0)
                .Append(" items=").Append(session != null ? session.Items.Count : 0)
                .Append(" window=").Append(Format(elapsed))
                .Append(" updateHz=").Append(Format(_updateFrames / elapsed))
                .Append(" renderEligibleHz=").Append(Format(_renderFrames / elapsed))
                .Append(" inputFrames=").Append(_inputFrames)
                .Append(" deltaAvgMs=").Append(Format(_deltaTimeSum * 1000f / Mathf.Max(1, _updateFrames)))
                .Append(" deltaMaxMs=").Append(Format(_maximumDeltaTime * 1000f))
                .Append(" mainAvgMs=").Append(FormatTimeAverage(_mainThreadWindow))
                .Append(" mainMaxMs=").Append(FormatTimeMaximum(_mainThreadWindow))
                .Append(" playerLoopAvgMs=").Append(FormatTimeAverage(_playerLoopWindow))
                .Append(" playerLoopMaxMs=").Append(FormatTimeMaximum(_playerLoopWindow))
                .Append(" editorLoopAvgMs=").Append(FormatTimeAverage(_editorLoopWindow))
                .Append(" scriptsAvgMs=").Append(FormatTimeAverage(_scriptUpdateWindow))
                .Append(" scriptsMaxMs=").Append(FormatTimeMaximum(_scriptUpdateWindow))
                .Append(" renderThreadAvgMs=").Append(FormatTimeAverage(_renderThreadWindow))
                .Append(" gpuAvgMs=").Append(FormatTimeAverage(_gpuFrameWindow))
                .Append(" gpuMaxMs=").Append(FormatTimeMaximum(_gpuFrameWindow))
                .Append(" waitPresentAvgMs=").Append(FormatTimeAverage(_waitForPresentWindow))
                .Append(" waitTargetAvgMs=").Append(FormatTimeAverage(_waitForTargetWindow))
                .Append(" gcAvgB=").Append(FormatAverage(_gcAllocatedWindow))
                .Append(" gcMaxB=").Append(_gcAllocatedWindow.Count > 0 ? _gcAllocatedWindow.Maximum.ToString(CultureInfo.InvariantCulture) : "NA")
                .Append(" gcTotalKB=").Append(Format(gcTotal / 1024d))
                .Append(" monoMB=").Append(Format(Profiler.GetMonoUsedSizeLong() / 1048576d))
                .Append(" allocatedMB=").Append(Format(Profiler.GetTotalAllocatedMemoryLong() / 1048576d))
                .Append(" batches=").Append(FormatLast(_batches))
                .Append(" draws=").Append(FormatLast(_drawCalls))
                .Append(" setPass=").Append(FormatLast(_setPassCalls))
                .Append(" triangles=").Append(FormatLast(_triangles))
                .Append(" canvasBuildAvgMs=").Append(FormatTimeAverage(_canvasBuildBatchWindow))
                .Append(" canvasBuildMaxMs=").Append(FormatTimeMaximum(_canvasBuildBatchWindow))
                .Append(" uiBatchesAvgMs=").Append(FormatTimeAverage(_uiUpdateBatchesWindow))
                .Append(" cameraRenderAvgMs=").Append(FormatTimeAverage(_cameraRenderWindow))
                .Append(" renderLoopAvgMs=").Append(FormatTimeAverage(_renderLoopDrawWindow))
                .Append(" physicsSimAvgMs=").Append(FormatTimeAverage(_physicsSimulateWindow))
                .Append(" screen=").Append(Screen.width).Append('x').Append(Screen.height)
                .Append(" vSync=").Append(QualitySettings.vSyncCount)
                .Append(" targetFps=").Append(Application.targetFrameRate)
                .Append(" renderInterval=").Append(OnDemandRendering.renderFrameInterval)
                .Append(" effectiveRenderFps=").Append(OnDemandRendering.effectiveRenderFrameRate)
                .Append(" focused=").Append(Application.isFocused ? 1 : 0)
                .Append(" physicsSyncs=").Append(current.PhysicsSyncs - _counterBaseline.PhysicsSyncs)
                .Append(" raycasts=").Append(current.Raycasts - _counterBaseline.Raycasts)
                .Append(" raycastHits=").Append(current.RaycastHits - _counterBaseline.RaycastHits)
                .Append(" ticksTable=").Append(current.TableInteractionTicks - _counterBaseline.TableInteractionTicks)
                .Append(" ticksCardMotion=").Append(current.CardMotionTicks - _counterBaseline.CardMotionTicks)
                .Append(" ticksBoardPulse=").Append(current.BoardPulseTicks - _counterBaseline.BoardPulseTicks)
                .Append(" ticksTurnIndicator=").Append(current.TurnIndicatorTicks - _counterBaseline.TurnIndicatorTicks)
                .Append(" ticksItemMotion=").Append(current.ItemMotionTicks - _counterBaseline.ItemMotionTicks)
                .Append(" ticksActionMenu=").Append(current.ActionMenuTicks - _counterBaseline.ActionMenuTicks)
                .Append(" ticksSlotTooltip=").Append(current.SlotTooltipTicks - _counterBaseline.SlotTooltipTicks)
                .Append(" ticksMarkTooltip=").Append(current.MarkTooltipTicks - _counterBaseline.MarkTooltipTicks);

            WriteLine();
        }

        private void ResetWindow(float now)
        {
            _windowStartedAt = now;
            _deltaTimeSum = 0f;
            _maximumDeltaTime = 0f;
            _updateFrames = 0;
            _renderFrames = 0;
            _inputFrames = 0;
            _counterBaseline = RuntimePerformanceCounters.Capture();
            _mainThreadWindow.Reset();
            _playerLoopWindow.Reset();
            _editorLoopWindow.Reset();
            _scriptUpdateWindow.Reset();
            _renderThreadWindow.Reset();
            _gpuFrameWindow.Reset();
            _waitForPresentWindow.Reset();
            _waitForTargetWindow.Reset();
            _gcAllocatedWindow.Reset();
            _canvasBuildBatchWindow.Reset();
            _uiUpdateBatchesWindow.Reset();
            _cameraRenderWindow.Reset();
            _renderLoopDrawWindow.Reset();
            _physicsSimulateWindow.Reset();
        }

        private void WriteLine()
        {
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", _line.ToString());
        }

        private static ProfilerRecorder StartRecorder(ProfilerCategory category, string marker)
        {
            try
            {
                return ProfilerRecorder.StartNew(category, marker, 1);
            }
            catch
            {
                return default;
            }
        }

        private static void Accumulate(ProfilerRecorder recorder, ref MetricWindow window)
        {
            if (!recorder.Valid || recorder.Count == 0) return;
            window.Add(recorder.LastValue);
        }

        private static void DisposeRecorder(ref ProfilerRecorder recorder)
        {
            if (recorder.Valid) recorder.Dispose();
            recorder = default;
        }

        private static string FormatTimeAverage(MetricWindow window)
        {
            return window.Count > 0 ? Format(window.Sum / window.Count * NanosecondsToMilliseconds) : "NA";
        }

        private static string FormatTimeMaximum(MetricWindow window)
        {
            return window.Count > 0 ? Format(window.Maximum * NanosecondsToMilliseconds) : "NA";
        }

        private static string FormatAverage(MetricWindow window)
        {
            return window.Count > 0 ? Format(window.Sum / window.Count) : "NA";
        }

        private static string FormatLast(ProfilerRecorder recorder)
        {
            return recorder.Valid && recorder.Count > 0
                ? recorder.LastValue.ToString(CultureInfo.InvariantCulture)
                : "NA";
        }

        private static string Format(double value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
