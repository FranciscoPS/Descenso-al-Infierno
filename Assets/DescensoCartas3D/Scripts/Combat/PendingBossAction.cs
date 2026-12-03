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
        ChargedStrike,
        /// <summary>Free step on entering a phase that strikes the ground: every living card flies to a new slot; no dice, no damage (DAI-27).</summary>
        Quake,
        /// <summary>Free step of an event by health: empty slots burn and stay broken until the end; no dice, no damage (DAI-28).</summary>
        Burn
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
        /// <summary>For <see cref="BossActionKind.Quake"/>: where each card lands, decided when the action is prepared.</summary>
        public IReadOnlyList<HeroRelocation> Relocations { get; }
        /// <summary>For <see cref="BossActionKind.Burn"/>: the <see cref="QuakeSlot.Id"/> of the slots that burn, decided when the action is prepared.</summary>
        public IReadOnlyList<int> BurnedSlots { get; }

        internal int PoisonModifier { get; }

        // DAI-37: the heals that land after the impact, queued by items used in the reaction (Un paso atrás), one entry per
        // hero. They live here, not in the reaction: the reaction closes when the player accepts, the heals wait for the hit.
        private readonly List<KeyValuePair<HeroCombatantState, int>> _healsAfterImpact =
            new List<KeyValuePair<HeroCombatantState, int>>(3);

        /// <summary>DAI-37: the player accepted the hit in the reaction. The reaction never reopens for this action.</summary>
        internal bool ReactionAccepted { get; set; }

        /// <summary>DAI-37: the PV each hero gets back after the impact if he is still alive, in the order they were queued.</summary>
        internal IReadOnlyList<KeyValuePair<HeroCombatantState, int>> HealsAfterImpact => _healsAfterImpact;

        /// <summary>DAI-37: queues a heal for <paramref name="hero"/> that lands after the impact; several add up.</summary>
        internal void AddHealAfterImpact(HeroCombatantState hero, int amount)
        {
            if (hero == null || amount <= 0) return;
            for (int i = 0; i < _healsAfterImpact.Count; i++)
            {
                if (_healsAfterImpact[i].Key != hero) continue;
                _healsAfterImpact[i] = new KeyValuePair<HeroCombatantState, int>(hero, _healsAfterImpact[i].Value + amount);
                return;
            }

            _healsAfterImpact.Add(new KeyValuePair<HeroCombatantState, int>(hero, amount));
        }

        /// <summary>DAI-37: the heal queued for <paramref name="hero"/> after the impact (0 when none).</summary>
        internal int GetHealAfterImpact(HeroCombatantState hero)
        {
            for (int i = 0; i < _healsAfterImpact.Count; i++)
            {
                if (_healsAfterImpact[i].Key == hero) return _healsAfterImpact[i].Value;
            }

            return 0;
        }

        internal PendingBossAction(BossCombatantState actor, BossActionKind kind, HeroCombatantState[] targets,
            DiceRoll roll, string purpose, int actionNumber, int poisonModifier, HeroRelocation[] relocations = null,
            int[] burnedSlots = null)
        {
            Actor = actor;
            Kind = kind;
            Targets = Array.AsReadOnly((HeroCombatantState[])targets.Clone());
            Roll = roll;
            Purpose = purpose;
            ActionNumber = actionNumber;
            PoisonModifier = poisonModifier;
            Relocations = relocations != null ? Array.AsReadOnly(relocations) : Array.Empty<HeroRelocation>();
            BurnedSlots = burnedSlots != null ? Array.AsReadOnly(burnedSlots) : Array.Empty<int>();
        }
    }
}
