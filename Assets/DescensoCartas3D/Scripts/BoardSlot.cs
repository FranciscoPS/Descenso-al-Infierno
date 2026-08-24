using UnityEngine;

namespace DescensoCartas3D
{
    public class BoardSlot : MonoBehaviour
    {
        public enum Highlight { Normal, Valid, Hover }

        [Header("Colores")]
        [SerializeField] private Color normalColor = new Color(0.18f, 0.19f, 0.26f);
        [SerializeField] private Color validLow = new Color(0.15f, 0.5f, 0.28f);
        [SerializeField] private Color validHigh = new Color(0.3f, 0.95f, 0.5f);
        [SerializeField] private Color hoverColor = new Color(0.95f, 0.85f, 0.25f);
        [SerializeField] private Color specialEffectColor = new Color(0.55f, 0.25f, 0.9f);

        [Header("Colocación")]
        [SerializeField, Min(0f)] private float restHeight = 0.06f;

        public bool IsOccupied => Occupant != null;
        public Card3D Occupant { get; private set; }
        public Vector3 PlacePoint => transform.position + Vector3.up * restHeight;
        public Quaternion PlaceRotation => transform.rotation;
        public BoardManager3D Board { get; private set; }
        public BoardSection Section { get; private set; }
        public Vector2Int GridPosition { get; private set; }
        public bool HasGridPosition { get; private set; }
        public bool HasSpecialEffect { get; private set; }
        public Color ActiveSpecialEffectColor { get; private set; }

        private Renderer _renderer;
        private MaterialPropertyBlock _propertyBlock;
        private Highlight _state;
        private bool _supportsBaseColor;
        private bool _supportsColor;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _propertyBlock = new MaterialPropertyBlock();
            if (!HasSpecialEffect) ActiveSpecialEffectColor = specialEffectColor;

            if (_renderer != null)
            {
                _renderer.GetPropertyBlock(_propertyBlock);
                Material material = _renderer.sharedMaterial;
                _supportsBaseColor = material != null && material.HasProperty(BaseColorId);
                _supportsColor = material != null && material.HasProperty(ColorId);
                ApplyCurrentHighlight();
            }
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

        public void Initialize(BoardSection section, Vector2Int gridPosition)
        {
            BoardSection previousSection = Section;
            Vector2Int previousPosition = GridPosition;
            bool previouslyHadGridPosition = HasGridPosition;
            Section = section;
            GridPosition = gridPosition;
            HasGridPosition = true;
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
            HasSpecialEffect = active;
            if (active) ActiveSpecialEffectColor = specialEffectColor;
            ApplyCurrentHighlight();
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
                    Apply(Color.Lerp(validLow, validHigh, 0.5f));
                    break;
                case Highlight.Hover:
                    Apply(hoverColor);
                    break;
                default:
                    Apply(HasSpecialEffect ? ActiveSpecialEffectColor : normalColor);
                    break;
            }
        }

        internal void UpdatePulse(float blend)
        {
            if (_state != Highlight.Valid) return;
            Apply(Color.Lerp(validLow, validHigh, blend));
        }

        private void Apply(Color color)
        {
            if (_renderer == null || (!_supportsBaseColor && !_supportsColor)) return;
            if (_supportsBaseColor) _propertyBlock.SetColor(BaseColorId, color);
            if (_supportsColor) _propertyBlock.SetColor(ColorId, color);
            _renderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
