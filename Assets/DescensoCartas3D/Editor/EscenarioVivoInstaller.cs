using System.Collections.Generic;
using DescensoCartas3D.Combat;
using DescensoCartas3D.Entorno;
using DescensoCartas3D.Vfx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Lo pedido el 24-11-2026 para que la mesa se sienta viva, aplicado de una vez (solo lo que falte, así que repetirlo no
    /// cambia nada y lo retocado después en el Inspector se respeta):
    /// <list type="bullet">
    /// <item>efectos con volumen que falten: las cadenas en X del Juez (<c>Vol_Cadenas</c>, en el catálogo como candado),
    /// las grietas de la isla y el trozo de borde que cae;</item>
    /// <item><c>Isla.prefab</c>: el grupo de grietas apagado y la <see cref="EscaladaJuez"/> que parte la isla en la
    /// segunda fase del Juez y pasa los braseros cian a carmesí;</item>
    /// <item><c>MesaAuto</c>: <c>Flotacion_Isla</c> (<see cref="IslaFlotante"/>), que mece despacio la isla con el tablero,
    /// las cartas y el Juez;</item>
    /// <item><c>Casilla.prefab</c>: el halo de las casillas especiales late más visible (lo demás del latido son campos
    /// nuevos de BoardSlot con sus valores por defecto);</item>
    /// <item><c>TooltipPalabraClave</c>: el dibujo pasa a un contenedor que gira según la sección de la carta;</item>
    /// <item><c>DetalleCarta</c>: las cadenas sobre el botón Mover (<see cref="CombatCadenasBotonView"/>).</item>
    /// </list>
    /// Batch: <c>-executeMethod DescensoCartas3D.EditorTools.EscenarioVivoInstaller.AplicarBatch</c>.
    /// </summary>
    public static class EscenarioVivoInstaller
    {
        private const string ScenePath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private const string TooltipPath = "Assets/DescensoCartas3D/Resources/UI/TooltipPalabraClave.prefab";
        private const string DetallePath = "Assets/DescensoCartas3D/Resources/UI/DetalleCarta.prefab";
        private const string CasillaPath = "Assets/DescensoCartas3D/Prefabs/Casilla.prefab";
        private const string CadenasPath = "Assets/DescensoCartas3D/Prefabs/Vfx/Volumen/Vol_Cadenas.prefab";
        private const string RutaBotonMover = "Content/ActionsColumn/Move";
        private const string NombreFlotacion = "Flotacion_Isla";

        // Halo de las casillas especiales: valores de antes y de ahora.
        private const float HaloBajoViejo = 0.16f, HaloAltoViejo = 0.4f;
        private const float HaloBajoNuevo = 0.1f, HaloAltoNuevo = 0.75f;
        /// <summary>Lo que la imagen de las cadenas sobresale del botón Mover por cada lado (unidades del canvas): ahí van las estacas.</summary>
        private static readonly Vector2 MargenCadenas = new Vector2(30f, 24f);
        /// <summary>Alto del botón Mover en la escena de sus cadenas: el de la primera versión y el de ahora.</summary>
        private const float AltoViejo = 0.3f, AltoNuevo = 0.8f;
        /// <summary>Vaivén de la isla ahora (metros hacia cada lado, segundos por ciclo).</summary>
        private const float AmplitudNueva = 0.15f, PeriodoNuevo = 9f;
        /// <summary>Vaivenes de versiones anteriores que el instalador actualiza (los retoques a mano se respetan).</summary>
        private static readonly Vector2[] VaivenesViejos = { new Vector2(0.1f, 14f), new Vector2(0.15f, 12f) };

        private static bool VaivenViejo(float amplitud, float periodo)
        {
            foreach (Vector2 v in VaivenesViejos)
                if (Igual(amplitud, v.x) && Igual(periodo, v.y)) return true;
            return false;
        }

        [MenuItem("Tools/Descenso al Infierno/Escenario vivo: isla que flota, fase 2, cadenas, casillas y tooltip")]
        public static void AplicarMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Aplicar();
        }

        /// <summary>Entrada para -executeMethod.</summary>
        public static void AplicarBatch() => Aplicar();

        private static void Aplicar()
        {
            VfxVolumenBuilder.CrearFaltantes();
            bool isla = VfxVolumenBuilder.InstalarEscaladaEnIsla();
            bool casilla = AvivarHaloDeCasilla();
            bool tooltip = OrientarTooltip();
            bool cadenas = EncadenarBotonMover();
            AssetDatabase.SaveAssets();
            bool flota = HacerFlotarLaIsla();
            Debug.Log($"[EscenarioVivoInstaller] isla que se parte {(isla ? "instalada" : "sin cambios")}; halo de casillas {(casilla ? "avivado" : "sin cambios")}; " +
                      $"tooltip {(tooltip ? "orientable" : "sin cambios")}; cadenas en Mover {(cadenas ? "puestas" : "sin cambios")}; isla flotante {(flota ? "instalada" : "sin cambios")}.");
        }

        private static bool Igual(float a, float b) => Mathf.Abs(a - b) < 1e-4f;

        private static bool AvivarHaloDeCasilla()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(CasillaPath);
            try
            {
                var slot = root.GetComponent<BoardSlot>();
                if (slot == null) return false;
                var so = new SerializedObject(slot);
                SerializedProperty bajo = so.FindProperty("auraAlphaLow");
                SerializedProperty alto = so.FindProperty("auraAlphaHigh");
                if (bajo == null || alto == null || !Igual(bajo.floatValue, HaloBajoViejo) || !Igual(alto.floatValue, HaloAltoViejo)) return false;
                bajo.floatValue = HaloBajoNuevo;
                alto.floatValue = HaloAltoNuevo;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, CasillaPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Mete todo el dibujo del tooltip en un contenedor "Dibujo" del tamaño del panel (así gira alrededor de su centro),
        /// marca como derechos el retrato del Juez, su marco y la carta del héroe, y como piezas del Juez (que se achican de
        /// lado) el retrato y el marco. Completa lo que falte.
        /// </summary>
        private static bool OrientarTooltip()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(TooltipPath);
            try
            {
                var view = root.GetComponent<CombatKeywordTooltipView>();
                if (view == null) return false;
                bool cambio = false;
                if (view.dibujo == null)
                {
                    var dibujo = new GameObject("Dibujo", typeof(RectTransform));
                    dibujo.layer = root.layer;
                    var rect = (RectTransform)dibujo.transform;
                    rect.SetParent(root.transform, false);
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = Vector2.zero;
                    var hijos = new List<Transform>();
                    foreach (Transform hijo in root.transform)
                        if (hijo != rect) hijos.Add(hijo);
                    foreach (Transform hijo in hijos) hijo.SetParent(rect, false);
                    rect.SetAsFirstSibling();
                    view.dibujo = rect;
                    view.derechos = Piezas(rect, "Jefe", "Marco", "Heroe");
                    cambio = true;
                }
                if (view.jefe == null || view.jefe.Length == 0)
                {
                    view.jefe = Piezas(view.dibujo, "Jefe", "Marco");
                    cambio |= view.jefe.Length > 0;
                }
                if (cambio) PrefabUtility.SaveAsPrefabAsset(root, TooltipPath);
                return cambio;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static RectTransform[] Piezas(Transform padre, params string[] nombres)
        {
            var piezas = new List<RectTransform>();
            foreach (string nombre in nombres)
                if (padre.Find(nombre) is RectTransform pieza) piezas.Add(pieza);
            return piezas.ToArray();
        }

        /// <summary>La imagen de las cadenas sobre el botón Mover, algo más grande que él, apagada hasta que el héroe esté encadenado.</summary>
        private static bool EncadenarBotonMover()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(DetallePath);
            try
            {
                Transform move = root.transform.Find(RutaBotonMover);
                var detail = root.GetComponentInChildren<CombatCardDetailView>(true);
                if (move == null || detail == null)
                {
                    Debug.LogWarning("[EscenarioVivoInstaller] DetalleCarta no tiene " + RutaBotonMover);
                    return false;
                }
                var cadenas = AssetDatabase.LoadAssetAtPath<GameObject>(CadenasPath);
                Transform existente = move.Find("Cadenas");
                if (existente != null)
                {
                    var vista = existente.GetComponent<CombatCadenasBotonView>();
                    if (vista == null) return false;
                    bool cambio = false;
                    if (detail.cadenasMover == null)
                    {
                        detail.cadenasMover = vista;
                        cambio = true;
                    }
                    // La primera versión dibujaba los eslabones demasiado gruesos para el botón.
                    if (Igual(vista.altoBotonEnMundo, AltoViejo))
                    {
                        vista.altoBotonEnMundo = AltoNuevo;
                        cambio = true;
                    }
                    if (cambio) PrefabUtility.SaveAsPrefabAsset(root, DetallePath);
                    return cambio;
                }

                var go = new GameObject("Cadenas", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage), typeof(CombatCadenasBotonView));
                go.layer = move.gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(move, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.offsetMin = -MargenCadenas;
                rect.offsetMax = MargenCadenas;
                var imagen = go.GetComponent<RawImage>();
                imagen.raycastTarget = false;
                imagen.enabled = false;
                var view = go.GetComponent<CombatCadenasBotonView>();
                view.boton = (RectTransform)move;
                view.cadenas = cadenas != null ? cadenas.GetComponent<VfxCadenas>() : null;
                detail.cadenasMover = view;
                PrefabUtility.SaveAsPrefabAsset(root, DetallePath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// En MesaAuto, un objeto <c>Flotacion_Isla</c> en el centro de la mesa con <see cref="IslaFlotante"/>: mueve juntos
        /// la isla del entorno, el tablero, la mano de cartas, el Juez y el modelo antiguo de la mesa.
        /// </summary>
        private static bool HacerFlotarLaIsla()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject existente = null;
            var piezas = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == NombreFlotacion) existente = root;
                else if (root.name == "Entorno_Abismo")
                {
                    Transform isla = root.transform.Find("Isla");
                    if (isla != null) piezas.Add(isla);
                }
                else if (root.name == "Tablero" || root.name == "Mano" || root.name == "Jefe" || root.name == "MapModel") piezas.Add(root.transform);
            }
            if (existente != null)
            {
                // Las versiones anteriores flotaban menos o más despacio (10 cm cada 14 s, luego 15 cm cada 12 s).
                var vieja = existente.GetComponent<IslaFlotante>();
                if (vieja == null || !VaivenViejo(vieja.amplitud, vieja.periodo)) return false;
                vieja.amplitud = AmplitudNueva;
                vieja.periodo = PeriodoNuevo;
                EditorUtility.SetDirty(vieja);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return true;
            }
            if (piezas.Count == 0)
            {
                Debug.LogWarning("[EscenarioVivoInstaller] MesaAuto no tiene isla, tablero ni mano que hacer flotar.");
                return false;
            }
            var go = new GameObject(NombreFlotacion);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = Vector3.zero;
            var flota = go.AddComponent<IslaFlotante>();
            flota.piezas = piezas.ToArray();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return true;
        }
    }
}
