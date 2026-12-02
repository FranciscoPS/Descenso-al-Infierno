#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using UnityEngine;

// Compiled only in the isolated validation project, with access to the runtime domain.
public static class OverhealValidation
{
    public static HeroCombatantState Hero(string id, int index = 0, AbilityDefinition ability = null)
        => new HeroCombatantState(new HeroDefinition(id, id, id, "Prueba", 12, 3 - index,
            new DiceSpec(1, 6), ability, Color.white), index);

    public static void Run()
    {
        HeroCombatantState hero = Hero("Sobrecuración");
        Require(DamageResolver.Heal(hero, 18) == 18 && hero.Health == 30 && hero.MaxHealth == 12, "12/12 +18 = 30/12");
        Require(DamageResolver.Heal(hero, 8) == 8 && hero.Health == 38, "Repeated healing must accumulate");
        DamageResolver.AddShield(hero, 5);
        Require(DamageResolver.Apply(hero, 3, DamageType.Normal).HealthLost == 0 && hero.Health == 38 && hero.Shield == 2,
            "Absorbed damage must not discard excess health");
        Require(DamageResolver.Apply(hero, 8, DamageType.True).HealthLost == 8 && hero.Health == 30 && hero.Shield == 2,
            "True damage must consume real health, leaving shield intact");
        Require(DamageResolver.Apply(hero, 20, DamageType.Normal).HealthLost == 18 && hero.Health == 12 && hero.Shield == 0,
            "Damage must cross back through the base maximum correctly");
        DamageResolver.Apply(hero, 7, DamageType.Normal);
        Require(DamageResolver.Heal(hero, 2) == 2 && hero.Health == 7, "Healing below maximum");
        Require(DamageResolver.Heal(hero, 0) == 0 && DamageResolver.Heal(hero, -1) == 0 && hero.Health == 7,
            "Non-positive healing must be a no-op");
        DamageResolver.Apply(hero, 100, DamageType.Normal);
        Require(!hero.IsAlive && hero.Health == 0 && DamageResolver.Heal(hero, 99) == 0 && hero.Health == 0,
            "Overhealing must not revive");
        Require(DamageResolver.Heal(null, 10) == 0, "Null healing target");

        hero = Hero("Acumulación");
        Require(DamageResolver.Heal(hero, int.MaxValue) == int.MaxValue - 12 && hero.Health == int.MaxValue,
            "Healing arithmetic must saturate without overflow");
        Require(DamageResolver.Heal(hero, 1) == 0 && hero.IsAlive, "Saturated healing must not wrap into death");
        DamageResolver.Apply(hero, 1, DamageType.Normal);
        Require(hero.Health == int.MaxValue - 1, "Large health must still take exact damage");

        hero = Hero("Protección");
        DamageResolver.Heal(hero, 18);
        const int savedHealth = 4; // Any value but the 10 the hero has before the lethal blow.
        hero.GrantDeathWard(savedHealth);
        Require(!DamageResolver.Apply(hero, 20, DamageType.Normal).DeathPrevented && hero.Health == 10 && hero.HasDeathWard,
            "A hit below current health must not consume protection merely because it exceeds base health");
        Require(DamageResolver.Apply(hero, 20, DamageType.Normal).DeathPrevented && hero.Health == savedHealth, "Lethal protection");
        Require(DamageResolver.Heal(hero, 18) == 18 && hero.Health == savedHealth + 18, "Healing a protected survivor");
        Require(DamageResolver.Apply(hero, 100, DamageType.Normal).PreventedByImmunity && hero.Health == savedHealth + 18, "Immunity");

        CombatCatalog catalog = CombatCatalog.CreateRuntimeDefaults();
        try
        {
            foreach (bool physical in new[] { false, true }) ValidateSources(catalog, physical);
        }
        finally { UnityEngine.Object.Destroy(catalog); }
        Debug.Log("[OverhealValidation] PASS: accumulated health, damage/shield/true damage, death/ward, numeric limits, "
            + "the healer's ability, Restoration, full-health targets, event amounts and persistence across turns/rounds");
    }

