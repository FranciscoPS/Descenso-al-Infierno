using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// Cómo se mueve un botón de los menús (principal, pausa, fin de partida y Opciones).
    /// <list type="bullet">
    /// <item><b>Cursor encima:</b> crece con un resorte, la placa pasa de tinta a carmesí, se enciende el halo y
    /// respira, las dos gemas entran desde los lados, un brillo cruza la placa y el texto pasa a dorado y se abre.</item>
    /// <item><b>Pulsar:</b> se hunde, la placa se oscurece y el texto baja un poco.</item>
    /// <item><b>Clic:</b> destello, estallido del halo, rebote y las gemas golpean hacia fuera.</item>
    /// <item><b>Sin usar</b> (<see cref="Selectable.interactable"/> apagado): gris y quieto.</item>
    /// </list>
    /// Todas las piezas son opcionales: un botón pequeño (las flechas de Opciones, la pausa) puede llevar solo el halo
    /// y el destello. Va con tiempo real, así que funciona aunque el juego esté en pausa. Los valores se editan en el
    /// prefab <c>BotonMenu</c> (o en cada botón).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Header("Piezas (todas opcionales)")]
        [Tooltip("Lo que crece y se hunde. Vacío = el propio botón.")]
        [SerializeField] private RectTransform body;
        [Tooltip("Placa de tinta: se oscurece al pulsar y se agrisa si el botón no se puede usar.")]
        [SerializeField] private Graphic plate;
        [Tooltip("Placa carmesí que se enciende con el cursor encima (su opacidad en el prefab es la de reposo).")]
        [SerializeField] private Graphic ember;
        [Tooltip("Resplandor detrás de la placa (su opacidad en el prefab es la de reposo).")]
        [SerializeField] private Graphic halo;
        [Tooltip("Gemas a los lados del texto: ocultas en reposo, entran con el cursor (su color del prefab es el de entrada).")]
        [SerializeField] private Graphic gemLeft;
        [SerializeField] private Graphic gemRight;
        [Tooltip("Brillo que cruza la placa al entrar el cursor (dentro de un RectMask2D del tamaño de la placa).")]
        [SerializeField] private Graphic shine;
        [Tooltip("Destello al hacer clic.")]
        [SerializeField] private Graphic flash;
        [Tooltip("Texto del botón: cambia de color y se abre con el cursor.")]
        [SerializeField] private TMP_Text label;

        [Header("Movimiento")]
        [SerializeField, Range(1f, 1.3f)] private float hoverScale = 1.06f;
        [SerializeField, Range(0.7f, 1f)] private float pressScale = 0.93f;
        [Tooltip("Rigidez del resorte de escala (más alto = más rápido).")]
        [SerializeField, Range(50f, 1500f)] private float stiffness = 420f;
        [Tooltip("Amortiguación del resorte (1 = sin rebote; cuanto menos, más rebota).")]
        [SerializeField, Range(0.1f, 1f)] private float damping = 0.42f;
        [Tooltip("Golpe de escala al hacer clic.")]
        [SerializeField, Range(0f, 30f)] private float clickKick = 10f;
        [Tooltip("Rapidez de los fundidos de placa, halo, gemas y texto.")]
        [SerializeField, Range(2f, 40f)] private float fadeSpeed = 14f;
        [Tooltip("Recorrido de las gemas al entrar (unidades del canvas).")]
        [SerializeField, Range(0f, 120f)] private float gemTravel = 36f;
        [Tooltip("Cuánto se apartan las gemas al hacer clic.")]
        [SerializeField, Range(0f, 60f)] private float gemPunch = 14f;
        [SerializeField, Range(0.1f, 1.5f)] private float shineSeconds = 0.5f;
        [SerializeField, Range(0.05f, 1f)] private float flashSeconds = 0.32f;
        [Tooltip("Segundos que dura el estallido del halo tras el clic.")]
        [SerializeField, Range(0.1f, 1.5f)] private float burstSeconds = 0.5f;
        [Tooltip("Segundos por respiración del halo mientras el cursor está encima.")]
        [SerializeField, Range(0.5f, 5f)] private float haloBreath = 1.6f;

        [Header("Colores")]
        [Tooltip("Opacidad de la placa carmesí con el cursor encima. En reposo usa la opacidad que tiene en el prefab (0 en los botones normales, 1 en el principal).")]
        [SerializeField, Range(0f, 1f)] private float emberHover = 1f;
        [Tooltip("Opacidad del halo con el cursor encima. En reposo usa la del prefab (normalmente 0).")]
        [SerializeField, Range(0f, 1f)] private float haloHover = 0.8f;
        [Tooltip("Opacidad máxima del brillo que cruza la placa (en el prefab va transparente).")]
        [SerializeField, Range(0f, 1f)] private float shineAlpha = 0.6f;
        [Tooltip("Opacidad máxima del destello del clic (en el prefab va transparente).")]
        [SerializeField, Range(0f, 1f)] private float flashAlpha = 0.9f;
        [SerializeField] private Color labelRest = new Color(0.955f, 0.905f, 0.81f, 1f);
        [SerializeField] private Color labelHover = new Color(1f, 0.88f, 0.56f, 1f);
        [SerializeField] private Color labelDisabled = new Color(0.6f, 0.58f, 0.56f, 0.85f);
        [Tooltip("Tinte de la placa cuando el botón no se puede usar.")]
        [SerializeField] private Color plateDisabled = new Color(0.45f, 0.43f, 0.46f, 1f);
        [Tooltip("Cuánto se separan las letras con el cursor encima (espaciado de TextMeshPro).")]
        [SerializeField, Range(0f, 20f)] private float labelSpread = 4f;

        private Button _button;
        private bool _initialized;
        private Vector3 _bodyScale = Vector3.one;
        private Color _plateColor = Color.white;
        private Color _emberColor = Color.white;
        private Color _haloColor = Color.white;
        private Color _gemColor = Color.white;
        private Color _shineColor = Color.white;
        private Color _flashColor = Color.white;
        private Vector3 _haloScale = Vector3.one;
        private Vector2 _gemLeftPosition;
        private Vector2 _gemRightPosition;
        private Vector2 _shinePosition;
        private Vector2 _labelPosition;
        private float _labelSpacing;
        private float _shineRange = 200f;

        private bool _hovered;
        private bool _pressed;
        private float _scale = 1f;
        private float _velocity;
        private float _hover;
        private float _press;
        private float _disabled;
        private float _shineT = -1f;
        private float _flashT = -1f;
        private float _burst;
        private float _breathT;

        /// <summary>Se lanza al hacer clic con el botón usable (después del destello, en el mismo cuadro que onClick).</summary>
        public event System.Action Clicked;

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _button = GetComponent<Button>();
            if (body == null) body = (RectTransform)transform;
            _bodyScale = body.localScale;
            if (plate != null) _plateColor = plate.color;
            if (ember != null) _emberColor = ember.color;
            if (halo != null)
            {
                _haloColor = halo.color;
                _haloScale = halo.rectTransform.localScale;
            }
            if (gemLeft != null)
            {
                _gemColor = gemLeft.color;
                _gemLeftPosition = gemLeft.rectTransform.anchoredPosition;
            }
            if (gemRight != null) _gemRightPosition = gemRight.rectTransform.anchoredPosition;
            if (shine != null)
            {
                _shineColor = shine.color;
                _shinePosition = shine.rectTransform.anchoredPosition;
                var area = shine.rectTransform.parent as RectTransform;
                float width = area != null ? area.rect.width : ((RectTransform)transform).rect.width;
                _shineRange = Mathf.Max(40f, width * 0.5f + shine.rectTransform.rect.width);
            }
            if (flash != null) _flashColor = flash.color;
            if (label != null)
            {
                _labelPosition = label.rectTransform.anchoredPosition;
                _labelSpacing = label.characterSpacing;
            }
            // Este componente lleva los colores: la transición de uGUI se apaga y su tinte guardado se limpia
            // (si no, el tinte que tenía al apagarla se queda grabado en el CanvasRenderer).
            _button.transition = Selectable.Transition.None;
            if (_button.targetGraphic != null) _button.targetGraphic.canvasRenderer.SetColor(Color.white);
            _disabled = _button.IsInteractable() ? 0f : 1f;
        }

        private void OnEnable()
        {
            Initialize();
            _hovered = false;
            _pressed = false;
            _scale = 1f;
            _velocity = 0f;
            _hover = 0f;
            _press = 0f;
            _shineT = -1f;
            _flashT = -1f;
            _burst = 0f;
            _disabled = _button.IsInteractable() ? 0f : 1f;
            Apply();
        }

        private void OnDisable()
        {
            if (!_initialized) return;
            _hovered = false;
            _pressed = false;
            _scale = 1f;
            _velocity = 0f;
            _hover = 0f;
            _press = 0f;
            _shineT = -1f;
            _flashT = -1f;
            _burst = 0f;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (_button.IsInteractable()) _shineT = 0f;
        }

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
            if (_hovered && _button.IsInteractable()) PlayClick();
        }

        /// <summary>El destello, el estallido y el rebote del clic (también para clics que no vienen del ratón).</summary>
        public void PlayClick()
        {
            Initialize();
            _velocity += clickKick;
            _flashT = 0f;
            _burst = 1f;
            PerformanceFrameBudget.RequestFullRate(0.6f);
            Clicked?.Invoke();
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool usable = _button.IsInteractable();
            float fade = 1f - Mathf.Exp(-fadeSpeed * dt);
            float hoverTarget = usable && _hovered ? 1f : 0f;
            float pressTarget = usable && _pressed ? 1f : 0f;
            float disabledTarget = usable ? 0f : 1f;
            _hover = Mathf.Lerp(_hover, hoverTarget, fade);
            _press = Mathf.Lerp(_press, pressTarget, 1f - Mathf.Exp(-fadeSpeed * 2f * dt));
            _disabled = Mathf.Lerp(_disabled, disabledTarget, fade);

            float scaleTarget = !usable ? 1f : _pressed ? pressScale : _hovered ? hoverScale : 1f;
            float omega = Mathf.Sqrt(stiffness);
            _velocity += (stiffness * (scaleTarget - _scale) - 2f * damping * omega * _velocity) * dt;
            _scale += _velocity * dt;

            if (_shineT >= 0f)
            {
                _shineT += dt / Mathf.Max(0.01f, shineSeconds);
                if (_shineT > 1f) _shineT = -1f;
            }
            if (_flashT >= 0f)
            {
                _flashT += dt / Mathf.Max(0.01f, flashSeconds);
                if (_flashT > 1f) _flashT = -1f;
            }
            _burst = Mathf.MoveTowards(_burst, 0f, dt / Mathf.Max(0.01f, burstSeconds));
            if (_hover > 0.01f) _breathT += dt;

            Apply();

            bool settling = Mathf.Abs(_scale - scaleTarget) > 0.002f || Mathf.Abs(_velocity) > 0.02f
                            || Mathf.Abs(_hover - hoverTarget) > 0.01f || Mathf.Abs(_press - pressTarget) > 0.01f
                            || Mathf.Abs(_disabled - disabledTarget) > 0.01f;
            if (settling || _shineT >= 0f || _flashT >= 0f || _burst > 0f) PerformanceFrameBudget.RequestFullRate(0.1f);
        }

        private void Apply()
        {
            float hover = _hover * (1f - _disabled);
            body.localScale = _bodyScale * _scale;

            if (plate != null)
            {
                float dim = 1f - 0.28f * _press;
                var lit = new Color(_plateColor.r * dim, _plateColor.g * dim, _plateColor.b * dim, _plateColor.a);
                plate.color = Color.Lerp(lit, _plateColor * plateDisabled, _disabled);
            }
            if (ember != null)
                ember.color = WithAlpha(_emberColor, Mathf.Lerp(_emberColor.a, emberHover, hover) * (1f - _disabled));
            if (halo != null)
            {
                float breath = 0.82f + 0.18f * Mathf.Sin(_breathT * Mathf.PI * 2f / Mathf.Max(0.1f, haloBreath));
                float burst = _burst * _burst;
                halo.color = WithAlpha(_haloColor, Mathf.Clamp01(Mathf.Lerp(_haloColor.a, haloHover * breath, hover) + burst));
                // The burst swells the halo and lets it settle back (sin: 0 at both ends, so it never pops).
                float swell = Mathf.Sin(Mathf.PI * (1f - _burst));
                halo.rectTransform.localScale = _haloScale * (1f + 0.08f * hover + 0.45f * swell);
            }
            // Hidden, the gems wait outside their spot; with the pointer they slide in toward the label, and a click
            // knocks them outward for an instant.
            float gemOffset = gemTravel * (1f - hover) + gemPunch * _burst;
            if (gemLeft != null)
            {
                gemLeft.rectTransform.anchoredPosition = _gemLeftPosition - new Vector2(gemOffset, 0f);
                gemLeft.color = WithAlpha(_gemColor, _gemColor.a * hover);
            }
            if (gemRight != null)
            {
                gemRight.rectTransform.anchoredPosition = _gemRightPosition + new Vector2(gemOffset, 0f);
                gemRight.color = WithAlpha(_gemColor, _gemColor.a * hover);
            }
            if (shine != null)
            {
                bool sweeping = _shineT >= 0f;
                float t = sweeping ? _shineT : 0f;
                float eased = t * t * (3f - 2f * t);
                shine.rectTransform.anchoredPosition = _shinePosition + new Vector2(Mathf.Lerp(-_shineRange, _shineRange, eased), 0f);
                shine.color = WithAlpha(_shineColor, sweeping ? shineAlpha * Mathf.Sin(Mathf.PI * t) : 0f);
            }
            if (flash != null)
            {
                float f = _flashT >= 0f ? 1f - _flashT : 0f;
                flash.color = WithAlpha(_flashColor, flashAlpha * f * f);
            }
            if (label != null)
            {
                Color color = Color.Lerp(labelRest, labelHover, hover);
                label.color = Color.Lerp(color, labelDisabled, _disabled);
                label.characterSpacing = _labelSpacing + labelSpread * hover;
                label.rectTransform.anchoredPosition = _labelPosition + Vector2.down * (3f * _press);
            }
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
