using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Captura de la escena VFX_Sample para revisar los efectos fuera del editor.
    ///
    /// - Menú Tools → Descenso al Infierno → VFX → Capturar escena VFX ahora: guarda una imagen por cámara en Docs/VFX.
    /// - Modo petición (lo usa el asistente para iterar): si aparece Temp/VfxCapture/request.txt, el editor refresca
    ///   los assets, espera a que termine la importación y guarda varias imágenes por cámara, separadas en el tiempo,
    ///   en Temp/VfxCapture/. El estado sobrevive a la recarga de scripts gracias a SessionState.
    /// No modifica la escena: renderiza con una cámara temporal que copia los ajustes de cada cámara de la escena.
    /// </summary>
    [InitializeOnLoad]
    public static class VfxSampleCapture
    {
        private const string ScenePath = "Assets/DescensoCartas3D/Scenes/VFX_Sample.unity";
        private const string ReqDir = "Temp/VfxCapture";
        private const string RequestFile = ReqDir + "/request.txt";
        private const string KeyStage = "VfxCapture.Stage";
        private const string KeyId = "VfxCapture.Id";
        private const string KeyFrames = "VfxCapture.Frames";
        private const string KeyInterval = "VfxCapture.Interval";
        private const string KeyWidth = "VfxCapture.Width";

        private static double s_nextPoll;
        private static double s_nextFrame;
        private static int s_frame;
        private static readonly StringBuilder s_report = new StringBuilder();

        static VfxSampleCapture()
        {
            EditorApplication.update -= Update;
            EditorApplication.update += Update;
        }

        [MenuItem("Tools/Descenso al Infierno/VFX/Capturar escena VFX ahora")]
        public static void CaptureNow()
        {
            Directory.CreateDirectory("Docs/VFX");
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                Debug.LogWarning("[VFX captura] Abre la escena VFX_Sample antes de capturar.");
                return;
            }
            foreach (Camera cam in SceneCameras())
                RenderCamera(cam, Path.Combine("Docs/VFX", "unity_" + cam.gameObject.name + ".png"), 1920, 10f);
            File.WriteAllText("Docs/VFX/unity_capture.txt", BuildReport());
            Debug.Log("[VFX captura] Imágenes guardadas en Docs/VFX.");
        }

        private static void Update()
        {
            double now = EditorApplication.timeSinceStartup;
            int stage = SessionState.GetInt(KeyStage, 0);
            try
            {
                if (stage == 0)
                {
                    if (now < s_nextPoll) return;
                    s_nextPoll = now + 0.3;
                    if (!File.Exists(RequestFile)) return;
                    string[] parts = File.ReadAllText(RequestFile).Trim().Split(' ');
                    File.Delete(RequestFile);
                    if (parts.Length > 1 && parts[0] == "dump") { DumpShaderSource(parts[1]); return; }
                    if (parts.Length > 1 && parts[0] == "apply") { ApplyTransforms(parts[1]); return; }
                    SessionState.SetString(KeyId, parts.Length > 0 ? parts[0] : "cap");
                    SessionState.SetInt(KeyFrames, parts.Length > 1 ? int.Parse(parts[1]) : 4);
                    SessionState.SetFloat(KeyInterval, parts.Length > 2 ? float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture) : 0.5f);
                    SessionState.SetInt(KeyWidth, parts.Length > 3 ? int.Parse(parts[3]) : 960);
                    s_nextPoll = now + 0.5;
                    if (parts.Length > 4 && parts[4] == "closescene")
                    {
                        // Antes de que el archivo de escena se reescriba desde fuera: soltar la escena para que Unity
                        // no muestre el diálogo "la escena cambió en disco". Nunca se descartan cambios sin guardar.
                        Scene active = SceneManager.GetActiveScene();
                        string status = "closed";
                        if (active.path == ScenePath && active.isDirty) status = "DIRTY";
                        else if (active.path == ScenePath) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                        File.WriteAllText(Path.Combine(ReqDir, SessionState.GetString(KeyId, "cap") + "_closed.txt"), status);
                        SessionState.SetInt(KeyStage, 10);
                        return;
                    }
                    SessionState.SetInt(KeyStage, 1);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    return;
                }
                if (stage == 10)
                {
                    if (now < s_nextPoll) return;
                    s_nextPoll = now + 0.3;
                    string go = Path.Combine(ReqDir, SessionState.GetString(KeyId, "cap") + "_go.txt");
                    if (!File.Exists(go)) return;
                    File.Delete(go);
                    SessionState.SetInt(KeyStage, 1);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    return;
                }
                if (stage == 1)
                {
                    if (now < s_nextPoll) return;
                    s_nextPoll = now + 0.3;
                    if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                    EnsureScene();
                    s_frame = 0;
                    s_nextFrame = now + 1.0;
                    s_report.Length = 0;
                    SessionState.SetInt(KeyStage, 2);
                    return;
                }
                if (stage == 2)
                {
                    if (now < s_nextFrame) return;
                    string id = SessionState.GetString(KeyId, "cap");
                    int frames = SessionState.GetInt(KeyFrames, 4);
                    int width = SessionState.GetInt(KeyWidth, 960);
                    float simTime = 10f + s_frame * SessionState.GetFloat(KeyInterval, 0.5f);
                    foreach (Camera cam in SceneCameras())
                        RenderCamera(cam, Path.Combine(ReqDir, id + "_" + cam.gameObject.name + "_" + s_frame + ".png"), width, simTime);
                    s_report.AppendLine("frame " + s_frame + " simTime=" + simTime.ToString("F2"));
                    s_frame++;
                    s_nextFrame = now + SessionState.GetFloat(KeyInterval, 0.5f);
                    if (s_frame >= frames)
                    {
                        File.WriteAllText(Path.Combine(ReqDir, id + "_done.txt"), s_report + BuildReport());
                        SessionState.SetInt(KeyStage, 0);
                    }
                }
            }
            catch (Exception e)
            {
                Directory.CreateDirectory(ReqDir);
                File.WriteAllText(Path.Combine(ReqDir, SessionState.GetString(KeyId, "cap") + "_done.txt"), "ERROR " + e);
                SessionState.SetInt(KeyStage, 0);
            }
        }

        private static void DumpShaderSource(string graphPath)
        {
            Directory.CreateDirectory(ReqDir);
            var log = new StringBuilder();
            string result = null;
            try
            {
                foreach (System.Reflection.Assembly asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    System.Type t = asm.GetType("UnityEditor.ShaderGraph.ShaderGraphImporter");
                    if (t == null) continue;
                    var methods = new List<System.Reflection.MethodInfo>(t.GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public));
                    methods.Sort((a, b) => a.GetParameters().Length.CompareTo(b.GetParameters().Length));   // la de 4 parámetros carga el grafo desde la ruta
                    foreach (System.Reflection.MethodInfo mi in methods)
                    {
                        if (mi.Name != "GetShaderText") continue;
                        System.Reflection.ParameterInfo[] ps = mi.GetParameters();
                        log.AppendLine("candidate: " + mi + " params=" + ps.Length);
                        if (ps.Length == 0 || ps[0].ParameterType != typeof(string)) continue;
                        object[] args = new object[ps.Length];
                        args[0] = graphPath;
                        for (int i = 1; i < ps.Length; i++)
                        {
                            System.Type pt = ps[i].ParameterType;
                            if (pt.IsByRef) args[i] = null;
                            else if (pt.Name == "AssetCollection") args[i] = System.Activator.CreateInstance(pt, true);
                            else if (pt.IsEnum) args[i] = System.Enum.Parse(pt, "ForReals");
                            else if (pt.IsValueType) args[i] = System.Activator.CreateInstance(pt);
                            else args[i] = null;
                        }
                        try
                        {
                            object r = mi.Invoke(null, args);
                            if (r is string str && str.Length > 100) { result = str; log.AppendLine("OK via " + mi); break; }
                            log.AppendLine("returned: " + (r == null ? "null" : r.GetType().Name));
                        }
                        catch (System.Exception ex) { log.AppendLine("failed: " + ex.GetBaseException().Message); }
                    }
                    if (result != null) break;
                }
            }
            catch (System.Exception e) { log.AppendLine("ERROR " + e); }
            File.WriteAllText(Path.Combine(ReqDir, "dump_log.txt"), log.ToString());
            File.WriteAllText(Path.Combine(ReqDir, "dump_source.txt"), result ?? "(sin resultado)");
            File.WriteAllText(Path.Combine(ReqDir, "dump_done.txt"), "ok");
        }

        /// <summary>
        /// Aplica posiciones/escalas/rotaciones y visibilidad a objetos de la escena abierta, con Undo y sin guardar.
        /// Así se actualiza la escena aunque tenga cambios sin guardar del usuario (no se reescribe el archivo).
        /// Formato de cada línea: nombre px py pz sx sy sz rx ry rz activo(1/0)
        /// </summary>
        private static void ApplyTransforms(string file)
        {
            Directory.CreateDirectory(ReqDir);
            var log = new StringBuilder();
            try
            {
                Scene scene = SceneManager.GetSceneByPath(ScenePath);
                if (!scene.IsValid() || !scene.isLoaded) { log.AppendLine("ERROR escena no abierta"); }
                else
                {
                    var byName = new Dictionary<string, GameObject>();
                    foreach (GameObject root in scene.GetRootGameObjects())
                        foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                            if (!byName.ContainsKey(tr.gameObject.name)) byName[tr.gameObject.name] = tr.gameObject;
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    foreach (string raw in File.ReadAllLines(file))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        string[] p = line.Split(' ');
                        if (!byName.TryGetValue(p[0], out GameObject go)) { log.AppendLine("no existe: " + p[0]); continue; }
                        Undo.RecordObject(go.transform, "VFX: aplicar transformaciones");
                        go.transform.localPosition = new Vector3(float.Parse(p[1], inv), float.Parse(p[2], inv), float.Parse(p[3], inv));
                        go.transform.localScale = new Vector3(float.Parse(p[4], inv), float.Parse(p[5], inv), float.Parse(p[6], inv));
                        go.transform.localEulerAngles = new Vector3(float.Parse(p[7], inv), float.Parse(p[8], inv), float.Parse(p[9], inv));
                        bool active = p[10] == "1";
                        if (go.activeSelf != active) { Undo.RecordObject(go, "VFX: visibilidad"); go.SetActive(active); }
                        log.AppendLine("ok: " + p[0]);
                    }
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }
            catch (Exception e) { log.AppendLine("ERROR " + e); }
            File.WriteAllText(Path.Combine(ReqDir, "apply_done.txt"), log.ToString());
        }

        private static void EnsureScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path == ScenePath && active.isDirty) return;   // never discard the user's unsaved changes
            if (active.path == ScenePath || !active.isDirty)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        private static List<Camera> SceneCameras()
        {
            var list = new List<Camera>();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded) return list;
            foreach (GameObject root in scene.GetRootGameObjects())
                list.AddRange(root.GetComponentsInChildren<Camera>(false));
            list.Sort((a, b) => string.CompareOrdinal(a.gameObject.name, b.gameObject.name));
            return list;
        }

        /// <summary>Renderiza una cámara de la escena a PNG (16:9) con _Time fijo en simTime segundos.</summary>
        public static void RenderCamera(Camera source, string path, int width, float simTime)
        {
            int height = Mathf.RoundToInt(width * 9f / 16f);
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("VfxCaptureCam") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture prevActive = RenderTexture.active;
            try
            {
                Camera cam = go.AddComponent<Camera>();
                cam.CopyFrom(source);
                cam.rect = new Rect(0, 0, 1, 1);
                cam.targetTexture = rt;
                // En modo edición Unity no avanza _Time al renderizar desde script y lo reescribe al preparar la cámara:
                // lo fijamos con un CommandBuffer que se ejecuta después de esa preparación.
                var cb = new UnityEngine.Rendering.CommandBuffer { name = "VfxCaptureTime" };
                cb.SetGlobalVector("_Time", new Vector4(simTime / 20f, simTime, simTime * 2f, simTime * 3f));
                cb.SetGlobalVector("_SinTime", new Vector4(Mathf.Sin(simTime / 8f), Mathf.Sin(simTime / 4f), Mathf.Sin(simTime / 2f), Mathf.Sin(simTime)));
                cb.SetGlobalVector("_CosTime", new Vector4(Mathf.Cos(simTime / 8f), Mathf.Cos(simTime / 4f), Mathf.Cos(simTime / 2f), Mathf.Cos(simTime)));
                cam.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque, cb);
                cam.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardAlpha, cb);
                cam.Render();
                cam.RemoveAllCommandBuffers();
                cb.Release();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            finally
            {
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static string BuildReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Captura: " + DateTime.Now.ToString("s") + "  escena activa: " + SceneManager.GetActiveScene().path + "  colorSpace: " + PlayerSettings.colorSpace);
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Material mat = r.sharedMaterial;
                if (mat == null || mat.shader == null || !mat.shader.name.StartsWith("Descenso/VFX")) continue;
                var mf = r.GetComponent<MeshFilter>();
                string mesh = mf == null || mf.sharedMesh == null ? "MESH NULL" : mf.sharedMesh.name;
                string err = ShaderUtil.ShaderHasError(mat.shader) ? " SHADER_ERROR" : "";
                foreach (ShaderMessage m in ShaderUtil.GetShaderMessages(mat.shader))
                    if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) err += " | " + m.message + " (línea " + m.line + ")";
                string meshInfo = "";
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Columna"))
                {
                    Mesh mm = mf.sharedMesh; Vector2[] uv = mm.uv;
                    float minU = 9, maxU = -9, minV = 9, maxV = -9;
                    foreach (Vector2 q in uv) { minU = Mathf.Min(minU, q.x); maxU = Mathf.Max(maxU, q.x); minV = Mathf.Min(minV, q.y); maxV = Mathf.Max(maxV, q.y); }
                    meshInfo = " verts=" + mm.vertexCount + " uvs=" + uv.Length + " u[" + minU.ToString("F2") + "," + maxU.ToString("F2") + "] v[" + minV.ToString("F2") + "," + maxV.ToString("F2") + "] tris=" + (mm.triangles.Length / 3) + " bounds=" + mm.bounds.size;
                    // muestra de UV a lo largo del eje (primer vértice de cada anillo)
                    var sbv = new StringBuilder();
                    for (int i = 0; i < uv.Length; i += Mathf.Max(1, uv.Length / 12)) sbv.Append(uv[i].x.ToString("F2") + "/" + uv[i].y.ToString("F2") + " ");
                    meshInfo += " muestraUV=" + sbv;
                }
                sb.AppendLine(r.name + ": mesh=" + mesh + " mat=" + mat.name + " shader=" + mat.shader.name + err + meshInfo);
            }
            return sb.ToString();
        }
    }
}
