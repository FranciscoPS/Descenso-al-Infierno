using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// A panel that appears instead of popping into existence: each time it is shown it fades in and grows
    /// from a little smaller to its size. Put it on the root of a panel; values are edited on the prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatPanelPop : MonoBehaviour
    {
        [Tooltip("Segundos que tarda en aparecer.")]
        [SerializeField, Range(0.05f, 0.6f)] private float duration = 0.16f;
        [Tooltip("Escala de la que parte (1 = sin crecer).")]
        [SerializeField, Range(0.7f, 1f)] private float fromScale = 0.93f;

        private CanvasGroup _group;
        private Vector3 _baseScale = Vector3.one;
        private float _startedAt = -1f;
        private bool _captured;

        private void OnEnable()
        {
            if (!_captured)
            {
                _captured = true;
                _baseScale = transform.localScale;
                _group = GetComponent<CanvasGroup>();
                if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            }
            _startedAt = Time.unscaledTime;
            Step();
        }

        private void OnDisable()
        {
            if (!_captured) return;
            transform.localScale = _baseScale;
            if (_group != null) _group.alpha = 1f;
        }

        private void Update()
        {
            if (_startedAt < 0f) return;
            Step();
            PerformanceFrameBudget.RequestFullRate(0.1f);
        }

        private void Step()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - _startedAt) / Mathf.Max(0.01f, duration));
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            transform.localScale = _baseScale * Mathf.Lerp(fromScale, 1f, eased);
            if (_group != null) _group.alpha = eased;
            if (t >= 1f) _startedAt = -1f;
        }
    }
}
