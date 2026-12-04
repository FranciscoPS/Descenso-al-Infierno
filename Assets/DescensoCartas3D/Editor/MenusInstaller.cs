using System.Collections.Generic;
using System.IO;
using DescensoCartas3D.Combat;
using DescensoCartas3D.Menus;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Menús con el aspecto del juego, Opciones y contador de FPS (pedido del 25-11-2026: el juego se prueba en
    /// monitores ultrawide). <b>Tools → Descenso al Infierno → UI → Menús, Opciones y contador de FPS</b>:
    /// <list type="number">
    /// <item>pinta las piezas que falten en <c>Resources/UI/Belmont</c> (flecha, viñeta y brillo) y los materiales de
    /// texto con tinta en <c>Resources/Fonts/TMP</c>;</item>
    /// <item>crea los prefabs que falten en <c>Prefabs/UI/Menus</c> (<c>BotonMenu</c>, <c>Selector</c>,
    /// <c>Interruptor</c>, <c>Opciones</c>, <c>MenuPrincipal</c>, <c>MenuPausa</c>, <c>MenuDerrota</c>,
    /// <c>MenuVictoria</c>) y <c>Resources/UI/ContadorFPS</c>, y pone en <c>RegistroCombate</c> el componente que lo
    /// baja cuando se ve el contador; a un <c>Opciones</c> anterior al 27-11-2026 le añade la fila de antialiasing
    /// sin rehacerlo;</item>
    /// <item><b>Flujo de Pantallas</b> (fuera del build desde el 03-12-2026, el archivo se conserva): el canvas escala
    /// igual en cualquier proporción, el menú principal nuevo, Opciones (Escape lo cierra), y la selección de personajes
    /// queda apagada;</item>
    /// <item><b>MesaAuto:</b> el canvas <c>UI</c> escala igual, la pausa, la derrota y la victoria nuevas (con sus
    /// enlaces: <c>DefeatScreenUI</c>, <c>VictoryScreenUI</c>), Opciones y la tecla Escape (<see cref="MenuEscapeKey"/>),
    /// que abre y cierra la pausa: el botón de pausa se quita. Desde el 03-12-2026 también el <b>menú principal encima
    /// de la mesa</b>: <c>UI/MainMenu</c> (canvas propio, cortina gris en vez de viñeta), los <c>CanvasGroup</c> del HUD
    /// y el objeto <c>MenuInicial</c> con <see cref="MainMenuIntro"/> (la órbita y la bajada a la mesa).</item>
    /// </list>
    /// Solo crea lo que falta: un prefab que ya existe no se rehace (se edita en el Inspector) y un menú que ya es el
    /// nuevo no se vuelve a colocar. <b>Rehacer los prefabs de menús</b> los regenera desde el código conservando sus
    /// GUID y vuelve a colocar sus instancias en las dos escenas (avisa antes: un prefab rehecho tiene objetos nuevos y
    /// las referencias de la escena a los viejos se perderían). Batch:
    /// <c>-executeMethod DescensoCartas3D.EditorTools.MenusInstaller.AplicarBatch</c>.
    /// </summary>
    public static class MenusInstaller
    {
        private const string MenuScenePath = "Assets/DescensoCartas3D/Scenes/Flujo de Pantallas.unity";
        private const string MesaScenePath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private const string PrefabFolder = "Assets/DescensoCartas3D/Prefabs/UI/Menus";
        private const string ResourcesUi = "Assets/DescensoCartas3D/Resources/UI";
        private const string BelmontFolder = ResourcesUi + "/Belmont";
        private const string TmpFolder = "Assets/DescensoCartas3D/Resources/Fonts/TMP";
        private const string CounterPath = ResourcesUi + "/ContadorFPS.prefab";
        private const string LogPrefabPath = ResourcesUi + "/RegistroCombate.prefab";
        private const string QrPath = "Assets/DescensoCartas3D/Sprites/QR.png";
        private const string SkullPath = ResourcesUi + "/Iconos/Icono_Skull.png";
        private const string StarPath = ResourcesUi + "/Iconos/Icono_Star.png";
        private const string AdditivePath = BelmontFolder + "/M_UI_Aditivo.mat";

        private const int OptionsOrder = 300;
        /// <summary>Opciones: alto del panel (siete filas), alto del que cuelgan las filas y la nota del editor.</summary>
        internal const float OptionsPanelHeight = 948f;
        internal const float OptionsNoteY = -812f;
        internal const string AntiAliasingRowLabel = "Antialiasing";
        internal const string AntiAliasingRowCaption = "Suaviza los bordes";
        /// <summary>Altura (desde arriba del panel) de la fila <paramref name="index"/> de Opciones.</summary>
        internal static float OptionsRowY(int index) => -210f - 88f * index;
        private const int PauseOrder = 200;
        private const int EndOrder = 210;
        /// <summary>El menú principal sobre la mesa: encima de la pausa y de los finales, debajo de Opciones.</summary>
        private const int MainMenuOrder = 250;
        /// <summary>Cortina del menú principal sobre la mesa: gris, deja ver la isla girando detrás.</summary>
        private static readonly Color TableMenuCurtain = new Color(0.16f, 0.16f, 0.18f, 0.55f);
        /// <summary>Lo que tarda en irse el menú principal al pulsar Jugar, mientras la cámara ya baja.</summary>
        private const float TableMenuCloseSeconds = 0.6f;
        private const int CounterOrder = 1000;
        /// <summary>Lo que baja el registro de combate con el contador visible (unidades 1600 × 900, las de CombatUI).</summary>
        private const float LogClearance = 66f;

        private static string PrefabPath(string name) => PrefabFolder + "/" + name + ".prefab";

        // ----------------------------------------------------------------- menús
        [MenuItem("Tools/Descenso al Infierno/UI/Menús, Opciones y contador de FPS")]
        public static void AplicarMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Aplicar(false);
        }

        [MenuItem("Tools/Descenso al Infierno/UI/Rehacer los prefabs de menús (sobrescribe)")]
        public static void RehacerMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorUtility.DisplayDialog("Rehacer los prefabs de menús",
                    "Se regeneran desde el código BotonMenu, Selector, Interruptor, Opciones, MenuPrincipal, MenuPausa, "
                    + "MenuDerrota, MenuVictoria y ContadorFPS, y se vuelven a colocar y enlazar sus instancias en "
                    + "Flujo de Pantallas y MesaAuto. Lo que se haya retocado en esos prefabs o en esas instancias se "
                    + "pierde.", "Rehacer", "Cancelar")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Aplicar(true);
        }

        /// <summary>Entrada para -executeMethod.</summary>
        public static void AplicarBatch() => Aplicar(false);

        /// <summary>Entrada para -executeMethod que regenera los prefabs.</summary>
        public static void RehacerBatch() => Aplicar(true);

        /// <summary>
        /// Solo MesaAuto (sin prefabs nuevos ni Flujo de Pantallas): el menú principal encima de la mesa y lo demás que le
        /// falte a la escena. Entrada para -executeMethod.
        /// </summary>
        public static void InstalarMenuEnMesaBatch()
        {
            var kit = new Kit();
            if (!kit.Ready)
            {
                Debug.LogError("[Menús] Faltan " + string.Join(", ", kit.Missing()) + ": no se cambia nada.");
                return;
            }
            int mesa = InstallInMesaAuto(kit, false);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Menús] MesaAuto: {mesa} cambios.");
        }

        /// <summary>
        /// Solo añade la fila de antialiasing a un prefab <c>Opciones</c> anterior al 27-11-2026, sin abrir ni tocar
        /// escenas (las instancias la reciben solas). Entrada para -executeMethod; la instalación normal también lo hace.
        /// </summary>
        public static void AnadirAntialiasingBatch()
        {
            var kit = new Kit();
            if (!kit.Ready)
            {
                Debug.LogError("[Menús] Faltan " + string.Join(", ", kit.Missing()) + ": no se cambia nada.");
                return;
            }
            bool added = EnsureAntiAliasingRow(kit);
            AssetDatabase.SaveAssets();
            Debug.Log("[Menús] Fila de antialiasing " + (added ? "añadida a Opciones." : "ya estaba en Opciones."));
        }

        private static void Aplicar(bool rebuild)
        {
            var kit = new Kit();
            if (!kit.Ready)
            {
                Debug.LogError("[Menús] Faltan " + string.Join(", ", kit.Missing()) + " (Tools → Descenso al Infierno → Estilo Belmont → "
                               + "Exportar placas y fuentes TMP): no se cambia nada.");
                return;
            }
            EnsureFolder(PrefabFolder);
            // Los prefabs se construyen en una escena vacía para no ensuciar la que esté abierta.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int prefabs = BuildPrefabs(kit, rebuild);
            bool antiAliasingRow = EnsureAntiAliasingRow(kit);
            bool clearance = AddLogClearance();
            // Un prefab rehecho tiene objetos nuevos: las instancias de las escenas se vuelven a colocar y enlazar.
            int menu = InstallInMenuScene(kit, rebuild);
            int mesa = InstallInMesaAuto(kit, rebuild);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Menús] Prefabs creados: {prefabs}; fila de antialiasing {(antiAliasingRow ? "añadida" : "ya estaba")}; "
                      + $"registro {(clearance ? "con" : "ya tenía")} sitio para el contador; "
                      + $"Flujo de Pantallas: {menu} cambios; MesaAuto: {mesa} cambios.");
        }

        // ----------------------------------------------------------------- piezas
        /// <summary>Fuentes, materiales y sprites que usan todos los prefabs.</summary>
        private sealed class Kit
        {
            public readonly TMP_FontAsset CinzelBlack;
            public readonly TMP_FontAsset CinzelBold;
            public readonly TMP_FontAsset AlegreyaRegular;
            public readonly TMP_FontAsset AlegreyaBold;
            public readonly Material TitleInk;
            public readonly Material BlackInk;
            public readonly Material BoldInk;
            public readonly Material Additive;
            public readonly Sprite PlateDark;
            public readonly Sprite PlateCrimson;
            public readonly Sprite PlateFrame;
            public readonly Sprite PlateInset;
            public readonly Sprite Diamond;
            public readonly Sprite Divider;
            /// <summary>Resplandor radial (textura: la usan otros prefabs como RawImage).</summary>
            public readonly Texture2D Glow;
            /// <summary>Disco blanco (textura).</summary>
            public readonly Texture2D Disc;
            public readonly Sprite Arrow;
            public readonly Sprite Vignette;
            public readonly Sprite Shine;
            public readonly Sprite Qr;
            public readonly Texture2D Skull;
            public readonly Texture2D Star;
            public readonly int Layer;

            public bool Ready => Missing().Count == 0;

            /// <summary>Las piezas imprescindibles que no se encontraron.</summary>
            public List<string> Missing()
            {
                var missing = new List<string>();
                void Check(Object asset, string name)
                {
                    if (asset == null) missing.Add(name);
                }
                Check(CinzelBlack, "CinzelDecorative-Black SDF");
                Check(CinzelBold, "CinzelDecorative-Bold SDF");
                Check(AlegreyaRegular, "AlegreyaSans-Regular SDF");
                Check(AlegreyaBold, "AlegreyaSans-Bold SDF");
                Check(PlateDark, "Plate_Dark");
                Check(PlateCrimson, "Plate_Crimson");
                Check(PlateFrame, "Plate_Frame");
                Check(PlateInset, "Plate_Inset");
                Check(Diamond, "Diamond");
                Check(Glow, "Resplandor");
                Check(Additive, "M_UI_Aditivo");
                return missing;
            }

            public Kit()
            {
                CinzelBlack = LoadFont("CinzelDecorative-Black SDF");
                CinzelBold = LoadFont("CinzelDecorative-Bold SDF");
                AlegreyaRegular = LoadFont("AlegreyaSans-Regular SDF");
                AlegreyaBold = LoadFont("AlegreyaSans-Bold SDF");
                Additive = AssetDatabase.LoadAssetAtPath<Material>(AdditivePath);
                PlateDark = LoadSprite("Plate_Dark");
                PlateCrimson = LoadSprite("Plate_Crimson");
                PlateFrame = LoadSprite("Plate_Frame");
                PlateInset = LoadSprite("Plate_Inset");
                Diamond = LoadSprite("Diamond");
                Divider = LoadSprite("Divider");
                Glow = LoadTexture("Resplandor");
                Disc = LoadTexture("Disco");
                Arrow = PaintedSprite("Flecha", 64, 64, PaintArrow);
                Vignette = PaintedSprite("Vineta", 256, 256, PaintVignette);
                Shine = PaintedSprite("Brillo", 64, 256, PaintShine);
                Qr = AssetDatabase.LoadAssetAtPath<Sprite>(QrPath);
                Skull = AssetDatabase.LoadAssetAtPath<Texture2D>(SkullPath);
                Star = AssetDatabase.LoadAssetAtPath<Texture2D>(StarPath);
                Layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 5;
                if (CinzelBlack != null)
                {
                    TitleInk = TextPreset(CinzelBlack, "Titulo Menu", 0.2f, new Color(0.55f, 0.04f, 0.12f, 0.9f), new Vector2(0f, -1.4f), 0.25f, 0.5f);
                    BlackInk = TextPreset(CinzelBlack, "Tinta", 0.16f, new Color(CombatUITheme.Ink.r, CombatUITheme.Ink.g, CombatUITheme.Ink.b, 0.85f), new Vector2(0.5f, -0.8f), 0.1f, 0.3f);
                }
                if (CinzelBold != null)
                    BoldInk = TextPreset(CinzelBold, "Tinta", 0.16f, new Color(CombatUITheme.Ink.r, CombatUITheme.Ink.g, CombatUITheme.Ink.b, 0.85f), new Vector2(0.5f, -0.8f), 0.1f, 0.3f);
            }

            private static TMP_FontAsset LoadFont(string name) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{TmpFolder}/{name}.asset");

            private static Sprite LoadSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{BelmontFolder}/{name}.png");

            private static Texture2D LoadTexture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{BelmontFolder}/{name}.png");
        }

        /// <summary>Un material de TMP con contorno de tinta y sombra (se crea una vez; después se edita en el Inspector).</summary>
        private static Material TextPreset(TMP_FontAsset font, string suffix, float outline, Color underlay, Vector2 offset, float dilate, float softness)
        {
            string path = $"{TmpFolder}/{font.name} - {suffix}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(font.material) { name = $"{font.name} - {suffix}" };
            Shader full = Shader.Find("TextMeshPro/Distance Field");
            if (full != null) material.shader = full;
            material.SetColor("_FaceColor", Color.white);
            material.EnableKeyword("OUTLINE_ON");
            material.SetColor("_OutlineColor", CombatUITheme.Ink);
            material.SetFloat("_OutlineWidth", outline);
            material.EnableKeyword("UNDERLAY_ON");
            material.SetColor("_UnderlayColor", underlay);
            material.SetFloat("_UnderlayOffsetX", offset.x);
            material.SetFloat("_UnderlayOffsetY", offset.y);
            material.SetFloat("_UnderlayDilate", dilate);
            material.SetFloat("_UnderlaySoftness", softness);
            ShaderUtilities.UpdateShaderRatios(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Sprite PaintedSprite(string name, int width, int height, System.Func<int, int, int, int, Color> paint)
        {
            string path = $"{BelmontFolder}/{name}.png";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                var pixels = new Color[width * height];
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = paint(x, y, width, height);
                texture.SetPixels(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Punta de flecha dorada con tinta, hacia la derecha (la izquierda es la misma con escala -1).</summary>
        private static Color PaintArrow(int x, int y, int width, int height)
        {
            Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
            Vector2 a = new Vector2(20f, 11f), b = new Vector2(20f, 53f), c = new Vector2(51f, 32f);
            float d = Mathf.Max(EdgeDistance(p, a, b, c), Mathf.Max(EdgeDistance(p, b, c, a), EdgeDistance(p, c, a, b)));
            const float ink = 3.2f;
            float coverage = Mathf.Clamp01(ink + 0.5f - d);
            if (coverage <= 0f) return Color.clear;
            float fill = Mathf.Clamp01(-d + 0.5f);
            float shade = Mathf.Lerp(0.82f, 1.08f, y / (float)height);
            Color gold = new Color(CombatUITheme.GoldLight.r * shade, CombatUITheme.GoldLight.g * shade, CombatUITheme.GoldLight.b * shade, 1f);
            Color color = Color.Lerp(CombatUITheme.Ink, gold, fill);
            color.a = coverage;
            return color;
        }

        /// <summary>Distancia con signo de <paramref name="p"/> a la recta a-b, positiva hacia el lado contrario a <paramref name="inside"/>.</summary>
        private static float EdgeDistance(Vector2 p, Vector2 a, Vector2 b, Vector2 inside)
        {
            Vector2 edge = (b - a).normalized;
            Vector2 normal = new Vector2(edge.y, -edge.x);
            if (Vector2.Dot(inside - a, normal) > 0f) normal = -normal;
            return Vector2.Dot(p - a, normal);
        }

        /// <summary>Viñeta: transparente en el centro y opaca hacia las esquinas (blanca, se tiñe en cada menú).</summary>
        private static Color PaintVignette(int x, int y, int width, int height)
        {
            float u = (x + 0.5f) / width * 2f - 1f;
            float v = (y + 0.5f) / height * 2f - 1f;
            float r = Mathf.Sqrt(u * u + v * v) / 1.41421f;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, r));
            return new Color(1f, 1f, 1f, Mathf.Pow(a, 1.15f));
        }

        /// <summary>Banda de brillo suave y vertical (blanca) que cruza los botones.</summary>
        private static Color PaintShine(int x, int y, int width, int height)
        {
            float u = (x + 0.5f) / width - 0.5f;
            float v = (y + 0.5f) / height;
            float band = Mathf.Exp(-(u * u) / (2f * 0.16f * 0.16f));
            float ends = Mathf.Sin(Mathf.PI * v);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(band * ends));
        }

        // --------------------------------------------------------- construcción
        private static Kit _kit;

        private static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = _kit.Layer;
            var rect = (RectTransform)go.transform;
            if (parent != null) rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform Stretch(RectTransform rect, float inset = 0f) => Stretch(rect, inset, inset, inset, inset);

        private static RectTransform Stretch(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        private static Image AddImage(RectTransform rect, Sprite sprite, Color color, bool sliced = false, bool raycast = false,
            Material material = null, float pixelsPerUnit = 1f)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = raycast;
            if (material != null) image.material = material;
            image.pixelsPerUnitMultiplier = pixelsPerUnit;
            return image;
        }

        private static RawImage AddRaw(RectTransform rect, Texture texture, Color color, Material material = null)
        {
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.color = color;
            image.raycastTarget = false;
            if (material != null) image.material = material;
            return image;
        }

        private static TextMeshProUGUI AddText(RectTransform rect, string text, TMP_FontAsset font, Material preset, float size,
            Color color, TextAlignmentOptions alignment)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            if (preset != null) label.fontSharedMaterial = preset;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private static void GoldGradient(TMP_Text label, Color top, Color bottom)
        {
            label.color = Color.white;
            label.enableVertexGradient = true;
            label.colorGradient = new VertexGradient(top, top, bottom, bottom);
        }

        private static void Set(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null) throw new InvalidDataException($"{target.GetType().Name} no tiene el campo {property}");
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string property, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetString(Object target, string property, string value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string property, IReadOnlyList<Object> values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Canvas anidado con orden propio: el setter de C# se ignora en la raíz de un prefab, va por SerializedObject.</summary>
        private static void OwnCanvas(GameObject target, int order)
        {
            Canvas canvas = target.GetComponent<Canvas>();
            if (canvas == null) canvas = target.AddComponent<Canvas>();
            var so = new SerializedObject(canvas);
            so.FindProperty("m_OverrideSorting").boolValue = true;
            so.FindProperty("m_SortingOrder").intValue = order;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (target.GetComponent<GraphicRaycaster>() == null) target.AddComponent<GraphicRaycaster>();
        }

        private static void Touch(Object target)
        {
            EditorUtility.SetDirty(target);
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        private static void OnClick(Button button, UnityAction action)
        {
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
            UnityEventTools.AddPersistentListener(button.onClick, action);
            Touch(button);
        }

        private static GameObject Nest(string prefabName, Transform parent, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(prefabName));
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            return instance;
        }

        private static GameObject Save(RectTransform root, string path)
        {
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
            Object.DestroyImmediate(root.gameObject);
            return saved;
        }

        private static bool Exists(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        // ------------------------------------------------------------- prefabs
        private static int BuildPrefabs(Kit kit, bool rebuild)
        {
            _kit = kit;
            int built = 0;
            void Build(string path, System.Func<RectTransform> make)
            {
                if (!rebuild && Exists(path)) return;
                Save(make(), path);
                built++;
            }
            Build(PrefabPath("BotonMenu"), BuildMenuButton);
            Build(PrefabPath("Selector"), BuildSelector);
            Build(PrefabPath("Interruptor"), BuildSwitch);
            Build(PrefabPath("Opciones"), BuildOptions);
            Build(PrefabPath("MenuPrincipal"), BuildMainMenu);
            Build(PrefabPath("MenuPausa"), BuildPauseMenu);
            Build(PrefabPath("MenuDerrota"), () => BuildEndMenu(false));
            Build(PrefabPath("MenuVictoria"), () => BuildEndMenu(true));
            Build(CounterPath, BuildCounter);
            return built;
        }

        /// <summary>Botón de menú: zona de clic fija y un cuerpo que crece, con halo, placa, brasa, brillo, gemas, texto y destello.</summary>
        private static RectTransform BuildMenuButton()
        {
            Kit k = _kit;
            RectTransform root = Place(Node("BotonMenu", null), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 92f));
            AddImage(root, null, new Color(1f, 1f, 1f, 0f), raycast: true);
            var button = root.gameObject.AddComponent<Button>();
            RectTransform body = Stretch(Node("Cuerpo", root));
            RawImage halo = AddRaw(Stretch(Node("Halo", body), -110f, -80f, -110f, -80f), k.Glow,
                new Color(CombatUITheme.Crimson.r * 1.3f, CombatUITheme.Crimson.g * 2.5f, CombatUITheme.Crimson.b * 1.4f, 0f), k.Additive);
            Image plate = AddImage(Stretch(Node("Placa", body)), k.PlateDark, Color.white, sliced: true);
            Image ember = AddImage(Stretch(Node("Brasa", body)), k.PlateCrimson, new Color(1f, 1f, 1f, 0f), sliced: true);
            RectTransform shineArea = Stretch(Node("Brillo", body), 8f);
            shineArea.gameObject.AddComponent<RectMask2D>();
            Image shine = AddImage(Place(Node("Barrido", shineArea), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 200f)),
                k.Shine, new Color(1f, 0.9f, 0.7f, 0f), material: k.Additive);
            shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            Image gemLeft = AddImage(Place(Node("GemaIzq", body), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(24f, 24f)), k.Diamond, CombatUITheme.GoldLight);
            Image gemRight = AddImage(Place(Node("GemaDer", body), new Vector2(1f, 0.5f), new Vector2(-36f, 0f), new Vector2(24f, 24f)), k.Diamond, CombatUITheme.GoldLight);
            TextMeshProUGUI label = AddText(Stretch(Node("Texto", body), 56f, 4f, 56f, 6f), "BOTÓN", k.CinzelBold, k.BoldInk, 38f,
                CombatUITheme.Ivory, TextAlignmentOptions.Center);
            Image flash = AddImage(Stretch(Node("Destello", body), 6f), null, new Color(1f, 0.86f, 0.62f, 0f), material: k.Additive);
            button.targetGraphic = plate;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            var fx = root.gameObject.AddComponent<MenuButtonFx>();
            Set(fx, "body", body);
            Set(fx, "plate", plate);
            Set(fx, "ember", ember);
            Set(fx, "halo", halo);
            Set(fx, "gemLeft", gemLeft);
            Set(fx, "gemRight", gemRight);
            Set(fx, "shine", shine);
            Set(fx, "flash", flash);
            Set(fx, "label", label);
            SetFloat(fx, "labelSpread", 3f);
            return root;
        }

        /// <summary>Flecha del selector: icono que crece, con halo y destello.</summary>
        private static Button ArrowButton(RectTransform parent, string name, Vector2 anchor, Vector2 position, bool left)
        {
            Kit k = _kit;
            RectTransform root = Place(Node(name, parent), anchor, position, new Vector2(60f, 60f));
            AddImage(root, null, new Color(1f, 1f, 1f, 0f), raycast: true);
            var button = root.gameObject.AddComponent<Button>();
            RawImage halo = AddRaw(Place(Node("Halo", root), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 110f)), k.Glow,
                new Color(1f, 0.78f, 0.4f, 0f), k.Additive);
            Image icon = AddImage(Place(Node("Icono", root), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f)), k.Arrow, Color.white);
            if (left) icon.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            RawImage flash = AddRaw(Place(Node("Destello", root), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 80f)), k.Glow,
                new Color(1f, 0.9f, 0.7f, 0f), k.Additive);
            button.targetGraphic = icon;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            var fx = root.gameObject.AddComponent<MenuButtonFx>();
            Set(fx, "body", icon.rectTransform);
            Set(fx, "plate", icon);
            Set(fx, "halo", halo);
            Set(fx, "flash", flash);
            SetFloat(fx, "hoverScale", 1.22f);
            SetFloat(fx, "pressScale", 0.85f);
            SetFloat(fx, "haloHover", 0.7f);
            return button;
        }

        private static RectTransform BuildSelector()
        {
            Kit k = _kit;
            RectTransform root = Place(Node("Selector", null), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 72f));
            AddImage(root, k.PlateInset, Color.white, sliced: true, pixelsPerUnit: 1.5f);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            Button previous = ArrowButton(root, "Anterior", new Vector2(0f, 0.5f), new Vector2(38f, 0f), true);
            Button next = ArrowButton(root, "Siguiente", new Vector2(1f, 0.5f), new Vector2(-38f, 0f), false);
            RectTransform window = Stretch(Node("Ventana", root), 74f, 2f, 74f, 2f);
            window.gameObject.AddComponent<RectMask2D>();
            RectTransform body = Stretch(Node("Cuerpo", window));
            RectTransform valueRect = Node("Valor", body);
            valueRect.anchorMin = new Vector2(0f, 0.5f);
            valueRect.anchorMax = new Vector2(1f, 0.5f);
            valueRect.pivot = new Vector2(0.5f, 0.5f);
            valueRect.anchoredPosition = new Vector2(0f, 9f);
            valueRect.sizeDelta = new Vector2(0f, 40f);
            TextMeshProUGUI value = AddText(valueRect, "1920 × 1080", k.CinzelBold, k.BoldInk, 30f, CombatUITheme.GoldLight, TextAlignmentOptions.Center);
            RectTransform detailRect = Node("Detalle", body);
            detailRect.anchorMin = new Vector2(0f, 0.5f);
            detailRect.anchorMax = new Vector2(1f, 0.5f);
            detailRect.pivot = new Vector2(0.5f, 0.5f);
            detailRect.anchoredPosition = new Vector2(0f, -19f);
            detailRect.sizeDelta = new Vector2(0f, 24f);
            TextMeshProUGUI detail = AddText(detailRect, "16:9", k.AlegreyaRegular, null, 20f, CombatUITheme.Muted, TextAlignmentOptions.Center);

            var selector = root.gameObject.AddComponent<OptionSelector>();
            Set(selector, "previous", previous);
            Set(selector, "next", next);
            Set(selector, "valueLabel", value);
            Set(selector, "detailLabel", detail);
            Set(selector, "valueBody", body);
            Set(selector, "group", group);
            return root;
        }

        private static RectTransform BuildSwitch()
        {
            Kit k = _kit;
            RectTransform root = Place(Node("Interruptor", null), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(264f, 60f));
            AddImage(root, k.PlateInset, Color.white, sliced: true, pixelsPerUnit: 2f);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            Image highlight = AddImage(Place(Node("Resalte", root), new Vector2(0.5f, 0.5f), new Vector2(-64f, 0f), new Vector2(124f, 48f)),
                k.PlateCrimson, Color.white, sliced: true, pixelsPerUnit: 1.8f);
            (Button button, TextMeshProUGUI label) Segment(string name, string text, float x)
            {
                RectTransform segment = Place(Node(name, root), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(128f, 60f));
                AddImage(segment, null, new Color(1f, 1f, 1f, 0f), raycast: true);
                var button = segment.gameObject.AddComponent<Button>();
                TextMeshProUGUI label = AddText(Stretch(Node("Texto", segment)), text, k.CinzelBold, k.BoldInk, 26f, CombatUITheme.Muted, TextAlignmentOptions.Center);
                button.targetGraphic = segment.GetComponent<Image>();
                var navigation = button.navigation;
                navigation.mode = Navigation.Mode.None;
                button.navigation = navigation;
                var fx = segment.gameObject.AddComponent<MenuButtonFx>();
                Set(fx, "body", label.rectTransform);
                SetFloat(fx, "hoverScale", 1.12f);
                return (button, label);
            }
            (Button yes, TextMeshProUGUI yesLabel) = Segment("Si", "SÍ", -64f);
            (Button no, TextMeshProUGUI noLabel) = Segment("No", "NO", 64f);

            var toggle = root.gameObject.AddComponent<OptionSwitch>();
            Set(toggle, "yesButton", yes);
            Set(toggle, "noButton", no);
            Set(toggle, "yesLabel", yesLabel);
            Set(toggle, "noLabel", noLabel);
            Set(toggle, "highlight", highlight.rectTransform);
            Set(toggle, "group", group);
            return root;
        }

        /// <summary>Panel enmarcado (placa de tinta, marco dorado, resplandor detrás) con título, divisor y gema.</summary>
        private static (RectTransform panel, RawImage glow, TextMeshProUGUI title, RectTransform divider, RectTransform gem) FramedPanel(
            RectTransform parent, Vector2 size, Vector2 position, string titleText, float titleSize, float titleY, Color glowColor,
            Color titleTop, Color titleBottom)
        {
            Kit k = _kit;
            RectTransform panel = Place(Node("Panel", parent), new Vector2(0.5f, 0.5f), position, size);
            RawImage glow = AddRaw(Place(Node("Resplandor", panel), new Vector2(0.5f, 0.5f), Vector2.zero, size + new Vector2(520f, 420f)),
                k.Glow, glowColor, k.Additive);
            AddImage(Stretch(Node("Fondo", panel)), k.PlateDark, Color.white, sliced: true);
            AddImage(Stretch(Node("Marco", panel), -12f), k.PlateFrame, Color.white, sliced: true);
            TextMeshProUGUI title = AddText(Place(Node("Titulo", panel), new Vector2(0.5f, 1f), new Vector2(0f, titleY), new Vector2(size.x - 40f, 90f)),
                titleText, k.CinzelBlack, k.TitleInk, titleSize, Color.white, TextAlignmentOptions.Center);
            GoldGradient(title, titleTop, titleBottom);
            float dividerY = titleY - titleSize * 0.5f - 22f;
            RectTransform divider = Place(Node("Divisor", panel), new Vector2(0.5f, 1f), new Vector2(0f, dividerY), new Vector2(Mathf.Min(560f, size.x - 160f), 12f));
            AddImage(divider, k.Divider, CombatUITheme.Gold, sliced: k.Divider != null);
            RectTransform gem = Place(Node("Gema", panel), new Vector2(0.5f, 1f), new Vector2(0f, dividerY), new Vector2(24f, 24f));
            AddImage(gem, k.Diamond, CombatUITheme.GoldLight);
            return (panel, glow, title, divider, gem);
        }

        private static Image Veil(RectTransform root, Color color)
        {
            // "Darken" en el nombre: las herramientas viejas de estilo no lo convierten en placa.
            return AddImage(Stretch(Node("Velo_Darken", root)), null, color, raycast: true);
        }

        private static Image Fade(RectTransform root)
        {
            return AddImage(Stretch(Node("Fundido_Darken", root)), null, new Color(0f, 0f, 0f, 0f));
        }

        private static Button MenuButton(RectTransform parent, string name, string text, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, bool primary)
        {
            GameObject instance = Nest("BotonMenu", parent, name);
            var rect = (RectTransform)instance.transform;
            Place(rect, anchor, position, size);
            Touch(rect);
            var label = instance.GetComponentInChildren<TextMeshProUGUI>(true);
            label.text = text;
            label.fontSize = fontSize;
            Touch(label);
            if (primary)
            {
                // El principal lleva la brasa carmesí encendida también en reposo, y un halo más intenso.
                Image ember = instance.transform.Find("Cuerpo/Brasa").GetComponent<Image>();
                ember.color = Color.white;
                Touch(ember);
                SetFloat(instance.GetComponent<MenuButtonFx>(), "haloHover", 1f);
            }
            return instance.GetComponent<Button>();
        }

        private static RectTransform Framed(RectTransform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            Kit k = _kit;
            RectTransform root = Place(Node(name, parent), anchor, position, size, pivot);
            AddImage(Stretch(Node("Marco", root), -10f), k.PlateFrame, Color.white, sliced: true);
            Image image = AddImage(Stretch(Node("Imagen", root)), sprite, Color.white);
            image.preserveAspect = true;
            return root;
        }

        /// <summary>
        /// Una fila de Opciones: banda, etiqueta (con nota pequeña si hay <paramref name="caption"/>) y el control
        /// anidado (prefab <c>Selector</c> o <c>Interruptor</c>) a la derecha. Devuelve la fila y el componente del control.
        /// </summary>
        private static (RectTransform row, Component control) OptionsRow(RectTransform panel, int index, string text, string caption, string control)
        {
            Kit k = _kit;
            RectTransform row = Place(Node("Fila_" + index, panel), new Vector2(0.5f, 1f), new Vector2(0f, OptionsRowY(index)), new Vector2(900f, 80f));
            AddImage(Stretch(Node("Banda", row)), k.PlateInset, new Color(1f, 1f, 1f, 0.38f), sliced: true, pixelsPerUnit: 1.5f);
            bool hasCaption = !string.IsNullOrEmpty(caption);
            AddText(Place(Node("Etiqueta", row), new Vector2(0f, 0.5f), new Vector2(34f, hasCaption ? 11f : 0f), new Vector2(420f, 40f), new Vector2(0f, 0.5f)),
                text, k.AlegreyaBold, null, 30f, CombatUITheme.Ivory, TextAlignmentOptions.MidlineLeft);
            if (hasCaption)
                AddText(Place(Node("Nota", row), new Vector2(0f, 0.5f), new Vector2(34f, -19f), new Vector2(420f, 26f), new Vector2(0f, 0.5f)),
                    caption, k.AlegreyaRegular, null, 20f, CombatUITheme.Muted, TextAlignmentOptions.MidlineLeft);
            GameObject widget = Nest(control, row, "Control");
            var rect = (RectTransform)widget.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-24f - 240f, 0f);
            Touch(rect);
            Component component = control == "Selector" ? (Component)widget.GetComponent<OptionSelector>() : widget.GetComponent<OptionSwitch>();
            return (row, component);
        }

        /// <summary>
        /// Añade la fila de antialiasing (tercera, tras Pantalla completa) a un prefab <c>Opciones</c> hecho antes de
        /// que existiera, sin rehacerlo: baja las filas siguientes, alarga el panel y su resplandor, baja la nota del
        /// editor, enlaza <c>OptionsPanel.antiAliasing</c> y la añade a la entrada escalonada de <c>MenuScreen</c>.
        /// Los objetos que ya estaban se conservan, así que las instancias de las escenas no pierden nada.
        /// Devuelve false si el prefab no existe o ya tiene la fila.
        /// </summary>
        private static bool EnsureAntiAliasingRow(Kit kit)
        {
            string path = PrefabPath("Opciones");
            if (!Exists(path)) return false;
            _kit = kit;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var options = root.GetComponent<OptionsPanel>();
                var screen = root.GetComponent<MenuScreen>();
                var panel = root.transform.Find("Panel") as RectTransform;
                if (options == null || screen == null || panel == null)
                {
                    Debug.LogWarning("[Menús] El prefab Opciones no tiene la forma esperada: no se añade el antialiasing.");
                    return false;
                }
                var optionsSo = new SerializedObject(options);
                if (optionsSo.FindProperty("antiAliasing").objectReferenceValue != null) return false;

                const int insertAt = 2;
                var later = new List<RectTransform>();
                for (int i = insertAt; panel.Find("Fila_" + i) != null; i++) later.Add((RectTransform)panel.Find("Fila_" + i));
                for (int i = later.Count - 1; i >= 0; i--)
                {
                    RectTransform row = later[i];
                    row.name = "Fila_" + (insertAt + i + 1);
                    row.anchoredPosition = new Vector2(row.anchoredPosition.x, OptionsRowY(insertAt + i + 1));
                }

                (RectTransform newRow, Component selector) = OptionsRow(panel, insertAt, AntiAliasingRowLabel, AntiAliasingRowCaption, "Selector");
                Transform previous = panel.Find("Fila_" + (insertAt - 1));
                if (previous != null) newRow.SetSiblingIndex(previous.GetSiblingIndex() + 1);

                float grow = OptionsPanelHeight - panel.sizeDelta.y;
                panel.sizeDelta = new Vector2(panel.sizeDelta.x, OptionsPanelHeight);
                if (panel.Find("Resplandor") is RectTransform glow) glow.sizeDelta += new Vector2(0f, grow);
                if (panel.Find("NotaEditor") is RectTransform note) note.anchoredPosition = new Vector2(note.anchoredPosition.x, OptionsNoteY);

                optionsSo.FindProperty("antiAliasing").objectReferenceValue = selector;
                optionsSo.ApplyModifiedPropertiesWithoutUndo();

                var screenSo = new SerializedObject(screen);
                SerializedProperty items = screenSo.FindProperty("items");
                var ordered = new List<Object>();
                for (int i = 0; i < items.arraySize; i++) ordered.Add(items.GetArrayElementAtIndex(i).objectReferenceValue);
                int before = previous != null ? ordered.IndexOf(previous) : -1;
                ordered.Insert(before >= 0 ? before + 1 : Mathf.Min(insertAt, ordered.Count), newRow);
                SetArray(screen, "items", ordered);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static RectTransform BuildOptions()
        {
            Kit k = _kit;
            RectTransform root = Stretch(Node("Opciones", null));
            OwnCanvas(root.gameObject, OptionsOrder);
            root.gameObject.AddComponent<CanvasGroup>();
            Image veil = Veil(root, new Color(CombatUITheme.Ink.r, CombatUITheme.Ink.g, CombatUITheme.Ink.b, 0.74f));
            var parts = FramedPanel(root, new Vector2(1000f, OptionsPanelHeight), Vector2.zero, "OPCIONES", 58f, -70f,
                new Color(0.9f, 0.16f, 0.22f, 0.32f), CombatUITheme.GoldLight, CombatUITheme.Gold);

            var rows = new List<Object>();
            Component Row(int index, string text, string caption, string control)
            {
                (RectTransform row, Component widget) = OptionsRow(parts.panel, index, text, caption, control);
                rows.Add(row);
                return widget;
            }
            var resolution = (OptionSelector)Row(0, "Resolución", null, "Selector");
            var fullscreen = (OptionSwitch)Row(1, "Pantalla completa", null, "Interruptor");
            var antiAliasing = (OptionSelector)Row(2, AntiAliasingRowLabel, AntiAliasingRowCaption, "Selector");
            var vSync = (OptionSwitch)Row(3, "VSync", null, "Interruptor");
            var fpsLimit = (OptionSelector)Row(4, "Límite de FPS", null, "Selector");
            var idleSaver = (OptionSwitch)Row(5, "Ahorro en reposo", "30 FPS con la mesa quieta", "Interruptor");
            var showFps = (OptionSwitch)Row(6, "Mostrar FPS", "Arriba a la izquierda", "Interruptor");

            TextMeshProUGUI note = AddText(Place(Node("NotaEditor", parts.panel), new Vector2(0.5f, 1f), new Vector2(0f, OptionsNoteY), new Vector2(900f, 30f)),
                "En el editor, la resolución, la pantalla completa y el VSync los decide la vista Game: se prueban en el ejecutable.",
                k.AlegreyaRegular, null, 20f, CombatUITheme.Muted, TextAlignmentOptions.Center);
            Button back = MenuButton(parts.panel, "Btn_Volver", "VOLVER", new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(360f, 84f), 34f, false);
            rows.Add(back.transform);

            var screen = root.gameObject.AddComponent<MenuScreen>();
            var panel = root.gameObject.AddComponent<OptionsPanel>();
            Set(screen, "veil", veil);
            Set(screen, "ambience", parts.glow);
            Set(screen, "panel", parts.panel);
            Set(screen, "title", parts.title);
            SetArray(screen, "ornaments", new Object[] { parts.divider, parts.gem });
            SetArray(screen, "items", rows);
            SetFloat(screen, "itemsStagger", 0.05f);
            Set(panel, "resolution", resolution);
            Set(panel, "fullscreen", fullscreen);
            Set(panel, "antiAliasing", antiAliasing);
            Set(panel, "vSync", vSync);
            Set(panel, "fpsLimit", fpsLimit);
            Set(panel, "idleSaver", idleSaver);
            Set(panel, "showFps", showFps);
            Set(panel, "editorNote", note.gameObject);
            OnClick(back, panel.Close);
            return root;
        }

        private static RectTransform BuildMainMenu()
        {
            Kit k = _kit;
            RectTransform root = Stretch(Node("MenuPrincipal", null));
            root.gameObject.AddComponent<CanvasGroup>();
            // Viñeta de tinta: deja ver el fondo en el centro y oscurece los bordes, donde van el título y el QR.
            Image veil = AddImage(Stretch(Node("Velo_Darken", root)), k.Vignette,
                new Color(CombatUITheme.Ink.r, CombatUITheme.Ink.g, CombatUITheme.Ink.b, 0.88f));
            RectTransform block = Place(Node("Bloque_Titulo", root), new Vector2(0.5f, 1f), new Vector2(0f, -236f), new Vector2(1500f, 300f));
            RawImage glow = AddRaw(Place(Node("Resplandor", block), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700f, 640f)), k.Glow,
                new Color(0.92f, 0.14f, 0.2f, 0.42f), k.Additive);
            TextMeshProUGUI title = AddText(Stretch(Node("Titulo", block)), "DESCENSO\n<size=56%>AL INFIERNO</size>", k.CinzelBlack, k.TitleInk, 150f,
                Color.white, TextAlignmentOptions.Center);
            title.lineSpacing = -22f;
            GoldGradient(title, CombatUITheme.GoldLight, CombatUITheme.Gold);
            RectTransform divider = Place(Node("Divisor", root), new Vector2(0.5f, 1f), new Vector2(0f, -418f), new Vector2(760f, 14f));
            AddImage(divider, k.Divider, CombatUITheme.Gold, sliced: k.Divider != null);
            RectTransform gem = Place(Node("Gema", root), new Vector2(0.5f, 1f), new Vector2(0f, -418f), new Vector2(28f, 28f));
            AddImage(gem, k.Diamond, CombatUITheme.GoldLight);

            Button play = MenuButton(root, "Btn_Jugar", "JUGAR", new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(580f, 110f), 48f, true);
            Button options = MenuButton(root, "Btn_Opciones", "OPCIONES", new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(520f, 92f), 38f, false);
            Button quit = MenuButton(root, "Btn_Salir", "SALIR", new Vector2(0.5f, 0.5f), new Vector2(0f, -286f), new Vector2(520f, 92f), 38f, false);
            var items = new List<Object> { play.transform, options.transform, quit.transform };
            if (k.Qr != null)
                items.Add(Framed(root, "QR", k.Qr, Vector2.zero, new Vector2(44f, 44f), new Vector2(240f, 240f), Vector2.zero));
            Image fade = Fade(root);

            var screen = root.gameObject.AddComponent<MenuScreen>();
            Set(screen, "veil", veil);
            Set(screen, "ambience", glow);
            Set(screen, "panel", block);
            Set(screen, "title", title);
            SetArray(screen, "ornaments", new Object[] { divider, gem });
            SetArray(screen, "items", items);
            Set(screen, "fade", fade);
            SetFloat(screen, "panelDrop", 120f);
            SetFloat(screen, "titleSpacingFrom", 48f);
            SetFloat(screen, "titleSeconds", 1.1f);
            SetFloat(screen, "itemsDelay", 0.45f);
            SetFloat(screen, "itemsStagger", 0.09f);
            OnClick(play, screen.Play);
            OnClick(options, screen.OpenOptions);
            OnClick(quit, screen.Quit);
            return root;
        }

        private static RectTransform BuildPauseMenu()
        {
            Kit k = _kit;
            RectTransform root = Stretch(Node("MenuPausa", null));
            OwnCanvas(root.gameObject, PauseOrder);
            root.gameObject.AddComponent<CanvasGroup>();
            Image veil = Veil(root, new Color(CombatUITheme.Ink.r, CombatUITheme.Ink.g, CombatUITheme.Ink.b, 0.7f));
            Image vignette = AddImage(Stretch(Node("Vineta", root)), k.Vignette, new Color(0.32f, 0.02f, 0.08f, 0.9f));
            var parts = FramedPanel(root, new Vector2(640f, 652f), Vector2.zero, "TIEMPO FUERA", 54f, -78f,
                new Color(0.9f, 0.16f, 0.22f, 0.3f), CombatUITheme.GoldLight, CombatUITheme.Gold);
            Button resume = MenuButton(parts.panel, "Btn_Continuar", "CONTINUAR", new Vector2(0.5f, 1f), new Vector2(0f, -226f), new Vector2(520f, 92f), 38f, true);
            Button options = MenuButton(parts.panel, "Btn_Opciones", "OPCIONES", new Vector2(0.5f, 1f), new Vector2(0f, -332f), new Vector2(520f, 92f), 38f, false);
            Button restart = MenuButton(parts.panel, "Btn_Reiniciar", "REINICIAR", new Vector2(0.5f, 1f), new Vector2(0f, -438f), new Vector2(520f, 92f), 38f, false);
            Button menu = MenuButton(parts.panel, "Btn_Menu", "MENÚ PRINCIPAL", new Vector2(0.5f, 1f), new Vector2(0f, -544f), new Vector2(520f, 92f), 32f, false);
            Image fade = Fade(root);

            var screen = root.gameObject.AddComponent<MenuScreen>();
            Set(screen, "veil", veil);
            Set(screen, "ambience", vignette);
            Set(screen, "panel", parts.panel);
            Set(screen, "title", parts.title);
            SetArray(screen, "ornaments", new Object[] { parts.divider, parts.gem });
            SetArray(screen, "items", new Object[] { resume.transform, options.transform, restart.transform, menu.transform });
            Set(screen, "fade", fade);
            OnClick(resume, screen.Resume);
            OnClick(options, screen.OpenOptions);
            OnClick(restart, screen.Restart);
            OnClick(menu, screen.GoToMenu);
            return root;
        }

        private static RectTransform BuildEndMenu(bool victory)
        {
            Kit k = _kit;
            RectTransform root = Stretch(Node(victory ? "MenuVictoria" : "MenuDerrota", null));
            OwnCanvas(root.gameObject, EndOrder);
            root.gameObject.AddComponent<CanvasGroup>();
            Image veil = Veil(root, victory ? new Color(0.05f, 0.03f, 0.02f, 0.72f) : new Color(0.05f, 0.0f, 0.02f, 0.78f));
            Image vignette = AddImage(Stretch(Node("Vineta", root)), k.Vignette,
                victory ? new Color(0.62f, 0.44f, 0.1f, 0.85f) : new Color(0.62f, 0.03f, 0.09f, 1f));
            Color glow = victory ? new Color(1f, 0.74f, 0.28f, 0.42f) : new Color(0.95f, 0.14f, 0.2f, 0.48f);
            Color top = victory ? CombatUITheme.GoldLight : new Color(1f, 0.58f, 0.52f, 1f);
            Color bottom = victory ? CombatUITheme.Gold : new Color(0.86f, 0.17f, 0.22f, 1f);
            var parts = FramedPanel(root, new Vector2(700f, 500f), new Vector2(0f, 10f), victory ? "¡HAS GANADO!" : "HAS PERDIDO", 66f, -128f, glow, top, bottom);

            // Medallón sobre el marco: calavera en la derrota, estrella en la victoria.
            RectTransform emblem = Place(Node("Emblema", parts.panel), new Vector2(0.5f, 1f), new Vector2(0f, 4f), new Vector2(132f, 132f));
            AddRaw(Stretch(Node("Borde", emblem), -6f), k.Disc, victory ? CombatUITheme.Gold : CombatUITheme.GoldDark);
            AddRaw(Stretch(Node("Medallon", emblem)), k.Disc, CombatUITheme.Plate);
            Texture2D iconTexture = victory ? k.Star : k.Skull;
            if (iconTexture != null)
            {
                var icon = Place(Node("Icono", emblem), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f)).gameObject.AddComponent<RawImage>();
                icon.texture = iconTexture;
                icon.color = victory ? CombatUITheme.GoldLight : CombatUITheme.Salmon;
                icon.raycastTarget = false;
            }

            Button restart = MenuButton(parts.panel, "Btn_Reiniciar", "REINICIAR", new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(520f, 92f), 38f, true);
            Button menu = MenuButton(parts.panel, "Btn_Menu", "MENÚ PRINCIPAL", new Vector2(0.5f, 1f), new Vector2(0f, -396f), new Vector2(520f, 92f), 32f, false);
            var items = new List<Object> { restart.transform, menu.transform };
            if (k.Qr != null)
                items.Add(Framed(root, "QR", k.Qr, Vector2.zero, new Vector2(44f, 44f), new Vector2(260f, 260f), Vector2.zero));
            Image fade = Fade(root);

            var screen = root.gameObject.AddComponent<MenuScreen>();
            Set(screen, "veil", veil);
            Set(screen, "ambience", vignette);
            Set(screen, "panel", parts.panel);
            Set(screen, "title", parts.title);
            SetArray(screen, "ornaments", new Object[] { emblem, parts.divider, parts.gem });
            SetArray(screen, "items", items);
            Set(screen, "fade", fade);
            SetFloat(screen, "panelSeconds", 0.7f);
            SetFloat(screen, "titleSpacingFrom", 44f);
            SetFloat(screen, "titleSeconds", 0.9f);
            SetFloat(screen, "itemsDelay", 0.4f);
            // Derrota: la viñeta late como un pulso; victoria: respira despacio.
            SetFloat(screen, "ambiencePeriod", victory ? 3.2f : 1.6f);
            SetFloat(screen, "ambienceMin", victory ? 0.6f : 0.5f);
            OnClick(restart, screen.Restart);
            OnClick(menu, screen.GoToMenu);
            return root;
        }

        /// <summary>Contador de FPS: canvas propio por encima de todo (sin raycaster, nunca bloquea clics), en unidades 1600 × 900.</summary>
        private static RectTransform BuildCounter()
        {
            Kit k = _kit;
            RectTransform root = Node("ContadorFPS", null);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var so = new SerializedObject(canvas);
            so.FindProperty("m_SortingOrder").intValue = CounterOrder;
            so.ApplyModifiedPropertiesWithoutUndo();
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            RectTransform plate = Place(Node("Placa", root), new Vector2(0f, 1f), new Vector2(12f, -10f), new Vector2(214f, 64f), new Vector2(0f, 1f));
            AddImage(plate, k.PlateDark, new Color(1f, 1f, 1f, 0.92f), sliced: true, pixelsPerUnit: 2f);
            plate.gameObject.AddComponent<CombatLabelObstacle>();
            TextMeshProUGUI value = AddText(Place(Node("Valor", plate), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(84f, 54f), new Vector2(0f, 0.5f)),
                "60", k.CinzelBlack, k.BlackInk, 40f, new Color(0.23f, 0.9f, 0.7f, 1f), TextAlignmentOptions.MidlineRight);
            TextMeshProUGUI unit = AddText(Place(Node("Unidad", plate), new Vector2(0f, 1f), new Vector2(104f, -7f), new Vector2(104f, 20f), new Vector2(0f, 1f)),
                "FPS", k.AlegreyaBold, null, 17f, new Color(0.23f, 0.9f, 0.7f, 1f), TextAlignmentOptions.TopLeft);
            TextMeshProUGUI detail = AddText(Place(Node("Detalle", plate), new Vector2(0f, 1f), new Vector2(104f, -26f), new Vector2(108f, 36f), new Vector2(0f, 1f)),
                "16,7 ms\n1920 × 1080", k.AlegreyaRegular, null, 15f, CombatUITheme.Muted, TextAlignmentOptions.TopLeft);
            detail.lineSpacing = -18f;
            var counter = root.gameObject.AddComponent<FpsCounter>();
            Set(counter, "panel", plate.gameObject);
            Set(counter, "valueLabel", value);
            Set(counter, "unitLabel", unit);
            Set(counter, "detailLabel", detail);
            return root;
        }

        /// <summary>El registro de combate (arriba a la izquierda) baja mientras se ve el contador de FPS.</summary>
        private static bool AddLogClearance()
        {
            if (!File.Exists(LogPrefabPath)) return false;
            GameObject root = PrefabUtility.LoadPrefabContents(LogPrefabPath);
            try
            {
                if (root.GetComponent<FpsCounterClearance>() != null) return false;
                var clearance = root.AddComponent<FpsCounterClearance>();
                SetFloat(clearance, "offset", LogClearance);
                PrefabUtility.SaveAsPrefabAsset(root, LogPrefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------- escenas
        private static void ExpandScaler(Canvas canvas, Vector2 reference)
        {
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = reference;
            // Expand: igual que antes en 16:9; en ultrawide la UI escala con el alto y gana ancho, sin recortarse.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            EditorUtility.SetDirty(scaler);
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == name) return root;
            return null;
        }

        private static GameObject Replace(Transform parent, string name, string prefabName, bool active)
        {
            Transform old = parent.Find(name);
            int index = old != null ? old.GetSiblingIndex() : parent.childCount;
            GameObject instance = Nest(prefabName, parent, name);
            instance.transform.SetSiblingIndex(Mathf.Min(index, parent.childCount - 1));
            instance.SetActive(active);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            return instance;
        }

        private static int InstallInMenuScene(Kit kit, bool force)
        {
            _kit = kit;
            if (!File.Exists(MenuScenePath)) return 0;
            Scene scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            GameObject canvasObject = FindRoot(scene, "Canvas");
            Canvas canvas = canvasObject != null ? canvasObject.GetComponent<Canvas>() : null;
            if (canvas == null)
            {
                Debug.LogWarning("[Menús] Flujo de Pantallas no tiene el canvas \"Canvas\".");
                return 0;
            }
            int changes = 0;
            ExpandScaler(canvas, new Vector2(1920f, 1080f));
            changes++;

            Transform mainMenu = canvas.transform.Find("MainMenu");
            bool installed = mainMenu != null && mainMenu.GetComponent<MenuScreen>() != null;
            if (!installed || force)
            {
                mainMenu = Replace(canvas.transform, "MainMenu", "MenuPrincipal", true).transform;
                changes++;
            }
            Transform options = canvas.transform.Find("Opciones");
            if (options == null || options.GetComponent<OptionsPanel>() == null || force)
            {
                options = Replace(canvas.transform, "Opciones", "Opciones", false).transform;
                options.SetAsLastSibling();
                changes++;
            }
            // El panel de Ajustes vacío lo sustituye Opciones.
            Transform oldSettings = canvas.transform.Find("AjustesPanel");
            if (oldSettings != null)
            {
                Object.DestroyImmediate(oldSettings.gameObject);
                changes++;
            }
            // La selección de personajes no se vuelve a mostrar: se queda apagada y sin ningún botón que lleve a ella.
            Transform selection = canvas.transform.Find("CharacterSelectMenu");
            if (selection != null && selection.gameObject.activeSelf)
            {
                selection.gameObject.SetActive(false);
                changes++;
            }
            // El fondo 3D cubre hasta ~1,9:1: en ultrawide su cámara se acerca en vez de enseñar los bordes.
            GameObject backdrop = FindRoot(scene, "Fondo_Belmont");
            Transform backdropCamera = backdrop != null ? backdrop.transform.Find("Cam_Fondo") : null;
            if (backdropCamera != null && backdropCamera.GetComponent<BackdropAspectFit>() == null)
            {
                backdropCamera.gameObject.AddComponent<BackdropAspectFit>();
                changes++;
            }
            // En el menú principal Escape solo cierra Opciones.
            changes += InstallEscapeKey(canvas.gameObject, null, options.GetComponent<OptionsPanel>(), new MenuScreen[0]);
            var manager = Object.FindAnyObjectByType<MainMenuManager>(FindObjectsInactive.Include);
            if (manager != null)
            {
                Set(manager, "mainMenuPanel", mainMenu.gameObject);
                Set(manager, "ajustesPanel", options.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return changes;
        }

        private static int InstallInMesaAuto(Kit kit, bool force)
        {
            _kit = kit;
            if (!File.Exists(MesaScenePath)) return 0;
            Scene scene = EditorSceneManager.OpenScene(MesaScenePath, OpenSceneMode.Single);
            GameObject uiObject = FindRoot(scene, "UI");
            Canvas ui = uiObject != null ? uiObject.GetComponent<Canvas>() : null;
            if (ui == null)
            {
                Debug.LogWarning("[Menús] MesaAuto no tiene el canvas \"UI\".");
                return 0;
            }
            int changes = 0;
            ExpandScaler(ui, new Vector2(1920f, 1080f));
            changes++;

            MenuScreen pause = InstallMenu(ui.transform, "PauseMenu", "MenuPausa", force, ref changes);
            MenuScreen defeat = InstallMenu(ui.transform, "DefeatMenu", "MenuDerrota", force, ref changes);
            MenuScreen victory = InstallMenu(ui.transform, "VictoryMenu", "MenuVictoria", force, ref changes);
            // El menú principal va encima de la mesa (03-12-2026): la isla gira de fondo tras una cortina gris.
            Transform existingMain = ui.transform.Find("MainMenu");
            bool mainMenuIsNew = force || existingMain == null || existingMain.GetComponent<MenuScreen>() == null;
            MenuScreen mainMenu = InstallMenu(ui.transform, "MainMenu", "MenuPrincipal", force, ref changes);
            if (mainMenuIsNew) DressMainMenuOverTable(mainMenu);
            Transform options = ui.transform.Find("Opciones");
            if (options == null || options.GetComponent<OptionsPanel>() == null || force)
            {
                options = Replace(ui.transform, "Opciones", "Opciones", false).transform;
                options.SetAsLastSibling();
                changes++;
            }

            var defeatUi = Object.FindAnyObjectByType<DefeatScreenUI>(FindObjectsInactive.Include);
            if (defeatUi != null) Set(defeatUi, "defeatScreen", defeat.gameObject);
            var victoryUi = Object.FindAnyObjectByType<VictoryScreenUI>(FindObjectsInactive.Include);
            if (victoryUi != null) Set(victoryUi, "victoryScreen", victory.gameObject);

            // La pausa se abre y se cierra con Escape (pedido del 25-11-2026): el botón de pausa sobra.
            Transform pauseButton = ui.transform.Find("Pause_Btn");
            if (pauseButton != null)
            {
                Object.DestroyImmediate(pauseButton.gameObject);
                changes++;
            }
            // Con el menú principal abierto Escape no pausa (solo cierra Opciones).
            changes += InstallEscapeKey(ui.gameObject, pause, options.GetComponent<OptionsPanel>(), new[] { defeat, victory, mainMenu });
            changes += InstallMainMenuIntro(scene, ui, mainMenu);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return changes;
        }

        /// <summary>
        /// La instancia de <c>MenuPrincipal</c> recién puesta en MesaAuto: canvas propio, la viñeta pasa a una cortina gris
        /// uniforme que recibe el clic (nada de la mesa responde detrás) y un cierre más lento. Solo al crearla: después se
        /// edita en el Inspector.
        /// </summary>
        private static void DressMainMenuOverTable(MenuScreen menu)
        {
            OwnCanvas(menu.gameObject, MainMenuOrder);
            Transform veilObject = menu.transform.Find("Velo_Darken");
            Image veil = veilObject != null ? veilObject.GetComponent<Image>() : null;
            if (veil != null)
            {
                veil.sprite = null;
                veil.color = TableMenuCurtain;
                veil.raycastTarget = true;
                Touch(veil);
            }
            SetFloat(menu, "closeSeconds", TableMenuCloseSeconds);
        }

        /// <summary>
        /// Los <c>CanvasGroup</c> del HUD (CombatUI, el contador y READY) y el objeto <c>MenuInicial</c> con
        /// <see cref="MainMenuIntro"/>. Crea lo que falte y rellena los enlaces vacíos; los que ya tienen algo se respetan.
        /// </summary>
        private static int InstallMainMenuIntro(Scene scene, Canvas ui, MenuScreen mainMenu)
        {
            int changes = 0;
            var hud = new List<Object>();
            GameObject combatUi = FindRoot(scene, "CombatUI");
            Transform[] parts = { combatUi != null ? combatUi.transform : null, ui.transform.Find("Contador"), ui.transform.Find("ReadyButton") };
            foreach (Transform part in parts)
            {
                if (part == null) continue;
                CanvasGroup group = part.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    group = part.gameObject.AddComponent<CanvasGroup>();
                    changes++;
                }
                hud.Add(group);
            }

            GameObject host = FindRoot(scene, "MenuInicial");
            if (host == null)
            {
                host = new GameObject("MenuInicial");
                if (host.scene != scene) SceneManager.MoveGameObjectToScene(host, scene);
                changes++;
            }
            MainMenuIntro intro = host.GetComponent<MainMenuIntro>();
            if (intro == null)
            {
                intro = host.AddComponent<MainMenuIntro>();
                changes++;
            }
            GameObject cameraObject = FindRoot(scene, "Main Camera");
            SetIfEmpty(intro, "menu", mainMenu);
            SetIfEmpty(intro, "controller", Object.FindAnyObjectByType<CombatController>(FindObjectsInactive.Include));
            SetIfEmpty(intro, "table", Object.FindAnyObjectByType<TableInteractionController>(FindObjectsInactive.Include));
            SetIfEmpty(intro, "targetCamera", cameraObject != null ? cameraObject.GetComponent<Camera>() : null);
            var so = new SerializedObject(intro);
            if (so.FindProperty("hud").arraySize == 0) SetArray(intro, "hud", hud);
            return changes;
        }

        private static void SetIfEmpty(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null) throw new InvalidDataException($"{target.GetType().Name} no tiene el campo {property}");
            if (p.objectReferenceValue != null || value == null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static MenuScreen InstallMenu(Transform parent, string name, string prefabName, bool force, ref int changes)
        {
            Transform existing = parent.Find(name);
            if (!force && existing != null && existing.GetComponent<MenuScreen>() != null) return existing.GetComponent<MenuScreen>();
            changes++;
            return Replace(parent, name, prefabName, false).GetComponent<MenuScreen>();
        }

        /// <summary>La tecla Escape de la escena (en su canvas, que siempre está activo), con sus enlaces al día.</summary>
        private static int InstallEscapeKey(GameObject host, MenuScreen pause, OptionsPanel options, MenuScreen[] blockers)
        {
            int changes = 0;
            var key = host.GetComponent<MenuEscapeKey>();
            if (key == null)
            {
                key = host.AddComponent<MenuEscapeKey>();
                changes++;
            }
            Set(key, "pauseMenu", pause);
            Set(key, "options", options);
            SetArray(key, "blockers", blockers);
            return changes;
        }
    }
}
