using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Trauma-based camera shake and field-of-view punches for impacts. The camera is
    /// static in this prototype, so the base pose is captured when a shake starts and
    /// restored exactly when it settles.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)] // move the camera before the overlay projects onto it
    public sealed class CombatCameraShake : MonoBehaviour
    {
        private const float MaxOffset = 0.32f;
        private const float MaxAngle = 1.7f;
        private const float Frequency = 21f;

        private Camera _camera;
        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private float _baseFov;
        private bool _active;
        private float _trauma;
        private float _decayPerSecond;
        private float _punchStrength;
        private float _punchDuration;
        private float _punchElapsed;
        private float _seed;

        public static CombatCameraShake Ensure(Camera camera)
        {
            if (camera == null) return null;
            CombatCameraShake shake = camera.GetComponent<CombatCameraShake>();
            if (shake == null) shake = camera.gameObject.AddComponent<CombatCameraShake>();
            shake._camera = camera;
            return shake;
        }

        /// <param name="strength">0..1 trauma added; 0.25 is a light tap, 1 a heavy hit.</param>
        public void Shake(float strength, float duration)
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera == null) return;
            Activate();
            _trauma = Mathf.Clamp01(_trauma + Mathf.Clamp01(strength));
            _decayPerSecond = Mathf.Max(_decayPerSecond, _trauma / Mathf.Max(0.08f, duration));
            _seed = Random.value * 100f;
            PerformanceFrameBudget.RequestFullRate(duration + 0.1f);
        }

        /// <summary>Quick zoom-in that relaxes back to the base field of view.</summary>
        public void Punch(float fovDelta, float duration)
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera == null || _camera.orthographic) return;
            Activate();
            _punchStrength = fovDelta;
            _punchDuration = Mathf.Max(0.05f, duration);
            _punchElapsed = 0f;
            PerformanceFrameBudget.RequestFullRate(duration + 0.1f);
        }

        public void Stop()
        {
            if (!_active) return;
            _active = false;
            _trauma = 0f;
            _punchStrength = 0f;
            transform.localPosition = _basePosition;
            transform.localRotation = _baseRotation;
            if (_camera != null) _camera.fieldOfView = _baseFov;
        }

        private void Activate()
        {
            if (_active) return;
            _active = true;
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;
            _baseFov = _camera.fieldOfView;
            _decayPerSecond = 0f;
        }

        private void LateUpdate()
        {
            if (!_active) return;
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            PerformanceFrameBudget.RequestFullRate();

            float shake = _trauma * _trauma;
            float time = Time.unscaledTime * Frequency;
            float x = (Mathf.PerlinNoise(_seed, time) * 2f - 1f) * shake;
            float y = (Mathf.PerlinNoise(_seed + 31f, time) * 2f - 1f) * shake;
            float roll = (Mathf.PerlinNoise(_seed + 67f, time) * 2f - 1f) * shake;
            float pitch = (Mathf.PerlinNoise(_seed + 97f, time * 0.8f) * 2f - 1f) * shake;
            transform.localPosition = _basePosition + transform.localRotation * new Vector3(x * MaxOffset, y * MaxOffset * 0.6f, 0f);
            transform.localRotation = _baseRotation * Quaternion.Euler(pitch * MaxAngle * 0.5f, 0f, roll * MaxAngle);
            _trauma = Mathf.Max(0f, _trauma - _decayPerSecond * delta);

            float punch = 0f;
            if (_punchStrength != 0f)
            {
                _punchElapsed += delta;
                float progress = Mathf.Clamp01(_punchElapsed / _punchDuration);
                punch = _punchStrength * Mathf.Sin(progress * Mathf.PI) * (1f - progress * 0.4f);
                if (progress >= 1f) _punchStrength = 0f;
            }
            _camera.fieldOfView = _baseFov + punch;

            if (_trauma <= 0f && _punchStrength == 0f) Stop();
        }

        private void OnDisable() => Stop();
    }
}
