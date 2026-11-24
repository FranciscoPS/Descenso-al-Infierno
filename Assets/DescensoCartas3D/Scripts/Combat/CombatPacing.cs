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
        }

        /// <summary>A beat that shows text never ends before the read hold.</summary>
        public static float Readable(float natural) => Mathf.Max(natural, ReadHold);
    }
}
