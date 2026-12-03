using System.Collections.Generic;
using System.Globalization;

namespace DescensoCartas3D.Combat
{
    internal interface ICombatItemBehavior
    {
        CombatItemKind Kind { get; }
        bool RequiresTarget { get; }
        string Validate(CombatSession session);
        string ValidateTarget(CombatSession session, HeroCombatantState target);
        void Apply(CombatSession session, HeroCombatantState target);

        /// <summary>DAI-37: the item can be used on a Judge's hit that is rolled but has not landed (the reaction).</summary>
        bool ReactsToBossHit { get; }

        /// <summary>DAI-37: in a reaction the item goes to one hero, who receives its hero part (a heal after the impact, a ward).</summary>
        bool ReactionNeedsHero { get; }

        /// <summary>
        /// DAI-37: what the item does to a hit that has not landed. The one description both the projection (what the hit
        /// would look like) and the real use read, so they cannot disagree.
        /// </summary>
        BossHitEffect DescribeReaction(CombatSession session);
    }

    internal abstract class CombatItemBehaviorBase : ICombatItemBehavior
    {
        public abstract CombatItemKind Kind { get; }
        public virtual bool RequiresTarget => false;
        public virtual string Validate(CombatSession session) => string.Empty;
        public virtual string ValidateTarget(CombatSession session, HeroCombatantState target) => string.Empty;
        public abstract void Apply(CombatSession session, HeroCombatantState target);
        public virtual bool ReactsToBossHit => false;
        public virtual bool ReactionNeedsHero => false;
        public virtual BossHitEffect DescribeReaction(CombatSession session) => default;
    }

    internal abstract class PendingRollItemBehavior : CombatItemBehaviorBase
    {
        public override string Validate(CombatSession session)
        {
            if (session.Phase != CombatPhase.RollDecision || session.PendingRoll == null)
                return "Ese ítem necesita una tirada pendiente.";
            return string.Empty;
        }
    }

    internal abstract class TargetedHeroItemBehavior : CombatItemBehaviorBase
    {
        public override bool RequiresTarget => true;
    }

    internal sealed class RewinderItemBehavior : PendingRollItemBehavior
    {
        public override CombatItemKind Kind => CombatItemKind.Rewinder;

        public override void Apply(CombatSession session, HeroCombatantState target)
            => session.RerollPending();
    }

    internal sealed class DarkSealItemBehavior : PendingRollItemBehavior
    {
        public override CombatItemKind Kind => CombatItemKind.DarkSeal;

        public override void Apply(CombatSession session, HeroCombatantState target)
            => session.MultiplyPendingRoll(2, session.GetItemDefinition(Kind).DisplayName);
    }

    internal sealed class LoadedDieItemBehavior : PendingRollItemBehavior
    {
        public override CombatItemKind Kind => CombatItemKind.LoadedDie;

        public override void Apply(CombatSession session, HeroCombatantState target)
            => session.AddPendingRollModifier("Dado trucado", 4);
    }

    internal sealed class PoisonItemBehavior : CombatItemBehaviorBase
    {
        /// <summary>What Una pizca de veneno takes off a roll of the Judge: the next one when used from the hand, the pending one in a reaction (DAI-37).</summary>
        internal const int RollChange = -5;

        /// <summary>The label that modifier carries on the roll.</summary>
        internal const string RollLabel = "Veneno";

        public override CombatItemKind Kind => CombatItemKind.Poison;
        public override bool ReactsToBossHit => true;

        public override BossHitEffect DescribeReaction(CombatSession session)
            => new BossHitEffect(RollLabel, rollModifier: RollChange);

        public override void Apply(CombatSession session, HeroCombatantState target)
        {
            session.AddNextBossRollModifier(RollChange);
            session.Publish(
                CombatEventType.Item,
                $"El próximo dado del jefe recibirá {RollChange.ToString(CultureInfo.InvariantCulture)}.",
                session.CurrentHero,
                session.Boss,
                RollChange);
        }
    }

