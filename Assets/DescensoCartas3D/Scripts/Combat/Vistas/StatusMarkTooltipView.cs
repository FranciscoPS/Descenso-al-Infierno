using System;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Los textos de una marca en su tooltip. Donde escribas {valor} sale su número en ese momento.</summary>
    [Serializable]
    public sealed class StatusMarkText
    {
        [Tooltip("Nombre de la marca. En el panel le sigue el valor que se ve en la placa: «Furia +50%».")]
        public string nombre;
        [Tooltip("A qué marca de la placa corresponde.")]
        public StatusMarkKind marca;
        [Tooltip("Qué hace. {valor} se cambia por el valor de la marca; en la protección, que no muestra número, por los PV con que deja al héroe.")]
        [TextArea(2, 4)] public string queHace;
        [Tooltip("Cuándo se gasta. También admite {valor}.")]
        [TextArea(1, 3)] public string cuandoSeGasta;
        [Tooltip("Color del nombre y del valor en el panel.")]
        public Color color = Color.white;
    }

    /// <summary>
    /// Vista del tooltip de las marcas y los chips de las placas (Resources/UI/TooltipMarca). Aquí se editan el panel y
    /// todos los textos; el código solo pone el valor. El alto del panel sigue al texto; el ancho es el del prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StatusMarkTooltipView : MonoBehaviour
    {
        public Text tooltipText;
        [Tooltip("Color de la línea que dice cuándo se gasta.")]
        public Color colorCuandoSeGasta = new Color(0.722f, 0.627f, 0.533f, 1f);
        [Tooltip("Desplazamiento del panel respecto al puntero (unidades del canvas). Si no cabe debajo de la marca, sale encima.")]
        public Vector2 pointerOffset = new Vector2(18f, -18f);
        [Tooltip("Separación mínima entre la marca y el panel, que nunca la tapa (unidades del canvas).")]
        [Min(0f)] public float separacionDeLaMarca = 8f;
        [Tooltip("Margen alrededor de la marca en el que el puntero también cuenta (unidades de la placa; entre dos marcas hay 8).")]
        [Min(0f)] public float margenDelPuntero = 4f;
        [Tooltip("Un elemento por marca de la placa. Una marca sin elemento se queda sin tooltip.")]
        public StatusMarkText[] marcas = new StatusMarkText[0];

        /// <summary>The texts of a kind of mark, as edited in the prefab; false when the list has none for it.</summary>
        public bool TryGetText(StatusMarkKind kind, out StatusMarkText text)
        {
            for (int i = 0; marcas != null && i < marcas.Length; i++)
            {
                if (marcas[i] == null || marcas[i].marca != kind) continue;
                text = marcas[i];
                return true;
            }
            text = null;
            return false;
        }
    }
}
