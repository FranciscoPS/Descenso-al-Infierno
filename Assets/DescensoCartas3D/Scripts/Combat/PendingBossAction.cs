using System;
using System.Collections.Generic;

namespace DescensoCartas3D.Combat
{
    public enum BossActionKind
    {
        /// <summary>Attack roll against one random living sinner.</summary>
        Attack,
        /// <summary>Bind the victims of the next turn's charged strike; no dice.</summary>
        Chain,
        /// <summary>Guaranteed hit on every chained sinner with a single roll; the chains break after it.</summary>
        ChargedStrike
    }

    /// <summary>
    /// An action reserved for presentation. Selecting targets and settling dice never applies damage;
    /// the controller commits this exact action when its impact animation reaches the targets.
    /// </summary>
    public sealed class PendingBossAction
    {
        public BossCombatantState Actor { get; }
        public BossActionKind Kind { get; }
        public IReadOnlyList<HeroCombatantState> Targets { get; }
        public DiceRoll Roll { get; }
        public string Purpose { get; }
        public int ActionNumber { get; }

        internal int PoisonModifier { get; }

        internal PendingBossAction(BossCombatantState actor, BossActionKind kind, HeroCombatantState[] targets,
            DiceRoll roll, string purpose, int actionNumber, int poisonModifier)
        {
            Actor = actor;
            Kind = kind;
            Targets = Array.AsReadOnly((HeroCombatantState[])targets.Clone());
            Roll = roll;
            Purpose = purpose;
            ActionNumber = actionNumber;
            PoisonModifier = poisonModifier;
        }
    }
}
