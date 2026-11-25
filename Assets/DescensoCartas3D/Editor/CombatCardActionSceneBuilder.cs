using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    public static class CombatCardActionSceneBuilder
    {
        private const string CatalogPath = "Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset";
        private const string ScenePath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";

        [MenuItem("Tools/Descenso al Infierno/Crear UI de carta y acciones")]
        public static void CreateInActiveScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            CreateInScene(scene);
        }

        public static void CreateInMesaAuto()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            CreateInScene(scene);
        }

        private static void CreateInScene(Scene scene)
        {
            CombatController controller = FindSceneComponent<CombatController>(scene);
            if (controller == null)
            {
                GameObject combatObject = new GameObject("CombatSystem");
                Undo.RegisterCreatedObjectUndo(combatObject, "Crear sistema de combate");
                SceneManager.MoveGameObjectToScene(combatObject, scene);
                controller = combatObject.AddComponent<CombatController>();
            }
            BuildForController(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = FindSceneGameObject(scene, "CombatCardDetailUI");
        }

        public static void BuildForController(CombatController controller)
        {
            if (controller == null) return;
            Scene scene = controller.gameObject.scene;
            Canvas canvas = EnsureCanvas(scene);
            RectTransform tooltip = EnsureInspectionTooltip(canvas.transform);
            RectTransform detailRoot = EnsureDetailRoot(canvas.transform);
            CombatActionMenuUI actionMenu = controller.GetComponent<CombatActionMenuUI>();
            if (actionMenu == null) actionMenu = controller.gameObject.AddComponent<CombatActionMenuUI>();
            WireController(controller, scene);
            WireActionMenu(actionMenu, controller, canvas, tooltip, detailRoot);
            detailRoot.gameObject.SetActive(false);
            tooltip.gameObject.SetActive(false);
            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(actionMenu);
            EditorUtility.SetDirty(canvas.gameObject);
        }

        private static Canvas EnsureCanvas(Scene scene)
        {
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas existing = canvases[i];
                if (existing.gameObject.scene == scene && existing.name == "CombatUI")
                {
                    ConfigureCanvas(existing);
                    return existing;
                }
            }

            GameObject canvasObject = new GameObject("CombatUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Crear canvas de combate");
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            ConfigureCanvas(canvas);
            if (FindSceneComponent<EventSystem>(scene) == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                Undo.RegisterCreatedObjectUndo(eventSystem, "Crear EventSystem");
                SceneManager.MoveGameObjectToScene(eventSystem, scene);
            }
            return canvas;
        }

        private static void ConfigureCanvas(Canvas canvas)
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 20;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            // Expand: en 16:9 es igual que antes; en ultrawide (21:9, 32:9) la UI escala con el alto y nunca
            // pierde espacio vertical (con un término medio 0,5 el canvas se quedaba en ~640 de alto a 32:9).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.matchWidthOrHeight = 0.5f;
            if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
        }

        private static RectTransform EnsureInspectionTooltip(Transform canvas)
        {
            RectTransform root = EnsureRect(canvas, "CardInspectionTooltip", typeof(Image), typeof(Outline));
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = Vector2.zero;
            root.sizeDelta = new Vector2(440f, 210f);
            Image image = root.GetComponent<Image>();
            image.color = new Color(0.025f, 0.025f, 0.045f, 0.98f);
            image.raycastTarget = false;
            Outline outline = root.GetComponent<Outline>();
            outline.effectColor = new Color(0.62f, 0.32f, 0.88f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);
            Text content = EnsureText(root, "Content", string.Empty, 16, FontStyle.Normal, TextAnchor.UpperLeft);
            Stretch(content.rectTransform, new Vector2(16f, 14f), new Vector2(-16f, -14f));
            content.supportRichText = true;
            content.horizontalOverflow = HorizontalWrapMode.Wrap;
            content.verticalOverflow = VerticalWrapMode.Truncate;
            return root;
        }

        private static RectTransform EnsureDetailRoot(Transform canvas)
        {
            RectTransform root = EnsureRect(canvas, "CombatCardDetailUI", typeof(Image));
            Stretch(root, Vector2.zero, Vector2.zero);
            Image backdrop = root.GetComponent<Image>();
            backdrop.color = new Color(0.01f, 0.01f, 0.018f, 0.9f);
            backdrop.raycastTarget = true;

            RectTransform content = EnsureRect(root, "Content", typeof(Image), typeof(Outline));
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
            content.pivot = new Vector2(0.5f, 0.5f);
            content.anchoredPosition = new Vector2(0f, -25f);
            content.sizeDelta = new Vector2(960f, 740f);
            Image contentImage = content.GetComponent<Image>();
            contentImage.color = new Color(0.035f, 0.035f, 0.06f, 1f);
            contentImage.raycastTarget = true;
            Outline contentOutline = content.GetComponent<Outline>();
            contentOutline.effectColor = new Color(0.82f, 0.52f, 0.18f, 0.95f);
            contentOutline.effectDistance = new Vector2(3f, -3f);

            RectTransform cardColumn = EnsureRect(content, "CardColumn", typeof(Image), typeof(Outline));
            cardColumn.anchorMin = new Vector2(0.025f, 0.04f);
            cardColumn.anchorMax = new Vector2(0.66f, 0.96f);
            cardColumn.offsetMin = Vector2.zero;
            cardColumn.offsetMax = Vector2.zero;
            Image cardImage = cardColumn.GetComponent<Image>();
            cardImage.color = new Color(0.19f, 0.08f, 0.29f, 1f);
            cardImage.raycastTarget = false;
            Outline cardOutline = cardColumn.GetComponent<Outline>();
            cardOutline.effectColor = new Color(0.72f, 0.38f, 0.94f, 1f);
            cardOutline.effectDistance = new Vector2(4f, -4f);

            ConfigureCardColumn(cardColumn);
            ConfigureActionsColumn(content);
            return root;
        }

        private static void ConfigureCardColumn(RectTransform parent)
        {
            Text name = EnsureText(parent, "Name", "NOMBRE DEL PECADOR", 48, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetAnchors(name.rectTransform, new Vector2(0.05f, 0.84f), new Vector2(0.95f, 0.98f));

            Text role = EnsureText(parent, "Role", "ROL", 21, FontStyle.Bold, TextAnchor.MiddleCenter);
            role.color = new Color(0.82f, 0.72f, 0.94f, 1f);
            SetAnchors(role.rectTransform, new Vector2(0.06f, 0.77f), new Vector2(0.94f, 0.86f));

            Text vitals = EnsureText(parent, "Vitals", "VIDA\n0 / 0 PV", 30, FontStyle.Bold, TextAnchor.MiddleCenter);
            vitals.color = CombatColorPalette.Heal;
            SetAnchors(vitals.rectTransform, new Vector2(0.06f, 0.64f), new Vector2(0.48f, 0.77f));

            Text shield = EnsureText(parent, "Shield", "ESCUDO\n0", 28, FontStyle.Bold, TextAnchor.MiddleCenter);
            shield.color = CombatColorPalette.Shield;
            SetAnchors(shield.rectTransform, new Vector2(0.52f, 0.64f), new Vector2(0.94f, 0.77f));

            Text attack = EnsureText(parent, "Attack", "ATAQUE BÁSICO\n1d6", 26, FontStyle.Bold, TextAnchor.MiddleCenter);
            attack.color = CombatColorPalette.Damage;
            SetAnchors(attack.rectTransform, new Vector2(0.08f, 0.52f), new Vector2(0.92f, 0.64f));

            Text abilityName = EnsureText(parent, "AbilityName", "HABILIDAD", 34, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetAnchors(abilityName.rectTransform, new Vector2(0.06f, 0.40f), new Vector2(0.94f, 0.52f));

            Text abilityDescription = EnsureText(parent, "AbilityDescription", "Descripción de la habilidad.", 22, FontStyle.Normal, TextAnchor.UpperLeft);
            abilityDescription.horizontalOverflow = HorizontalWrapMode.Wrap;
            abilityDescription.verticalOverflow = VerticalWrapMode.Truncate;
            SetAnchors(abilityDescription.rectTransform, new Vector2(0.08f, 0.13f), new Vector2(0.92f, 0.41f));

            Text cooldown = EnsureText(parent, "Cooldown", "COOLDOWN · LISTA", 20, FontStyle.Bold, TextAnchor.MiddleCenter);
            cooldown.color = new Color(0.9f, 0.82f, 1f, 1f);
            SetAnchors(cooldown.rectTransform, new Vector2(0.06f, 0.025f), new Vector2(0.94f, 0.13f));
        }

        private static void ConfigureActionsColumn(RectTransform content)
        {
            RectTransform actions = EnsureRect(content, "ActionsColumn", typeof(Image), typeof(VerticalLayoutGroup));
            actions.anchorMin = new Vector2(0.69f, 0.04f);
            actions.anchorMax = new Vector2(0.975f, 0.96f);
            actions.offsetMin = Vector2.zero;
            actions.offsetMax = Vector2.zero;
            Image background = actions.GetComponent<Image>();
            background.color = new Color(0.055f, 0.055f, 0.085f, 1f);
            background.raycastTarget = false;
            VerticalLayoutGroup layout = actions.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 24, 24);
            layout.spacing = 22f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            EnsureButton(actions, "Attack", "ATACAR", CombatColorPalette.Damage);
            EnsureButton(actions, "Ability", "HABILIDAD", CombatColorPalette.Utility);
            EnsureButton(actions, "Move", "MOVER", CombatColorPalette.Shield);
            EnsureButton(actions, "Return", "REGRESAR", new Color(0.24f, 0.24f, 0.3f, 1f));
        }

        private static Button EnsureButton(Transform parent, string name, string label, Color color)
        {
            RectTransform rect = EnsureRect(parent, name, typeof(Image), typeof(Button), typeof(LayoutElement));
            LayoutElement element = rect.GetComponent<LayoutElement>();
            element.minHeight = 120f;
            element.preferredHeight = 150f;
            element.flexibleHeight = 1f;
            Image image = rect.GetComponent<Image>();
            image.color = color;
            Button button = rect.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.disabledColor = new Color(0.42f, 0.42f, 0.42f, 0.65f);
            button.colors = colors;
            Text text = EnsureText(rect, "Label", label, 30, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform, new Vector2(10f, 8f), new Vector2(-10f, -8f));
            return button;
        }

        private static void WireController(CombatController controller, Scene scene)
        {
            SerializedObject serialized = new SerializedObject(controller);
            SetReference(serialized, "board", FindSceneComponent<BoardManager3D>(scene));
            SetReference(serialized, "interaction", FindSceneComponent<TableInteractionController>(scene));
            SetReference(serialized, "readyController", FindSceneComponent<ReadyController>(scene));
            SetReference(serialized, "catalog", AssetDatabase.LoadAssetAtPath<CombatCatalog>(CatalogPath));
            GameObject boss = FindSceneGameObject(scene, "Jefe");
            SetReference(serialized, "bossVisual", boss);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireActionMenu(
            CombatActionMenuUI menu,
            CombatController controller,
            Canvas canvas,
            RectTransform tooltip,
            RectTransform detailRoot)
        {
            SerializedObject serialized = new SerializedObject(menu);
            SetReference(serialized, "controller", controller);
            SetReference(serialized, "interactionCamera", Camera.main != null ? Camera.main : FindSceneComponent<Camera>(controller.gameObject.scene));
            SetReference(serialized, "canvas", canvas);
            SetReference(serialized, "inspectionTooltip", tooltip);
            SetReference(serialized, "inspectionTooltipText", tooltip.Find("Content")?.GetComponent<Text>());
            SetReference(serialized, "detailRoot", detailRoot);
            SetReference(serialized, "detailNameText", Find<Text>(detailRoot, "Content/CardColumn/Name"));
            SetReference(serialized, "detailRoleText", Find<Text>(detailRoot, "Content/CardColumn/Role"));
            SetReference(serialized, "detailVitalsText", Find<Text>(detailRoot, "Content/CardColumn/Vitals"));
            SetReference(serialized, "detailShieldText", Find<Text>(detailRoot, "Content/CardColumn/Shield"));
            SetReference(serialized, "detailAttackText", Find<Text>(detailRoot, "Content/CardColumn/Attack"));
            SetReference(serialized, "detailAbilityNameText", Find<Text>(detailRoot, "Content/CardColumn/AbilityName"));
            SetReference(serialized, "detailAbilityDescriptionText", Find<Text>(detailRoot, "Content/CardColumn/AbilityDescription"));
            SetReference(serialized, "detailCooldownText", Find<Text>(detailRoot, "Content/CardColumn/Cooldown"));
            SetReference(serialized, "attackButton", Find<Button>(detailRoot, "Content/ActionsColumn/Attack"));
            SetReference(serialized, "abilityButton", Find<Button>(detailRoot, "Content/ActionsColumn/Ability"));
            SetReference(serialized, "moveButton", Find<Button>(detailRoot, "Content/ActionsColumn/Move"));
            SetReference(serialized, "returnButton", Find<Button>(detailRoot, "Content/ActionsColumn/Return"));
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReference(SerializedObject serialized, string propertyName, Object value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null) property.objectReferenceValue = value;
        }

        private static RectTransform EnsureRect(Transform parent, string name, params System.Type[] components)
        {
            Transform existing = parent.Find(name);
            GameObject gameObject;
            if (existing != null)
            {
                gameObject = existing.gameObject;
            }
            else
            {
                gameObject = new GameObject(name, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(gameObject, $"Crear {name}");
                gameObject.transform.SetParent(parent, false);
            }

            for (int i = 0; i < components.Length; i++)
                if (gameObject.GetComponent(components[i]) == null) gameObject.AddComponent(components[i]);
            return gameObject.transform as RectTransform;
        }

        private static Text EnsureText(
            Transform parent,
            string name,
            string value,
            int fontSize,
            FontStyle style,
            TextAnchor alignment)
        {
            RectTransform rect = EnsureRect(parent, name, typeof(Text));
            Text text = rect.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void SetAnchors(RectTransform rect, Vector2 minimum, Vector2 maximum)
        {
            rect.anchorMin = minimum;
            rect.anchorMax = maximum;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static T Find<T>(Transform root, string path) where T : Component
        {
            return root.Find(path)?.GetComponent<T>();
        }

        private static T FindSceneComponent<T>(Scene scene) where T : Component
        {
            T[] components = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < components.Length; i++)
                if (components[i].gameObject.scene == scene) return components[i];
            return null;
        }

        private static GameObject FindSceneGameObject(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] transforms = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < transforms.Length; j++)
                    if (transforms[j].name == name) return transforms[j].gameObject;
            }
            return null;
        }
    }
}
