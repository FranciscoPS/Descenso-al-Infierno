using DescensoCartas3D.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class PerformanceBatch
{
    static PerformanceBatch()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("PerformanceBatch", false)) return;
            SessionState.SetBool("PerformanceBatch", false);
            try
            {
                DiceValidation.Run();
                PerformanceProbe.Finished = success => EditorApplication.Exit(success ? 0 : 1);
                var probe = new GameObject("PerformanceProbe").AddComponent<PerformanceProbe>();
                probe.OnlyGlassCannon = SessionState.GetBool("PerformanceBatch.CannonOnly", false);
            }
            catch (System.Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        };
    }
    public static void Begin() => BeginValidation(false);
    public static void BeginCannon() => BeginValidation(true);

    private static void BeginValidation(bool cannonOnly)
    {
        SessionState.SetBool("PerformanceBatch.CannonOnly", cannonOnly);
        PerformanceValidation.Run();
        CombatRulesValidation.Run();
        BossPresentationValidation.Run();
        EditorSceneManager.OpenScene("Assets/DescensoCartas3D/Scenes/MesaAuto.unity");
        SessionState.SetBool("PerformanceBatch", true);
        EditorApplication.isPlaying = true;
    }

    public static void BuildPlayer()
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/DescensoCartas3D/Scenes/MesaAuto.unity" },
            locationPathName = "Build/DescensoPerformance.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new System.InvalidOperationException("Standalone build failed: " + report.summary.result);
        Debug.Log("[PerformanceBatch] Windows release build PASS");
    }
}
