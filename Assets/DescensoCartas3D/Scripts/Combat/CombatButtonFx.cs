using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// How every combat button looks and moves. It grows and brightens under the pointer and sinks when
    /// pressed, with a short pop on release. When it cannot be used (<see cref="Selectable.interactable"/>
    /// off) the plate and the label turn grey and stop reacting, so an unavailable action never looks lit.
    /// It drives the colours itself (the button's own colour tint is turned off), so all the buttons that
    /// carry it behave the same. Values are edited on each prefab.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class CombatButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Header("Movimiento")]
        [Tooltip("Escala con el cursor encima.")]
        [SerializeField, Range(1f, 1.3f)] private float hoverScale = 1.06f;
        [Tooltip("Escala mientras se pulsa.")]
        [SerializeField, Range(0.7f, 1f)] private float pressScale = 0.93f;
        [Tooltip("Rebote al soltar (escala de un instante).")]
        [SerializeField, Range(1f, 1.3f)] private float releasePop = 1.1f;
        [Tooltip("Rapidez con la que llega a cada escala y color.")]
        [SerializeField, Range(4f, 40f)] private float speed = 18f;

        [Header("Colores")]
        [Tooltip("Brillo de la placa en reposo (1 = el color del sprite). Por debajo de 1 deja margen para iluminarse con el cursor.")]
        [SerializeField, Range(0.5f, 1f)] private float restBrightness = 0.86f;
        [Tooltip("Brillo de la placa mientras se pulsa.")]
        [SerializeField, Range(0.4f, 1f)] private float pressBrightness = 0.72f;
        [Tooltip("Placa cuando el botón no se puede usar.")]
        [SerializeField] private Color disabledPlate = new Color(0.34f, 0.33f, 0.35f, 0.92f);
        [Tooltip("Texto cuando el botón no se puede usar.")]
        [SerializeField] private Color disabledLabel = new Color(0.6f, 0.58f, 0.56f, 0.9f);
        [Tooltip("Cuánto se aclara el texto con el cursor encima (hacia el blanco).")]
        [SerializeField, Range(0f, 1f)] private float hoverLabelLift = 0.35f;

        private Button _button;
        private Graphic _plate;
        private Color _plateColor = Color.white;
        private Text[] _labels;
        private Color[] _labelColors;
        private Vector3 _baseScale = Vector3.one;
        private bool _hovered;
        private bool _pressed;
        private float _scale = 1f;
        private float _brightness = 1f;
        private float _disabledBlend;
        private bool _initialized;

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _button = GetComponent<Button>();
            _plate = _button.targetGraphic;
            if (_plate != null) _plateColor = _plate.color;
            // A cooldown clock on the button (CombatRecargaView) keeps its own colours: it must read while the plate is grey.
            var labels = new System.Collections.Generic.List<Text>();
            foreach (Text label in GetComponentsInChildren<Text>(true))
                if (label.GetComponentInParent<CombatRecargaView>(true) == null) labels.Add(label);
            _labels = labels.ToArray();
            _labelColors = new Color[_labels.Length];
            for (int i = 0; i < _labels.Length; i++) _labelColors[i] = _labels[i].color;
            _baseScale = transform.localScale;
            _button.transition = Selectable.Transition.None;
            // The colour tint the button had when this took over (disabled, pressed) stays in the renderer for good
            // once transitions are off, darkening the plate: clear it.
            if (_plate != null) _plate.canvasRenderer.SetColor(Color.white);
            _brightness = restBrightness;
            _disabledBlend = _button.IsInteractable() ? 0f : 1f;
            Apply();
        }

        private void OnEnable()
        {
            Initialize();
            _hovered = false;
            _pressed = false;
            _scale = 1f;
            _disabledBlend = _button.IsInteractable() ? 0f : 1f;
            Apply();
        }

        private void OnDisable()
        {
            if (!_initialized) return;
            _hovered = false;
            _pressed = false;
            transform.localScale = _baseScale;
        }

        /// <summary>The plate colour as authored, before any brightness or grey is applied.</summary>
        public Color PlateColor
        {
            get
            {
                Initialize();
                return _plateColor;
            }
        }

        /// <summary>The plate colour at rest (code that tints a button, like an attention pulse, goes through here).</summary>
        public void SetPlateColor(Color color)
        {
            Initialize();
            _plateColor = color;
            Apply();
        }

        /// <summary>The label colour the button uses when enabled (call after changing a label's colour by code).</summary>
        public void SetLabelColor(Color color)
        {
            Initialize();
            for (int i = 0; i < _labelColors.Length; i++) _labelColors[i] = color;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData) => _hovered = true;

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            _pressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && _button.IsInteractable()) _pressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_pressed) return;
            _pressed = false;
            if (_hovered && _button.IsInteractable()) _scale = releasePop;
        }

        private void Update()
        {
            bool usable = _button.IsInteractable();
            float targetScale = !usable ? 1f : _pressed ? pressScale : _hovered ? hoverScale : 1f;
            float targetBrightness = !usable ? restBrightness : _pressed ? pressBrightness : _hovered ? 1f : restBrightness;
            float step = 1f - Mathf.Exp(-speed * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            _scale = Mathf.Lerp(_scale, targetScale, step);
            _brightness = Mathf.Lerp(_brightness, targetBrightness, step);
            _disabledBlend = Mathf.Lerp(_disabledBlend, usable ? 0f : 1f, step);
            Apply();
        }

        private void Apply()
        {
            transform.localScale = _baseScale * _scale;
            bool hovered = _hovered && _button != null && _button.IsInteractable();
            if (_plate != null)
            {
                Color lit = new Color(_plateColor.r * _brightness, _plateColor.g * _brightness, _plateColor.b * _brightness, _plateColor.a);
                _plate.color = Color.Lerp(lit, disabledPlate, _disabledBlend);
            }
            for (int i = 0; i < _labels.Length; i++)
            {
                if (_labels[i] == null) continue;
                Color normal = hovered ? Color.Lerp(_labelColors[i], Color.white, hoverLabelLift) : _labelColors[i];
                _labels[i].color = Color.Lerp(normal, disabledLabel, _disabledBlend);
            }
        }
    }
}
