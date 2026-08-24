using System;

namespace DescensoCartas3D.Combat
{
    internal interface IBossAbilityBehavior
    {
        bool CanExecute(BossCombatantState boss);
        void Execute(CombatSession session, BossCombatantState boss);
    }

    internal sealed class ArmNextAreaAttackBossAbility : IBossAbilityBehavior
    {
        public bool CanExecute(BossCombatantState boss)
            => boss != null && !boss.AreaAttackArmed;

        public void Execute(CombatSession session, BossCombatantState boss)
        {
            boss.ArmAreaAttack();
            session.Publish(
                CombatEventType.Ability,
                $"{boss.DisplayName} usa {boss.Definition.TimedAbilityName}: su siguiente ataque golpeará a todos.",
                boss);
        }
    }

    internal sealed class ImmediateAreaAttackBossAbility : IBossAbilityBehavior
    {
        public bool CanExecute(BossCombatantState boss) => boss != null;

        public void Execute(CombatSession session, BossCombatantState boss)
        {
            session.Publish(
                CombatEventType.Ability,
                $"{boss.DisplayName} usa {boss.Definition.TimedAbilityName}.",
                boss);
            session.ResolveImmediateBossAreaAttack();
        }
    }

    internal static class BossAbilityBehaviorFactory
    {
        public static IBossAbilityBehavior Create(BossAbilityKind kind)
        {
            switch (kind)
            {
                case BossAbilityKind.ImmediateAreaAttack:
                    return new ImmediateAreaAttackBossAbility();
                case BossAbilityKind.ArmNextAreaAttack:
                    return new ArmNextAreaAttackBossAbility();
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }
    }
}
