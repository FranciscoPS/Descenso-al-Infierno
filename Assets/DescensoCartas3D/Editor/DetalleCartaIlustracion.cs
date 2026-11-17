using System.IO;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Deja el prefab de la carta en grande (Resources/UI/DetalleCarta) con el marco de la carta, la ilustración del
    /// personaje en su ventana y una caja oscura para la habilidad. Se aplica una sola vez: si el prefab ya tiene su
    /// componente CombatCardDetailView no se toca, así lo que muevas después a mano se respeta.
    /// </summary>
    public static class DetalleCartaIlustracion
    {
        private const string PrefabPath = UIPrefabBuilder.PrefabFolder + "/DetalleCarta.prefab";
        private const string FramePath = "Assets/DescensoCartas3D/Sprites/CartaFondo.png";
        private const string PlatePath = UIPrefabBuilder.PrefabFolder + "/Belmont/Plate_Dark.png";

        // Dónde quedan, en el arte del marco (fracciones de su ancho y de su alto desde abajo), la ventana grande y
        // la pestaña del nombre.
        private static readonly Rect Ventana = Rect.MinMaxRect(0.115f, 0.08f, 0.885f, 0.781f);
        private static readonly Rect Pestana = Rect.MinMaxRect(0.285f, 0.785f, 0.72f, 0.929f);

        [MenuItem("Tools/Descenso al Infierno/UI/Poner la ilustración en la carta en grande")]
        public static void Aplicar()
        {
            if (!File.Exists(PrefabPath)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                if (root.GetComponentInChildren<CombatCardDetailView>(true) != null) return;
                Transform column = root.transform.Find("Content/CardColumn");
                if (column == null) return;

                var frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
                var plate = AssetDatabase.LoadAssetAtPath<Sprite>(PlatePath);
                Image columnImage = column.GetComponent<Image>();
                if (columnImage != null && frame != null)
                {
                    columnImage.sprite = frame;
                    columnImage.type = Image.Type.Simple;
                    columnImage.color = Color.white;
                }

                // Ventana: recorta la ilustración al hueco del marco. La ilustración la llena a lo ancho.
                RectTransform window = Hueco(column, "Ventana", Ventana);
                window.gameObject.AddComponent<RectMask2D>();
                window.SetSiblingIndex(0);
                RectTransform art = Hueco(window, "Ilustracion", Rect.MinMaxRect(0f, 0f, 1f, 1f));
                Image artImage = art.gameObject.AddComponent<Image>();
                artImage.raycastTarget = false;
                artImage.preserveAspect = true;
                artImage.enabled = false;
                var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = 612f / 861f;

                Image namePlate = Hueco(column, "Placa_Nombre", Pestana).gameObject.AddComponent<Image>();
                Plate(namePlate, plate, 0.9f);
                namePlate.transform.SetSiblingIndex(1);

                Image box = Hueco(column, "Caja_Habilidad", Rect.MinMaxRect(Ventana.xMin, Ventana.yMin, Ventana.xMax, 0.42f)).gameObject.AddComponent<Image>();
                Plate(box, plate, 0.92f);
                box.transform.SetSiblingIndex(2);

                // Los textos que ya existían se recolocan: nombre y rol en la pestaña, lo demás en la caja.
                Place(column, "Name", new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(250f, 56f), 12);
                Place(column, "Role", new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(250f, 30f), 10);
                Place(column, "Attack", new Vector2(0.5f, 0f), new Vector2(0f, 264f), new Vector2(430f, 34f), 12);
                Place(column, "AbilityName", new Vector2(0.5f, 0f), new Vector2(0f, 226f), new Vector2(430f, 42f), 14);
                Place(column, "AbilityDescription", new Vector2(0.5f, 0f), new Vector2(0f, 146f), new Vector2(420f, 112f), 12);
                Place(column, "Cooldown", new Vector2(0.5f, 0f), new Vector2(0f, 72f), new Vector2(430f, 28f), 10);

                var view = root.AddComponent<CombatCardDetailView>();
                view.ilustracion = artImage;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[UI] Ilustración añadida a " + PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static RectTransform Hueco(Transform parent, string name, Rect anchors)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchors.min;
            rect.anchorMax = anchors.max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Plate(Image image, Sprite plate, float alpha)
        {
            image.sprite = plate;
            image.type = plate != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = plate != null ? new Color(1f, 1f, 1f, alpha) : new Color(0.05f, 0.02f, 0.04f, alpha);
            image.raycastTarget = false;
        }

        /// <summary>Centra un texto en un punto respecto al borde de arriba (anchor.y = 1) o de abajo (0) de la columna.</summary>
        private static void Place(Transform column, string name, Vector2 anchor, Vector2 position, Vector2 size, int minimumFont)
        {
            var rect = column.Find(name) as RectTransform;
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.SetAsLastSibling();
            Text text = rect.GetComponent<Text>();
            if (text == null) return;
            // El tamaño de letra del prefab es el máximo: si el texto no cabe en su caja, encoge hasta el mínimo.
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = Mathf.Min(minimumFont, text.fontSize);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }
}
