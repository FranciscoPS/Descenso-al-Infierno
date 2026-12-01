using System.Collections.Generic;

namespace DescensoCartas3D.Combat
{
    internal interface ICombatItemBehavior
    {
        CombatItemKind Kind { get; }
        bool RequiresTarget { get; }
        string Validate(CombatSession session);
        string ValidateTarget(CombatSession session, HeroCombatantState target);
        void Apply(CombatSession session, HeroCombatantState target);
    }

    internal abstract class CombatItemBehaviorBase : ICombatItemBehavior
    {
        public abstract CombatItemKind Kind { get; }
        public virtual bool RequiresTarget => false;
        public virtual string Validate(CombatSession session) => string.Empty;
        public virtual string ValidateTarget(CombatSession session, HeroCombatantState target) => string.Empty;
        public abstract void Apply(CombatSession session, HeroCombatantState target);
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
        public override CombatItemKind Kind => CombatItemKind.Poison;

        public override void Apply(CombatSession session, HeroCombatantState target)
        {
            session.AddNextBossRollModifier(-5);
            session.Publish(
                CombatEventType.Item,
                "El próximo dado del jefe recibirá -5.",
                session.CurrentHero,
                session.Boss,
                -5);
        }
    }

    internal sealed class StepBackItemBehavior : PendingRollItemBehavior
    {
        public override CombatItemKind Kind => CombatItemKind.StepBack;

        public override void Apply(CombatSession session, HeroCombatantState target)
        {
            session.ConfigurePendingRoll("Un paso atrás", -10, 0, session.GetItemDefinition(Kind).Healing);
        }
    }

    internal sealed class LightFragmentItemBehavior : TargetedHeroItemBehavior
    {
        public override CombatItemKind Kind => CombatItemKind.LightFragment;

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
