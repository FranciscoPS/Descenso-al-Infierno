using System.IO;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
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
            Debug.Log("[Descenso] Generar todo (v3 - side por seccion)");
            EnsureFolders();
            CombatCatalog combatCatalog = CombatCatalogAssetBuilder.Build();

            Shader lit = GraphicsSettings.defaultRenderPipeline != null
                ? Shader.Find("Universal Render Pipeline/Lit")
                : Shader.Find("Standard");
            if (lit == null) lit = Shader.Find("Standard");
            Shader flat = Shader.Find("Descenso/FlatColor");
            if (flat == null) flat = lit;

            Material tableMat = CreateMat("M_Mesa", new Color(0.10f, 0.09f, 0.13f), flat);
            Material slotMat = CreateMat("M_Casilla", new Color(0.18f, 0.19f, 0.26f), lit);
            Material bossMat = CreateMat("M_Jefe", new Color(0.55f, 0.12f, 0.14f), lit);
            Material cardMat = CreateMat("M_Carta_1", new Color(0.48f, 0.24f, 0.7f), lit);

            BuildSlotPrefab(slotMat);
            BuildCardPrefab(cardMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var slotPrefabGO = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Casilla.prefab");
            var cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Carta.prefab");
            if (slotPrefabGO == null || cardPrefab == null)
            {
                Debug.LogError("[Descenso] No se pudieron cargar los prefabs generados.");
                return;
            }

            BuildScene(slotPrefabGO, cardPrefab, cardMat, tableMat, bossMat, combatCatalog);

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
            mat.enableInstancing = true;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
            if (mat.HasProperty("_SpecularHighlights"))
            {
                mat.SetFloat("_SpecularHighlights", 0f);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            if (mat.HasProperty("_GlossyReflections"))
            {
                mat.SetFloat("_GlossyReflections", 0f);
                mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            }
            SetColor(mat, color);
            return mat;
        }

        private static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        private static void ConfigureRenderer(MeshRenderer meshRenderer, Material material)
        {
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.allowOcclusionWhenDynamic = false;
            meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static void BuildSlotPrefab(Material slotMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Casilla";
            go.transform.localScale = new Vector3(0.8f, 0.05f, 0.8f);
            ConfigureRenderer(go.GetComponent<MeshRenderer>(), slotMat);
            go.AddComponent<BoardSlot>();

            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/Casilla.prefab");
            Object.DestroyImmediate(go);
        }

        /// <summary>
        /// Card = root at scale 1 (Card3D, collider, status component) + "Cuerpo" child with the
        /// scaled cube + "Placa" child (nested PlacaEstadoHeroe prefab) placed by hand above the card.
        /// </summary>
        private static void BuildCardPrefab(Material cardMat)
        {
            var go = new GameObject("Carta");
            var collider = go.AddComponent<BoxCollider>();
            collider.size = new Vector3(0.72f, 0.06f, 0.72f);
            go.AddComponent<Card3D>();
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Cuerpo";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localScale = new Vector3(0.72f, 0.06f, 0.72f);
            ConfigureRenderer(body.GetComponent<MeshRenderer>(), cardMat);
            AttachPlate(go.transform, "UI/PlacaEstadoHeroe", 0.32f);
            go.AddComponent<DescensoCartas3D.Combat.CombatCardStatusUI>();

            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/Carta.prefab");
            Object.DestroyImmediate(go);
        }

        /// <summary>Nested plate prefab as a child, tilted like the 55° camera and lifted above the body.</summary>
        private static void AttachPlate(Transform parent, string resource, float lift)
        {
            var plate = Resources.Load<DescensoCartas3D.Combat.CombatStatusPlate>(resource);
            if (plate == null)
            {
                Debug.LogWarning($"[SceneAutoBuilder] Falta Resources/{resource}; la placa se creará por código al jugar.");
                return;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(plate.gameObject);
            instance.name = "Placa";
            instance.transform.SetParent(parent, false);
            Quaternion tilt = Quaternion.Euler(55f, 0f, 0f);
            instance.transform.localRotation = tilt;
            instance.transform.localPosition = tilt * Vector3.up * lift;
        }

        private static void BuildScene(
            GameObject slotPrefab,
            GameObject cardPrefab,
            Material cardMat,
            Material tableMat,
            Material bossMat,
            CombatCatalog combatCatalog)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            camGO.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f);
            cam.fieldOfView = 36f;
            cam.farClipPlane = 50f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.useOcclusionCulling = false;
            // Same pose CameraFramingTool computes for the default 7 × 7 grid (front rows at 2.4, cells 0.8, pitch 1.2).
            camGO.transform.SetPositionAndRotation(new Vector3(0f, 10.596f, -9.37f), Quaternion.Euler(55f, 0f, 0f));

            var lightGO = new GameObject("Directional Light");
            var light = lightGO.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            lightGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Mesa";
            table.layer = LayerMask.NameToLayer("Ignore Raycast");
            table.transform.localScale = new Vector3(20f, 0.4f, 18f);
            table.transform.position = new Vector3(0f, -0.2f, 0f);
            ConfigureRenderer(table.GetComponent<MeshRenderer>(), tableMat);

            var boss = new GameObject("Jefe");
            boss.transform.position = new Vector3(0f, 0.06f, 0f);
            var bossBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bossBody.name = "Cuerpo";
            Object.DestroyImmediate(bossBody.GetComponent<Collider>());
            bossBody.transform.SetParent(boss.transform, false);
            bossBody.transform.localScale = new Vector3(1.6f, 0.12f, 2.2f);
            ConfigureRenderer(bossBody.GetComponent<MeshRenderer>(), bossMat);
            AttachPlate(boss.transform, "UI/PlacaEstadoJefe", 0.5f);
            boss.AddComponent<DescensoCartas3D.Combat.CombatCardStatusUI>();

            var boardGO = new GameObject("Tablero");
            var board = boardGO.AddComponent<BoardManager3D>();
            CreateSection("Seccion_Izquierda", BoardSection.Side.Left, boardGO.transform, slotPrefab, boss.transform, board);
            CreateSection("Seccion_Derecha", BoardSection.Side.Right, boardGO.transform, slotPrefab, boss.transform, board);
            CreateSection("Seccion_Abajo", BoardSection.Side.Down, boardGO.transform, slotPrefab, boss.transform, board);
            // The slots live in the scene as children of each section (3 × 2); sections only show a subset at play time.
            foreach (BoardSection section in boardGO.GetComponentsInChildren<BoardSection>())
                BoardGridBuilder.Build(section, slotPrefab, boss.transform, false);

            var handGO = new GameObject("Mano");
            handGO.transform.position = new Vector3(0f, 0.06f, -7.2f);
            const float gap = 1.4f;
            float startX = -(HandCards - 1) * gap * 0.5f;
            for (int i = 0; i < HandCards; i++)
            {
                var cardGO = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab);
                cardGO.transform.SetParent(handGO.transform, false);
                cardGO.transform.localPosition = new Vector3(startX + i * gap, 0f, 0f);
                cardGO.name = $"Carta_{i + 1}";
                cardGO.GetComponent<MeshRenderer>().sharedMaterial = cardMat;
                cardGO.GetComponent<Card3D>().ConfigureIdentity($"Carta_{i + 1}");
            }

            var controllerGO = new GameObject("TableController");
            var controller = controllerGO.AddComponent<TableInteractionController>();
            controller.Configure(cam, board);

            ReadyController ready = BuildReadyUI(board);

            var combatGO = new GameObject("CombatSystem");
            var combat = combatGO.AddComponent<CombatController>();
            var monitor = combatGO.GetComponent<CombatMonitorUI>();
            if (monitor == null) monitor = combatGO.AddComponent<CombatMonitorUI>();
            var actionMenu = combatGO.GetComponent<CombatActionMenuUI>();
            if (actionMenu == null) actionMenu = combatGO.AddComponent<CombatActionMenuUI>();
            var slotTooltip = combatGO.GetComponent<SpecialSlotTooltipUI>();
            if (slotTooltip == null) slotTooltip = combatGO.AddComponent<SpecialSlotTooltipUI>();
            var itemHand = combatGO.GetComponent<CombatItemHandUI>();
            if (itemHand == null) itemHand = combatGO.AddComponent<CombatItemHandUI>();
            var itemOffer = combatGO.GetComponent<CombatItemOfferUI>();
            if (itemOffer == null) itemOffer = combatGO.AddComponent<CombatItemOfferUI>();
            combat.Configure(board, controller, ready, combatCatalog, boss);
            monitor.Configure(combat);
            actionMenu.Configure(combat);
            slotTooltip.Configure(combat);
            itemHand.Configure(combat);
            itemOffer.Configure(combat);
            CombatCardActionSceneBuilder.BuildForController(combat);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void CreateSection(string name, BoardSection.Side side, Transform parent, GameObject slotPrefab, Transform boss, BoardManager3D board)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var section = go.AddComponent<BoardSection>();
            section.Configure(slotPrefab, boss, board, side);
        }

        private static ReadyController BuildReadyUI(BoardManager3D board)
        {
            if (Object.FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var canvasGO = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var canvasRect = canvasGO.GetComponent<RectTransform>();
            canvasRect.localPosition = Vector3.zero;
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one;
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.zero;
            canvasRect.anchoredPosition = Vector2.zero;
            canvasRect.sizeDelta = Vector2.zero;
            canvasRect.pivot = new Vector2(0.5f, 0.5f);
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            // Expand: en 16:9 es igual que antes; en ultrawide (21:9, 32:9) la UI escala con el alto y nunca
            // pierde espacio vertical (con un término medio 0,5 el canvas se quedaba en ~640 de alto a 32:9).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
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
            rc.Configure(board, button, counter);
            return rc;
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

    }
}
