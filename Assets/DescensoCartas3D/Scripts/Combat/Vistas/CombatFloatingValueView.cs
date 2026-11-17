using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Vista de un valor flotante sobre una carta: daño, curación, escudo, bonos (Resources/UI/ValorFlotante).
    /// El prefab se dibuja al tamaño de <see cref="referenceSize"/>; cada valor se escala entero según su
    /// importancia, así que basta cambiar la fuente o el icono aquí para cambiarlos todos.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatFloatingValueView : MonoBehaviour
    {
        public Graphic backing;
        public RawImage icon;
        public Text text;
        public Shadow textOutline;
        [Tooltip("Tamaño de referencia: un valor pedido a este tamaño se dibuja a escala 1.")]
        [Min(1f)] public float referenceSize = 50f;
        [Tooltip("Separación entre icono y número.")]
        public float iconGap = 8f;
        [Tooltip("Margen de la mancha de tinta alrededor del contenido (x a cada lado, y arriba y abajo).")]
        public Vector2 backingPadding = new Vector2(20f, 3f);
        [Range(0f, 1f)] public float backingAlpha = 0.62f;
    }
}
