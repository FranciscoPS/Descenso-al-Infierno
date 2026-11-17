using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    /// <summary>
    /// Una línea pintada entre dos puntos del tablero (la cadena del Juez, la línea de apuntado): un LineRenderer cuyo
    /// material, ancho, color y combadura se editan en el prefab. Se tiende dibujándose de un extremo al otro.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    [DisallowMultipleComponent]
    public sealed class VfxLinea : MonoBehaviour
    {
        [Range(2, 48)] public int segmentos = 20;
        [Tooltip("Cuánto se comba el centro hacia abajo en pantalla (negativo = hacia arriba).")]
        public float combadura = 0.35f;
        [Tooltip("Segundos que tarda en dibujarse de un extremo al otro.")]
        public float tiempoDeTendido = 0.3f;
        [Tooltip("Vaivén lateral mientras está tendida.")]
        public float vaiven = 0.04f;
        public float frecuenciaVaiven = 6f;
        [Tooltip("Cuánto se acerca a la cámara para pasar por delante de las cartas.")]
        public float alzado = 0.2f;

        private LineRenderer _line;
        private Transform _fromTransform, _toTransform;
        private Vector3 _from, _to;
        private float _elapsed;
        private float _retractAt = -1f;
        private float _retractTime = 0.2f;
        private Camera _camera;

        public static VfxLinea Tender(VfxLinea prefab, Vector3 desde, Vector3 hasta, Transform seguirDesde = null, Transform seguirHasta = null)
        {
            if (prefab == null) return null;
            VfxLinea instance = Instantiate(prefab);
            instance._from = desde;
            instance._to = hasta;
            instance._fromTransform = seguirDesde;
            instance._toTransform = seguirHasta;
            instance._elapsed = 0f;
            instance.Dibujar();
            return instance;
        }

        /// <summary>Recoge la línea hacia su origen y la destruye.</summary>
        public void Soltar(float segundos = 0.2f)
        {
            if (_retractAt >= 0f) return;
            _retractAt = _elapsed;
            _retractTime = Mathf.Max(0.02f, segundos);
            Destroy(gameObject, _retractTime + 0.05f);
        }

        private void Awake()
        {
            _line = GetComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _camera = Camera.main;
        }

        private void LateUpdate()
        {
            _elapsed += Time.deltaTime;
            Dibujar();
        }

        private void Dibujar()
        {
            if (_line == null) _line = GetComponent<LineRenderer>();
            if (_camera == null) _camera = Camera.main;
            Vector3 lift = _camera != null ? -_camera.transform.forward * alzado : Vector3.up * alzado;
            Vector3 down = _camera != null ? -_camera.transform.up : Vector3.down;
            Vector3 a = (_fromTransform != null ? _fromTransform.position : _from) + lift;
            Vector3 b = (_toTransform != null ? _toTransform.position : _to) + lift;
            float reach = tiempoDeTendido > 0f ? Mathf.Clamp01(_elapsed / tiempoDeTendido) : 1f;
            if (_retractAt >= 0f) reach *= 1f - Mathf.Clamp01((_elapsed - _retractAt) / _retractTime);
            Vector3 side = Vector3.Cross(b - a, down);
            side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.right;
            _line.positionCount = segmentos + 1;
            for (int i = 0; i <= segmentos; i++)
            {
                float t = i / (float)segmentos * reach;
                float belly = 4f * t * (1f - t);
                float sway = Mathf.Sin(_elapsed * frecuenciaVaiven + t * 9f) * vaiven * belly;
                _line.SetPosition(i, Vector3.Lerp(a, b, t) + down * (combadura * belly * reach) + side * sway);
            }
        }
    }
}
