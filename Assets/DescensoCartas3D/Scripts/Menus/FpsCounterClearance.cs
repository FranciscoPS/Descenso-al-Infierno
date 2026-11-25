using UnityEngine;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// Baja este elemento del HUD mientras el contador de FPS está visible, para que el contador (arriba a la
    /// izquierda) no lo tape. Lo lleva el registro de combate. El desplazamiento se ajusta en el Inspector, en
    /// unidades de su canvas; con el contador apagado el elemento vuelve exactamente a donde está en la escena.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class FpsCounterClearance : MonoBehaviour
    {
        [Tooltip("Cuánto baja mientras se ve el contador de FPS (unidades del canvas).")]
        [SerializeField, Min(0f)] private float offset = 52f;

        private RectTransform _rect;
        private Vector2 _authored;
        private bool _captured;
        private bool _lowered;

        private void OnEnable()
        {
            _rect = (RectTransform)transform;
            if (!_captured)
            {
                _captured = true;
                _authored = _rect.anchoredPosition;
            }
            GameSettings.Changed += OnSettingsChanged;
            Place(GameSettings.Current.showFps);
        }

        private void OnDisable()
        {
            GameSettings.Changed -= OnSettingsChanged;
            Place(false);
        }

        private void OnSettingsChanged(GameSettingsData settings) => Place(settings.showFps);

        private void Place(bool lowered)
        {
            if (_rect == null || !_captured) return;
            _lowered = lowered;
            _rect.anchoredPosition = _authored + (_lowered ? Vector2.down * offset : Vector2.zero);
        }
    }
}
