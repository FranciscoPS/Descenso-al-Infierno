using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Genera TODO de una vez: materiales, prefabs (Carta, Casilla) y una escena con
    /// cámara, luz, mesa, jefe central, las 3 secciones tipo Tetris (izq/der/abajo),
    /// la mano de cartas, el controlador FSM y el botón Ready.
    /// Menú: Tools > Descenso al Infierno > Generar todo (escena + prefabs).
    /// Las casillas de cada sección se generan aleatorias al darle Play.
    /// </summary>
    public static class SceneAutoBuilder
    {
        private const string Root = "Assets/DescensoCartas3D";
        private const string MatDir = Root + "/Materials";
        private const string PrefabDir = Root + "/Prefabs";
        private const string SceneDir = Root + "/Scenes";
        private const string ScenePath = SceneDir + "/MesaAuto.unity";

        private const int HandCards = 5;

        [MenuItem("Tools/Descenso al Infierno/Generar todo (escena + prefabs)")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log("[Descenso] SceneAutoBuilder v2: generando todo...");
            EnsureFolders();

            Shader lit = GraphicsSettings.defaultRenderPipeline != null
                ? Shader.Find("Universal Render Pipeline/Lit")
                : Shader.Find("Standard");
            if (lit == null) lit = Shader.Find("Standard");

            Material tableMat = CreateMat("M_Mesa", new Color(0.10f, 0.09f, 0.13f), lit);
            Material slotMat = CreateMat("M_Casilla", new Color(0.18f, 0.19f, 0.26f), lit);
            Material bossMat = CreateMat("M_Jefe", new Color(0.55f, 0.12f, 0.14f), lit);
            Material[] cardMats =
            {
                CreateMat("M_Carta_1", new Color(0.79f, 0.24f, 0.24f), lit),
                CreateMat("M_Carta_2", new Color(0.24f, 0.45f, 0.79f), lit),
                CreateMat("M_Carta_3", new Color(0.28f, 0.66f, 0.36f), lit),
                CreateMat("M_Carta_4", new Color(0.72f, 0.55f, 0.20f), lit),
                CreateMat("M_Carta_5", new Color(0.55f, 0.32f, 0.71f), lit),
            };

            BuildSlotPrefab(slotMat);
            BuildCardPrefab(cardMats[0]);

            // Importa los prefabs ANTES de referenciarlos en la escena; si no, la
            // referencia guardada queda nula y las secciones no generan casillas.
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var slotPrefabGO = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Casilla.prefab");
            var cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Carta.prefab");
            if (slotPrefabGO == null || cardPrefab == null)
            {
                Debug.LogError("[Descenso] No se pudieron cargar los prefabs generados.");
                return;
            }
            Debug.Log($"[Descenso] Prefabs OK. Casilla={slotPrefabGO.name} (BoardSlot={slotPrefabGO.GetComponent<BoardSlot>() != null}), Carta={cardPrefab.name}");

            BuildScene(slotPrefabGO, cardPrefab, cardMats, tableMat, bossMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Descenso] Todo generado. Abre y dale Play a: {ScenePath}  (las secciones Tetris se generan al iniciar).");
        }

        private static void EnsureFolders()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(SceneDir);
            AssetDatabase.Refresh();
        }

        private static Material CreateMat(string name, Color color, Shader shader)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            SetColor(mat, color);
            return mat;
        }

        private static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        // ---------------------------------------------------------------- prefabs
        private static void BuildSlotPrefab(Material slotMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Casilla";
            go.transform.localScale = new Vector3(1.2f, 0.05f, 1.6f);
            go.GetComponent<MeshRenderer>().sharedMaterial = slotMat;   // BoxCollider (no-trigger) para el raycast
            go.AddComponent<BoardSlot>();

            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/Casilla.prefab");
            Object.DestroyImmediate(go);
        }

        private static void BuildCardPrefab(Material cardMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Carta";
            go.transform.localScale = new Vector3(1.1f, 0.06f, 1.5f);
            go.GetComponent<MeshRenderer>().sharedMaterial = cardMat;
            go.AddComponent<Card3D>();   // sin Rigidbody: la mueve el controlador

            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/Carta.prefab");
            Object.DestroyImmediate(go);
        }

        // ---------------------------------------------------------------- escena
        private static void BuildScene(GameObject slotPrefab, GameObject cardPrefab, Material[] cardMats, Material tableMat, Material bossMat)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Cámara cenital inclinada.
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            camGO.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f);
            cam.fieldOfView = 55f;
            camGO.transform.SetPositionAndRotation(new Vector3(0f, 11f, -11f), Quaternion.Euler(46f, 0f, 0f));

            // Luz.
            var lightGO = new GameObject("Directional Light");
            var light = lightGO.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // Mesa (piso con collider para el arrastre).
            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Mesa";
            table.transform.localScale = new Vector3(20f, 0.4f, 18f);
            table.transform.position = new Vector3(0f, -0.2f, 0f);
            table.GetComponent<MeshRenderer>().sharedMaterial = tableMat;

            // Jefe central (placeholder; sin collider para no estorbar el raycast).
            var boss = GameObject.CreatePrimitive(PrimitiveType.Cube);
            boss.name = "Jefe";
            boss.transform.localScale = new Vector3(2.2f, 0.12f, 3.0f);
            boss.transform.position = new Vector3(0f, 0.06f, 0.5f);
            boss.GetComponent<MeshRenderer>().sharedMaterial = bossMat;
            Object.DestroyImmediate(boss.GetComponent<Collider>());

            // Tablero + secciones (izquierda, derecha, abajo del jefe).
            var boardGO = new GameObject("Tablero");
            var board = boardGO.AddComponent<BoardManager3D>();
            CreateSection("Seccion_Izquierda", new Vector3(-5.5f, 0f, 0.5f), boardGO.transform, slotPrefab, boss.transform, board);
            CreateSection("Seccion_Derecha", new Vector3(5.5f, 0f, 0.5f), boardGO.transform, slotPrefab, boss.transform, board);
            CreateSection("Seccion_Abajo", new Vector3(0f, 0f, -3.5f), boardGO.transform, slotPrefab, boss.transform, board);

            // Mano.
            var handGO = new GameObject("Mano");
            handGO.transform.position = new Vector3(0f, 0.06f, -6.5f);
            const float gap = 1.4f;
            float startX = -(HandCards - 1) * gap * 0.5f;
            for (int i = 0; i < HandCards; i++)
            {
                var cardGO = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab);
                cardGO.transform.SetParent(handGO.transform, false);
                cardGO.transform.localPosition = new Vector3(startX + i * gap, 0f, 0f);
                cardGO.name = $"Carta_{i + 1}";
                cardGO.GetComponent<MeshRenderer>().sharedMaterial = cardMats[i % cardMats.Length];
            }

            // Controlador FSM.
            var controllerGO = new GameObject("TableController");
            var controller = controllerGO.AddComponent<TableInteractionController>();
            Wire(controller, ("_camera", cam), ("_board", board));

            // UI Ready.
            BuildReadyUI(board);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void CreateSection(string name, Vector3 pos, Transform parent, GameObject slotPrefab, Transform boss, BoardManager3D board)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var section = go.AddComponent<BoardSection>();
            Wire(section, ("slotPrefab", slotPrefab), ("boss", boss), ("board", board));
        }

        // ---------------------------------------------------------------- UI
        private static void BuildReadyUI(BoardManager3D board)
        {
            if (Object.FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var canvasGO = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var counter = CreateText("Contador", canvasGO.transform, font, "Cartas en tablero: 0/3");
            var cRt = counter.rectTransform;
            cRt.anchorMin = cRt.anchorMax = new Vector2(0.5f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.sizeDelta = new Vector2(800f, 60f);
            cRt.anchoredPosition = new Vector2(0f, -30f);
            counter.alignment = TextAnchor.MiddleCenter;
            counter.fontSize = 34;

            var btnGO = new GameObject("ReadyButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(canvasGO.transform, false);
            var btnRt = (RectTransform)btnGO.transform;
            btnRt.anchorMin = btnRt.anchorMax = new Vector2(1f, 0f);
            btnRt.pivot = new Vector2(1f, 0f);
            btnRt.sizeDelta = new Vector2(280f, 90f);
            btnRt.anchoredPosition = new Vector2(-40f, 40f);
            var btnImg = btnGO.GetComponent<Image>();
            btnImg.color = new Color(0.75f, 0.2f, 0.2f);
            var button = btnGO.GetComponent<Button>();
            button.targetGraphic = btnImg;
            button.interactable = false;

            var label = CreateText("Label", btnGO.transform, font, "READY");
            var lRt = label.rectTransform;
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = Vector2.zero;
            label.alignment = TextAnchor.MiddleCenter;
            label.fontSize = 40;
            label.fontStyle = FontStyle.Bold;

            var rc = new GameObject("ReadyController").AddComponent<ReadyController>();
            Wire(rc, ("board", board), ("readyButton", button), ("counterLabel", counter));
        }

        private static Text CreateText(string name, Transform parent, Font font, string text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.text = text;
            t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        // Asigna campos [SerializeField] privados por reflexión de serialización.
        private static void Wire(Object target, params (string prop, Object value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (prop, value) in fields)
            {
                var p = so.FindProperty(prop);
                if (p == null) { Debug.LogError($"[Descenso] {target.name}: falta la propiedad '{prop}'."); continue; }
                p.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var check = new SerializedObject(target);
            foreach (var (prop, _) in fields)
            {
                var p = check.FindProperty(prop);
                var val = p != null && p.objectReferenceValue != null ? p.objectReferenceValue.name : "NULL";
                Debug.Log($"[Descenso] wired {target.name}.{prop} = {val}");
            }
        }
    }
}
