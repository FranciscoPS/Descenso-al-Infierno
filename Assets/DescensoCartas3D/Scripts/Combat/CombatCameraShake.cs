using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Trauma-based camera shake and field-of-view punches for impacts. On its own it captures
    /// the camera pose when a shake starts and restores it exactly when it settles. When a
    /// <see cref="CombatCameraDirector"/> moves the camera it is <see cref="Driven"/>: it stops
    /// touching the transform and only hands the director this frame's offsets (<see cref="Sample"/>),
    /// which the director layers on top of the shot it is travelling through.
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
        private bool _driven;
        private float _trauma;
        private float _decayPerSecond;
        private float _punchStrength;
        private float _punchDuration;
        private float _punchElapsed;
        private float _seed;
        private float _noiseTime;

        /// <summary>Scales every shake and punch; 0 turns them off (camera motion accessibility setting).</summary>
        public float Intensity { get; set; } = 1f;

        /// <summary>
        /// True while a director owns the camera: the shake only computes offsets for it. Turning it
        /// on in the middle of a standalone shake puts the camera back on its base pose first.
        /// </summary>
        public bool Driven
        {
            get => _driven;
            set
            {
                if (_driven == value) return;
                if (_active && !_driven) RestoreBase();
                _driven = value;
                if (_active && !_driven) CaptureBase();
            }
        }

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
            if (_camera == null || Intensity <= 0f) return;
            Activate();
            _trauma = Mathf.Clamp01(_trauma + Mathf.Clamp01(strength * Intensity));
            _decayPerSecond = Mathf.Max(_decayPerSecond, _trauma / Mathf.Max(0.08f, duration));
            _seed = Random.value * 100f;
            PerformanceFrameBudget.RequestFullRate(duration + 0.1f);
        }

        /// <summary>Quick zoom-in that relaxes back to the base field of view.</summary>
        public void Punch(float fovDelta, float duration)
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera == null || _camera.orthographic || Intensity <= 0f) return;
            Activate();
            _punchStrength = fovDelta * Intensity;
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
            if (!_driven) RestoreBase();
        }

        /// <summary>
        /// Driven mode: advance the shake by <paramref name="delta"/> seconds and return this frame's
        /// position offset (camera space), rotation offset and field-of-view punch. Zero when idle.
        /// </summary>
        public void Sample(float delta, out Vector3 localOffset, out Quaternion rotationOffset, out float fovOffset)
        {
            localOffset = Vector3.zero;
            rotationOffset = Quaternion.identity;
            fovOffset = 0f;
            if (!_active) return;
            Advance(delta, out localOffset, out rotationOffset, out fovOffset);
            if (_trauma <= 0f && _punchStrength == 0f) _active = false;
        }

        private void Activate()
        {
            if (_active) return;
            _active = true;
            _decayPerSecond = 0f;
            if (!_driven) CaptureBase();
        }

        private void CaptureBase()
        {
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;
            _baseFov = _camera != null ? _camera.fieldOfView : 60f;
        }

        private void RestoreBase()
        {
            transform.localPosition = _basePosition;
            transform.localRotation = _baseRotation;
            if (_camera != null) _camera.fieldOfView = _baseFov;
        }

        private void LateUpdate()
        {
            if (!_active || _driven) return;
            float delta = CombatPresentationSpeed.Delta(Time.unscaledDeltaTime);
            Advance(delta, out Vector3 offset, out Quaternion rotation, out float punch);
            transform.localPosition = _basePosition + _baseRotation * offset;
            transform.localRotation = _baseRotation * rotation;
            _camera.fieldOfView = _baseFov + punch;
            if (_trauma <= 0f && _punchStrength == 0f) Stop();
        }

        private void Advance(float delta, out Vector3 offset, out Quaternion rotation, out float punch)
        {
            PerformanceFrameBudget.RequestFullRate();

            float shake = _trauma * _trauma;
            // The noise runs on the same (presentation-speed scaled) delta as the decay: a frozen presentation holds one fixed
            // offset instead of jittering, and at speed 1 it advances at the same rate as the real clock did.
            _noiseTime += delta * Frequency;
            float time = _noiseTime;
            float x = (Mathf.PerlinNoise(_seed, time) * 2f - 1f) * shake;
            float y = (Mathf.PerlinNoise(_seed + 31f, time) * 2f - 1f) * shake;
            float roll = (Mathf.PerlinNoise(_seed + 67f, time) * 2f - 1f) * shake;
            float pitch = (Mathf.PerlinNoise(_seed + 97f, time * 0.8f) * 2f - 1f) * shake;
            offset = new Vector3(x * MaxOffset, y * MaxOffset * 0.6f, 0f);
            rotation = Quaternion.Euler(pitch * MaxAngle * 0.5f, 0f, roll * MaxAngle);
            _trauma = Mathf.Max(0f, _trauma - _decayPerSecond * delta);

            punch = 0f;
            if (_punchStrength != 0f)
            {
                _punchElapsed += delta;
                float progress = Mathf.Clamp01(_punchElapsed / _punchDuration);
                punch = _punchStrength * Mathf.Sin(progress * Mathf.PI) * (1f - progress * 0.4f);
                if (progress >= 1f) _punchStrength = 0f;
            }
        }

        private void OnDisable() => Stop();
    }
}
