using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Capturas de evidencia para las historias visuales: abre <c>MesaAuto</c> y renderiza a PNG (16:9, sin la UI en
    /// overlay) la cámara de juego y primeros planos de piezas del entorno con la misma orientación que esa cámara,
    /// para comparar "antes" y "después" desde el mismo punto de vista. Renderiza con la propia Main Camera (la mueve
    /// y la devuelve a su pose), porque su cielo (<see cref="Skybox"/>), el contorno de tinta y el acabado son
    /// componentes de esa cámara que una copia no hereda. La escena no se guarda. Se usa en batch:
    /// <c>bash Tools/unity-editor.sh -batchmode -quit -projectPath . -executeMethod
    /// DescensoCartas3D.EditorTools.EvidenceCapture.CapturarEntorno -evidenceOut &lt;carpeta&gt; -evidencePrefix &lt;nombre&gt;</c>.
    /// Con <c>-evidenceSecuencia &lt;pieza&gt;</c> (y <c>-evidenceCuadros N</c>, <c>-evidenceFps F</c>) renderiza además N
    /// cuadros seguidos del primer plano de esa pieza, adelantando el tiempo de los efectos animados 1/F s por cuadro:
    /// fija la global <c>_TiempoEvidencia</c>, que los shaders animados suman a <c>_Time.y</c> (en el juego vale 0).
    /// </summary>
    public static class EvidenceCapture
    {
        private const string ScenePath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private const int Width = 1600;
        private const float CloseUpFov = 30f;
        private const float CloseUpMargin = 1.25f;
        private const int SecuenciaCuadros = 24, SecuenciaFps = 24;
        private static readonly int TiempoEvidenciaId = Shader.PropertyToID("_TiempoEvidencia");

        /// <summary>
        /// Piezas del entorno que se fotografían de cerca, por nombre del objeto en la escena, cuando no se pasa
        /// <c>-evidenceTargets nombre1,nombre2</c>.
        /// </summary>
        private static readonly string[] DefaultCloseUps =
        {
            "Roca_Izq_Alta", "Roca_Der_Media", "Roca_Columnata", "Roca_Der_Suelta", "Raiz"
        };

        [MenuItem("Tools/Descenso al Infierno/Evidencia/Capturar entorno de MesaAuto")]
        public static void CapturarEntornoMenu() => CapturarEntorno();

        /// <summary>Punto de entrada de <c>-executeMethod</c>; lee <c>-evidenceOut</c> y <c>-evidencePrefix</c>.</summary>
        public static void CapturarEntorno()
        {
            string outDir = Arg("-evidenceOut") ?? "production/qa/evidence/captura";
            string prefix = Arg("-evidencePrefix") ?? "captura";
            string targets = Arg("-evidenceTargets");
            string[] closeUps = string.IsNullOrWhiteSpace(targets) ? DefaultCloseUps : targets.Split(',');
            // -evidenceTilt x,y,z: inclina cada pieza esos grados antes de fotografiarla (y la devuelve), para ver qué
            // cambia en una pieza que flota (Flotacion la balancea hasta ~1,5 grados) sin entrar en Play.
            Vector3 tilt = ParseVector(Arg("-evidenceTilt"));
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Camera main = Camera.main;
            if (main == null) throw new InvalidOperationException("[EvidenceCapture] MesaAuto no tiene una cámara con la etiqueta MainCamera.");
            // En batch no corre el bucle del editor, así que MirarCamara no orienta sus planos (halos, llamas): se
            // orientan aquí como en Play. Los primeros planos solo trasladan la cámara, así que siguen valiendo.
            foreach (var plano in Object.FindObjectsByType<DescensoCartas3D.Entorno.MirarCamara>(FindObjectsSortMode.None))
                plano.transform.rotation = main.transform.rotation;

            Transform pose = main.transform;
            Vector3 position = pose.position;
            Quaternion rotation = pose.rotation;
            float fov = main.fieldOfView, near = main.nearClipPlane;
            try
            {
                Render(main, Path.Combine(outDir, prefix + "-camara-de-juego.png"));
                foreach (string entry in closeUps)
                {
                    string name = entry.Trim();
                    GameObject target = GameObject.Find(name);
                    if (target == null || !TryBounds(target, out Bounds bounds))
                    {
                        Debug.LogWarning("[EvidenceCapture] NOT CAPTURED: no se encontró una pieza visible llamada " + name);
                        continue;
                    }

                    ApuntarA(main, bounds, rotation);
                    Quaternion targetRotation = target.transform.localRotation;
                    try
                    {
                        target.transform.localRotation = targetRotation * Quaternion.Euler(tilt);
                        Render(main, Path.Combine(outDir, prefix + "-" + name.ToLowerInvariant().Replace('_', '-') + ".png"));
                    }
                    finally
                    {
                        target.transform.localRotation = targetRotation;
                    }
                }
                CapturarSecuencia(main, rotation, outDir, prefix);
            }
            finally
            {
                Shader.SetGlobalFloat(TiempoEvidenciaId, 0f);
                pose.SetPositionAndRotation(position, rotation);
                main.fieldOfView = fov;
                main.nearClipPlane = near;
            }
        }

        /// <summary>Coloca la cámara para un primer plano de <paramref name="bounds"/> con la orientación de juego.</summary>
        private static void ApuntarA(Camera camera, Bounds bounds, Quaternion rotation)
        {
            float radius = bounds.extents.magnitude;
            float distance = radius * CloseUpMargin / Mathf.Sin(CloseUpFov * 0.5f * Mathf.Deg2Rad);
            camera.transform.SetPositionAndRotation(bounds.center - (rotation * Vector3.forward) * distance, rotation);
            camera.fieldOfView = CloseUpFov;
            camera.nearClipPlane = Mathf.Max(0.01f, distance - radius * 2f);
        }

        /// <summary>
        /// Con <c>-evidenceSecuencia pieza1,pieza2</c>: N cuadros seguidos del primer plano de cada pieza, con el tiempo de
        /// los efectos animados adelantado 1/F s por cuadro (<c>-evidenceCuadros</c>, <c>-evidenceFps</c>).
        /// </summary>
        private static void CapturarSecuencia(Camera camera, Quaternion rotation, string outDir, string prefix)
        {
            string piezas = Arg("-evidenceSecuencia");
            if (string.IsNullOrWhiteSpace(piezas)) return;
            int cuadros = int.TryParse(Arg("-evidenceCuadros"), out int n) && n > 0 ? n : SecuenciaCuadros;
            float fps = float.TryParse(Arg("-evidenceFps"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) && f > 0f ? f : SecuenciaFps;
            foreach (string entry in piezas.Split(','))
            {
                string name = entry.Trim();
                GameObject target = GameObject.Find(name);
                if (target == null || !TryBounds(target, out Bounds bounds))
                {
                    Debug.LogWarning("[EvidenceCapture] NOT CAPTURED: no se encontró una pieza visible llamada " + name);
                    continue;
                }
                ApuntarA(camera, bounds, rotation);
                string baseName = prefix + "-secuencia-" + name.ToLowerInvariant().Replace('_', '-');
                for (int i = 0; i < cuadros; i++)
                {
                    Shader.SetGlobalFloat(TiempoEvidenciaId, i / fps);
                    Render(camera, Path.Combine(outDir, $"{baseName}-{i:000}.png"));
                }
            }
        }

        private static void Render(Camera camera, string path)
        {
            int height = Mathf.RoundToInt(Width * 9f / 16f);
            var rt = new RenderTexture(Width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previousTarget = camera.targetTexture, previousActive = RenderTexture.active;
            var texture = new Texture2D(Width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, Width, height), 0, 0);
                texture.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Debug.Log("[EvidenceCapture] CAPTURED " + path);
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

        private static bool TryBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return found;
        }

        private static Vector3 ParseVector(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return Vector3.zero;
            string[] parts = text.Split(',');
            if (parts.Length != 3) throw new ArgumentException("[EvidenceCapture] -evidenceTilt espera tres grados separados por comas: x,y,z");
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            return new Vector3(float.Parse(parts[0], culture), float.Parse(parts[1], culture), float.Parse(parts[2], culture));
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
