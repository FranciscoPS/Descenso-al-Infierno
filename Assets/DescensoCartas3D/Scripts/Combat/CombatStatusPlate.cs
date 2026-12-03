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

        [Header("Marcas de efectos pendientes")]
        [Tooltip("Fila de marcas bajo la placa: lo que espera a este combatiente (la protección de Fragmento de luz, el bono a su próximo ataque o tirada, el veneno en la próxima tirada del Juez).")]
        [SerializeField] private RectTransform effectsRow;
        [Tooltip("Plantilla (inactiva) de una marca: una placa pequeña con un icono (RawImage) y un número (Text).")]
        [SerializeField] private Image effectChipTemplate;
        [Tooltip("Separación entre marcas.")]
        [SerializeField, Min(0f)] private float effectSpacing = 8f;
        [Tooltip("Color de la marca de Fragmento de luz (sobrevive a un golpe letal).")]
        [SerializeField] private Color marcaProteccion = new Color(1f, 0.93f, 0.62f, 1f);
        [Tooltip("Color de la marca de bono al próximo ataque.")]
        [SerializeField] private Color marcaAtaque = new Color(1f, 0.55f, 0.3f, 1f);
        [Tooltip("Color de la marca de bono a la próxima tirada.")]
        [SerializeField] private Color marcaTirada = new Color(0.98f, 0.84f, 0.32f, 1f);
        [Tooltip("Color de la marca de veneno en la próxima tirada del Juez.")]
        [SerializeField] private Color marcaVeneno = new Color(0.5f, 0.92f, 0.38f, 1f);
        [Tooltip("Color de la marca de acción extra pendiente (Turno extra usado antes de actuar).")]
        [SerializeField] private Color marcaAccionExtra = new Color(1f, 0.84f, 0.4f, 1f);

        public RectTransform EffectsRow => effectsRow;
        public Image EffectChipTemplate => effectChipTemplate;
        public float EffectSpacing => effectSpacing;
        public Color MarcaProteccion => marcaProteccion;
        public Color MarcaAtaque => marcaAtaque;
        public Color MarcaTirada => marcaTirada;
        public Color MarcaVeneno => marcaVeneno;
        public Color MarcaAccionExtra => marcaAccionExtra;

        [Header("Marcas de umbral en la barra del Juez")]
        [Tooltip("Contenedor de las marcas de umbral (solo en la placa del Juez; la del héroe lo deja vacío). Hijo de la barra de vida y el último de sus hijos, para que el número de vida y los chips queden encima. Debe medir de ancho lo mismo que la barra (no que su relleno, que lleva un margen de 2 por lado) y estar corrido 2 a la izquierda: así una marca al p % queda justo donde termina el relleno cuando la vida es p %. Vacío = sin marcas.")]
        [SerializeField] private RectTransform thresholdMarksRoot;
        [Tooltip("Plantilla (inactiva, hija del contenedor) de una marca: una raíz sin gráfico con dos hijos directos, 'Linea' (Image: la raya sobre la barra) y 'Flecha' (Image: encima de la raya). El código solo coloca la marca en horizontal y le pone el color; tamaños, anclajes y pivotes son los de la plantilla. Vacío = sin marcas.")]
        [SerializeField] private RectTransform thresholdMarkTemplate;
        [Tooltip("Cuando una recompensa y una fase comparten umbral, cuánto sube la flecha de la fase sobre la de la recompensa, para que se vean las dos (unidades de la placa).")]
        [SerializeField, Min(0f)] private float separacionUmbrales = 14f;
        [Tooltip("Color de la marca de un umbral de recompensa: la vida a la que el Juez da un objeto.")]
        [SerializeField] private Color umbralRecompensa = new Color(1f, 0.82f, 0.28f, 1f);
        [Tooltip("Color de la marca de un umbral de fase: la vida a la que el Juez cambia de fase.")]
        [SerializeField] private Color umbralFase = new Color(0.95f, 0.18f, 0.18f, 1f);
        [Tooltip("Color de una marca ya cruzada: la barra bajó hasta su umbral y la marca no vuelve a encenderse.")]
        [SerializeField] private Color umbralCruzado = new Color(0.5f, 0.5f, 0.54f, 0.9f);
        [Tooltip("Color del destello de una marca en el instante en que la barra la cruza; de ahí se apaga hasta el gris.")]
        [SerializeField] private Color umbralDestello = new Color(1f, 0.97f, 0.88f, 1f);
        [Tooltip("Cuánto dura ese destello, en segundos.")]
        [SerializeField, Min(0.05f)] private float duracionDestelloUmbral = 0.8f;
        [Tooltip("Cuántas veces su tamaño mide la flecha al empezar el destello; de ahí vuelve a su tamaño. 1 = no crece.")]
        [SerializeField, Min(1f)] private float escalaDestelloUmbral = 1.6f;

        public RectTransform ThresholdMarksRoot => thresholdMarksRoot;
        public RectTransform ThresholdMarkTemplate => thresholdMarkTemplate;
        public float SeparacionUmbrales => separacionUmbrales;
        public Color UmbralRecompensa => umbralRecompensa;
        public Color UmbralFase => umbralFase;
        public Color UmbralCruzado => umbralCruzado;
        public Color UmbralDestello => umbralDestello;
        public float DuracionDestelloUmbral => duracionDestelloUmbral;
        public float EscalaDestelloUmbral => escalaDestelloUmbral;
    }
}
