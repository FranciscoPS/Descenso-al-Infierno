using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// Carta controlada por TableInteractionController (sin física). Se desliza
    /// suavemente hacia una pose objetivo: mano, alzada o casilla.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Card3D : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 30f;
        [SerializeField] private float rotateSpeed = 22f;
        [SerializeField] private float restThreshold = 0.02f;

        public BoardSlot Slot { get; set; }
        public Vector3 HomePos { get; private set; }
        public Quaternion HomeRot { get; private set; }
        public bool IsResting => (transform.position - _targetPos).sqrMagnitude < restThreshold * restThreshold;

        private Collider _collider;
        private Vector3 _targetPos;
        private Quaternion _targetRot;

        private void Awake()
        {
            _collider = GetComponent<Collider>();
            if (TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;   // por si quedó de la versión con física
            HomePos = _targetPos = transform.position;
            HomeRot = _targetRot = transform.rotation;
        }

        private void Update()
        {
            transform.position = Vector3.Lerp(transform.position, _targetPos, Time.deltaTime * moveSpeed);
            transform.rotation = Quaternion.Slerp(transform.rotation, _targetRot, Time.deltaTime * rotateSpeed);
        }

        public void SetTarget(Vector3 pos, Quaternion rot) { _targetPos = pos; _targetRot = rot; }

        public void SetTargetImmediate(Vector3 pos, Quaternion rot)
        {
            _targetPos = pos; _targetRot = rot;
            transform.SetPositionAndRotation(pos, rot);
        }

        // Se desactiva mientras se arrastra para que el raycast "vea" la casilla debajo.
        public void SetColliderEnabled(bool on) { if (_collider != null) _collider.enabled = on; }
    }
}
