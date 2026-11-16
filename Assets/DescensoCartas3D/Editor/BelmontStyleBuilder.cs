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
    /// Viste la escena del juego con la identidad visual de Castlevania: Belmont's Curse.
    ///
    /// Tools → Descenso al Infierno → Estilo Belmont → Aplicar a MesaAuto:
    ///  1. copia la estación del humo rojo de VFX_Sample (cielo, ciudad, sábana de humo, estelas, ceniza) a un
    ///     fondo propio con su cámara (capa "Fondo", profundidad −10) y le añade catedral, luna, llamas que asoman
    ///     por abajo y brasas; la cámara principal pasa a limpiar solo profundidad, así el tablero flota sobre el cielo;
    ///  2. pasa los materiales del tablero (mesa, casillas, cartas, Juez) al shader Descenso/Cel (dos bandas,
    ///     sombra teñida, contorno de tinta), cambia la luz y el ambiente y enciende llamas detrás del Juez;
    ///  3. exporta las placas góticas del tema a PNG, crea las fuentes TMP y viste la UI autorizada en la escena
    ///     (placas, fuentes serif, colores) y los prefabs de las placas de vida.
    /// Es idempotente: volver a ejecutarlo reconstruye el fondo y reaplica estilos sin duplicar nada.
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
        private static readonly Vector3 BackdropOrigin = new Vector3(0f, -400f, 0f);
        private static readonly Vector3 MenuBackdropOrigin = new Vector3(0f, -400f, 200f);

        private static readonly Color FireBase = new Color(0.96f, 0.44f, 0.12f);
        private static readonly Color FireBody = new Color(1f, 0.84f, 0.36f);
        private static readonly Color FireCore = new Color(1f, 0.97f, 0.84f);
        private static readonly Color BloodBase = new Color(0.55f, 0.03f, 0.10f);
        private static readonly Color BloodBody = new Color(0.93f, 0.20f, 0.20f);
        private static readonly Color BloodCore = new Color(1f, 0.66f, 0.42f);

        // ------------------------------------------------------------------- menus
        [MenuItem("Tools/Descenso al Infierno/Estilo Belmont/Aplicar todo (MesaAuto + menú)")]
        public static void ApplyAll()
        {
            EnsureLayer();
            ExportThemeSprites();
            CreateTmpFonts();
            ApplyToMesaAuto();
            ApplyToMenu();
            Debug.Log("[Belmont] Estilo aplicado a MesaAuto y Flujo de Pantallas.");
        }

        [MenuItem("Tools/Descenso al Infierno/Estilo Belmont/Aplicar a MesaAuto")]
        public static void ApplyToMesaAuto()
        {
            int layer = EnsureLayer();
            ExportThemeSprites();
            CreateTmpFonts();
            Scene scene = EditorSceneManager.OpenScene(MesaScenePath, OpenSceneMode.Single);

            GameObject backdrop = BuildAbyss(scene, layer);
            ConfigureMainCamera(layer);
            ConfigureLighting();
            OpenArenaToTheSky(scene);
            ConvertBoardMaterials();
            RestyleSlotPrefab(scene);
            AddBossFlames(scene);
            RestyleStatusPlatePrefabs();
            SkinSceneUi(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Belmont] MesaAuto vestida: abismo '{backdrop.name}' en la capa {LayerName}, materiales Cel, UI gótica.");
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

        // -------------------------------------------------------------------- abyss
        private const string AbyssName = "Abismo_Belmont";
        private const string GeneratedFolder = "Assets/DescensoCartas3D/Models/Generated";
        // Palette measured on the teal arena reference (TFT "Spatula Arena"): mist, depths, cyan glow, dark rock.
        private static readonly Color HazeColor = new Color(0.06f, 0.24f, 0.26f, 1f);
        private static readonly Color AbyssDark = new Color(0.02f, 0.12f, 0.14f, 1f);
        private static readonly Color AbyssLight = new Color(0.05f, 0.22f, 0.24f, 1f);
        private static readonly Color AbyssGlow = new Color(0.30f, 0.88f, 0.82f, 1f);
        private static readonly Color RockTint = new Color(0.015f, 0.055f, 0.065f, 1f);
        private static readonly Color RockShadow = new Color(0.35f, 0.58f, 0.58f, 1f);
        private static readonly Color CyanRim = new Color(0.40f, 0.95f, 0.90f, 1f);
        private static readonly Color IronTint = new Color(0.09f, 0.10f, 0.11f, 1f);
        private static readonly Color CyanFireBase = new Color(0.04f, 0.50f, 0.52f);
        private static readonly Color CyanFireBody = new Color(0.30f, 0.95f, 0.88f);
        private static readonly Color CyanFireCore = new Color(0.88f, 1f, 0.97f);
        private static readonly Color EyeRed = new Color(1f, 0.16f, 0.20f, 1f);

        /// <summary>
        /// The table is seen from above (55°), so the world behind it cannot be a frontal backdrop with a horizon: it is
        /// the abyss the platform floats over, built in the main camera's world and perspective after the teal arena
        /// reference: a dark floor far below that drowns in teal mist, a sea of fog under the platform, jagged rock
        /// silhouettes and ruined skylines standing in rings that pale with distance, floating rock chunks with a
        /// cyan rim, iron chains hanging off the platform, cyan light leaking from under its edges, soul-fire wisps
        /// peeking over the near rim, drifting motes, and a few red eyes in the dark as the only warm accent.
        /// </summary>
        private static GameObject BuildAbyss(Scene scene, int layer)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == AbyssName || root.name == BackdropName) Object.DestroyImmediate(root);
            Camera main = Camera.main;
            Vector3 cameraPosition = main != null ? main.transform.position : new Vector3(0f, 10.6f, -9.37f);
            var abyss = new GameObject(AbyssName);
            SceneManager.MoveGameObjectToScene(abyss, scene);
            Transform parent = abyss.transform;
            const float floorY = -34f;
            Vector3 platformCenter = new Vector3(0f, 0f, 0.49f);
            Directory.CreateDirectory(GeneratedFolder);

            // 1. Floor: dark strata with cyan cracks, drowned in the mist with distance.
            Shader abyssShader = Shader.Find("Descenso/VFX/Abismo");
            if (abyssShader != null)
            {
                Material floor = EnsureMaterialWithShader("M_VFX_Abismo", abyssShader);
                floor.SetColor("_ColorDark", AbyssDark);
                floor.SetColor("_ColorLight", AbyssLight);
                // Rare, dim cyan cracks: bright long veins read as light streaks through the fog.
                floor.SetColor("_ColorEmber", new Color(0.14f, 0.46f, 0.46f, 1f));
                floor.SetFloat("_CutEmber", 0.88f);
                floor.SetColor("_Haze", HazeColor);
                floor.SetFloat("_HazeStart", 30f);
                floor.SetFloat("_HazeEnd", 90f);
                EditorUtility.SetDirty(floor);
                GameObject quad = CreateQuad("Suelo_Abismo", parent, new Vector3(0f, floorY, 30f), new Vector2(300f, 300f), floor);
                quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // 2. Sea of fog under the platform: three flat sheets of the teal fog study, darker and thinner than in the lab.
            PlaceFogSea(parent, platformCenter);

            // 3. Silhouettes standing on the depths: dark rocks close by, ruined skylines further out, each ring paler.
            Material rocks = LoadMaterial("M_VFX_Silueta_Rocas");
            Material skyline = EnsureSkylineMaterial();
            if (rocks != null)
            {
                var holder = new GameObject("Rocas_Silueta");
                holder.transform.SetParent(parent, false);
                PlaceSilhouetteRing(holder.transform, rocks, cameraPosition, platformCenter, 15f, 6, new Vector2(16f, 9f), -9f, 0.2f, new Color(0.015f, 0.05f, 0.06f), 2985);
                PlaceSilhouetteRing(holder.transform, rocks, cameraPosition, platformCenter, 24f, 8, new Vector2(22f, 12f), -13f, 0.7f, Color.Lerp(RockTint, HazeColor, 0.25f), 2986);
            }
            if (skyline != null)
            {
                var holder = new GameObject("Ruinas_Silueta");
                holder.transform.SetParent(parent, false);
                PlaceSilhouetteRing(holder.transform, skyline, cameraPosition, platformCenter, 34f, 9, new Vector2(34f, 11f), -18f, 0.4f, Color.Lerp(RockTint, HazeColor, 0.45f), 2987);
                PlaceSilhouetteRing(holder.transform, skyline, cameraPosition, platformCenter, 50f, 11, new Vector2(48f, 15f), -24f, 0.9f, Color.Lerp(RockTint, HazeColor, 0.68f), 2988);
            }

            // 4. Floating rock chunks: flat-shaded lumps with a cyan rim, the bigger ones hanging under the platform.
            Shader cel = Shader.Find("Descenso/Cel");
            if (cel != null)
            {
                Material rock = EnsureMaterialWithShader("M_Roca_Abismo", cel);
                rock.SetTexture("_MainTex", null);
                rock.SetColor("_Color", RockTint);
                rock.SetColor("_ShadowColor", RockShadow);
                rock.SetFloat("_ShadowThreshold", 0.5f);
                rock.SetFloat("_ShadowSoftness", 0.02f);
                rock.SetFloat("_HighlightLift", 0.10f);
                rock.SetColor("_RimColor", CyanRim);
                rock.SetFloat("_RimStrength", 0.22f);
                rock.SetFloat("_RimCut", 0.62f);
                rock.SetColor("_EmissionColor", Color.black);
                rock.SetFloat("_OutlineWidth", 0.03f);
                rock.SetColor("_OutlineColor", new Color(0.01f, 0.04f, 0.045f));
                rock.SetFloat("_Saturation", 1.1f);
                EditorUtility.SetDirty(rock);
                var holder = new GameObject("Rocas_Flotantes");
                holder.transform.SetParent(parent, false);
                // (angle, radius, height, scale, squash)
                float[][] rocksAt =
                {
                    new[] { 215f, 9.5f, -6.5f, 3.2f, 0.7f }, new[] { 325f, 10f, -7.5f, 2.8f, 0.6f }, new[] { 268f, 8.5f, -9f, 2.2f, 0.8f },
                    new[] { 180f, 13f, -5f, 2.4f, 0.75f }, new[] { 5f, 13.5f, -6f, 2f, 0.65f }, new[] { 240f, 17f, -11f, 3.6f, 0.6f },
                    new[] { 300f, 18f, -12f, 3f, 0.7f }, new[] { 150f, 20f, -9f, 2.6f, 0.8f }, new[] { 30f, 21f, -10f, 2.2f, 0.7f },
                    new[] { 110f, 17f, -8f, 1.8f, 0.8f }, new[] { 70f, 18f, -7f, 1.6f, 0.9f }, new[] { 275f, 26f, -16f, 4.5f, 0.55f }
                };
                for (int i = 0; i < rocksAt.Length; i++)
                {
                    float radians = rocksAt[i][0] * Mathf.Deg2Rad;
                    Mesh mesh = EnsureMeshAsset($"Roca_{i:00}_b", () => BuildRockMesh(1000 + i * 17, rocksAt[i][4]));
                    GameObject chunk = CreateMeshObject($"Roca_{i:00}", holder.transform, mesh, rock);
                    chunk.transform.position = platformCenter + new Vector3(Mathf.Cos(radians) * rocksAt[i][1], rocksAt[i][2], Mathf.Sin(radians) * rocksAt[i][1]);
                    chunk.transform.rotation = Quaternion.Euler(Mathf.Sin(i * 3.1f) * 14f, i * 47f, Mathf.Cos(i * 2.3f) * 12f);
                    chunk.transform.localScale = Vector3.one * rocksAt[i][3];
                }

                // 5. Iron chains: from the platform's edge down to the chunks and off to the sides, as in the reference.
                Material iron = EnsureMaterialWithShader("M_Cadena_Abismo", cel);
                iron.SetTexture("_MainTex", null);
                iron.SetColor("_Color", IronTint);
                iron.SetColor("_ShadowColor", new Color(0.35f, 0.5f, 0.5f));
                iron.SetFloat("_ShadowThreshold", 0.5f);
                iron.SetFloat("_HighlightLift", 0.2f);
                iron.SetColor("_RimColor", CyanRim);
                iron.SetFloat("_RimStrength", 0.45f);
                iron.SetFloat("_OutlineWidth", 0.012f);
                iron.SetColor("_OutlineColor", new Color(0.01f, 0.02f, 0.025f));
                EditorUtility.SetDirty(iron);
                Mesh link = EnsureMeshAsset("Eslabon_Fino", () => BuildTorusMesh(0.5f, 0.085f, 14, 8));
                var chains = new GameObject("Cadenas");
                chains.transform.SetParent(parent, false);
                PlaceChain(chains.transform, link, iron, platformCenter + new Vector3(-5.2f, -0.9f, -2.6f), platformCenter + new Vector3(-16f, -10.5f, 7f), 0.46f, 2.2f, "Cadena_Izquierda");
                PlaceChain(chains.transform, link, iron, platformCenter + new Vector3(5.4f, -0.9f, 1.8f), platformCenter + new Vector3(17.5f, -7.5f, 12f), 0.46f, 1.6f, "Cadena_Derecha");

            }

            // 6. Cyan light leaking from under the platform's edges.
            Material glowSource = LoadMaterial("M_VFX_Resplandor");
            if (glowSource != null)
            {
                Material glow = EnsureMaterialCopy("M_VFX_Resplandor_Abismo", glowSource);
                glow.SetColor("_Color", AbyssGlow);
                glow.SetFloat("_Intensity", 0.32f);
                glow.SetFloat("_Power", 2.6f);
                glow.SetFloat("_Flicker", 0.08f);
                EditorUtility.SetDirty(glow);
                var holder = new GameObject("Resplandor_Abismo");
                holder.transform.SetParent(parent, false);
                float[][] glowsAt = { new[] { 225f, 7.5f, -3.5f, 13f }, new[] { 320f, 7.5f, -3.2f, 11f }, new[] { 268f, 7f, -4.5f, 9f }, new[] { 160f, 9f, -5f, 8f }, new[] { 20f, 9f, -5f, 8f } };
                for (int i = 0; i < glowsAt.Length; i++)
                {
                    float radians = glowsAt[i][0] * Mathf.Deg2Rad;
                    GameObject sheet = CreateQuad("Resplandor_" + i, holder.transform, Vector3.zero, new Vector2(glowsAt[i][3], glowsAt[i][3] * 0.7f), glow);
                    sheet.transform.position = platformCenter + new Vector3(Mathf.Cos(radians) * glowsAt[i][1], glowsAt[i][2], Mathf.Sin(radians) * glowsAt[i][1]);
                    FaceCamera(sheet.transform, cameraPosition);
                }
                // Far cyan haze behind the Judge: the lit mist of the reference's upper half.
                Material far = EnsureMaterialCopy("M_VFX_Resplandor_Lejano", glowSource);
                far.SetColor("_Color", new Color(0.16f, 0.52f, 0.52f, 1f));
                far.SetFloat("_Intensity", 0.22f);
                far.SetFloat("_Power", 1.8f);
                far.SetFloat("_Flicker", 0.03f);
                EditorUtility.SetDirty(far);
                GameObject mist = CreateQuad("Bruma_Lejana", holder.transform, Vector3.zero, new Vector2(120f, 80f), far);
                mist.transform.position = platformCenter + new Vector3(4f, -14f, 62f);
                FaceCamera(mist.transform, cameraPosition);
            }

            // 7. Soul-fire wisps peeking over the near rim: thin tongues whose tips end at the table top.
            Shader fire = Shader.Find("Descenso/VFX/FuegoPlano");
            if (fire != null)
            {
                Material wisp = EnsureFireMaterial("M_VFX_Fuego_Cian", fire, CyanFireBase, CyanFireBody, CyanFireCore);
                wisp.SetColor("_ColorEdge", new Color(0.02f, 0.25f, 0.28f));
                wisp.SetFloat("_Opacity", 0.92f);
                wisp.SetFloat("_Width", 0.30f);
                wisp.SetFloat("_Taper", 1f);
                EditorUtility.SetDirty(wisp);
                var holder = new GameObject("Fuegos_Fatuos");
                holder.transform.SetParent(parent, false);
                const int count = 12;
                for (int i = 0; i < count; i++)
                {
                    // Only the near third of the rim: the far rim is above the top of the frame and flames on the flanks float in the void.
                    float angle = Mathf.Lerp(195f, 345f, (i + 0.5f) / count) + Mathf.Sin(i * 2.3f) * 4f;
                    float radians = angle * Mathf.Deg2Rad;
                    float nearness = Mathf.Clamp01(-Mathf.Sin(radians));
                    float radius = 6.3f + 0.3f * Mathf.Cos(i * 1.7f);
                    float height = Mathf.Lerp(1.0f, 1.7f, nearness) * (0.85f + 0.3f * Mathf.Abs(Mathf.Sin(i * 3.1f)));
                    float top = Mathf.Lerp(-1.1f, -0.45f, nearness);
                    GameObject flame = CreateQuad("Fuego_" + i, holder.transform, Vector3.zero, new Vector2(height * 0.42f, height), wisp);
                    flame.transform.position = platformCenter + new Vector3(Mathf.Cos(radians) * radius, top - height * 0.5f, Mathf.Sin(radians) * radius);
                    FaceCamera(flame.transform, cameraPosition);
                    var block = new MaterialPropertyBlock();
                    block.SetFloat("_Seed", i * 1.37f);
                    flame.GetComponent<MeshRenderer>().SetPropertyBlock(block);
                }
            }

            // 8. Motes drifting up from the depths around the platform.
            Material motes = EnsureEmberMaterial();
            if (motes != null)
            {
                var holder = new GameObject("Motas_Abismo");
                holder.transform.SetParent(parent, false);
                for (int i = 0; i < 6; i++)
                {
                    float radians = (i * 60f + 30f) * Mathf.Deg2Rad;
                    GameObject sheet = CreateQuad("Motas_" + i, holder.transform, Vector3.zero, new Vector2(9f, 9f), motes);
                    sheet.transform.position = platformCenter + new Vector3(Mathf.Cos(radians) * 9.5f, -6f, Mathf.Sin(radians) * 9.5f);
                    FaceCamera(sheet.transform, cameraPosition);
                }
            }

            // 9. Red eyes watching from the dark rocks: the one warm accent of the reference arena.
            if (glowSource != null)
            {
                Material eye = EnsureMaterialCopy("M_VFX_Ojos", glowSource);
                eye.SetColor("_Color", EyeRed);
                eye.SetFloat("_Intensity", 1.4f);
                eye.SetFloat("_Power", 3.5f);
                eye.SetFloat("_Flicker", 0.25f);
                eye.SetFloat("_FlickerSpeed", 1.4f);
                EditorUtility.SetDirty(eye);
                var holder = new GameObject("Ojos");
                holder.transform.SetParent(parent, false);
                float[][] eyesAt = { new[] { 205f, 14.5f, -7.2f }, new[] { 338f, 14.8f, -6.4f }, new[] { 162f, 22f, -10f }, new[] { 12f, 23f, -11f } };
                for (int i = 0; i < eyesAt.Length; i++)
                {
                    float radians = eyesAt[i][0] * Mathf.Deg2Rad;
                    Vector3 center = platformCenter + new Vector3(Mathf.Cos(radians) * eyesAt[i][1], eyesAt[i][2], Mathf.Sin(radians) * eyesAt[i][1]);
                    Vector3 across = Vector3.Cross(Vector3.up, (center - cameraPosition).normalized).normalized;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        GameObject dot = CreateQuad($"Ojo_{i}_{(side < 0 ? "I" : "D")}", holder.transform, Vector3.zero, new Vector2(0.55f, 0.55f), eye);
                        dot.transform.position = center + across * (side * 0.42f);
                        FaceCamera(dot.transform, cameraPosition);
                    }
                }
            }

            SetLayerRecursively(abyss, layer);
            return abyss;
        }

        /// <summary>Three flat sheets of the teal fog study lying under the platform, each turned and thinner than the last.</summary>
        private static void PlaceFogSea(Transform parent, Vector3 center)
        {
            string[] sources = { "M_VFX_Niebla_Fondo", "M_VFX_Niebla_Medio", "M_VFX_Niebla_Frente" };
            float[] heights = { -11f, -8.5f, -6.5f };
            float[] sizes = { 110f, 80f, 56f };
            float[] turns = { 0f, 23f, -41f };
            float[] opacities = { 0.7f, 0.45f, 0.3f };
            Color[] deep = { new Color(0.04f, 0.17f, 0.19f), new Color(0.05f, 0.20f, 0.22f), new Color(0.07f, 0.25f, 0.27f) };
            Color[] mid = { new Color(0.07f, 0.26f, 0.28f), new Color(0.09f, 0.31f, 0.33f), new Color(0.12f, 0.38f, 0.39f) };
            Color[] top = { new Color(0.12f, 0.38f, 0.39f), new Color(0.16f, 0.46f, 0.46f), new Color(0.22f, 0.56f, 0.55f) };
            var holder = new GameObject("Mar_de_Niebla");
            holder.transform.SetParent(parent, false);
            for (int i = 0; i < sources.Length; i++)
            {
                Material source = LoadMaterial(sources[i]);
                if (source == null) continue;
                Material fog = EnsureMaterialCopy(sources[i].Replace("M_VFX_Niebla", "M_VFX_NieblaAbismo"), source);
                fog.SetColor("_ColorDeep", deep[i]);
                fog.SetColor("_ColorMid", mid[i]);
                fog.SetColor("_ColorTop", top[i]);
                fog.SetColor("_WispColorA", new Color(0.36f, 0.78f, 0.74f));
                fog.SetColor("_WispColorB", new Color(0.46f, 0.86f, 0.82f));
                fog.SetFloat("_Opacity", opacities[i]);
                // Seen flat from above the lab's crests and bright wisps read as water: calm them down to drifting mist.
                fog.SetFloat("_CrestAmp", 0.02f);
                fog.SetFloat("_WispStrength", 0.12f);
                fog.SetFloat("_BandStrength", 0.15f);
                fog.renderQueue = 2995 + i;
                EditorUtility.SetDirty(fog);
                GameObject sheet = CreateQuad("Niebla_" + i, holder.transform, Vector3.zero, new Vector2(sizes[i], sizes[i]), fog);
                sheet.transform.position = center + new Vector3(0f, heights[i], 8f);
                sheet.transform.rotation = Quaternion.Euler(90f, turns[i], 0f);
            }
        }

        /// <summary>Standing cut-outs of one silhouette texture around the platform, their tint set per ring so distance pales them.</summary>
        private static void PlaceSilhouetteRing(Transform parent, Material material, Vector3 cameraPosition, Vector3 center, float radius, int count, Vector2 size, float baseY, float phase, Color tint, int queue)
        {
            material.renderQueue = queue;
            EditorUtility.SetDirty(material);
            // Only the far half and the flanks: the near side is under the camera and would only clip the frame.
            for (int i = 0; i < count; i++)
            {
                float angle = Mathf.Lerp(-20f, 200f, (i + 0.5f) / count) + phase * 9f;
                float radians = angle * Mathf.Deg2Rad;
                float wobble = 0.85f + 0.3f * Mathf.Abs(Mathf.Sin(i * 2.7f + phase));
                GameObject quad = CreateQuad($"{material.name}_{radius:F0}_{i}", parent, Vector3.zero, new Vector2(size.x * wobble, size.y * wobble), material);
                quad.transform.position = center + new Vector3(Mathf.Cos(radians) * radius, baseY + size.y * wobble * 0.5f, Mathf.Sin(radians) * radius);
                FaceCamera(quad.transform, cameraPosition);
                // Every other cut-out is mirrored so the same drawing does not repeat around the ring.
                if ((i & 1) == 1) quad.transform.localScale = new Vector3(-1f, 1f, 1f);
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", tint);
                quad.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }
        }

        /// <summary>A tintable copy of the rock-silhouette material that shows the ruined skyline instead.</summary>
        private static Material EnsureSkylineMaterial()
        {
            Material source = LoadMaterial("M_VFX_Silueta_Rocas");
            if (source == null) return null;
            Material skyline = EnsureMaterialCopy("M_VFX_Silueta_Ruinas", source);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/DescensoCartas3D/Textures/VFX/T_Silueta_Ciudad.png");
            if (texture != null) skyline.SetTexture("_MainTex", texture);
            skyline.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(skyline);
            return skyline;
        }

        /// <summary>Links of one torus mesh laid along a sagging line from <paramref name="from"/> to <paramref name="to"/>, every other one rolled a quarter turn.</summary>
        private static void PlaceChain(Transform parent, Mesh link, Material material, Vector3 from, Vector3 to, float linkLength, float sag, string name)
        {
            var chain = new GameObject(name);
            chain.transform.SetParent(parent, false);
            float length = Vector3.Distance(from, to);
            int count = Mathf.Max(2, Mathf.RoundToInt(length / (linkLength * 0.78f)));
            for (int i = 0; i < count; i++)
            {
                float u = (i + 0.5f) / count;
                Vector3 point = Vector3.Lerp(from, to, u) + Vector3.down * (Mathf.Sin(u * Mathf.PI) * sag);
                float du = 0.5f / count;
                Vector3 next = Vector3.Lerp(from, to, Mathf.Min(1f, u + du)) + Vector3.down * (Mathf.Sin(Mathf.Min(1f, u + du) * Mathf.PI) * sag);
                Vector3 previous = Vector3.Lerp(from, to, Mathf.Max(0f, u - du)) + Vector3.down * (Mathf.Sin(Mathf.Max(0f, u - du) * Mathf.PI) * sag);
                Vector3 tangent = (next - previous).normalized;
                GameObject piece = CreateMeshObject($"Eslabon_{i:00}", chain.transform, link, material);
                piece.transform.position = point;
                // The torus lies in its local XZ plane and its long axis is local X: aim X along the chain, roll alternately.
                piece.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler((i & 1) == 0 ? 0f : 90f, 0f, 0f);
                piece.transform.localScale = new Vector3(linkLength, linkLength * 0.62f, linkLength * 0.62f);
            }
        }

        private static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        /// <summary>Load the generated mesh asset or build and save it, so the scene file only references it.</summary>
        private static Mesh EnsureMeshAsset(string name, System.Func<Mesh> build)
        {
            string path = $"{GeneratedFolder}/{name}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            Mesh mesh = build();
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>A lumpy, flat-shaded rock: an icosphere displaced by a few sine waves and a little per-vertex noise, then squashed.</summary>
        private static Mesh BuildRockMesh(int seed, float squash)
        {
            var random = new System.Random(seed);
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var vertices = new List<Vector3>
            {
                new Vector3(-1f, t, 0f), new Vector3(1f, t, 0f), new Vector3(-1f, -t, 0f), new Vector3(1f, -t, 0f),
                new Vector3(0f, -1f, t), new Vector3(0f, 1f, t), new Vector3(0f, -1f, -t), new Vector3(0f, 1f, -t),
                new Vector3(t, 0f, -1f), new Vector3(t, 0f, 1f), new Vector3(-t, 0f, -1f), new Vector3(-t, 0f, 1f)
            };
            var triangles = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            for (int i = 0; i < vertices.Count; i++) vertices[i] = vertices[i].normalized;
            for (int step = 0; step < 3; step++)
            {
                var cache = new Dictionary<long, int>();
                var next = new List<int>(triangles.Count * 4);
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    int ab = Midpoint(vertices, cache, a, b), bc = Midpoint(vertices, cache, b, c), ca = Midpoint(vertices, cache, c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                triangles = next;
            }
            float p1 = (float)random.NextDouble() * 6.28f, p2 = (float)random.NextDouble() * 6.28f, p3 = (float)random.NextDouble() * 6.28f, p4 = (float)random.NextDouble() * 6.28f;
            var displaced = new Vector3[vertices.Count];
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 n = vertices[i];
                float radius = 1f
                               + 0.22f * Mathf.Sin(3.1f * n.x + p1) * Mathf.Sin(2.7f * n.y + p2)
                               + 0.16f * Mathf.Sin(5.3f * n.z + p3) * Mathf.Cos(4.1f * n.x + p4)
                               + 0.09f * Mathf.Sin(9.7f * n.y + p2) * Mathf.Sin(8.3f * n.z + p1)
                               + 0.06f * ((float)random.NextDouble() - 0.5f);
                displaced[i] = new Vector3(n.x, n.y * squash, n.z) * radius;
            }
            // Unshared vertices so RecalculateNormals gives flat facets.
            var flatVertices = new Vector3[triangles.Count];
            var flatTriangles = new int[triangles.Count];
            for (int i = 0; i < triangles.Count; i++)
            {
                flatVertices[i] = displaced[triangles[i]];
                flatTriangles[i] = i;
            }
            var mesh = new Mesh { vertices = flatVertices, triangles = flatTriangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int Midpoint(List<Vector3> vertices, Dictionary<long, int> cache, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (cache.TryGetValue(key, out int index)) return index;
            vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
            index = vertices.Count - 1;
            cache[key] = index;
            return index;
        }

        /// <summary>Torus in the XZ plane (major axis X): one chain link.</summary>
        private static Mesh BuildTorusMesh(float major, float minor, int segments, int sides)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int s = 0; s <= segments; s++)
            {
                float u = s / (float)segments * Mathf.PI * 2f;
                // Stretch the ring along X so the link reads as an oval, like forged chain.
                Vector3 ringCenter = new Vector3(Mathf.Cos(u) * major * 1.25f, 0f, Mathf.Sin(u) * major * 0.8f);
                Vector3 outward = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                for (int r = 0; r <= sides; r++)
                {
                    float v = r / (float)sides * Mathf.PI * 2f;
                    Vector3 normal = outward * Mathf.Cos(v) + Vector3.up * Mathf.Sin(v);
                    vertices.Add(ringCenter + normal * minor);
                    normals.Add(normal);
                }
            }
            int stride = sides + 1;
            for (int s = 0; s < segments; s++)
            for (int r = 0; r < sides; r++)
            {
                int a = s * stride + r, b = a + stride;
                triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Turn a quad so its front (−Z) faces the camera horizontally: standing cut-outs, not tilted billboards.</summary>
        private static void FaceCamera(Transform transform, Vector3 cameraPosition)
        {
            Vector3 away = transform.position - cameraPosition;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = Vector3.forward;
            transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        private static Material EnsureMaterialWithShader(string name, Shader shader)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            return material;
        }

        /// <summary>Cyan motes rising from the depths (copy of the lab's motes material).</summary>
        private static Material EnsureEmberMaterial()
        {
            Material source = LoadMaterial("M_VFX_Motas");
            if (source == null) return null;
            // Its own asset: the menu backdrop keeps the warm M_VFX_Brasas, the abyss drifts cyan.
            Material embers = EnsureMaterialCopy("M_VFX_Motas_Abismo", source);
            embers.SetColor("_Color", new Color(0.62f, 1f, 0.95f, 1f));
            embers.SetVector("_Cells", new Vector4(10f, 6f, 0f, 0f));
            embers.SetFloat("_Speed", 0.06f);
            embers.SetFloat("_Drift", 0.03f);
            embers.SetFloat("_Size", 0.028f);
            embers.SetFloat("_Density", 0.32f);
            embers.SetFloat("_Intensity", 1.0f);
            embers.SetFloat("_Fall", 0f);
            EditorUtility.SetDirty(embers);
            return embers;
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

        // ------------------------------------------------------------ camera, light
        private static void ConfigureMainCamera(int layer)
        {
            Camera main = Camera.main;
            if (main == null)
            {
                Debug.LogWarning("[Belmont] No hay Main Camera en la escena.");
                return;
            }
            // The abyss lives in this camera's world: solid crimson haze behind everything, far plane out to the haze.
            main.clearFlags = CameraClearFlags.SolidColor;
            main.backgroundColor = HazeColor;
            main.cullingMask |= 1 << layer;
            main.farClipPlane = 200f;
        }

        private static void ConfigureLighting()
        {
            // Teal mist lights everything from everywhere; the key light is a cool pale cyan, never warm.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.09f, 0.24f, 0.26f, 1f);
            RenderSettings.fog = false;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional) continue;
                light.color = new Color(0.82f, 0.97f, 0.96f, 1f);
                light.intensity = 1.0f;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(52f, -28f, 0f);
            }
        }

        // ------------------------------------------------------------------- arena
        /// <summary>
        /// The arena model closes the table inside stone walls and beams, which would hide the painted sky.
        /// Keep its floor pieces and switch off every part that rises above the table top, so the board floats
        /// over the backdrop like a Belmont's Curse set piece. The pieces are only deactivated (listed in the log),
        /// never deleted.
        /// </summary>
        private static void OpenArenaToTheSky(Scene scene)
        {
            GameObject map = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "MapModel") { map = root; break; }
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    if (child.name == "MapModel") { map = child.gameObject; break; }
                if (map != null) break;
            }
            if (map == null)
            {
                Debug.LogWarning("[Belmont] No se encontró MapModel en la escena.");
                return;
            }
            var hidden = new List<string>();
            var kept = new List<string>();
            foreach (MeshRenderer renderer in map.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.gameObject.SetActive(true);
                Bounds bounds = renderer.bounds;
                // Only what stays under the table top survives: the bowl of the arena. Walls, spikes and the
                // bridges that climbed into the foreground all go, so nothing stands between the camera and the sky.
                bool wall = bounds.max.y > 0f;
                string description = $"{renderer.gameObject.name} (centro y={bounds.center.y:F2}, alto={bounds.size.y:F2}, ancho={bounds.size.x:F1}×{bounds.size.z:F1})";
                if (wall)
                {
                    renderer.gameObject.SetActive(false);
                    hidden.Add(description);
                }
                else kept.Add(description);
            }
            Debug.Log("[Belmont] Arena abierta al cielo. Piezas ocultas: " + string.Join("; ", hidden) + ". Piezas visibles: " + string.Join("; ", kept));
        }

        // ---------------------------------------------------------------- materials
        private static void ConvertBoardMaterials()
        {
            Shader cel = Shader.Find("Descenso/Cel");
            if (cel == null)
            {
                Debug.LogWarning("[Belmont] Falta el shader Descenso/Cel; los materiales del tablero no cambian.");
                return;
            }
            // The arena bowl goes flat: no photographic stone texture, one olive-green stone tone (the carved slab of the
            // teal arena reference) with teal shadows, its cel bands and ink edge.
            // The stone texture comes back under the cel bands: the reference slab is carved, not felt.
            ConvertToCel("Assets/DescensoCartas3D/Materials/Map/Map_Mat.mat", cel, new Color(0.30f, 0.36f, 0.25f), new Color(0.32f, 0.50f, 0.46f), 0.012f, Color.black);
            // Seen at 55° the near wall of the bowl catches the rim light across its whole face: keep it dark stone with a cyan lip.
            Material arena = AssetDatabase.LoadAssetAtPath<Material>("Assets/DescensoCartas3D/Materials/Map/Map_Mat.mat");
            if (arena != null)
            {
                // The baked stone map was dropped in the crimson pass; the olive slab wants its carving back under the bands.
                var stone = AssetDatabase.LoadAssetAtPath<Texture>("Assets/DescensoCartas3D/Materials/Map/MapModel_lambert1_BaseMap.1001.png");
                if (stone != null) arena.SetTexture("_MainTex", stone);
                arena.SetFloat("_RimStrength", 0.18f);
                arena.SetColor("_RimColor", new Color(0.45f, 0.98f, 0.92f));
                arena.SetFloat("_HighlightLift", 0.08f);
                EditorUtility.SetDirty(arena);
            }
            ConvertToCel("Assets/DescensoCartas3D/Materials/Map/Casilla/CasillaMat.mat", cel, new Color(0.13f, 0.20f, 0.22f), new Color(0.28f, 0.46f, 0.46f), 0.012f, Color.black);
            ConvertToCel("Assets/DescensoCartas3D/Materials/Map/Card/CardMaterial.mat", cel, Color.white, new Color(0.36f, 0.52f, 0.52f), 0.008f, Color.black);
            // The forward light roughly doubles these tints on screen: a dark crimson altar, the one red thing on the table.
            ConvertToCel("Assets/DescensoCartas3D/Materials/M_Jefe.mat", cel, new Color(0.17f, 0.02f, 0.05f), new Color(0.35f, 0.10f, 0.22f), 0.018f, new Color(0.05f, 0.005f, 0.015f));
            ConvertToCel("Assets/DescensoCartas3D/Materials/M_Casilla.mat", cel, new Color(0.13f, 0.20f, 0.22f), new Color(0.28f, 0.46f, 0.46f), 0.012f, Color.black);
            ConvertToCel("Assets/DescensoCartas3D/Materials/M_Mesa.mat", cel, new Color(0.15f, 0.21f, 0.16f), new Color(0.28f, 0.48f, 0.45f), 0.012f, Color.black);
        }

        private static void ConvertToCel(string path, Shader cel, Color tint, Color shadow, float outline, Color emission, bool keepTexture = true)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) return;
            Texture albedo = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
            material.shader = cel;
            material.SetTexture("_MainTex", keepTexture ? albedo : null);
            material.SetColor("_Color", tint);
            material.SetColor("_ShadowColor", shadow);
            material.SetFloat("_ShadowThreshold", 0.46f);
            material.SetFloat("_ShadowSoftness", 0.025f);
            material.SetFloat("_HighlightLift", 0.14f);
            material.SetColor("_RimColor", new Color(0.55f, 0.95f, 0.90f));
            material.SetFloat("_RimStrength", 0.45f);
            material.SetColor("_EmissionColor", emission);
            material.SetFloat("_OutlineWidth", outline);
            material.SetColor("_OutlineColor", new Color(0.035f, 0.012f, 0.03f));
            material.SetFloat("_Saturation", 1.15f);
            EditorUtility.SetDirty(material);
        }

        /// <summary>Slot colours in the gothic palette: slate when idle, gold when valid, violet when special.</summary>
        private static void RestyleSlotPrefab(Scene scene)
        {
            const string prefabPath = "Assets/DescensoCartas3D/Prefabs/Casilla.prefab";
            GameObject prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                foreach (BoardSlot slot in prefab.GetComponentsInChildren<BoardSlot>(true)) ApplySlotColors(slot);
                PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (BoardSlot slot in root.GetComponentsInChildren<BoardSlot>(true)) ApplySlotColors(slot);
        }

        private static void ApplySlotColors(BoardSlot slot)
        {
            var serialized = new SerializedObject(slot);
            SetColor(serialized, "normalColor", new Color(0.11f, 0.19f, 0.21f));
            SetColor(serialized, "validLow", new Color(0.56f, 0.40f, 0.20f));
            SetColor(serialized, "validHigh", new Color(1f, 0.86f, 0.46f));
            SetColor(serialized, "hoverColor", new Color(1f, 0.80f, 0.36f));
            SetColor(serialized, "specialEffectColor", new Color(0.62f, 0.32f, 0.88f));
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetColor(SerializedObject serialized, string property, Color color)
        {
            SerializedProperty found = serialized.FindProperty(property);
            if (found != null) found.colorValue = color;
        }

        /// <summary>Crimson flames burning behind the Judge's slab, facing the table camera.</summary>
        private static void AddBossFlames(Scene scene)
        {
            Transform boss = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == BackdropName) continue;
                foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
                {
                    if (transform.name != "Jefe" && transform.name != "Carta_Jefe") continue;
                    boss = transform;
                    break;
                }
                if (boss != null) break;
            }
            if (boss == null)
            {
                Debug.LogWarning("[Belmont] No se encontró al Jefe; sin llamas de altar.");
                return;
            }
            Transform existing = boss.Find("Llamas_Jefe");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            Shader fire = Shader.Find("Descenso/VFX/FuegoPlano");
            if (fire == null) return;
            Material blood = EnsureFireMaterial("M_VFX_Fuego_Carmesi", fire, BloodBase, BloodBody, BloodCore);
            blood.SetFloat("_Opacity", 0.9f);
            blood.SetFloat("_Width", 0.22f);
            blood.SetFloat("_Taper", 1.1f);
            EditorUtility.SetDirty(blood);

            var holder = new GameObject("Llamas_Jefe");
            holder.transform.SetParent(boss, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            Camera main = Camera.main;
            Quaternion facing = main != null ? Quaternion.Euler(main.transform.eulerAngles.x, 0f, 0f) : Quaternion.Euler(55f, 0f, 0f);
            float[] xs = { -0.62f, 0f, 0.58f, -0.3f, 0.32f };
            float[] heights = { 1.1f, 1.5f, 1.2f, 0.8f, 0.9f };
            float[] zs = { 0.95f, 1.05f, 0.95f, 0.75f, 0.78f };
            for (int i = 0; i < xs.Length; i++)
            {
                GameObject flame = CreateQuad("Llama_" + i, holder.transform, Vector3.zero, new Vector2(heights[i] * 0.62f, heights[i]), blood);
                flame.transform.rotation = facing;
                // World position: behind the slab (further from the camera) and leaning on its back edge.
                Vector3 up = facing * Vector3.up;
                flame.transform.position = boss.position + new Vector3(xs[i], 0.05f, zs[i]) + up * (heights[i] * 0.5f);
                var block = new MaterialPropertyBlock();
                block.SetFloat("_Seed", 3f + i * 1.7f);
                flame.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }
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
            Font body = AssetDatabase.LoadAssetAtPath<Font>("Assets/DescensoCartas3D/Resources/Fonts/Almendra-Regular.ttf");
            TMP_FontAsset tmpTitle = LoadTmpFont("CinzelDecorative-Bold");
            TMP_FontAsset tmpBody = LoadTmpFont("Almendra-Regular");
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
                    foreach (Image image in canvas.GetComponentsInChildren<Image>(true))
                        SkinImage(image, canvasRect, dark, crimson, slate, inset);
                    foreach (Text text in canvas.GetComponentsInChildren<Text>(true))
                        SkinText(text, title, body);
                    foreach (TMP_Text text in canvas.GetComponentsInChildren<TMP_Text>(true))
                        SkinTmpText(text, tmpTitle, tmpBody);
                }
            }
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

        // --------------------------------------------------------------- prefabs
        /// <summary>Name/health plates: gothic plate, inset bar, crimson fill, gold ghost, serif text.</summary>
        private static void RestyleStatusPlatePrefabs()
        {
            RestyleStatusPlatePrefab("Assets/DescensoCartas3D/Resources/UI/PlacaEstadoHeroe.prefab", false);
            RestyleStatusPlatePrefab("Assets/DescensoCartas3D/Resources/UI/PlacaEstadoJefe.prefab", true);
        }

        private static void RestyleStatusPlatePrefab(string path, bool boss)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
            Sprite dark = LoadThemeSprite("Plate_Dark");
            Sprite inset = LoadThemeSprite("Plate_Inset");
            Font title = AssetDatabase.LoadAssetAtPath<Font>("Assets/DescensoCartas3D/Resources/Fonts/CinzelDecorative-Bold.ttf");
            GameObject prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                CombatStatusPlate plate = prefab.GetComponent<CombatStatusPlate>();
                Image background = prefab.GetComponent<Image>();
                if (background != null && dark != null)
                {
                    background.sprite = dark;
                    background.type = Image.Type.Sliced;
                    background.color = new Color(1f, 1f, 1f, 0.94f);
                    DisableOutline(prefab);
                }
                if (plate != null)
                {
                    if (plate.HealthFill != null)
                    {
                        plate.HealthFill.color = boss ? new Color(0.80f, 0.10f, 0.21f) : new Color(0.80f, 0.10f, 0.21f);
                        Transform bar = plate.HealthFill.transform.parent;
                        Image barImage = bar != null ? bar.GetComponent<Image>() : null;
                        if (barImage != null && inset != null)
                        {
                            barImage.sprite = inset;
                            barImage.type = Image.Type.Sliced;
                            barImage.color = Color.white;
                        }
                    }
                    if (plate.GhostFill != null) plate.GhostFill.color = new Color(0.97f, 0.85f, 0.54f, 0.85f);
                    if (plate.ShieldChip != null) plate.ShieldChip.color = new Color(0.22f, 0.45f, 0.78f, 0.95f);
                    if (plate.CooldownChip != null) plate.CooldownChip.color = new Color(0.52f, 0.28f, 0.74f, 0.95f);
                    foreach (Text text in new[] { plate.NameText, plate.HealthText, plate.ShieldText, plate.CooldownText })
                    {
                        if (text == null) continue;
                        if (title != null) text.font = title;
                        text.fontStyle = FontStyle.Normal;
                        text.color = boss && text == plate.NameText ? new Color(1f, 0.62f, 0.62f) : CombatUITheme.Ivory;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(prefab, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
        }
    }
}
