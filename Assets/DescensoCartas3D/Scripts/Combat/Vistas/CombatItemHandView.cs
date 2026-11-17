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

        [Header("Elegir objetivo de un objeto")]
        public RectTransform targetPanel;
        public Text targetTitle;
        public Button cancelTargetButton;
        [Tooltip("Plantilla (inactiva) del botón de cada héroe; se clona por cada héroe vivo.")]
        public Button targetButtonTemplate;
        public float targetSpacing = 166f;
        public float targetRowY = -22f;
    }
}
