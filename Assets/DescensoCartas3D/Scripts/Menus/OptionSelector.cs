using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// Selector de Opciones con flechas: ◄ valor ►. El valor nuevo entra deslizándose desde el lado de la flecha
    /// pulsada. En los extremos la flecha de ese lado se apaga (no da la vuelta), y cuando la opción no se puede
    /// cambiar (por ejemplo, el límite de FPS con VSync) el selector entero se ve gris y muestra el valor que manda.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OptionSelector : MonoBehaviour
    {
        [SerializeField] private Button previous;
        [SerializeField] private Button next;
        [Tooltip("El valor (\"3440 × 1440\", \"60\").")]
        [SerializeField] private TMP_Text valueLabel;
        [Tooltip("La línea pequeña bajo el valor (\"Nativa · 21:9\", \"FPS\").")]
        [SerializeField] private TMP_Text detailLabel;
        [Tooltip("Lo que se desliza al cambiar de valor (el contenedor de los dos textos).")]
        [SerializeField] private RectTransform valueBody;
        [Tooltip("Para atenuar el selector cuando no se puede usar.")]
        [SerializeField] private CanvasGroup group;

        [SerializeField, Range(0f, 160f)] private float slide = 46f;
        [SerializeField, Range(0.05f, 1f)] private float slideSeconds = 0.3f;
        [Tooltip("Opacidad del selector cuando no se puede usar.")]
        [SerializeField, Range(0f, 1f)] private float disabledAlpha = 0.45f;

        private readonly List<string> _values = new List<string>();
        private readonly List<string> _details = new List<string>();
        private bool _interactable = true;
        private bool _fixed;
        private bool _wired;
        private bool _captured;
        private Vector2 _bodyPosition;
        private float _slideT = -1f;
        private float _slideDirection;

        /// <summary>Se lanza con el índice nuevo cuando el jugador cambia el valor.</summary>
        public event Action<int> Changed;

        /// <summary>El índice elegido (-1 sin valores).</summary>
        public int Index { get; private set; } = -1;

        public int Count => _values.Count;

        private void Awake()
        {
            Wire();
            CaptureBody();
        }

        private void Wire()
        {
            if (_wired) return;
            _wired = true;
            if (previous != null) previous.onClick.AddListener(() => Step(-1));
            if (next != null) next.onClick.AddListener(() => Step(1));
        }

        private void CaptureBody()
        {
            if (_captured || valueBody == null) return;
            _captured = true;
            _bodyPosition = valueBody.anchoredPosition;
        }

        private void OnDisable()
        {
            _slideT = -1f;
            if (_captured) valueBody.anchoredPosition = _bodyPosition;
            SetLabelAlpha(1f);
        }

        /// <summary>Los valores (con su línea pequeña) y cuál está elegido. No lanza <see cref="Changed"/>.</summary>
        public void SetOptions(IReadOnlyList<string> values, IReadOnlyList<string> details, int index)
        {
            Wire();
            _values.Clear();
            _details.Clear();
            if (values != null) _values.AddRange(values);
            for (int i = 0; i < _values.Count; i++)
                _details.Add(details != null && i < details.Count ? details[i] : string.Empty);
            _fixed = false;
            Index = _values.Count == 0 ? -1 : Mathf.Clamp(index, 0, _values.Count - 1);
            ShowCurrent();
            RefreshArrows();
        }

        /// <summary>Muestra un valor fijo que no se puede cambiar (el que manda mientras la opción está bloqueada).</summary>
        public void ShowFixed(string value, string detail)
        {
            Wire();
            _fixed = true;
            if (valueLabel != null) valueLabel.text = value;
            if (detailLabel != null) detailLabel.text = detail;
            RefreshArrows();
        }

        /// <summary>Si se puede usar. Sin usar se ve atenuado y las flechas no responden.</summary>
        public void SetInteractable(bool interactable)
        {
            _interactable = interactable;
            if (group != null)
            {
                group.alpha = interactable ? 1f : disabledAlpha;
                group.blocksRaycasts = interactable;
            }
            RefreshArrows();
        }

        private void Step(int direction)
        {
            if (!_interactable || _fixed || _values.Count == 0) return;
            int target = Mathf.Clamp(Index + direction, 0, _values.Count - 1);
            if (target == Index) return;
            Index = target;
            ShowCurrent();
            RefreshArrows();
            CaptureBody();
            _slideT = 0f;
            _slideDirection = direction;
            Animate();
            Changed?.Invoke(Index);
        }

        private void ShowCurrent()
        {
            bool valid = Index >= 0 && Index < _values.Count;
            if (valueLabel != null) valueLabel.text = valid ? _values[Index] : "—";
            if (detailLabel != null) detailLabel.text = valid ? _details[Index] : string.Empty;
        }

        private void RefreshArrows()
        {
            bool usable = _interactable && !_fixed && _values.Count > 1;
            if (previous != null) previous.interactable = usable && Index > 0;
            if (next != null) next.interactable = usable && Index < _values.Count - 1;
        }

        private void Update()
        {
            if (_slideT < 0f) return;
            _slideT += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.01f, slideSeconds);
            if (_slideT >= 1f) _slideT = 1f;
            Animate();
            PerformanceFrameBudget.RequestFullRate(0.1f);
            if (_slideT >= 1f) _slideT = -1f;
        }

        private void Animate()
        {
            float t = Mathf.Clamp01(_slideT);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            float back = 1f + c3 * u * u * u + c1 * u * u;
            if (_captured) valueBody.anchoredPosition = _bodyPosition + Vector2.right * (_slideDirection * slide * (1f - back));
            SetLabelAlpha(Mathf.Clamp01(t * 2.2f));
        }

        private void SetLabelAlpha(float alpha)
        {
            if (valueLabel != null) valueLabel.alpha = alpha;
            if (detailLabel != null) detailLabel.alpha = alpha;
        }
    }
}
