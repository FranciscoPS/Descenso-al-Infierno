using System;
using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    /// <summary>
    /// Mueve un efecto del atacante al objetivo por un arco. La raíz se queda mirando a la cámara (las capas de la
    /// estela se sueltan en el mundo y se quedan atrás); sólo <see cref="cabeza"/> gira para apuntar hacia donde vuela.
    /// La curva de avance, el arco y la estela se ajustan en el Inspector del prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxProyectil : MonoBehaviour
    {
        [Tooltip("Hijo con las capas de la cabeza: gira para apuntar hacia donde vuela (+X = delante).")]
        public Transform cabeza;
        [Tooltip("Avance (0..1) a lo largo del tiempo normalizado: una arrancada lenta y un final rápido leen como un lanzamiento con peso.")]
        public AnimationCurve avance = new AnimationCurve(new Keyframe(0f, 0f, 0f, 0.4f), new Keyframe(1f, 1f, 2.2f, 0f));
        [Tooltip("Altura del arco, hacia arriba en pantalla (unidades de mundo).")]
        public float arco = 0.9f;
        [Tooltip("Segundos que la estela sigue viva después de llegar.")]
        public float vidaTrasLlegar = 0.7f;
        [Tooltip("Cuánto se acerca a la cámara para volar por delante de las cartas.")]
        public float alzado = 0.25f;

        private Vector3 _from, _to, _up;
        private float _duration, _elapsed;
        private bool _flying;
        private Action _onArrive;
        private Camera _camera;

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
            Vector3 lift = _camera != null ? -_camera.transform.forward * alzado : Vector3.up * alzado;
            _from = desde + lift;
            _to = hasta + lift;
            _up = _camera != null ? _camera.transform.up : Vector3.up;
            _duration = Mathf.Max(0.05f, duracion);
            _elapsed = 0f;
            _flying = true;
            _onArrive = alLlegar;
            Colocar(0f);
        }

        private void Update()
        {
            if (!_flying) return;
            _elapsed += Time.deltaTime;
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
            Destroy(gameObject, Mathf.Max(0.05f, vidaTrasLlegar));
        }

        private void Colocar(float t)
        {
            float k = Mathf.Clamp01(avance.Evaluate(t));
            Vector3 position = Vector3.Lerp(_from, _to, k) + _up * (arco * 4f * k * (1f - k));
            Vector3 previous = transform.position;
            transform.position = position;
            if (_camera == null) return;
            transform.rotation = _camera.transform.rotation;
            if (cabeza == null) return;
            // Tangente del arco en pantalla, para que la cabeza apunte hacia donde vuela.
            float ahead = Mathf.Clamp01(avance.Evaluate(Mathf.Min(1f, t + 0.02f)));
            Vector3 next = Vector3.Lerp(_from, _to, ahead) + _up * (arco * 4f * ahead * (1f - ahead));
            Vector3 heading = next - position;
            if (heading.sqrMagnitude < 1e-8f) heading = position - previous;
            if (heading.sqrMagnitude < 1e-8f) heading = _to - _from;
            Vector3 local = Quaternion.Inverse(_camera.transform.rotation) * heading;
            cabeza.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg);
        }
    }
}