    private static void ValidateSources(CombatCatalog catalog, bool physical)
    {
        AbilityDefinition ability = catalog.ResolveHero("Carta_2").Ability; // El Ahorcado, the healer.
        int unit = catalog.BaseMultiplier; // Every die shows 1, so each roll totals the base multiplier.
        var heroes = new[] { Hero("Curadora", 0, ability), Hero("Aliado", 1), Hero("Caído", 2) };
        var spatial = new HealingSpatial(heroes);
        var session = new CombatSession(catalog, spatial, new FirstRandom(), physicalPlayerRolls: physical);
        var boss = new BossCombatantState(new BossDefinition("quiet", "Prueba", 10000,
            new DiceSpec(1, 2, -1), "Prueba", 1000, 1)); // No damage while checking round persistence.
        var heals = new List<CombatEvent>();
        session.EventRaised += e => { if (e.Type == CombatEventType.Heal) heals.Add(e); };
        Require(session.Start(heroes, boss).Succeeded, "Healing session starts");
        while (session.Phase == CombatPhase.ItemReward) Require(session.AcceptItemReward(0).Succeeded, "Initial reward");
        heroes[2].SetHealth(0);
        Require(session.Execute(new AbilityCommand()).Succeeded, "Heal ability must be allowed at full health");
        ResolveRoll(session, physical);
        Require(heroes[0].Health == 12 + unit && heroes[1].Health == 12 + unit && heroes[2].Health == 0,
            "The healer must overheal herself and her adjacent living allies, excluding the dead");
        Require(heals.Count == 2 && heals.All(h => h.Amount == unit) && heals.Any(h => h.Target == heroes[0])
            && heals.Any(h => h.Target == heroes[1]), "Heal events must report the full gain of each target");

        spatial.Tile = catalog.SlotEffects.First(e => e.Effect.Kind == CombatEffectKind.Heal);
        Require(session.Execute(new MoveCommand()).Succeeded && session.CompleteMovement().Succeeded, "Enter Restoration");
        Require(heroes[0].Health == 12 + 2 * unit && spatial.Tile == null && heals.Count == 3 && heals[2].Amount == unit,
            "Restoration must heal beyond full health and be consumed once");
        var inventory = (CombatInventory)typeof(CombatSession).GetField("_inventory",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(session);
        inventory.Add(CombatItemKind.ExtraTurn, 1);
        Require(session.Phase == CombatPhase.PostAction && !session.CanCurrentHeroMove && !session.CanBeginBasicAttack(out _),
            "Fixture must spend the action and the move");
        Require(session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn)).Succeeded && session.ConfirmItemUse().Succeeded
                && session.PendingTargetItem == null && session.CurrentHero == heroes[0] && session.Phase == CombatPhase.PlayerAction,
            "Extra turn after a healing ability and movement, without choosing a hero");
        Require(session.Execute(new MoveCommand()).Succeeded && session.CompleteMovement().Succeeded
                && session.Phase == CombatPhase.PlayerAction && !session.CanCurrentHeroMove,
            "Extra turn grants exactly one more move");
        Require(session.Execute(new BasicAttackCommand()).Succeeded, "Extra turn grants one more action");
        ResolveRoll(session, physical);
        Require(session.Phase == CombatPhase.PostAction && !session.CanBeginBasicAttack(out _), "Extra turn grants only one more action");
        Require(session.Execute(new EndTurnCommand()).Succeeded && session.CurrentHero == heroes[1]
                && session.CurrentHero.Health == 12 + unit,
            "Excess health must remain when the ally's turn begins");
        int guard = 0;
        while (session.Round < 3)
        {
            Require(++guard < 30, "Round progress");
            if (session.Phase == CombatPhase.BossTurn)
                Require(session.ExecuteNextBossAction().Succeeded, "Zero-damage boss action");
            else
            {
                Require(session.Execute(new BasicAttackCommand()).Succeeded, "Round attack");
                ResolveRoll(session, physical);
                Require(session.Execute(new EndTurnCommand()).Succeeded, "Round end turn");
            }
        }
        Require(heroes[0].Health == 12 + 2 * unit && heroes[1].Health == 12 + unit && heroes[2].Health == 0,
            "Turn and round changes must not discard overheal or revive");
    }

    private static void ResolveRoll(CombatSession session, bool physical)
    {
        PendingRoll pending = session.PendingRoll;
        Require(pending != null, "Pending roll");
        if (physical) Require(session.CompletePhysicalRoll(pending, pending.Roll.Revision,
            Enumerable.Repeat(1, pending.Roll.Spec.Count).ToArray()), "Physical result");
        Require(session.ConfirmPendingRoll().Succeeded, "Resolve roll");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("[OverhealValidation] " + message);
    }

    private sealed class FirstRandom : IRandomSource
    {
        public int NextInclusive(int minimum, int maximum) => minimum;
    }

    private sealed class HealingSpatial : ICombatSpatialService
    {
        private readonly HeroCombatantState[] _heroes;
        public SlotEffectDefinition Tile;
        public HealingSpatial(HeroCombatantState[] heroes) => _heroes = heroes;
        public bool HasActiveSlotEffect => Tile != null;
        public void FillAdjacentAllies(HeroCombatantState hero, ICollection<HeroCombatantState> results)
        {
            results.Clear();
            foreach (HeroCombatantState other in _heroes) if (other != hero) results.Add(other);
        }
        public HeroCombatantState GetBehind(HeroCombatantState hero) => null;
        public IReadOnlyList<SlotEffectSpawn> SpawnRoundEffects(IReadOnlyList<SlotEffectDefinition> effects, IRandomSource random)
            => Array.Empty<SlotEffectSpawn>();
        public SlotEffectDefinition ConsumeEffect(HeroCombatantState hero) { var tile = Tile; Tile = null; return tile; }
        public string GetLocation(HeroCombatantState hero) => "Prueba";
        public void ClearEffects() => Tile = null;
        public void FillQuakeSlots(List<QuakeSlot> results) => results.Clear();
        public bool Relocate(IReadOnlyList<HeroRelocation> moves) => false;
    }
}
#endif
