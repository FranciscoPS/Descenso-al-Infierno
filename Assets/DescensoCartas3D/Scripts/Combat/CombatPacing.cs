using System;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Every presentation duration in one place. The profile is serialized on the
    /// controller so the pacing can be tuned from the Inspector; the static class is
    /// what the presentation code reads. Values are seconds of unscaled time.
    /// </summary>
    [Serializable]
    public sealed class CombatPacingProfile
    {
        [Tooltip("Tiempo que el jefe señala a su objetivo antes de lanzar los dados.")]
        [Min(0.3f)] public float telegraph = 1.8f;
        [Tooltip("Vuelo del proyectil entre atacante y objetivo.")]
        [Min(0.2f)] public float travel = 0.6f;
        [Tooltip("Anticipación del héroe al aceptar una tirada, antes del golpe.")]
        [Min(0.2f)] public float windUp = 0.8f;
        [Tooltip("Tiempo que el impacto y su cifra permanecen antes del siguiente evento.")]
        [Min(0.3f)] public float impactHold = 1.5f;
        [Tooltip("Duración total de una cifra flotante (−N PV, +N ESC...).")]
        [Min(0.5f)] public float floatingValue = 2.2f;
        [Tooltip("Duración de un aviso pequeño (quién hace qué a quién).")]
        [Min(0.5f)] public float caption = 2.4f;
        [Tooltip("Duración de un anuncio grande (turno, fase, caída).")]
        [Min(0.5f)] public float announcement = 2.5f;
        [Tooltip("Duración del anuncio de victoria o derrota.")]
        [Min(0.5f)] public float outcome = 3.6f;
        [Tooltip("Duración de la presentación de una habilidad, objeto o casilla especial.")]
        [Min(0.3f)] public float cast = 1.4f;
        [Tooltip("Pausa entre acciones consecutivas del jefe.")]
        [Min(0f)] public float bossActionDelay = 1f;
        [Tooltip("Brillo del resultado en la pantalla de dados.")]
        [Min(0.3f)] public float diceGlow = 1.6f;
        [Tooltip("Apertura de la persiana de dados.")]
        [Min(0.1f)] public float diceOpening = 0.6f;
        [Tooltip("Cierre de la persiana de dados.")]
        [Min(0.1f)] public float diceClosing = 0.4f;
        [Tooltip("Congelación breve en el momento del impacto.")]
        [Range(0f, 0.3f)] public float hitStop = 0.09f;

        public void Apply()
        {
            CombatPacing.Apply(this);
        }
    }

    public static class CombatPacing
    {
        public static float Telegraph { get; private set; } = 1.8f;
        public static float Travel { get; private set; } = 0.6f;
        public static float WindUp { get; private set; } = 0.8f;
        public static float ImpactHold { get; private set; } = 1.5f;
        public static float FloatingValue { get; private set; } = 2.2f;
        public static float Caption { get; private set; } = 2.4f;
        public static float Announcement { get; private set; } = 2.5f;
        public static float Outcome { get; private set; } = 3.6f;
        public static float Cast { get; private set; } = 1.4f;
        public static float BossActionDelay { get; private set; } = 1f;
        public static float DiceGlow { get; private set; } = 1.6f;
        public static float DiceOpening { get; private set; } = 0.6f;
        public static float DiceClosing { get; private set; } = 0.4f;
        public static float HitStop { get; private set; } = 0.09f;

        public static void Apply(CombatPacingProfile profile)
        {
            if (profile == null) return;
            Telegraph = Mathf.Max(0.3f, profile.telegraph);
            Travel = Mathf.Max(0.2f, profile.travel);
            WindUp = Mathf.Max(0.2f, profile.windUp);
            ImpactHold = Mathf.Max(0.3f, profile.impactHold);
            FloatingValue = Mathf.Max(0.5f, profile.floatingValue);
            Caption = Mathf.Max(0.5f, profile.caption);
            Announcement = Mathf.Max(0.5f, profile.announcement);
            Outcome = Mathf.Max(0.5f, profile.outcome);
            Cast = Mathf.Max(0.3f, profile.cast);
            BossActionDelay = Mathf.Max(0f, profile.bossActionDelay);
            DiceGlow = Mathf.Max(0.3f, profile.diceGlow);
            DiceOpening = Mathf.Max(0.1f, profile.diceOpening);
            DiceClosing = Mathf.Max(0.1f, profile.diceClosing);
            HitStop = Mathf.Clamp(profile.hitStop, 0f, 0.3f);
        }
    }
}
