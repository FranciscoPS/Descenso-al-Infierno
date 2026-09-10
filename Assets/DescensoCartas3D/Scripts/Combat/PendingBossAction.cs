using System;
using System.Collections.Generic;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// An action reserved for presentation. Selecting targets and settling dice never applies damage;
    /// the controller commits this exact action when its impact animation reaches the targets.
    /// </summary>
    public sealed class PendingBossAction
    {
        public BossCombatantState Actor { get; }
        public IReadOnlyList<HeroCombatantState> Targets { get; }
        public DiceRoll Roll { get; }
        public string Purpose { get; }
        public bool IsAbility { get; }
        public bool IsAreaAttack { get; }
        public int ActionNumber { get; }

        internal int PoisonModifier { get; }
        internal bool ConsumesArmedArea { get; }

        internal PendingBossAction(BossCombatantState actor, HeroCombatantState[] targets,
            DiceRoll roll, string purpose, bool isAbility, bool isAreaAttack, int actionNumber,
            int poisonModifier, bool consumesArmedArea)
        {
            Actor = actor;
            Targets = Array.AsReadOnly((HeroCombatantState[])targets.Clone());
            Roll = roll;
            Purpose = purpose;
            IsAbility = isAbility;
            IsAreaAttack = isAreaAttack;
            ActionNumber = actionNumber;
            PoisonModifier = poisonModifier;
            ConsumesArmedArea = consumesArmedArea;
        }
    }
}
