using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    // DAI-37 (story-005-dai-37-salvacion-ante-golpe-letal): the reaction to the Judge's hit. A hit that is rolled but has not
    // landed yet can be improved with items from the hand. The domain computes what the hit would do to each hero, which
    // items would improve it and what each one would change; the view only shows it and hands back the player's decision.
    // The reaction is a sub-state inside CombatPhase.BossTurn (never a phase of its own): see CombatSession.Reaction.

    /// <summary>
    /// What an item does to a Judge's hit that has not landed yet. It is data: the projection of the hit folds it in
    /// (<see cref="BossHitProjection"/>) and the real use applies it (<c>CombatSession.ApplyReactionItem</c>), so what the player is
    /// shown and what happens cannot disagree. The roll part (<see cref="RollModifier"/>, <see cref="RollMinimum"/>) changes
    /// the Judge's one roll and so reaches every hero the hit lands on; the hero part (<see cref="HealAfterImpact"/>,
    /// <see cref="WardHealth"/>) goes only to the hero who receives the item, and only items that need a hero have one.
    /// </summary>
    internal readonly struct BossHitEffect
    {
        /// <summary>The label the roll modifier carries ("Veneno", "Un paso atrás").</summary>
        public string Label { get; }
        /// <summary>Added to the roll's subtotal, before the multiplier (Una pizca de veneno: -5).</summary>
        public int RollModifier { get; }
        /// <summary>The least the roll's subtotal can be (0 changes nothing: a roll never goes below zero).</summary>
        public int RollMinimum { get; }
        /// <summary>PV the receiving hero gets back once the hit has landed, if he is still alive (Un paso atrás).</summary>
        public int HealAfterImpact { get; }
        /// <summary>PV a lethal hit leaves the receiving hero with; 0 means no ward (Fragmento de luz).</summary>
        public int WardHealth { get; }
        /// <summary>True when the item changes the Judge's roll.</summary>
        public bool ChangesRoll => RollModifier != 0 || RollMinimum > 0;

        public BossHitEffect(string label = null, int rollModifier = 0, int rollMinimum = 0, int healAfterImpact = 0, int wardHealth = 0)
        {
            Label = label;
            RollModifier = rollModifier;
            RollMinimum = Mathf.Max(0, rollMinimum);
            HealAfterImpact = Mathf.Max(0, healAfterImpact);
            WardHealth = Mathf.Max(0, wardHealth);
        }
    }

    /// <summary>An item of the hand that can be used on a hit about to land, with what it would do to it.</summary>
    internal readonly struct ReactionItem
    {
        public CombatItemKind Kind { get; }
        /// <summary>How many times it can still be used.</summary>
        public int Uses { get; }
        /// <summary>It goes to one hero, who receives its hero part.</summary>
        public bool NeedsHero { get; }
        public BossHitEffect Effect { get; }

        public ReactionItem(CombatItemKind kind, int uses, bool needsHero, BossHitEffect effect)
        {
            Kind = kind;
            Uses = uses;
            NeedsHero = needsHero;
            Effect = effect;
        }
    }

    /// <summary>
    /// What the Judge's pending hit does (or would do) to one hero. Read-only: building one never changes the hero, the roll
    /// or the inventory. The numbers are the ones the real resolution produces: the roll and the hero's own Guardia, shield,
    /// death ward and immunity go through the same code as <c>ResolvePendingBossAction</c>.
    /// </summary>
    public readonly struct BossHitPreview
    {
        /// <summary>The hero the hit lands on; null only in a default (empty) preview.</summary>
        public HeroCombatantState Hero { get; }
        /// <summary>The damage he takes from the roll, after his own Guardia; 0 if he is immune.</summary>
        public int Damage { get; }
        /// <summary>How much of that damage his shield absorbs.</summary>
        public int Absorbed { get; }
        /// <summary>The PV he loses (0 when the shield absorbs it all, he is immune, or a ward leaves him with more).</summary>
        public int HealthLost { get; }
        /// <summary>His PV right after the impact, before the heal that follows it (0 if he falls).</summary>
        public int HealthAfter { get; }
        /// <summary>The hit would kill him.</summary>
        public bool Falls { get; }
        /// <summary>A lethal hit would trigger his death ward: <see cref="HealthAfter"/> is the PV the ward leaves him with.</summary>
        public bool SavedByWard { get; }
        /// <summary>He is immune for the rest of the turn: the hit does nothing to him.</summary>
        public bool Immune { get; }
        /// <summary>The heal queued for after the impact (it only lands if he is still alive).</summary>
        public int HealAfterImpact { get; }
        /// <summary>His PV once everything has landed: 0 if he falls, else <see cref="HealthAfter"/> plus the heal.</summary>
        public int FinalHealth { get; }

        internal BossHitPreview(
            HeroCombatantState hero, int damage, int absorbed, int healthLost, int healthAfter,
            bool falls, bool savedByWard, bool immune, int healAfterImpact, int finalHealth)
        {
            Hero = hero;
            Damage = damage;
            Absorbed = absorbed;
            HealthLost = healthLost;
            HealthAfter = healthAfter;
            Falls = falls;
            SavedByWard = savedByWard;
            Immune = immune;
            HealAfterImpact = healAfterImpact;
            FinalHealth = finalHealth;
        }
    }

    /// <summary>
    /// The one place a pending Judge hit is projected onto a hero. <see cref="Project"/> reads the roll as it is now plus effects
    /// not yet applied, and sends the damage through <see cref="DamageResolver.Evaluate"/> (the computation
    /// <see cref="DamageResolver.Apply"/> also runs), so the preview and the real hit cannot drift. Nothing is changed:
    /// the hero's Guardia is read, never consumed.
    /// </summary>
    internal static class BossHitProjection
    {
        /// <summary>
        /// The hit on <paramref name="hero"/>. The extras are what items not used yet would add: a roll modifier and minimum
        /// (shared by every hero), a heal after the impact and a death ward (his alone).
        /// </summary>
        public static BossHitPreview Project(
            PendingBossAction pending, HeroCombatantState hero,
            int rollModifier = 0, int rollMinimum = 0, int extraHeal = 0, int wardHealth = 0)
        {
            // A Guardia only changes this hero's part of the strike; an immune hero takes nothing and keeps it.
            int reduction = hero.IsDamageImmune ? 0 : hero.IncomingBossReduction;
            int damage = pending.Roll.ProjectTotal(rollModifier, rollMinimum, -reduction);

            bool hasWard = hero.HasDeathWard;
            int wardPv = hero.DeathWardHealth;
            if (wardHealth > 0)
            {
                hasWard = true;
                wardPv = wardHealth;
            }

            DamageResult result = DamageResolver.Evaluate(
                hero.Health, hero.Shield, hero.IsDamageImmune, hasWard, wardPv, damage, DamageType.Normal);
            int heal = pending.GetHealAfterImpact(hero) + extraHeal;
            int finalHealth = result.Died ? 0 : result.HealthAfter + heal;
            return new BossHitPreview(
                hero, hero.IsDamageImmune ? 0 : damage, result.Absorbed, result.HealthLost, result.HealthAfter,
                result.Died, result.DeathPrevented, hero.IsDamageImmune, heal, finalHealth);
        }

        /// <summary>Fills <paramref name="into"/> with the hit on every living target of the pending action, in target order.</summary>
        public static void Fill(PendingBossAction pending, List<BossHitPreview> into)
        {
            into.Clear();
            if (pending == null || pending.Roll == null) return;
            for (int i = 0; i < pending.Targets.Count; i++)
            {
                if (pending.Targets[i].IsAlive) into.Add(Project(pending, pending.Targets[i]));
            }
        }
    }

    /// <summary>
    /// One item of the hand in a reaction: whether it improves the hit now and what the hit would look like if it were used.
    /// A snapshot: the reaction rebuilds its options after every change, so read them again when
    /// <see cref="BossReaction.Revision"/> changes.
    /// </summary>
    public sealed class BossReactionOption
    {
        private readonly List<BossHitPreview> _ifUsed;

        public CombatItemKind Kind { get; }
        /// <summary>Some hurt hero ends up with strictly more PV with this item than without it (alone or with the rest of the hand).</summary>
        public bool Helps { get; }
        /// <summary>In a reaction the item goes to one hero, who receives its heal or ward.</summary>
        public bool NeedsHero { get; }
        /// <summary>The hurt heroes it helps: who can receive it when it needs a hero; for the rest, who benefits.</summary>
        public IReadOnlyList<HeroCombatantState> Candidates { get; }
        /// <summary>The hero it goes to without choosing: the only one who can receive it. Null when it needs none or several can.</summary>
        public HeroCombatantState OnlyRecipient => NeedsHero && Candidates.Count == 1 ? Candidates[0] : null;
        /// <summary>The hit on every hero hit, in the order of <see cref="BossReaction.Hits"/>, if the item were used now (on him when it needs a hero).</summary>
        public IReadOnlyList<BossHitPreview> IfUsed => _ifUsed;

        internal BossReactionOption(
            CombatItemKind kind, bool helps, bool needsHero,
            List<HeroCombatantState> candidates, List<BossHitPreview> ifUsed)
        {
            Kind = kind;
            Helps = helps;
            NeedsHero = needsHero;
            Candidates = candidates;
            _ifUsed = ifUsed;
        }

        /// <summary>The hit on <paramref name="hero"/> if this item were used now (on him when it needs a hero); a default preview (null Hero) when the hit does not land on him.</summary>
        public BossHitPreview PreviewFor(HeroCombatantState hero)
        {
            for (int i = 0; i < _ifUsed.Count; i++)
            {
                if (_ifUsed[i].Hero == hero) return _ifUsed[i];
            }

            return default;
        }
    }

    /// <summary>
    /// The reaction to a Judge's hit that is rolled but has not landed: a sub-state of <see cref="CombatPhase.BossTurn"/> that
    /// lets the player use items from the hand on the pending hit before it lands, or accept it. Created by
    /// <see cref="CombatSession.TryOpenBossReaction"/> and exposed as <see cref="CombatSession.Reaction"/> (null when closed).
    /// Everything a view shows is here, already computed: it never calculates damage on its own.
    /// </summary>
    public sealed class BossReaction
    {
        private readonly List<BossHitPreview> _hits = new List<BossHitPreview>(3);
        private readonly List<BossReactionOption> _options = new List<BossReactionOption>(8);
        private readonly List<CombatItemKind> _used = new List<CombatItemKind>(4);

        /// <summary>The Judge's action this reaction belongs to.</summary>
        public PendingBossAction Pending { get; }
        /// <summary>The hit as it stands now on every living target, in target order. Rebuilt after every change.</summary>
        public IReadOnlyList<BossHitPreview> Hits => _hits;
        /// <summary>One option per item of the hand that reacts to a hit (even the ones that no longer help), in hand order.</summary>
        public IReadOnlyList<BossReactionOption> Options => _options;
        /// <summary>The items already used in this reaction, one entry per use, in order.</summary>
        public IReadOnlyList<CombatItemKind> Used => _used;
        /// <summary>The item that waits for the player to choose a hero (several can receive it); null when none does.</summary>
        public CombatItemKind? AwaitingHeroFor { get; internal set; }
        /// <summary>The item that waits for the player's yes, with the window that says what it will do; null when none does.</summary>
        public CombatItemKind? AwaitingConfirmationFor { get; internal set; }
        /// <summary>The item in use and not spent yet: it waits for its hero or for the player's yes, never for both. Null when none is.</summary>
        public CombatItemKind? ItemInUse => AwaitingHeroFor ?? AwaitingConfirmationFor;
        /// <summary>At least one item of the hand still improves the hit.</summary>
        public bool AnyItemHelps { get; private set; }
        /// <summary>Bumped on every change (an item put in use, cancelled or spent): views compare it to know when to redraw.</summary>
        public int Revision { get; private set; }
        /// <summary>False once the reaction was accepted or its action went away; a view holding an old reference can tell.</summary>
        public bool IsOpen { get; private set; } = true;

        /// <summary>The heroes that can receive the item awaiting a choice (empty when none awaits).</summary>
        public IReadOnlyList<HeroCombatantState> AwaitingHeroCandidates
        {
            get
            {
                BossReactionOption option = AwaitingHeroFor.HasValue ? GetOption(AwaitingHeroFor.Value) : null;
                return option != null ? option.Candidates : Array.Empty<HeroCombatantState>();
            }
        }

        internal BossReaction(PendingBossAction pending)
        {
            Pending = pending;
        }

        /// <summary>The option for an item of the hand, or null when that item does not react to a hit or is not in the hand.</summary>
        public BossReactionOption GetOption(CombatItemKind kind)
        {
            for (int i = 0; i < _options.Count; i++)
            {
                if (_options[i].Kind == kind) return _options[i];
            }

            return null;
        }

        /// <summary>The hit as it stands now on <paramref name="hero"/>; a default preview (null Hero) when the hit does not land on him.</summary>
        public BossHitPreview HitOn(HeroCombatantState hero)
        {
            for (int i = 0; i < _hits.Count; i++)
            {
                if (_hits[i].Hero == hero) return _hits[i];
            }

            return default;
        }

        /// <summary>
        /// Who uses an item that goes to <paramref name="recipient"/> (null: to nobody in particular): him or, if not, the only
        /// hero hit. Null with several heroes hit and an item that goes to none (Una pizca de veneno).
        /// </summary>
        public HeroCombatantState UserOf(HeroCombatantState recipient)
            => recipient ?? (_hits.Count == 1 ? _hits[0].Hero : null);

        internal void RecordUse(CombatItemKind kind) => _used.Add(kind);

        /// <summary>No item is in use any more: what it was waiting for no longer matters.</summary>
        internal void ReleaseItem()
        {
            AwaitingHeroFor = null;
            AwaitingConfirmationFor = null;
        }

        /// <summary>Marks a change that rebuilt nothing (an item put in use or cancelled).</summary>
        internal void Touch() => Revision++;

        internal void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ReleaseItem();
            Revision++;
        }

        /// <summary>
        /// Recomputes the hit on every hero and every option from the real state of the roll, the heroes and the hand.
        /// <paramref name="hand"/> lists the items of the hand that react to a hit, each with its uses left.
        /// </summary>
        internal void Refresh(IReadOnlyList<ReactionItem> hand)
        {
            BossHitProjection.Fill(Pending, _hits);

            _options.Clear();
            AnyItemHelps = false;
            var take = new int[hand.Count];
            for (int x = 0; x < hand.Count; x++)
            {
                ReactionItem item = hand[x];
                var candidates = new List<HeroCombatantState>(_hits.Count);
                var ifUsed = new List<BossHitPreview>(_hits.Count);
                for (int h = 0; h < _hits.Count; h++)
                {
                    HeroCombatantState hero = _hits[h].Hero;
                    // Only a hero the hit actually hurts counts: no PV lost now (immune, or the shield takes it all) means he
                    // never opens the reaction and cannot receive an item. Shield is not an improvement.
                    if (_hits[h].HealthLost > 0 && HelpsHero(hand, x, hero, take)) candidates.Add(hero);
                    ifUsed.Add(BossHitProjection.Project(
                        Pending, hero, item.Effect.RollModifier, item.Effect.RollMinimum,
                        item.NeedsHero ? item.Effect.HealAfterImpact : 0,
                        item.NeedsHero ? item.Effect.WardHealth : 0));
                }

                bool helps = candidates.Count > 0;
                _options.Add(new BossReactionOption(item.Kind, helps, item.NeedsHero, candidates, ifUsed));
                AnyItemHelps |= helps;
            }

            Revision++;
        }

        /// <summary>
        /// "Item <paramref name="x"/> helps <paramref name="hero"/>": there is a way to use the rest of the hand (any number of the
        /// uses left, none included) after which using X as well leaves him with strictly more PV than without it, every
        /// item that needs a hero going to him. Every combination is tried, not only the full one: a smaller hit can leave a
        /// warded hero with less PV than a lethal one (5 PV with a ward of 10).
        /// </summary>
        private bool HelpsHero(IReadOnlyList<ReactionItem> hand, int x, HeroCombatantState hero, int[] take)
        {
            Array.Clear(take, 0, take.Length);
            while (true)
            {
                if (FinalHealthWith(hand, take, x, hero) > FinalHealthWith(hand, take, -1, hero)) return true;

                // Next combination of uses (an odometer: each item can be taken up to its uses, one less for X itself).
                int digit = 0;
                while (digit < take.Length && take[digit] >= hand[digit].Uses - (digit == x ? 1 : 0))
                {
                    take[digit] = 0;
                    digit++;
                }

                if (digit == take.Length) return false;
                take[digit]++;
            }
        }

        /// <summary>His final PV with the uses in <paramref name="take"/>, plus one more use of the item at <paramref name="extra"/> (-1 for none), all aimed at him.</summary>
        private int FinalHealthWith(IReadOnlyList<ReactionItem> hand, int[] take, int extra, HeroCombatantState hero)
        {
            int modifier = 0;
            int minimum = 0;
            int heal = 0;
            int ward = 0;
            for (int i = 0; i < hand.Count; i++)
            {
                int uses = take[i] + (i == extra ? 1 : 0);
                if (uses == 0) continue;
                BossHitEffect effect = hand[i].Effect;
                modifier += effect.RollModifier * uses;
                minimum = Mathf.Max(minimum, effect.RollMinimum);
                if (!hand[i].NeedsHero) continue;
                heal += effect.HealAfterImpact * uses;
                if (effect.WardHealth > 0) ward = effect.WardHealth;
            }

            return BossHitProjection.Project(Pending, hero, modifier, minimum, heal, ward).FinalHealth;
        }
    }
}
