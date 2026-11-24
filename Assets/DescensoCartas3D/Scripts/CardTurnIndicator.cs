using UnityEngine;

namespace DescensoCartas3D
{
    /// <summary>
    /// The glow of a hero card: a slow gold pulse while it is that hero's turn, and a blink while an item asks which
    /// hero to give it to (<see cref="SetTarget"/>). One component owns the card's glow so the two never fight over
    /// its material properties; the target blink wins while it is set.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Card3D))]
    public sealed class CardTurnIndicator : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float pulseSpeed = 1.2f;
        [SerializeField, Range(0f, 1f)] private float brightness = 0.65f;
        [SerializeField, Min(1f)] private float pulseUpdatesPerSecond = 20f;
        [Tooltip("Color del brillo por emisión. Necesario porque el material de la carta ahora es blanco (textura pintada), así que teñir el albedo hacia blanco ya no se nota.")]
        [SerializeField] private Color glowColor = new Color(1f, 0.85f, 0.35f);
        [SerializeField, Range(0f, 3f)] private float glowIntensity = 1.5f;

        private Renderer[] _renderers;
        private MaterialPropertyBlock[] _blocks;
        private Color[] _baseColors;
        private Color[] _baseEmissions;
        private int[] _colorProperties;
        private bool[] _supportsEmission;
        private bool _highlighted;
        private float _nextPulseUpdate;
        private bool _suppressed;
        private bool _targeted;
        private bool _targetSteady;
        private Color _targetTint;
        private float _targetTintAmount;
        private Color _targetGlow;
        private float _targetBlinkRate;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>
        /// While a flash or tint from <see cref="CombatantVisualFx"/> owns the card colour
        /// the pulse pauses; it resumes on the next update once released.
        /// </summary>
        public bool Suppressed
        {
            get => _suppressed;
            set
            {
                if (_suppressed == value) return;
                _suppressed = value;
                if (!_suppressed) _nextPulseUpdate = 0f;
            }
        }

        private void Awake()
        {
            CacheRenderers();
            enabled = false;
        }

        private void OnValidate()
        {
            pulseSpeed = Mathf.Max(0.1f, pulseSpeed);
            brightness = Mathf.Clamp01(brightness);
            pulseUpdatesPerSecond = Mathf.Max(1f, pulseUpdatesPerSecond);
        }

