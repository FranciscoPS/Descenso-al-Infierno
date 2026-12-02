using System.Collections.Generic;

namespace DescensoCartas3D.Combat
{
    public readonly struct CombatCommandResult
    {
        public bool Succeeded { get; }
        public string Error { get; }

        private CombatCommandResult(bool succeeded, string error)
        {
            Succeeded = succeeded;
            Error = error;
        }

        public static CombatCommandResult Success() => new CombatCommandResult(true, string.Empty);
        public static CombatCommandResult Failure(string error) => new CombatCommandResult(false, error);
    }

    public interface ICombatCommand
    {
        string DisplayName { get; }
        CombatCommandResult Execute(CombatSession session);
    }

    public sealed class BasicAttackCommand : ICombatCommand
    {
        public string DisplayName => "Ataque básico";

        public CombatCommandResult Execute(CombatSession session)
        {
            if (session == null) return CombatCommandResult.Failure("No existe una sesión de combate.");
            return session.BeginBasicAttack();
        }
    }

    public sealed class AbilityCommand : ICombatCommand
    {
        public string DisplayName => "Habilidad";

        public CombatCommandResult Execute(CombatSession session)
        {
            if (session == null) return CombatCommandResult.Failure("No existe una sesión de combate.");
            return session.BeginHeroAbility();
        }
    }

    public sealed class MoveCommand : ICombatCommand
    {
        public string DisplayName => "Mover";

        public CombatCommandResult Execute(CombatSession session)
        {
            if (session == null) return CombatCommandResult.Failure("No existe una sesión de combate.");
            return session.BeginMovement();
        }
    }

    public sealed class UseItemCommand : ICombatCommand
    {
        public CombatItemKind Item { get; }
        public string DisplayName => Item.ToString();

        public UseItemCommand(CombatItemKind item)
        {
            Item = item;
        }

        public CombatCommandResult Execute(CombatSession session)
        {
            if (session == null) return CombatCommandResult.Failure("No existe una sesión de combate.");
            return session.UseItem(Item);
        }
    }

    public sealed class EndTurnCommand : ICombatCommand
    {
        public string DisplayName => "Terminar turno";

        public CombatCommandResult Execute(CombatSession session)
        {
            if (session == null) return CombatCommandResult.Failure("No existe una sesión de combate.");
            return session.EndCurrentHeroTurn();
        }
    }

    internal interface IRollResolution
    {
        void Resolve(CombatSession session, PendingRoll pending);
        string BuildPreview(CombatSession session, PendingRoll pending, int total);
    }

    internal sealed class BasicAttackResolution : IRollResolution
    {
        public void Resolve(CombatSession session, PendingRoll pending)
        {
            session.ApplyDamage(pending.Actor, session.Boss, pending.Roll.Total, DamageType.Normal);
        }

        public string BuildPreview(CombatSession session, PendingRoll pending, int total)
        {
            string target = session?.Boss?.DisplayName ?? "el jefe";
            return $"Infligirá {total} de daño a {target}.";
        }
    }

    internal sealed class AbilityRollResolution : IRollResolution
    {
        private readonly AbilityDefinition _ability;
        private readonly IReadOnlyList<CombatantState> _targets;

        public AbilityRollResolution(AbilityDefinition ability, IReadOnlyList<CombatantState> targets)
        {
            _ability = ability;
            _targets = targets;
        }

        public void Resolve(CombatSession session, PendingRoll pending)
        {
            pending.Actor.StartAbilityCooldown();
            session.Publish(
                CombatEventType.Ability,
                $"{pending.Actor.DisplayName} usa {_ability.DisplayName}.",
                pending.Actor);

            IReadOnlyList<CombatEffectDefinition> effects = _ability.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                if (!pending.Actor.IsAlive || session.IsTerminal) break;
                CombatEffectDefinition effect = effects[i];
                if (effect == null) continue;
                int amount = effect.ResolveAmount(pending.Roll.Total);

                for (int targetIndex = 0; targetIndex < _targets.Count; targetIndex++)
                {
                    CombatantState target = _targets[targetIndex];
                    if (target == null || !target.IsAlive || session.IsTerminal) continue;
                    CombatEffectResolver.Apply(session, pending.Actor, target, effect.Kind, amount);
                }
            }
        }

