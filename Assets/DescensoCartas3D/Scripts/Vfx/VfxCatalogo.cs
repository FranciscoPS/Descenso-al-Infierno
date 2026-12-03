using System;
using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    /// <summary>
    /// Qué prefab se usa en cada momento del combate. Es un asset (Resources/Vfx/CatalogoVfx): cambia aquí cualquier
    /// efecto por otro prefab, o abre el prefab y edita sus capas de partículas, y el juego lo usa tal cual. El código
    /// sólo decide cuándo y dónde nace cada uno.
    /// Cada héroe tiene su perfil (lo que hace al atacar y al usar su habilidad), buscado por el id de su definición en
    /// el catálogo de combate; si ninguno coincide, por su rol, y si tampoco, por los sabores antiguos (fuego, hierro,
    /// luz). El Juez usa el ataque "sangre".
    /// </summary>
    [CreateAssetMenu(menuName = "Descenso al Infierno/Catálogo de VFX", fileName = "CatalogoVfx")]
    public sealed class VfxCatalogo : ScriptableObject
    {
        public const string Recurso = "Vfx/CatalogoVfx";

        /// <summary>Los tiempos de un ataque según de qué está hecho.</summary>
        [Serializable]
        public sealed class Ataque
        {
            [Tooltip("Sobre el atacante mientras se prepara (tras aceptar la tirada, antes de lanzar). Vacío = el aura de siempre.")]
            public VfxCel anticipacion;
            [Tooltip("Sobre el atacante en el instante en que lanza. Vacío = se usa la anticipación (efectos antiguos).")]
            public VfxCel disparo;
            [Tooltip("Lo que vuela del atacante al objetivo.")]
            public VfxProyectil proyectil;
            [Tooltip("En el objetivo, cuando llega el golpe.")]
            public VfxCel impacto;
            [Tooltip("Tamaño del impacto cuando el ataque va cargado.")]
            public float escalaCargado = 1.35f;
        }

        /// <summary>Lo que se ve cuando un héroe usa su habilidad.</summary>
        [Serializable]
        public sealed class Habilidad
        {
            [Tooltip("Sobre quien la usa, al anunciarla (\"EL MAGO USA PACTO ARCANO\").")]
            public VfxCel lanzamiento;
            [Tooltip("Vuela de quien la usa a cada aliado que recibe su curación o su escudo.")]
            public VfxProyectil transferencia;
            [Tooltip("En cada carta que recibe la curación o el escudo de la habilidad. Vacío = la curación o el escudo de siempre.")]
            public VfxCel enObjetivo;
            [Tooltip("El daño que la habilidad le cuesta a quien la usa (Pacto Arcano): sustituye al golpe y a la sangre.")]
            public VfxCel precio;
            [Tooltip("El bono al próximo ataque que deja la habilidad.")]
            public VfxCel potenciado;
        }

        /// <summary>Ataque y habilidad de un héroe.</summary>
        [Serializable]
        public sealed class PerfilHeroe
        {
            [Tooltip("Nombre para reconocer el perfil en la lista.")]
            public string nombre;
            [Tooltip("Id del héroe en el catálogo de combate (mago, ahorcado, golem...).")]
            public string idHeroe;
            [Tooltip("Si ningún perfil tiene el id del héroe, se usa el primero cuyo texto aparezca en su rol (atac, cura, tanq...).")]
            public string rolContiene;
            public Ataque ataque = new Ataque();
            public Habilidad habilidad = new Habilidad();
        }

        [Header("Tamaños")]
        [Tooltip("Tamaño de los estallidos planos (impactos, sangre, curación, escudo, muerte) respecto a como están dibujados en su prefab.")]
        [Range(0.2f, 2f)] public float escalaGolpes = 0.72f;
        [Tooltip("Tamaño de los proyectiles planos.")]
        [Range(0.2f, 2f)] public float escalaProyectiles = 0.7f;
        [Tooltip("Tamaño de los efectos con volumen (orientación Mundo) respecto a como están hechos en su prefab, a tamaño real de mesa.")]
        [Range(0.2f, 2f)] public float escalaVolumen = 1f;
        [Tooltip("A partir de qué fuerza de golpe (0..1) la mesa se raja y levanta polvo.")]
        [Range(0f, 1f)] public float umbralGolpeFuerte = 0.55f;

        [Header("Colores de lectura (títulos, cifras, destellos y casillas teñidas)")]
        [Tooltip("Los héroes reciben daño, el Juez actúa.")]
        public Color colorAtaque = new Color(0.92f, 0.16f, 0.24f);
        [Tooltip("Los héroes actúan, el Juez recibe daño.")]
        public Color colorHeroe = new Color(1f, 0.80f, 0.36f);
        public Color colorCuracion = new Color(0.30f, 0.93f, 0.70f);
        public Color colorEscudo = new Color(0.56f, 0.82f, 1f);
        [Tooltip("Casillas especiales y objetos.")]
        public Color colorUtilidad = new Color(0.78f, 0.48f, 0.98f);
        public Color colorMuerte = new Color(0.86f, 0.10f, 0.20f);
        public Color colorBloqueo = new Color(0.78f, 0.90f, 1f);
        public Color colorNeutro = new Color(0.955f, 0.905f, 0.81f);

        [Header("Héroes: ataque y habilidad de cada uno")]
        [Tooltip("Un perfil por héroe. Se busca por el id del héroe; si no hay, por su rol.")]
        public PerfilHeroe[] heroes = new PerfilHeroe[0];

        [Header("Ataques por sabor (héroes sin perfil) y el del Juez")]
        [Tooltip("Daño (el mago) sin perfil: fuego arcano.")]
        public Ataque fuego = new Ataque();
        [Tooltip("Tanque sin perfil: hierro, tajo y chispas.")]
        public Ataque hierro = new Ataque();
        [Tooltip("Curadora y soporte sin perfil: luz dorada.")]
        public Ataque luz = new Ataque();
        [Tooltip("El Juez: su espada carmesí.")]
        public Ataque sangre = new Ataque();

        [Header("Lo que le pasa a quien recibe")]
        public VfxCel sangreHeroe;
        public VfxCel icorJuez;
        public VfxCel bloqueo;
        public VfxCel curacion;
        public VfxCel escudo;
        public VfxCel muerte;

        [Header("Señales de turno y amenaza")]
        [Tooltip("En bucle sobre quien actúa.")]
        public VfxCel auraHeroe;
        public VfxCel auraJuez;
        [Tooltip("En bucle sobre el objetivo telegrafiado.")]
        public VfxCel marcaObjetivo;
        public VfxLinea lineaApuntado;
        [Tooltip("Arranque de la tirada confirmada (héroes sin anticipación propia).")]
        public VfxCel arranque;

        [Header("El golpe cargado del Juez")]
        public VfxLinea cadena;
        public VfxCel candado;
        [Tooltip("En bucle mientras el Juez carga.")]
        public VfxCel carga;
        public VfxCel estallidoCarga;

        [Header("Tablero y objetos")]
        public VfxCel casillaNace;
        public VfxCel casillaActiva;
        public VfxCel objeto;
        public VfxCel paso;
        [Tooltip("Polvo a ras de mesa en los golpes fuertes (sin anillos dibujados).")]
        public VfxCel ondaPolvo;
        public VfxCel grieta;

        [Header("El mazo del Juez (DAI-28)")]
        [Tooltip("El mazo que rompe una casilla: aparece uno por cada una. Vacío = las casillas se rompen sin él.")]
        public MartilloJuez martillo;
        [Tooltip("En la casilla, cuando el mazo la golpea. Vacío = solo tiembla la cámara.")]
        public VfxCel martillazo;

        private static VfxCatalogo _cached;

        public static VfxCatalogo Cargar()
        {
            if (_cached == null) _cached = Resources.Load<VfxCatalogo>(Recurso);
            return _cached;
        }

        /// <summary>
        /// El perfil de un héroe: el de su id y, si no hay, el primero cuyo <see cref="PerfilHeroe.rolContiene"/> aparezca
        /// en su rol. Null si ninguno encaja (el héroe usa los sabores antiguos).
        /// </summary>
        public PerfilHeroe PerfilDe(string idHeroe, string rol)
        {
            if (heroes == null) return null;
            if (!string.IsNullOrEmpty(idHeroe))
                foreach (PerfilHeroe perfil in heroes)
                    if (perfil != null && !string.IsNullOrEmpty(perfil.idHeroe) && string.Equals(perfil.idHeroe, idHeroe, StringComparison.OrdinalIgnoreCase))
                        return perfil;
            string rolMinusculas = rol?.ToLowerInvariant() ?? string.Empty;
            if (rolMinusculas.Length == 0) return null;
            foreach (PerfilHeroe perfil in heroes)
                if (perfil != null && !string.IsNullOrEmpty(perfil.rolContiene) && rolMinusculas.Contains(perfil.rolContiene.ToLowerInvariant()))
                    return perfil;
            return null;
        }

        /// <summary>Tamaño con el que nace un efecto: los de volumen van a tamaño de mesa, los planos con su escala de siempre.</summary>
        public float Escala(VfxCel prefab, float factor = 1f)
            => prefab != null && prefab.orientacion == OrientacionVfx.Mundo ? escalaVolumen * factor : escalaGolpes * factor;

        /// <summary>Tamaño de un proyectil: los que vuelan en el mundo a tamaño de mesa, los planos con su escala de siempre.</summary>
        public float Escala(VfxProyectil prefab, float factor = 1f)
            => prefab != null && prefab.arcoEnMundo ? escalaVolumen * factor : escalaProyectiles * factor;
    }
}