    internal sealed class StepBackItemBehavior : PendingRollItemBehavior
    {
        /// <summary>What Un paso atrás takes off a roll: the hero's own from the hand, the Judge's pending one in a reaction (DAI-37).</summary>
        internal const int RollChange = -10;

        /// <summary>The least that roll can be after the item.</summary>
        internal const int RollFloor = 0;

        /// <summary>The label that modifier carries on the roll.</summary>
        internal const string RollLabel = "Un paso atrás";

        public override CombatItemKind Kind => CombatItemKind.StepBack;
        public override bool ReactsToBossHit => true;
        // The heal after the impact goes to the hero who "uses" the card.
        public override bool ReactionNeedsHero => true;

        public override BossHitEffect DescribeReaction(CombatSession session)
            => new BossHitEffect(RollLabel, RollChange, RollFloor, healAfterImpact: session.GetItemDefinition(Kind).Healing);

        public override void Apply(CombatSession session, HeroCombatantState target)
        {
            session.ConfigurePendingRoll(RollLabel, RollChange, RollFloor, session.GetItemDefinition(Kind).Healing);
        }
    }

    internal sealed class LightFragmentItemBehavior : TargetedHeroItemBehavior
    {
        public override CombatItemKind Kind => CombatItemKind.LightFragment;
        public override bool ReactsToBossHit => true;
        public override bool ReactionNeedsHero => true;

        public override BossHitEffect DescribeReaction(CombatSession session)
            => new BossHitEffect(wardHealth: session.GetItemDefinition(Kind).SavedHealth);

        public override void Apply(CombatSession session, HeroCombatantState target)
        {
            int savedHealth = session.GetItemDefinition(Kind).SavedHealth;
            target.GrantDeathWard(savedHealth);
            session.Publish(
                CombatEventType.Item,
                $"{target.DisplayName} queda protegido hasta su próximo golpe letal: sobrevivirá con {savedHealth} PV y será inmune al daño el resto del turno en que se active.",
                session.CurrentHero,
                target);
        }
    }

    /// <summary>
    /// "Turno extra": one more main action and one more move for the active hero this turn, and its recharge advances
    /// (see <see cref="CombatSession.GrantExtraTurn"/>). No hero to choose: it is always the active one. Not while a
    /// roll waits to be accepted.
    /// </summary>
    internal sealed class ExtraTurnItemBehavior : CombatItemBehaviorBase
    {
        public override CombatItemKind Kind => CombatItemKind.ExtraTurn;

        public override string Validate(CombatSession session)
        {
            if (session.Phase != CombatPhase.PlayerAction && session.Phase != CombatPhase.PostAction)
                return "Úsalo durante el turno, fuera de una tirada.";
            return string.Empty;
        }

        public override void Apply(CombatSession session, HeroCombatantState target)
        {
            session.GrantExtraTurn();
        }
    }

    internal sealed class GlassCannonItemBehavior : CombatItemBehaviorBase
    {
        public override CombatItemKind Kind => CombatItemKind.GlassCannon;

        public override string Validate(CombatSession session)
            => session.Phase == CombatPhase.RollDecision
                ? "Cañón de cristal no puede interrumpir una tirada pendiente."
                : string.Empty;

        public override void Apply(CombatSession session, HeroCombatantState target)
            => session.BeginGlassCannonRoll();
    }

    internal static class CombatItemBehaviorFactory
    {
        public static Dictionary<CombatItemKind, ICombatItemBehavior> Create()
        {
            ICombatItemBehavior[] behaviors =
            {
                new RewinderItemBehavior(),
                new DarkSealItemBehavior(),
                new LoadedDieItemBehavior(),
                new PoisonItemBehavior(),
                new StepBackItemBehavior(),
                new LightFragmentItemBehavior(),
                new ExtraTurnItemBehavior(),
                new GlassCannonItemBehavior()
            };

            var result = new Dictionary<CombatItemKind, ICombatItemBehavior>(behaviors.Length);
            for (int i = 0; i < behaviors.Length; i++) result.Add(behaviors[i].Kind, behaviors[i]);
            return result;
        }
    }
}
