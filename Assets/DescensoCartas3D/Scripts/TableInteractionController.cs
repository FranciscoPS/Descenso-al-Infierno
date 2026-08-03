using UnityEngine;
using UnityEngine.EventSystems;

namespace DescensoCartas3D
{
    /// <summary>
    /// Máquina de estados de interacción híbrida para colocar cartas:
    ///  - Arrastrar: presiona y mueve; suelta sobre una casilla válida para colocar.
    ///  - Click-para-colocar: click en la carta (se alza), luego click en una casilla válida.
    /// Si sueltas o eliges un sitio inválido, la carta regresa a su origen (mano o casilla).
    /// Cancela con ESC o click derecho. Solo se resaltan las casillas válidas y el input
    /// se ignora mientras una carta anima su colocación o regreso.
    /// </summary>
    public class TableInteractionController : MonoBehaviour
    {
        private enum State { Idle, MaybeDrag, Dragging, Selected, Busy }

        [SerializeField] private Camera _camera;
        [SerializeField] private BoardManager3D _board;

        [Header("Ajustes")]
        [Tooltip("Altura a la que se alza la carta al tomarla.")]
        [SerializeField] private float liftHeight = 0.55f;
        [Tooltip("Altura a la que flota la carta mientras se arrastra.")]
        [SerializeField] private float dragHeight = 1.0f;
        [Tooltip("Píxeles de movimiento para pasar de click a arrastre.")]
        [SerializeField] private float dragThreshold = 8f;
        [SerializeField] private float maxPickDistance = 2000f;

        private State _state = State.Idle;
        private Card3D _active;
        private BoardSlot _originSlot;      // de dónde salió la carta (para revertir)
        private Vector3 _grabAnchor;        // punto sobre el que se alza
        private Vector2 _pressPos;
        private bool _toggleCandidate;      // se volvió a presionar la carta ya seleccionada
        private Plane _dragPlane;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            if (_board == null) _board = FindAnyObjectByType<BoardManager3D>();
            _dragPlane = new Plane(Vector3.up, new Vector3(0f, dragHeight, 0f));
        }

        private void Update()
        {
            if (_camera == null) return;
            switch (_state)
            {
                case State.Idle: UpdateIdle(); break;
                case State.MaybeDrag: UpdateMaybeDrag(); break;
                case State.Dragging: UpdateDragging(); break;
                case State.Selected: UpdateSelected(); break;
                case State.Busy: UpdateBusy(); break;
            }
        }

        // ---------------------------------------------------------------- estados
        private void UpdateIdle()
        {
            if (!PressedDown()) return;
            Classify(out Card3D card, out _);
            if (card != null) GrabPreview(card, toggleCandidate: false);
        }

        private void UpdateMaybeDrag()
        {
            if (Canceled()) { CancelActive(); return; }

            if (Input.GetMouseButtonUp(0))
            {
                if (_toggleCandidate) CancelActive();   // volver a clicar la carta seleccionada la baja
                else _state = State.Selected;           // fue un click: queda seleccionada
                return;
            }

            if (((Vector2)Input.mousePosition - _pressPos).magnitude > dragThreshold)
            {
                _active.SetColliderEnabled(false);      // deja ver la casilla bajo el cursor
                _state = State.Dragging;
            }
        }

        private void UpdateDragging()
        {
            if (Canceled()) { CancelActive(); return; }

            Ray ray = _camera.ScreenPointToRay(Input.mousePosition);
            if (_dragPlane.Raycast(ray, out float enter))
                _active.SetTarget(ray.GetPoint(enter), _active.HomeRot);

            Classify(out _, out BoardSlot slot);
            BoardSlot valid = (slot != null && slot.CanAccept(_active)) ? slot : null;
            if (_board != null) _board.SetHover(valid);

            if (Input.GetMouseButtonUp(0))
            {
                if (valid != null) Commit(valid);
                else CancelActive();
            }
        }

        private void UpdateSelected()
        {
            if (Canceled()) { CancelActive(); return; }
            if (!PressedDown()) return;

            Classify(out Card3D card, out BoardSlot slot);

            if (slot != null && slot.CanAccept(_active)) { Commit(slot); return; }
            if (card == _active) { _pressPos = Input.mousePosition; _toggleCandidate = true; _state = State.MaybeDrag; return; }
            if (card != null) { RestoreActive(); if (_board != null) _board.ClearHighlights(); GrabPreview(card, toggleCandidate: false); return; }

            CancelActive();   // click en vacío: la carta regresa
        }

        private void UpdateBusy()
        {
            if (_active == null || _active.IsResting) { _active = null; _originSlot = null; _state = State.Idle; }
        }

        // ---------------------------------------------------------------- acciones
        private void GrabPreview(Card3D card, bool toggleCandidate)
        {
            _active = card;
            _originSlot = card.Slot;
            _grabAnchor = _originSlot != null ? _originSlot.PlacePoint : card.HomePos;
            if (_originSlot != null) { _originSlot.SetOccupant(null); card.Slot = null; }

            if (_board != null) _board.HighlightValidFor(card, true);
            card.SetTarget(_grabAnchor + Vector3.up * liftHeight, card.HomeRot);

            _pressPos = Input.mousePosition;
            _toggleCandidate = toggleCandidate;
            _state = State.MaybeDrag;
        }

        private void Commit(BoardSlot slot)
        {
            slot.SetOccupant(_active);
            _active.Slot = slot;
            _active.SetTarget(slot.PlacePoint, _active.HomeRot);
            _active.SetColliderEnabled(true);
            if (_board != null) _board.ClearHighlights();
            _state = State.Busy;
        }

        private void RestoreActive()
        {
            if (_originSlot != null)
            {
                _originSlot.SetOccupant(_active);
                _active.Slot = _originSlot;
                _active.SetTarget(_originSlot.PlacePoint, _active.HomeRot);
            }
            else
            {
                _active.Slot = null;
                _active.SetTarget(_active.HomePos, _active.HomeRot);
            }
            _active.SetColliderEnabled(true);
        }

        private void CancelActive()
        {
            RestoreActive();
            if (_board != null) _board.ClearHighlights();
            _state = State.Busy;
        }

        // ---------------------------------------------------------------- utilidades
        private bool PressedDown() => Input.GetMouseButtonDown(0) && !IsPointerOverUI();

        private static bool Canceled() => Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1);

        private void Classify(out Card3D card, out BoardSlot slot)
        {
            card = null; slot = null;
            Ray ray = _camera.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, maxPickDistance))
            {
                card = hit.collider.GetComponentInParent<Card3D>();
                if (card == null) slot = hit.collider.GetComponentInParent<BoardSlot>();
            }
        }

        private static bool IsPointerOverUI()
            => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
