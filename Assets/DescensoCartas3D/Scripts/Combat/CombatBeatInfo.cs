using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>What a presentation beat of <see cref="CombatFeedbackVfx"/> is showing, as the camera reads it.</summary>
    public enum CombatBeatKind
    {
        Other,
        /// <summary>"TURNO DE …": a hero's or the boss's turn starts.</summary>
        Turn,
        /// <summary>"RONDA N": a new round (with the first turn merged in when there is one).</summary>
        Round,
        /// <summary>The boss marks its victim before rolling ("EL JUEZ APUNTA A …").</summary>
        Telegraph,
        /// <summary>The boss chains its victims, or the session confirms a chain.</summary>
        Chain,
        /// <summary>The boss gathers power for the charged strike.</summary>
        Charge,
        /// <summary>A boss projectile flies to its target before the damage is committed.</summary>
        Travel,
        /// <summary>A hero accepted a roll and winds up before acting.</summary>
        WindUp,
        /// <summary>An impact that removes health or shield (hero attacks carry their projectile here).</summary>
        Damage,
        Heal,
        Shield,
        /// <summary>A hero ability is announced.</summary>
        Cast,
        /// <summary>A special slot fires under a hero.</summary>
        Slot,
        Item,
        /// <summary>A hero finished moving to another slot.</summary>
        Move,
        /// <summary>A special slot appears on the board.</summary>
        SlotSpawn,
        Death,
        /// <summary>The boss enters a new phase.</summary>
        Phase,
        /// <summary>Victory or defeat.</summary>
        Outcome,
        /// <summary>The Judge strikes the ground and the cards fly to new slots: the whole table is in play.</summary>
        Quake,
        /// <summary>The Judge's gavels break slots of every section (DAI-28): the whole table is in play.</summary>
        Gavel
    }

    /// <summary>The beat on screen right now: who acts, on whom, and how far along it is.</summary>
    public readonly struct CombatBeatInfo
    {
        public CombatBeatInfo(CombatBeatKind kind, CombatantState source, CombatantState target, int targetCount, float elapsed, float duration,
            Transform place = null)
        {
            Kind = kind;
            Source = source;
            Target = target;
            TargetCount = targetCount;
            Elapsed = elapsed;
            Duration = duration;
            Place = place;
        }

        public CombatBeatKind Kind { get; }
        public CombatantState Source { get; }
        /// <summary>The first target; see <see cref="TargetCount"/> for area effects.</summary>
        public CombatantState Target { get; }
        /// <summary>How many different combatants the beat lands on (0 when it has no target).</summary>
        public int TargetCount { get; }
        public float Elapsed { get; }
        /// <summary>A place on the board the beat is about when it has no combatant: the slot becoming special.</summary>
        public Transform Place { get; }
        public float Duration { get; }
        public float Remaining => Duration > Elapsed ? Duration - Elapsed : 0f;
    }
}
