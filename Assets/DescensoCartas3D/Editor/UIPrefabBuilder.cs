using System.IO;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Creates the combat UI prefabs (Resources/UI) the first time and places one instance of each panel under the
    /// CombatUI canvas of the scene. It never overwrites a prefab that already exists: once created, a prefab is
    /// yours to edit in the Inspector and the game reads it as it is. To get a factory-fresh prefab back, delete it
    /// and run "Crear prefabs de UI que falten" again.
    /// </summary>
    public static class UIPrefabBuilder
    {
        public const string PrefabFolder = "Assets/DescensoCartas3D/Resources/UI";
        private const string SpriteFolder = "Assets/DescensoCartas3D/Resources/UI/Belmont";
        private const string ScenePath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private const string GlowTexturePath = SpriteFolder + "/Resplandor.png";
        private const string DiscTexturePath = SpriteFolder + "/Disco.png";
        private const string AdditiveMaterialPath = SpriteFolder + "/M_UI_Aditivo.mat";
        private const string JudgeArtPath = "Assets/UI/Images/Juez_Art.png";

        private static readonly Color Veil = new Color(0.025f, 0.008f, 0.018f, 1f);

        [MenuItem("Tools/Descenso al Infierno/UI/Crear prefabs de UI que falten")]
        public static void CreateMissingPrefabs()
        {
            EnsureSharedAssets();
            EnsurePrefab(CombatItemCardUI.PrefabName, BuildItemCard);
            EnsurePrefab(CombatItemHandUI.PrefabName, BuildItemHand);
            EnsurePrefab(CombatItemOfferUI.PrefabName, BuildItemOffer);
            EnsurePrefab(CombatItemConfirmationUI.PrefabName, BuildItemConfirmation);
            EnsurePrefab(CombatPhaseBannerUI.PrefabName, BuildPhaseBanner);
            EnsurePrefab(CombatMonitorUI.PrefabName, BuildMonitor);
            EnsurePrefab(SpecialSlotTooltipUI.PrefabName, BuildSlotTooltip);
            EnsurePrefab(CombatKeywordTooltipUI.PrefabName, BuildKeywordTooltip);
            EnsurePrefab(CombatRollUI.PrefabName, BuildRollWindow);
            EnsurePrefab(CombatDiceStageUI.PrefabName, BuildDiceStage);
            EnsurePrefab(CombatAnnouncementUI.PrefabName, BuildAnnouncements);
            EnsurePrefab("ValorFlotante", BuildFloatingValue);
            AssetDatabase.SaveAssets();
            Debug.Log("[UI] Prefabs de UI comprobados en " + PrefabFolder + ".");
        }

        [MenuItem("Tools/Descenso al Infierno/UI/Colocar la UI en la escena activa")]
        public static void InstallInActiveScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            CreateMissingPrefabs();
            Scene scene = SceneManager.GetActiveScene();
            InstallInScene(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Batch entry point: prefabs, then the MesaAuto scene.</summary>
        public static void BuildForMesaAuto()
        {
            CreateMissingPrefabs();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            InstallInScene(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------- scene
        /// <summary>
        /// One instance of each panel under the CombatUI canvas, so the HUD can be laid out by hand in the scene.
        /// Panels that already exist are left alone. The legacy scene objects (roll window, card detail, card
        /// tooltip) are turned into prefabs in place, keeping whatever layout they had.
        /// </summary>
        public static void InstallInScene(Scene scene)
        {
            Canvas canvas = FindCombatCanvas(scene);
            if (canvas == null)
            {
                Debug.LogWarning("[UI] La escena no tiene el canvas CombatUI; no se coloca la UI.");
                return;
            }
            ConvertLegacyRollWindow(canvas);
            ConvertLegacyActionMenu(canvas, scene);

            EnsureInstance<CombatMonitorView>(canvas, CombatMonitorUI.PrefabName, true);
            EnsureInstance<CombatPhaseBannerView>(canvas, CombatPhaseBannerUI.PrefabName, true);
            EnsureInstance<CombatItemHandView>(canvas, CombatItemHandUI.PrefabName, true);
            EnsureInstance<CombatAnnouncementUI>(canvas, CombatAnnouncementUI.PrefabName, true);
            EnsureInstance<CombatRollView>(canvas, CombatRollUI.PrefabName, false);
            EnsureInstance<CombatItemConfirmationView>(canvas, CombatItemConfirmationUI.PrefabName, false);
            EnsureInstance<CombatItemOfferView>(canvas, CombatItemOfferUI.PrefabName, false);
            EnsureInstance<SpecialSlotTooltipView>(canvas, SpecialSlotTooltipUI.PrefabName, false);
            EnsureInstance<CombatKeywordTooltipView>(canvas, CombatKeywordTooltipUI.PrefabName, false);
            EditorUtility.SetDirty(canvas.gameObject);
        }

        private static Canvas FindCombatCanvas(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "CombatUI")
                {
                    Canvas canvas = root.GetComponent<Canvas>();
                    if (canvas != null) return canvas;
                }
            return null;
        }

        private static void EnsureInstance<T>(Canvas canvas, string prefabName, bool active) where T : Component
        {
            if (canvas.GetComponentInChildren<T>(true) != null) return;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{prefabName}.prefab");
            if (prefab == null) return;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
            instance.name = prefabName;
            instance.SetActive(active);
        }

        // -------------------------------------------------------- legacy -> prefab
        /// <summary>The roll window was authored in the scene as CombatRollGate: give it its view and templates and make it a prefab.</summary>
        private static void ConvertLegacyRollWindow(Canvas canvas)
        {
            string prefabPath = $"{PrefabFolder}/{CombatRollUI.PrefabName}.prefab";
            Transform legacy = canvas.transform.Find("CombatRollGate");
            if (legacy == null) return;
            if (legacy.GetComponent<CombatRollView>() != null) return;
            // The factory prefab already exists (built from scratch): drop the legacy object, the instance replaces it.
            if (File.Exists(prefabPath))
            {
                Object.DestroyImmediate(legacy.gameObject);
                return;
            }
        }

        /// <summary>Card detail and inspection tooltip were authored in the scene: dress them once and make them prefabs.</summary>
        private static void ConvertLegacyActionMenu(Canvas canvas, Scene scene)
        {
            RectTransform tooltip = canvas.transform.Find("CardInspectionTooltip") as RectTransform;
            RectTransform detail = canvas.transform.Find("CombatCardDetailUI") as RectTransform;
            if (tooltip != null && !PrefabUtility.IsPartOfPrefabInstance(tooltip.gameObject))
            {
                Image tooltipImage = tooltip.GetComponent<Image>();
                if (tooltipImage != null) CombatUITheme.SkinPlate(tooltipImage, PlateStyle.Dark, 0.97f);
                Text content = tooltip.Find("Content") != null ? tooltip.Find("Content").GetComponent<Text>() : null;
                if (content != null) CombatUITheme.StyleText(content, TextRole.Body);
                SaveSceneObjectAsPrefab(tooltip.gameObject, "TooltipCarta");
            }
            if (detail != null && !PrefabUtility.IsPartOfPrefabInstance(detail.gameObject))
            {
                Image backdrop = detail.GetComponent<Image>();
                if (backdrop != null && backdrop.sprite == null) backdrop.color = new Color(Veil.r, Veil.g, Veil.b, 0.88f);
                SkinChildPlate(detail, "Content", PlateStyle.Dark);
                // La columna de la carta conserva su arte (el marco de la carta): no se le pone placa.
                Transform actions = detail.Find("Content/ActionsColumn");
                Image actionsImage = actions != null ? actions.GetComponent<Image>() : null;
                if (actionsImage != null) actionsImage.color = new Color(0f, 0f, 0f, 0f);
                StyleChildText(detail, "Content/CardColumn/Name", TextRole.TitleGold, null, 2.5f);
                StyleChildText(detail, "Content/CardColumn/Role", TextRole.Caption, null, 0f);
                StyleChildText(detail, "Content/CardColumn/Vitals", TextRole.BodyBold, null, 0f);
                StyleChildText(detail, "Content/CardColumn/Shield", TextRole.BodyBold, CombatUITheme.Ice, 0f);
                StyleChildText(detail, "Content/CardColumn/Attack", TextRole.BodyBold, null, 0f);
                StyleChildText(detail, "Content/CardColumn/AbilityName", TextRole.Title, null, 0f);
                StyleChildText(detail, "Content/CardColumn/AbilityDescription", TextRole.Body, null, 0f);
                StyleChildText(detail, "Content/CardColumn/Cooldown", TextRole.Caption, null, 0f);
                StyleChildButton(detail, "Content/ActionsColumn/Attack", ButtonStyle.Primary);
                StyleChildButton(detail, "Content/ActionsColumn/Ability", ButtonStyle.Primary);
                StyleChildButton(detail, "Content/ActionsColumn/Move", ButtonStyle.Primary);
                StyleChildButton(detail, "Content/ActionsColumn/Return", ButtonStyle.Secondary);
                SaveSceneObjectAsPrefab(detail.gameObject, "DetalleCarta");
            }
        }

        private static void SaveSceneObjectAsPrefab(GameObject sceneObject, string prefabName)
        {
            string path = $"{PrefabFolder}/{prefabName}.prefab";
            if (File.Exists(path)) return;
            PrefabUtility.SaveAsPrefabAssetAndConnect(sceneObject, path, InteractionMode.AutomatedAction);
        }

        private static void SkinChildPlate(Transform root, string path, PlateStyle style)
        {
            Transform child = root.Find(path);
            Image image = child != null ? child.GetComponent<Image>() : null;
            if (image != null) CombatUITheme.SkinPlate(image, style, 1f);
        }

        private static void StyleChildText(Transform root, string path, TextRole role, Color? color, float shadow)
        {
            Transform child = root.Find(path);
            Text text = child != null ? child.GetComponent<Text>() : null;
            if (text == null) return;
            CombatUITheme.StyleText(text, role, color);
            if (shadow > 0f) CombatUITheme.AddShadow(text, shadow, 0.9f);
        }

        private static void StyleChildButton(Transform root, string path, ButtonStyle style)
        {
            Transform child = root.Find(path);
            Button button = child != null ? child.GetComponent<Button>() : null;
            if (button != null) CombatUITheme.StyleButton(button, style);
        }

        // ----------------------------------------------------------- shared assets
        private static void EnsureSharedAssets()
        {
            Directory.CreateDirectory(PrefabFolder);
            Directory.CreateDirectory(SpriteFolder);
            EnsureSprite("Plate_Dark", () => CombatUITheme.PaintedPlate(PlateStyle.Dark), new Vector4(30f, 30f, 30f, 30f));
            EnsureSprite("Plate_Crimson", () => CombatUITheme.PaintedPlate(PlateStyle.Crimson), new Vector4(30f, 30f, 30f, 30f));
            EnsureSprite("Plate_Frame", () => CombatUITheme.PaintedPlate(PlateStyle.Frame), new Vector4(30f, 30f, 30f, 30f));
            EnsureSprite("Plate_Inset", () => CombatUITheme.PaintedPlate(PlateStyle.Inset), new Vector4(30f, 30f, 30f, 30f));
            EnsureSprite("Plate_Slate", () => CombatUITheme.PaintedPlate(PlateStyle.Slate), new Vector4(30f, 30f, 30f, 30f));
            EnsureSprite("Diamond", CombatUITheme.PaintedDiamond, Vector4.zero);
            EnsureSprite("Divider", CombatUITheme.PaintedDivider, new Vector4(40f, 0f, 40f, 0f));
            EnsureSprite("Round", CombatUITheme.PaintedRound, new Vector4(20f, 20f, 20f, 20f));
            // Pictogramas de cifras y títulos: se exportan una vez; a partir de ahí manda el PNG.
            const string iconFolder = "Assets/DescensoCartas3D/Resources/UI/Iconos";
            Directory.CreateDirectory(iconFolder);
            foreach (string icon in CombatUITheme.IconNames())
            {
                string iconPath = $"{iconFolder}/Icono_{icon}.png";
                if (File.Exists(iconPath)) continue;
                Texture2D painted = CombatUITheme.PaintedIcon(icon);
                if (painted == null) continue;
                File.WriteAllBytes(iconPath, painted.EncodeToPNG());
                Object.DestroyImmediate(painted);
                AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(iconPath) is TextureImporter iconImporter)
                {
                    iconImporter.textureType = TextureImporterType.Default;
                    iconImporter.alphaIsTransparency = true;
                    iconImporter.mipmapEnabled = false;
                    iconImporter.wrapMode = TextureWrapMode.Clamp;
                    iconImporter.textureCompression = TextureImporterCompression.Uncompressed;
                    iconImporter.SaveAndReimport();
                }
            }
            EnsureTexture(GlowTexturePath, 128, (u, v) =>
            {
                float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.1f);
                return new Color(1f, 1f, 1f, a);
            });
            EnsureTexture(DiscTexturePath, 96, (u, v) =>
            {
                float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 96f;
                return new Color(1f, 1f, 1f, Mathf.Clamp01(47f - d));
            });
            if (AssetDatabase.LoadAssetAtPath<Material>(AdditiveMaterialPath) == null)
            {
                Shader additive = Shader.Find("Descenso/UI/Additive");
                if (additive != null) AssetDatabase.CreateAsset(new Material(additive) { name = "M_UI_Aditivo" }, AdditiveMaterialPath);
            }
            AssetDatabase.Refresh();
        }

        private static void EnsureSprite(string name, System.Func<Sprite> paint, Vector4 border)
        {
            string path = $"{SpriteFolder}/{name}.png";
            if (File.Exists(path)) return;
            Sprite sprite = paint();
            Texture2D source = sprite.texture;
            var readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            readable.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
            readable.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, readable.EncodeToPNG());
            Object.DestroyImmediate(readable);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        private static void EnsureTexture(string path, int size, System.Func<float, float, Color> paint)
        {
            if (File.Exists(path)) return;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = paint((x + 0.5f) / size, (y + 0.5f) / size);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static Texture2D GlowTexture => AssetDatabase.LoadAssetAtPath<Texture2D>(GlowTexturePath);
        private static Texture2D DiscTexture => AssetDatabase.LoadAssetAtPath<Texture2D>(DiscTexturePath);
        private static Material AdditiveMaterial => AssetDatabase.LoadAssetAtPath<Material>(AdditiveMaterialPath);

        // ------------------------------------------------------------ prefab files
        private static void EnsurePrefab(string name, System.Func<GameObject> build)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            if (File.Exists(path)) return;
            GameObject root = build();
            if (root == null) return;
            root.name = name;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Debug.Log("[UI] Prefab creado: " + path);
        }

        // ------------------------------------------------------------------ panels
        private static GameObject BuildItemCard()
        {
            // Authored at the largest size it is shown (the offer): smaller uses scale it down and stay sharp.
            var root = new GameObject(CombatItemCardUI.PrefabName, typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
                typeof(CombatItemCardMotionUI), typeof(CombatItemCardUI));
            var rect = (RectTransform)root.transform;
            Center(rect, new Vector2(244f, 338f), Vector2.zero);
            Image background = root.GetComponent<Image>();
            CombatUITheme.SkinPlate(background, PlateStyle.Dark, 0.99f);
            background.raycastTarget = true;
            CanvasGroup group = root.GetComponent<CanvasGroup>();

            Text title = Label("Titulo", rect, "OBJETO", TextRole.Title, 26, TextAnchor.MiddleCenter);
            CombatUITheme.AddShadow(title, 1.5f, 0.9f);
            // Long names shrink instead of breaking mid-word in the wide serif.
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 14;
            title.resizeTextMaxSize = 26;
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            Band(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(16f, -78f), new Vector2(-16f, -18f));

            Image accent = SpriteImage("Filete", rect, CombatUITheme.Divider, CombatUITheme.Gold, true);
            Band(accent.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -92f), new Vector2(-22f, -80f));
            accent.rectTransform.pivot = new Vector2(0.5f, 1f);

            Text description = Label("Descripcion", rect, "Descripción del objeto.", TextRole.Body, 19, TextAnchor.UpperLeft);
            description.verticalOverflow = VerticalWrapMode.Truncate;
            Band(description.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 52f), new Vector2(-20f, -102f));

            Text footer = Label("Pie", rect, "CLIC PARA USAR", TextRole.Caption, 15, TextAnchor.MiddleCenter);
            footer.verticalOverflow = VerticalWrapMode.Truncate;
            Band(footer.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(14f, 12f), new Vector2(-14f, 46f));

            CombatItemCardUI card = root.GetComponent<CombatItemCardUI>();
            AddItemCardSelection(card);
            SetRef(card, "cardRect", rect);
            SetRef(card, "background", background);
            SetRef(card, "accent", accent);
            SetRef(card, "titleText", title);
            SetRef(card, "descriptionText", description);
            SetRef(card, "footerText", footer);
            SetRef(card, "canvasGroup", group);
            return root;
        }

        /// <summary>
        /// The chosen-card look of an item card: a gold veil over the plate and a gold halo on its edge, both additive
        /// and hidden until the card is chosen (<see cref="CombatItemCardUI.SetSelected"/> lights and pulses them).
        /// Adds only what the card is missing.
        /// </summary>
        internal static int AddItemCardSelection(CombatItemCardUI card)
        {
            if (card == null) return 0;
            var serialized = new SerializedObject(card);
            SerializedProperty halo = serialized.FindProperty("selectionHalo");
            SerializedProperty wash = serialized.FindProperty("selectionWash");
            if (halo.objectReferenceValue != null && wash.objectReferenceValue != null) return 0;

            var rect = (RectTransform)card.transform;
            Material additive = AdditiveMaterial;
            Color gold = CombatUITheme.GoldLight;

            Image veil = Solid("SeleccionVelo", rect, new Color(gold.r, gold.g, gold.b, 0.18f), false);
            veil.material = additive;
            Band(veil.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            veil.transform.SetSiblingIndex(0);
            veil.gameObject.SetActive(false);

            Image ring = SpriteImage("SeleccionHalo", rect, AssetDatabase.LoadAssetAtPath<Sprite>(SpriteFolder + "/Plate_Frame.png"), gold, true);
            ring.material = additive;
            Band(ring.rectTransform, Vector2.zero, Vector2.one, new Vector2(-14f, -14f), new Vector2(14f, 14f));
            ring.transform.SetSiblingIndex(1);
            ring.gameObject.SetActive(false);

            halo.objectReferenceValue = ring;
            wash.objectReferenceValue = veil;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return 2;
        }

        private static GameObject BuildItemHand()
        {
            var root = new GameObject(CombatItemHandUI.PrefabName, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CombatItemHandView));
            var rect = (RectTransform)root.transform;
            Place(rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1360f, 340f), Vector2.zero);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 15;
            var view = root.GetComponent<CombatItemHandView>();

            RectTransform cards = NewRect("Cartas", rect);
            Stretch(cards);
            view.cardsRoot = cards;

            Image context = Plate("AccionContexto", rect, PlateStyle.Dark, 0.96f, true);
            Place(context.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(244f, 58f), new Vector2(-18f, 18f));
            Button action = Btn("Accion", context.transform, "TERMINAR TURNO", ButtonStyle.Primary, 15);
            Place((RectTransform)action.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(234f, 48f), new Vector2(-5f, 0f));
            view.contextPanel = context.rectTransform;
            view.contextButton = action;
            view.contextLabel = action.GetComponentInChildren<Text>(true);
            // Choosing an item's hero happens on the board (the cards blink); the context button cancels it.
            return root;
        }

        private static GameObject BuildItemOffer()
        {
            var root = new GameObject(CombatItemOfferUI.PrefabName, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image), typeof(CombatItemOfferView));
            var rect = (RectTransform)root.transform;
            Stretch(rect);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;
            Image overlay = root.GetComponent<Image>();
            overlay.color = new Color(Veil.r, Veil.g, Veil.b, 0.9f);
            overlay.raycastTarget = true;
            var view = root.GetComponent<CombatItemOfferView>();

            Text title = Label("Titulo", rect, "ELIGE UN OBJETO", TextRole.TitleGold, 36, TextAnchor.MiddleCenter);
            CombatUITheme.AddShadow(title, 2.5f, 0.9f);
            Band(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(120f, -125f), new Vector2(-120f, -54f));
            Image rule = SpriteImage("FileteTitulo", rect, CombatUITheme.Divider, CombatUITheme.Gold, true);
            Place(rule.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(520f, 10f), new Vector2(0f, -132f));
            Text prompt = Label("Indicacion", rect, "Escoge un objeto para tu mano.", TextRole.Body, 21, TextAnchor.MiddleCenter);
            Band(prompt.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(160f, -177f), new Vector2(-160f, -126f));

            RectTransform cards = NewRect("Cartas", rect);
            Center(cards, new Vector2(920f, 380f), new Vector2(0f, -12f));

            Button confirm = Btn("Confirmar", rect, "ACEPTAR", ButtonStyle.Primary, 20);
            Place((RectTransform)confirm.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(286f, 60f), new Vector2(0f, 54f));

            view.titleText = title;
            view.promptText = prompt;
            view.cardsRoot = cards;
            view.confirmButton = confirm;
            view.confirmLabel = confirm.GetComponentInChildren<Text>(true);
            return root;
        }

        private static GameObject BuildItemConfirmation()
        {
            var root = new GameObject(CombatItemConfirmationUI.PrefabName, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image), typeof(CombatItemConfirmationView));
            var rect = (RectTransform)root.transform;
            Stretch(rect);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 180;
            Image dim = root.GetComponent<Image>();
            dim.color = new Color(Veil.r, Veil.g, Veil.b, 0.74f);
            dim.raycastTarget = true;
            var view = root.GetComponent<CombatItemConfirmationView>();

            Image panel = Plate("Marco", rect, PlateStyle.Dark, 1f, true);
            Center(panel.rectTransform, new Vector2(820f, 470f), Vector2.zero);
            Image rule = SpriteImage("FileteTitulo", panel.transform, CombatUITheme.Divider, CombatUITheme.Gold, true);
            Place(rule.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(420f, 10f), new Vector2(0f, -60f));
            Text title = Label("Titulo", panel.transform, "¿USAR ESTE OBJETO?", TextRole.TitleGold, 25, TextAnchor.UpperCenter);
            CombatUITheme.AddShadow(title, 2f, 0.9f);
            TopBand(title.rectTransform, 18f, 54f, 24f);
            Text actor = Label("Actor", panel.transform, "HÉROE ACTIVO", TextRole.Caption, 15, TextAnchor.UpperCenter);
            TopBand(actor.rectTransform, 66f, 92f, 24f);

            RectTransform cardSlot = NewRect("Carta", panel.transform);
            Place(cardSlot, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(210f, 292f), new Vector2(36f, -18f));
            CombatItemCardUI card = null;
            GameObject cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{CombatItemCardUI.PrefabName}.prefab");
            if (cardPrefab != null)
            {
                var cardObject = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, cardSlot);
                cardObject.name = "CartaObjeto";
                card = cardObject.GetComponent<CombatItemCardUI>();
                ((RectTransform)cardObject.transform).anchoredPosition = Vector2.zero;
                cardObject.transform.localScale = Vector3.one * (264f / 338f);
            }

            Image details = Plate("Detalles", panel.transform, PlateStyle.Inset, 1f, true);
            Band(details.rectTransform, Vector2.zero, Vector2.one, new Vector2(270f, 100f), new Vector2(-28f, -104f));
            Text itemName = Label("NombreObjeto", details.transform, "OBJETO", TextRole.TitleGold, 23, TextAnchor.UpperLeft);
            TopBand(itemName.rectTransform, 16f, 52f, 20f);
            Text description = Label("Descripcion", details.transform, "Descripción.", TextRole.Body, 17, TextAnchor.UpperLeft);
            description.verticalOverflow = VerticalWrapMode.Truncate;
            TopBand(description.rectTransform, 58f, 136f, 20f);
            Text impact = Label("Impacto", details.transform, "Efecto al confirmar.", TextRole.BodyBold, 16, TextAnchor.UpperLeft, CombatUITheme.Ice);
            impact.verticalOverflow = VerticalWrapMode.Truncate;
            TopBand(impact.rectTransform, 146f, 252f, 20f);

            Button confirm = Btn("Confirmar", panel.transform, "USAR OBJETO", ButtonStyle.Primary, 17);
            Place((RectTransform)confirm.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(220f, 56f), new Vector2(-28f, 24f));
            Button cancel = Btn("Cancelar", panel.transform, "CANCELAR", ButtonStyle.Secondary, 17);
            Place((RectTransform)cancel.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(180f, 56f), new Vector2(-264f, 24f));

            view.panel = panel.rectTransform;
            view.itemCard = card;
            view.actorText = actor;
            view.itemNameText = itemName;
            view.descriptionText = description;
            view.impactText = impact;
            view.confirmButton = confirm;
            view.cancelButton = cancel;
            return root;
        }

        private static GameObject BuildPhaseBanner()
        {
            var root = new GameObject(CombatPhaseBannerUI.PrefabName, typeof(RectTransform), typeof(Image), typeof(CombatPhaseBannerView));
            var rect = (RectTransform)root.transform;
            Place(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(780f, 92f), new Vector2(0f, -18f));
            Image background = root.GetComponent<Image>();
            // Gothic plate: near-black crimson with a double gold line and corner gems.
            CombatUITheme.SkinPlate(background, PlateStyle.Dark, 0.94f);
            background.raycastTarget = false;
            CombatUITheme.AddDiamond(rect, new Vector2(-390f, 0f), 22f, CombatUITheme.GoldLight, "GemaIzquierda");
            CombatUITheme.AddDiamond(rect, new Vector2(390f, 0f), 22f, CombatUITheme.GoldLight, "GemaDerecha");

            Text phase = Label("Fase", rect, "FASE: PREPARACIÓN", TextRole.Title, 25, TextAnchor.MiddleCenter);
            CombatUITheme.AddShadow(phase, 2f, 0.9f);
            phase.horizontalOverflow = HorizontalWrapMode.Overflow;
            phase.verticalOverflow = VerticalWrapMode.Truncate;
            Band(phase.rectTransform, new Vector2(0f, 0.48f), Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, -8f));

            Text instruction = Label("Instruccion", rect, "Coloca 3 pecadores y pulsa READY.", TextRole.Body, 18, TextAnchor.MiddleCenter, CombatUITheme.Muted);
            instruction.verticalOverflow = VerticalWrapMode.Truncate;
            Band(instruction.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(16f, 8f), new Vector2(-16f, 0f));

            var view = root.GetComponent<CombatPhaseBannerView>();
            view.background = background;
            view.phaseText = phase;
            view.instructionText = instruction;
            view.normalColor = CombatUITheme.Ivory;
            view.preparationColor = CombatUITheme.GoldLight;
            view.bossColor = CombatUITheme.Salmon;
            view.victoryColor = CombatUITheme.TealLight;
            view.rollColor = CombatUITheme.Ice;
            return root;
        }

        private static GameObject BuildMonitor()
        {
            var root = new GameObject(CombatMonitorUI.PrefabName, typeof(RectTransform), typeof(Image), typeof(CombatMonitorView));
            var rect = (RectTransform)root.transform;
            Place(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(390f, 124f), new Vector2(16f, -16f));
            Image image = root.GetComponent<Image>();
            CombatUITheme.SkinPlate(image, PlateStyle.Dark, 0.88f);
            image.raycastTarget = false;
            Text log = Label("Texto", rect, "Coloca 3 héroes y pulsa READY.", TextRole.Body, 17, TextAnchor.UpperLeft);
            log.verticalOverflow = VerticalWrapMode.Truncate;
            Band(log.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 12f), new Vector2(-16f, -12f));
            root.GetComponent<CombatMonitorView>().logText = log;
            return root;
        }

        private static GameObject BuildSlotTooltip()
        {
            var root = new GameObject(SpecialSlotTooltipUI.PrefabName, typeof(RectTransform), typeof(Image), typeof(SpecialSlotTooltipView));
            var rect = (RectTransform)root.transform;
            Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(420f, 124f), Vector2.zero);
            Image image = root.GetComponent<Image>();
            CombatUITheme.SkinPlate(image, PlateStyle.Dark, 0.96f);
            image.raycastTarget = false;
            Text text = Label("Texto", rect, "<b>Casilla Especial</b>\nDescripción del efecto.", TextRole.Body, 18, TextAnchor.UpperLeft);
            text.supportRichText = true;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            Band(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 12f), new Vector2(-16f, -12f));
            root.GetComponent<SpecialSlotTooltipView>().tooltipText = text;
            return root;
        }

        /// <summary>
        /// The drawing behind a keyword: the Judge framed on top, a gold line for the front edge and a 3 × 2 section
        /// with the hero's card. No text: the cells that blink say what the word means.
        /// </summary>
        private static GameObject BuildKeywordTooltip()
        {
            var root = new GameObject(CombatKeywordTooltipUI.PrefabName, typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
                typeof(CombatKeywordTooltipView), typeof(CombatKeywordTooltipUI));
            var rect = (RectTransform)root.transform;
            // Centre anchor and top-left pivot: CombatKeywordTooltipUI places the corner next to the pointer.
            Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(236f, 232f), Vector2.zero);
            Image panel = root.GetComponent<Image>();
            CombatUITheme.SkinPlate(panel, PlateStyle.Dark, 0.97f);
            panel.raycastTarget = false;
            CanvasGroup group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var view = root.GetComponent<CombatKeywordTooltipView>();
            var top = new Vector2(0.5f, 1f);
            var middle = new Vector2(0.5f, 0.5f);

            // The Judge on top: the side of the section that faces it is the front.
            RawImage glow = Raw("Resplandor", rect, GlowTexture, AdditiveMaterial);
            glow.color = new Color(CombatUITheme.FireRed.r, CombatUITheme.FireRed.g, CombatUITheme.FireRed.b, 0.6f);
            Place(glow.rectTransform, top, middle, new Vector2(210f, 120f), new Vector2(0f, -44f));
            glow.gameObject.SetActive(false);
            var window = new GameObject("Jefe", typeof(RectTransform), typeof(RectMask2D));
            window.transform.SetParent(rect, false);
            var windowRect = (RectTransform)window.transform;
            Place(windowRect, top, middle, new Vector2(100f, 62f), new Vector2(0f, -44f));
            Image judge = SpriteImage("Retrato", windowRect, AssetDatabase.LoadAssetAtPath<Sprite>(JudgeArtPath), Color.white, false);
            // Juez_Art is 1500 × 2100 with the skull near the top: show the head and shoulders.
            Center(judge.rectTransform, new Vector2(150f, 210f), new Vector2(5f, -63f));
            Image frame = Plate("Marco", rect, PlateStyle.Frame, 1f, false);
            frame.pixelsPerUnitMultiplier = 3f;
            Place(frame.rectTransform, top, middle, new Vector2(108f, 70f), new Vector2(0f, -44f));
            Image edge = SpriteImage("Frente", rect, CombatUITheme.Divider, CombatUITheme.Gold, true);
            Place(edge.rectTransform, top, middle, new Vector2(186f, 10f), new Vector2(0f, -88f));

            // The section: front row (next to the Judge) first, left to right, then the back row.
            Image board = Plate("Seccion", rect, PlateStyle.Inset, 0.95f, false);
            board.pixelsPerUnitMultiplier = 2f;
            Place(board.rectTransform, top, top, new Vector2(186f, 124f), new Vector2(0f, -98f));
            Sprite round = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteFolder + "/Round.png");
            view.cells = new Image[6];
            for (int row = 0; row < 2; row++)
            for (int column = 0; column < 3; column++)
            {
                Image cell = SpriteImage($"Casilla_{row}_{column}", rect, round, view.cellNormal, true);
                cell.pixelsPerUnitMultiplier = 2.5f;
                Place(cell.rectTransform, top, middle, new Vector2(50f, 50f), new Vector2((column - 1) * 58f, -131f - row * 58f));
                view.cells[row * 3 + column] = cell;
            }

            // The hero's card, drawn over the cells; CombatKeywordTooltipUI moves it onto its cell.
            Image hero = Plate("Heroe", rect, PlateStyle.Crimson, 1f, false);
            hero.pixelsPerUnitMultiplier = 3f;
            Place(hero.rectTransform, top, middle, new Vector2(30f, 40f), new Vector2(0f, -131f));
            CombatUITheme.AddDiamond(hero.rectTransform, Vector2.zero, 12f, CombatUITheme.GoldLight, "Gema");
            AddHardShadow(hero.gameObject);

            view.hero = hero.rectTransform;
            view.boss = judge;
            view.bossGlow = glow;
            // Its own draw order, above the card detail (a modal canvas) whose words it explains.
            UIReadabilityInstaller.EnsureSortedCanvas(root, UIReadabilityInstaller.KeywordTooltipSortingOrder, false);
            return root;
        }

        private static GameObject BuildRollWindow()
        {
            var root = new GameObject(CombatRollUI.PrefabName, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image), typeof(CombatRollView));
            var rect = (RectTransform)root.transform;
            Stretch(rect);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 160;
            Image dim = root.GetComponent<Image>();
            dim.color = new Color(Veil.r, Veil.g, Veil.b, 0.72f);
            dim.raycastTarget = true;
            var view = root.GetComponent<CombatRollView>();

            Image panel = Plate("Marco", rect, PlateStyle.Dark, 1f, true);
            Center(panel.rectTransform, new Vector2(1180f, 760f), Vector2.zero);
            Transform gate = panel.transform;
            Image rule = SpriteImage("FileteTitulo", gate, CombatUITheme.Divider, CombatUITheme.Gold, true);
            Place(rule.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(640f, 10f), new Vector2(0f, -118f));

            RawImage headerIcon = Raw("IconoCabecera", gate, null, null);
            Place(headerIcon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(52f, 52f), new Vector2(-260f, -50f));
            Text purpose = Label("Accion", gate, "ATAQUE BÁSICO", TextRole.TitleGold, 40, TextAnchor.MiddleCenter);
            purpose.horizontalOverflow = HorizontalWrapMode.Overflow;
            CombatUITheme.AddShadow(purpose, 2.5f, 0.9f);
            Band(purpose.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -78f), new Vector2(-40f, -22f));
            Text actor = Label("Actor", gate, "Héroe  ·  20/20 PV", TextRole.Caption, 18, TextAnchor.MiddleCenter);
            Band(actor.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -108f), new Vector2(-40f, -80f));

            // Dice faces.
            RectTransform faces = NewRect("Caras", gate);
            Place(faces, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(1100f, 160f), new Vector2(0f, -196f));
            Image faceImage = Plate("PlantillaCara", faces, PlateStyle.Crimson, 1f, false);
            Center(faceImage.rectTransform, new Vector2(88f, 100f), Vector2.zero);
            Text faceValue = Label("Valor", faceImage.transform, "6", TextRole.Number, 46, TextAnchor.MiddleCenter, CombatUITheme.GoldLight);
            Stretch(faceValue.rectTransform);
            AddHardShadow(faceValue.gameObject);
            var face = faceImage.gameObject.AddComponent<CombatRollFaceView>();
            face.value = faceValue;
            faceImage.gameObject.SetActive(false);

            // Equation chips.
            RectTransform equation = NewRect("Ecuacion", gate);
            Place(equation, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(1100f, 140f), new Vector2(0f, -352f));
            CombatRollChipView chip = BuildChip("PlantillaFicha", equation, new Vector2(122f, 96f), 42, 13, false);
            CombatRollChipView totalChip = BuildChip("PlantillaFichaTotal", equation, new Vector2(176f, 122f), 66, 15, true);
            Text op = Label("PlantillaOperador", equation, "+", TextRole.BodyBold, 40, TextAnchor.MiddleCenter, CombatUITheme.Muted);
            op.horizontalOverflow = HorizontalWrapMode.Overflow;
            Center(op.rectTransform, new Vector2(44f, 60f), Vector2.zero);
            op.gameObject.SetActive(false);

            // Effect row.
            Image effectRow = Plate("FilaEfecto", gate, PlateStyle.Inset, 1f, false);
            Band(effectRow.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -512f), new Vector2(-40f, -436f));
            RawImage effectIcon = Raw("IconoEfecto", effectRow.transform, null, null);
            Place(effectIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 40f), new Vector2(18f, 0f));
            Text effectText = Label("TextoEfecto", effectRow.transform, "Infligirá daño", TextRole.BodyBold, 24, TextAnchor.MiddleLeft);
            AddHardShadow(effectText.gameObject);
            Band(effectText.rectTransform, new Vector2(0f, 0.45f), Vector2.one, new Vector2(74f, 0f), new Vector2(-16f, -6f));
            Text effectNote = Label("NotaEfecto", effectRow.transform, string.Empty, TextRole.Caption, 15, TextAnchor.MiddleLeft);
            Band(effectNote.rectTransform, Vector2.zero, new Vector2(1f, 0.45f), new Vector2(74f, 6f), new Vector2(-16f, 0f));

            // Items.
            Text itemsTitle = Label("TituloObjetos", gate, "OBJETOS  ·  CLIC PARA APLICAR A LA TIRADA", TextRole.TitleGold, 15, TextAnchor.MiddleCenter);
            Band(itemsTitle.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -550f), new Vector2(-40f, -524f));
            RectTransform cards = NewRect("Cartas", gate);
            Place(cards, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(1100f, 150f), new Vector2(0f, -640f));
            Text empty = Label("SinObjetos", gate, "Sin objetos que modifiquen esta tirada", TextRole.Caption, 16, TextAnchor.MiddleCenter);
            Band(empty.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -700f), new Vector2(-40f, -580f));

            Button confirm = Btn("Aceptar", gate, "ACEPTAR", ButtonStyle.Primary, 24);
            Place((RectTransform)confirm.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(320f, 64f), new Vector2(-40f, 22f));
            Text hint = Label("Pista", gate, "Acepta el resultado para resolver la acción.", TextRole.Caption, 15, TextAnchor.MiddleLeft);
            Place(hint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(700f, 64f), new Vector2(40f, 22f));

            view.panel = panel.rectTransform;
            view.headerIcon = headerIcon;
            view.purposeText = purpose;
            view.actorText = actor;
            view.facesRoot = faces;
            view.faceTemplate = face;
            view.equationRoot = equation;
            view.chipTemplate = chip;
            view.totalChipTemplate = totalChip;
            view.operatorTemplate = op;
            view.effectIcon = effectIcon;
            view.effectText = effectText;
            view.effectNote = effectNote;
            view.itemsRoot = cards;
            view.itemsEmptyText = empty;
            view.confirmButton = confirm;
            view.confirmLabel = confirm.GetComponentInChildren<Text>(true);
            view.hintText = hint;
            view.diceColor = CombatUITheme.Crimson;
            view.utilityColor = CombatUITheme.Violet;
            view.healColor = CombatUITheme.Teal;
            view.shieldColor = CombatUITheme.Ice;
            view.neutralColor = CombatUITheme.Ivory;
            view.totalColor = CombatUITheme.GoldLight;
            return root;
        }

        private static CombatRollChipView BuildChip(string name, Transform parent, Vector2 size, int valueSize, int captionSize, bool total)
        {
            var chipObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(CombatRollChipView));
            chipObject.transform.SetParent(parent, false);
            var rect = (RectTransform)chipObject.transform;
            Center(rect, size, Vector2.zero);
            Image background = chipObject.GetComponent<Image>();
            background.color = Color.black;
            background.raycastTarget = false;
            Outline outline = chipObject.GetComponent<Outline>();
            outline.effectDistance = total ? new Vector2(3f, -3f) : new Vector2(1.5f, -1.5f);
            var view = chipObject.GetComponent<CombatRollChipView>();

            if (total)
            {
                RawImage glow = Raw("Resplandor", rect, GlowTexture, AdditiveMaterial);
                Center(glow.rectTransform, new Vector2(size.x * 1.7f, size.y * 2.1f), Vector2.zero);
                glow.color = new Color(CombatUITheme.GoldLight.r, CombatUITheme.GoldLight.g, CombatUITheme.GoldLight.b, 0.4f);
                view.glow = glow;
            }

            RawImage icon = Raw("Icono", rect, null, null);
            Place(icon.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, 24f), new Vector2(8f, -8f));
            Text value = Label("Valor", rect, total ? "12" : "+4", TextRole.Number, valueSize, TextAnchor.MiddleCenter);
            AddHardShadow(value.gameObject);
            // A long number or a multi-line origin shrinks to fit its chip: best fit with wrap, and Truncate so that it really
            // shrinks (with Overflow nothing is cut and best fit never fires). The total's number keeps a band tall enough for its size.
            value.resizeTextForBestFit = true;
            value.resizeTextMinSize = total ? 40 : 26;
            value.resizeTextMaxSize = valueSize;
            value.horizontalOverflow = HorizontalWrapMode.Wrap;
            value.verticalOverflow = VerticalWrapMode.Truncate;
            Band(value.rectTransform, new Vector2(0f, total ? 0.2f : 0.28f), Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, -6f));
            Text caption = Label("Leyenda", rect, total ? "TOTAL" : "BONO", TextRole.BodyBold, captionSize, TextAnchor.MiddleCenter);
            caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (!total)
            {
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 8;
                caption.resizeTextMaxSize = captionSize;
                caption.horizontalOverflow = HorizontalWrapMode.Wrap;
                caption.verticalOverflow = VerticalWrapMode.Truncate;
            }
            Band(caption.rectTransform, Vector2.zero, new Vector2(1f, 0.3f), new Vector2(4f, 4f), new Vector2(-4f, 0f));

            view.background = background;
            view.outline = outline;
            view.icon = icon;
            view.value = value;
            view.caption = caption;
            view.darken = total ? 0.55f : 0.72f;
            view.outlineAlpha = total ? 1f : 0.7f;
            view.whiteValue = total;
            chipObject.SetActive(false);
            return view;
        }

        private static GameObject BuildDiceStage()
        {
            const float frameWidth = 1360f;
            const float frameHeight = frameWidth * 504f / 1056f;
            Color gold = CombatUITheme.Gold;
            var root = new GameObject(CombatDiceStageUI.PrefabName, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster),
                typeof(CanvasGroup), typeof(Image), typeof(CombatDiceStageUI));
            var rect = (RectTransform)root.transform;
            Stretch(rect);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 160;
            Image dim = root.GetComponent<Image>();
            dim.color = new Color(Veil.r, Veil.g, Veil.b, 0.78f);
            dim.raycastTarget = true;

            RectTransform content = NewRect("Teatro", rect);
            Center(content, new Vector2(1440f, 820f), Vector2.zero);

            Text actor = StageText("Actor", content, 18, 378f, 28f, TextRole.TitleGold);
            Text purpose = StageText("Accion", content, 28, 340f, 42f, TextRole.Title);
            purpose.resizeTextForBestFit = true;
            purpose.resizeTextMinSize = 19;
            purpose.resizeTextMaxSize = 28;

            RectTransform frame = NewRect("Marco", content);
            Center(frame, new Vector2(frameWidth + 8f, frameHeight + 8f), new Vector2(0f, -12f));
            for (int side = -1; side <= 1; side += 2)
            {
                SolidAt("BordeHorizontal", frame, new Vector2(frameWidth + 8f, 3f), new Vector2(0f, side * (frameHeight * 0.5f + 2f)), gold);
                SolidAt("BordeVertical", frame, new Vector2(3f, frameHeight + 8f), new Vector2(side * (frameWidth * 0.5f + 2f), 0f), gold);
            }
            RectTransform opening = SolidAt("Apertura", frame, new Vector2(frameWidth, frameHeight), Vector2.zero, new Color(0.018f, 0.016f, 0.027f, 0.65f));
            opening.gameObject.AddComponent<RectMask2D>();
            RectTransform dice = NewRect("Dados", opening);
            Center(dice, new Vector2(frameWidth, frameHeight), Vector2.zero);
            dice.gameObject.AddComponent<RawImage>().raycastTarget = false;
            CombatDiceView diceView = dice.gameObject.AddComponent<CombatDiceView>();

            RectTransform leftDoor = BuildDoor(opening, false, frameWidth, frameHeight, gold);
            RectTransform rightDoor = BuildDoor(opening, true, frameWidth, frameHeight, gold);
            RectTransform seal = NewRect("Sello", opening);
            Center(seal, new Vector2(108f, 108f), Vector2.zero);
            CanvasGroup sealGroup = seal.gameObject.AddComponent<CanvasGroup>();
            RectTransform sealEdge = SolidAt("RomboOro", seal, new Vector2(78f, 78f), Vector2.zero, gold);
            sealEdge.localRotation = Quaternion.Euler(0f, 0f, 45f);
            SolidAt("RomboCarmesi", sealEdge, new Vector2(70f, 70f), Vector2.zero, new Color(0.15f, 0.025f, 0.038f));
            RectTransform jewel = SolidAt("Corazon", seal, new Vector2(22f, 22f), Vector2.zero, new Color(1f, 0.80f, 0.44f));
            jewel.localRotation = Quaternion.Euler(0f, 0f, 45f);

            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                SolidAt("EsquinaHorizontal", frame, new Vector2(60f, 7f), new Vector2(x * (frameWidth * 0.5f - 26f), y * (frameHeight * 0.5f + 3f)), gold);
                SolidAt("EsquinaVertical", frame, new Vector2(7f, 44f), new Vector2(x * (frameWidth * 0.5f + 3f), y * (frameHeight * 0.5f - 17f)), gold);
            }

            Text notation = StageText("Notacion", content, 16, -361f, 28f, TextRole.Caption);
            notation.color = gold;
            notation.resizeTextForBestFit = true;
            notation.resizeTextMinSize = 12;
            notation.resizeTextMaxSize = 16;
            Text status = StageText("Estado", content, 22, -396f, 64f, TextRole.Number);
            AddOutline(status.gameObject, 2f);
            Text total = StageText("Total", content, 44, -396f, 64f, TextRole.Number);
            AddOutline(total.gameObject, 2f);
            total.gameObject.SetActive(false);

            RectTransform accentRect = SolidAt("AcentoTurno", content, new Vector2(190f, 3f), new Vector2(0f, 402f), gold);
            CombatUITheme.AddDiamond(content, new Vector2(-110f, 402f), 16f, gold, "GemaIzquierda");
            CombatUITheme.AddDiamond(content, new Vector2(110f, 402f), 16f, gold, "GemaDerecha");

            Button retry = Btn("Reintentar", content, "VOLVER A LANZAR", ButtonStyle.Primary, 16);
            Center((RectTransform)retry.transform, new Vector2(300f, 48f), new Vector2(0f, -250f));
            retry.gameObject.SetActive(false);

            CombatDiceStageUI stage = root.GetComponent<CombatDiceStageUI>();
            SetRef(stage, "group", root.GetComponent<CanvasGroup>());
            SetRef(stage, "dim", dim);
            SetRef(stage, "content", content);
            SetRef(stage, "diceView", diceView);
            SetRef(stage, "leftDoor", leftDoor);
            SetRef(stage, "rightDoor", rightDoor);
            SetRef(stage, "seal", seal);
            SetRef(stage, "sealGroup", sealGroup);
            SetRef(stage, "accent", accentRect.GetComponent<Image>());
            SetRef(stage, "actor", actor);
            SetRef(stage, "purpose", purpose);
            SetRef(stage, "notation", notation);
            SetRef(stage, "status", status);
            SetRef(stage, "total", total);
            SetRef(stage, "retry", retry);
            return root;
        }

        private static RectTransform BuildDoor(RectTransform parent, bool right, float frameWidth, float frameHeight, Color gold)
        {
            float width = frameWidth * 0.5f;
            RectTransform door = SolidAt(right ? "PuertaDerecha" : "PuertaIzquierda", parent, new Vector2(width, frameHeight),
                new Vector2((right ? 1f : -1f) * frameWidth * 0.25f, 0f), new Color(0.105f, 0.018f, 0.030f));
            SolidAt("PanelRebajado", door, new Vector2(width - 54f, frameHeight - 54f), Vector2.zero, new Color(0.15f, 0.031f, 0.038f));
            SolidAt("InteriorRebajado", door, new Vector2(width - 60f, frameHeight - 60f), Vector2.zero, new Color(0.09f, 0.018f, 0.027f));
            for (int i = -3; i <= 3; i++)
                SolidAt("Lama", door, new Vector2(width - 64f, 2f), new Vector2(0f, i * 76f), new Color(0.25f, 0.075f, 0.063f, 0.65f));
            SolidAt("CantoDorado", door, new Vector2(6f, frameHeight), new Vector2((right ? -1f : 1f) * (width * 0.5f - 3f), 0f), gold);
            return door;
        }

        private static Text StageText(string name, Transform parent, int fontSize, float y, float height, TextRole role)
        {
            Text text = Label(name, parent, string.Empty, role, fontSize, TextAnchor.MiddleCenter);
            CombatUITheme.AddShadow(text, 2f, 0.85f);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            Center(text.rectTransform, new Vector2(1300f, height), new Vector2(0f, y));
            return text;
        }

        private static GameObject BuildAnnouncements()
        {
            var root = new GameObject(CombatAnnouncementUI.PrefabName, typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(CombatAnnouncementUI));
            var rect = (RectTransform)root.transform;
            Stretch(rect);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 118;
            CanvasGroup group = root.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            // Event and major lines sit right under the board, where the item hand lives while the player acts
            // (the hand is hidden during every presentation beat); the outcome takes the centre of the screen.
            CombatAnnouncementCardView eventCard = BuildAnnouncementCard("Tarjeta_Evento", rect, new Vector2(1240f, 100f), -270f, 42, 26, 64f, 0.92f, CombatUITheme.Title);
            CombatAnnouncementCardView majorCard = BuildAnnouncementCard("Tarjeta_Mayor", rect, new Vector2(1300f, 124f), -270f, 54, 30, 84f, 0.94f, CombatUITheme.TitleBlack);
            CombatAnnouncementCardView outcomeCard = BuildAnnouncementCard("Tarjeta_Desenlace", rect, new Vector2(1800f, 190f), 0f, 92, 48, 132f, 0.96f, CombatUITheme.TitleBlack);

            CombatAnnouncementUI ui = root.GetComponent<CombatAnnouncementUI>();
            SetRef(ui, "eventCard", eventCard);
            SetRef(ui, "majorCard", majorCard);
            SetRef(ui, "outcomeCard", outcomeCard);
            return root;
        }

        private static CombatAnnouncementCardView BuildAnnouncementCard(string name, Transform parent, Vector2 size, float y,
            int fontSize, int minFontSize, float iconSize, float plateAlpha, Font font)
        {
            var cardObject = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup), typeof(CombatAnnouncementCardView));
            cardObject.transform.SetParent(parent, false);
            var rect = (RectTransform)cardObject.transform;
            Center(rect, size, new Vector2(0f, y));
            CanvasGroup group = cardObject.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var view = cardObject.GetComponent<CombatAnnouncementCardView>();

            RawImage glow = Raw("Resplandor", rect, GlowTexture, AdditiveMaterial);
            Center(glow.rectTransform, new Vector2(size.x * 1.25f, size.y * 2.2f), Vector2.zero);

            Image plate = Plate("Placa", rect, PlateStyle.Dark, plateAlpha, false);
            Center(plate.rectTransform, size, Vector2.zero);
            Image accentTop = Solid("AcentoArriba", rect, Color.white, false);
            Center(accentTop.rectTransform, new Vector2(size.x - 40f, 2f), new Vector2(0f, size.y * 0.5f - 8f));
            Image accentBottom = Solid("AcentoAbajo", rect, Color.white, false);
            Center(accentBottom.rectTransform, new Vector2(size.x - 40f, 2f), new Vector2(0f, -size.y * 0.5f + 8f));

            Image timer = Solid("Temporizador", plate.transform, Color.white, false);
            RectTransform timerRect = timer.rectTransform;
            timerRect.anchorMin = new Vector2(0f, 0f);
            timerRect.anchorMax = new Vector2(1f, 0f);
            timerRect.pivot = new Vector2(0f, 0f);
            timerRect.sizeDelta = new Vector2(0f, 4f);
            timerRect.anchoredPosition = Vector2.zero;

            RectTransform content = NewRect("Contenido", rect);
            Center(content, Vector2.zero, Vector2.zero);
            RawImage icon = Raw("Icono", content, null, null);
            Center(icon.rectTransform, new Vector2(iconSize, iconSize), Vector2.zero);
            Shadow iconShadow = icon.gameObject.AddComponent<Shadow>();
            iconShadow.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.9f);
            iconShadow.effectDistance = new Vector2(3f, -3f);

            float gemSize = Mathf.Clamp(iconSize * 0.34f, 18f, 40f);
            Image gemLeft = CombatUITheme.AddDiamond(content, new Vector2(-size.x * 0.3f, 0f), gemSize, CombatUITheme.GoldLight, "GemaIzquierda");
            Image gemRight = CombatUITheme.AddDiamond(content, new Vector2(size.x * 0.3f, 0f), gemSize, CombatUITheme.GoldLight, "GemaDerecha");

            Text title = Label("Titulo", content, "TÍTULO", TextRole.Title, fontSize, TextAnchor.MiddleCenter);
            title.font = font;
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.supportRichText = false;
            Center(title.rectTransform, new Vector2(size.x - 140f, fontSize + 20f), Vector2.zero);
            Outline outline = title.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.95f);
            outline.effectDistance = new Vector2(3f, -3f);

            view.group = group;
            view.plate = plate.rectTransform;
            view.plateImage = plate;
            view.accentTop = accentTop;
            view.accentBottom = accentBottom;
            view.glow = glow;
            view.timer = timer;
            view.content = content;
            view.icon = icon;
            view.title = title;
            view.titleOutline = outline;
            view.gemLeft = gemLeft;
            view.gemRight = gemRight;
            view.minFontSize = minFontSize;
            cardObject.SetActive(false);
            return view;
        }

        private static GameObject BuildFloatingValue()
        {
            const float size = 50f;
            var root = new GameObject("ValorFlotante", typeof(RectTransform), typeof(CombatFloatingValueView));
            var rect = (RectTransform)root.transform;
            Center(rect, new Vector2(10f, 10f), Vector2.zero);
            var view = root.GetComponent<CombatFloatingValueView>();

            // A flat ink blot (hard ellipse) behind the number, like a brush mark.
            RawImage backing = Raw("Mancha", rect, DiscTexture, null);
            backing.color = new Color(CombatUITheme.Ink.r, CombatUITheme.Ink.g, CombatUITheme.Ink.b, 0.62f);
            Center(backing.rectTransform, new Vector2(120f, 66f), Vector2.zero);

            RawImage icon = Raw("Icono", rect, null, null);
            Center(icon.rectTransform, new Vector2(size * 0.95f, size * 0.95f), new Vector2(-30f, 0f));
            Shadow iconShadow = icon.gameObject.AddComponent<Shadow>();
            iconShadow.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.9f);
            iconShadow.effectDistance = new Vector2(2f, -2f);

            Text text = Label("Texto", rect, "−12", TextRole.Number, (int)size, TextAnchor.MiddleCenter);
            text.supportRichText = false;
            Center(text.rectTransform, new Vector2(80f, size * 1.2f), new Vector2(30f, 0f));
            Outline outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.96f);
            outline.effectDistance = new Vector2(3.5f, -3.5f);

            view.backing = backing;
            view.icon = icon;
            view.text = text;
            view.textOutline = outline;
            view.referenceSize = size;
            view.iconGap = size * 0.16f;
            view.backingPadding = new Vector2(size * 0.4f, size * 0.05f);
            return root;
        }

        // ----------------------------------------------------------------- helpers
        private static RectTransform NewRect(string name, Transform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return (RectTransform)obj.transform;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Center(RectTransform rect, Vector2 size, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static void Band(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void TopBand(RectTransform rect, float top, float bottom, float horizontal)
        {
            Band(rect, new Vector2(0f, 1f), Vector2.one, new Vector2(horizontal, -bottom), new Vector2(-horizontal, -top));
        }

        private static Image Plate(string name, Transform parent, PlateStyle style, float alpha, bool raycast)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            CombatUITheme.SkinPlate(image, style, alpha);
            image.raycastTarget = raycast;
            return image;
        }

        private static Image Solid(string name, Transform parent, Color color, bool raycast)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private static RectTransform SolidAt(string name, Transform parent, Vector2 size, Vector2 position, Color color)
        {
            Image image = Solid(name, parent, color, false);
            Center(image.rectTransform, size, position);
            return image.rectTransform;
        }

        private static Image SpriteImage(string name, Transform parent, Sprite sprite, Color color, bool sliced)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            image.sprite = sprite;
            if (sliced) image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RawImage Raw(string name, Transform parent, Texture texture, Material material)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            obj.transform.SetParent(parent, false);
            RawImage image = obj.GetComponent<RawImage>();
            image.texture = texture;
            if (material != null) image.material = material;
            image.raycastTarget = false;
            return image;
        }

        private static Text Label(string name, Transform parent, string value, TextRole role, int fontSize, TextAnchor alignment, Color? color = null)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            Text text = obj.GetComponent<Text>();
            text.text = value;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            CombatUITheme.StyleText(text, role, color);
            text.fontSize = fontSize;
            text.alignment = alignment;
            return text;
        }

        private static Button Btn(string name, Transform parent, string label, ButtonStyle style, int fontSize)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            Button button = obj.GetComponent<Button>();
            button.targetGraphic = obj.GetComponent<Image>();
            Text text = Label("Etiqueta", obj.transform, label, TextRole.Title, fontSize, TextAnchor.MiddleCenter);
            Band(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f));
            CombatUITheme.StyleButton(button, style);
            text.fontSize = fontSize;
            return button;
        }

        private static void AddHardShadow(GameObject target)
        {
            Shadow shadow = target.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        private static void AddOutline(GameObject target, float distance)
        {
            Outline outline = target.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.95f);
            outline.effectDistance = new Vector2(distance, -distance);
        }

        /// <summary>Assign a private serialized reference by field name.</summary>
        private static void SetRef(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogWarning($"[UI] {target.GetType().Name} no tiene el campo serializado '{field}'.");
                return;
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
