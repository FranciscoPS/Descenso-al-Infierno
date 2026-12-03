using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// Physical reactions of a card or the boss body: colour flashes, a persistent tint
    /// (fallen units), shakes, hops and lunges. Colours go through material property
    /// blocks and motion is an offset over the resting pose, restored exactly when the
    /// reaction ends. If the card starts a real move the reaction aborts at once.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-40)] // react before the feedback overlay projects the card
    public sealed class CombatantVisualFx : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Renderer[] _renderers;
        private MaterialPropertyBlock[] _blocks;
        private Color[] _baseColors;
        private int[] _properties;
        private CardTurnIndicator _turnIndicator;
        private Card3D _card;

        private Color _flashColor;
        private float _flashStrength;
        private float _flashDuration;
        private float _flashElapsed;
        private bool _flashing;
        private Color _tintColor;
        private float _tintWeight;
        private float _tintTarget;
        private float _tintSpeed;
        private bool _colorApplied;
        private bool _colorDirty;

        private bool _moving;
        // The offset this reaction has added to the card (in the parent's space). Each frame it is swapped for the new
        // one and at the end it is taken away, so the card ends wherever it stands now even if something else moved it.
        private Vector3 _appliedOffset;
        private Vector3 _shakeAxis;
        private float _shakeAmplitude;
        private float _shakeDuration;
        private float _shakeElapsed;
        private float _hopHeight;
        private float _hopDuration;
        private float _hopElapsed;
        private Vector3 _lungeDirection;
        private float _lungeDistance;
        private float _lungeDuration;
        private float _lungeElapsed;
        private float _seed;

        public static CombatantVisualFx Ensure(Transform visual)
        {
            if (visual == null) return null;
            CombatantVisualFx fx = visual.GetComponent<CombatantVisualFx>();
            if (fx == null) fx = visual.gameObject.AddComponent<CombatantVisualFx>();
            return fx;
        }

        private void Awake()
        {
            CacheRenderers();
            _card = GetComponent<Card3D>();
            _seed = Random.value * 50f;
        }

        public void Flash(Color color, float duration, float strength = 1f)
        {
            if (_renderers == null) CacheRenderers();
            _flashColor = color;
            _flashStrength = Mathf.Clamp01(strength);
            _flashDuration = Mathf.Max(0.05f, duration);
            _flashElapsed = 0f;
            _flashing = true;
            _colorDirty = true;
            Suppress(true);
            PerformanceFrameBudget.RequestFullRate(duration + 0.1f);
        }

        /// <summary>Persistent colour blend, e.g. darken a fallen card. Weight 0 clears it.</summary>
        public void SetTint(Color color, float weight, float fadeDuration = 0.5f)
        {
            if (_renderers == null) CacheRenderers();
            _tintColor = color;
            _tintTarget = Mathf.Clamp01(weight);
            _tintSpeed = 1f / Mathf.Max(0.01f, fadeDuration);
            _colorDirty = true;
            Suppress(true);
            PerformanceFrameBudget.RequestFullRate(fadeDuration + 0.1f);
        }

        public void Shake(float amplitude, float duration)
        {
            if (!BeginMotion()) return;
            _shakeAmplitude = Mathf.Max(_shakeAmplitude, amplitude);
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeElapsed = 0f;
            _shakeAxis = Random.insideUnitSphere;
            _shakeAxis.y *= 0.3f;
            if (_shakeAxis.sqrMagnitude < 0.01f) _shakeAxis = Vector3.right;
            _shakeAxis.Normalize();
            PerformanceFrameBudget.RequestFullRate(duration + 0.1f);
        }

        public void Hop(float height, float duration)
        {
            if (!BeginMotion()) return;
            _hopHeight = height;
            _hopDuration = Mathf.Max(0.05f, duration);
            _hopElapsed = 0f;
            PerformanceFrameBudget.RequestFullRate(duration + 0.1f);
        }

        /// <summary>Anticipation backwards, strike forwards and return along a world direction.</summary>
        public void Lunge(Vector3 worldDirection, float distance, float duration)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f) return;
            if (!BeginMotion()) return;
            _lungeDirection = worldDirection.normalized;
            _lungeDistance = distance;
            _lungeDuration = Mathf.Max(0.1f, duration);
            _lungeElapsed = 0f;
            PerformanceFrameBudget.RequestFullRate(duration + 0.1f);
        }

        /// <summary>Drops any shake, hop or lunge in progress, undoing its offset, before something else takes over the card's pose.</summary>
        public void CancelMotion() => EndMotion(true);

        /// <summary>Restore colours and pose; used before hiding a fallen card.</summary>
        public void ResetAll()
        {
            _flashing = false;
            _tintTarget = 0f;
            _tintWeight = 0f;
            EndMotion(true);
            RestoreColors();
            Suppress(false);
            _colorDirty = false;
        }

        private void LateUpdate()
        {
            if (!_moving && !_flashing && !_colorDirty && _tintWeight == _tintTarget) return;
            // Real-time clock scaled by the presentation speed (1 = as before): flash, hop, lunge and shake slow down with the scene.
            float delta = DescensoCartas3D.Combat.CombatPresentationSpeed.Delta(Time.unscaledDeltaTime);
            UpdateColors(delta);
            UpdateMotion(delta);
        }

        private void UpdateColors(float delta)
        {
            if (!_colorDirty && !_flashing && _tintWeight == _tintTarget) return;
            _colorDirty = false;
            if (_tintWeight != _tintTarget)
                _tintWeight = Mathf.MoveTowards(_tintWeight, _tintTarget, _tintSpeed * delta);

            float flash = 0f;
            if (_flashing)
            {
                _flashElapsed += delta;
                float progress = Mathf.Clamp01(_flashElapsed / _flashDuration);
                // Sharp attack, exponential release; reads as a hit rather than a fade.
                float attack = Mathf.Clamp01(progress * 8f);
                float release = Mathf.Pow(1f - progress, 1.8f);
                flash = _flashStrength * attack * release;
                if (progress >= 1f) _flashing = false;
            }

            bool needsColor = flash > 0.001f || _tintWeight > 0.001f;
            if (!needsColor)
            {
                if (_colorApplied)
                {
                    RestoreColors();
                    Suppress(false);
                }
                return;
            }

            if (_renderers == null) CacheRenderers();
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer target = _renderers[i];
                int property = _properties[i];
                if (target == null || property == 0) continue;
                Color color = Color.Lerp(_baseColors[i], _tintColor, _tintWeight);
                color = Color.Lerp(color, _flashColor, flash);
                _blocks[i].SetColor(property, color);
                target.SetPropertyBlock(_blocks[i]);
            }
            _colorApplied = true;
        }

        private void UpdateMotion(float delta)
        {
            if (!_moving) return;
            if (_card != null && !_card.IsResting)
            {
                // A real move owns the transform now; drop the reaction without restoring.
                EndMotion(false);
                return;
            }

            Vector3 offset = Vector3.zero;
            bool active = false;
            if (_shakeAmplitude > 0f)
            {
                _shakeElapsed += delta;
                float progress = Mathf.Clamp01(_shakeElapsed / _shakeDuration);
                float envelope = (1f - progress) * (1f - progress);
                float wave = Mathf.Sin(_shakeElapsed * 62f + _seed) * envelope;
                float wobble = Mathf.Sin(_shakeElapsed * 41f + _seed * 2f) * envelope;
                offset += _shakeAxis * (wave * _shakeAmplitude) + Vector3.Cross(_shakeAxis, Vector3.up) * (wobble * _shakeAmplitude * 0.5f);
                if (progress >= 1f) _shakeAmplitude = 0f;
                else active = true;
            }
            if (_hopHeight != 0f)
            {
                _hopElapsed += delta;
                float progress = Mathf.Clamp01(_hopElapsed / _hopDuration);
                offset += Vector3.up * (Mathf.Sin(progress * Mathf.PI) * _hopHeight);
                if (progress >= 1f) _hopHeight = 0f;
                else active = true;
            }
            if (_lungeDistance != 0f)
            {
                _lungeElapsed += delta;
                float progress = Mathf.Clamp01(_lungeElapsed / _lungeDuration);
                float travel;
                if (progress < 0.3f) travel = -0.35f * Smooth(progress / 0.3f);
                else if (progress < 0.55f) travel = Mathf.Lerp(-0.35f, 1f, Smooth((progress - 0.3f) / 0.25f));
                else travel = Mathf.Lerp(1f, 0f, Smooth((progress - 0.55f) / 0.45f));
                offset += _lungeDirection * (travel * _lungeDistance) + Vector3.up * (Mathf.Max(0f, travel) * _lungeDistance * 0.35f);
                if (progress >= 1f) _lungeDistance = 0f;
                else active = true;
            }

            // Only the reaction's own offset is swapped: whatever else moves the card meanwhile (the floating island
            // moves the Judge, which hangs from no one) keeps its say instead of being overwritten.
            Transform parent = transform.parent;
            Vector3 local = parent != null ? parent.InverseTransformVector(offset) : offset;
            transform.localPosition += local - _appliedOffset;
            _appliedOffset = local;
            PhysicsQuerySync.MarkTransformsDirty();
            if (!active) EndMotion(true);
        }

        private bool BeginMotion()
        {
            if (!isActiveAndEnabled) return false;
            if (_card != null && !_card.IsResting) return false;
            if (_moving) return true;
            _moving = true;
            _appliedOffset = Vector3.zero;
            _shakeAmplitude = 0f;
            _hopHeight = 0f;
            _lungeDistance = 0f;
            return true;
        }

        private void EndMotion(bool restore)
        {
            if (!_moving) return;
            _moving = false;
            _shakeAmplitude = 0f;
            _hopHeight = 0f;
            _lungeDistance = 0f;
            // A real move took over (restore = false): its target decides where the card ends, so nothing is undone.
            if (restore && _appliedOffset != Vector3.zero)
            {
                transform.localPosition -= _appliedOffset;
                PhysicsQuerySync.MarkTransformsDirty();
            }
            _appliedOffset = Vector3.zero;
        }

        private void Suppress(bool suppressed)
        {
            if (_turnIndicator == null) _turnIndicator = GetComponent<CardTurnIndicator>();
            if (_turnIndicator != null) _turnIndicator.Suppressed = suppressed;
        }

        private void CacheRenderers()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _blocks = new MaterialPropertyBlock[_renderers.Length];
            _baseColors = new Color[_renderers.Length];
            _properties = new int[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _blocks[i] = new MaterialPropertyBlock();
                Material material = _renderers[i] != null ? _renderers[i].sharedMaterial : null;
                if (material == null) continue;
                if (material.HasProperty(BaseColorId))
                {
                    _properties[i] = BaseColorId;
                    _baseColors[i] = material.GetColor(BaseColorId);
                }
                else if (material.HasProperty(ColorId))
                {
                    _properties[i] = ColorId;
                    _baseColors[i] = material.GetColor(ColorId);
                }
            }
        }

        private void RestoreColors()
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer target = _renderers[i];
                if (target == null || _properties[i] == 0) continue;
                _blocks[i].SetColor(_properties[i], _baseColors[i]);
                target.SetPropertyBlock(_blocks[i]);
            }
            _colorApplied = false;
        }

        private void OnDisable()
        {
            EndMotion(true);
            if (_colorApplied) RestoreColors();
            Suppress(false);
            // Reapply a retained tint if this visual is enabled again later.
            _colorDirty = true;
        }

        private static float Smooth(float value) => value * value * (3f - 2f * value);
    }
}
