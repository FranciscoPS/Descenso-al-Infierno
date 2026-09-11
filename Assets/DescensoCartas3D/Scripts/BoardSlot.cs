using UnityEngine;

namespace DescensoCartas3D
{
    public class BoardSlot : MonoBehaviour
    {
        public enum Highlight { Normal, Valid, Hover }

        [Header("Colores")]
        [SerializeField] private Color normalColor = new Color(0.18f, 0.19f, 0.26f);
        [SerializeField] private Color validLow = new Color(0.5f, 0.5f, 0.55f);
        [SerializeField] private Color validHigh = new Color(1f, 1f, 1f);
        [SerializeField] private Color hoverColor = new Color(0.95f, 0.85f, 0.25f);
        [SerializeField] private Color specialEffectColor = new Color(0.55f, 0.25f, 0.9f);

        [Header("Brillo (emisión sobre el material PBR)")]
        [Tooltip("Intensidad de emisión en reposo, para que el tinte de color no se pierda bajo el material con textura.")]
        [SerializeField, Range(0f, 3f)] private float baseEmissionIntensity = 0.8f;
        [Tooltip("Intensidad de emisión en el pico del pulso de las casillas especiales.")]
        [SerializeField, Range(0f, 5f)] private float specialPulseIntensity = 3.5f;
        [Tooltip("Velocidad del pulso (ciclos por segundo aprox.) de las casillas especiales.")]
        [SerializeField, Min(0.05f)] private float specialPulseSpeed = 1.6f;

        [Header("Colocación")]
        [SerializeField, Min(0f)] private float restHeight = 0.06f;

        [Header("Rejilla (valores de escena)")]
        [Tooltip("Sección a la que pertenece esta casilla. Vacío = casilla libre: existe en la escena pero se oculta al jugar.")]
        [SerializeField] private BoardSection section;
        [Tooltip("Coordenada local dentro de la sección: x a lo ancho, y en profundidad (0 = fila más cercana al jefe).")]
        [SerializeField] private Vector2Int gridPosition;

        public bool IsOccupied => Occupant != null;
        public Card3D Occupant { get; private set; }
        public Vector3 PlacePoint => transform.position + Vector3.up * restHeight;
        public Quaternion PlaceRotation => transform.rotation;
        public BoardManager3D Board { get; private set; }
        public BoardSection Section => section;
        public Vector2Int GridPosition => gridPosition;
        public bool HasGridPosition => _initialized || section != null;
        public bool HasSpecialEffect { get; private set; }
        public Color ActiveSpecialEffectColor { get; private set; }

