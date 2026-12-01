using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Vista de la ventana de resultado de una tirada (Resources/UI/VentanaTirada). El marco, los textos y las
    /// plantillas de cara, ficha y operador se editan aquí; el código solo clona las plantillas y escribe valores.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatRollView : MonoBehaviour
    {
        public RectTransform panel;

        [Header("Cabecera")]
        public RawImage headerIcon;
        [Tooltip("Distancia del pictograma al borde izquierdo del nombre de la acción.")]
        public float headerIconGap = 44f;
        public Text purposeText;
        public Text actorText;

        [Header("Caras de los dados")]
        public RectTransform facesRoot;
        [Tooltip("Plantilla (inactiva) de una cara. Se clona por dado; con muchos dados se escala.")]
        public CombatRollFaceView faceTemplate;
        public float faceGap = 12f;
        [Tooltip("Escala de las caras con 5 a 8 dados.")]
        [Range(0.2f, 1f)] public float faceScaleMedium = 0.73f;
        [Tooltip("Escala de las caras con más de 8 dados.")]
        [Range(0.2f, 1f)] public float faceScaleSmall = 0.57f;
        [Tooltip("Con más de 6 dados hay dos filas: altura de la primera y separación entre filas.")]
        public float faceRowOffset = 34f;
        public float faceRowStep = 68f;

        [Header("Ecuación")]
        public RectTransform equationRoot;
        [Tooltip("Plantilla (inactiva) de una ficha de término: dados, bono, multiplicador.")]
        public CombatRollChipView chipTemplate;
        [Tooltip("Plantilla (inactiva) de la ficha del TOTAL.")]
        public CombatRollChipView totalChipTemplate;
        [Tooltip("Plantilla (inactiva) del operador entre fichas (+, ×, =).")]
        public Text operatorTemplate;
        public float equationGap = 10f;
        [Tooltip("Alto de la ficha del multiplicador cuando su leyenda lleva varios orígenes (una línea cada uno); con uno solo mide lo mismo que las demás.")]
        public float multiplierChipHeight = 120f;

        [Header("Efecto")]
        public RawImage effectIcon;
        public Text effectText;
        public Text effectNote;

        [Header("Objetos que modifican la tirada")]
        public RectTransform itemsRoot;
        public Text itemsEmptyText;
        public Vector2 itemCardSize = new Vector2(132f, 182f);
        public float itemMaxSpacing = 146f;
        public float itemMaxSpan = 980f;
        [Min(0f)] public float itemHoverLift = 24f;
        [Min(1f)] public float itemHoverScale = 1.1f;

        [Header("Aceptar")]
        public Button confirmButton;
        public Text confirmLabel;
        public Text hintText;

        [Header("Colores de los términos")]
        public Color diceColor = new Color(0.700f, 0.070f, 0.185f, 1f);
        public Color heroColor = new Color(1f, 0.80f, 0.36f, 1f);
        public Color utilityColor = new Color(0.760f, 0.450f, 0.960f, 1f);
        public Color healColor = new Color(0.230f, 0.900f, 0.700f, 1f);
        public Color shieldColor = new Color(0.560f, 0.820f, 1.000f, 1f);
        public Color damageColor = new Color(0.92f, 0.16f, 0.24f, 1f);
        public Color neutralColor = new Color(0.955f, 0.905f, 0.810f, 1f);
        public Color totalColor = new Color(0.965f, 0.850f, 0.540f, 1f);
        [Tooltip("Tono oscuro con el que se mezcla el color del término para el fondo de su ficha.")]
        public Color chipDark = new Color(0.05f, 0.04f, 0.07f, 1f);
    }
}
