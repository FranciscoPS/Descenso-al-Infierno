#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DescensoCartas3D;
using DescensoCartas3D.Combat;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class PerformanceProbe : MonoBehaviour
{
    public static Action<bool> Finished;
    private readonly Stack<IEnumerator> routines = new Stack<IEnumerator>();
    private FramePacingGovernor governor;
    private CombatController controller;
    private CombatFeedbackVfx feedback;
    private int errors;
    private void Start()
    {
        Application.logMessageReceived += OnLog;
        routines.Push(Run());
    }
    private void OnLog(string text, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
    }
    private void Update()
    {
        try
        {
            while (routines.Count > 0)
            {
                IEnumerator routine = routines.Peek();
                if (!routine.MoveNext()) { routines.Pop(); continue; }
                if (routine.Current is IEnumerator nested) { routines.Push(nested); continue; }
                return;
            }
            enabled = false;
            Require(errors == 0, "Runtime logged errors: " + errors);
            Debug.Log("[PerformanceProbe] ALL PASS");
            Finished?.Invoke(true);
        }
        catch (Exception exception)
        {
            enabled = false;
            Debug.LogException(exception);
            Finished?.Invoke(false);
        }
    }
    private IEnumerator Run()
    {
        governor = Object.FindAnyObjectByType<FramePacingGovernor>();
        Require(governor != null, "Missing pacing governor");
        Require(Object.FindAnyObjectByType<GamePerformanceDiagnostics>() == null, "Diagnostics must be opt-in");
        governor.SendMessage("OnApplicationFocus", true);
        yield return Delay(2f);
        PerformanceFrameBudget.Reset();
        yield return Delay(0.3f);
        yield return Measure("idle", 30);
        PerformanceFrameBudget.RequestFullRate(4f);
        yield return Delay(0.3f);
        yield return Measure("active", 60);
        governor.SendMessage("OnApplicationFocus", false);
        yield return Delay(0.3f);
        yield return Measure("background", 15);
        governor.SendMessage("OnApplicationFocus", true);
        governor.SendMessage("OnApplicationPause", true);
        yield return Delay(0.3f);
        Require(Application.targetFrameRate == 15, "Pause budget");
        governor.SendMessage("OnApplicationPause", false);
        yield return null;
        Require(Application.targetFrameRate == 60, "Resume must wake to full rate");
        // Exercise the safety fallback with a synthetic ignored-VSync measurement.
        var privateFields = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(FramePacingGovernor).GetField("_measurementStarted", privateFields).SetValue(governor, Time.realtimeSinceStartup - 2f);
        typeof(FramePacingGovernor).GetField("_measurementFrames", privateFields).SetValue(governor, 1000);
        QualitySettings.vSyncCount = 4;
        typeof(FramePacingGovernor).GetMethod("CheckEffectiveFrameRate", privateFields).Invoke(governor, new object[] { Time.realtimeSinceStartup });
        Require(QualitySettings.vSyncCount == 0 && Application.targetFrameRate == 60, "Ignored VSync must fall back to software");
        Debug.Log("[PerformanceProbe] Ignored-VSync safety fallback PASS");
        ValidateBuffers();
        yield return ValidateVisuals();
        yield return SetupCombat();
        HeroCombatantState hero = controller.Session.Heroes[0];
        Method("BindLock").Invoke(feedback, new object[] { hero, true });
        yield return Delay(2f);
        yield return Measure("persistent-chain", 30);
        Capture("persistent-chain");
        Method("BreakLock").Invoke(feedback, new object[] { hero, true });
        yield return Delay(0.2f);
        Require(Application.targetFrameRate == 60, "Breaking a chain must animate at full rate");
        yield return Delay(2f);
        yield return Measure("chain-cleared", 30);
        controller.ChooseBasicAttack();
        PendingRoll pending = controller.Session.PendingRoll;
        Require(pending != null, "Attack must produce a physical roll");
        float deadline = Time.realtimeSinceStartup + 40f;
        bool capturedDice = false;
        while (!pending.Roll.IsResolved || controller.IsPresentationBusy)
        {
            Require(Time.realtimeSinceStartup < deadline, "Dice presentation timeout");
            if (!capturedDice && Time.realtimeSinceStartup > deadline - 38f)
            {
                Capture("physical-dice");
                capturedDice = true;
            }
            yield return null;
        }
        Require(pending.Roll.Total > 0, "Physical roll result");
        controller.ConfirmRoll();
        yield return Delay(0.15f);
        Capture("windup");
        yield return WaitForCombat();
        Debug.Log("[PerformanceProbe] Physical attack, dice, VFX impact and result PASS");
        yield return Measure("post-impact", 30);
        yield return ValidateTenDice();
        yield return ValidateDiceRetry();
    }
    private IEnumerator Measure(string label, int expected)
    {
        float start = Time.realtimeSinceStartup;
        int frames = 0;
        while (Time.realtimeSinceStartup - start < 2f) { frames++; yield return null; }
        float rate = frames / (Time.realtimeSinceStartup - start);
        Debug.Log($"[PerformanceProbe] {label} updateHz={rate:F2} target={Application.targetFrameRate} vSync={QualitySettings.vSyncCount}");
        Require(Application.targetFrameRate == expected, label + " wrong configured budget");
        Require(rate <= expected * 1.20f, label + " actual rate exceeds budget");
        // Headless Editor scheduling may run slower; the performance invariant is the upper bound.
    }
    private void ValidateBuffers()
    {
        var buffer = new VfxQuadBuffer();
        buffer.Sprite(VfxTexture.Dot, true, Vector2.zero, 10, Color.white);
        buffer.Sprite(VfxTexture.Link, false, Vector2.one, 12, Color.red);
        buffer.Sprite(VfxTexture.Dot, true, Vector2.one, 0, Color.white);
        Require(buffer.GetLayer(VfxTexture.Dot, true).Count == 1, "Invisible particles must be rejected");
        Require(buffer.GetLayer(VfxTexture.Link, false).Count == 1 && buffer.GetLayer(VfxTexture.Link, true) == null, "Layer routing");
        var go = new GameObject("GeometryProbe", typeof(RectTransform), typeof(CanvasRenderer), typeof(CombatVfxGraphic));
        var graphic = go.GetComponent<CombatVfxGraphic>();
        graphic.Buffer = buffer;
        graphic.ConfigureLayer(VfxTexture.Dot, true);
        int dirty = 0;
        graphic.RegisterDirtyVerticesCallback(() => dirty++);
        graphic.RefreshGeometry();
        buffer.Clear();
        graphic.RefreshGeometry();
        int before = dirty;
        graphic.RefreshGeometry();
        Require(before == 2 && dirty == before, "Empty layers should clear once and stop rebuilding");
        Object.Destroy(go);
        Debug.Log("[PerformanceProbe] VFX routing, invisible particles and empty-layer invalidation PASS");
    }
    private IEnumerator ValidateVisuals()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var fx = CombatantVisualFx.Ensure(go.transform);
        fx.SetTint(Color.red, 0.8f, 0.05f);
        yield return Delay(0.2f);
        fx.Flash(Color.white, 0.1f);
        fx.Hop(0.2f, 0.1f);
        yield return Delay(0.3f);
        Require(go.transform.position.sqrMagnitude < 0.0001f, "Reaction must restore pose");
        fx.ResetAll();
        Object.Destroy(go);
        Debug.Log("[PerformanceProbe] Tint, flash and motion restore PASS");
    }
    private IEnumerator SetupCombat()
    {
        controller = Object.FindAnyObjectByType<CombatController>();
        feedback = controller.GetComponent<CombatFeedbackVfx>();
        BoardManager3D board = Object.FindAnyObjectByType<BoardManager3D>();
        Card3D[] cards = Object.FindObjectsByType<Card3D>(FindObjectsSortMode.None).OrderBy(c => c.CardKey).ToArray();
        for (int i = 0; i < 3; i++)
        {
            Require(board.TryPlace(cards[i], board.Slots[i]), "Card placement");
            cards[i].SetTargetImmediate(board.Slots[i].PlacePoint, board.Slots[i].PlaceRotation);
        }
        Object.FindAnyObjectByType<ReadyController>().SendMessage("OnReadyPressed");
        yield return WaitForCombat();
    }
    private IEnumerator WaitForCombat()
    {
        float deadline = Time.realtimeSinceStartup + 50f;
        while (controller.IsPresentationBusy || controller.Session.Phase == CombatPhase.ItemReward)
        {
            if (!controller.IsPresentationBusy && controller.Session.Phase == CombatPhase.ItemReward)
                controller.AcceptItemReward(0);
            Require(Time.realtimeSinceStartup < deadline, "Combat presentation timeout");
            yield return null;
        }
        yield return Delay(1f);
    }
    private IEnumerator ValidateTenDice()
    {
        var go = new GameObject("TenDiceProbe", typeof(RectTransform), typeof(RawImage), typeof(CombatDiceView));
        var view = go.GetComponent<CombatDiceView>();
        bool settled = false;
        view.Begin(new DiceSpec(10, 10), Color.yellow, values => settled = values.Count == 10);
        float deadline = Time.realtimeSinceStartup + 40f;
        while (view.IsBusy)
        {
            Require(Time.realtimeSinceStartup < deadline && !view.HasFailed, "10d10 timed out");
            yield return null;
        }
        Require(settled, "10d10 result missing");
        yield return Delay(1f);
        Require(!(bool)typeof(CombatDiceView).GetField("_renderDirty", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view), "Settled dice must stop rendering");
        view.Clear();
        Require(go.GetComponent<RawImage>().texture == null, "Dice texture must release");
        Object.Destroy(go);
        Debug.Log("[PerformanceProbe] 10d10, stopped preview rendering and texture cleanup PASS");
    }
    private IEnumerator ValidateDiceRetry()
    {
        var roll = new DiceRoll(new DiceSpec(2, 6));
        roll.AddModifier("Prueba", 4);
        roll.Multiply(2);
        int callbacks = 0, retries = 0;
        CombatDiceStageUI stage = null;
        Action begin = () => stage.Begin("Prueba", "REINTENTO MANUAL", roll, Color.yellow, faces =>
        {
            callbacks++;
            Require(roll.TrySetPhysicalFaces(roll.Revision, faces), "Retry result must resolve the same roll");
        });
        stage = CombatDiceStageUI.Create(CombatUIFactory.FindOrCreateCanvas(), () => { retries++; begin(); });
        FieldInfo arenaField = typeof(CombatDiceView).GetField("_arena", BindingFlags.Instance | BindingFlags.NonPublic);
        begin();
        float deadline = Time.realtimeSinceStartup + 8f;
        while (arenaField.GetValue(stage.DiceView) == null)
        {
            Require(Time.realtimeSinceStartup < deadline, "Retry stage did not open");
            yield return null;
        }
        var failedArena = (PhysicalDiceArena)arenaField.GetValue(stage.DiceView);
        foreach (Rigidbody body in failedArena.Bodies)
        {
            body.position = PhysicalDiceArena.Origin + Vector3.up * 2f;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.Sleep();
        }
        for (int step = 0; step < 1201; step++) failedArena.Step();
        yield return Delay(0.3f);
        Require(stage.HasFailed && !stage.IsBusy && !roll.IsResolved && callbacks == 0 && retries == 0,
            "A failed roll must wait for the user without delivering a result");
        Require(ReferenceEquals(arenaField.GetValue(stage.DiceView), failedArena), "Failed dice must not restart themselves");
        var retry = (Button)typeof(CombatDiceStageUI).GetField("_retry", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
        Require(retry.gameObject.activeInHierarchy, "Failed roll must show its retry button");
        retry.onClick.Invoke();
        Require(retries == 1, "Retry click was not delivered");
        deadline = Time.realtimeSinceStartup + 8f;
        while (arenaField.GetValue(stage.DiceView) == null)
        {
            Require(Time.realtimeSinceStartup < deadline, "Retry did not start a new physical tray");
            yield return null;
        }
        var retryArena = (PhysicalDiceArena)arenaField.GetValue(stage.DiceView);
        Require(!ReferenceEquals(retryArena, failedArena), "Explicit retry must create a fresh tray");
        for (int i = 0; i < retryArena.Bodies.Count; i++)
        {
            Rigidbody body = retryArena.Bodies[i];
            body.rotation = Quaternion.identity;
            body.position = PhysicalDiceArena.Origin + new Vector3(i * 2f - 1f,
                -retryArena.Geometry.LowestPoint(Vector3.zero, body.rotation), 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.Sleep();
        }
        for (int step = 0; step < 36; step++) retryArena.Step();
        while (!stage.IsComplete)
        {
            Require(Time.realtimeSinceStartup < deadline, "Retried dice did not finish their presentation");
            yield return null;
        }
        Require(callbacks == 1 && roll.IsResolved && roll.Total == (roll.FaceTotal + 4) * 2,
            "Explicit retry must resolve once and preserve modifiers");
        stage.Clear();
        Object.Destroy(stage.gameObject);
        Debug.Log("[PerformanceProbe] Failed dice wait for explicit retry; button, result callback and modifiers PASS");
    }
    private static MethodInfo Method(string name) => typeof(CombatFeedbackVfx).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
    private void Capture(string name)
    {
        Camera camera = Camera.main;
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var oldCameras = canvases.Select(c => c.worldCamera).ToArray();
        var oldDistances = canvases.Select(c => c.planeDistance).ToArray();
        const int width = 1920, height = 1080;
        var rt = new RenderTexture(width, height, 24);
        var oldTarget = camera.targetTexture;
        var previous = RenderTexture.active;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt;
            foreach (Canvas canvas in canvases)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
            }
            Canvas.ForceUpdateCanvases();
            feedback.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            System.IO.Directory.CreateDirectory("Logs/PerformanceCaptures");
            System.IO.File.WriteAllBytes("Logs/PerformanceCaptures/" + name + ".png", texture.EncodeToPNG());
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].renderMode = RenderMode.ScreenSpaceOverlay;
                canvases[i].worldCamera = oldCameras[i];
                canvases[i].planeDistance = oldDistances[i];
            }
            camera.targetTexture = oldTarget;
            RenderTexture.active = previous;
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(texture);
        }
    }
    private static IEnumerator Delay(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
