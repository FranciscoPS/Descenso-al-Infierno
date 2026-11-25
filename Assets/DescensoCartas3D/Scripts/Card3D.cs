using UnityEngine;

namespace DescensoCartas3D
{
    [RequireComponent(typeof(Collider))]
    public class Card3D : MonoBehaviour
    {
        [SerializeField] private string cardKey;

        [Header("Imagen de la carta")]
        [Tooltip("SpriteRenderer del objeto Image dentro del prefab.")]
        [SerializeField] private SpriteRenderer imageRenderer;
        [Tooltip("Arrastra aquí el sprite de esta carta. Puedes asignar uno distinto en cada instancia de la escena.")]
        [SerializeField] private Sprite cardImage;

        [Header("Movimiento")]
        [SerializeField, Min(0.01f)] private float moveSpeed = 30f;
        [SerializeField, Min(0.01f)] private float rotateSpeed = 22f;
        [SerializeField, Min(0.0001f)] private float restThreshold = 0.02f;

        public BoardSlot Slot { get; internal set; }
        public event System.Action PoseChanged;
        /// <summary>
        /// Where the card waits in the hand. Kept in the parent's space, so the hand moves with the table when the
        /// island floats and a card sent home lands where the hand is now.
        /// </summary>
        public Vector3 HomePos => _cachedTransform != null && _cachedTransform.parent != null ? _cachedTransform.parent.TransformPoint(_homeLocalPos) : _homeLocalPos;
        public Quaternion HomeRot => _cachedTransform != null && _cachedTransform.parent != null ? _cachedTransform.parent.rotation * _homeLocalRot : _homeLocalRot;
        public bool IsResting => !_isMoving;
        /// <summary>La ilustración de esta carta (la misma que lleva pintada), para mostrarla en grande en la interfaz.</summary>
        public Sprite CardImage => cardImage;
        public string CardKey
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(cardKey)) return cardKey;
                const string cloneSuffix = "(Clone)";
                return name.EndsWith(cloneSuffix, System.StringComparison.Ordinal)
                    ? name.Substring(0, name.Length - cloneSuffix.Length)
                    : name;
            }
        }

        private Transform _cachedTransform;
        private Vector3 _homeLocalPos;
        private Quaternion _homeLocalRot = Quaternion.identity;
        private Collider[] _colliders;
        private bool[] _colliderStates;
        private Vector3 _targetPos;
        private Quaternion _targetRot;
        private bool _isMoving;
        private bool _collidersDisabled;

        private const float RotationRestThreshold = 0.1f;

        private void Awake()
        {
            _cachedTransform = transform;
            _colliders = GetComponentsInChildren<Collider>(true);
            _colliderStates = new bool[_colliders.Length];
            if (TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
            _homeLocalPos = _cachedTransform.localPosition;
            _homeLocalRot = _cachedTransform.localRotation;
            _targetPos = _cachedTransform.position;
            _targetRot = _cachedTransform.rotation;
            _isMoving = false;
            ApplyCardImage();
            if (enabled) enabled = false;
        }

        private void OnValidate()
        {
            moveSpeed = Mathf.Max(0.01f, moveSpeed);
            rotateSpeed = Mathf.Max(0.01f, rotateSpeed);
            restThreshold = Mathf.Max(0.0001f, restThreshold);
#if UNITY_EDITOR
            // OnValidate can run during asset loading; refresh the renderer on the editor thread.
            UnityEditor.EditorApplication.delayCall -= RefreshCardImageInEditor;
            UnityEditor.EditorApplication.delayCall += RefreshCardImageInEditor;
#endif
        }

        private void ApplyCardImage()
        {
            if (imageRenderer != null && imageRenderer.sprite != cardImage)
                imageRenderer.sprite = cardImage;
        }

#if UNITY_EDITOR
        private void RefreshCardImageInEditor()
        {
            if (this != null) ApplyCardImage();
        }
#endif

        private void OnDestroy()
        {
            BoardSlot slot = Slot;
            if (slot != null && slot.Board != null) slot.Board.Remove(this);
        }

        private void OnDisable()
        {
            if (!_isMoving || _cachedTransform == null) return;
            FinishMovement();
        }

        private void Update()
        {
            PerformanceFrameBudget.RequestFullRate(0.1f);
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.CardMotion);
            _cachedTransform.position = Vector3.Lerp(_cachedTransform.position, _targetPos, Time.deltaTime * moveSpeed);
            _cachedTransform.rotation = Quaternion.Slerp(_cachedTransform.rotation, _targetRot, Time.deltaTime * rotateSpeed);
            PhysicsQuerySync.MarkTransformsDirty();

            if (HasReachedTarget() || !gameObject.activeInHierarchy) FinishMovement();
            else PoseChanged?.Invoke();
        }

        public void SetTarget(Vector3 pos, Quaternion rot)
        {
            _targetPos = pos;
            _targetRot = rot;

            if (HasReachedTarget() || !gameObject.activeInHierarchy) FinishMovement();
            else
            {
                _isMoving = true;
                PerformanceFrameBudget.RequestFullRate(1f);
                if (!enabled) enabled = true;
            }
        }

        public void ConfigureIdentity(string key)
        {
            cardKey = key;
        }

        public void SetTargetImmediate(Vector3 pos, Quaternion rot)
        {
            _targetPos = pos; _targetRot = rot;
            _cachedTransform.SetPositionAndRotation(pos, rot);
            PhysicsQuerySync.MarkTransformsDirty();
            _isMoving = false;
            if (enabled) enabled = false;
            PoseChanged?.Invoke();
        }

        private bool HasReachedTarget()
            => (_cachedTransform.position - _targetPos).sqrMagnitude <= restThreshold * restThreshold
               && Quaternion.Angle(_cachedTransform.rotation, _targetRot) <= RotationRestThreshold;

        private void FinishMovement()
        {
            _cachedTransform.SetPositionAndRotation(_targetPos, _targetRot);
            PhysicsQuerySync.MarkTransformsDirty();
            _isMoving = false;
            if (enabled) enabled = false;
            PoseChanged?.Invoke();
        }

        public void SetColliderEnabled(bool on)
        {
            if (on)
            {
                if (!_collidersDisabled) return;
                for (int i = 0; i < _colliders.Length; i++)
                {
                    Collider collider = _colliders[i];
                    if (collider != null) collider.enabled = _colliderStates[i];
                }

                _collidersDisabled = false;
                PhysicsQuerySync.MarkTransformsDirty();
                return;
            }

            if (_collidersDisabled) return;
            for (int i = 0; i < _colliders.Length; i++)
            {
                Collider collider = _colliders[i];
                if (collider == null) continue;
                _colliderStates[i] = collider.enabled;
                collider.enabled = false;
            }

            _collidersDisabled = true;
            PhysicsQuerySync.MarkTransformsDirty();
        }
    }
}
