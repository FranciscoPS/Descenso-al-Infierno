using DescensoCartas3D.Combat;
using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>
    /// Mece muy despacio la isla y todo lo que está sobre ella (la losa con sus braseros, el tablero, las cartas y el
    /// Juez) como una sola pieza: sube y baja mientras la cámara y el abismo quedan quietos. Las piezas no cambian de
    /// padre: cada cuadro se les quita lo que se sumó en el anterior y se suma lo nuevo, así se pueden mover a mano en el
    /// Inspector (también en Play) y el vaivén sigue desde ahí. Con el movimiento reducido del director de cámara, la isla
    /// se queda quieta.
    /// <para>
    /// Solo vertical, sin inclinarse: las piedras (PiedraCel) y las casillas (Casilla) toman su tono de la posición X/Z de
    /// cada pieza con un hash, y cualquier giro mueve esa posición unas décimas de milímetro y cambia el tono en cada
    /// cuadro (la isla parpadea). La altura no entra en ese hash, así que subir y bajar no lo toca.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IslaFlotante : MonoBehaviour
    {
        [Tooltip("Lo que flota junto: la isla, el tablero, la mano de cartas y el Juez. Ninguna pieza debe colgar de otra de la lista.")]
        public Transform[] piezas = new Transform[0];

        [Header("Vaivén")]
        [Tooltip("Cuánto sube y baja hacia cada lado (unidades de mundo). 0 = quieta.")]
        [Min(0f)] public float amplitud = 0.15f;
        [Tooltip("Segundos de una subida y bajada completas.")]
        [Min(1f)] public float periodo = 9f;
        [Tooltip("Sin vaivén cuando el director de cámara tiene activado el movimiento reducido.")]
        public bool respetarMovimientoReducido = true;

        /// <summary>Distancia que hay que recorrer para avisar a las consultas de física (punteros) de que todo se movió.</summary>
        private const float PasoDeFisica = 0.002f;

        private float _sumado;
        private float _recorrido;
        private CombatCameraDirector _director;
        private bool _buscoDirector;

        private void OnEnable() => _sumado = 0f;

        private void OnDisable() => Aplicar(0f);

        private void Update()
        {
            float fuerza = Quieta() ? 0f : 1f;
            Aplicar(Mathf.Sin(Time.time * (Mathf.PI * 2f / periodo)) * amplitud * fuerza);
        }

        private bool Quieta()
        {
            if (!respetarMovimientoReducido) return false;
            if (!_buscoDirector)
            {
                _buscoDirector = true;
                _director = FindAnyObjectByType<CombatCameraDirector>();
            }
            return _director != null && _director.ReducedMotion;
        }

        /// <summary>Quita a cada pieza la altura sumada antes y le suma la nueva.</summary>
        private void Aplicar(float altura)
        {
            float delta = altura - _sumado;
            _sumado = altura;
            if (piezas == null || Mathf.Approximately(delta, 0f)) return;
            Vector3 paso = Vector3.up * delta;
            for (int i = 0; i < piezas.Length; i++)
                if (piezas[i] != null) piezas[i].position += paso;

            _recorrido += Mathf.Abs(delta);
            if (_recorrido < PasoDeFisica) return;
            _recorrido = 0f;
            PhysicsQuerySync.MarkTransformsDirty();
        }
    }
}
