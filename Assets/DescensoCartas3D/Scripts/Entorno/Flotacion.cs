using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>Mece despacio una roca o una ruina que flota: sube y baja y se balancea alrededor de su pose de reposo.</summary>
    public sealed class Flotacion : MonoBehaviour
    {
        [Tooltip("Cuánto sube y baja (unidades de mundo).")]
        public float amplitud = 0.25f;
        [Min(0.1f)] public float periodo = 7f;
        [Tooltip("Balanceo máximo en grados alrededor de cada eje.")]
        public Vector3 balanceo = new Vector3(1.5f, 0f, 1.2f);
        [Tooltip("Giro continuo en grados por segundo.")]
        public Vector3 giro = Vector3.zero;
        [Tooltip("Desfase del vaivén, para que las piezas vecinas no se muevan a la vez.")]
        public float desfase;

        // Lo que este componente ha sumado a la pose. Se quita antes de volver a sumar, así la pieza se puede
        // mover o girar a mano en el Inspector mientras flota (también en Play) y el vaivén sigue desde ahí.
        private Vector3 _sumado;
        private Quaternion _inclinado = Quaternion.identity;
        private Vector3 _girado;

        private void OnEnable()
        {
            _sumado = Vector3.zero;
            _inclinado = Quaternion.identity;
            _girado = Vector3.zero;
        }

        private void OnDisable() => Quitar();

        private void Quitar()
        {
            transform.localPosition -= _sumado;
            transform.localRotation = transform.localRotation * Quaternion.Inverse(_inclinado);
            _sumado = Vector3.zero;
            _inclinado = Quaternion.identity;
        }

        private void Update()
        {
            Quitar();
            float t = Time.time * (Mathf.PI * 2f / periodo) + desfase;
            _girado += giro * Time.deltaTime;
            Vector3 sway = new Vector3(Mathf.Sin(t * 0.71f + 1.3f) * balanceo.x, Mathf.Sin(t * 0.53f + 0.4f) * balanceo.y, Mathf.Sin(t * 0.87f + 2.1f) * balanceo.z);
            _sumado = Vector3.up * (Mathf.Sin(t) * amplitud);
            _inclinado = Quaternion.Euler(sway + _girado);
            transform.localPosition += _sumado;
            transform.localRotation = transform.localRotation * _inclinado;
        }
    }
}
