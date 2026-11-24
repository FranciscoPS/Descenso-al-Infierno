using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Vista del tooltip de palabras clave (Resources/UI/TooltipPalabraClave): una sección de 3 × 2 casillas
    /// con el Juez arriba (el frente), la carta del héroe y las casillas que se encienden según la palabra.
    /// Solo dibujo, sin texto. Tamaños, colores y posiciones se editan en el prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatKeywordTooltipView : MonoBehaviour
    {
        [Tooltip("Las 6 casillas: primero la fila de delante (junto al jefe) de izquierda a derecha, luego la de atrás.")]
        public Image[] cells = new Image[6];
        [Tooltip("La carta del héroe; se coloca sobre su casilla.")]
        public RectTransform hero;
        [Tooltip("El jefe, arriba: marca el frente.")]
        public Graphic boss;
        [Tooltip("Resplandor del jefe que late al explicar el frente.")]
        public Graphic bossGlow;

        [Header("Colores")]
        [Tooltip("Casilla sin efecto (como las del tablero).")]
        public Color cellNormal = new Color(0.07f, 0.22f, 0.24f, 1f);
        [Tooltip("Casilla con efecto, en su punto más vivo.")]
        public Color cellLit = new Color(0.98f, 0.86f, 0.34f, 1f);
        [Tooltip("Casilla con efecto, al bajar el parpadeo.")]
        public Color cellLitDim = new Color(0.42f, 0.33f, 0.1f, 1f);
        [Tooltip("Parpadeos por segundo de las casillas con efecto.")]
        [Range(0.2f, 4f)] public float blinkRate = 1.6f;

        [Header("Comportamiento")]
        [Tooltip("Separación entre el puntero y la esquina del panel (unidades del canvas). Si no cabe abajo a la derecha, se refleja al otro lado.")]
        public Vector2 pointerOffset = new Vector2(22f, -22f);
        [Tooltip("Segundos de aparición.")]
        [Range(0f, 0.5f)] public float fadeIn = 0.12f;
    }
}
