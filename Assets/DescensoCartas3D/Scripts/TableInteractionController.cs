using UnityEngine;
using UnityEngine.EventSystems;

namespace DescensoCartas3D
{
    /// <summary>
    /// Máquina de estados de interacción híbrida:
    ///  - Arrastrar: presiona y mueve; suelta sobre una casilla válida para colocar.
    ///  - Click-para-colocar: click en la carta (se alza), luego click en una casilla válida.
    /// Si sueltas/eliges un sitio inválido, la carta regresa a su origen (mano o casilla).
    /// Cancela con ESC o click derecho. Solo se resaltan las casillas válidas y el input
    /// se ignora mientras una carta anima su colocación o regreso.
    /// </summary>
    public class TableInteractionController : MonoBehaviour
    {
        private enum State { Idle, MaybeDrag, Dragging, Selected, Busy }

        [SerializeField] private Camera _camera;
        [SerializeField] private BoardManager3D _board;

        [Header("Ajustes")]
        [Tooltip("Cuánto se alza la carta al tomarla / arrastrarla.")]
        [SerializeField] private float hoverHeight = 0.35f;
        [Tooltip("Píxeles de movimiento para pasar de click a arrastre.")]
        [SerializeField] private float dragThreshold = 8f;
        [SerializeField] private float maxPickDistance = 2000f;

        private State _state = State.Idle;
        private Card3D _active;
        private BoardSlot _originSlot;
        private Vector3 _grabAnchor;
        private Vector2 _pressPos;
        private bool _toggleCandidate;
        private Plane _tablePlane;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            if (_board == null) _board = FindAnyObjectByType<BoardManager3D>();
            _tablePlane = new Plane(Vector3.up, Vector3.zero);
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

        private void UpdateIdle()
        {
            if (!PressedDown()) return;
            Classify(out Card3D card, out _);
            if (card != null) GrabPreview(card, false);
        }

        private void UpdateMaybeDrag()
        {
            if (Canceled()) { CancelActive(); return; }

            if (Input.GetMouseButtonUp(0))
            {
                if (_toggleCandidate) CancelActive();
                else _state = State.Selected;
                return;
            }

            if (((Vector2)Input.mousePosition - _pressPos).magnitude > dragThreshold)
            {
                _active.SetColliderEnabled(false);
                _state = State.Dragging;
            }
        }

        private void UpdateDragging()
        {
            if (Canceled()) { CancelActive(); return; }

            BoardSlot valid = FollowAndFindSlot();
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
            if (card != null) { RestoreActive(); if (_board != null) _board.ClearHighlights(); GrabPreview(card, false); return; }

            CancelActive();
        }

        private void UpdateBusy()
        {
            if (_active == null || _active.IsResting) { _active = null; _originSlot = null; _state = State.Idle; }
        }

        // Sigue el cursor sobre la mesa e imanta la carta a la casilla válida bajo él.
        private BoardSlot FollowAndFindSlot()
        {
            Ray ray = _camera.ScreenPointToRay(Input.mousePosition);
            BoardSlot slot = null;
            Vector3 point;
            if (Physics.Raycast(ray, out RaycastHit hit, maxPickDistance))
            {
                point = hit.point;
                slot = hit.collider.GetComponentInParent<BoardSlot>();
            }
            else if (_tablePlane.Raycast(ray, out float enter))
            {
                point = ray.GetPoint(enter);
            }
            else
            {
                return null;
            }

            BoardSlot valid = (slot != null && slot.CanAccept(_active)) ? slot : null;
            Vector3 target = (valid != null ? valid.PlacePoint : point) + Vector3.up * hoverHeight;
            _active.SetTargetImmediate(target, _active.HomeRot);
            return valid;
        }

        private void GrabPreview(Card3D card, bool toggleCandidate)
        {
            _active = card;
            _originSlot = card.Slot;
            _grabAnchor = _originSlot != null ? _originSlot.PlacePoint : card.HomePos;
            if (_originSlot != null) { _originSlot.SetOccupant(null); card.Slot = null; }

            if (_board != null) _board.HighlightValidFor(card, true);
            card.SetTarget(_grabAnchor + Vector3.up * hoverHeight, card.HomeRot);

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
