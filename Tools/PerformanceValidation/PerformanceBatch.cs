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
                probe.OnlyRewards = SessionState.GetBool("PerformanceBatch.RewardsOnly", false);
                probe.OnlyPlayerRules = SessionState.GetBool("PerformanceBatch.PlayerRulesOnly", false);
            }
            catch (System.Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        };
    }
    public static void Begin() => BeginValidation(false);
    public static void BeginCannon() => BeginValidation(true);
    public static void BeginRewards() => BeginValidation(false, true);
    public static void BeginPlayerRules() => BeginValidation(false, false, true);

    private static void BeginValidation(bool cannonOnly, bool rewardsOnly = false, bool playerRulesOnly = false)
    {
        SessionState.SetBool("PerformanceBatch.PlayerRulesOnly", playerRulesOnly);
        SessionState.SetBool("PerformanceBatch.RewardsOnly", rewardsOnly);
        SessionState.SetBool("PerformanceBatch.CannonOnly", cannonOnly);
        PerformanceValidation.Run();
        CombatRulesValidation.Run();
        BossPresentationValidation.Run();
        if (rewardsOnly)
        {
            var gameView = GameViewDisplayTools.Prepare1080p();
            if (gameView == null) throw new System.InvalidOperationException("1080p Game View setup failed");
            var size = (Vector2)gameView.GetType().GetProperty("targetRenderSize",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(gameView);
            if (size != new Vector2(1920, 1080)) throw new System.InvalidOperationException("Game View is not 1080p: " + size);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var previousPosition = gameView.position;
            gameView.position = new Rect(previousPosition.position, new Vector2(2400, 1400));
            GameViewDisplayTools.FitToView(gameView);
            object zoom = gameView.GetType().GetField("m_ZoomArea", flags).GetValue(gameView);
            Vector2 scale = (Vector2)zoom.GetType().GetProperty("scale", flags).GetValue(zoom);
            if (scale.x <= 1f) throw new System.InvalidOperationException("1080p preview must enlarge in a larger view: " + scale);
            gameView.position = previousPosition;
            GameViewDisplayTools.FitToView(gameView);
            Debug.Log("[PerformanceBatch] Existing Game View fixed at 1920x1080, Play Maximized PASS");
        }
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