        private void Update()
        {
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.TurnIndicator);
            if (_suppressed) return;
            float now = Time.unscaledTime;
            if (now < _nextPulseUpdate) return;
            _nextPulseUpdate = now + 1f / pulseUpdatesPerSecond;
            if (_targeted)
            {
                // A blink, not a breath: mostly on or off with short edges, so it reads as "click me".
                // Tinted (multiplied, so the card's white border turns gold instead of washing out to white under
                // the teal light) and a little warm glow on top.
                float on = _targetSteady ? 1f : TargetBlink(now, _targetBlinkRate);
                ApplyGlow(_targetTint, on * _targetTintAmount, _targetGlow * on);
                return;
            }
            float wave = (Mathf.Sin(now * pulseSpeed * Mathf.PI * 2f) + 1f) * 0.5f;
            ApplyGlow(Color.white, wave * brightness, glowColor * (wave * glowIntensity));
        }

        private void OnDisable()
        {
            RestoreColors();
        }

        private void OnDestroy()
        {
            RestoreColors();
        }

        public void SetHighlighted(bool highlighted)
        {
            if (_highlighted == highlighted) return;
            _highlighted = highlighted;

            if (_highlighted)
            {
                if (_renderers == null) CacheRenderers();
                _nextPulseUpdate = 0f;
                enabled = true;
            }
            else
            {
                // A target blink still running keeps the card; it gives it back when cleared.
                if (_targeted) return;
                RestoreColors();
                enabled = false;
            }
        }

        /// <summary>The target blink at <paramref name="time"/>: 1 lit, 0 dark, short edges in between.</summary>
        public static float TargetBlink(float time, float blinkRate)
            => Mathf.Clamp01(Mathf.Sin(time * Mathf.Max(0.1f, blinkRate) * Mathf.PI * 2f) * 2.5f + 0.5f);

        /// <summary>
        /// Blink this card as a hero the chosen item can go to: its colour moves towards <paramref name="tint"/> by
        /// <paramref name="tintAmount"/> and <paramref name="glow"/> is added as emission. <paramref name="steady"/>
        /// (the pointer is over it) keeps it lit instead of blinking. The values come from the hand of items.
        /// </summary>
        public void SetTarget(Color tint, float tintAmount, Color glow, float blinkRate, bool steady)
        {
            if (_renderers == null) CacheRenderers();
            _targeted = true;
            _targetSteady = steady;
            _targetTint = tint;
            _targetTintAmount = Mathf.Clamp01(tintAmount);
            _targetGlow = glow;
            _targetBlinkRate = Mathf.Max(0.1f, blinkRate);
            _nextPulseUpdate = 0f;
            enabled = true;
        }

        /// <summary>Stop blinking as a target: back to the turn pulse if it is this hero's turn, or to rest.</summary>
        public void ClearTarget()
        {
            if (!_targeted) return;
            _targeted = false;
            _nextPulseUpdate = 0f;
            if (_highlighted) return;
            RestoreColors();
            enabled = false;
        }

        private void CacheRenderers()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _blocks = new MaterialPropertyBlock[_renderers.Length];
            _baseColors = new Color[_renderers.Length];
            _baseEmissions = new Color[_renderers.Length];
            _colorProperties = new int[_renderers.Length];
            _supportsEmission = new bool[_renderers.Length];

            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer cardRenderer = _renderers[i];
                var block = new MaterialPropertyBlock();
                cardRenderer.GetPropertyBlock(block);
                _blocks[i] = block;

                Material material = cardRenderer.sharedMaterial;
                if (material == null) continue;

                if (material.HasProperty(BaseColorId))
                {
                    _colorProperties[i] = BaseColorId;
                    _baseColors[i] = material.GetColor(BaseColorId);
                }
                else if (material.HasProperty(ColorId))
                {
                    _colorProperties[i] = ColorId;
                    _baseColors[i] = material.GetColor(ColorId);
                }

                if (material.HasProperty(EmissionColorId))
                {
                    _supportsEmission[i] = true;
                    _baseEmissions[i] = material.GetColor(EmissionColorId);
                    // Painted card materials sit at a neutral white albedo, so lerping the tint
                    // towards white (below) is invisible; the pulse needs a real emissive glow
                    // instead, same as the special board slots. The keyword can revert on reimport
                    // if the material's stored emission colour is black, so it's forced here too.
                    if (!material.IsKeywordEnabled("_EMISSION"))
                    {
                        material.EnableKeyword("_EMISSION");
                        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                }
            }
        }

        /// <summary>Blend the card colour towards <paramref name="towards"/> by <paramref name="amount"/> and add <paramref name="emission"/> as glow.</summary>
        private void ApplyGlow(Color towards, float amount, Color emission)
        {
            if (_suppressed || _renderers == null) return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer cardRenderer = _renderers[i];
                if (cardRenderer == null) continue;

                int property = _colorProperties[i];
                if (property != 0)
                {
                    Color color = Color.Lerp(_baseColors[i], towards, amount);
                    _blocks[i].SetColor(property, color);
                }
                if (_supportsEmission[i])
                    _blocks[i].SetColor(EmissionColorId, _baseEmissions[i] + emission);
                if (property != 0 || _supportsEmission[i]) cardRenderer.SetPropertyBlock(_blocks[i]);
            }
        }

        private void RestoreColors()
        {
            if (_renderers == null) return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer cardRenderer = _renderers[i];
                if (cardRenderer == null) continue;

                int property = _colorProperties[i];
                if (property != 0) _blocks[i].SetColor(property, _baseColors[i]);
                if (_supportsEmission[i]) _blocks[i].SetColor(EmissionColorId, _baseEmissions[i]);
                if (property != 0 || _supportsEmission[i]) cardRenderer.SetPropertyBlock(_blocks[i]);
            }
        }
    }
}
