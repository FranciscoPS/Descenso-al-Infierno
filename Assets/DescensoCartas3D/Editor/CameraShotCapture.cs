using System;
using System.Collections.Generic;
using System.IO;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Renders every camera shot of <c>MesaAuto</c> to PNG (1600 × 900, through the Main Camera so the
    /// sky, ink outline and grading are the game's) with the HUD bands shaded, so all the shots can be
    /// compared side by side. The three hero cards are put on board slots for the pictures (far corners
    /// on purpose: the hardest cases for "every slot visible") and put back afterwards; the scene is not
    /// saved. Menu: Tools → Descenso al Infierno → Cámara → Capturar planos (PNG). Batch:
    /// <c>bash Tools/unity-editor.sh -batchmode -quit -projectPath . -executeMethod
    /// DescensoCartas3D.EditorTools.CameraShotCapture.CapturarPlanos -shotsOut &lt;carpeta&gt;</c>.
    /// </summary>
    public static class CameraShotCapture
    {
        private const string ScenePath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private const string DefaultOut = "production/qa/evidence/camara";
        private const int Width = 1600;
        private const float TableHeight = 0f;
        private const float FallbackDistance = 12f;

        /// <summary>Where each hero card is put for the pictures: section side and grid cell.</summary>
        private static readonly (string card, BoardSection.Side side, Vector2Int cell)[] Placement =
        {
            ("Carta_1", BoardSection.Side.Left, new Vector2Int(0, 1)),
            ("Carta_2", BoardSection.Side.Down, new Vector2Int(1, 1)),
            ("Carta_3", BoardSection.Side.Right, new Vector2Int(2, 0)),
        };

        [MenuItem("Tools/Descenso al Infierno/Cámara/Capturar planos (PNG)")]
        public static void CapturarPlanosMenu()
        {
            string folder = Capture(DefaultOut);
            if (folder != null) EditorUtility.RevealInFinder(folder);
        }

        /// <summary>Entry point for <c>-executeMethod</c>: opens MesaAuto and writes to <c>-shotsOut</c>.</summary>
        public static void CapturarPlanos()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Capture(Arg("-shotsOut") ?? DefaultOut);
        }

        /// <summary>Renders every shot of the open scene into <paramref name="outDir"/>; returns the folder or null.</summary>
        public static string Capture(string outDir)
        {
            Camera main = Camera.main;
            if (main == null)
            {
                Debug.LogWarning("[CameraShotCapture] NOT CAPTURED: la escena no tiene una cámara con la etiqueta MainCamera.");
                return null;
            }
            CombatCameraDirector director = Object.FindAnyObjectByType<CombatCameraDirector>(FindObjectsInactive.Include);
            if (director == null)
            {
                Debug.LogWarning("[CameraShotCapture] NOT CAPTURED: no hay CombatCameraDirector; usa Cámara → Crear director y planos.");
                return null;
            }

            var serialized = new SerializedObject(director);
            var shots = new List<(string name, CombatCameraShot shot)>
            {
                ("mesa", serialized.FindProperty("tableShot").objectReferenceValue as CombatCameraShot),
                ("cenital", serialized.FindProperty("tacticalShot").objectReferenceValue as CombatCameraShot),
                ("jefe", serialized.FindProperty("bossShot").objectReferenceValue as CombatCameraShot),
                ("final", serialized.FindProperty("outcomeShot").objectReferenceValue as CombatCameraShot),
            };
            float lean = serialized.FindProperty("activeCardLean").floatValue;
            float balance = serialized.FindProperty("twoShotBalance").floatValue;

            Transform pose = main.transform;
            Vector3 position = pose.position;
            Quaternion rotation = pose.rotation;
            float fov = main.fieldOfView;
            var moved = new List<(Transform card, Vector3 position, Quaternion rotation)>();
            try
            {
                Directory.CreateDirectory(outDir);
                PlaceCards(moved);
                Render(main, position, rotation, fov, Path.Combine(outDir, "00-preparacion.png"));
                CameraOrbitPose? table = null, boss = null;
                int index = 1;
                foreach ((string name, CombatCameraShot shot) in shots)
                {
                    if (shot == null)
                    {
                        Debug.LogWarning("[CameraShotCapture] NOT CAPTURED: falta el plano " + name);
                        continue;
                    }
                    CameraOrbitPose orbit = shot.ToOrbit(TableHeight, FallbackDistance);
                    if (name == "mesa") table = orbit;
                    if (name == "jefe") boss = orbit;
                    Render(main, orbit, Path.Combine(outDir, $"{index++:00}-{name}.png"));
                }

                foreach ((Transform card, _, _) in moved)
                {
                    CombatCameraShot focus = card.GetComponentInChildren<CombatCameraShot>(true);
                    if (focus == null)
                    {
                        Debug.LogWarning("[CameraShotCapture] NOT CAPTURED: " + card.name + " no tiene PlanoFoco.");
                        continue;
                    }
                    CameraOrbitPose close = focus.ToOrbitFrom(card, card.position, card.rotation, TableHeight, FallbackDistance);
                    string id = card.name.ToLowerInvariant().Replace('_', '-');
                    Render(main, close, Path.Combine(outDir, $"{index++:00}-foco-{id}.png"));
                    if (table.HasValue)
                        Render(main, CameraOrbitPose.Lerp(table.Value, close, lean), Path.Combine(outDir, $"{index++:00}-mesa-hacia-{id}.png"));
                    if (boss.HasValue)
                        Render(main, CameraOrbitPose.Lerp(boss.Value, close, balance), Path.Combine(outDir, $"{index++:00}-jefe-apunta-{id}.png"));
                }
                return outDir;
            }
            finally
            {
                for (int i = moved.Count - 1; i >= 0; i--) moved[i].card.SetPositionAndRotation(moved[i].position, moved[i].rotation);
                pose.SetPositionAndRotation(position, rotation);
                main.fieldOfView = fov;
            }
        }

        private static void PlaceCards(List<(Transform card, Vector3 position, Quaternion rotation)> moved)
        {
            BoardSlot[] slots = Object.FindObjectsByType<BoardSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach ((string cardName, BoardSection.Side side, Vector2Int cell) in Placement)
            {
                GameObject card = GameObject.Find(cardName);
                BoardSlot slot = Array.Find(slots, s => s.Section != null && s.Section.SectionSide == side && s.GridPosition == cell);
                if (card == null || slot == null) continue;
                moved.Add((card.transform, card.transform.position, card.transform.rotation));
                card.transform.SetPositionAndRotation(slot.PlacePoint, slot.PlaceRotation);
            }
        }

        public static void Render(Camera camera, CameraOrbitPose pose, string path)
            => Render(camera, pose.Position, pose.Rotation, pose.FieldOfView, path);

        /// <summary>Renders <paramref name="camera"/> from a pose into a PNG with the HUD bands shaded.</summary>
        public static void Render(Camera camera, Vector3 position, Quaternion rotation, float fieldOfView, string path)
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.fieldOfView = fieldOfView;
            foreach (var billboard in Object.FindObjectsByType<DescensoCartas3D.Entorno.MirarCamara>(FindObjectsSortMode.None))
                billboard.transform.rotation = rotation;

            int height = Mathf.RoundToInt(Width * CombatCameraShot.ReferenceHeight / CombatCameraShot.ReferenceWidth);
            var rt = new RenderTexture(Width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previousTarget = camera.targetTexture, previousActive = RenderTexture.active;
            var texture = new Texture2D(Width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, Width, height), 0, 0);
                ShadeHud(texture);
                texture.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Debug.Log("[CameraShotCapture] CAPTURED " + path);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                Object.DestroyImmediate(texture);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        /// <summary>Darkens the HUD bands (banner on top, item hand and title at the bottom) and outlines them.</summary>
        public static void ShadeHud(Texture2D texture)
        {
            int width = texture.width, height = texture.height;
            int bottom = Mathf.RoundToInt(height * CombatCameraShot.BottomReservePx / CombatCameraShot.ReferenceHeight);
            int top = height - Mathf.RoundToInt(height * CombatCameraShot.TopReservePx / CombatCameraShot.ReferenceHeight);
            Color[] pixels = texture.GetPixels();
            var line = new Color(1f, 0.85f, 0.3f);
            for (int y = 0; y < height; y++)
            {
                bool band = y < bottom || y >= top;
                bool edge = y == bottom || y == bottom + 1 || y == top - 1 || y == top - 2;
                if (!band && !edge) continue;
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    pixels[i] = edge ? line : Color.Lerp(pixels[i], Color.black, 0.45f);
                }
            }
            texture.SetPixels(pixels);
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
