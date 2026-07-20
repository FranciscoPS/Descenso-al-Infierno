using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardDragDrop
{
    /// <summary>
    /// Casilla del tablero. Cuando una carta valida se suelta encima recibe OnDrop
    /// y le pide a la carta que se coloque. Cuando esta "resaltada" hace un brillo
    /// pulsante (verde) para indicar que se puede colocar ahi.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class GridCell : MonoBehaviour, IDropHandler
    {
        [SerializeField] private Color normalColor = new Color(0.16f, 0.17f, 0.24f, 1f);
        [SerializeField] private Color occupiedColor = new Color(0.22f, 0.20f, 0.30f, 1f);
        [SerializeField] private Color highlightLow = new Color(0.16f, 0.55f, 0.30f, 1f);
        [SerializeField] private Color highlightHigh = new Color(0.35f, 1f, 0.55f, 1f);
        [SerializeField] private float pulseSpeed = 4f;

        public Card Occupant { get; private set; }
        public bool IsOccupied => Occupant != null;

        private Image _image;
        private bool _highlighted;

        private void Awake()
        {
            if (_image == null) _image = GetComponent<Image>();
            ApplyBaseColor();
        }

        /// <summary>Inicializacion explicita usada por el bootstrap.</summary>
        public void Init()
        {
            _image = GetComponent<Image>();
            ApplyBaseColor();
        }

        private void Update()
        {
            if (_highlighted && !IsOccupied)
            {
                float t = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
                _image.color = Color.Lerp(highlightLow, highlightHigh, t);
            }
        }

        public void SetHighlight(bool on)
        {
            _highlighted = on && !IsOccupied;
            if (!_highlighted) ApplyBaseColor();
        }

        public void SetOccupant(Card card)
        {
            Occupant = card;
            _highlighted = false;
            ApplyBaseColor();
        }

        private void ApplyBaseColor()
        {
            if (_image == null) _image = GetComponent<Image>();
            _image.color = IsOccupied ? occupiedColor : normalColor;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (IsOccupied) return;                       // no se apila sobre una ocupada
            var dragged = eventData.pointerDrag;
            if (dragged == null) return;
            var card = dragged.GetComponent<Card>();
            if (card == null) return;
            card.NotifyPlaced(this);
        }
    }
}
