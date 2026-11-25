using System;
using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    /// <summary>
    /// Mueve un efecto del atacante al objetivo por un arco. Las capas de la estela se sueltan en el mundo y se quedan
    /// atrás; sólo <see cref="cabeza"/> gira para apuntar hacia donde vuela.
    /// Dos maneras de volar, a elegir en el prefab:
    /// <list type="bullet">
    /// <item>en pantalla (la de los efectos planos): la raíz mira a la cámara y el arco sube en pantalla;</item>
    /// <item>en el mundo (<see cref="arcoEnMundo"/>, los efectos con volumen): sale de lo alto de la carta, el arco sube en
    /// el mundo (una roca lanzada hace una parábola de verdad) y, con <see cref="orientar3D"/>, la cabeza apunta en 3D
    /// hacia donde vuela (+X delante: la punta de la espada, de la lanza) y puede girar sobre sí misma
    /// (<see cref="giroCabeza"/>, una roca que rueda en el aire).</item>
    /// </list>
    /// La curva de avance, el arco y la estela se ajustan en el Inspector del prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxProyectil : MonoBehaviour
    {
        [Tooltip("Hijo con las capas de la cabeza: gira para apuntar hacia donde vuela (+X = delante).")]
        public Transform cabeza;
        [Tooltip("Avance (0..1) a lo largo del tiempo normalizado: una arrancada lenta y un final rápido leen como un lanzamiento con peso.")]
        public AnimationCurve avance = new AnimationCurve(new Keyframe(0f, 0f, 0f, 0.4f), new Keyframe(1f, 1f, 2.2f, 0f));
        [Tooltip("Altura del arco (unidades de mundo): hacia arriba en pantalla, o hacia arriba en el mundo si el arco es en el mundo.")]
        public float arco = 0.9f;
        [Tooltip("Segundos que la estela sigue viva después de llegar.")]
        public float vidaTrasLlegar = 0.7f;
        [Tooltip("En pantalla: cuánto se acerca a la cámara para volar por delante de las cartas. En el mundo: a qué altura sobre la carta sale y llega.")]
        public float alzado = 0.25f;

        [Header("Vuelo en el mundo (efectos con volumen)")]
        [Tooltip("El arco sube en el mundo y el vuelo sale de lo alto de la carta (el punto que da el juego), no del plano de la pantalla.")]
        public bool arcoEnMundo;
        [Tooltip("La cabeza apunta en 3D hacia donde vuela (+X delante), en vez de girar sólo en el plano de la pantalla.")]
        public bool orientar3D;
        [Tooltip("Giro de la cabeza sobre sus ejes, en grados por segundo (una roca que rueda en el aire).")]
        public Vector3 giroCabeza;

        private Vector3 _from, _to, _up;
        private float _duration, _elapsed;
        private bool _flying;
        private Action _onArrive;
        private Camera _camera;
        private Quaternion _spin = Quaternion.identity;
        private float _expireIn = -1f;

        public bool HaLlegado => !_flying;

        public static VfxProyectil Lanzar(VfxProyectil prefab, Vector3 desde, Vector3 hasta, float duracion, Action alLlegar = null, float escala = 1f)
        {
            if (prefab == null) return null;
            VfxProyectil instance = Instantiate(prefab, desde, Quaternion.identity);
            instance.transform.localScale = prefab.transform.localScale * escala;
            instance.Volar(desde, hasta, duracion, alLlegar);
            return instance;
        }

        public void Volar(Vector3 desde, Vector3 hasta, float duracion, Action alLlegar = null)
        {
            _camera = Camera.main;
            Vector3 lift;
            if (arcoEnMundo)
            {
                lift = Vector3.up * alzado;
                _up = Vector3.up;
            }
            else
            {
                lift = _camera != null ? -_camera.transform.forward * alzado : Vector3.up * alzado;
                _up = _camera != null ? _camera.transform.up : Vector3.up;
            }
            _from = desde + lift;
            _to = hasta + lift;
            _duration = Mathf.Max(0.05f, duracion);
            _elapsed = 0f;
            _flying = true;
            _onArrive = alLlegar;
            _spin = Quaternion.identity;
            _expireIn = -1f;
            if (arcoEnMundo) transform.rotation = Quaternion.identity;
            Colocar(0f);
        }

        private void Update()
        {
            Avanzar(Time.deltaTime);
        }

        /// <summary>
        /// Avanza el vuelo <paramref name="segundos"/>. Lo llama Update en el juego; el banco de pruebas del editor lo llama
        /// cuadro a cuadro para grabar el vuelo sin entrar en Play.
        /// </summary>
        public void Avanzar(float segundos)
        {
            if (!_flying) return;
            _elapsed += segundos;
            if (giroCabeza.sqrMagnitude > 1e-6f) _spin *= Quaternion.Euler(giroCabeza * segundos);
            float t = Mathf.Clamp01(_elapsed / _duration);
            Colocar(t);
            if (t < 1f) return;
            _flying = false;
            foreach (ParticleSystem system in GetComponentsInChildren<ParticleSystem>(true))
                system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            if (cabeza != null) cabeza.gameObject.SetActive(false);
            Action arrive = _onArrive;
            _onArrive = null;
            arrive?.Invoke();
            _expireIn = Mathf.Max(0.05f, vidaTrasLlegar);
            if (Application.isPlaying) Destroy(gameObject, _expireIn);
        }

        private Vector3 Punto(float t)
        {
            float k = Mathf.Clamp01(avance.Evaluate(t));
            return Vector3.Lerp(_from, _to, k) + _up * (arco * 4f * k * (1f - k));
        }

        private void Colocar(float t)
        {
            Vector3 position = Punto(t);
            Vector3 previous = transform.position;
            transform.position = position;
            // Tangente del arco, para que la cabeza apunte hacia donde vuela.
            Vector3 heading = Punto(Mathf.Min(1f, t + 0.02f)) - position;
            if (heading.sqrMagnitude < 1e-8f) heading = position - previous;
            if (heading.sqrMagnitude < 1e-8f) heading = _to - _from;

            if (arcoEnMundo)
            {
                if (cabeza == null) return;
                if (orientar3D && heading.sqrMagnitude > 1e-8f)
                {
                    // +X de la cabeza hacia donde vuela: LookRotation pone +Z delante; un cuarto de vuelta en Y lleva +X ahí.
                    Quaternion look = Quaternion.LookRotation(heading.normalized, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
                    cabeza.rotation = look * _spin;
                }
                else cabeza.rotation = _spin;
                return;
            }

            if (_camera == null) return;
            transform.rotation = _camera.transform.rotation;
            if (cabeza == null) return;
            Vector3 local = Quaternion.Inverse(_camera.transform.rotation) * heading;
            cabeza.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg) * _spin;
        }
    }
}
