using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DescensoCartas3D
{
    public class TableInteractionController : MonoBehaviour
    {
        private enum State { Idle, MaybeDrag, Dragging, Selected, Busy }

        [SerializeField] private Camera _camera;
        [SerializeField] private BoardManager3D _board;

        [Header("Ajustes")]
        [Tooltip("Cuánto se alza la carta al tomarla / arrastrarla.")]
        [SerializeField, Min(0f)] private float hoverHeight = 0.35f;
        [Tooltip("Píxeles de movimiento para pasar de click a arrastre.")]
        [SerializeField, Min(0f)] private float dragThreshold = 8f;
        [SerializeField, Min(0.01f)] private float maxPickDistance = 2000f;
        [SerializeField] private LayerMask interactionMask = Physics.DefaultRaycastLayers;
        [SerializeField, Min(1)] private int preparationCardLimit = 3;

        public CardInteractionMode InteractionMode => _policy.Mode;
        /// <summary>A card is picked up (dragged or selected) and waiting for its slot: the camera shows the board from above.</summary>
        public bool IsHoldingCard => _active != null && (_state == State.MaybeDrag || _state == State.Dragging || _state == State.Selected);
        public event Action<CardPlacementChange> PlacementCommitted;
        public event Action<Card3D> InteractionCanceled;

        private State _state;
        private ICardInteractionPolicy _policy = LockedCardInteractionPolicy.Instance;
        private Card3D _active;
        private BoardSlot _originSlot;
        private Vector3 _grabAnchor;
        private Quaternion _grabRotation;
        private Vector2 _pressPos;
        private bool _toggleCandidate;
        private Plane _tablePlane;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            if (_board == null) _board = FindAnyObjectByType<BoardManager3D>();
            _policy = new PreparationCardInteractionPolicy(_board, preparationCardLimit);
            _tablePlane = new Plane(Vector3.up, Vector3.zero);
        }

        private void OnDisable()
        {
            Card3D canceledCard = null;
            if (_active != null)
            {
                _active.SetColliderEnabled(true);
                if (_state == State.MaybeDrag || _state == State.Dragging || _state == State.Selected)
                {
                    canceledCard = _active;
                    RestoreActive();
                }
            }

            ResetInteraction();
            if (canceledCard != null) InteractionCanceled?.Invoke(canceledCard);
        }

        private void OnValidate()
        {
            hoverHeight = Mathf.Max(0f, hoverHeight);
            dragThreshold = Mathf.Max(0f, dragThreshold);
            maxPickDistance = Mathf.Max(0.01f, maxPickDistance);
            preparationCardLimit = Mathf.Max(1, preparationCardLimit);
        }

        private void Update()
        {
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.TableInteraction);
            if (_state == State.Busy)
            {
                UpdateBusy();
                return;
            }

            if (_state != State.Idle && _active == null)
            {
                ResetInteraction();
                return;
            }

            if (_camera == null)
            {
                if (_state != State.Idle) CancelActive();
                return;
            }

            switch (_state)
            {
                case State.Idle: UpdateIdle(); break;
                case State.MaybeDrag: UpdateMaybeDrag(); break;
                case State.Dragging: UpdateDragging(); break;
                case State.Selected: UpdateSelected(); break;
            }
        }

        public void Configure(Camera interactionCamera, BoardManager3D boardManager)
        {
            _camera = interactionCamera;
            _board = boardManager;
            if (_policy == null || _policy.Mode == CardInteractionMode.Preparation)
                _policy = new PreparationCardInteractionPolicy(_board, preparationCardLimit);
        }

        public void LockInteraction()
        {
            SetPolicy(LockedCardInteractionPolicy.Instance);
        }

        public void UsePreparationPolicy()
        {
            SetPolicy(new PreparationCardInteractionPolicy(_board, preparationCardLimit));
        }

        public bool BeginCombatMove(Card3D card)
        {
            var policy = new CombatMoveCardInteractionPolicy(card);
            if (!policy.CanSelect(card))
            {
                LockInteraction();
                return false;
            }

            SetPolicy(policy);
            PrepareActive(card);
            if (_board != null && _board.ValidDestinationCount == 0)
            {
                RestoreActive();
                _board.ClearHighlights();
                ResetInteraction();
                LockInteraction();
                return false;
            }

            _toggleCandidate = false;
            _state = State.Selected;
            return true;
        }

        private void UpdateIdle()
        {
            if (!PressedDown()) return;
            Classify(out Card3D card, out _);
            if (_policy.CanSelect(card)) GrabPreview(card, false);
        }

        private void UpdateMaybeDrag()
        {
            if (Canceled())
            {
                CancelActive();
                return;
            }

            if (Input.GetMouseButtonUp(0))
            {
                if (_toggleCandidate) ResolveWithoutDestination();
                else _state = State.Selected;
                return;
            }

            Vector2 pointerDelta = (Vector2)Input.mousePosition - _pressPos;
            if (pointerDelta.sqrMagnitude <= dragThreshold * dragThreshold) return;

            _active.SetColliderEnabled(false);
            _state = State.Dragging;
        }

        private void UpdateDragging()
        {
            if (Canceled())
            {
                CancelActive();
                return;
            }

            BoardSlot valid = FollowAndFindSlot();
            if (_board != null) _board.SetHover(valid);

            if (!Input.GetMouseButtonUp(0)) return;
            if (valid != null) Commit(valid);
            else ResolveWithoutDestination();
        }

        private void UpdateSelected()
        {
            if (Canceled())
            {
                CancelActive();
                return;
            }

            if (!PressedDown()) return;

            Classify(out Card3D card, out BoardSlot slot);
            if (_policy.CanPlace(_active, _originSlot, slot))
            {
                Commit(slot);
                return;
            }

            if (card == _active)
            {
                _pressPos = Input.mousePosition;
                _toggleCandidate = true;
                _state = State.MaybeDrag;
                return;
            }

            if (_policy.CanSelect(card))
            {
                RestoreActive();
                if (_board != null) _board.ClearHighlights();
                GrabPreview(card, false);
                return;
            }

            if (card == null) ResolveWithoutDestination();
        }

        private void UpdateBusy()
        {
            if (_active != null && !_active.IsResting) return;
            _active = null;
            _originSlot = null;
            _state = State.Idle;
            RefreshUpdateState();
        }

        private BoardSlot FollowAndFindSlot()
        {
            Ray ray = _camera.ScreenPointToRay(Input.mousePosition);
            BoardSlot slot = null;
            Vector3 point;

            PhysicsQuerySync.BeforeQuery();
            bool didHit = Physics.Raycast(ray, out RaycastHit hit, maxPickDistance, interactionMask, QueryTriggerInteraction.Ignore);
            RuntimePerformanceCounters.RecordRaycast(didHit ? 1 : 0);
            if (didHit)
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

            BoardSlot valid = _policy.CanPlace(_active, _originSlot, slot) ? slot : null;
            Vector3 targetPosition = (valid != null ? valid.PlacePoint : point) + Vector3.up * hoverHeight;
            Quaternion targetRotation = valid != null ? valid.PlaceRotation : _grabRotation;
            _active.SetTargetImmediate(targetPosition, targetRotation);
            return valid;
        }

        private void GrabPreview(Card3D card, bool toggleCandidate)
        {
            PrepareActive(card);
            _pressPos = Input.mousePosition;
            _toggleCandidate = toggleCandidate;
            _state = State.MaybeDrag;
        }

        private void PrepareActive(Card3D card)
        {
            _active = card;
            _originSlot = card.Slot;
            _grabAnchor = _originSlot != null ? _originSlot.PlacePoint : card.HomePos;
            _grabRotation = _originSlot != null ? _originSlot.PlaceRotation : card.HomeRot;

            if (_board != null) _board.HighlightValidFor(card, true, IsValidDestination);
            card.SetTarget(_grabAnchor + Vector3.up * hoverHeight, _grabRotation);
        }

        private void Commit(BoardSlot slot)
        {
            Card3D card = _active;
            BoardSlot origin = _originSlot;
            if (_board != null) _board.ClearHighlights();
            _state = State.Busy;

            if (!TryPlace(card, slot))
            {
                CancelActive();
                return;
            }

            card.SetTarget(slot.PlacePoint, slot.PlaceRotation);
            card.SetColliderEnabled(true);
            PlacementCommitted?.Invoke(new CardPlacementChange(card, origin, slot));
        }

        private void RestoreActive()
        {
            if (_active == null) return;

            if (_originSlot != null && _originSlot.Occupant == _active)
            {
                _active.SetTarget(_originSlot.PlacePoint, _originSlot.PlaceRotation);
            }
            else
            {
                _active.SetTarget(_active.HomePos, _active.HomeRot);
            }

            _active.SetColliderEnabled(true);
        }

        private void CancelActive()
        {
            Card3D canceledCard = _active;
            RestoreActive();
            if (_board != null) _board.ClearHighlights();
            _state = State.Busy;
            if (canceledCard != null) InteractionCanceled?.Invoke(canceledCard);
        }

        private void ReturnActiveToHand()
        {
            if (_active == null)
            {
                ResetInteraction();
                return;
            }

            if (!_policy.CanReturnToHand(_active, _originSlot))
            {
                CancelActive();
                return;
            }

            Card3D card = _active;
            BoardSlot origin = card.Slot;
            BoardManager3D owner = _active.Slot != null ? _active.Slot.Board : _board;
            if (_board != null) _board.ClearHighlights();
            if (owner != null && owner != _board) owner.ClearHighlights();
            _state = State.Busy;

            if (!TryRemove(card))
            {
                RestoreActive();
                InteractionCanceled?.Invoke(card);
                return;
            }

            card.SetTarget(card.HomePos, card.HomeRot);
            card.SetColliderEnabled(true);
            if (origin != null) PlacementCommitted?.Invoke(new CardPlacementChange(card, origin, null));
        }

        private void ResolveWithoutDestination()
        {
            if (_policy.CanReturnToHand(_active, _originSlot)) ReturnActiveToHand();
            else CancelActive();
        }

        private bool TryPlace(Card3D card, BoardSlot slot)
        {
            BoardManager3D owner = _board != null ? _board : slot != null ? slot.Board : null;
            if (owner != null)
            {
                _board = owner;
                return owner.TryPlace(card, slot);
            }

            if (card == null || slot == null || !slot.CanAccept(card)) return false;

            BoardSlot origin = card.Slot;
            if (origin != null && origin != slot && origin.Occupant == card) origin.SetOccupant(null);
            slot.SetOccupant(card);
            card.Slot = slot;
            return true;
        }

        private bool TryRemove(Card3D card)
        {
            if (card == null) return false;

            BoardSlot slot = card.Slot;
            if (slot == null) return true;

            BoardManager3D owner = slot.Board != null ? slot.Board : _board;
            if (owner != null)
            {
                _board = owner;
                return owner.Remove(card);
            }

            if (slot.Occupant != card) return false;
            slot.SetOccupant(null);
            card.Slot = null;
            return true;
        }

        private void ResetInteraction()
        {
            if (_board != null) _board.ClearHighlights();
            _active = null;
            _originSlot = null;
            _toggleCandidate = false;
            _state = State.Idle;
        }

        private void SetPolicy(ICardInteractionPolicy policy)
        {
            if (policy == null) policy = LockedCardInteractionPolicy.Instance;
            _policy = policy;

            if (_active != null
                && (_state == State.MaybeDrag || _state == State.Dragging || _state == State.Selected))
                CancelActive();
            else if (_state == State.Idle)
                ResetInteraction();

            RefreshUpdateState();
        }

        private void RefreshUpdateState()
        {
            bool shouldRun = _policy.Mode != CardInteractionMode.Locked || _state != State.Idle;
            if (enabled != shouldRun) enabled = shouldRun;
        }

        private bool IsValidDestination(BoardSlot slot)
            => _policy.CanPlace(_active, _originSlot, slot);

        private bool PressedDown() => Input.GetMouseButtonDown(0) && !IsPointerOverUI();

        private static bool Canceled() => Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1);

        private void Classify(out Card3D card, out BoardSlot slot)
        {
            card = null;
            slot = null;
            Ray ray = _camera.ScreenPointToRay(Input.mousePosition);

            PhysicsQuerySync.BeforeQuery();
            bool didHit = Physics.Raycast(ray, out RaycastHit hit, maxPickDistance, interactionMask, QueryTriggerInteraction.Ignore);
            RuntimePerformanceCounters.RecordRaycast(didHit ? 1 : 0);
            if (!didHit)
                return;

            card = hit.collider.GetComponentInParent<Card3D>();
            if (card == null) slot = hit.collider.GetComponentInParent<BoardSlot>();
        }

        private static bool IsPointerOverUI()
            => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
