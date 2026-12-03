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

        [Header("Casilla rota (DAI-28)")]
        [Tooltip("Cabecera del tooltip de una casilla rota.")]
        public string brokenTitle;
        [Tooltip("Texto del tooltip de una casilla rota. Con la cabecera y el texto vacíos no sale tooltip.")]
        [TextArea] public string brokenText;
        [Tooltip("Color de la cabecera de una casilla rota.")]
        public Color brokenHeaderColor = new Color(0.95f, 0.42f, 0.38f, 1f);
        [Tooltip("El panel de una casilla rota se ajusta al alto de su texto; esto es el hueco de más debajo, para que el marco no lo toque.")]
        [Min(0f)] public float brokenBottomMargin = 16f;
    }
}
