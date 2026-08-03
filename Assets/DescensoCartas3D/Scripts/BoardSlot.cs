using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// Casilla del tablero. Un collider (raíz o hijo) sirve para el raycast y un
    /// Renderer (self o hijo) para el color. Estados: normal, válida (pulsa) o hover.
    /// CanAccept centraliza la regla de si esta casilla admite una carta.
    /// </summary>
    public class BoardSlot : MonoBehaviour
    {
        public enum Highlight { Normal, Valid, Hover }

        [Header("Colores")]
        [SerializeField] private Color normalColor = new Color(0.18f, 0.19f, 0.26f);
        [SerializeField] private Color validLow = new Color(0.15f, 0.5f, 0.28f);
        [SerializeField] private Color validHigh = new Color(0.3f, 0.95f, 0.5f);
        [SerializeField] private Color hoverColor = new Color(0.95f, 0.85f, 0.25f);
        [SerializeField] private float pulseSpeed = 4f;

        [Header("Colocación")]
        [SerializeField] private float restHeight = 0.06f;

        public bool IsOccupied => Occupant != null;
        public Card3D Occupant { get; private set; }
        public Vector3 PlacePoint => transform.position + Vector3.up * restHeight;

        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private Highlight _state = Highlight.Normal;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        // Regla de validez. Amplíala aquí (tipo de zona, coste, condiciones, etc.).
        public bool CanAccept(Card3D card) => isActiveAndEnabled && !IsOccupied;

        public void SetOccupant(Card3D card) => Occupant = card;

        public void SetHighlight(Highlight state) => _state = state;

        private void Update()
        {
            switch (_state)
            {
                case Highlight.Hover: Apply(hoverColor); break;
                case Highlight.Valid: Apply(Color.Lerp(validLow, validHigh, (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f)); break;
                default: Apply(normalColor); break;
            }
        }

        private void Apply(Color c)
        {
            if (_renderer == null) return;
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, c);   // URP Lit
            _mpb.SetColor(ColorId, c);       // Built-in Standard
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
