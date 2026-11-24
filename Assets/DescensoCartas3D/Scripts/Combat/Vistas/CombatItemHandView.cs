using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Vista de la mano de objetos (Resources/UI/ManoObjetos). Todo lo visual se edita aquí.</summary>
    [DisallowMultipleComponent]
    public sealed class CombatItemHandView : MonoBehaviour
    {
        [Header("Cartas")]
        public RectTransform cardsRoot;
        [Tooltip("Tamaño de cada carta en la mano. La carta se escala entera desde el tamaño del prefab CartaObjeto.")]
        public Vector2 cardSize = new Vector2(178f, 246f);
        [Min(0f)] public float hoverLift = 112f;
        [Min(1f)] public float hoverScale = 1.18f;
        [Tooltip("Cuánto sube la carta del objeto en uso (fracción de la subida al pasar el cursor). 0: no sube, para no tapar la fila de abajo del tablero mientras se elige héroe; se distingue por su color dorado.")]
        [Range(0f, 1f)] public float selectedLift = 0f;

        [Header("Abanico")]
        [Tooltip("Separación máxima entre cartas.")]
        public float maxSpacing = 132f;
        [Tooltip("Ancho total máximo que puede ocupar el abanico.")]
        public float maxSpan = 960f;
        [Tooltip("Altura de reposo: negativa para que las cartas asomen desde el borde inferior.")]
        public float restY = -70f;
        [Tooltip("Cuánto bajan las cartas de los extremos.")]
        public float edgeDrop = 6f;
        [Tooltip("Giro máximo por carta (grados).")]
        public float maxRotationPerCard = 5f;
        [Tooltip("Giro total del abanico repartido entre las cartas (grados).")]
        public float fanAngle = 28f;

        [Header("Acción de contexto (terminar turno)")]
        public RectTransform contextPanel;
        public Button contextButton;
        public Text contextLabel;
        [Tooltip("Tinte con el que parpadea el botón cuando conviene terminar el turno.")]
        public Color attentionTint = new Color(1.45f, 1.3f, 0.9f, 1f);
        [Min(0.05f)] public float attentionInterval = 0.34f;

        [Header("Elegir el héroe de un objeto (en el tablero)")]
        [Tooltip("Color hacia el que se tiñen, al parpadear, las cartas que pueden recibir el objeto. Bajo la luz cian, un dorado con poco azul es lo que se ve dorado.")]
        public Color targetTint = new Color(1f, 0.75f, 0.3f, 1f);
        [Tooltip("Cuánto se tiñe la carta al parpadear (0 nada, 1 del todo).")]
        [Range(0f, 1f)] public float targetTintAmount = 0.9f;
        [Tooltip("Brillo cálido que se suma al teñido (emisión). Demasiado verde o azul lo lleva a blanco.")]
        public Color targetEmission = new Color(0.55f, 0.22f, 0f, 1f);
        [Tooltip("Parpadeos por segundo.")]
        [Range(0.5f, 6f)] public float targetBlinkRate = 2f;
        [Tooltip("Tinte fijo de la carta que está bajo el cursor (al hacer clic recibe el objeto).")]
        public Color targetHoverTint = new Color(1f, 0.86f, 0.45f, 1f);
        [Range(0f, 1f)] public float targetHoverTintAmount = 1f;
        [Tooltip("Brillo de la carta bajo el cursor.")]
        public Color targetHoverEmission = new Color(0.8f, 0.38f, 0.04f, 1f);
        [Tooltip("Distancia máxima a la que se detecta una carta bajo el cursor.")]
        [Min(1f)] public float targetPickDistance = 200f;

        [Header("Al abrir una carta de héroe")]
        [Tooltip("Segundos que tarda la mano en apartarse cuando una carta de héroe vuela al detalle (y en volver al cerrarlo).")]
        [Range(0.02f, 0.5f)] public float coverFadeSeconds = 0.12f;
    }
}