        public string BuildPreview(CombatSession session, PendingRoll pending, int total)
        {
            return _ability.Description;
        }
    }

    internal sealed class GlassCannonResolution : IRollResolution
    {
        private readonly GlassCannonRules _rules;

        /// <param name="rules">The cannon's numbers, from the item's definition in the catalog.</param>
        public GlassCannonResolution(GlassCannonRules rules)
        {
            _rules = rules;
        }

        public void Resolve(CombatSession session, PendingRoll pending)
        {
            session.ResolveGlassCannon(pending.Actor, pending.Roll, _rules);
        }

        public string BuildPreview(CombatSession session, PendingRoll pending, int total)
        {
            int damage = ResolveDamage(_rules, pending.Roll.BaseTotal, total);
            return damage == 0
                ? "Fallará y todos los héroes recibirán 1d6 de retroceso."
                : $"Infligirá {damage} de daño al jefe.";
        }

        internal static int ResolveDamage(GlassCannonRules rules, int baseTotal, int modifiedTotal)
        {
            // Modifiers can turn a miss into a hit. The base roll alone (the sum of the dice, before items and the
            // multiplier) selects the damage tier: a base of 53 doubled to 1060 still deals the lowest tier, and a
            // rescued miss also deals that minimum.
            if (modifiedTotal <= rules.FailThreshold) return 0;
            IReadOnlyList<GlassCannonTier> tiers = rules.Tiers;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (baseTotal <= tiers[i].MaxBaseTotal) return tiers[i].Damage;
            }

            return rules.TopDamage;
        }
    }

    internal static class CombatEffectResolver
    {
        public static void Apply(
            CombatSession session,
            HeroCombatantState source,
            CombatantState target,
            CombatEffectKind kind,
            int amount)
        {
            switch (kind)
            {
                case CombatEffectKind.Damage:
                    session.ApplyDamage(source, target, amount, DamageType.Normal);
                    break;
                case CombatEffectKind.TrueDamage:
                    session.ApplyDamage(source, target, amount, DamageType.True);
                    break;
                case CombatEffectKind.Heal:
                    session.ApplyHealing(source, target, amount);
                    break;
                case CombatEffectKind.Shield:
                    session.ApplyShield(source, target, amount);
                    break;
                case CombatEffectKind.NextAttackBonus:
                    if (target is HeroCombatantState attackHero)
                    {
                        attackHero.SetNextAttackBonus(amount);
                        session.Publish(
                            CombatEventType.Ability,
                            $"{attackHero.DisplayName} obtiene +{amount} a su próximo ataque básico.",
                            source,
                            attackHero,
                            amount);
                    }
                    break;
                case CombatEffectKind.NextRollMultiplier:
                    if (target is HeroCombatantState furyHero)
                    {
                        furyHero.AddNextRollMultiplier(amount);
                        session.Publish(
                            CombatEventType.SlotEffect,
                            $"Furia: {furyHero.DisplayName} agrega un {CombatCatalog.MultiplierPercent(amount, session.BaseMultiplier)}% al multiplicador de su próxima tirada.",
                            source,
                            furyHero,
                            amount,
                            effectKind: CombatEffectKind.NextRollMultiplier);
                    }
                    break;
                case CombatEffectKind.IncomingBossMultiplier:
                    if (target is HeroCombatantState wardHero)
                    {
                        wardHero.AddIncomingBossReduction(amount);
                        session.Publish(
                            CombatEventType.SlotEffect,
                            $"Guardia: el próximo golpe del enemigo contra {wardHero.DisplayName} pierde un {CombatCatalog.MultiplierPercent(amount, session.BaseMultiplier)}% de su multiplicador.",
                            source,
                            wardHero,
                            amount,
                            effectKind: CombatEffectKind.IncomingBossMultiplier);
                    }
                    break;
                case CombatEffectKind.NextRollBonus:
                    if (target is HeroCombatantState rollHero)
                    {
                        rollHero.AddNextRollBonus(amount);
                        session.Publish(
                            CombatEventType.SlotEffect,
                            $"{rollHero.DisplayName} obtiene +{amount} a su próxima tirada.",
                            source,
                            rollHero,
                            amount,
                            effectKind: CombatEffectKind.NextRollBonus);
                    }
                    break;
            }
        }
    }
}
