using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    [CreateAssetMenu(fileName = "DefaultCombatCatalog", menuName = "Descenso/Combat Catalog")]
    public sealed class CombatCatalog : ScriptableObject
    {
        /// <summary>Base multiplier a roll starts at (DAI-33): ×10, the same scale as health and damage. Only a default; the asset decides.</summary>
        public const int DefaultBaseMultiplier = 10;

        [Tooltip("Multiplicador con el que empieza toda tirada (la del héroe, la del Juez, las habilidades, las casillas y el retroceso del cañón). Total = (caras + bonos) × multiplicador; los objetos lo suman o lo multiplican, y nunca baja de ×1.")]
        [SerializeField, Min(1)] private int baseMultiplier = DefaultBaseMultiplier;
        [SerializeField] private HeroDefinition[] heroes;
        [SerializeField] private BossDefinition boss;
        [SerializeField] private SlotEffectDefinition[] slotEffects;
        [SerializeField] private CombatItemDefinition[] startingItems;
        [Tooltip("Porcentaje de la vida máxima del Juez al que el grupo gana una recompensa de objetos: se gana al bajar a ese porcentaje o menos, una vez por umbral. Cada valor va de 1 a 99 (lo que quede fuera se corrige), sin repetir; el orden da igual. Vacío: el Juez no da recompensas por vida.")]
        [SerializeField] private int[] rewardThresholds = CreateDefaultRewardThresholds();

        /// <summary>What every roll's multiplier starts at; never below ×1.</summary>
        public int BaseMultiplier => Mathf.Max(1, baseMultiplier);

        /// <summary>
        /// What a sum on the multiplier is worth as a share of the base, for the texts the player reads: +5 on a
        /// base of ×10 is 50 (%). Rounded to a whole percent.
        /// </summary>
        public static int MultiplierPercent(int amount, int baseMultiplier)
            => Mathf.RoundToInt(amount * 100f / Mathf.Max(1, baseMultiplier));

        public IReadOnlyList<HeroDefinition> Heroes => heroes ?? Array.Empty<HeroDefinition>();
        public BossDefinition Boss => boss;
        public IReadOnlyList<SlotEffectDefinition> SlotEffects => slotEffects ?? Array.Empty<SlotEffectDefinition>();
        public IReadOnlyList<CombatItemDefinition> StartingItems => startingItems ?? Array.Empty<CombatItemDefinition>();

        /// <summary>
        /// The Judge's reward thresholds as percent of his maximum health, ready to use: each clamped to 1..99, repeats dropped, highest
        /// first (the order a falling health bar meets them). Empty means no reward thresholds; the defaults do not come back.
        /// Builds a new list on every read: keep it, do not poll it.
        /// </summary>
        public IReadOnlyList<int> RewardThresholds
        {
            get
            {
                var sanitized = new List<int>(rewardThresholds.Length);
                for (int i = 0; i < rewardThresholds.Length; i++)
                {
                    int percent = Mathf.Clamp(rewardThresholds[i], 1, 99);
                    if (!sanitized.Contains(percent)) sanitized.Add(percent);
                }

                sanitized.Sort((left, right) => right.CompareTo(left));
                return sanitized;
            }
        }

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
            baseMultiplier = DefaultBaseMultiplier;
            heroes = CreateDefaultHeroes();
            boss = CreateDefaultBoss();
            slotEffects = CreateDefaultSlotEffects();
            startingItems = CreateDefaultItems();
            rewardThresholds = CreateDefaultRewardThresholds();
        }

        /// <summary>Resources path of the catalog the game plays with.</summary>
        public const string DefaultResource = "CombatData/DefaultCombatCatalog";

        private static CombatCatalog _default;

        /// <summary>The catalog the game plays with (Resources/CombatData/DefaultCombatCatalog), for screens outside combat.</summary>
        public static CombatCatalog LoadDefault()
        {
            if (_default == null) _default = Resources.Load<CombatCatalog>(DefaultResource);
            return _default;
        }

        public static CombatCatalog CreateRuntimeDefaults()
        {
            var catalog = CreateInstance<CombatCatalog>();
            catalog.hideFlags = HideFlags.HideAndDontSave;
            catalog.ConfigureDefaults();
            return catalog;
        }

        /// <summary>
        /// The reward thresholds a catalog starts with, as percent of the Judge's maximum health: the party earns items at 80, 60, 40
        /// and 20 %. A new array on every call. Only a default; the asset decides.
        /// </summary>
        public static int[] CreateDefaultRewardThresholds() => new[] { 80, 60, 40, 20 };

        /// <summary>Sets the raw thresholds exactly as given, unsanitized, the way an Inspector edit can leave them. For tests.</summary>
        internal void SetRewardThresholds(params int[] percents) => rewardThresholds = percents;

        private static HeroDefinition[] CreateDefaultHeroes()
        {
            return new[]
            {
                // The card art decides who is who: Carta_1 is El Mago, Carta_2 El Ahorcado (healer), Carta_3 El Golem (tank).
                new HeroDefinition(
                    "Carta_1", "mago", "El Mago", "Atacante", 220, 3, new DiceSpec(1, 10),
                    new AbilityDefinition(
                        "Pacto Arcano", 2, new DiceSpec(1, 6), CombatTargetPattern.Self,
                        new CombatEffectDefinition(CombatEffectKind.TrueDamage, EffectAmountMode.RollTotal),
                        new CombatEffectDefinition(CombatEffectKind.NextAttackBonus, EffectAmountMode.Fixed, 6)),
                    new Color(0.85f, 0.25f, 0.15f)),
                new HeroDefinition(
                    "Carta_2", "ahorcado", "El Ahorcado", "Curador", 200, 2, new DiceSpec(1, 8),
                    new AbilityDefinition(
                        "Ofrenda", 2, new DiceSpec(1, 8), CombatTargetPattern.SelfAndAdjacentAllies,
                        new CombatEffectDefinition(CombatEffectKind.Heal, EffectAmountMode.RollTotal)),
                    new Color(0.92f, 0.75f, 0.25f)),
                new HeroDefinition(
                    "Carta_3", "golem", "El Golem", "Tanque", 260, 1, new DiceSpec(1, 6),
                    new AbilityDefinition(
                        "Muralla de Piedra", 2, new DiceSpec(1, 6), CombatTargetPattern.SelfAndBehind,
                        new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.RollTotal)),
                    new Color(0.25f, 0.55f, 0.95f)),
                new HeroDefinition(
                    "Carta_4", "pecador_1", "Pecador 1", "Atacante", 240, 4, new DiceSpec(1, 8),
                    new AbilityDefinition(
                        "Golpe Condenado", 2, new DiceSpec(2, 6), CombatTargetPattern.Boss,
                        new CombatEffectDefinition(CombatEffectKind.Damage, EffectAmountMode.RollTotal)),
                    new Color(0.65f, 0.12f, 0.22f)),
                new HeroDefinition(
                    "Carta_5", "pecador_2", "Pecador 2", "Soporte", 240, 1, new DiceSpec(1, 6),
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
                1000,
                new DiceSpec(2, 8),
                "Juicio Encadenado",
                3,
                1,
                "Golpe del Veredicto",
                new BossPhaseDefinition("Veredicto final", 0.5f, new DiceSpec(3, 8), 2, quakeOnEnter: true, cardsOnSpecial: 0,
                    chainOnEnter: true, multiplierPercent: 20))
                .WithLifeEvents(new BossLifeEventDefinition("Sentencia", 0.3f, quake: true, gavelsPerSection: 2,
                    gavelSpecialsPerSection: 1, multiplierPercent: 25));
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
                    "baluarte", "Escudo", CombatColorPalette.Shield, new DiceSpec(1, 6),
                    new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.RollTotal)),
                new SlotEffectDefinition(
                    "furia", "Furia", CombatColorPalette.Damage, new DiceSpec(1, 2),
                    new CombatEffectDefinition(CombatEffectKind.NextRollMultiplier, EffectAmountMode.Fixed, 5)),
                new SlotEffectDefinition(
                    "guardia", "Guardia", new Color(0.95f, 0.15f, 0.6f, 1f), new DiceSpec(1, 2),
                    new CombatEffectDefinition(CombatEffectKind.IncomingBossMultiplier, EffectAmountMode.Fixed, 5))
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
                new CombatItemDefinition(CombatItemKind.ExtraTurn),
                new CombatItemDefinition(CombatItemKind.GlassCannon)
            };
        }
    }
}
