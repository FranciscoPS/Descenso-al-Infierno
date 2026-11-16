using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Entradas para ejecutar desde la línea de comandos (-batchmode -executeMethod ...):
    ///  · <c>BelmontBatch.Apply</c>: aplica el estilo (BelmontStyleBuilder.ApplyAll) y sale.
    ///  · <c>BelmontBatch.Capture</c>: abre MesaAuto, entra en Play, juega una partida guiada (colocar, READY,
    ///    recompensas, ataque, turno del Juez) y guarda capturas en Logs/BelmontCaptures/*.png, luego sale.
    ///  · <c>BelmontBatch.ApplyAndCapture</c>: las dos cosas seguidas.
    /// También sirve desde el menú para revisar el resultado sin jugar a mano.
    /// </summary>
    [InitializeOnLoad]
    public static class BelmontBatch
    {
        private const string CaptureFlag = "BelmontBatch.Capture";
        private const string ExitFlag = "BelmontBatch.ExitWhenDone";
        private const string OutputDir = "Logs/BelmontCaptures";
        private static readonly Stack<IEnumerator> Routines = new Stack<IEnumerator>();
        private static double _waitUntil;
        private static int _errors;

        static BelmontBatch()
        {
            EditorApplication.update -= Update;
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void Apply()
        {
            try
            {
                BelmontStyleBuilder.ApplyAll();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        public static void ApplyAndCapture()
        {
            try
            {
                BelmontStyleBuilder.ApplyAll();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
                return;
            }
            BeginCapture(true);
        }

        public static void Capture() => BeginCapture(true);

        [MenuItem("Tools/Descenso al Infierno/Estilo Belmont/Capturar partida guiada (Play)")]
        public static void CaptureFromMenu() => BeginCapture(false);

        private static void BeginCapture(bool exitWhenDone)
        {
            SessionState.SetBool(CaptureFlag, true);
            SessionState.SetBool(ExitFlag, exitWhenDone);
            CaptureMenuStill();
            EditorSceneManager.OpenScene(BelmontStyleBuilder.MesaScenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        /// <summary>A still of the main menu in edit mode, so the dressed menu can be reviewed next to the match.</summary>
        private static void CaptureMenuStill()
        {
            try
            {
                Directory.CreateDirectory(OutputDir);
                EditorSceneManager.OpenScene("Assets/DescensoCartas3D/Scenes/Flujo de Pantallas.unity", OpenSceneMode.Single);
                Capture("00_menu");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[BelmontBatch] No se pudo capturar el menú: " + exception.Message);
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(CaptureFlag, false)) return;
            SessionState.SetBool(CaptureFlag, false);
            _errors = 0;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            Routines.Clear();
            Routines.Push(Run());
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors++;
        }

        private static void Update()
        {
            if (Routines.Count == 0) return;
            if (!EditorApplication.isPlaying) { Routines.Clear(); return; }
            if (EditorApplication.timeSinceStartup < _waitUntil) return;
            try
            {
                while (Routines.Count > 0)
                {
                    IEnumerator routine = Routines.Peek();
                    if (!routine.MoveNext()) { Routines.Pop(); continue; }
                    object current = routine.Current;
                    if (current is IEnumerator nested) { Routines.Push(nested); continue; }
                    if (current is float seconds) _waitUntil = EditorApplication.timeSinceStartup + seconds;
                    return;
                }
                Finish(true);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(false);
            }
        }

        private static void Finish(bool success)
        {
            Routines.Clear();
            Application.logMessageReceived -= OnLog;
            Debug.Log($"[BelmontBatch] Captura terminada. errores de runtime: {_errors}. Carpeta: {Path.GetFullPath(OutputDir)}");
            File.WriteAllText(Path.Combine(OutputDir, "done.txt"), (success ? "OK" : "FAIL") + " errors=" + _errors);
            if (SessionState.GetBool(ExitFlag, false)) EditorApplication.Exit(success ? 0 : 1);
            else EditorApplication.isPlaying = false;
        }

        // --------------------------------------------------------------- the play
        private static IEnumerator Run()
        {
            Directory.CreateDirectory(OutputDir);
            yield return 1.5f;
            Capture("01_preparacion");

            CombatController controller = Object.FindAnyObjectByType<CombatController>();
            BoardManager3D board = Object.FindAnyObjectByType<BoardManager3D>();
            if (controller == null || board == null) throw new InvalidOperationException("Sin CombatController o BoardManager3D en MesaAuto");
            Card3D[] cards = Object.FindObjectsByType<Card3D>(FindObjectsSortMode.None).OrderBy(c => c.CardKey).ToArray();
            for (int i = 0; i < 3 && i < cards.Length; i++)
            {
                if (!board.TryPlace(cards[i], board.Slots[i])) Debug.LogWarning("[BelmontBatch] No se pudo colocar " + cards[i].name);
                cards[i].SetTargetImmediate(board.Slots[i].PlacePoint, board.Slots[i].PlaceRotation);
            }
            yield return 0.4f;
            Capture("02_cartas_colocadas");
            ReadyController ready = Object.FindAnyObjectByType<ReadyController>();
            if (ready != null) ready.SendMessage("OnReadyPressed");

            // Rewards: three offers, one capture of the first.
            bool capturedOffer = false;
            float deadline = Time.realtimeSinceStartup + 90f;
            while (controller.IsPresentationBusy || controller.Session.Phase == CombatPhase.ItemReward)
            {
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("Recompensas");
                if (!controller.IsPresentationBusy && controller.Session.Phase == CombatPhase.ItemReward)
                {
                    if (!capturedOffer)
                    {
                        yield return 0.5f;
                        Capture("03_recompensa");
                        capturedOffer = true;
                    }
                    controller.AcceptItemReward(0);
                }
                yield return null;
            }
            yield return 0.8f;
            Capture("04_turno_heroe");

            // First hero attacks: dice, result window, wind-up, projectile, impact and title.
            yield return Attack(controller, "05");
            yield return WaitForCombat(controller);
            Capture("09_tras_impacto");
            controller.EndTurn();
            yield return 0.7f;
            Capture("10_anuncio_turno");
            yield return WaitForCombat(controller);
            // The other two sinners only get their flight and impact: each attack is made of something else (iron, light).
            yield return Attack(controller, "11", true, true);
            yield return WaitForCombat(controller);
            controller.EndTurn();
            yield return WaitForCombat(controller);
            yield return Attack(controller, "12", true, true);
            yield return WaitForCombat(controller);
            controller.EndTurn();

            // The Judge acts: telegraph, dice, projectile and impact on a hero.
            deadline = Time.realtimeSinceStartup + 120f;
            int heroHealth = controller.Session.Heroes.Sum(h => h.Health);
            bool capturedTelegraph = false;
            float bossStarted = -1f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (controller.Session.Phase == CombatPhase.BossTurn && bossStarted < 0f) bossStarted = Time.realtimeSinceStartup;
                if (bossStarted > 0f && !capturedTelegraph && Time.realtimeSinceStartup - bossStarted > 1.6f)
                {
                    Capture("13_jefe_apunta");
                    capturedTelegraph = true;
                }
                int health = controller.Session.Heroes.Sum(h => h.Health);
                if (health < heroHealth)
                {
                    yield return 0.12f;
                    Capture("14_jefe_impacto");
                    yield return 0.3f;
                    Capture("14b_jefe_sangre");
                    yield return 0.6f;
                    Capture("15_jefe_titulo");
                    break;
                }
                if (controller.Session.Phase != CombatPhase.BossTurn && bossStarted > 0f && !controller.IsPresentationBusy) break;
                yield return null;
            }
            yield return WaitForCombat(controller);
            Capture("16_ronda_siguiente");
        }

        private static IEnumerator Attack(CombatController controller, string prefix, bool captures = true, bool flightOnly = false)
        {
            controller.ChooseBasicAttack();
            PendingRoll pending = controller.Session.PendingRoll;
            if (pending == null) throw new InvalidOperationException("El ataque no produjo tirada");
            float deadline = Time.realtimeSinceStartup + 60f;
            bool capturedDice = false;
            while (!pending.Roll.IsResolved || controller.IsPresentationBusy)
            {
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("Dados");
                if (captures && !flightOnly && !capturedDice && Time.realtimeSinceStartup > deadline - 58.4f)
                {
                    Capture(prefix + "a_dados");
                    capturedDice = true;
                }
                yield return null;
            }
            // Result window (the gate) opens once the dice theatre closes.
            yield return 0.6f;
            if (captures && !flightOnly) Capture(prefix + "b_ventana_tirada");
            controller.ConfirmRoll();
            if (!captures) yield break;
            yield return 0.35f;
            if (!flightOnly) Capture(prefix + "c_anticipacion");
            yield return 1.3f;
            Capture(prefix + "d_proyectil");
            yield return 0.5f;
            Capture(prefix + "e_impacto");
            yield return 0.9f;
            if (!flightOnly) Capture(prefix + "f_titulo");
        }

        private static IEnumerator WaitForCombat(CombatController controller)
        {
            float deadline = Time.realtimeSinceStartup + 120f;
            while (controller.IsPresentationBusy || controller.Session.Phase == CombatPhase.ItemReward)
            {
                if (!controller.IsPresentationBusy && controller.Session.Phase == CombatPhase.ItemReward) controller.AcceptItemReward(0);
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("Presentación");
                yield return null;
            }
            yield return 0.3f;
        }

        // ------------------------------------------------------------- capturing
        /// <summary>
        /// Render every camera in depth order into one 1920×1080 texture, with the overlay canvases temporarily
        /// switched to camera space so the UI lands in the same image (the pattern of PerformanceProbe).
        /// </summary>
        public static void Capture(string name)
        {
            Camera main = Camera.main;
            if (main == null) return;
            Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .Where(c => c.isActiveAndEnabled && c.targetTexture == null && c.targetDisplay == 0)
                .OrderBy(c => c.depth).ToArray();
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            Camera[] oldCameras = canvases.Select(c => c.worldCamera).ToArray();
            float[] oldDistances = canvases.Select(c => c.planeDistance).ToArray();
            const int width = 1920, height = 1080;
            var rt = new RenderTexture(width, height, 24);
            RenderTexture previous = RenderTexture.active;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                foreach (Canvas canvas in canvases)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = main;
                    canvas.planeDistance = 1f;
                }
                Canvas.ForceUpdateCanvases();
                CombatFeedbackVfx feedback = Object.FindAnyObjectByType<CombatFeedbackVfx>();
                if (feedback != null) feedback.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
                Canvas.ForceUpdateCanvases();
                foreach (Camera camera in cameras)
                {
                    camera.targetTexture = rt;
                    camera.Render();
                    camera.targetTexture = null;
                }
                RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                Directory.CreateDirectory(OutputDir);
                File.WriteAllBytes(Path.Combine(OutputDir, name + ".png"), texture.EncodeToPNG());
                Debug.Log("[BelmontBatch] captura " + name);
            }
            finally
            {
                for (int i = 0; i < canvases.Length; i++)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceOverlay;
                    canvases[i].worldCamera = oldCameras[i];
                    canvases[i].planeDistance = oldDistances[i];
                }
                RenderTexture.active = previous;
                rt.Release();
                if (Application.isPlaying)
                {
                    Object.Destroy(rt);
                    Object.Destroy(texture);
                }
                else
                {
                    Object.DestroyImmediate(rt);
                    Object.DestroyImmediate(texture);
                }
            }
        }
    }
}
