using System.Collections.Generic;
using System.IO;
using DescensoCartas3D.Combat;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Punto de entrada de la identidad visual (Castlevania: Belmont's Curse sobre la arena teal del primer nivel).
    ///
    /// Desde la cuarta pasada el estilo NO se "aplica" encima de la escena: vive en prefabs, materiales y texturas que
    /// se editan en el Inspector. Este menú sólo crea lo que falte y lo coloca; nunca vuelve a pintar algo que ya
    /// exista, así que tus cambios se conservan.
    ///
    /// Tools → Descenso al Infierno → Estilo Belmont → Aplicar a MesaAuto:
    ///  1. prefabs de la UI de combate (UIPrefabBuilder) y sus instancias bajo el canvas CombatUI;
    ///  2. efectos: materiales de paleta, prefabs de partículas y catálogo (VfxBuilder);
    ///  3. entorno: texturas pintadas, mallas, materiales, piezas y el prefab Entorno_Abismo (EntornoBuilder), más el
    ///     cielo, el contorno de tinta y el posproceso de la cámara.
    /// Para rehacer algo desde el código hay menús "Regenerar" aparte en Entorno, VFX y Arte.
    /// El menú principal (Flujo de Pantallas) conserva su fondo propio y se viste con "Aplicar al menú".
    /// </summary>
    public static class BelmontStyleBuilder
    {
        public const string MesaScenePath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private const string VfxScenePath = "Assets/DescensoCartas3D/Scenes/VFX_Sample.unity";
        private const string MenuScenePath = "Assets/DescensoCartas3D/Scenes/Flujo de Pantallas.unity";
        private const string LayerName = "Fondo";
        private const string BackdropName = "Fondo_Belmont";
        private const string MaterialFolder = "Assets/DescensoCartas3D/Materials/VFX";
        private const string SpriteFolder = "Assets/DescensoCartas3D/Resources/UI/Belmont";
        private const string TmpFolder = "Assets/DescensoCartas3D/Resources/Fonts/TMP";
        private static readonly Vector3 MenuBackdropOrigin = new Vector3(0f, -400f, 200f);

        private static readonly Color FireBase = new Color(0.96f, 0.44f, 0.12f);
        private static readonly Color FireBody = new Color(1f, 0.84f, 0.36f);
        private static readonly Color FireCore = new Color(1f, 0.97f, 0.84f);

        // ------------------------------------------------------------------- menus
        [MenuItem("Tools/Descenso al Infierno/Estilo Belmont/Aplicar todo (MesaAuto + menú)")]
        public static void ApplyAll()
        {
            ApplyToMesaAuto();
            ApplyToMenu();
            Debug.Log("[Belmont] MesaAuto y Flujo de Pantallas al día.");
        }

        [MenuItem("Tools/Descenso al Infierno/Estilo Belmont/Aplicar a MesaAuto")]
        public static void ApplyToMesaAuto()
        {
            // Sólo crea lo que falte y lo coloca: prefabs, materiales y texturas que ya existan no se tocan.
            UIPrefabBuilder.BuildForMesaAuto();
            VfxBuilder.Construir(false);
            EntornoBuilder.Construir(false);
            EntornoBuilder.InstalarEnMesaAuto();
            Debug.Log("[Belmont] MesaAuto al día: UI en prefabs, efectos del catálogo y entorno Entorno_Abismo.");
        }

        [MenuItem("Tools/Descenso al Infierno/Estilo Belmont/Aplicar al menú (Flujo de Pantallas)")]
        public static void ApplyToMenu()
        {
            int layer = EnsureLayer();
            ExportThemeSprites();
            CreateTmpFonts();
            Scene scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            BuildBackdrop(scene, MenuBackdropOrigin, layer, false);
            Camera main = Camera.main;
            if (main != null)
            {
                main.clearFlags = CameraClearFlags.Depth;
                main.cullingMask &= ~(1 << layer);
            }
            // The lava photograph gives way to the painted sky; a translucent ink veil keeps the menu legible.
            foreach (Image image in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (image.sprite == null || image.sprite.texture == null) continue;
                if (image.sprite.texture.name != "FondoInfernalBienCabron") continue;
                image.sprite = null;
                image.color = new Color(0.03f, 0.01f, 0.025f, 0.42f);
            }
            // The pixel-art lava GIF belonged to the old identity: switched off (not deleted) so the smoke shows through.
            foreach (UISpriteAnimation animation in Object.FindObjectsByType<UISpriteAnimation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (animation.gameObject.activeSelf) animation.gameObject.SetActive(false);
            }
            SkinSceneUi(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Belmont] Menú vestido con el fondo de Belmont y la UI gótica.");
        }

        [MenuItem("Tools/Descenso al Infierno/Estilo Belmont/Exportar placas y fuentes TMP")]
        public static void ExportAssetsOnly()
        {
            ExportThemeSprites();
            CreateTmpFonts();
        }

        // ------------------------------------------------------------------- layer
        public static int EnsureLayer()
        {
            int existing = LayerMask.NameToLayer(LayerName);
            if (existing >= 0) return existing;
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) throw new InvalidDataException("No se pudo abrir TagManager.asset");
            var manager = new SerializedObject(assets[0]);
            SerializedProperty layers = manager.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                SerializedProperty element = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(element.stringValue)) continue;
                element.stringValue = LayerName;
                manager.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                return i;
            }
            throw new InvalidDataException("No hay capas libres para '" + LayerName + "'");
        }

        /// <summary>Copy the approved red-smoke station from VFX_Sample into <paramref name="scene"/> and complete it (frontal menus only).</summary>
        private static GameObject BuildBackdrop(Scene scene, Vector3 origin, int layer, bool withFlames)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == BackdropName) Object.DestroyImmediate(root);

            Scene vfx = EditorSceneManager.OpenScene(VfxScenePath, OpenSceneMode.Additive);
            GameObject station = null;
            foreach (GameObject root in vfx.GetRootGameObjects())
                if (root.name == "VFX_1_HumoRojo") station = root;
            if (station == null)
            {
                EditorSceneManager.CloseScene(vfx, true);
                throw new InvalidDataException("VFX_Sample no tiene la estación VFX_1_HumoRojo");
            }
            GameObject backdrop = Object.Instantiate(station);
            backdrop.name = BackdropName;
            SceneManager.MoveGameObjectToScene(backdrop, scene);
            EditorSceneManager.CloseScene(vfx, true);

            backdrop.transform.position = origin;
            backdrop.transform.rotation = Quaternion.identity;
            // Drop the prototypes that the station keeps switched off.
            var trash = new List<GameObject>();
            foreach (Transform child in backdrop.transform)
                if (!child.gameObject.activeSelf) trash.Add(child.gameObject);
            foreach (GameObject item in trash) Object.DestroyImmediate(item);

            Camera camera = backdrop.GetComponentInChildren<Camera>(true);
            if (camera == null) throw new InvalidDataException("La estación copiada no tiene cámara");
            camera.gameObject.name = "Cam_Fondo";
            camera.gameObject.tag = "Untagged";
            // The sample scene saves its station cameras switched off (the selector enables one at a time).
            camera.gameObject.SetActive(true);
            camera.enabled = true;
            camera.targetDisplay = 0;
            camera.depth = -10f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.613f, 0.092f, 0.266f, 1f);
            camera.cullingMask = 1 << layer;
            camera.fieldOfView = 36f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 120f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            AudioListener listener = camera.GetComponent<AudioListener>();
            if (listener != null) Object.DestroyImmediate(listener);

            Transform parent = backdrop.transform;
            AddSilhouette(parent, "Catedral", "M_VFX_Catedral", new Vector3(10.2f, -1.3f, 30f), new Vector2(13f, 13f), 2995);
            AddSilhouette(parent, "Luna", "M_VFX_Luna", new Vector3(3.6f, 6.4f, 52f), new Vector2(12f, 12f), 2985);
            if (withFlames)
            {
                AddBottomFire(parent);
                AddEmbers(parent);
            }
            SetLayerRecursively(backdrop, layer);
            return backdrop;
        }

        private static void AddSilhouette(Transform parent, string name, string materialName, Vector3 localPosition, Vector2 size, int queue)
        {
            Material material = LoadMaterial(materialName);
            if (material == null) return;
            material.renderQueue = queue;
            EditorUtility.SetDirty(material);
            GameObject quad = CreateQuad(name, parent, localPosition, size, material);
            quad.transform.localRotation = Quaternion.identity;
        }

        /// <summary>A row of flat golden flames peeking over the bottom edge of the backdrop camera.</summary>
        private static void AddBottomFire(Transform parent)
        {
            Shader fire = Shader.Find("Descenso/VFX/FuegoPlano");
            if (fire == null)
            {
                Debug.LogWarning("[Belmont] Falta el shader Descenso/VFX/FuegoPlano; sin llamas de fondo.");
                return;
            }
            Material gold = EnsureFireMaterial("M_VFX_Fuego_Dorado", fire, FireBase, FireBody, FireCore);
            Material deep = EnsureFireMaterial("M_VFX_Fuego_Dorado_Fondo", fire, new Color(0.70f, 0.22f, 0.08f), new Color(0.95f, 0.55f, 0.18f), new Color(1f, 0.86f, 0.5f));
            deep.SetFloat("_Opacity", 0.9f);
            EditorUtility.SetDirty(deep);

            var holder = new GameObject("Llamas_Abajo");
            holder.transform.SetParent(parent, false);
            // Camera at z = −12, FOV 36°: at z = 9 the frame spans ±6.8 in height and ±12.1 in width.
            float[] xs = { -12.4f, -9.6f, -6.9f, -4.1f, -1.4f, 1.6f, 4.3f, 7.2f, 9.8f, 12.3f };
            float[] heights = { 4.4f, 2.9f, 3.5f, 2.6f, 3.1f, 2.5f, 3.7f, 2.7f, 3.3f, 4.2f };
            float[] widths = { 3.2f, 2.2f, 2.6f, 2.0f, 2.3f, 1.9f, 2.7f, 2.1f, 2.5f, 3.1f };
            for (int i = 0; i < xs.Length; i++)
            {
                bool back = (i & 1) == 1;
                GameObject flame = CreateQuad("Llama_" + i, holder.transform, new Vector3(xs[i], -7.8f + heights[i] * 0.5f, back ? 9.6f : 9.0f),
                    new Vector2(widths[i], heights[i]), back ? deep : gold);
                var block = new MaterialPropertyBlock();
                block.SetFloat("_Seed", i * 1.37f);
                flame.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }
            // Warm light bleeding up from the fire: the soft additive glow of the sample scene, tinted orange.
            Material glowSource = LoadMaterial("M_VFX_Resplandor");
            if (glowSource != null)
            {
                Material glow = EnsureMaterialCopy("M_VFX_Resplandor_Fuego", glowSource);
                glow.SetColor("_Color", new Color(1f, 0.45f, 0.12f, 1f));
                glow.SetFloat("_Intensity", 0.45f);
                glow.SetFloat("_Power", 1.6f);
                glow.SetFloat("_Flicker", 0.25f);
                EditorUtility.SetDirty(glow);
                CreateQuad("Resplandor_Fuego", holder.transform, new Vector3(0f, -6.2f, 9.8f), new Vector2(34f, 7f), glow);
            }
        }

        /// <summary>Orange embers drifting up over the fire (the sample scene's particle sheet in warm colours).</summary>
        private static void AddEmbers(Transform parent)
        {
            Material source = LoadMaterial("M_VFX_Motas");
            if (source == null) return;
            Material embers = EnsureMaterialCopy("M_VFX_Brasas", source);
            embers.SetColor("_Color", new Color(1f, 0.62f, 0.22f, 1f));
            embers.SetVector("_Cells", new Vector4(14f, 5f, 0f, 0f));
            embers.SetFloat("_Speed", 0.09f);
            embers.SetFloat("_Drift", 0.03f);
            embers.SetFloat("_Size", 0.035f);
            embers.SetFloat("_Density", 0.4f);
            embers.SetFloat("_Intensity", 1.2f);
            embers.SetFloat("_Fall", 0f);
            EditorUtility.SetDirty(embers);
            CreateQuad("Brasas", parent, new Vector3(0f, -2.5f, 8.5f), new Vector2(28f, 10f), embers);
        }

        private static Material EnsureFireMaterial(string name, Shader shader, Color baseColor, Color body, Color core)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetColor("_ColorBase", baseColor);
            material.SetColor("_ColorBody", body);
            material.SetColor("_ColorCore", core);
            material.SetColor("_ColorEdge", new Color(0.45f, 0.08f, 0.06f));
            material.SetFloat("_EdgeWidth", 0f);
            material.SetFloat("_Width", 0.34f);
            material.SetFloat("_Taper", 0.8f);
            material.SetFloat("_Speed", 0.85f);
            material.SetFloat("_Scale", 3f);
            material.SetFloat("_Distort", 0.5f);
            material.SetFloat("_Sway", 0.05f);
            material.SetFloat("_Tongues", 1f);
            material.renderQueue = 3050;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material EnsureMaterialCopy(string name, Material source)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        private static Material LoadMaterial(string name)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");
            if (material == null) Debug.LogWarning($"[Belmont] Falta el material {name}.");
            return material;
        }

        private static GameObject CreateQuad(string name, Transform parent, Vector3 localPosition, Vector2 size, Material material)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Collider collider = quad.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPosition;
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return quad;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            root.layer = layer;
            foreach (Transform child in root.transform) SetLayerRecursively(child.gameObject, layer);
        }

        // ------------------------------------------------------------------ sprites
        /// <summary>Write the runtime-painted plates to PNG so prefabs and authored UI can reference them.</summary>
        public static void ExportThemeSprites()
        {
            Directory.CreateDirectory(SpriteFolder);
            foreach (PlateStyle style in System.Enum.GetValues(typeof(PlateStyle)))
                ExportSprite(CombatUITheme.PlateSprite(style), $"{SpriteFolder}/Plate_{style}.png", new Vector4(30f, 30f, 30f, 30f));
            ExportSprite(CombatUITheme.Diamond, $"{SpriteFolder}/Diamond.png", Vector4.zero);
            ExportSprite(CombatUITheme.Divider, $"{SpriteFolder}/Divider.png", new Vector4(40f, 0f, 40f, 0f));
            ExportSprite(CombatUITheme.Round, $"{SpriteFolder}/Round.png", new Vector4(20f, 20f, 20f, 20f));
            AssetDatabase.Refresh();
        }

        private static void ExportSprite(Sprite sprite, string path, Vector4 border)
        {
            if (sprite == null || sprite.texture == null) return;
            Texture2D source = sprite.texture;
            // Runtime textures are not readable through the asset pipeline; blit a readable copy.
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
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        private static Sprite LoadThemeSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/{name}.png");

        // -------------------------------------------------------------------- fonts
        /// <summary>TextMesh Pro font assets for the authored menus (dynamic atlases, built from the OFL TTFs).</summary>
        public static void CreateTmpFonts()
        {
            Directory.CreateDirectory(TmpFolder);
            CreateTmpFont("CinzelDecorative-Bold");
            CreateTmpFont("CinzelDecorative-Black");
            CreateTmpFont("Almendra-Regular");
            CreateTmpFont("Almendra-Bold");
            CreateTmpFont("AlegreyaSans-Regular");
            CreateTmpFont("AlegreyaSans-Bold");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static TMP_FontAsset CreateTmpFont(string fontName)
        {
            string path = $"{TmpFolder}/{fontName} SDF.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;
            Font font = AssetDatabase.LoadAssetAtPath<Font>($"Assets/DescensoCartas3D/Resources/Fonts/{fontName}.ttf");
            if (font == null)
            {
                Debug.LogWarning($"[Belmont] Falta la fuente {fontName}.ttf; sin fuente TMP.");
                return null;
            }
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            if (asset == null)
            {
                Debug.LogWarning($"[Belmont] TMP no pudo crear la fuente {fontName}.");
                return null;
            }
            asset.name = fontName + " SDF";
            AssetDatabase.CreateAsset(asset, path);
            if (asset.atlasTextures != null && asset.atlasTextures.Length > 0 && asset.atlasTextures[0] != null)
            {
                asset.atlasTextures[0].name = fontName + " Atlas";
                AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            }
            if (asset.material != null)
            {
                asset.material.name = fontName + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static TMP_FontAsset LoadTmpFont(string fontName) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{TmpFolder}/{fontName} SDF.asset");

        // --------------------------------------------------------------- scene skin
        /// <summary>
        /// Dress the UI authored in the scene: dark gothic plates on panels, crimson plates on buttons, serif fonts
        /// and ivory text. Dim overlays, bars, sprites and icons are left alone.
        /// </summary>
        private static void SkinSceneUi(Scene scene)
        {
            Sprite dark = LoadThemeSprite("Plate_Dark");
            Sprite crimson = LoadThemeSprite("Plate_Crimson");
            Sprite slate = LoadThemeSprite("Plate_Slate");
            Sprite inset = LoadThemeSprite("Plate_Inset");
            Font title = AssetDatabase.LoadAssetAtPath<Font>("Assets/DescensoCartas3D/Resources/Fonts/CinzelDecorative-Bold.ttf");
            Font body = AssetDatabase.LoadAssetAtPath<Font>("Assets/DescensoCartas3D/Resources/Fonts/AlegreyaSans-Regular.ttf");
            TMP_FontAsset tmpTitle = LoadTmpFont("CinzelDecorative-Bold");
            TMP_FontAsset tmpBody = LoadTmpFont("AlegreyaSans-Regular");
            if (dark == null)
            {
                Debug.LogWarning("[Belmont] No se exportaron las placas; la UI de escena conserva sus colores.");
                return;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == BackdropName) continue;
                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                {
                    RectTransform canvasRect = (RectTransform)canvas.transform;
                    // Los menús rediseñados (MenusInstaller) ya tienen su aspecto: no se vuelven a vestir.
                    foreach (Image image in canvas.GetComponentsInChildren<Image>(true))
                        if (!IsRedesignedMenu(image)) SkinImage(image, canvasRect, dark, crimson, slate, inset);
                    foreach (Text text in canvas.GetComponentsInChildren<Text>(true))
                        if (!IsRedesignedMenu(text)) SkinText(text, title, body);
                    foreach (TMP_Text text in canvas.GetComponentsInChildren<TMP_Text>(true))
                        if (!IsRedesignedMenu(text)) SkinTmpText(text, tmpTitle, tmpBody);
                }
            }
        }

        private static bool IsRedesignedMenu(Component component)
        {
            return component.GetComponentInParent<DescensoCartas3D.Menus.MenuScreen>(true) != null
                   || component.GetComponentInParent<DescensoCartas3D.Menus.MenuButtonFx>(true) != null
                   || component.GetComponentInParent<DescensoCartas3D.Menus.FpsCounter>(true) != null;
        }

        private static readonly string[] SkipNames = { "Fill", "Ghost", "Flash", "Darken", "Darkener", "TopAccent", "Timer", "HealthBar", "Slat", "Border", "Icon", "Image" };
        private static readonly string[] SecondaryButtonNames = { "Return", "Exit", "GoBack", "Cancel", "Back", "Regresar" };

        private static bool IsBuiltinSprite(Sprite sprite)
        {
            if (sprite == null) return true;
            string path = AssetDatabase.GetAssetPath(sprite);
            return string.IsNullOrEmpty(path) || path.StartsWith("Resources/unity_builtin");
        }

        private static void SkinImage(Image image, RectTransform canvasRect, Sprite dark, Sprite crimson, Sprite slate, Sprite inset)
        {
            // Authored art (card faces, icons, QR) keeps its sprite; plain fills and Unity's default UI sprites get plates.
            if (image == null || !IsBuiltinSprite(image.sprite)) return;
            string name = image.gameObject.name;
            foreach (string skip in SkipNames)
                if (name.Contains(skip)) return;
            RectTransform rect = image.rectTransform;
            Vector2 size = rect.rect.size;
            bool huge = size.x > canvasRect.rect.width * 0.7f && size.y > canvasRect.rect.height * 0.7f;
            Button button = image.GetComponent<Button>();
            if (button != null)
            {
                bool secondary = false;
                foreach (string candidate in SecondaryButtonNames)
                    if (name.Contains(candidate)) secondary = true;
                image.sprite = secondary ? slate : crimson;
                image.type = Image.Type.Sliced;
                image.color = Color.white;
                button.targetGraphic = image;
                ColorBlock colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.18f, 1.12f, 1f, 1f);
                colors.pressedColor = new Color(0.78f, 0.74f, 0.74f, 1f);
                colors.selectedColor = Color.white;
                colors.disabledColor = new Color(0.55f, 0.52f, 0.52f, 0.7f);
                button.colors = colors;
                DisableOutline(image.gameObject);
                return;
            }
            Color color = image.color;
            float brightness = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            if (huge)
            {
                // Full-screen dims keep their job but take the ink-crimson tone of the theme.
                if (brightness < 0.25f) image.color = new Color(0.03f, 0.01f, 0.025f, color.a);
                return;
            }
            if (color.a < 0.5f || brightness > 0.45f) return;
            bool small = size.x < 140f && size.y < 60f;
            image.sprite = small ? inset : dark;
            image.type = Image.Type.Sliced;
            image.color = new Color(1f, 1f, 1f, Mathf.Max(color.a, 0.92f));
            DisableOutline(image.gameObject);
        }

        private static void DisableOutline(GameObject target)
        {
            Outline outline = target.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
        }

        private static void SkinText(Text text, Font title, Font body)
        {
            if (text == null) return;
            bool isTitle = text.fontSize >= 26 || text.fontStyle == FontStyle.Bold && text.fontSize >= 20;
            Font font = isTitle ? title : body;
            if (font != null) text.font = font;
            text.fontStyle = FontStyle.Normal;
            if (IsNeutral(text.color)) text.color = isTitle ? CombatUITheme.Ivory : CombatUITheme.Ivory;
        }

        private static void SkinTmpText(TMP_Text text, TMP_FontAsset title, TMP_FontAsset body)
        {
            if (text == null) return;
            // The pause button spelled its two bars with lowercase Ls; in a serif they read as letters.
            if (text.text == "l l" || text.text == "| |" || text.text == "II")
            {
                text.text = "| |";
                if (body != null) text.font = body;
                text.color = CombatUITheme.GoldLight;
                return;
            }
            bool isTitle = text.fontSize >= 30 || (text.fontStyle & FontStyles.Bold) != 0;
            TMP_FontAsset font = isTitle ? title : body;
            if (font != null) text.font = font;
            text.fontStyle &= ~FontStyles.Bold;
            if (IsNeutral(text.color)) text.color = isTitle ? CombatUITheme.GoldLight : CombatUITheme.Ivory;
        }

        private static bool IsNeutral(Color color)
        {
            float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            float min = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
            return max - min < 0.12f;
        }

    }
}