        private Renderer _renderer;
        private MaterialPropertyBlock _propertyBlock;
        private Highlight _state;
        private bool _supportsBaseColor;
        private bool _supportsColor;
        private bool _supportsEmission;
        private bool _initialized;
        private float _pulsePhase;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].gameObject.name != "SpecialEffectBorder")
                {
                    _renderer = renderers[i];
                    break;
                }
            }
            _propertyBlock = new MaterialPropertyBlock();
            if (_renderer != null)
            {
                Transform legacyBorder = _renderer.transform.Find("SpecialEffectBorder");
                if (legacyBorder != null) Destroy(legacyBorder.gameObject);
            }
            if (!HasSpecialEffect) ActiveSpecialEffectColor = specialEffectColor;
            _pulsePhase = Random.Range(0f, Mathf.PI * 2f);

            if (_renderer != null)
            {
                _renderer.GetPropertyBlock(_propertyBlock);
                Material material = _renderer.sharedMaterial;
                _supportsBaseColor = material != null && material.HasProperty(BaseColorId);
                _supportsColor = material != null && material.HasProperty(ColorId);
                _supportsEmission = material != null && material.HasProperty(EmissionColorId);
                // El material compartido puede volver a importarse con la keyword de emisión
                // apagada (el Standard shader la desactiva solo si _EmissionColor queda en negro
                // en el asset). La forzamos en tiempo de ejecución para no depender de eso.
                if (_supportsEmission && !material.IsKeywordEnabled("_EMISSION"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                ApplyCurrentHighlight();
            }
        }

        private void Update()
        {
            // Las casillas especiales laten aunque nadie esté colocando cartas, para que se
            // distingan del resto del tablero incluso fuera del pulso de colocación (Highlight.Valid).
            if (!HasSpecialEffect || _state == Highlight.Valid) return;
            ApplyCurrentHighlight();
        }

        private void OnEnable()
        {
            if (Board != null) Board.OnSlotAvailabilityChanged(this);
        }

        private void OnDisable()
        {
            if (Board != null) Board.OnSlotAvailabilityChanged(this);
        }

        private void OnDestroy()
        {
            BoardManager3D owner = Board;
            Board = null;
            if (owner != null) owner.Unregister(this);
        }

        private void OnValidate() => restHeight = Mathf.Max(0f, restHeight);

        /// <summary>Runtime assignment (legacy generated boards). Scene-placed slots carry these values serialized.</summary>
        public void Initialize(BoardSection newSection, Vector2Int newGridPosition)
        {
            BoardSection previousSection = section;
            Vector2Int previousPosition = gridPosition;
            bool previouslyHadGridPosition = HasGridPosition;
            section = newSection;
            gridPosition = newGridPosition;
            _initialized = true;
            if (Board != null)
                Board.OnSlotCoordinatesChanged(this, previousSection, previousPosition, previouslyHadGridPosition);
        }

        public bool CanAccept(Card3D card)
            => card != null && isActiveAndEnabled && (Occupant == null || Occupant == card);

        internal void SetOccupant(Card3D card) => Occupant = card;

        internal bool Attach(BoardManager3D owner)
        {
            if (Board != null && Board != owner) return false;
            Board = owner;
            return true;
        }

        internal void Detach(BoardManager3D owner)
        {
            if (Board == owner) Board = null;
        }

        public void SetHighlight(Highlight state)
        {
            if (_state == state) return;

            _state = state;
            ApplyCurrentHighlight();
        }

        public void SetSpecialEffect(bool active)
        {
            if (active) SetSpecialEffectColor(specialEffectColor);
            else ClearSpecialEffect();
        }

        public void SetSpecialEffect(Color? color)
        {
            if (color.HasValue) SetSpecialEffectColor(color.Value);
            else ClearSpecialEffect();
        }

        public void SetSpecialEffectColor(Color color)
        {
            ActiveSpecialEffectColor = color;
            HasSpecialEffect = true;
            ApplyCurrentHighlight();
        }

        public void ClearSpecialEffect()
        {
            HasSpecialEffect = false;
            ApplyCurrentHighlight();
        }

        private void ApplyCurrentHighlight()
        {
            switch (_state)
            {
                case Highlight.Valid:
                {
                    Color c = ResolveValidColor(0.5f);
                    Apply(c, c * baseEmissionIntensity);
                    break;
                }
                case Highlight.Hover:
                {
                    Color c = HasSpecialEffect
                        ? Color.Lerp(ActiveSpecialEffectColor, hoverColor, 0.36f)
                        : hoverColor;
                    Apply(c, c * baseEmissionIntensity);
                    break;
                }
                default:
                {
                    // Las casillas normales se dejan sin brillo extra (tal cual el material),
                    // así el pulso de las especiales resalta por contraste y no porque todo el
                    // tablero brille por igual.
                    Color c = HasSpecialEffect ? ActiveSpecialEffectColor : normalColor;
                    float emission = HasSpecialEffect ? SpecialPulseIntensity() : 0f;
                    Apply(c, c * emission);
                    break;
                }
            }
        }

        internal void UpdatePulse(float blend)
        {
            if (_state != Highlight.Valid) return;
            Color c = ResolveValidColor(blend);
            Apply(c, c * baseEmissionIntensity);
        }

        /// <summary>Lento latido de brillo (no de tamaño) para que las casillas especiales se
        /// noten en reposo sin resultar llamativo. Cada casilla arranca en una fase distinta.</summary>
        private float SpecialPulseIntensity()
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * specialPulseSpeed + _pulsePhase);
            return Mathf.Lerp(baseEmissionIntensity, specialPulseIntensity, wave);
        }

        private Color ResolveValidColor(float blend)
        {
            if (!HasSpecialEffect) return Color.Lerp(validLow, validHigh, blend);
            Color low = Color.Lerp(ActiveSpecialEffectColor, Color.black, 0.28f);
            Color high = Color.Lerp(Color.Lerp(ActiveSpecialEffectColor, validHigh, 0.4f), Color.white, 0.32f);
            return Color.Lerp(low, high, blend);
        }

        private void Apply(Color albedo, Color emission)
        {
            if (_renderer == null || (!_supportsBaseColor && !_supportsColor && !_supportsEmission)) return;
            if (_supportsBaseColor) _propertyBlock.SetColor(BaseColorId, albedo);
            if (_supportsColor) _propertyBlock.SetColor(ColorId, albedo);
            if (_supportsEmission) _propertyBlock.SetColor(EmissionColorId, emission);
            _renderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
