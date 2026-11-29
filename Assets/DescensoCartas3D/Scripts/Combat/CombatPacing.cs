using System;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Every presentation duration in one place. The profile is serialized on the
    /// controller so the pacing can be tuned from the Inspector; the static class is
    /// what the presentation code reads. Values are seconds of unscaled time.
    ///
    /// The guiding rule is <see cref="readHold"/>: no beat that puts a title or a number on
    /// screen ends before that many seconds have passed, so the player can read what is
    /// about to happen, watch it happen, and read the result, one idea at a time. Since
    /// November 2026 the titles are one line, so 1.5 s is enough to read them.
    /// </summary>
    [Serializable]
    public sealed class CombatPacingProfile
    {
        [Header("Lectura")]
        [Tooltip("Mínimo que cualquier beat con título o cifra permanece antes del siguiente evento.")]
        [Min(1f)] public float readHold = 1.5f;
        [Tooltip("Duración de una cifra flotante (−N, +N…) sobre la carta.")]
        [Min(0.5f)] public float floatingValue = 2f;
        [Tooltip("Espaciado entre la aparición de cada casilla especial (símbolo que nace de la casilla y se desvanece).")]
        [Min(0.3f)] public float slotSpawn = 1f;

        [Header("Ataques")]
        [Tooltip("Tiempo que el jefe señala a su objetivo antes de lanzar los dados.")]
        [Min(0.3f)] public float telegraph = 1.5f;
        [Tooltip("Vuelo del proyectil entre atacante y objetivo.")]
        [Min(0.2f)] public float travel = 0.5f;
        [Tooltip("Anticipación del héroe al aceptar una tirada, antes del golpe (sin texto).")]
        [Min(0.2f)] public float windUp = 0.7f;
        [Tooltip("Tiempo que el impacto, su cifra y su título permanecen antes del siguiente evento.")]
        [Min(0.3f)] public float impactHold = 1.5f;
        [Tooltip("Congelación breve en el momento del impacto.")]
        [Range(0f, 0.3f)] public float hitStop = 0.08f;

        [Header("Títulos")]
        [Tooltip("Duración de un título de evento (habilidad, objeto, casilla especial).")]
        [Min(0.5f)] public float caption = 1.5f;
        [Tooltip("Duración del anuncio de turno o ronda (más corto: solo dice quién actúa).")]
        [Min(0.5f)] public float turn = 1.5f;
        [Tooltip("Duración de un título mayor (fase del jefe, caída).")]
        [Min(0.5f)] public float announcement = 1.5f;
        [Tooltip("Duración del título de victoria o derrota.")]
        [Min(0.5f)] public float outcome = 2.5f;
        [Tooltip("Duración de la presentación de una habilidad, objeto o casilla especial.")]
        [Min(0.3f)] public float cast = 1.5f;

        [Header("Jefe y dados")]
        [Tooltip("Pausa entre acciones consecutivas del jefe.")]
        [Min(0f)] public float bossActionDelay = 0.4f;
        [Tooltip("Brillo del resultado en la pantalla de dados (el total en grande).")]
        [Min(0.3f)] public float diceGlow = 1.2f;
        [Tooltip("Apertura de la persiana de dados.")]
        [Min(0.1f)] public float diceOpening = 0.35f;
        [Tooltip("Cierre de la persiana de dados.")]
        [Min(0.1f)] public float diceClosing = 0.25f;
        [Tooltip("Velocidad de reproducción de los dados físicos (1 = tiempo real). La física y el resultado son los mismos; solo se ven rodar más deprisa.")]
        [Range(1f, 2.5f)] public float diceSpeed = 1.4f;

        [Header("Golpe al suelo (DAI-27)")]
        [Tooltip("Carga del Juez hasta que su golpe cae sobre la mesa (se alarga al mínimo de lectura).")]
        [Min(0.5f)] public float quakeCharge = 2f;
        [Tooltip("Vuelo de cada carta hasta su casilla nueva: despegue, vueltas en lo alto y caída.")]
        [Min(0.2f)] public float quakeFlight = 1.5f;
        [Tooltip("Retraso entre el despegue de una carta y el de la siguiente.")]
        [Min(0f)] public float quakeStagger = 0.18f;
        [Tooltip("Altura del arco del vuelo, en unidades de mesa.")]
        [Min(0f)] public float quakeArc = 2.2f;
        [Tooltip("Cuánto salta la carta hacia la cámara mientras sube, en proporción a la altura. Compensa la subida en pantalla (las cartas de la fila de atrás no se salen por arriba) y la hace crecer en el aire.")]
        [Range(0f, 1.5f)] public float quakeTowardCamera = 0.9f;
        [Tooltip("Volteretas completas de punta a punta en el aire. Siempre enteras: la carta cae plana y boca arriba.")]
        [Range(0, 6)] public int quakeFlips = 2;
        [Tooltip("Giros completos sobre sí misma (como una peonza) en el aire.")]
        [Range(0, 6)] public int quakeSpins = 1;
        [Tooltip("Pausa tras el último aterrizaje para ver dónde cayó cada carta.")]
        [Min(0f)] public float quakeLandHold = 1f;

        public void Apply()
        {
            CombatPacing.Apply(this);
        }
    }

    public static class CombatPacing
    {
        public static float ReadHold { get; private set; } = 1.5f;
        public static float FloatingValue { get; private set; } = 2f;
        public static float SlotSpawn { get; private set; } = 1f;
        public static float Telegraph { get; private set; } = 1.5f;
        public static float Travel { get; private set; } = 0.5f;
        public static float WindUp { get; private set; } = 0.7f;
        public static float ImpactHold { get; private set; } = 1.5f;
        public static float HitStop { get; private set; } = 0.08f;
        public static float Caption { get; private set; } = 1.5f;
        public static float Turn { get; private set; } = 1.5f;
        public static float Announcement { get; private set; } = 1.5f;
        public static float Outcome { get; private set; } = 2.5f;
        public static float Cast { get; private set; } = 1.5f;
        public static float BossActionDelay { get; private set; } = 0.4f;
        public static float DiceGlow { get; private set; } = 1.2f;
        public static float DiceOpening { get; private set; } = 0.35f;
        public static float DiceClosing { get; private set; } = 0.25f;
        public static float DiceSpeed { get; private set; } = 1.4f;
        public static float QuakeCharge { get; private set; } = 2f;
        public static float QuakeFlight { get; private set; } = 1.5f;
        public static float QuakeStagger { get; private set; } = 0.18f;
        public static float QuakeArc { get; private set; } = 2.2f;
        public static float QuakeTowardCamera { get; private set; } = 0.9f;
        public static int QuakeFlips { get; private set; } = 2;
        public static int QuakeSpins { get; private set; } = 1;
        public static float QuakeLandHold { get; private set; } = 1f;

        public static void Apply(CombatPacingProfile profile)
        {
            if (profile == null) return;
            ReadHold = Mathf.Max(1f, profile.readHold);
            FloatingValue = Mathf.Max(0.5f, profile.floatingValue);
            SlotSpawn = Mathf.Max(0.3f, profile.slotSpawn);
            Telegraph = Mathf.Max(0.3f, profile.telegraph);
            Travel = Mathf.Max(0.2f, profile.travel);
            WindUp = Mathf.Max(0.2f, profile.windUp);
            ImpactHold = Mathf.Max(0.3f, profile.impactHold);
            HitStop = Mathf.Clamp(profile.hitStop, 0f, 0.3f);
            Caption = Mathf.Max(0.5f, profile.caption);
            Turn = Mathf.Max(0.5f, profile.turn);
            Announcement = Mathf.Max(0.5f, profile.announcement);
            Outcome = Mathf.Max(0.5f, profile.outcome);
            Cast = Mathf.Max(0.3f, profile.cast);
            BossActionDelay = Mathf.Max(0f, profile.bossActionDelay);
            DiceGlow = Mathf.Max(0.3f, profile.diceGlow);
            DiceOpening = Mathf.Max(0.1f, profile.diceOpening);
            DiceClosing = Mathf.Max(0.1f, profile.diceClosing);
            DiceSpeed = Mathf.Clamp(profile.diceSpeed, 1f, 2.5f);
            QuakeCharge = Mathf.Max(0.5f, profile.quakeCharge);
            QuakeFlight = Mathf.Max(0.2f, profile.quakeFlight);
            QuakeStagger = Mathf.Max(0f, profile.quakeStagger);
            QuakeArc = Mathf.Max(0f, profile.quakeArc);
            QuakeTowardCamera = Mathf.Clamp(profile.quakeTowardCamera, 0f, 1.5f);
            QuakeFlips = Mathf.Clamp(profile.quakeFlips, 0, 6);
            QuakeSpins = Mathf.Clamp(profile.quakeSpins, 0, 6);
            QuakeLandHold = Mathf.Max(0f, profile.quakeLandHold);
        }

        /// <summary>A beat that shows text never ends before the read hold.</summary>
        public static float Readable(float natural) => Mathf.Max(natural, ReadHold);
    }
}
