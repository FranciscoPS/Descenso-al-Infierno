using System;
using DescensoCartas3D.Vfx;
using UnityEngine;
using UnityEngine.SceneManagement;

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

        [Header("Mazos que rompen casillas (DAI-28)")]
        [Tooltip("Segundos que tarda cada mazo en aparecer en el centro de su casilla.")]
        [Min(0.05f)] public float gavelAppear = 0.22f;
        [Tooltip("Segundos que tarda en inclinarse hacia arriba.")]
        [Min(0.05f)] public float gavelRaise = 0.35f;
        [Tooltip("Segundos que espera arriba antes de caer.")]
        [Min(0f)] public float gavelPause = 0.5f;
        [Tooltip("Segundos que tarda en caer de golpe. Bastante menos que la subida: cae más rápido de lo que se levantó.")]
        [Min(0.02f)] public float gavelFall = 0.12f;
        [Tooltip("Segundos que se queda sobre la casilla rota después del golpe.")]
        [Min(0f)] public float gavelRest = 0.28f;
        [Tooltip("Segundos que tarda en desaparecer.")]
        [Min(0.02f)] public float gavelLeave = 0.15f;
        [Tooltip("Retraso entre un mazo y el siguiente. 0 = todos a la vez. Si baja de lo que un mazo reposa más lo que tarda en desaparecer, los de dos casillas vecinas pueden cruzarse.")]
        [Min(0f)] public float gavelStagger = 0.45f;
        [Tooltip("Pausa cuando se va el último mazo, para ver qué casillas quedaron rotas.")]
        [Min(0f)] public float gavelHold = 0.8f;

        [Header("Reacción al golpe del Juez")]
        [Tooltip("Segundos de tiempo real que tarda todo en frenar, desde la velocidad normal hasta quedar quieto, mientras el proyectil del Juez vuela hacia el héroe. Si el vuelo es demasiado corto para tanto freno, se acorta solo.")]
        [Min(0.1f)] public float reactionSlowSeconds = 0.8f;
        [Tooltip("Segundos de tiempo real que tarda todo en volver a la velocidad normal cuando el jugador acepta el golpe.")]
        [Min(0.05f)] public float reactionResumeSeconds = 0.35f;
        [Tooltip("Punto del CAMINO del proyectil donde queda suspendido en el aire, en proporción a la distancia hasta el héroe (0,8 = al 80 % del trayecto, cerca del héroe). Se mide sobre el camino y no sobre el tiempo de vuelo: el proyectil arranca despacio y llega rápido, así que el 80 % del tiempo es solo el 63 % del camino.")]
        [Range(0.3f, 0.95f)] public float reactionStopAt = 0.8f;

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
        /// <summary>How long each part of a blow of the Judge's gavels lasts: it appears, tilts up, waits, drops, rests and vanishes (DAI-28).</summary>
        public static MartilloJuez.Ritmo GavelTiming { get; private set; }
            = new MartilloJuez.Ritmo { Aparece = 0.22f, Sube = 0.35f, Espera = 0.5f, Cae = 0.12f, Reposa = 0.28f, Sale = 0.15f };
        /// <summary>The delay between one gavel and the next; 0: all at once (DAI-28).</summary>
        public static float GavelStagger { get; private set; } = 0.45f;
        /// <summary>The pause once the last gavel is gone, to read which slots broke (DAI-28).</summary>
        public static float GavelHold { get; private set; } = 0.8f;
        /// <summary>Real seconds the scene takes to brake to a standstill while the Judge's projectile flies (DAI-37).</summary>
        public static float ReactionSlowSeconds { get; private set; } = 0.8f;
        /// <summary>Real seconds the scene takes to get back to normal speed when the player accepts the strike (DAI-37).</summary>
        public static float ReactionResumeSeconds { get; private set; } = 0.35f;
        /// <summary>Fraction of the projectile's PATH (not of its flight time) where it hangs in the air (DAI-37).</summary>
        public static float ReactionStopAt { get; private set; } = 0.8f;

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
            GavelTiming = new MartilloJuez.Ritmo
            {
                Aparece = Mathf.Max(0.05f, profile.gavelAppear), Sube = Mathf.Max(0.05f, profile.gavelRaise),
                Espera = Mathf.Max(0f, profile.gavelPause), Cae = Mathf.Max(0.02f, profile.gavelFall),
                Reposa = Mathf.Max(0f, profile.gavelRest), Sale = Mathf.Max(0.02f, profile.gavelLeave)
            };
            GavelStagger = Mathf.Max(0f, profile.gavelStagger);
            GavelHold = Mathf.Max(0f, profile.gavelHold);
            ReactionSlowSeconds = Mathf.Max(0.1f, profile.reactionSlowSeconds);
            ReactionResumeSeconds = Mathf.Max(0.05f, profile.reactionResumeSeconds);
            ReactionStopAt = Mathf.Clamp(profile.reactionStopAt, 0.3f, 0.95f);
        }

        /// <summary>A beat that shows text never ends before the read hold.</summary>
        public static float Readable(float natural) => Mathf.Max(natural, ReadHold);
    }

    /// <summary>
    /// The one owner of the presentation speed (DAI-37): 1 is normal, 0 is a full stop. It fixes
    /// <see cref="Time.timeScale"/> (the particles, the projectile, the chains, the island, the cards and the shaders follow it
    /// by themselves) AND scales the real-time clocks of the scene side (<see cref="CombatFeedbackVfx"/>,
    /// <c>CombatantVisualFx</c>, <see cref="CombatCameraShake"/>, <see cref="CombatCameraDirector"/>) through
    /// <see cref="Delta"/>, so both kinds of clock slow down together and a beat never ends while its projectile hangs.
    /// The interface (hand, notice, buttons, menus, plates and the red threat vignette) keeps reading unscaled time. Nothing
    /// else in the game writes <see cref="Time.timeScale"/>.
    ///
    /// <see cref="Time.timeScale"/> survives a scene change, and in the editor a Play session: a stale 0 would freeze the next
    /// run. So the speed goes back to 1 when Play starts, when the application quits and whenever the active scene changes
    /// (not when any scene unloads: the dice unload their physics scene right after the impact, with the speed coming back).
    /// </summary>
    public static class CombatPresentationSpeed
    {
        /// <summary>The longest real frame a presentation clock accepts (the clamp the clocks always had).</summary>
        private const float MaxFrameSeconds = 0.1f;

        /// <summary>Current speed, 0 to 1 (1 = normal).</summary>
        public static float Current { get; private set; } = 1f;

        /// <summary>Sets the speed (clamped to 0..1; NaN counts as normal speed) and <see cref="Time.timeScale"/> with it.</summary>
        public static void Set(float speed)
        {
            Current = float.IsNaN(speed) ? 1f : Mathf.Clamp01(speed);
            Time.timeScale = Current;
        }

        /// <summary>Back to normal speed.</summary>
        public static void Restore() => Set(1f);

        /// <summary>
        /// The seconds a presentation clock advances this frame: today's clamp on the real delta, times the speed. At speed 1
        /// it is exactly what <c>Mathf.Min(Time.unscaledDeltaTime, 0.1f)</c> always was; at 0 the clock stands still.
        /// </summary>
        public static float Delta(float unscaledDeltaTime) => Mathf.Min(unscaledDeltaTime, MaxFrameSeconds) * Current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnStartup()
        {
            // Take the handlers off first: with domain reload disabled this runs once per Play over the same statics.
            Application.quitting -= Restore;
            Application.quitting += Restore;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            Restore();
        }

        private static void OnActiveSceneChanged(Scene previous, Scene next) => Restore();
    }

    /// <summary>
    /// The braking plan of a reaction hold and its speed ramps (DAI-37), as pure functions.
    ///
    /// Let <c>travel</c> be the seconds of the flight, <c>T</c> the real seconds of braking and
    /// <c>S(tau)</c> the speed (1 to 0) <c>tau</c> seconds into the braking. S is a smoothstep:
    /// <c>S(tau) = 1 - u²(3 - 2u)</c> with <c>u = tau / T</c>. Because smoothstep(u) + smoothstep(1 - u) = 1, the area under S
    /// is exactly T / 2 (the same as a straight ramp, but it eases in and out). The projectile's own clock therefore
    /// advances T / 2 seconds during the braking, that is T / (2 · travel) of the flight TIME.
    ///
    /// The projectile moves along the prefab's <c>avance</c> curve, so the stop is asked for as a fraction of the PATH and
    /// <see cref="TimeAtProgress"/> turns it into a fraction of the time, <c>stopT</c>. To come to rest at stopT the braking
    /// starts at <c>t0 = stopT - T / (2 · travel)</c> (<see cref="BrakeStart"/>). If that is negative the flight is too short
    /// for the braking: it shortens to <c>T' = 2 · travel · stopT</c> and starts at the very start of the flight
    /// (<see cref="BrakeSeconds"/>); t0 is then exactly 0 and the area under S is T' / 2 = travel · stopT.
    /// The same ramp up (<see cref="ResumingSpeed"/>) brings the speed back to 1.
    /// </summary>
    public static class ReactionSlowMotion
    {
        /// <summary>The latest fraction of the flight time where a projectile may be held: it must still be in the air.</summary>
        public const float MaxStopTime = 0.98f;

        private const int BisectionSteps = 24;

        /// <summary>
        /// The fraction of the flight TIME at which a projectile moving along <paramref name="path"/> (the prefab's
        /// <c>avance</c> curve: time 0..1 to progress 0..1) has covered <paramref name="progress"/> of its way. Bisection over
        /// 0..1 on the clamped curve, like the projectile reads it. Without a curve the path is straight, so it is the progress
        /// itself. Never later than <see cref="MaxStopTime"/>.
        /// </summary>
        public static float TimeAtProgress(AnimationCurve path, float progress)
        {
            progress = Mathf.Clamp01(progress);
            if (path == null || path.length == 0) return Mathf.Min(progress, MaxStopTime);
            float low = 0f;
            float high = 1f;
            for (int i = 0; i < BisectionSteps; i++)
            {
                float middle = 0.5f * (low + high);
                if (Mathf.Clamp01(path.Evaluate(middle)) < progress) low = middle;
                else high = middle;
            }
            return Mathf.Min(high, MaxStopTime);
        }

        /// <summary>Real seconds the braking really takes: the wanted ones, or less when the flight is too short to hold them.</summary>
        public static float BrakeSeconds(float travel, float stopTime, float slowSeconds)
            => Mathf.Max(0f, Mathf.Min(slowSeconds, 2f * travel * stopTime));

        /// <summary>Fraction of the flight time where the braking starts, so that it ends at <paramref name="stopTime"/>.</summary>
        public static float BrakeStart(float travel, float stopTime, float brakeSeconds)
            => travel <= 0f ? 0f : Mathf.Max(0f, stopTime - brakeSeconds / (2f * travel));

        /// <summary>Speed (1 to 0) after <paramref name="elapsed"/> real seconds of a braking of <paramref name="brakeSeconds"/>.</summary>
        public static float BrakingSpeed(float elapsed, float brakeSeconds)
        {
            if (brakeSeconds <= 0f) return 0f;
            float u = Mathf.Clamp01(elapsed / brakeSeconds);
            return 1f - u * u * (3f - 2f * u);
        }

        /// <summary>Real seconds to get back to 1 from <paramref name="fromSpeed"/>: proportional to what is missing.</summary>
        public static float ResumingSeconds(float resumeSeconds, float fromSpeed)
            => Mathf.Max(0f, resumeSeconds) * (1f - Mathf.Clamp01(fromSpeed));

        /// <summary>Speed (<paramref name="fromSpeed"/> up to 1) after <paramref name="elapsed"/> real seconds of resuming.</summary>
        public static float ResumingSpeed(float elapsed, float resumeSeconds, float fromSpeed)
        {
            float from = Mathf.Clamp01(fromSpeed);
            float length = ResumingSeconds(resumeSeconds, from);
            if (length <= 0f || elapsed >= length) return 1f;
            float u = Mathf.Clamp01(elapsed / length);
            return from + (1f - from) * (u * u * (3f - 2f * u));
        }
    }

    /// <summary>Where a <see cref="ReactionHold"/> is in its life.</summary>
    public enum ReactionHoldState
    {
        /// <summary>Not slowing yet: the flight has not started, or has not reached the point where the braking starts.</summary>
        Waiting,
        /// <summary>Braking: the speed goes from 1 to 0 over real time.</summary>
        Slowing,
        /// <summary>Speed 0, the projectile hangs in the air until <see cref="ReactionHold.Release"/>.</summary>
        Held,
        /// <summary>Released: the speed goes back to 1 over real time.</summary>
        Resuming,
        /// <summary>Over: the speed is back to normal (or was never lowered). Terminal.</summary>
        Done
    }

    /// <summary>
    /// A request, passed to <see cref="CombatFeedbackVfx.Travel"/>, to hold the Judge's projectile in the air (DAI-37): one
    /// per Travel call, not reusable. The feedback drives it (<see cref="ReactionHoldState.Waiting"/> to
    /// <see cref="ReactionHoldState.Held"/>); the controller only watches <see cref="IsHeld"/> and calls
    /// <see cref="Release"/> when the player accepts the strike. It always ends in <see cref="ReactionHoldState.Done"/>,
    /// also when the presentation is cleared, disabled or destroyed, so waiting on it can never hang.
    /// </summary>
    public sealed class ReactionHold
    {
        /// <summary>Where the hold is. Set by the feedback and by <see cref="Release"/>.</summary>
        public ReactionHoldState State { get; internal set; } = ReactionHoldState.Waiting;

        /// <summary>True while the projectile hangs still and waits for <see cref="Release"/>: the moment to open the reaction UI.</summary>
        public bool IsHeld => State == ReactionHoldState.Held;

        /// <summary>True once the hold is over (also when it never got to hold anything).</summary>
        public bool IsDone => State == ReactionHoldState.Done;

        /// <summary>The speed the feedback last asked for (1 before it starts).</summary>
        internal float Speed = 1f;

        /// <summary>Seconds the projectile has flown, on its own (speed-scaled) clock; negative until its first frame.</summary>
        internal float Flight = -1f;

        /// <summary>Real seconds into the braking or the resuming now in progress.</summary>
        internal float Elapsed;

        /// <summary>The speed the resuming starts from (0 when released while held).</summary>
        internal float From;

        /// <summary>
        /// The player accepted the strike: let the projectile go on. While <see cref="ReactionHoldState.Waiting"/> there is no
        /// slow motion at all; while slowing or held the speed ramps back up from where it is. Does nothing when already
        /// resuming or done.
        /// </summary>
        public void Release()
        {
            switch (State)
            {
                case ReactionHoldState.Waiting:
                    State = ReactionHoldState.Done;
                    break;
                case ReactionHoldState.Slowing:
                case ReactionHoldState.Held:
                    From = Speed;
                    Elapsed = 0f;
                    State = ReactionHoldState.Resuming;
                    break;
            }
        }
    }
}
