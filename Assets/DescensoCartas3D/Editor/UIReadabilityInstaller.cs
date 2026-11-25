using System.Collections.Generic;
using System.IO;
using DescensoCartas3D.Combat;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Readability pass over the UI that already exists (the Resources/UI prefabs, MesaAuto and Flujo de Pantallas):
    /// <list type="bullet">
    /// <item>running text moves from Almendra to Alegreya Sans, in uGUI labels and in TextMeshPro labels; titles keep
    /// Cinzel Decorative;</item>
    /// <item>every combat button gets <see cref="CombatButtonFx"/> (hover, press, grey when it cannot be used);</item>
    /// <item>the card detail and the item confirmation windows get <see cref="CombatPanelPop"/>;</item>
    /// <item>descriptions that name board positions get their keyword component (<see cref="CombatKeywordText"/> on the
    /// card detail, <see cref="CombatKeywordTextPro"/> on the character selection cards);</item>
    /// <item>the HUD the floating values must not cover (READY, the counter, pause, the combat log, the item action)
    /// gets <see cref="CombatLabelObstacle"/>.</item>
    /// </list>
    /// It only touches what still has the old values, so a second run changes nothing. Values added here are edited
    /// afterwards on the prefabs and in the scenes.
    /// </summary>
    public static class UIReadabilityInstaller
    {
        private const string FontFolder = "Assets/DescensoCartas3D/Resources/Fonts";
        private const string TmpFolder = FontFolder + "/TMP";
        private const string MesaAutoPath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private const string FlowScenePath = "Assets/DescensoCartas3D/Scenes/Flujo de Pantallas.unity";
        private const string CatalogPath = "Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset";

        /// <summary>Draw order of the card detail: a modal above the whole HUD, the item hand and the floating values (110).</summary>
        internal const int DetailSortingOrder = 120;
        /// <summary>Draw order of the keyword drawing: above the card detail whose words it explains.</summary>
        internal const int KeywordTooltipSortingOrder = 130;

        /// <summary>Old running-text font → new one (file names in Resources/Fonts).</summary>
        private static readonly (string from, string to)[] FontPairs =
        {
            ("Almendra-Regular", "AlegreyaSans-Regular"),
            ("Almendra-Bold", "AlegreyaSans-Bold"),
            ("Almendra-Italic", "AlegreyaSans-Italic"),
        };

        /// <summary>Old TextMeshPro font asset → new one (Resources/Fonts/TMP; Regular and Bold exist).</summary>
        private static readonly (string from, string to)[] TmpPairs =
        {
            ("Almendra-Regular", "AlegreyaSans-Regular"),
            ("Almendra-Bold", "AlegreyaSans-Bold"),
        };

        /// <summary>Character selection: the zoomed card of each hero and its card in the combat catalog.</summary>
        private static readonly (string zoom, string cardKey)[] SelectionAbilities =
        {
            ("DPSZoom", "Carta_1"), // El Mago
            ("TNKZoom", "Carta_3"), // El Golem, the tank
            ("HLRZoom", "Carta_2"), // El Ahorcado, the healer
        };

        [MenuItem("Tools/Descenso al Infierno/UI/Aplicar tipografía legible, botones y palabras clave")]
        public static void ApplyFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string active = SceneManager.GetActiveScene().path;
            Apply();
            if (!string.IsNullOrEmpty(active) && File.Exists(active)) EditorSceneManager.OpenScene(active, OpenSceneMode.Single);
        }

        /// <summary>Batch entry point (-executeMethod).</summary>
        public static void ApplyBatch() => Apply();

        private static void Apply()
        {
            BelmontStyleBuilder.CreateTmpFonts();
            UIPrefabBuilder.CreateMissingPrefabs();
            var fonts = new FontSwap();
            if (!fonts.Ready)
            {
                Debug.LogError("[UI] Faltan las fuentes Alegreya Sans en Resources/Fonts (o su versión TMP): no se cambia nada.");
                return;
            }

            int prefabs = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { UIPrefabBuilder.PrefabFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string prefabName = Path.GetFileNameWithoutExtension(path);
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int changes = fonts.Apply(contents.transform);
                    changes += AddButtonFx(contents.transform);
                    changes += PolishPrefab(prefabName, contents.transform);
                    if (changes == 0) continue;
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    prefabs++;
                    Debug.Log($"[UI] {prefabName}: {changes} cambios.");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            int mesa = ApplyToScene(MesaAutoPath, fonts, PolishMesaAuto);
            int flow = ApplyToScene(FlowScenePath, fonts, PolishSelection);
            AssetDatabase.SaveAssets();
            Debug.Log($"[UI] Legibilidad aplicada: {prefabs} prefabs, {mesa} cambios en MesaAuto y {flow} en Flujo de Pantallas.");
        }

        private static int ApplyToScene(string path, FontSwap fonts, System.Func<Scene, int> polish)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning("[UI] No existe la escena " + path + ".");
                return 0;
            }
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int changes = 0;
            foreach (GameObject root in scene.GetRootGameObjects()) changes += fonts.Apply(root.transform);
            changes += polish(scene);
            if (changes > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            return changes;
        }

        // ------------------------------------------------------------------ prefabs
        /// <summary>Every button of a panel, except the ones inside an item card (the card is the button, and it moves on its own).</summary>
        private static int AddButtonFx(Transform root)
        {
            int added = 0;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.GetComponentInParent<CombatItemCardUI>(true) != null) continue;
                if (button.GetComponent<CombatButtonFx>() != null) continue;
                // Los menús y Opciones llevan su propia animación (MenuButtonFx): dos componentes moviendo el mismo botón se pelean.
                if (button.GetComponent<DescensoCartas3D.Menus.MenuButtonFx>() != null) continue;
                button.gameObject.AddComponent<CombatButtonFx>();
                added++;
            }
            return added;
        }

        private static int PolishPrefab(string prefabName, Transform root)
        {
            int changes = 0;
            if (prefabName == "DetalleCarta")
            {
                // A modal: its veil and panel cover the HUD, the item hand and the floating values.
                changes += EnsureSortedCanvas(root.gameObject, DetailSortingOrder, true);
                // The root is the full-screen veil; the panel that grows in is Content.
                changes += Ensure<CombatPanelPop>(Find(root, "Content"));
                changes += Ensure<CombatKeywordText>(Find(root, "AbilityDescription"));
                // Life and shield are numbers on their gems: ivory with an ink outline reads over the red and the blue.
                changes += StyleGemNumber(Find(root, "Vitals"));
                changes += StyleGemNumber(Find(root, "Shield"));
            }
            else if (prefabName == CombatKeywordTooltipUI.PrefabName)
            {
                changes += EnsureSortedCanvas(root.gameObject, KeywordTooltipSortingOrder, false);
            }
            else if (prefabName == CombatItemCardUI.PrefabName)
            {
                // Descriptions are short now: best fit lets the long ones shrink. Capped low: in the fanned hand the
                // cards overlap, and a bigger text runs under the next card (32 was too big).
                Text description = Find(root, "Descripcion")?.GetComponent<Text>();
                Text footer = Find(root, "Pie")?.GetComponent<Text>();
                changes += GrowToFit(description, 12, 20);
                changes += GrowToFit(footer, 10, 16);
                changes += LowerBestFit(description, 32, 12, 20);
                changes += LowerBestFit(footer, 24, 10, 16);
                // The chosen card turns gold and glows.
                CombatItemCardUI card = root.GetComponent<CombatItemCardUI>();
                changes += UIPrefabBuilder.AddItemCardSelection(card);
                changes += WarmSelectedPlate(card);
            }
            else if (prefabName == CombatItemHandUI.PrefabName)
            {
                // The hero of an item is chosen on the board now; the old row of hero buttons is gone.
                Transform oldPanel = root.Find("ElegirObjetivo");
                if (oldPanel != null)
                {
                    Object.DestroyImmediate(oldPanel.gameObject);
                    changes++;
                }
            }
            else if (prefabName == CombatItemConfirmationUI.PrefabName)
            {
                changes += Ensure<CombatPanelPop>(Find(root, "Marco"));
            }
            else if (prefabName == CombatItemHandUI.PrefabName)
            {
                changes += Ensure<CombatLabelObstacle>(Find(root, "AccionContexto"));
            }
            else if (prefabName == "RegistroCombate")
            {
                changes += Ensure<CombatLabelObstacle>(root);
            }
            else if (prefabName == "PlacaEstadoHeroe" || prefabName == "PlacaEstadoJefe")
            {
                changes += Ensure<CombatLabelObstacle>(root);
                changes += AddPlateEffectsRow(root, prefabName == "PlacaEstadoJefe");
            }
            return changes;
        }

        // ------------------------------------------------------------------- scenes
        private static int PolishMesaAuto(Scene scene)
        {
            int changes = 0;
            Transform ready = FindInScene(scene, "ReadyButton");
            if (ready != null && ready.GetComponent<Button>() != null) changes += Ensure<CombatButtonFx>(ready);
            else Debug.LogWarning("[UI] MesaAuto no tiene ReadyButton; se queda sin CombatButtonFx.");

            // Tooltips go last, over the HUD: the card one used to be first, under the item hand.
            Transform inspection = FindInScene(scene, "CardInspectionTooltip");
            Transform slotTooltip = FindInScene(scene, SpecialSlotTooltipUI.PrefabName);
            if (inspection != null && slotTooltip != null && inspection.parent == slotTooltip.parent
                && inspection.GetSiblingIndex() < slotTooltip.GetSiblingIndex() - 1)
            {
                inspection.SetSiblingIndex(slotTooltip.GetSiblingIndex() - 1);
                changes++;
            }

            // HUD the floating values must leave uncovered (more can be marked by hand with CombatLabelObstacle).
            foreach (string hud in new[] { "ReadyButton", "Contador", "Pause_Btn" })
            {
                Transform element = FindInScene(scene, hud);
                if (element != null) changes += Ensure<CombatLabelObstacle>(element);
            }

            // The keyword drawing lives in the scene like the slot tooltip, so it can be adjusted there.
            Canvas canvas = FindInScene(scene, "CombatUI")?.GetComponent<Canvas>();
            if (canvas != null && canvas.GetComponentInChildren<CombatKeywordTooltipView>(true) == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{UIPrefabBuilder.PrefabFolder}/{CombatKeywordTooltipUI.PrefabName}.prefab");
                if (prefab != null)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
                    instance.name = CombatKeywordTooltipUI.PrefabName;
                    instance.SetActive(false);
                    changes++;
                }
            }
            return changes;
        }

        /// <summary>
        /// The ability on each zoomed selection card: the same short description the combat shows, read from the
        /// combat catalog, with its keywords live.
        /// </summary>
        private static int PolishSelection(Scene scene)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(CatalogPath);
            int changes = 0;
            foreach ((string zoom, string cardKey) in SelectionAbilities)
            {
                Transform card = FindInScene(scene, zoom);
                TMP_Text label = card != null ? FindAbilityLabel(card) : null;
                if (label == null)
                {
                    Debug.LogWarning($"[UI] Flujo de Pantallas: no se encontró la habilidad de {zoom}.");
                    continue;
                }

                CombatKeywordTextPro keywords = label.GetComponent<CombatKeywordTextPro>();
                if (keywords == null)
                {
                    keywords = label.gameObject.AddComponent<CombatKeywordTextPro>();
                    changes++;
                }
                var serialized = new SerializedObject(keywords);
                SerializedProperty property = serialized.FindProperty("abilityOfCard");
                if (property.stringValue != cardKey)
                {
                    property.stringValue = cardKey;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    changes++;
                }

                // The scene shows the same text the game will put there, so the layout is judged on the real words.
                string description = catalog != null ? catalog.ResolveHero(cardKey)?.Ability?.Description : null;
                if (!string.IsNullOrEmpty(description) && label.text != description)
                {
                    label.text = description;
                    EditorUtility.SetDirty(label);
                    changes++;
                }

                // "Regresar" did not fit its button at 40 and broke into "REGRESA / R": let it shrink to one line.
                foreach (TMP_Text button in card.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (button.text != "Regresar" || button.enableAutoSizing) continue;
                    button.fontSizeMax = button.fontSize;
                    button.fontSizeMin = 18f;
                    button.enableAutoSizing = true;
                    EditorUtility.SetDirty(button);
                    changes++;
                }
            }
            return changes;
        }

        /// <summary>Best fit between two sizes, so a short text grows into its box. Done once: best fit marks it as done.</summary>
        private static int GrowToFit(Text text, int minimum, int maximum)
        {
            if (text == null || text.resizeTextForBestFit) return 0;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = minimum;
            text.resizeTextMaxSize = maximum;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return 1;
        }

        /// <summary>
        /// The row of pending-effect marks of a status plate (Fragmento de luz, bonus to the next attack or roll, poison
        /// on the Judge), with a mark template copied from the plate's own chip so it looks the same. A hero's row hangs
        /// under its plate, over the top of its card. The Judge's plate stands on the edge of its card, with the banner
        /// above and the braziers beside it, so its single mark goes inside the plate, in the left slot of the health
        /// row (where a hero shows its recharge).
        /// </summary>
        private static int AddPlateEffectsRow(Transform root, bool boss)
        {
            CombatStatusPlate plate = root.GetComponent<CombatStatusPlate>();
            if (plate == null) return 0;
            var serialized = new SerializedObject(plate);
            SerializedProperty row = serialized.FindProperty("effectsRow");
            SerializedProperty template = serialized.FindProperty("effectChipTemplate");
            if (row.objectReferenceValue != null && template.objectReferenceValue != null) return 0;
            Image source = plate.CooldownChip != null ? plate.CooldownChip : plate.ShieldChip;
            if (source == null) return 0;

            var rowObject = new GameObject("Marcas", typeof(RectTransform));
            var rowRect = (RectTransform)rowObject.transform;
            rowRect.SetParent(root, false);
            float chipHeight = 58f;
            if (boss)
            {
                rowRect.anchorMin = new Vector2(0f, 0.06f);
                rowRect.anchorMax = new Vector2(0f, 0.52f);
                rowRect.pivot = new Vector2(0f, 0.5f);
                rowRect.sizeDelta = new Vector2(118f, 0f);
                rowRect.anchoredPosition = new Vector2(8f, 0f);
                chipHeight = Mathf.Max(40f, (0.52f - 0.06f) * ((RectTransform)root).sizeDelta.y - 6f);
            }
            else
            {
                rowRect.anchorMin = rowRect.anchorMax = new Vector2(0.5f, 0f);
                rowRect.pivot = new Vector2(0.5f, 1f);
                rowRect.sizeDelta = new Vector2(420f, 64f);
                rowRect.anchoredPosition = new Vector2(0f, -6f);
            }

            Image chip = Object.Instantiate(source, rowRect, false);
            chip.name = "MarcaPlantilla";
            RectTransform chipRect = chip.rectTransform;
            chipRect.anchorMin = chipRect.anchorMax = chipRect.pivot = new Vector2(0.5f, 0.5f);
            chipRect.sizeDelta = new Vector2(118f, chipHeight);
            chipRect.anchoredPosition = Vector2.zero;
            chip.gameObject.SetActive(false);

            row.objectReferenceValue = rowRect;
            template.objectReferenceValue = chip;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return 1;
        }

        /// <summary>Best fit an earlier pass left at <paramref name="previousMaximum"/>: brought down to a smaller range.</summary>
        private static int LowerBestFit(Text text, int previousMaximum, int minimum, int maximum)
        {
            if (text == null || !text.resizeTextForBestFit || text.resizeTextMaxSize != previousMaximum) return 0;
            text.resizeTextMinSize = minimum;
            text.resizeTextMaxSize = maximum;
            return 1;
        }

        /// <summary>The chosen card's plate tint was above white (uGUI clamps it, so it did nothing): a warm gold instead.</summary>
        private static int WarmSelectedPlate(CombatItemCardUI card)
        {
            if (card == null) return 0;
            var serialized = new SerializedObject(card);
            SerializedProperty tint = serialized.FindProperty("plateSelectedTint");
            if (tint == null || tint.colorValue.r <= 1f) return 0;
            tint.colorValue = new Color(1f, 0.93f, 0.78f, 1f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return 1;
        }

        /// <summary>Ivory number with an ink outline, centred on its gem. Done once: the outline marks it as done.</summary>
        private static int StyleGemNumber(Transform label)
        {
            Text text = label != null ? label.GetComponent<Text>() : null;
            if (text == null || text.GetComponent<Outline>() != null) return 0;
            text.color = CombatUITheme.Ivory;
            text.alignment = TextAnchor.MiddleCenter;
            Outline outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(CombatUITheme.Ink.r, CombatUITheme.Ink.g, CombatUITheme.Ink.b, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);
            return 1;
        }

        private static TMP_Text FindAbilityLabel(Transform card)
        {
            foreach (TMP_Text text in card.GetComponentsInChildren<TMP_Text>(true))
                if (text.name.StartsWith("Ability_Txt")) return text;
            return null;
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>
        /// A canvas of its own on <paramref name="target"/>, drawn above its parent canvas at <paramref name="order"/>.
        /// Only added when missing: an order tuned on the prefab afterwards is kept. Override sorting is written
        /// through the serialized property because on a prefab root, not nested yet, the C# setter is ignored, and the
        /// rect is put back as authored in case the new canvas resized it to the screen.
        /// </summary>
        internal static int EnsureSortedCanvas(GameObject target, int order, bool raycaster)
        {
            if (target == null) return 0;
            int changes = 0;
            if (target.GetComponent<Canvas>() == null)
            {
                var rect = (RectTransform)target.transform;
                Vector2 anchorMin = rect.anchorMin, anchorMax = rect.anchorMax, pivot = rect.pivot;
                Vector2 size = rect.sizeDelta, position = rect.anchoredPosition;
                Vector3 scale = rect.localScale;
                Canvas canvas = target.AddComponent<Canvas>();
                rect.anchorMin = anchorMin;
                rect.anchorMax = anchorMax;
                rect.pivot = pivot;
                rect.sizeDelta = size;
                rect.anchoredPosition = position;
                rect.localScale = scale;
                var serialized = new SerializedObject(canvas);
                serialized.FindProperty("m_OverrideSorting").boolValue = true;
                serialized.FindProperty("m_SortingOrder").intValue = order;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                changes++;
            }
            if (raycaster && target.GetComponent<GraphicRaycaster>() == null)
            {
                // A canvas with its own order needs its own raycaster, or its buttons stop receiving clicks.
                target.AddComponent<GraphicRaycaster>();
                changes++;
            }
            return changes;
        }

        private static int Ensure<T>(Transform target) where T : Component
        {
            if (target == null || target.GetComponent<T>() != null) return 0;
            target.gameObject.AddComponent<T>();
            return 1;
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            Debug.LogWarning($"[UI] {root.name} no tiene '{name}'.");
            return null;
        }

        private static Transform FindInScene(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    if (child.name == name) return child;
            return null;
        }

        /// <summary>The font pairs, loaded once, and the swap over a hierarchy.</summary>
        private sealed class FontSwap
        {
            private readonly Dictionary<Font, Font> _fonts = new Dictionary<Font, Font>();
            private readonly Dictionary<TMP_FontAsset, TMP_FontAsset> _tmp = new Dictionary<TMP_FontAsset, TMP_FontAsset>();

            public FontSwap()
            {
                foreach ((string from, string to) in FontPairs)
                {
                    var oldFont = AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/{from}.ttf");
                    var newFont = AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/{to}.ttf");
                    if (oldFont != null && newFont != null) _fonts[oldFont] = newFont;
                }
                foreach ((string from, string to) in TmpPairs)
                {
                    var oldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{TmpFolder}/{from} SDF.asset");
                    var newFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{TmpFolder}/{to} SDF.asset");
                    if (oldFont != null && newFont != null) _tmp[oldFont] = newFont;
                }
            }

            public bool Ready => _fonts.Count == FontPairs.Length && _tmp.Count == TmpPairs.Length;

            /// <summary>Every label under <paramref name="root"/> that still uses an old font gets the new one. Returns how many.</summary>
            public int Apply(Transform root)
            {
                int changed = 0;
                foreach (Text text in root.GetComponentsInChildren<Text>(true))
                {
                    if (text.font == null || !_fonts.TryGetValue(text.font, out Font font)) continue;
                    text.font = font;
                    Touch(text);
                    changed++;
                }
                foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.font == null || !_tmp.TryGetValue(text.font, out TMP_FontAsset font)) continue;
                    text.font = font;
                    text.fontSharedMaterial = font.material;
                    Touch(text);
                    changed++;
                }
                return changed;
            }

            private static void Touch(Component component)
            {
                EditorUtility.SetDirty(component);
                if (PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
        }
    }
}
