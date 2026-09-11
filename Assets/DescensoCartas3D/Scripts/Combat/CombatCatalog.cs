using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    [CreateAssetMenu(fileName = "DefaultCombatCatalog", menuName = "Descenso/Combat Catalog")]
    public sealed class CombatCatalog : ScriptableObject
    {
        [SerializeField] private HeroDefinition[] heroes;
        [SerializeField] private BossDefinition boss;
        [SerializeField] private SlotEffectDefinition[] slotEffects;
        [SerializeField] private CombatItemDefinition[] startingItems;

        public IReadOnlyList<HeroDefinition> Heroes => heroes ?? Array.Empty<HeroDefinition>();
        public BossDefinition Boss => boss;
        public IReadOnlyList<SlotEffectDefinition> SlotEffects => slotEffects ?? Array.Empty<SlotEffectDefinition>();
        public IReadOnlyList<CombatItemDefinition> StartingItems => startingItems ?? Array.Empty<CombatItemDefinition>();

        public HeroDefinition ResolveHero(string cardKey)
        {
            IReadOnlyList<HeroDefinition> available = Heroes;
            for (int i = 0; i < available.Count; i++)
            {
                HeroDefinition hero = available[i];
                if (hero != null && string.Equals(hero.CardKey, cardKey, StringComparison.OrdinalIgnoreCase))
                    return hero;
            }

            return null;
        }

        public void ConfigureDefaults()
        {
            heroes = CreateDefaultHeroes();
            boss = CreateDefaultBoss();
            slotEffects = CreateDefaultSlotEffects();
            startingItems = CreateDefaultItems();
        }

        public static CombatCatalog CreateRuntimeDefaults()
        {
            var catalog = CreateInstance<CombatCatalog>();
            catalog.hideFlags = HideFlags.HideAndDontSave;
            catalog.ConfigureDefaults();
            return catalog;
        }

        private static HeroDefinition[] CreateDefaultHeroes()
        {
            return new[]
            {
                new HeroDefinition(
                    "Carta_1", "filippo", "Filippo Argenti", "DPS", 22, 3, new DiceSpec(1, 10),
                    new AbilityDefinition(
                        "Rabia Temeraria", 2, new DiceSpec(1, 6), CombatTargetPattern.Self,
                        new CombatEffectDefinition(CombatEffectKind.TrueDamage, EffectAmountMode.RollTotal),
                        new CombatEffectDefinition(CombatEffectKind.NextAttackBonus, EffectAmountMode.Fixed, 6)),
                    new Color(0.85f, 0.25f, 0.15f)),
                new HeroDefinition(
                    "Carta_2", "nicolas", "Nicolás III", "Tanque", 26, 1, new DiceSpec(1, 6),
                    new AbilityDefinition(
                        "Escudo Divino", 2, new DiceSpec(1, 6), CombatTargetPattern.SelfAndBehind,
                        new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.RollTotal)),
                    new Color(0.25f, 0.55f, 0.95f)),
                new HeroDefinition(
                    "Carta_3", "cleopatra", "Cleopatra", "Curadora", 20, 2, new DiceSpec(1, 8),
                    new AbilityDefinition(
                        "Amor Dorado", 2, new DiceSpec(1, 8), CombatTargetPattern.AdjacentAllies,
                        new CombatEffectDefinition(CombatEffectKind.Heal, EffectAmountMode.RollTotal)),
                    new Color(0.92f, 0.75f, 0.25f)),
                new HeroDefinition(
                    "Carta_4", "pecador_1", "Pecador 1", "DPS", 24, 4, new DiceSpec(1, 8),
                    new AbilityDefinition(
                        "Golpe Condenado", 2, new DiceSpec(2, 6), CombatTargetPattern.Boss,
                        new CombatEffectDefinition(CombatEffectKind.Damage, EffectAmountMode.RollTotal)),
                    new Color(0.65f, 0.12f, 0.22f)),
                new HeroDefinition(
                    "Carta_5", "pecador_2", "Pecador 2", "Soporte", 24, 1, new DiceSpec(1, 6),
                    new AbilityDefinition(
                        "Pacto de Hierro", 2, new DiceSpec(1, 6), CombatTargetPattern.AdjacentAllies,
                        new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.RollTotal)),
                    new Color(0.55f, 0.35f, 0.85f))
            };
        }

        private static BossDefinition CreateDefaultBoss()
        {
            return new BossDefinition(
                "el_juez",
                "El Juez",
                100,
                new DiceSpec(2, 8),
                "Juicio Encadenado",
                3,
                1,
                new BossPhaseDefinition("Veredicto final", 0.5f, new DiceSpec(3, 8), 2));
        }

        private static SlotEffectDefinition[] CreateDefaultSlotEffects()
        {
            return new[]
            {
                new SlotEffectDefinition(
                    "potencia", "Potencia", CombatColorPalette.Utility, new DiceSpec(1, 2),
                    new CombatEffectDefinition(CombatEffectKind.NextRollBonus, EffectAmountMode.Fixed, 2)),
                new SlotEffectDefinition(
                    "restauracion", "Restauración", CombatColorPalette.Heal, new DiceSpec(1, 6),
                    new CombatEffectDefinition(CombatEffectKind.Heal, EffectAmountMode.RollTotal)),
                new SlotEffectDefinition(
                    "baluarte", "Baluarte", CombatColorPalette.Shield, new DiceSpec(1, 6),
                    new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.RollTotal))
            };
        }

        private static CombatItemDefinition[] CreateDefaultItems()
        {
            return new[]
            {
                new CombatItemDefinition(CombatItemKind.Rewinder),
                new CombatItemDefinition(CombatItemKind.DarkSeal),
                new CombatItemDefinition(CombatItemKind.LoadedDie),
                new CombatItemDefinition(CombatItemKind.Poison),
                new CombatItemDefinition(CombatItemKind.StepBack),
                new CombatItemDefinition(CombatItemKind.LightFragment),
                new CombatItemDefinition(CombatItemKind.LightBoots),
                new CombatItemDefinition(CombatItemKind.GlassCannon)
            };
        }
    }
}
