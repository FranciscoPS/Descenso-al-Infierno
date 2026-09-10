using System;

namespace DescensoCartas3D.Combat
{
    internal interface IBossAbilityBehavior
    {
        bool RollsAttackDice { get; }
        bool CanExecute(BossCombatantState boss);
        void Execute(CombatSession session, PendingBossAction pending);
    }

    internal sealed class ArmNextAreaAttackBossAbility : IBossAbilityBehavior
    {
        public bool RollsAttackDice => false;

        public bool CanExecute(BossCombatantState boss)
            => boss != null && !boss.AreaAttackArmed;

        public void Execute(CombatSession session, PendingBossAction pending)
        {
            BossCombatantState boss = pending.Actor;
            boss.ArmAreaAttack();
            session.Publish(
                CombatEventType.Ability,
                $"{boss.DisplayName} usa {boss.Definition.TimedAbilityName}: su siguiente ataque golpeará a todos.",
                boss);
        }
    }

    internal sealed class ImmediateAreaAttackBossAbility : IBossAbilityBehavior
    {
        public bool RollsAttackDice => true;
        public bool CanExecute(BossCombatantState boss) => boss != null;

        public void Execute(CombatSession session, PendingBossAction pending)
        {
            BossCombatantState boss = pending.Actor;
            session.Publish(
                CombatEventType.Ability,
                $"{boss.DisplayName} usa {boss.Definition.TimedAbilityName}.",
                boss);
            session.ApplyPreparedBossDamage(pending);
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
