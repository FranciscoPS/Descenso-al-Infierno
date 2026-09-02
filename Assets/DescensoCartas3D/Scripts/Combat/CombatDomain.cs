using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    public enum CombatPhase
    {
        Preparation,
        PlayerAction,
        RollDecision,
        Movement,
        PostAction,
        ItemTargeting,
        ItemReward,
        BossTurn,
        Victory,
        Defeat
    }

    public enum CombatEventType
    {
        Session,
        State,
        Round,
        Turn,
        BossIntent,
        Prompt,
        Roll,
        Damage,
        Heal,
        Shield,
        Ability,
        Item,
        ItemReward,
        Movement,
        SlotEffect,
        PhaseChange,
        Death,
        Victory,
        Defeat,
        Warning
    }

    public enum BossIntentKind
    {
        BasicAttack,
        Chain,
        ChargedAttack,
        TimedAbility
    }

    public readonly struct BossIntent
    {
        public BossIntentKind Kind { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public DiceSpec Dice { get; }
        public int TargetCount { get; }

        public BossIntent(
            BossIntentKind kind,
            string displayName,
            string description,
            DiceSpec dice,
            int targetCount)
        {
            Kind = kind;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Dice = dice;
            TargetCount = Mathf.Max(1, targetCount);
        }
    }

    public enum DamageType
    {
        Normal,
        True
    }

    public readonly struct CombatEvent
    {
        public CombatEventType Type { get; }
        public int Round { get; }
        public string Message { get; }
        public CombatantState Source { get; }
        public CombatantState Target { get; }
        public int Amount { get; }
        public DiceSpec Dice { get; }

        public CombatEvent(
            CombatEventType type,
            int round,
            string message,
            CombatantState source = null,
            CombatantState target = null,
            int amount = 0,
            DiceSpec dice = default)
        {
            Type = type;
            Round = round;
            Message = message ?? string.Empty;
            Source = source;
            Target = target;
            Amount = amount;
            Dice = dice;
        }
    }

    public interface IRandomSource
    {
        int NextInclusive(int minimum, int maximum);
    }

    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly System.Random _random;

        public SystemRandomSource(int seed)
        {
            _random = new System.Random(seed == 0 ? Environment.TickCount : seed);
        }

        public int NextInclusive(int minimum, int maximum)
        {
            if (maximum < minimum) throw new ArgumentOutOfRangeException(nameof(maximum));
            return _random.Next(minimum, maximum + 1);
        }
    }

    public readonly struct RollModifier
    {
        public string Label { get; }
        public int Value { get; }

        public RollModifier(string label, int value)
        {
            Label = label;
            Value = value;
        }
    }

    public sealed class DiceRoll
    {
        private readonly int[] _faces;
        private readonly List<RollModifier> _modifiers = new List<RollModifier>();
        private readonly List<string> _multiplierLabels = new List<string>();
        private int _multiplier = 1;
        private int _minimum;
        private string _minimumLabel;

        public DiceSpec Spec { get; }
        public IReadOnlyList<int> Faces => _faces;
        public IReadOnlyList<RollModifier> Modifiers => _modifiers;
        public IReadOnlyList<string> MultiplierLabels => _multiplierLabels;
        public int Multiplier => _multiplier;
        public int Minimum => _minimum;
        public string MinimumLabel => _minimumLabel;

        public int FaceTotal
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _faces.Length; i++) total += _faces[i];
                return total;
            }
        }

        public int ModifierTotal
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _modifiers.Count; i++) total += _modifiers[i].Value;
                return total;
            }
        }

        public int Subtotal => BaseTotal + ModifierTotal;

        public int AdjustedSubtotal => Mathf.Max(_minimum, Subtotal);

        public int BaseTotal
        {
            get
            {
                return FaceTotal + Spec.Bonus;
            }
        }

        public int Total
        {
            get
            {
                return Mathf.Max(0, AdjustedSubtotal * _multiplier);
            }
        }

        public DiceRoll(DiceSpec spec)
        {
            Spec = spec;
            _faces = new int[spec.Count];
        }

        public void Roll(IRandomSource random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            for (int i = 0; i < _faces.Length; i++)
                _faces[i] = random.NextInclusive(1, Spec.Sides);
        }

        public void AddModifier(string label, int value)
        {
            _modifiers.Add(new RollModifier(label, value));
        }

        public void Multiply(int multiplier, string label = null)
        {
            int applied = Mathf.Max(1, multiplier);
            _multiplier *= applied;
            if (applied > 1 && !string.IsNullOrWhiteSpace(label))
                _multiplierLabels.Add($"{label} ×{applied}");
        }

        public void SetMinimum(int minimum, string label = null)
        {
            int applied = Mathf.Max(_minimum, Mathf.Max(0, minimum));
            if (applied != _minimum && !string.IsNullOrWhiteSpace(label)) _minimumLabel = label;
            _minimum = applied;
        }

        public string Describe()
        {
            var builder = new StringBuilder();
            builder.Append(Spec.Notation).Append(" [");
            for (int i = 0; i < _faces.Length; i++)
            {
                if (i > 0) builder.Append(',');
                builder.Append(_faces[i]);
            }

            builder.Append("]");
            if (Spec.Bonus != 0) builder.Append(Spec.Bonus > 0 ? " +" : " ").Append(Spec.Bonus);
            for (int i = 0; i < _modifiers.Count; i++)
            {
                RollModifier modifier = _modifiers[i];
                builder.Append(modifier.Value >= 0 ? " +" : " ").Append(modifier.Value);
                if (!string.IsNullOrWhiteSpace(modifier.Label)) builder.Append(" (").Append(modifier.Label).Append(')');
            }

            if (_minimum > 0) builder.Append(" min ").Append(_minimum);
            if (_multiplier > 1) builder.Append(" x").Append(_multiplier);
            builder.Append(" = ").Append(Total);
            return builder.ToString();
        }
    }

    public interface IDiceRoller
    {
        DiceRoll Roll(DiceSpec dice);
        void Reroll(DiceRoll roll);
    }

    public sealed class SeededDiceRoller : IDiceRoller
    {
        private readonly IRandomSource _random;

        public SeededDiceRoller(IRandomSource random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public DiceRoll Roll(DiceSpec dice)
        {
            var roll = new DiceRoll(dice);
            roll.Roll(_random);
            return roll;
        }

        public void Reroll(DiceRoll roll)
        {
            if (roll == null) throw new ArgumentNullException(nameof(roll));
            roll.Roll(_random);
        }
    }

    public abstract class CombatantState
    {
        public string Id { get; }
        public string DisplayName { get; }
        public int MaxHealth { get; }
        public int Health { get; private set; }
        public int Shield { get; private set; }
        public bool IsAlive => Health > 0;
        public bool HasDeathWard { get; private set; }
        public bool IsDamageImmune { get; private set; }

        protected CombatantState(string id, string displayName, int maxHealth)
        {
            Id = id;
            DisplayName = displayName;
            MaxHealth = Mathf.Max(1, maxHealth);
            Health = MaxHealth;
        }

        internal void SetHealth(int health)
        {
            Health = Mathf.Clamp(health, 0, MaxHealth);
        }

        internal void SetShield(int shield)
        {
            Shield = Mathf.Max(0, shield);
        }

        internal void AddShield(int amount)
        {
            Shield = Mathf.Max(0, Shield + amount);
        }

        internal void GrantDeathWard()
        {
            HasDeathWard = true;
        }

        internal bool TryConsumeDeathWard()
        {
            if (!HasDeathWard) return false;
            HasDeathWard = false;
            IsDamageImmune = true;
            return true;
        }

        internal void ClearTurnProtection()
        {
            HasDeathWard = false;
            IsDamageImmune = false;
        }
    }

    public sealed class HeroCombatantState : CombatantState
    {
        public HeroDefinition Definition { get; }
        public int PartyIndex { get; }
        public int Speed => Definition.Speed;
        public int AbilityCooldownRemaining { get; private set; }
        public int NextAttackBonus { get; private set; }
        public int NextRollBonus { get; private set; }
        public int BonusMoves { get; private set; }
        public bool HasMovedThisTurn { get; private set; }
        public bool IsMovementLocked { get; private set; }
        public bool CanMoveThisTurn => !IsMovementLocked && (!HasMovedThisTurn || BonusMoves > 0);

        public HeroCombatantState(HeroDefinition definition, int partyIndex)
            : base(definition?.Id, definition?.DisplayName, definition?.MaxHealth ?? 1)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            PartyIndex = partyIndex;
        }

        internal void BeginTurn()
        {
            HasMovedThisTurn = false;
            if (AbilityCooldownRemaining > 0) AbilityCooldownRemaining--;
        }

        internal bool CommitMove()
        {
            if (!HasMovedThisTurn)
            {
                HasMovedThisTurn = true;
                return true;
            }

            return ConsumeBonusMove();
        }

        internal void StartAbilityCooldown()
        {
            AbilityCooldownRemaining = Definition.Ability?.Cooldown ?? 0;
        }

        internal void SetNextAttackBonus(int amount)
        {
            NextAttackBonus = Mathf.Max(NextAttackBonus, Mathf.Max(0, amount));
        }

        internal int ConsumeNextAttackBonus()
        {
            int value = NextAttackBonus;
            NextAttackBonus = 0;
            return value;
        }

        internal void AddNextRollBonus(int amount)
        {
            NextRollBonus += amount;
        }

        internal int ConsumeNextRollBonus()
        {
            int value = NextRollBonus;
            NextRollBonus = 0;
            return value;
        }

        internal void AddBonusMove()
        {
            BonusMoves++;
        }

        internal bool ConsumeBonusMove()
        {
            if (BonusMoves <= 0) return false;
            BonusMoves--;
            return true;
        }

        internal void ClearBonusMoves()
        {
            BonusMoves = 0;
        }

        internal bool ApplyMovementLock()
        {
            if (IsMovementLocked || !IsAlive) return false;
            IsMovementLocked = true;
            return true;
        }

        internal bool ReleaseMovementLock()
        {
            if (!IsMovementLocked) return false;
            IsMovementLocked = false;
            return true;
        }
    }

    public sealed class BossCombatantState : CombatantState
    {
        public BossDefinition Definition { get; }
        public int AttackBonus { get; private set; }
        public int AbilityInterval { get; private set; }
        public int AbilityCountdown { get; private set; }
        public int PhaseIndex { get; private set; } = -1;
        public int MaxChainedTargets { get; private set; } = 1;
        public bool AreaAttackArmed { get; private set; }

        public BossCombatantState(BossDefinition definition)
            : base(definition?.Id, definition?.DisplayName, definition?.MaxHealth ?? 1)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            AbilityInterval = definition.AbilityInterval;
            AbilityCountdown = Mathf.Max(0, AbilityInterval - 1);
        }

        internal bool IsAbilityReady => AbilityCountdown <= 0;

        internal void CompleteAction(bool usedAbility)
        {
            AbilityCountdown = usedAbility
                ? Mathf.Max(0, AbilityInterval - 1)
                : Mathf.Max(0, AbilityCountdown - 1);
        }

        internal void ArmAreaAttack()
        {
            AreaAttackArmed = true;
        }

        internal bool ConsumeAreaAttack()
        {
            if (!AreaAttackArmed) return false;
            AreaAttackArmed = false;
            return true;
        }

        internal bool ApplyPhase(int phaseIndex, BossPhaseDefinition phase)
        {
            if (phaseIndex <= PhaseIndex || phase == null) return false;
            PhaseIndex = phaseIndex;
            AttackBonus = phase.AttackBonus;
            AbilityInterval = phase.AbilityInterval;
            MaxChainedTargets = phase.ChainedTargetCount;
            AbilityCountdown = Mathf.Min(AbilityCountdown, Mathf.Max(0, AbilityInterval - 1));
            return true;
        }
    }

    internal readonly struct DamageResult
    {
        public int Requested { get; }
        public int Absorbed { get; }
        public int HealthLost { get; }
        public bool PreventedByImmunity { get; }
        public bool DeathPrevented { get; }
        public bool Died { get; }

        public DamageResult(
            int requested,
            int absorbed,
            int healthLost,
            bool preventedByImmunity,
            bool deathPrevented,
            bool died)
        {
            Requested = requested;
            Absorbed = absorbed;
            HealthLost = healthLost;
            PreventedByImmunity = preventedByImmunity;
            DeathPrevented = deathPrevented;
            Died = died;
        }
    }

    internal static class DamageResolver
    {
        public static DamageResult Apply(CombatantState target, int amount, DamageType type)
        {
            if (target == null || !target.IsAlive || amount <= 0)
                return new DamageResult(Mathf.Max(0, amount), 0, 0, false, false, false);

            if (target.IsDamageImmune)
                return new DamageResult(amount, 0, 0, true, false, false);

            int absorbed = type == DamageType.True ? 0 : Mathf.Min(target.Shield, amount);
            if (absorbed > 0) target.SetShield(target.Shield - absorbed);
            int healthDamage = amount - absorbed;
            int nextHealth = target.Health - healthDamage;
            bool deathPrevented = false;

            if (nextHealth <= 0 && target.TryConsumeDeathWard())
            {
                nextHealth = 1;
                deathPrevented = true;
            }

            int previousHealth = target.Health;
            target.SetHealth(nextHealth);
            return new DamageResult(
                amount,
                absorbed,
                previousHealth - target.Health,
                false,
                deathPrevented,
                previousHealth > 0 && !target.IsAlive);
        }

        public static int Heal(CombatantState target, int amount)
        {
            if (target == null || !target.IsAlive || amount <= 0) return 0;
            int previous = target.Health;
            target.SetHealth(target.Health + amount);
            return target.Health - previous;
        }

        public static int AddShield(CombatantState target, int amount)
        {
            if (target == null || !target.IsAlive || amount <= 0) return 0;
            target.AddShield(amount);
            return amount;
        }
    }

    public readonly struct SlotEffectSpawn
    {
        public SlotEffectDefinition Effect { get; }
        public string Location { get; }
        public bool IsValid => Effect != null;

        public SlotEffectSpawn(SlotEffectDefinition effect, string location)
        {
            Effect = effect;
            Location = location;
        }
    }

    public interface ICombatSpatialService
    {
        bool HasActiveSlotEffect { get; }
        void FillAdjacentAllies(HeroCombatantState hero, ICollection<HeroCombatantState> results);
        HeroCombatantState GetBehind(HeroCombatantState hero);
        IReadOnlyList<SlotEffectSpawn> SpawnRoundEffects(IReadOnlyList<SlotEffectDefinition> effects, IRandomSource random);
        SlotEffectDefinition ConsumeEffect(HeroCombatantState hero);
        string GetLocation(HeroCombatantState hero);
        void ClearEffects();
    }
}
