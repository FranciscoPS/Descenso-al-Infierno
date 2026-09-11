using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DescensoCartas3D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Copied into the isolated validation build only. Never included in production Assets.
public sealed class DisplayProbe : MonoBehaviour
{
    private static bool Native => Array.Exists(Environment.GetCommandLineArgs(), a => a == "-descenso-native-resolution");
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        if (Application.isEditor || !Array.Exists(Environment.GetCommandLineArgs(), a => a == "-descenso-validate-display")) return;
        Application.runInBackground = true;
        new GameObject("DisplayProbe").AddComponent<DisplayProbe>();
    }

    private IEnumerator Start()
    {
        Application.logMessageReceived += (_, __, type) =>
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) Application.Quit(1);
        };
        yield return new WaitForSecondsRealtime(3f);
        bool startsWindowed = GameDisplaySettings.RequestsWindow(Environment.GetCommandLineArgs());
        Check(!startsWindowed, "startup");
        GameDisplaySettings.ToggleFullscreen();
        yield return new WaitForSecondsRealtime(3f);
        Check(startsWindowed, "toggle");
        GameDisplaySettings.ToggleFullscreen();
        yield return new WaitForSecondsRealtime(3f);
        Check(!startsWindowed, "toggle-back");
        if (startsWindowed) GameDisplaySettings.SetFullscreen(true);
        yield return new WaitForSecondsRealtime(3f);
        Check(true, "fullscreen-final");
        CheckPointerMapping();
        yield return new WaitForEndOfFrame();
        Texture2D screenshot = ScreenCapture.CaptureScreenshotAsTexture();
        Require(screenshot.width == Screen.width && screenshot.height == Screen.height, "Screenshot pixel dimensions mismatch");
        File.WriteAllBytes(Path.Combine(Application.dataPath, Native ? "../display-native.png" : "../display-fullscreen.png"), screenshot.EncodeToPNG());
        Destroy(screenshot);
        Debug.Log("[DisplayProbe] ALL PASS: fullscreen/window/fullscreen, " + (Native ? "native override" : "1080p")
            + ", bounded FPS and UI raycast");
        Application.Quit(0);
    }

    private static void Check(bool fullscreen, string step)
    {
        int width = Native && fullscreen ? Display.main.systemWidth : 1920;
        int height = Native && fullscreen ? Display.main.systemHeight : 1080;
        Require(Screen.width == width && Screen.height == height, step + " render size " + Screen.width + "x" + Screen.height);
        Require(Screen.fullScreenMode == (fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed),
            step + " fullscreen mode " + Screen.fullScreenMode);
        Require(Application.targetFrameRate > 0 && Application.targetFrameRate <= 60, step + " lost frame budget");
        Debug.Log($"[DisplayProbe] {step}: render={Screen.width}x{Screen.height}, display={Screen.currentResolution}, "
            + $"native={Display.main.systemWidth}x{Display.main.systemHeight}, mode={Screen.fullScreenMode}, "
            + $"target={Application.targetFrameRate}, vSync={QualitySettings.vSyncCount}");
    }

    private static void CheckPointerMapping()
    {
        var ready = FindAnyObjectByType<ReadyController>();
        var button = (Button)typeof(ReadyController).GetField("readyButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ready);
        Canvas.ForceUpdateCanvases();
        Vector2 position = RectTransformUtility.WorldToScreenPoint(null, button.transform.position);
        var pointer = new PointerEventData(EventSystem.current) { position = position };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Require(hits.Exists(hit => hit.gameObject.transform.IsChildOf(button.transform)), "Fullscreen UI raycast misses READY");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("[DisplayProbe] " + message);
    }
}
