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
                        new CombatEffectDefinition(CombatEffectKind.NextAttackBonus, EffectAmountMode.Fixed, 6))),
                new HeroDefinition(
                    "Carta_2", "nicolas", "Nicolás III", "Tanque", 26, 1, new DiceSpec(1, 6),
                    new AbilityDefinition(
                        "Escudo Divino", 2, new DiceSpec(1, 6), CombatTargetPattern.SelfAndBehind,
                        new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.RollTotal))),
                new HeroDefinition(
                    "Carta_3", "cleopatra", "Cleopatra", "Curadora", 20, 2, new DiceSpec(1, 8),
                    new AbilityDefinition(
                        "Amor Dorado", 2, new DiceSpec(1, 8), CombatTargetPattern.AdjacentAllies,
                        new CombatEffectDefinition(CombatEffectKind.Heal, EffectAmountMode.RollTotal))),
                new HeroDefinition(
                    "Carta_4", "alma_iracunda", "Alma Iracunda", "DPS", 24, 4, new DiceSpec(1, 8),
                    new AbilityDefinition(
                        "Golpe Condenado", 2, new DiceSpec(2, 6), CombatTargetPattern.Boss,
                        new CombatEffectDefinition(CombatEffectKind.Damage, EffectAmountMode.RollTotal))),
                new HeroDefinition(
                    "Carta_5", "alma_guardiana", "Alma Guardiana", "Soporte", 24, 1, new DiceSpec(1, 6),
                    new AbilityDefinition(
                        "Pacto de Hierro", 2, new DiceSpec(1, 6), CombatTargetPattern.AdjacentAllies,
                        new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.RollTotal)))
            };
        }

        private static BossDefinition CreateDefaultBoss()
        {
            return new BossDefinition(
                "el_juez",
                "El Juez",
                50,
                new DiceSpec(2, 8),
                "Juicio Divino",
                3,
                new BossPhaseDefinition("Sentencia creciente", 0.66f, 2, 3),
                new BossPhaseDefinition("Veredicto final", 0.33f, 4, 2));
        }

        private static SlotEffectDefinition[] CreateDefaultSlotEffects()
        {
            return new[]
            {
                new SlotEffectDefinition(
                    "potencia", "Potencia", new Color(0.75f, 0.25f, 0.95f), new DiceSpec(1, 2),
                    new CombatEffectDefinition(CombatEffectKind.NextRollBonus, EffectAmountMode.Fixed, 2)),
                new SlotEffectDefinition(
                    "restauracion", "Restauración", new Color(0.2f, 0.85f, 0.45f), new DiceSpec(1, 6),
                    new CombatEffectDefinition(CombatEffectKind.Heal, EffectAmountMode.RollTotal)),
                new SlotEffectDefinition(
                    "baluarte", "Baluarte", new Color(0.2f, 0.55f, 1f), new DiceSpec(1, 6),
                    new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.RollTotal))
            };
        }

        private static CombatItemDefinition[] CreateDefaultItems()
        {
            return new[]
            {
                new CombatItemDefinition(CombatItemKind.Rewinder, "Rebobinador temporal"),
                new CombatItemDefinition(CombatItemKind.DarkSeal, "Sello del oscuro"),
                new CombatItemDefinition(CombatItemKind.LoadedDie, "Dado trucado"),
                new CombatItemDefinition(CombatItemKind.Poison, "Una pizca de veneno"),
                new CombatItemDefinition(CombatItemKind.StepBack, "Un paso atrás"),
                new CombatItemDefinition(CombatItemKind.LightFragment, "Fragmento de luz"),
                new CombatItemDefinition(CombatItemKind.LightBoots, "Botas ligeras"),
                new CombatItemDefinition(CombatItemKind.GlassCannon, "Cañón de cristal")
            };
        }
    }
}
