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
        Libre,
        /// <summary>
        /// De pie en el mundo, con volumen: nace sobre la carta (el punto que se le da es lo alto de la carta), +Y es
        /// arriba en el mundo y +X la dirección del golpe sobre la mesa (sin dirección, la derecha de la cámara). Las
        /// columnas suben, las piedras caen y rebotan en la mesa, el humo se ve por delante y por detrás.
        /// </summary>
        Mundo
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
        [Tooltip("Pantalla: plano de la pantalla. Mesa: tumbado sobre la mesa. Libre: no se toca la rotación. Mundo: de pie sobre la carta, con volumen.")]
        public OrientacionVfx orientacion = OrientacionVfx.Pantalla;
        [Tooltip("Gira el efecto para que su +X apunte en la dirección del golpe (del atacante al objetivo).")]
        public bool seguirDireccion;
        [Tooltip("Segundos de vida. 0 = lo que duren sus partículas. Negativo = no se destruye solo (efectos en bucle).")]
        public float duracion;
        [Tooltip("Pantalla: cuánto se acerca a la cámara al nacer, para quedar por delante de la carta. Mundo: cuánto se eleva sobre la carta. (Unidades de mundo.)")]
        public float alzado = 0.15f;
        [Tooltip("Capas que toman el color que les dé el juego (el de la casilla, el del objeto). Vacío = el efecto no se tiñe.")]
        public ParticleSystem[] capasTenibles = new ParticleSystem[0];

        private static readonly List<VfxCel> Activos = new List<VfxCel>();
        private static float _congeladoHasta;
        /// <summary>Segundos de vida a partir de los cuales una partícula es "perpetua" (vive lo que dure el efecto en bucle).</summary>
        private const float VidaPerpetua = 30f;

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
                    case OrientacionVfx.Mundo:
                        rotation = RotacionMundo(prefab.seguirDireccion ? direccion : Vector3.zero, view);
                        position = posicion + Vector3.up * prefab.alzado;
                        break;
                }
            }
            else if (prefab.orientacion == OrientacionVfx.Mundo)
            {
                rotation = RotacionMundo(prefab.seguirDireccion ? direccion : Vector3.zero, null);
                position = posicion + Vector3.up * prefab.alzado;
            }
            VfxCel instance = Instantiate(prefab, position, rotation, padre);
            instance.transform.localScale = prefab.transform.localScale * escala;
            return instance;
        }

        /// <summary>
        /// De pie en el mundo: +Y arriba y +X la dirección dada, aplanada sobre la mesa; sin dirección, la derecha de la
        /// cámara aplanada (el efecto se ve como se dibujó en su prefab).
        /// </summary>
        public static Quaternion RotacionMundo(Vector3 direccion, Transform camara)
        {
            Vector3 derecha = new Vector3(direccion.x, 0f, direccion.z);
            if (derecha.sqrMagnitude < 1e-6f && camara != null) derecha = new Vector3(camara.right.x, 0f, camara.right.z);
            if (derecha.sqrMagnitude < 1e-6f) derecha = Vector3.right;
            derecha.Normalize();
            // LookRotation pone +Z en "forward" y +X en Cross(up, forward): forward = Cross(derecha, up) deja +X en derecha.
            return Quaternion.LookRotation(Vector3.Cross(derecha, Vector3.up), Vector3.up);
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
            if (orientacion == OrientacionVfx.Mundo) transform.position = posicion + Vector3.up * alzado;
            else if (orientacion == OrientacionVfx.Mesa || camera == null) transform.position = posicion + Vector3.up * 0.02f;
            else transform.position = posicion - camera.transform.forward * alzado;
        }

        /// <summary>Congela todos los efectos vivos durante un instante: el cuadro del golpe se sostiene.</summary>
        public static void Congelar(float segundos)
        {
            _congeladoHasta = Mathf.Max(_congeladoHasta, Time.unscaledTime + Mathf.Max(0f, segundos));
        }

        /// <summary>Si los efectos están congelados por un golpe en este momento.</summary>
        public static bool Congelado => Time.unscaledTime < _congeladoHasta;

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
                // Una partícula "perpetua" (una llama o un núcleo que arde mientras dura el bucle) se apaga al momento: si
                // sólo dejara de emitir, seguiría viva sus cientos de segundos.
                float vida = system.main.startLifetime.constantMax;
                bool perpetua = vida > VidaPerpetua;
                system.Stop(false, perpetua ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
                if (!perpetua) longest = Mathf.Max(longest, vida);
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
