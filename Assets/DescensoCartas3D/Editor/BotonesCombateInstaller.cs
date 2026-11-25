using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Dos ajustes de la UI de combate pedidos el 24-11-2026, aplicados a los prefabs de Resources/UI:
    /// <list type="bullet">
    /// <item>TERMINAR TURNO (la acción de contexto de <c>ManoObjetos</c>) pasa de 244 × 58 con texto de 15 a un botón
    /// grande, con el texto ajustado al ancho (también dice CONFIRMAR TIRADA y CANCELAR);</item>
    /// <item>el botón Habilidad de <c>DetalleCarta</c> recibe un chip <c>Recarga</c> (<see cref="CombatRecargaView"/>)
    /// con el reloj de arena y los turnos que faltan, el mismo lenguaje que el chip de la placa del héroe.</item>
    /// </list>
    /// Solo cambia lo que conserva los valores viejos y solo crea el chip si falta: repetirlo no cambia nada y lo que
    /// se retoque después en el Inspector se respeta. Batch:
    /// <c>-executeMethod DescensoCartas3D.EditorTools.BotonesCombateInstaller.AplicarBatch</c>.
    /// </summary>
    public static class BotonesCombateInstaller
    {
        private const string ManoPath = "Assets/DescensoCartas3D/Resources/UI/ManoObjetos.prefab";
        private const string DetallePath = "Assets/DescensoCartas3D/Resources/UI/DetalleCarta.prefab";
        private const string IconoRecargaPath = "Assets/DescensoCartas3D/Resources/UI/Iconos/Icono_Hourglass.png";
        private const string FuenteNumerosPath = "Assets/DescensoCartas3D/Resources/Fonts/CinzelDecorative-Bold.ttf";
        private const string RutaBotonHabilidad = "Content/ActionsColumn/Ability";
        private const string NombreRecarga = "Recarga";

        // TERMINAR TURNO: tamaños de antes y de ahora (panel, botón dentro del panel y texto).
        private static readonly Vector2 PanelViejo = new Vector2(244f, 58f);
        private static readonly Vector2 PanelNuevo = new Vector2(356f, 90f);
        private static readonly Vector2 BotonViejo = new Vector2(234f, 48f);
        private static readonly Vector2 BotonNuevo = new Vector2(344f, 78f);
        private const int TextoViejo = 15;
        private const int TextoNuevo = 28;
        private const int TextoMinimo = 16;

        // Chip de recarga: mismo morado, reloj y número que el chip de la placa del héroe (PlacaEstadoHeroe/CooldownChip).
        private static readonly Color ColorChip = new Color(0.52f, 0.28f, 0.74f, 0.95f);
        private static readonly Color ColorIcono = new Color(0.96f, 0.9f, 1f, 1f);
        private static readonly Color ColorNumero = new Color(0.955f, 0.905f, 0.81f, 1f);
        private static readonly Color ColorTinta = new Color(0.04f, 0.018f, 0.035f, 0.95f);
        private static readonly Vector2 TamChip = new Vector2(104f, 58f);
        /// <summary>El centro del chip queda un poco dentro de la esquina superior derecha del botón, como una insignia.</summary>
        private static readonly Vector2 PosChip = new Vector2(-18f, -14f);
        private const float TamIcono = 40f;
        private const int TextoChip = 38;

        [MenuItem("Tools/Descenso al Infierno/UI/Agrandar TERMINAR TURNO y poner la recarga en Habilidad")]
        public static void AplicarMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Aplicar();
        }

        /// <summary>Entrada para -executeMethod.</summary>
        public static void AplicarBatch() => Aplicar();

        private static void Aplicar()
        {
            bool boton = AgrandarTerminarTurno();
            bool recarga = PonerRecargaEnHabilidad();
            AssetDatabase.SaveAssets();
            Debug.Log($"[BotonesCombateInstaller] TERMINAR TURNO {(boton ? "agrandado" : "sin cambios")}; recarga en Habilidad {(recarga ? "creada" : "sin cambios")}.");
        }

        private static bool Igual(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 0.25f;

        private static bool AgrandarTerminarTurno()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ManoPath);
            try
            {
                var view = root.GetComponent<CombatItemHandView>();
                if (view == null || view.contextPanel == null || view.contextButton == null) return false;
                bool changed = false;
                if (Igual(view.contextPanel.sizeDelta, PanelViejo))
                {
                    view.contextPanel.sizeDelta = PanelNuevo;
                    changed = true;
                }
                var button = view.contextButton.transform as RectTransform;
                if (button != null && Igual(button.sizeDelta, BotonViejo))
                {
                    button.sizeDelta = BotonNuevo;
                    changed = true;
                }
                Text label = view.contextLabel != null ? view.contextLabel : view.contextButton.GetComponentInChildren<Text>(true);
                if (label != null && label.fontSize == TextoViejo)
                {
                    // El texto cambia (TERMINAR TURNO, CONFIRMAR TIRADA, CANCELAR): crece hasta el tamaño nuevo y se
                    // encoge solo si no cabe.
                    label.fontSize = TextoNuevo;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = TextoMinimo;
                    label.resizeTextMaxSize = TextoNuevo;
                    changed = true;
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, ManoPath);
                return changed;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool PonerRecargaEnHabilidad()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(DetallePath);
            try
            {
                Transform ability = root.transform.Find(RutaBotonHabilidad);
                if (ability == null)
                {
                    Debug.LogWarning("[BotonesCombateInstaller] DetalleCarta no tiene " + RutaBotonHabilidad);
                    return false;
                }
                var detail = root.GetComponentInChildren<CombatCardDetailView>(true);
                Transform existing = ability.Find(NombreRecarga);
                if (existing != null)
                {
                    // Ya existe: solo se repara el enlace de la vista si se hubiera perdido.
                    var badge = existing.GetComponent<CombatRecargaView>();
                    if (detail == null || badge == null || detail.recargaHabilidad != null) return false;
                    detail.recargaHabilidad = badge;
                    PrefabUtility.SaveAsPrefabAsset(root, DetallePath);
                    return true;
                }

                var font = AssetDatabase.LoadAssetAtPath<Font>(FuenteNumerosPath);
                var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconoRecargaPath);
                int layer = ability.gameObject.layer;

                var chip = new GameObject(NombreRecarga, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline), typeof(CombatRecargaView));
                chip.layer = layer;
                var chipRect = (RectTransform)chip.transform;
                chipRect.SetParent(ability, false);
                chipRect.anchorMin = chipRect.anchorMax = new Vector2(1f, 1f);
                chipRect.pivot = new Vector2(0.5f, 0.5f);
                chipRect.anchoredPosition = PosChip;
                chipRect.sizeDelta = TamChip;
                var plate = chip.GetComponent<Image>();
                plate.color = ColorChip;
                plate.raycastTarget = false;
                var plateInk = chip.GetComponent<Outline>();
                plateInk.effectColor = ColorTinta;
                plateInk.effectDistance = new Vector2(2f, -2f);

                var iconGo = new GameObject("Icono", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                iconGo.layer = layer;
                var iconRect = (RectTransform)iconGo.transform;
                iconRect.SetParent(chipRect, false);
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0.5f, 0.5f);
                iconRect.anchoredPosition = new Vector2(TamIcono * 0.5f + 6f, 0f);
                iconRect.sizeDelta = new Vector2(TamIcono, TamIcono);
                var iconImage = iconGo.GetComponent<RawImage>();
                iconImage.texture = icon;
                iconImage.color = ColorIcono;
                iconImage.raycastTarget = false;

                var numberGo = new GameObject("Numero", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
                numberGo.layer = layer;
                var numberRect = (RectTransform)numberGo.transform;
                numberRect.SetParent(chipRect, false);
                numberRect.anchorMin = Vector2.zero;
                numberRect.anchorMax = Vector2.one;
                numberRect.offsetMin = new Vector2(TamIcono + 8f, 0f);
                numberRect.offsetMax = new Vector2(-6f, 0f);
                var number = numberGo.GetComponent<Text>();
                if (font != null) number.font = font;
                number.fontSize = TextoChip;
                number.alignment = TextAnchor.MiddleCenter;
                number.horizontalOverflow = HorizontalWrapMode.Overflow;
                number.verticalOverflow = VerticalWrapMode.Overflow;
                number.color = ColorNumero;
                number.text = "2";
                number.raycastTarget = false;
                var numberInk = numberGo.GetComponent<Outline>();
                numberInk.effectColor = ColorTinta;
                numberInk.effectDistance = new Vector2(2f, -2f);

                var view = chip.GetComponent<CombatRecargaView>();
                view.icono = iconImage;
                view.numero = number;
                if (detail != null) detail.recargaHabilidad = view;
                // Oculto hasta que la habilidad entre en recarga (lo enciende CombatActionMenuUI).
                chip.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root, DetallePath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
