using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// DAI-41: crea el prefab <c>Resources/UI/Belmont/BotonCerrar</c> (la [X]) y lo pone, con su <see cref="ModalDismiss"/>,
    /// en seis prefabs: VentanaTirada, ConfirmacionObjeto, DetalleCarta y OfertaObjetos (esta además con el botón VER
    /// RECOMPENSA), en <c>Resources/UI</c>, y MenuPausa y Opciones, en <c>Prefabs/UI/Menus</c> (ahí el
    /// <see cref="ModalDismiss"/> va en <c>Velo_Darken</c>, y <c>Panel/Fondo</c> pasa a recibir raycasts para que un clic
    /// dentro del panel no cuente como afuera; eso se hace solo la vez que se añade el componente).
    /// Las instancias de las escenas heredan los cambios del prefab. Idempotente: solo añade lo que falta y nunca
    /// toca lo que ya existe, así que lo retocado en el Inspector se respeta. Batch:
    /// <c>-executeMethod DescensoCartas3D.EditorTools.ModalDismissInstaller.AplicarBatch</c>.
    /// </summary>
    public static class ModalDismissInstaller
    {
        private const string UiFolder = "Assets/DescensoCartas3D/Resources/UI/";
        private const string MenusFolder = "Assets/DescensoCartas3D/Prefabs/UI/Menus/";
        private const string BotonPath = UiFolder + "Belmont/BotonCerrar.prefab";
        private const string PlacaPath = UiFolder + "Belmont/Plate_Dark.png";
        private const string FuentePath = "Assets/DescensoCartas3D/Resources/Fonts/CinzelDecorative-Bold.ttf";
        private const string NombreBoton = "BotonCerrar";

        // Valores de partida de la [X] (se editan en el prefab). 60 unidades del canvas de 1600 x 900 = 60 px a 1600x900
        // y unos 96 px a 3440x1440, un blanco cómodo para el ratón.
        private static readonly Vector2 TamBoton = new Vector2(60f, 60f);
        private const float Margen = 16f;
        private const int TamTexto = 34;
        private static readonly Color ColorPlaca = new Color(0.62f, 0.12f, 0.16f, 0.96f);
        private static readonly Color ColorTexto = new Color(0.955f, 0.905f, 0.81f, 1f);

        private struct Ventana
        {
            /// <summary>Ruta completa del prefab.</summary>
            public string Path;
            /// <summary>Hijo del prefab que lleva el <see cref="ModalDismiss"/> (el velo que recibe el clic); vacío = la raíz.</summary>
            public string Velo;
            /// <summary>Hijo del prefab donde va la [X] (esquina del panel); vacío = la propia raíz.</summary>
            public string Panel;
            /// <summary>Gráfico del panel que pasa a recibir raycasts al añadir el componente (vacío = ninguno).</summary>
            public string FondoRaycast;
            public bool Obligatoria;
            public bool Escape;
        }

        private static readonly Ventana[] Ventanas =
        {
            new Ventana { Path = UiFolder + "VentanaTirada.prefab", Panel = "Marco", Escape = true },
            new Ventana { Path = UiFolder + "ConfirmacionObjeto.prefab", Panel = "Marco", Escape = true },
            new Ventana { Path = UiFolder + "DetalleCarta.prefab", Panel = "Content" },
            new Ventana { Path = UiFolder + "OfertaObjetos.prefab", Panel = "", Obligatoria = true, Escape = true },
            // Pausa y Opciones: Escape ya lo atiende MenuEscapeKey, así que closeWithEscape queda apagado.
            new Ventana { Path = MenusFolder + "MenuPausa.prefab", Velo = "Velo_Darken", Panel = "Panel", FondoRaycast = "Panel/Fondo" },
            new Ventana { Path = MenusFolder + "Opciones.prefab", Velo = "Velo_Darken", Panel = "Panel", FondoRaycast = "Panel/Fondo" },
        };

        [MenuItem("Tools/Descenso al Infierno/UI/Añadir cierre [X] a las ventanas")]
        public static void AplicarMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Aplicar();
        }

        /// <summary>Entrada para -executeMethod.</summary>
        public static void AplicarBatch() => Aplicar();

        private static void Aplicar()
        {
            bool creado = CrearBoton();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var boton = AssetDatabase.LoadAssetAtPath<GameObject>(BotonPath);
            int cambiadas = 0;
            if (boton != null)
                foreach (Ventana ventana in Ventanas)
                    if (Instalar(ventana, boton)) cambiadas++;
            AssetDatabase.SaveAssets();
            Debug.Log($"[ModalDismissInstaller] BotonCerrar {(creado ? "creado" : "ya estaba")}; ventanas cambiadas: {cambiadas} de {Ventanas.Length}.");
        }

        private static bool CrearBoton()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BotonPath) != null) return false;
            var root = new GameObject(NombreBoton, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(CombatButtonFx));
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = TamBoton;
            var plate = root.GetComponent<Image>();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlacaPath);
            plate.sprite = sprite;
            if (sprite != null && sprite.border.sqrMagnitude > 0f) plate.type = Image.Type.Sliced;
            plate.color = ColorPlaca;
            root.GetComponent<Button>().targetGraphic = plate;

            var label = new GameObject("Etiqueta", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var labelRect = (RectTransform)label.transform;
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            var text = label.GetComponent<Text>();
            var font = AssetDatabase.LoadAssetAtPath<Font>(FuentePath);
            if (font != null) text.font = font;
            text.text = "X";
            text.fontSize = TamTexto;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = ColorTexto;
            text.raycastTarget = false;

            PrefabUtility.SaveAsPrefabAsset(root, BotonPath);
            Object.DestroyImmediate(root);
            return true;
        }

        private static bool Instalar(Ventana ventana, GameObject botonPrefab)
        {
            string path = ventana.Path;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed = false;
                Transform veloTransform = string.IsNullOrEmpty(ventana.Velo) ? root.transform : root.transform.Find(ventana.Velo);
                if (veloTransform == null)
                {
                    Debug.LogWarning($"[ModalDismissInstaller] {path} no tiene {ventana.Velo}: sin cierre.");
                    return false;
                }
                var dismiss = veloTransform.GetComponent<ModalDismiss>();
                if (dismiss == null)
                {
                    dismiss = veloTransform.gameObject.AddComponent<ModalDismiss>();
                    var so = new SerializedObject(dismiss);
                    so.FindProperty("mandatory").boolValue = ventana.Obligatoria;
                    so.FindProperty("closeWithEscape").boolValue = ventana.Escape;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                    // Solo en esta pasada: el panel pasa a recibir el clic, para que dentro no cuente como afuera.
                    if (!string.IsNullOrEmpty(ventana.FondoRaycast))
                    {
                        Transform fondo = root.transform.Find(ventana.FondoRaycast);
                        var graphic = fondo != null ? fondo.GetComponent<Graphic>() : null;
                        if (graphic != null) graphic.raycastTarget = true;
                    }
                }

                Transform panel = string.IsNullOrEmpty(ventana.Panel) ? root.transform : root.transform.Find(ventana.Panel);
                if (panel == null)
                {
                    Debug.LogWarning($"[ModalDismissInstaller] {path} no tiene {ventana.Panel}: sin [X].");
                    return changed && Guardar(root, path);
                }

                Transform close = panel.Find(NombreBoton);
                if (close == null)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(botonPrefab, panel);
                    var rect = (RectTransform)instance.transform;
                    // Centrada sobre la esquina del panel, para no pisar lo que hay dentro (ATACAR, el título de la
                    // pausa). La recompensa no tiene panel: va dentro de la esquina de la pantalla.
                    rect.anchorMin = rect.anchorMax = Vector2.one;
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.anchoredPosition = string.IsNullOrEmpty(ventana.Panel)
                        ? new Vector2(-Margen, -Margen) - TamBoton * 0.5f
                        : Vector2.zero;
                    instance.transform.SetAsLastSibling();
                    close = instance.transform;
                    changed = true;
                }

                var dismissSo = new SerializedObject(dismiss);
                SerializedProperty button = dismissSo.FindProperty("closeButton");
                if (button.objectReferenceValue == null)
                {
                    button.objectReferenceValue = close.GetComponent<Button>();
                    dismissSo.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }

                if (path.EndsWith("OfertaObjetos.prefab") && CrearVerRecompensa(root)) changed = true;
                return changed && Guardar(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>El botón VER RECOMPENSA: copia de Confirmar (mismo estilo), abajo al centro y apagado hasta que la oferta se esconde.</summary>
        private static bool CrearVerRecompensa(GameObject root)
        {
            if (root.transform.Find(CombatItemOfferUI.ShowButtonName) != null) return false;
            Transform confirm = root.transform.Find("Confirmar");
            if (confirm == null) return false;
            GameObject copy = Object.Instantiate(confirm.gameObject, root.transform, false);
            copy.name = CombatItemOfferUI.ShowButtonName;
            var rect = (RectTransform)copy.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 70f);
            Text label = copy.GetComponentInChildren<Text>(true);
            if (label != null) label.text = "VER RECOMPENSA";
            copy.GetComponent<Button>().interactable = true;
            copy.SetActive(false);
            return true;
        }

        private static bool Guardar(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            return true;
        }
    }
}
