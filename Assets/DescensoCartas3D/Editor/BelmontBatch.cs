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

        /// <summary>UI prefabs (created only if missing) and their instances in MesaAuto, then the guided capture.</summary>
        public static void BakeUiAndCapture()
        {
            try
            {
                UIPrefabBuilder.BuildForMesaAuto();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
                return;
            }
            BeginCapture(true);
        }

        /// <summary>
        /// Rebuilds the environment (and the VFX prefabs it nests) from code, installs it in MesaAuto and renders the
        /// table in edit mode: the fast loop for art direction, no play mode involved.
        /// </summary>
        public static void QuickLook() => QuickLook(true);

        /// <summary>Same capture without rebuilding anything: what the project currently holds.</summary>
        public static void QuickLookKeep() => QuickLook(false);

        /// <summary>Everything in one launch: rebuild, stills of the table, VFX sheets and then the guided match in play mode.</summary>
        public static void FullLook()
        {
            _thenPlay = true;
            QuickLook(true);
        }

        /// <summary>The same without rebuilding: stills, sheets and guided match of what the project holds.</summary>
        public static void FullLookKeep()
        {
            _thenPlay = true;
            QuickLook(false);
        }

        /// <summary>
        /// Rehace sólo los efectos de fuego y la señal de turno (lo pedido en la quinta ronda), cambia la llama de los
        /// braseros por la de la escena de pruebas y captura todo. El resto de prefabs no se toca.
        /// </summary>
        public static void Ronda5()
        {
            try
            {
                VfxBuilder.Rehacer("Vfx_Impacto_Fuego", "Vfx_Impacto_Sangre", "Vfx_Aura_Heroe", "Vfx_Aura_Juez", "Vfx_Carga_Juez", "Vfx_Estallido_Carga", "Vfx_Llama_Cian", "Vfx_Llama_Carmesi");
                EntornoBuilder.Construir(false);
                EntornoBuilder.CambiarLlamasDeLosBraseros();
                DetalleCartaIlustracion.Aplicar();
                PonerIndicadorDeTurno();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
                return;
            }
            _thenPlay = true;
            QuickLook(false);
        }

        /// <summary>El pulso de la carta en turno pasa a ser un componente del prefab de la carta, con sus valores a la vista.</summary>
        private static void PonerIndicadorDeTurno()
        {
            const string path = "Assets/DescensoCartas3D/Prefabs/Carta.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (root.GetComponent<CardTurnIndicator>() != null) return;
                root.AddComponent<CardTurnIndicator>();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Still of the enlarged card panel with a sample illustration, without playing.</summary>
        private static void CaptureCardDetail()
        {
            var view = Object.FindFirstObjectByType<DescensoCartas3D.Combat.CombatCardDetailView>(FindObjectsInactive.Include);
            if (view == null) { Debug.LogWarning("[BelmontBatch] la carta en grande no tiene CombatCardDetailView"); return; }
            view.Mostrar(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Images/Mago_Art.png"));
            // Sample values, and every other panel hidden: in edit mode the panels the game keeps closed are all visible.
            var samples = new Dictionary<string, string>
            {
                { "Name", "EL MAGO" }, { "Role", "DAÑO" }, { "Vitals", "22 / 22" }, { "Shield", "4" }, { "Attack", "ATAQUE BÁSICO · 1d8" },
                { "AbilityName", "POTENCIA" }, { "AbilityDescription", "Al entrar durante tu turno o comenzarlo aquí, obtiene +2 en su próxima tirada." },
                { "Cooldown", "COOLDOWN · LISTA · BASE 2 TURNOS" },
            };
            foreach (UnityEngine.UI.Text text in view.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                if (text.transform.parent != null && samples.TryGetValue(text.name, out string sample) && text.GetComponentInParent<UnityEngine.UI.Button>() == null) text.text = sample;
            var hidden = new List<GameObject>();
            Transform parent = view.transform.parent;
            if (parent != null)
                foreach (Transform sibling in parent)
                    if (sibling != view.transform && sibling.gameObject.activeSelf) { sibling.gameObject.SetActive(false); hidden.Add(sibling.gameObject); }
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace && !view.transform.IsChildOf(canvas.transform) && canvas.gameObject.activeSelf) { canvas.gameObject.SetActive(false); hidden.Add(canvas.gameObject); }
            view.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            Capture("q_detalle");
            view.gameObject.SetActive(false);
            foreach (GameObject go in hidden) go.SetActive(true);
        }

        private static bool _thenPlay;

        private static void QuickLook(bool rebuild)
        {
            try
            {
                UIPrefabBuilder.BuildForMesaAuto();
                if (rebuild)
                {
                    VfxBuilder.Construir(true);
                    EntornoBuilder.Construir(true);
                }
                else
                {
                    VfxBuilder.Construir(false);
                    EntornoBuilder.Construir(false);
                }
                EntornoBuilder.InstalarEnMesaAuto();
                EditorSceneManager.OpenScene(BelmontStyleBuilder.MesaScenePath, OpenSceneMode.Single);
                SimulateParticles(7f);
                Capture("q_mesa");
                CaptureCardDetail();
                Camera main = Camera.main;
                if (main != null)
                {
                    Vector3 position = main.transform.position;
                    Quaternion rotation = main.transform.rotation;
                    float fov = main.fieldOfView;
                    main.transform.SetPositionAndRotation(new Vector3(0f, 21f, -27f), Quaternion.Euler(40f, 0f, 0f));
                    main.fieldOfView = 50f;
                    Capture("q_lejos", false);
                    main.transform.SetPositionAndRotation(new Vector3(-14f, 4f, -9f), Quaternion.Euler(18f, 52f, 0f));
                    Capture("q_lateral", false);
                    main.transform.SetPositionAndRotation(position, rotation);
                    main.fieldOfView = fov;
                }
                try
                {
                    RenderVfxSheets();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
                if (_thenPlay)
                {
                    _thenPlay = false;
                    BeginCapture(true);
                    return;
                }
                File.WriteAllText(Path.Combine(OutputDir, "done.txt"), "OK quick");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Only the contact sheets of the VFX prefabs the project currently holds.</summary>
        public static void VfxSheets()
        {
            try
            {
                VfxBuilder.Construir(false);
                RenderVfxSheets();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Test bench: every combat VFX prefab simulated frame by frame at 12 drawings per second, laid out as contact
        /// sheets (one row per effect, one column per drawing) in Logs/BelmontCaptures/vfx_sheet_N.png. This is how
        /// shape, layering and timing are reviewed without playing a match.
        /// </summary>
        private static void RenderVfxSheets()
        {
            const int tile = 256, columns = 10, rowsPerSheet = 5;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("BenchCamera") { tag = "MainCamera" };
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 2.1f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.13f, 0.30f, 0.31f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 60f;
            var rt = new RenderTexture(tile, tile, 24);
            camera.targetTexture = rt;
            string[] names = VfxBuilder.EfectosDeCombate;
            Directory.CreateDirectory(OutputDir);
            for (int sheet = 0; sheet * rowsPerSheet < names.Length; sheet++)
            {
                var texture = new Texture2D(tile * columns, tile * rowsPerSheet, TextureFormat.RGB24, false);
                for (int row = 0; row < rowsPerSheet; row++)
                {
                    int index = sheet * rowsPerSheet + row;
                    if (index >= names.Length) break;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VfxBuilder.CarpetaDePrefabs + "/" + names[index] + ".prefab");
                    if (prefab == null) continue;
                    GameObject instance = Object.Instantiate(prefab);
                    instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    bool projectile = instance.GetComponent<DescensoCartas3D.Vfx.VfxProyectil>() != null;
                    ParticleSystem[] systems = instance.GetComponentsInChildren<ParticleSystem>(true);
                    for (int frame = 0; frame < columns; frame++)
                    {
                        if (projectile)
                        {
                            float t = frame / (columns - 1f);
                            instance.transform.position = new Vector3(Mathf.Lerp(-1.5f, 1.5f, t), Mathf.Sin(t * Mathf.PI) * 0.5f - 0.2f, 0f);
                        }
                        foreach (ParticleSystem system in systems) system.Simulate(frame == 0 ? 0.002f : 1f / 12f, false, frame == 0, false);
                        camera.Render();
                        RenderTexture.active = rt;
                        texture.ReadPixels(new Rect(0, 0, tile, tile), frame * tile, (rowsPerSheet - 1 - row) * tile);
                    }
                    Object.DestroyImmediate(instance);
                }
                texture.Apply();
                File.WriteAllBytes(Path.Combine(OutputDir, $"vfx_sheet_{sheet}.png"), texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                Debug.Log("[BelmontBatch] hoja de efectos " + sheet);
            }
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(rt);
        }

        /// <summary>Edit mode never ticks particle systems: advance every root system so a still shows them alive.</summary>
        private static void SimulateParticles(float seconds)
        {
            foreach (ParticleSystem system in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                Transform parent = system.transform.parent;
                if (parent != null && parent.GetComponentInParent<ParticleSystem>() != null) continue;
                system.Simulate(seconds, true, true);
            }
        }

        /// <summary>Writes Logs/BelmontCaptures/layout.txt: camera, lights, every renderer and every slot of MesaAuto.</summary>
        public static void DumpLayout()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(BelmontStyleBuilder.MesaScenePath, OpenSceneMode.Single);
                var text = new System.Text.StringBuilder();
                string F(Vector3 v) => $"({v.x:0.###}, {v.y:0.###}, {v.z:0.###})";
                string PathOf(Transform t)
                {
                    string path = t.name;
                    while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
                    return path;
                }
                foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    text.AppendLine($"CAMERA {PathOf(camera.transform)} active={camera.isActiveAndEnabled} pos={F(camera.transform.position)} euler={F(camera.transform.eulerAngles)} fov={camera.fieldOfView} near={camera.nearClipPlane} far={camera.farClipPlane} clear={camera.clearFlags} bg={camera.backgroundColor} depth={camera.depth} mask={camera.cullingMask} hdr={camera.allowHDR} path={camera.actualRenderingPath}");
                foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    text.AppendLine($"LIGHT {PathOf(light.transform)} type={light.type} euler={F(light.transform.eulerAngles)} color={light.color} intensity={light.intensity} shadows={light.shadows}");
                text.AppendLine($"AMBIENT mode={RenderSettings.ambientMode} color={RenderSettings.ambientLight} fog={RenderSettings.fog} fogColor={RenderSettings.fogColor} colorSpace={PlayerSettings.colorSpace}");
                foreach (BoardSlot slot in Object.FindObjectsByType<BoardSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    text.AppendLine($"SLOT {PathOf(slot.transform)} pos={F(slot.transform.position)} euler={F(slot.transform.eulerAngles)} lossy={F(slot.transform.lossyScale)} place={F(slot.PlacePoint)}");
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    text.AppendLine($"ROOT {root.name} active={root.activeSelf} layer={LayerMask.LayerToName(root.layer)} pos={F(root.transform.position)}");
                    foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                    {
                        string mesh = renderer.GetComponent<MeshFilter>() != null && renderer.GetComponent<MeshFilter>().sharedMesh != null ? renderer.GetComponent<MeshFilter>().sharedMesh.name : "-";
                        string materials = string.Join(",", renderer.sharedMaterials.Select(m => m != null ? m.name + "[" + m.shader.name + "]" : "null"));
                        text.AppendLine($"  R {PathOf(renderer.transform)} type={renderer.GetType().Name} active={renderer.gameObject.activeInHierarchy} center={F(renderer.bounds.center)} size={F(renderer.bounds.size)} pos={F(renderer.transform.position)} euler={F(renderer.transform.eulerAngles)} lossy={F(renderer.transform.lossyScale)} mesh={mesh} mats={materials} layer={LayerMask.LayerToName(renderer.gameObject.layer)}");
                    }
                    foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (behaviour == null || behaviour is UnityEngine.EventSystems.UIBehaviour) continue;
                        text.AppendLine($"  C {PathOf(behaviour.transform)} : {behaviour.GetType().Name}");
                    }
                }
                Directory.CreateDirectory(OutputDir);
                File.WriteAllText(Path.Combine(OutputDir, "layout.txt"), text.ToString());
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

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
            SeenAt.Clear();
            Probed.Clear();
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
            Probe();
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
                Probe();
                // DAI-37: a hit that an item of the hand would soften hangs in the air until someone accepts it.
                if (controller.IsReactionPaused) controller.AcceptReaction();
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
                Probe();
                if (controller.IsReactionPaused) controller.AcceptReaction();
                if (!controller.IsPresentationBusy && controller.Session.Phase == CombatPhase.ItemReward) controller.AcceptItemReward(0);
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("Presentación");
                yield return null;
            }
            yield return 0.3f;
        }

        // Looping effects (auras, target marks, the padlock, the Judge's charge) live for as long as a beat lasts: each
        // gets one capture the first time an instance has been alive for a moment.
        private static readonly (string instance, string capture, float age)[] Probes =
        {
            ("Vfx_Aura_Heroe(Clone)", "20_aura_heroe", 0.6f), ("Vfx_Aura_Juez(Clone)", "21_aura_juez", 0.7f),
            ("Vfx_Marca_Objetivo(Clone)", "22_marca_objetivo", 0.9f), ("Vfx_Linea_Apuntado(Clone)", "23_linea_apuntado", 0.5f),
            ("Vfx_Cadena(Clone)", "24_cadena", 0.5f), ("Vfx_Candado(Clone)", "25_candado", 0.6f), ("Vfx_Carga_Juez(Clone)", "26_carga_juez", 1.2f),
            ("Vfx_Casilla_Nace(Clone)", "27_casilla_nace", 0.25f), ("Vfx_Curacion(Clone)", "28_curacion", 0.25f), ("Vfx_Escudo(Clone)", "29_escudo", 0.3f),
            ("Vfx_Muerte(Clone)", "30_muerte", 0.4f), ("Vfx_Estallido_Carga(Clone)", "31_estallido_carga", 0.12f)
        };
        private static readonly Dictionary<string, float> SeenAt = new Dictionary<string, float>();
        private static readonly HashSet<string> Probed = new HashSet<string>();

        private static void Probe()
        {
            foreach ((string instance, string capture, float age) in Probes)
            {
                if (Probed.Contains(capture)) continue;
                if (GameObject.Find(instance) == null) { SeenAt.Remove(capture); continue; }
                if (!SeenAt.TryGetValue(capture, out float seen)) { SeenAt[capture] = Time.realtimeSinceStartup; continue; }
                if (Time.realtimeSinceStartup - seen < age) continue;
                Probed.Add(capture);
                Capture(capture);
            }
        }

        // ------------------------------------------------------------- capturing
        /// <summary>
        /// Render every camera in depth order into one 1920×1080 texture, with the overlay canvases temporarily
        /// switched to camera space so the UI lands in the same image (the pattern of PerformanceProbe).
        /// </summary>
        public static void Capture(string name) => Capture(name, true);

        public static void Capture(string name, bool withUi) => Capture(name, withUi, null);

        /// <param name="whenLaidOut">
        /// Runs with the canvases laid out for the image and the table camera aimed at it, so what hangs from a point of the
        /// screen (a tooltip) is placed for this capture and not for the editor window.
        /// </param>
        internal static void Capture(string name, bool withUi, System.Action whenLaidOut)
        {
            Camera main = Camera.main;
            if (main == null) return;
            Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .Where(c => c.isActiveAndEnabled && c.targetTexture == null && c.targetDisplay == 0)
                .OrderBy(c => c.depth).ToArray();
            Canvas[] canvases = withUi
                ? Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray()
                : new Canvas[0];
            // The UI is drawn by its own camera, after the main one: on screen the overlay canvases never go through
            // the image effects of the table camera (ink outline, bloom, grade), and neither do they here.
            int mainMask = main.cullingMask;
            var uiCameraObject = new GameObject("BelmontBatch_UICamera") { hideFlags = HideFlags.HideAndDontSave };
            Camera uiCamera = uiCameraObject.AddComponent<Camera>();
            uiCamera.CopyFrom(main);
            uiCamera.clearFlags = CameraClearFlags.Depth;
            // The canvases sit one unit in front of this camera and its far plane ends just behind them, so it draws
            // the UI and nothing of the world (canvas objects are not reliably on the UI layer).
            uiCamera.nearClipPlane = 0.3f;
            uiCamera.farClipPlane = 2f;
            uiCamera.enabled = false;
            Camera[] oldCameras = canvases.Select(c => c.worldCamera).ToArray();
            float[] oldDistances = canvases.Select(c => c.planeDistance).ToArray();
            const int width = 1920, height = 1080;
            var rt = new RenderTexture(width, height, 24);
            RenderTexture previous = RenderTexture.active;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                // The canvases take their size from the camera's target: give it the capture texture first, or they
                // are laid out for the size of the editor window and full-screen panels fall short at the sides.
                uiCamera.targetTexture = rt;
                uiCamera.ResetAspect();
                foreach (Canvas canvas in canvases)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = uiCamera;
                    canvas.planeDistance = 1f;
                }
                Canvas.ForceUpdateCanvases();
                if (Application.isPlaying)
                {
                    CombatFeedbackVfx feedback = Object.FindAnyObjectByType<CombatFeedbackVfx>();
                    if (feedback != null) feedback.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
                    Canvas.ForceUpdateCanvases();
                }
                if (whenLaidOut != null)
                {
                    main.targetTexture = rt;
                    try { whenLaidOut(); }
                    finally { main.targetTexture = null; }
                    Canvas.ForceUpdateCanvases();
                }
                foreach (Camera camera in cameras)
                {
                    camera.targetTexture = rt;
                    camera.Render();
                    camera.targetTexture = null;
                }
                if (canvases.Length > 0)
                {
                    uiCamera.targetTexture = rt;
                    uiCamera.Render();
                    uiCamera.targetTexture = null;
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
                main.cullingMask = mainMask;
                uiCamera.targetTexture = null;
                if (Application.isPlaying) Object.Destroy(uiCameraObject); else Object.DestroyImmediate(uiCameraObject);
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
