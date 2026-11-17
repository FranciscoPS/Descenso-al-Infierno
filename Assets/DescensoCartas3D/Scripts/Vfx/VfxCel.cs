using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    public enum OrientacionVfx
    {
        /// <summary>El efecto se dibuja en el plano de la pantalla, como una animación 2D puesta sobre el tablero.</summary>
        Pantalla,
        /// <summary>Tumbado sobre la mesa (grietas, ondas de polvo, charcos).</summary>
        Mesa,
        /// <summary>Conserva la rotación con la que se instancie.</summary>
        Libre
    }

    /// <summary>
    /// Raíz de un efecto: un prefab con varias capas de partículas (hijos con ParticleSystem) que se edita entero en
    /// el Inspector y se previsualiza en la escena. Este componente sólo lo orienta, lo escala, lo congela un instante
    /// en los golpes y lo destruye cuando acaba. Los efectos se dibujan en el plano XY del prefab: +X es "hacia
    /// delante" (la dirección del golpe) y +Y es "arriba" en pantalla.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxCel : MonoBehaviour
    {
        [Tooltip("Pantalla: plano de la pantalla. Mesa: tumbado sobre la mesa. Libre: no se toca la rotación.")]
        public OrientacionVfx orientacion = OrientacionVfx.Pantalla;
        [Tooltip("Gira el efecto para que su +X apunte en la dirección del golpe (del atacante al objetivo).")]
        public bool seguirDireccion;
        [Tooltip("Segundos de vida. 0 = lo que duren sus partículas. Negativo = no se destruye solo (efectos en bucle).")]
        public float duracion;
        [Tooltip("Cuánto se acerca a la cámara al nacer, para quedar por delante de la carta (unidades de mundo).")]
        public float alzado = 0.15f;
        [Tooltip("Capas que toman el color que les dé el juego (el de la casilla, el del objeto). Vacío = el efecto no se tiñe.")]
        public ParticleSystem[] capasTenibles = new ParticleSystem[0];

        private static readonly List<VfxCel> Activos = new List<VfxCel>();
        private static float _congeladoHasta;

        private ParticleSystem[] _systems;
        private bool _frozen;
        private bool _stopping;

        /// <summary>Instancia un efecto en un punto del mundo. <paramref name="direccion"/> es la dirección del golpe en el mundo.</summary>
        public static VfxCel Lanzar(VfxCel prefab, Vector3 posicion, Vector3 direccion, float escala = 1f, Transform padre = null)
        {
            if (prefab == null) return null;
            Camera camera = Camera.main;
            Quaternion rotation = prefab.transform.rotation;
            Vector3 position = posicion;
            if (camera != null)
            {
                Transform view = camera.transform;
                position -= view.forward * prefab.alzado;
                switch (prefab.orientacion)
                {
                    case OrientacionVfx.Pantalla:
                    {
                        float roll = 0f;
                        if (prefab.seguirDireccion && direccion.sqrMagnitude > 1e-6f)
                        {
                            Vector3 local = Quaternion.Inverse(view.rotation) * direccion;
                            roll = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
                        }
                        rotation = view.rotation * Quaternion.Euler(0f, 0f, roll);
                        break;
                    }
                    case OrientacionVfx.Mesa:
                    {
                        float heading = 0f;
                        if (prefab.seguirDireccion && direccion.sqrMagnitude > 1e-6f) heading = -Mathf.Atan2(direccion.z, direccion.x) * Mathf.Rad2Deg;
                        rotation = Quaternion.Euler(0f, heading, 0f) * Quaternion.Euler(90f, 0f, 0f);
                        position = posicion + Vector3.up * 0.02f;
                        break;
                    }
                }
            }
            VfxCel instance = Instantiate(prefab, position, rotation, padre);
            instance.transform.localScale = prefab.transform.localScale * escala;
            return instance;
        }

        /// <summary>Da a las capas teñibles el color indicado (conservando la intensidad de cada una).</summary>
        public void Tenir(Color color)
        {
            if (capasTenibles == null) return;
            foreach (ParticleSystem system in capasTenibles)
            {
                if (system == null) continue;
                ParticleSystem.MainModule main = system.main;
                Color tinted = color;
                tinted.a = main.startColor.color.a;
                main.startColor = tinted;
            }
        }

        /// <summary>Mueve el efecto a un punto del mundo (los efectos en bucle siguen a su carta).</summary>
        public void Seguir(Vector3 posicion)
        {
            Camera camera = Camera.main;
            if (orientacion == OrientacionVfx.Mesa || camera == null) transform.position = posicion + Vector3.up * 0.02f;
            else transform.position = posicion - camera.transform.forward * alzado;
        }

        /// <summary>Congela todos los efectos vivos durante un instante: el cuadro del golpe se sostiene.</summary>
        public static void Congelar(float segundos)
        {
            _congeladoHasta = Mathf.Max(_congeladoHasta, Time.unscaledTime + Mathf.Max(0f, segundos));
        }

        /// <summary>Deja de emitir y se destruye cuando mueren las partículas que quedan.</summary>
        public void Detener()
        {
            if (_stopping) return;
            _stopping = true;
            if (_systems == null) _systems = GetComponentsInChildren<ParticleSystem>(true);
            float longest = 0f;
            foreach (ParticleSystem system in _systems)
            {
                if (system == null) continue;
                system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                longest = Mathf.Max(longest, system.main.startLifetime.constantMax);
            }
            Destroy(gameObject, longest + 0.1f);
        }

        private void OnEnable()
        {
            Activos.Add(this);
            _systems = GetComponentsInChildren<ParticleSystem>(true);
            if (!Application.isPlaying) return;
            if (duracion > 0f) Destroy(gameObject, duracion);
            else if (duracion == 0f) Destroy(gameObject, VidaDeLasParticulas() + 0.15f);
        }

        private void OnDisable() => Activos.Remove(this);

        private float VidaDeLasParticulas()
        {
            float longest = 0.5f;
            foreach (ParticleSystem system in _systems)
            {
                if (system == null) continue;
                ParticleSystem.MainModule main = system.main;
                if (main.loop) continue;
                longest = Mathf.Max(longest, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
            }
            return longest;
        }

        private void Update()
        {
            bool freeze = Time.unscaledTime < _congeladoHasta;
            if (freeze == _frozen || _systems == null) return;
            _frozen = freeze;
            foreach (ParticleSystem system in _systems)
            {
                if (system == null) continue;
                if (freeze) system.Pause(false);
                else if (system.isPaused) system.Play(false);
            }
        }
    }
}
