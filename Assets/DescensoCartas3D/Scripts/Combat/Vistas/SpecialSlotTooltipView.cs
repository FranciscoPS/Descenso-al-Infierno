using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Vista del tooltip de casilla especial (Resources/UI/TooltipCasilla).</summary>
    [DisallowMultipleComponent]
    public sealed class SpecialSlotTooltipView : MonoBehaviour
    {
        public Text tooltipText;
        [Tooltip("Color de la cabecera del tooltip.")]
        public Color headerColor = new Color(0.79f, 0.55f, 1f, 1f);
        [Tooltip("Desplazamiento del panel respecto al puntero.")]
        public Vector2 pointerOffset = new Vector2(18f, -18f);
    }
}
