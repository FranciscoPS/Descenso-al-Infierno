using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// Interruptor de Opciones de dos casillas, SÍ | NO: la placa carmesí se desliza con un resorte (se estira un
    /// poco mientras viaja) hasta la casilla elegida, cuyo texto se enciende en dorado. Sin usar (por ejemplo, el
    /// VSync en el editor) se ve atenuado y no responde.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OptionSwitch : MonoBehaviour
    {
        [SerializeField] private Button yesButton;
        [SerializeField] private Button noButton;
        [SerializeField] private TMP_Text yesLabel;
        [SerializeField] private TMP_Text noLabel;
        [Tooltip("La placa que marca la casilla elegida.")]
        [SerializeField] private RectTransform highlight;
        [Tooltip("Para atenuar el interruptor cuando no se puede usar.")]
        [SerializeField] private CanvasGroup group;

        [SerializeField] private Color activeLabel = new Color(1f, 0.88f, 0.56f, 1f);
        [SerializeField] private Color inactiveLabel = new Color(0.62f, 0.55f, 0.5f, 1f);
        [Tooltip("Rigidez del resorte de la placa.")]
        [SerializeField, Range(50f, 2000f)] private float stiffness = 520f;
        [Tooltip("Amortiguación (1 = sin rebote).")]
        [SerializeField, Range(0.1f, 1f)] private float damping = 0.55f;
        [Tooltip("Cuánto se estira la placa por unidad de velocidad mientras viaja.")]
        [SerializeField, Range(0f, 0.01f)] private float stretch = 0.0012f;
        [SerializeField, Range(0f, 1f)] private float disabledAlpha = 0.45f;

        private bool _initialized;
        private bool _hasValue;
        private bool _interactable = true;
        private float _x;
        private float _velocity;
        private float _target;
        private Vector3 _highlightScale = Vector3.one;
        private float _highlightY;

        /// <summary>Se lanza con el valor nuevo cuando el jugador lo cambia.</summary>
        public event Action<bool> Changed;

        /// <summary>El valor que muestra.</summary>
        public bool Value { get; private set; }

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            if (yesButton != null) yesButton.onClick.AddListener(() => Choose(true));
            if (noButton != null) noButton.onClick.AddListener(() => Choose(false));
            if (highlight != null)
            {
                _highlightScale = highlight.localScale;
                _highlightY = highlight.anchoredPosition.y;
            }
        }

        private void OnDisable()
        {
            if (highlight == null || !_hasValue) return;
            _x = _target;
            _velocity = 0f;
            Place();
        }

        /// <summary>Muestra un valor sin lanzar <see cref="Changed"/>. Si ya lo muestra, no hace nada.</summary>
        public void SetValue(bool value, bool animate)
        {
            Initialize();
            if (_hasValue && value == Value) return;
            _hasValue = true;
            Value = value;
            _target = SlotX(value);
            if (!animate || !isActiveAndEnabled)
            {
                _x = _target;
                _velocity = 0f;
            }
            Paint();
            Place();
        }

        /// <summary>Si se puede usar. Sin usar se ve atenuado y no responde.</summary>
        public void SetInteractable(bool interactable)
        {
            Initialize();
            _interactable = interactable;
            if (group != null)
            {
                group.alpha = interactable ? 1f : disabledAlpha;
                group.blocksRaycasts = interactable;
            }
            if (yesButton != null) yesButton.interactable = interactable;
            if (noButton != null) noButton.interactable = interactable;
        }

        private void Choose(bool value)
        {
            if (!_interactable) return;
            if (_hasValue && value == Value)
            {
                // Clic en la casilla ya elegida: un pequeño golpe de confirmación, sin cambiar nada.
                _velocity += value ? -120f : 120f;
                return;
            }
            SetValue(value, true);
            Changed?.Invoke(value);
        }

        private float SlotX(bool value)
        {
            Button button = value ? yesButton : noButton;
            return button != null ? ((RectTransform)button.transform).anchoredPosition.x : 0f;
        }

        private void Paint()
        {
            if (yesLabel != null) yesLabel.color = Value ? activeLabel : inactiveLabel;
            if (noLabel != null) noLabel.color = Value ? inactiveLabel : activeLabel;
        }

        private void Update()
        {
            if (highlight == null || !_hasValue) return;
            if (Mathf.Abs(_x - _target) < 0.05f && Mathf.Abs(_velocity) < 0.5f)
            {
                if (_x != _target || _velocity != 0f)
                {
                    _x = _target;
                    _velocity = 0f;
                    Place();
                }
                return;
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float omega = Mathf.Sqrt(stiffness);
            _velocity += (stiffness * (_target - _x) - 2f * damping * omega * _velocity) * dt;
            _x += _velocity * dt;
            Place();
            PerformanceFrameBudget.RequestFullRate(0.1f);
        }

        private void Place()
        {
            if (highlight == null) return;
            highlight.anchoredPosition = new Vector2(_x, _highlightY);
            float stretchX = 1f + Mathf.Min(0.35f, Mathf.Abs(_velocity) * stretch);
            highlight.localScale = new Vector3(_highlightScale.x * stretchX, _highlightScale.y / Mathf.Sqrt(stretchX), _highlightScale.z);
        }
    }
}
