using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>Eases an item card towards its target pose and sleeps when it arrives.</summary>
    [DisallowMultipleComponent]
    public sealed class CombatItemCardMotionUI : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private Vector2 _targetPosition;
        private Quaternion _targetRotation;
        private Vector3 _targetScale;
        private float _speed = 16f;
        private bool _initialized;

        private void Awake()
        {
            Initialize();
            enabled = false;
        }

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _rectTransform = transform as RectTransform;
            _targetPosition = _rectTransform != null ? _rectTransform.anchoredPosition : Vector2.zero;
            _targetRotation = transform.localRotation;
            _targetScale = transform.localScale;
        }

        private void Update()
        {
            PerformanceFrameBudget.RequestFullRate(0.1f);
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.ItemMotion);
            if (_rectTransform == null)
            {
                enabled = false;
                return;
            }

            float interpolation = 1f - Mathf.Exp(-_speed * Time.unscaledDeltaTime);
            _rectTransform.anchoredPosition = Vector2.Lerp(_rectTransform.anchoredPosition, _targetPosition, interpolation);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, _targetRotation, interpolation);
            transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, interpolation);

            if (!HasReachedTarget()) return;

            SetImmediate(_targetPosition, _targetRotation.eulerAngles.z, _targetScale);
        }

        public void SetTarget(Vector2 position, float rotation, Vector3 scale, float speed)
        {
            Initialize();
            Quaternion targetRotation = Quaternion.Euler(0f, 0f, rotation);
            bool targetChanged = (_targetPosition - position).sqrMagnitude > 0.0001f
                                 || Quaternion.Angle(_targetRotation, targetRotation) > 0.01f
                                 || (_targetScale - scale).sqrMagnitude > 0.000001f;
            _targetPosition = position;
            _targetRotation = targetRotation;
            _targetScale = scale;
            _speed = Mathf.Max(1f, speed);
            if (_rectTransform == null)
            {
                enabled = false;
                return;
            }

            if (!targetChanged && enabled) return;
            if (HasReachedTarget())
            {
                enabled = false;
                return;
            }

            PerformanceFrameBudget.RequestFullRate(0.6f);
            enabled = true;
        }

        public void SetImmediate(Vector2 position, float rotation, Vector3 scale)
        {
            Initialize();
            _targetPosition = position;
            _targetRotation = Quaternion.Euler(0f, 0f, rotation);
            _targetScale = scale;
            if (_rectTransform != null) _rectTransform.anchoredPosition = position;
            transform.localRotation = _targetRotation;
            transform.localScale = scale;
            enabled = false;
        }

        private bool HasReachedTarget()
        {
            return _rectTransform != null
                   && (_rectTransform.anchoredPosition - _targetPosition).sqrMagnitude <= 0.04f
                   && Quaternion.Angle(transform.localRotation, _targetRotation) <= 0.08f
                   && (transform.localScale - _targetScale).sqrMagnitude <= 0.000004f;
        }
    }
}
