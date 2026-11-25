using UnityEngine;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// Mantiene cubierta la pantalla con el fondo 3D del menú principal (<c>Fondo_Belmont/Cam_Fondo</c>) en monitores
    /// más anchos que el propio fondo, como los ultrawide. El fondo (cielo, sábana de humo, ciudad y catedral) cubre
    /// hasta <see cref="maxAspect"/>; en una pantalla más ancha la cámara cierra su campo vertical para seguir
    /// viendo ese mismo ancho, en vez de enseñar dónde terminan la ciudad y el humo. Hasta esa proporción (16:9
    /// incluido) no cambia nada: el campo es el de la escena. Solo actúa en Play.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class BackdropAspectFit : MonoBehaviour
    {
        [Tooltip("La proporción más ancha que el fondo cubre entero (ancho / alto). En pantallas más anchas la cámara se acerca en vez de mostrar los bordes.")]
        [SerializeField, Range(1.3f, 4f)] private float maxAspect = 1.85f;

        private Camera _camera;
        private float _authoredFov;
        private float _fittedAspect = -1f;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _authoredFov = _camera.fieldOfView;
        }

        private void OnDisable()
        {
            if (_camera == null) return;
            _camera.fieldOfView = _authoredFov;
            _fittedAspect = -1f;
        }

        // Antes de cada render de esta cámara: también vale para un render manual a una textura de otra proporción.
        private void OnPreCull()
        {
            float aspect = _camera.aspect;
            if (Mathf.Approximately(aspect, _fittedAspect)) return;
            _fittedAspect = aspect;
            _camera.fieldOfView = FittedFov(_authoredFov, aspect, maxAspect);
        }

        /// <summary>El campo vertical que conserva, con proporción <paramref name="aspect"/>, el ancho que se ve a <paramref name="maxAspect"/>.</summary>
        public static float FittedFov(float authoredFov, float aspect, float maxAspect)
        {
            if (aspect <= maxAspect || maxAspect <= 0f) return authoredFov;
            float halfTan = Mathf.Tan(authoredFov * 0.5f * Mathf.Deg2Rad) * maxAspect / aspect;
            return 2f * Mathf.Atan(halfTan) * Mathf.Rad2Deg;
        }
    }
}
