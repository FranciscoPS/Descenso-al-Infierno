using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardDragDrop
{
    /// <summary>
    /// Carta seleccionable y arrastrable estilo Yu-Gi-Oh.
    /// - Click: se selecciona y "sobresale" de la mano (se levanta).
    /// - Arrastrar: sigue al puntero y se auto-coloca al soltar sobre una casilla valida.
    /// Los eventos de puntero llegan aqui aunque el grafico este en un hijo,
    /// porque el EventSystem propaga por jerarquia.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class Card : MonoBehaviour,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Header("Feel")]
        [SerializeField] private float liftAmount = 45f;
        [SerializeField] private float selectedScale = 1.12f;
        [SerializeField] private float dragScale = 1.05f;
        [SerializeField] private float followSpeed = 18f;

        [Header("Colores de borde")]
        [SerializeField] private Color normalOutline = new Color(0f, 0f, 0f, 0.6f);
        [SerializeField] private Color selectedOutline = new Color(1f, 0.85f, 0.2f, 1f);

        public bool IsSelected { get; private set; }
        public bool IsOnBoard => _currentCell != null;

        private RectTransform _rect;
        private CanvasGroup _canvasGroup;
        private Outline _outline;
        private Canvas _canvas;
        private RectTransform _dragLayer;
        private HandManager _hand;

        private Vector2 _homePosition;
        private Vector2 _targetPosition;
        private bool _isDragging;
        private bool _placedThisDrag;
        private GridCell _currentCell;   // casilla actual (null = en la mano)
        private GridCell _originCell;    // casilla al empezar a arrastrar (para revertir)

        /// <summary>Inyecta las referencias necesarias. Lo llama el bootstrap al crear la carta.</summary>
        public void Initialize(Canvas canvas, RectTransform dragLayer, HandManager hand, Vector2 homePosition)
        {
            _rect = (RectTransform)transform;
            _canvasGroup = GetComponent<CanvasGroup>();
            _outline = GetComponent<Outline>();
            _canvas = canvas;
            _dragLayer = dragLayer;
            _hand = hand;
            _homePosition = homePosition;
            _targetPosition = homePosition;
            _rect.anchoredPosition = homePosition;
            ApplyOutline();
        }

        private void Update()
        {
            // Mientras se arrastra, la posicion la controla OnDrag.
            if (_isDragging) return;
            _rect.anchoredPosition = Vector2.Lerp(
                _rect.anchoredPosition, _targetPosition, Time.unscaledDeltaTime * followSpeed);
        }

        // ---------------------------------------------------------------- Seleccion
        public void OnPointerClick(PointerEventData eventData)
        {
            // Si hubo arrastre no lo tratamos como click.
            if (eventData.dragging) return;
            _hand.ToggleSelection(this);
        }

        public void SetSelected(bool on)
        {
            IsSelected = on;
            _rect.localScale = Vector3.one * (on ? selectedScale : 1f);
            // Solo se "levanta" cuando esta en la mano.
            if (!_isDragging && _currentCell == null)
                _targetPosition = on ? _homePosition + Vector2.up * liftAmount : _homePosition;
            ApplyOutline();
        }

        private void ApplyOutline()
        {
            if (_outline != null)
                _outline.effectColor = IsSelected ? selectedOutline : normalOutline;
        }

        // ---------------------------------------------------------------- Drag & Drop
        public void OnBeginDrag(PointerEventData eventData)
        {
            _isDragging = true;
            _placedThisDrag = false;

            // Si venia de una casilla, la liberamos (recordandola por si hay que revertir).
            _originCell = _currentCell;
            if (_currentCell != null)
            {
                _currentCell.SetOccupant(null);
                _currentCell = null;
            }

            _hand.EnsureSelected(this);              // levanta la carta e ilumina el tablero

            transform.SetParent(_dragLayer, true);   // capa superior: se dibuja sobre todo
            transform.SetAsLastSibling();
            _canvasGroup.blocksRaycasts = false;      // deja "ver" la casilla debajo del puntero
            _rect.localScale = Vector3.one * dragScale;

            MoveToPointer(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_isDragging) MoveToPointer(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _isDragging = false;
            _canvasGroup.blocksRaycasts = true;
            _rect.localScale = Vector3.one;

            // Si ninguna casilla lo acepto (OnDrop no se llamo), revertimos.
            if (!_placedThisDrag)
            {
                if (_originCell != null) PlaceInCell(_originCell);
                else ReturnToHand();
            }

            _placedThisDrag = false;
            _hand.ClearSelection();                   // apaga la iluminacion del tablero
        }

        private void MoveToPointer(PointerEventData eventData)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _dragLayer, eventData.position, _canvas.worldCamera, out var local))
                _rect.anchoredPosition = local;
        }

        // ---------------------------------------------------------------- Colocacion
        /// <summary>La casilla llama esto desde OnDrop (se ejecuta antes que OnEndDrag).</summary>
        public void NotifyPlaced(GridCell cell)
        {
            _placedThisDrag = true;
            PlaceInCell(cell);
        }

        private void PlaceInCell(GridCell cell)
        {
            transform.SetParent(cell.transform, true);
            transform.SetAsLastSibling();
            _currentCell = cell;
            cell.SetOccupant(this);
            _targetPosition = Vector2.zero;           // se desliza al centro de la casilla
        }

        private void ReturnToHand()
        {
            transform.SetParent(_hand.HandRect, true);
            _currentCell = null;
            _targetPosition = _homePosition;
        }
    }
}
