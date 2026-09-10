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
            // Cañón de cristal (and any future self-contained roll) reads its own fixed table off
            // the raw total; letting a modifier reshape that total lets a small multiplier jump
            // several reward tiers at once, so every item in this family must refuse it here.
            if (!session.PendingRoll.AcceptsModifierItems)
                return $"{session.PendingRoll.Purpose} es una tirada independiente: no admite objetos que la modifiquen.";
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
            => session.MultiplyPendingRoll(2, "Sello oscuro");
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
            session.ConfigurePendingRoll("Un paso atrás", -10, 0, 10);
        }
    }

    internal sealed class LightFragmentItemBehavior : TargetedHeroItemBehavior
    {
        public override CombatItemKind Kind => CombatItemKind.LightFragment;

        public override void Apply(CombatSession session, HeroCombatantState target)
        {
            target.GrantDeathWard();
            session.Publish(
                CombatEventType.Item,
                $"{target.DisplayName} sobrevivirá al próximo golpe letal de este turno.",
                session.CurrentHero,
                target);
        }
    }

    internal sealed class LightBootsItemBehavior : TargetedHeroItemBehavior
    {
        public override CombatItemKind Kind => CombatItemKind.LightBoots;

        public override string Validate(CombatSession session)
        {
            if (session.Phase != CombatPhase.PlayerAction)
                return "Las botas ligeras deben usarse antes de la acción principal.";
            if (session.CurrentHero != null && session.CurrentHero.IsChained)
                return CombatSession.ChainedMovementReason(session.CurrentHero);
            return string.Empty;
        }

        public override string ValidateTarget(CombatSession session, HeroCombatantState target)
            => target == session.CurrentHero
                ? string.Empty
                : "Las botas ligeras solo pueden usarse sobre el héroe activo.";

        public override void Apply(CombatSession session, HeroCombatantState target)
        {
            target.AddBonusMove();
            session.Publish(
                CombatEventType.Item,
                $"{target.DisplayName} obtiene un movimiento adicional durante este turno.",
                session.CurrentHero,
                target);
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
                new LightBootsItemBehavior(),
                new GlassCannonItemBehavior()
            };

            var result = new Dictionary<CombatItemKind, ICombatItemBehavior>(behaviors.Length);
            for (int i = 0; i < behaviors.Length; i++) result.Add(behaviors[i].Kind, behaviors[i]);
            return result;
        }
    }
}
