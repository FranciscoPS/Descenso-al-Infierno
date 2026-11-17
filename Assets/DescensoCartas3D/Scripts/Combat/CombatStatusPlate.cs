using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Root of a name/health plate (Resources/UI/PlacaEstadoHeroe and PlacaEstadoJefe). Each card
    /// prefab and the boss carry one as a child, placed by hand: position, rotation, size, fonts and
    /// colours are yours. The code only writes values into these references (and pulses the scale
    /// on impacts). Leave a reference empty to drop that element.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatStatusPlate : MonoBehaviour
    {
        [Tooltip("Solo si la placa se instancia desde Resources (sin placa hija en la carta): elevación sobre el centro de la carta a lo largo del 'arriba' de la cámara.")]
        [SerializeField, Min(0f)] private float lift = 0.32f;
        [Tooltip("Si está activo, la placa gira cada vez para mirar a la cámara; si no, conserva la rotación con la que la colocaste.")]
        [SerializeField] private bool faceCamera;
        [SerializeField] private Text nameText;
        [SerializeField] private Text healthText;
        [SerializeField] private Text shieldText;
        [SerializeField] private Image healthFill;
        [SerializeField] private Image ghostFill;
        [SerializeField] private Image flashOverlay;
        [SerializeField] private Image shieldChip;
        [SerializeField] private RawImage shieldIcon;
        [Tooltip("Chip de cooldown de la habilidad (solo visible mientras la habilidad está en cooldown).")]
        [SerializeField] private Image cooldownChip;
        [SerializeField] private RawImage cooldownIcon;
        [SerializeField] private Text cooldownText;

        [Header("Colores que cambian con el estado")]
        [Tooltip("Barra de vida llena.")]
        [SerializeField] private Color barraLlena = new Color(0.80f, 0.10f, 0.21f, 1f);
        [Tooltip("Barra de vida casi vacía (se mezcla con la anterior según la vida que queda).")]
        [SerializeField] private Color barraVacia = new Color(1f, 0.46f, 0.22f, 1f);
        [Tooltip("Nombre y vida cuando el personaje ha caído. En vida usan el color que tengan sus textos en este prefab.")]
        [SerializeField] private Color textoCaido = new Color(0.68f, 0.68f, 0.68f, 1f);
        [SerializeField] private Color chipEscudoCaido = new Color(0.4f, 0.42f, 0.5f, 0.95f);
        [Tooltip("Destello de la placa al perder vida, al curarse y al cambiar el escudo.")]
        [SerializeField] private Color destelloDano = new Color(1f, 0.25f, 0.2f);
        [SerializeField] private Color destelloCura = new Color(0.35f, 1f, 0.6f);
        [SerializeField] private Color destelloEscudo = new Color(0.45f, 0.78f, 1f);

        public Color BarraLlena => barraLlena;
        public Color BarraVacia => barraVacia;
        public Color TextoCaido => textoCaido;
        public Color ChipEscudoCaido => chipEscudoCaido;
        public Color DestelloDano => destelloDano;
        public Color DestelloCura => destelloCura;
        public Color DestelloEscudo => destelloEscudo;

        public float Lift => lift;
        public bool FaceCamera => faceCamera;
        public RectTransform Rect => (RectTransform)transform;
        public Text NameText => nameText;
        public Text HealthText => healthText;
        public Text ShieldText => shieldText;
        public Image HealthFill => healthFill;
        public Image GhostFill => ghostFill;
        public Image FlashOverlay => flashOverlay;
        public Image ShieldChip => shieldChip;
        public RawImage ShieldIcon => shieldIcon;
        public Image CooldownChip => cooldownChip;
        public RawImage CooldownIcon => cooldownIcon;
        public Text CooldownText => cooldownText;
    }
}
