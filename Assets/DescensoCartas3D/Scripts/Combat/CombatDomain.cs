using System;
using System.Collections.Generic;
using System.Globalization;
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
        Chain,
        PhaseChange,
        Death,
        Victory,
        Defeat,
        Warning,
        /// <summary>The Judge's ground strike threw a hero's card to another slot (one event per card).</summary>
        BossQuake,
        /// <summary>A Guardia lowered a Judge strike on one hero; Amount is the damage that hero was spared.</summary>
        Ward,
        /// <summary>The Judge's gavels broke slots of the board until the end of the combat (DAI-28); Amount is how many.</summary>
        BossGavel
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
        public int AbsorbedAmount { get; }
        public bool PreventedByImmunity { get; }
        /// <summary>The effect behind a slot or ward event, so views never read the message to tell them apart.</summary>
        public CombatEffectKind? EffectKind { get; }

        public CombatEvent(
            CombatEventType type,
            int round,
            string message,
            CombatantState source = null,
            CombatantState target = null,
            int amount = 0,
            int absorbedAmount = 0,
            bool preventedByImmunity = false,
            CombatEffectKind? effectKind = null)
        {
            Type = type;
            Round = round;
            Message = message ?? string.Empty;
            Source = source;
            Target = target;
            Amount = amount;
            AbsorbedAmount = absorbedAmount;
            PreventedByImmunity = preventedByImmunity;
            EffectKind = effectKind;
        }
    }

    public interface IRandomSource
    {
        int NextInclusive(int minimum, int maximum);
    }

    /// <summary>Seeds that do not come from the clock (DAI-39): combats started close together no longer share their luck.</summary>
    public static class CombatRandomSeed
    {
        /// <summary>A seed from the operating system's entropy, never 0 (0 asks <see cref="SystemRandomSource"/> to pick one).</summary>
        public static int FromSystemEntropy()
            => System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, int.MaxValue);
    }

    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly System.Random _random;

        public SystemRandomSource(int seed)
        {
            _random = new System.Random(seed == 0 ? CombatRandomSeed.FromSystemEntropy() : seed);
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
        private int _baseMultiplier = 1;
        private int _multiplierSum;
        private int _multiplierFactor = 1;
        private int _multiplierPercent;
        private int _minimum;
        private string _minimumLabel;

        public DiceSpec Spec { get; }
        public IReadOnlyList<int> Faces => _faces;
        public IReadOnlyList<RollModifier> Modifiers => _modifiers;
        /// <summary>Where each change to the multiplier came from, in the order it was made ("Sello del oscuro ×2", "Furia +5").</summary>
        public IReadOnlyList<string> MultiplierLabels => _multiplierLabels;
        /// <summary>What the roll starts at: the catalog's base (×10 in the game). A roll made on its own starts at ×1.</summary>
        public int BaseMultiplier => _baseMultiplier;
        /// <summary>What <see cref="AddMultiplier"/> has added to the base so far (negative when it took away).</summary>
        public int MultiplierSum => _multiplierSum;
        /// <summary>The product of every <see cref="Multiply"/> factor so far (1 when there is none).</summary>
        public int MultiplierFactor => _multiplierFactor;
        /// <summary>
        /// (base + sums) × factors, never below ×1. Sums and factors are kept apart, so the order in which items
        /// changed it does not matter: +5 and ×2 make ×30 either way (DAI-33).
        /// </summary>
        public int Multiplier => Mathf.Max(1, (_baseMultiplier + _multiplierSum) * _multiplierFactor);
        /// <summary>
        /// How much more the Judge's phase makes his rolls worth, in percent of <see cref="Multiplier"/> (+20 turns ×10 into
        /// ×12). Always 0 on a roll that is not his. It is applied last, so a Guardia still takes half of the strike.
        /// </summary>
        public int MultiplierPercent => _multiplierPercent;
        /// <summary>The multiplier in force as the player reads it, percentage included ("10", "12", "12,5").</summary>
        public string MultiplierText
            => (Multiplier * (100 + _multiplierPercent) / 100m).ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
        /// <summary>What the faces alone come to with the multiplier in force: no bonuses and no minimum (the dice tray, DAI-33).</summary>
        public int FaceResult => WithPercent(FaceTotal * Multiplier);
        public int Minimum => _minimum;
        public string MinimumLabel => _minimumLabel;
        public bool IsResolved { get; private set; }
        public int Revision { get; private set; }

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

        /// <summary>(faces + bonuses) × multiplier, plus the percentage of the Judge's phase on his rolls; never below zero.</summary>
        public int Total => ProjectTotal();

        public DiceRoll(DiceSpec spec)
        {
            Spec = spec;
            _faces = new int[spec.Count];
        }

        /// <summary>
        /// The total this roll would have with one more modifier and one more factor, without changing it: what an item's
        /// confirmation shows before it is used. The roll's own rule, so no view multiplies on its own.
        /// </summary>
        public int ProjectTotal(int extraModifier = 0, int extraFactor = 1)
            => ProjectTotal(extraModifier, 0, 0, extraFactor);

        /// <summary>
        /// The one formula every projection goes through (DAI-37): what this roll would total with one more modifier, one
        /// more minimum (the subtotal never goes below the larger of the two minimums), one more sum on the multiplier and
        /// one more factor, without changing it. <see cref="Total"/>, <see cref="TotalWithMultiplierSum"/> and the
        /// Judge's pending hit (its preview and its real resolution) all read it, so they cannot drift.
        /// </summary>
        public int ProjectTotal(int extraModifier, int extraMinimum, int extraMultiplierSum, int extraFactor = 1)
        {
            int adjusted = Mathf.Max(Mathf.Max(_minimum, extraMinimum), Subtotal + extraModifier);
            int multiplier = Mathf.Max(1, (_baseMultiplier + _multiplierSum + extraMultiplierSum) * _multiplierFactor * Mathf.Max(1, extraFactor));
            return Mathf.Max(0, WithPercent(adjusted * multiplier));
        }

        /// <summary>Adds the percentage of the Judge's phase to a result and rounds it to a whole number, halves up.</summary>
        private int WithPercent(int value) => (value * (100 + _multiplierPercent) + 50) / 100;

        /// <summary>
        /// What this roll would total with an extra sum on its multiplier, without changing it: the Judge's one roll is
        /// shared by several heroes, and a Guardia only changes its own hero's part. Never below ×1.
        /// </summary>
        public int TotalWithMultiplierSum(int extraSum)
            => ProjectTotal(0, 0, extraSum);

        /// <summary>The multiplier this roll would have with an extra sum on it, never below ×1.</summary>
        public int MultiplierWithSum(int extraSum)
            => Mathf.Max(1, (_baseMultiplier + _multiplierSum + extraSum) * _multiplierFactor);

        /// <summary>Sets what the roll's multiplier starts at. The session does it once, to every roll it creates, from the catalog.</summary>
        internal void SetBaseMultiplier(int baseMultiplier)
        {
            _baseMultiplier = Mathf.Max(1, baseMultiplier);
        }

        /// <summary>The percentage the Judge's phase adds to this roll of his (see <see cref="MultiplierPercent"/>).</summary>
        internal void SetMultiplierPercent(int percent)
        {
            _multiplierPercent = Mathf.Max(0, percent);
        }

        public void Roll(IRandomSource random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            BeginPhysicalRoll();
            for (int i = 0; i < _faces.Length; i++)
                _faces[i] = random.NextInclusive(1, Spec.Sides);
            IsResolved = true;
        }

        // A new attempt invalidates earlier callbacks but preserves every item modifier.
        internal void BeginPhysicalRoll()
        {
            Revision++;
            IsResolved = false;
            Array.Clear(_faces, 0, _faces.Length);
        }

        internal bool TrySetPhysicalFaces(int revision, IReadOnlyList<int> faces)
        {
            if (IsResolved || revision != Revision || faces == null || faces.Count != _faces.Length)
                return false;
            for (int i = 0; i < faces.Count; i++)
                if (faces[i] < 1 || faces[i] > Spec.Sides) return false;
            for (int i = 0; i < faces.Count; i++) _faces[i] = faces[i];
            IsResolved = true;
            return true;
        }

        public void AddModifier(string label, int value)
        {
            _modifiers.Add(new RollModifier(label, value));
        }

        /// <summary>A factor of the multiplier (the Sello del oscuro doubles it: ×10 becomes ×20). Factors below 1 do nothing.</summary>
        public void Multiply(int multiplier, string label = null)
        {
            int applied = Mathf.Max(1, multiplier);
            _multiplierFactor *= applied;
            if (applied > 1 && !string.IsNullOrWhiteSpace(label))
                _multiplierLabels.Add($"{label} ×{applied}");
        }

        /// <summary>A sum on the multiplier, applied before the factors (+5 on ×10 makes ×15). Can be negative; the result never goes below ×1.</summary>
        public void AddMultiplier(int amount, string label = null)
        {
            _multiplierSum += amount;
            if (amount != 0 && !string.IsNullOrWhiteSpace(label))
                _multiplierLabels.Add($"{label} {(amount > 0 ? "+" : "−")}{Mathf.Abs(amount)}");
        }

        public void SetMinimum(int minimum, string label = null)
        {
            int applied = Mathf.Max(_minimum, Mathf.Max(0, minimum));
            if (applied != _minimum && !string.IsNullOrWhiteSpace(label)) _minimumLabel = label;
            _minimum = applied;
        }

        public string Describe()
        {
            if (!IsResolved) return $"{Spec.Notation} (dados en movimiento)";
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
            builder.Append(" x").Append(MultiplierText);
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
        /// <summary>Base health shown as the denominator; overhealing does not increase it.</summary>
        public int MaxHealth { get; }
        public int Health { get; private set; }
        public int Shield { get; private set; }
        public bool IsAlive => Health > 0;
        /// <summary>Persists until a lethal hit consumes it, including across turns and rounds.</summary>
        public bool HasDeathWard { get; private set; }
        /// <summary>The health the ward leaves a hero with when it saves them (Fragmento de luz: 10 PV, from the catalog).</summary>
        public int DeathWardHealth { get; private set; }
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
            // Excess health persists until damage consumes it, including across turns and rounds.
            Health = Mathf.Max(0, health);
        }

        internal void SetShield(int shield)
        {
            Shield = Mathf.Max(0, shield);
        }

        internal void AddShield(int amount)
        {
            Shield = Mathf.Max(0, Shield + amount);
        }

        internal void GrantDeathWard(int healthOnSave)
        {
            HasDeathWard = true;
            DeathWardHealth = Mathf.Max(1, healthOnSave);
        }

        internal bool TryConsumeDeathWard(out int healthOnSave)
        {
            healthOnSave = DeathWardHealth;
            if (!HasDeathWard) return false;
            HasDeathWard = false;
            IsDamageImmune = true;
            return true;
        }

        internal void ClearTurnImmunity()
        {
            // Only immunity expires at a turn boundary. An unused ward must still protect
            // against the boss after the hero that granted it finishes their turn.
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
        /// <summary>Pending sum on the multiplier of the next attack or ability roll (Furia, +5 each).</summary>
        public int NextRollMultiplier { get; private set; }
        /// <summary>Pending reduction on the multiplier of the next Judge strike against this hero (Guardia, 5 each); kept as a positive number.</summary>
        public int IncomingBossReduction { get; private set; }
        public int BonusMoves { get; private set; }
        /// <summary>Main actions this hero still has on top of its own this turn ("Turno extra"); they expire when the turn ends.</summary>
        public int ExtraActions { get; private set; }
        public bool HasMovedThisTurn { get; private set; }
        /// <summary>Bound by the boss: cannot change slot until its charged strike lands (or the hero falls).</summary>
        public bool IsChained { get; private set; }
        public bool CanMoveThisTurn => !IsChained && (!HasMovedThisTurn || BonusMoves > 0);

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

        internal void AddNextRollMultiplier(int amount)
        {
            NextRollMultiplier += amount;
        }

        internal int ConsumeNextRollMultiplier()
        {
            int value = NextRollMultiplier;
            NextRollMultiplier = 0;
            return value;
        }

        internal void AddIncomingBossReduction(int amount)
        {
            IncomingBossReduction += amount;
        }

        internal int ConsumeIncomingBossReduction()
        {
            int value = IncomingBossReduction;
            IncomingBossReduction = 0;
            return value;
        }

        internal void AddBonusMove()
        {
            BonusMoves++;
        }

        internal void AddExtraAction()
        {
            ExtraActions++;
        }

        internal bool ConsumeExtraAction()
        {
            if (ExtraActions <= 0) return false;
            ExtraActions--;
            return true;
        }

        internal void ClearExtraActions()
        {
            ExtraActions = 0;
        }

        /// <summary>One turn's worth of recharge, as when a turn begins.</summary>
        internal void AdvanceAbilityRecharge()
        {
            if (AbilityCooldownRemaining > 0) AbilityCooldownRemaining--;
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

        internal void Chain()
        {
            IsChained = true;
        }

        internal bool ReleaseChain()
        {
            if (!IsChained) return false;
            IsChained = false;
            return true;
        }
    }

    public sealed class BossCombatantState : CombatantState
    {
        public BossDefinition Definition { get; }
        /// <summary>Dice of every attack in the current phase (base 2d8, later phases 3d8).</summary>
        public DiceSpec AttackDice { get; private set; }
        public int AttackBonus { get; private set; }
        /// <summary>
        /// How much more all his rolls are worth now, in percent (0 in the base phase). Set by the phases and the events by
        /// health he has reached; it never goes down.
        /// </summary>
        public int MultiplierPercent { get; private set; }
        /// <summary>How many sinners the boss chains before its charged strike in the current phase.</summary>
        public int ChainTargets { get; private set; }
        public int PhaseIndex { get; private set; } = -1;
        /// <summary>Boss turns begun so far.</summary>
        public int TurnsTaken { get; private set; }
        public int ChargedStrikeInterval => Definition.ChargedStrikeInterval;
        /// <summary>This turn opens with the charged strike on whoever is chained.</summary>
        public bool IsStrikeTurn => CycleTurns > 0 && CycleTurns % ChargedStrikeInterval == 0;
        /// <summary>This turn closes by chaining the victims of the next turn's strike.</summary>
        public bool IsChainTurn => (CycleTurns + 1) % ChargedStrikeInterval == 0;
        /// <summary>Boss turns until the next charged strike lands (0 = this turn).</summary>
        public int TurnsUntilStrike => (ChargedStrikeInterval - CycleTurns % ChargedStrikeInterval) % ChargedStrikeInterval;

        // DAI-45: the turn the charged-strike cycle counts from. It is 0 (the start of combat) until a phase that chains on
        // entry restarts the cycle; it never makes CycleTurns negative.
        private int _cycleStart;

        /// <summary>The boss turns the charged-strike cycle counts: those begun since it last restarted.</summary>
        private int CycleTurns => TurnsTaken - _cycleStart;

        public BossCombatantState(BossDefinition definition)
            : base(definition?.Id, definition?.DisplayName, definition?.MaxHealth ?? 1)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            AttackDice = definition.BasicAttackDice;
            ChainTargets = definition.ChainTargets;
        }

        internal void BeginTurn()
        {
            TurnsTaken++;
        }

        /// <summary>
        /// DAI-45: restarts the charged-strike cycle so that the boss's next turn is a strike turn, as if the turn that
        /// already began (or the hero turns running now) had been its chain turn. The cycle then runs on from that strike.
        /// </summary>
        internal void ForceStrikeNextTurn()
        {
            _cycleStart = TurnsTaken + 1 - ChargedStrikeInterval;
        }

        internal bool ApplyPhase(int phaseIndex, BossPhaseDefinition phase)
        {
            if (phaseIndex <= PhaseIndex || phase == null) return false;
            PhaseIndex = phaseIndex;
            AttackDice = phase.AttackDice;
            AttackBonus = phase.AttackBonus;
            ChainTargets = phase.ChainTargets;
            RaiseMultiplierPercent(phase.MultiplierPercent);
            return true;
        }

        /// <summary>From now on his rolls are worth at least this much more: the highest percentage reached is the one in force.</summary>
        internal void RaiseMultiplierPercent(int percent)
        {
            MultiplierPercent = Mathf.Max(MultiplierPercent, percent);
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
        /// <summary>The target's health once the hit has landed (DAI-37: what a preview reads, and what <see cref="DamageResolver.Apply"/> writes).</summary>
        public int HealthAfter { get; }
        /// <summary>The target's shield once the hit has landed.</summary>
        public int ShieldAfter { get; }

        public DamageResult(
            int requested,
            int absorbed,
            int healthLost,
            bool preventedByImmunity,
            bool deathPrevented,
            bool died,
            int healthAfter = 0,
            int shieldAfter = 0)
        {
            Requested = requested;
            Absorbed = absorbed;
            HealthLost = healthLost;
            PreventedByImmunity = preventedByImmunity;
            DeathPrevented = deathPrevented;
            Died = died;
            HealthAfter = healthAfter;
            ShieldAfter = shieldAfter;
        }
    }

    internal static class DamageResolver
    {
        /// <summary>
        /// What a hit does to a combatant in the given state, without touching anything: the one computation behind both
        /// <see cref="Apply"/> and every preview (DAI-37), so they cannot drift. The ward and its health are arguments, not
        /// read from a target, so a preview can ask what a ward that has not been granted yet would do.
        /// </summary>
        public static DamageResult Evaluate(
            int health, int shield, bool immune, bool hasDeathWard, int deathWardHealth, int amount, DamageType type)
        {
            if (health <= 0 || amount <= 0)
                return new DamageResult(Mathf.Max(0, amount), 0, 0, false, false, false, health, shield);

            if (immune)
                return new DamageResult(amount, 0, 0, true, false, false, health, shield);

            int absorbed = type == DamageType.True ? 0 : Mathf.Min(shield, amount);
            int nextHealth = health - (amount - absorbed);
            bool deathPrevented = false;

            if (nextHealth <= 0 && hasDeathWard)
            {
                nextHealth = deathWardHealth;
                deathPrevented = true;
            }

            nextHealth = Mathf.Max(0, nextHealth);
            return new DamageResult(
                amount,
                absorbed,
                // A ward can leave a hero with more health than the blow found (Fragmento de luz: 10 PV): that is no loss.
                Mathf.Max(0, health - nextHealth),
                false,
                deathPrevented,
                nextHealth <= 0,
                nextHealth,
                shield - absorbed);
        }

        /// <summary>What a hit would do to <paramref name="target"/> as it is now; the target is not changed (no shield spent, no ward consumed).</summary>
        public static DamageResult Preview(CombatantState target, int amount, DamageType type)
            => Evaluate(target.Health, target.Shield, target.IsDamageImmune, target.HasDeathWard, target.DeathWardHealth, amount, type);

        public static DamageResult Apply(CombatantState target, int amount, DamageType type)
        {
            if (target == null) return new DamageResult(Mathf.Max(0, amount), 0, 0, false, false, false);

            DamageResult result = Preview(target, amount, type);
            if (!target.IsAlive || amount <= 0 || result.PreventedByImmunity) return result;

            if (result.Absorbed > 0) target.SetShield(result.ShieldAfter);
            if (result.DeathPrevented) target.TryConsumeDeathWard(out _);
            target.SetHealth(result.HealthAfter);
            return result;
        }

        public static int Heal(CombatantState target, int amount)
        {
            if (target == null || !target.IsAlive || amount <= 0) return 0;
            int previous = target.Health;
            // Saturate the integer representation so accumulated healing cannot wrap into death.
            target.SetHealth((int)Math.Min(int.MaxValue, (long)target.Health + amount));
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
        /// <summary>Lists every slot a card could stand on, for the Judge's ground strike (DAI-27).</summary>
        void FillQuakeSlots(List<QuakeSlot> results);
        /// <summary>
        /// Moves all these heroes at once: every card is lifted before any is placed, so one may land where
        /// another stood. Only the board's bookkeeping changes; moving the card in 3D is the presentation's job.
        /// False (and nothing moves) when a move is invalid.
        /// </summary>
        bool Relocate(IReadOnlyList<HeroRelocation> moves);
        /// <summary>
        /// Breaks these slots of the last <see cref="FillQuakeSlots"/> until the end of the combat (DAI-28): nobody stands or
        /// lands on them again, and one that held an effect loses it without anybody receiving it. Only the board's
        /// bookkeeping changes; the gavel and the broken tile are the presentation's job. Returns how many broke.
        /// </summary>
        int BreakSlots(IReadOnlyList<int> slotIds);
    }
}
