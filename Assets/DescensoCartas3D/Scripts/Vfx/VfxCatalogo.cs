using System;
using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    /// <summary>
    /// Qué prefab se usa en cada momento del combate. Es un asset (Resources/Vfx/CatalogoVfx): cambia aquí cualquier
    /// efecto por otro prefab, o abre el prefab y edita sus capas de partículas, y el juego lo usa tal cual. El código
    /// sólo decide cuándo y dónde nace cada uno.
    /// </summary>
    [CreateAssetMenu(menuName = "Descenso al Infierno/Catálogo de VFX", fileName = "CatalogoVfx")]
    public sealed class VfxCatalogo : ScriptableObject
    {
        public const string Recurso = "Vfx/CatalogoVfx";

        /// <summary>Los tres tiempos de un ataque según de qué está hecho.</summary>
        [Serializable]
        public sealed class Ataque
        {
            [Tooltip("Sobre el atacante, antes de lanzar.")]
            public VfxCel anticipacion;
            [Tooltip("Lo que vuela del atacante al objetivo.")]
            public VfxProyectil proyectil;
            [Tooltip("En el objetivo, cuando llega el golpe.")]
            public VfxCel impacto;
            [Tooltip("Tamaño del impacto cuando el ataque va cargado.")]
            public float escalaCargado = 1.35f;
        }

        [Header("Tamaños")]
        [Tooltip("Tamaño de los estallidos (impactos, sangre, curación, escudo, muerte) respecto a como están dibujados en su prefab.")]
        [Range(0.2f, 2f)] public float escalaGolpes = 0.72f;
        [Tooltip("Tamaño de los proyectiles.")]
        [Range(0.2f, 2f)] public float escalaProyectiles = 0.7f;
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

        [Header("Ataques, según quién ataca")]
        [Tooltip("Daño (el mago): fuego arcano.")]
        public Ataque fuego = new Ataque();
        [Tooltip("Tanque: hierro, tajo y chispas.")]
        public Ataque hierro = new Ataque();
        [Tooltip("Curadora y soporte: luz dorada.")]
        public Ataque luz = new Ataque();
        [Tooltip("El Juez: sangre.")]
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
        [Tooltip("Arranque de la tirada confirmada.")]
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

        private static VfxCatalogo _cached;

        public static VfxCatalogo Cargar()
        {
            if (_cached == null) _cached = Resources.Load<VfxCatalogo>(Recurso);
            return _cached;
        }
    }
}
