using UnityEngine;

namespace DescensoCartas3D
{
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
            float wave = (Mathf.Sin(now * pulseSpeed * Mathf.PI * 2f) + 1f) * 0.5f;
            ApplyPulse(wave);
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
                RestoreColors();
                enabled = false;
            }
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

        private void ApplyPulse(float wave)
        {
            if (!_highlighted || _suppressed || _renderers == null) return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer cardRenderer = _renderers[i];
                if (cardRenderer == null) continue;

                int property = _colorProperties[i];
                if (property != 0)
                {
                    Color color = Color.Lerp(_baseColors[i], Color.white, wave * brightness);
                    _blocks[i].SetColor(property, color);
                }
                if (_supportsEmission[i])
                    _blocks[i].SetColor(EmissionColorId, _baseEmissions[i] + glowColor * (wave * glowIntensity));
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
