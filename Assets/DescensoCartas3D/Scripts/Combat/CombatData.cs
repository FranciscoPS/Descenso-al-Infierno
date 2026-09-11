using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    public enum CombatTargetPattern
    {
        Self,
        Boss,
        SelfAndBehind,
        AdjacentAllies,
        AllHeroes
    }

    public enum CombatEffectKind
    {
        Damage,
        TrueDamage,
        Heal,
        Shield,
        NextAttackBonus,
        NextRollBonus
    }

    public enum EffectAmountMode
    {
        RollTotal,
        Fixed
    }

    public enum CombatItemKind
    {
        Rewinder,
        DarkSeal,
        LoadedDie,
        Poison,
        StepBack,
        LightFragment,
        LightBoots,
        GlassCannon
    }

    public static class CombatColorPalette
    {
        public static readonly Color Damage = new Color(0.82f, 0.2f, 0.18f, 1f);
        public static readonly Color Heal = new Color(0.2f, 0.82f, 0.42f, 1f);
        public static readonly Color Shield = new Color(0.2f, 0.55f, 1f, 1f);
        public static readonly Color Utility = new Color(0.62f, 0.32f, 0.88f, 1f);

        public static Color ForEffect(CombatEffectKind kind)
        {
            switch (kind)
            {
                case CombatEffectKind.Damage:
                case CombatEffectKind.TrueDamage:
                    return Damage;
                case CombatEffectKind.Heal:
                    return Heal;
                case CombatEffectKind.Shield:
                    return Shield;
                default:
                    return Utility;
            }
        }
    }

    [Serializable]
    public struct DiceSpec
    {
        [SerializeField, Min(1)] private int count;
        [SerializeField, Min(2)] private int sides;
        [SerializeField] private int bonus;

        public int Count => Mathf.Max(1, count);
        public int Sides => Mathf.Max(2, sides);
        public int Bonus => bonus;
        public string Notation => $"{Count}d{Sides}" + (bonus == 0 ? string.Empty : bonus > 0 ? $"+{bonus}" : bonus.ToString());

        public DiceSpec(int count, int sides, int bonus = 0)
        {
            this.count = Mathf.Max(1, count);
            this.sides = Mathf.Max(2, sides);
            this.bonus = bonus;
        }
    }

    [Serializable]
    public sealed class CombatEffectDefinition
    {
        [SerializeField] private CombatEffectKind kind;
        [SerializeField] private EffectAmountMode amountMode;
        [SerializeField] private int fixedAmount;

        public CombatEffectKind Kind => kind;
        public EffectAmountMode AmountMode => amountMode;
        public int FixedAmount => fixedAmount;

        public CombatEffectDefinition(CombatEffectKind kind, EffectAmountMode amountMode, int fixedAmount = 0)
        {
            this.kind = kind;
            this.amountMode = amountMode;
            this.fixedAmount = fixedAmount;
        }

        public int ResolveAmount(int rollTotal)
            => Mathf.Max(0, amountMode == EffectAmountMode.RollTotal ? rollTotal : fixedAmount);
    }

    [Serializable]
    public sealed class AbilityDefinition
    {
        [SerializeField] private string displayName;
        [SerializeField, Min(0)] private int cooldown;
        [SerializeField] private DiceSpec dice;
        [SerializeField] private CombatTargetPattern targetPattern;
        [SerializeField] private CombatEffectDefinition[] effects;
        [NonSerialized] private string cachedDescription;

        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? "Habilidad" : displayName;
        public int Cooldown => Mathf.Max(0, cooldown);
        public DiceSpec Dice => dice;
        public CombatTargetPattern TargetPattern => targetPattern;
        public IReadOnlyList<CombatEffectDefinition> Effects => effects ?? Array.Empty<CombatEffectDefinition>();
        public string Description
        {
            get
            {
                if (cachedDescription == null) cachedDescription = BuildDescription();
                return cachedDescription;
            }
        }

        public AbilityDefinition(
            string displayName,
            int cooldown,
            DiceSpec dice,
            CombatTargetPattern targetPattern,
            params CombatEffectDefinition[] effects)
        {
            this.displayName = displayName;
            this.cooldown = Mathf.Max(0, cooldown);
            this.dice = dice;
            this.targetPattern = targetPattern;
            this.effects = effects ?? Array.Empty<CombatEffectDefinition>();
        }

        private string BuildDescription()
        {
            IReadOnlyList<CombatEffectDefinition> configuredEffects = Effects;
            var descriptions = new List<string>(configuredEffects.Count);
            for (int i = 0; i < configuredEffects.Count; i++)
            {
                CombatEffectDefinition configuredEffect = configuredEffects[i];
                if (configuredEffect == null) continue;
                string amount = configuredEffect.AmountMode == EffectAmountMode.RollTotal
                    ? dice.Notation
                    : configuredEffect.ResolveAmount(0).ToString();
                descriptions.Add(DescribeEffect(configuredEffect.Kind, amount, targetPattern));
            }

            return descriptions.Count > 0
                ? string.Join(" ", descriptions)
                : "Esta habilidad no tiene efectos configurados.";
        }

        private static string DescribeEffect(CombatEffectKind kind, string amount, CombatTargetPattern target)
        {
            string subject = DescribeTarget(target);
            bool plural = target == CombatTargetPattern.SelfAndBehind
                          || target == CombatTargetPattern.AdjacentAllies
                          || target == CombatTargetPattern.AllHeroes;

            switch (kind)
            {
                case CombatEffectKind.Damage:
                    return $"{subject} {(plural ? "reciben" : "recibe")} {amount} de daño.";
                case CombatEffectKind.TrueDamage:
                    return $"{subject} {(plural ? "reciben" : "recibe")} {amount} de daño que ignora escudo.";
                case CombatEffectKind.Heal:
                    return $"{subject} {(plural ? "recuperan" : "recupera")} {amount} PV, incluso por encima de sus PV máximos. No revive.";
                case CombatEffectKind.Shield:
                    return $"{subject} {(plural ? "obtienen" : "obtiene")} {amount} de escudo.";
                case CombatEffectKind.NextAttackBonus:
                    return $"{subject} {(plural ? "obtienen" : "obtiene")} +{amount} en su próximo ataque básico.";
                case CombatEffectKind.NextRollBonus:
                    return $"{subject} {(plural ? "obtienen" : "obtiene")} +{amount} en su próxima tirada.";
                default:
                    return "Efecto de habilidad no configurado.";
            }
        }

        private static string DescribeTarget(CombatTargetPattern target)
        {
            switch (target)
            {
                case CombatTargetPattern.Self:
                    return "Este héroe";
                case CombatTargetPattern.Boss:
                    return "El jefe";
                case CombatTargetPattern.SelfAndBehind:
                    return "Este héroe y el aliado detrás";
                case CombatTargetPattern.AdjacentAllies:
                    return "Los aliados ortogonalmente adyacentes";
                case CombatTargetPattern.AllHeroes:
                    return "Todos los héroes vivos";
                default:
                    return "El objetivo";
            }
        }
    }

    [Serializable]
    public sealed class HeroDefinition
    {
        [SerializeField] private string cardKey;
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private string role;
        [SerializeField, Min(1)] private int maxHealth;
        [SerializeField, Min(0)] private int speed;
        [SerializeField] private DiceSpec basicAttackDice;
        [SerializeField] private AbilityDefinition ability;
        [Tooltip("Color de identidad del héroe: tiñe sus dados físicos. La carta ya no lo puede dar porque su material usa una textura pintada (tinte blanco neutro).")]
        [SerializeField] private Color accentColor = Color.white;

        public string CardKey => cardKey;
        public string Id => id;
        public string DisplayName => displayName;
        public string Role => role;
        public int MaxHealth => Mathf.Max(1, maxHealth);
        public int Speed => Mathf.Max(0, speed);
        public DiceSpec BasicAttackDice => basicAttackDice;
        public AbilityDefinition Ability => ability;
        public Color AccentColor => accentColor;

        public HeroDefinition(
            string cardKey,
            string id,
            string displayName,
            string role,
            int maxHealth,
            int speed,
            DiceSpec basicAttackDice,
            AbilityDefinition ability,
            Color accentColor)
        {
            this.cardKey = cardKey;
            this.id = id;
            this.displayName = displayName;
            this.role = role;
            this.maxHealth = Mathf.Max(1, maxHealth);
            this.speed = Mathf.Max(0, speed);
            this.basicAttackDice = basicAttackDice;
            this.ability = ability;
            this.accentColor = accentColor;
        }
    }

    /// <summary>
    /// A later phase of the boss, entered when its health ratio drops to <see cref="HealthThreshold"/>
    /// or below. The base phase is the <see cref="BossDefinition"/> itself. Each phase replaces the
    /// attack dice (2d8 → 3d8), the flat attack bonus and how many sinners the boss chains before its
    /// charged strike.
    /// </summary>
    [Serializable]
    public sealed class BossPhaseDefinition
    {
        [SerializeField] private string displayName;
        [SerializeField, Range(0.01f, 1f)] private float healthThreshold;
        [Tooltip("Dados del ataque básico y del golpe cargado en esta fase (por ejemplo 3d8).")]
        [SerializeField] private DiceSpec attackDice;
        [SerializeField] private int attackBonus;
        [Tooltip("Cuántos pecadores encadena antes de su golpe cargado en esta fase.")]
        [SerializeField, Min(1)] private int chainTargets;

        public string DisplayName => displayName;
        public float HealthThreshold => Mathf.Clamp01(healthThreshold);
        public DiceSpec AttackDice => attackDice;
        public int AttackBonus => attackBonus;
        public int ChainTargets => Mathf.Max(1, chainTargets);

        public BossPhaseDefinition(string displayName, float healthThreshold, DiceSpec attackDice, int chainTargets, int attackBonus = 0)
        {
            this.displayName = displayName;
            this.healthThreshold = Mathf.Clamp01(healthThreshold);
            this.attackDice = attackDice;
            this.attackBonus = attackBonus;
            this.chainTargets = Mathf.Max(1, chainTargets);
        }
    }

    /// <summary>
    /// The boss and its charged-strike cycle. Every <see cref="ChargedStrikeInterval"/> boss turns
    /// it lands a guaranteed hit: on the turn before, its last action chains <see cref="ChainTargets"/>
    /// living sinners (they cannot move on their next turn); on the strike turn, its first action hits
    /// every chained sinner with one roll and the chains break. Both are single actions of its budget.
    /// </summary>
    [Serializable]
    public sealed class BossDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, Min(1)] private int maxHealth;
        [Tooltip("Dados del ataque básico y del golpe cargado en la fase base (por ejemplo 2d8).")]
        [SerializeField] private DiceSpec basicAttackDice;
        [Tooltip("Nombre del golpe cargado sobre los pecadores encadenados.")]
        [SerializeField] private string chargedStrikeName;
        [Tooltip("Cada cuántos turnos del jefe cae el golpe cargado; las cadenas se colocan el turno anterior.")]
        [SerializeField, Min(1)] private int chargedStrikeInterval;
        [Tooltip("Cuántos pecadores encadena en la fase base.")]
        [SerializeField, Min(1)] private int chainTargets;
        [SerializeField] private BossPhaseDefinition[] phases;

        public string Id => id;
        public string DisplayName => displayName;
        public int MaxHealth => Mathf.Max(1, maxHealth);
        public DiceSpec BasicAttackDice => basicAttackDice;
        public string ChargedStrikeName => string.IsNullOrWhiteSpace(chargedStrikeName) ? "Golpe cargado" : chargedStrikeName;
        public int ChargedStrikeInterval => Mathf.Max(1, chargedStrikeInterval);
        public int ChainTargets => Mathf.Max(1, chainTargets);
        public IReadOnlyList<BossPhaseDefinition> Phases => phases ?? Array.Empty<BossPhaseDefinition>();

        public BossDefinition(
            string id,
            string displayName,
            int maxHealth,
            DiceSpec basicAttackDice,
            string chargedStrikeName,
            int chargedStrikeInterval,
            int chainTargets,
            params BossPhaseDefinition[] phases)
        {
            this.id = id;
            this.displayName = displayName;
            this.maxHealth = Mathf.Max(1, maxHealth);
            this.basicAttackDice = basicAttackDice;
            this.chargedStrikeName = chargedStrikeName;
            this.chargedStrikeInterval = Mathf.Max(1, chargedStrikeInterval);
            this.chainTargets = Mathf.Max(1, chainTargets);
            this.phases = phases ?? Array.Empty<BossPhaseDefinition>();
        }
    }

    [Serializable]
    public sealed class SlotEffectDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Color color;
        [SerializeField] private DiceSpec dice;
        [SerializeField] private CombatEffectDefinition effect;

        public string Id => id;
        public string DisplayName => displayName;
        public Color Color => color;
        public DiceSpec Dice => dice;
        public CombatEffectDefinition Effect => effect;
        public string Description => BuildDescription();

        public SlotEffectDefinition(
            string id,
            string displayName,
            Color color,
            DiceSpec dice,
            CombatEffectDefinition effect)
        {
            this.id = id;
            this.displayName = displayName;
            this.color = color;
            this.dice = dice;
            this.effect = effect;
        }

        private string BuildDescription()
        {
            if (effect == null) return "Sin efecto configurado.";
            string amount = effect.AmountMode == EffectAmountMode.RollTotal
                ? dice.Notation
                : effect.ResolveAmount(0).ToString();

            switch (effect.Kind)
            {
                case CombatEffectKind.Damage:
                    return $"Al entrar durante tu turno o comenzarlo aquí, recibe {amount} de daño.";
                case CombatEffectKind.TrueDamage:
                    return $"Al entrar durante tu turno o comenzarlo aquí, recibe {amount} de daño que ignora escudo.";
                case CombatEffectKind.Heal:
                    return $"Al entrar durante tu turno o comenzarlo aquí, recupera {amount} PV, incluso por encima de tus PV máximos.";
                case CombatEffectKind.Shield:
                    return $"Al entrar durante tu turno o comenzarlo aquí, obtiene {amount} de escudo.";
                case CombatEffectKind.NextAttackBonus:
                    return $"Al entrar durante tu turno o comenzarlo aquí, obtiene +{amount} en su próximo ataque.";
                case CombatEffectKind.NextRollBonus:
                    return $"Al entrar durante tu turno o comenzarlo aquí, obtiene +{amount} en su próxima tirada.";
                default:
                    return "Efecto especial al entrar o comenzar el turno aquí.";
            }
        }
    }

    [Serializable]
    public sealed class CombatItemDefinition
    {
        [SerializeField] private CombatItemKind kind;
        [SerializeField] private string displayName;
        [SerializeField, Min(1)] private int startingUses;

        public CombatItemKind Kind => kind;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? DefaultDisplayName(kind) : displayName;
        public int StartingUses => Mathf.Max(1, startingUses);
        public bool InfluencesPendingRoll
            => kind == CombatItemKind.Rewinder
               || kind == CombatItemKind.DarkSeal
               || kind == CombatItemKind.LoadedDie
               || kind == CombatItemKind.StepBack;
        public string Description
        {
            get
            {
                switch (kind)
                {
                    case CombatItemKind.Rewinder:
                        return "Vuelve a tirar la tirada pendiente.";
                    case CombatItemKind.DarkSeal:
                        return "Duplica el resultado total de la tirada pendiente.";
                    case CombatItemKind.LoadedDie:
                        return "Agrega +4 al resultado de la tirada pendiente.";
                    case CombatItemKind.Poison:
                        return "La próxima tirada del jefe recibe -5.";
                    case CombatItemKind.StepBack:
                        return "Resta 10 a la tirada pendiente, con mínimo 0. Si el usuario sobrevive, después recupera 10 PV, incluso por encima de sus PV máximos.";
                    case CombatItemKind.LightFragment:
                        return "Protege a un héroe hasta su próximo golpe letal, incluso en turnos o rondas posteriores. Sobrevive con 1 PV y queda inmune al daño el resto del turno en que se activa.";
                    case CombatItemKind.LightBoots:
                        return "El héroe activo obtiene un movimiento adicional durante este turno. Úsalo antes o después de atacar o usar su habilidad. No permite moverse si está encadenado.";
                    case CombatItemKind.GlassCannon:
                        return "Tira 10d10. El total modificado debe superar 50; el daño depende de la tirada base, con mínimo 15 al acertar. Si falla, todos los héroes reciben 1d6.";
                    default:
                        return "Objeto de un solo uso.";
                }
            }
        }

        public Color AccentColor
        {
            get
            {
                switch (kind)
                {
                    case CombatItemKind.Rewinder:
                        return CombatColorPalette.Utility;
                    case CombatItemKind.DarkSeal:
                        return CombatColorPalette.Utility;
                    case CombatItemKind.LoadedDie:
                        return CombatColorPalette.Utility;
                    case CombatItemKind.Poison:
                        return CombatColorPalette.Damage;
                    case CombatItemKind.StepBack:
                        return CombatColorPalette.Heal;
                    case CombatItemKind.LightFragment:
                        return CombatColorPalette.Shield;
                    case CombatItemKind.LightBoots:
                        return CombatColorPalette.Shield;
                    case CombatItemKind.GlassCannon:
                        return CombatColorPalette.Damage;
                    default:
                        return Color.gray;
                }
            }
        }

        public CombatItemDefinition(CombatItemKind kind, string displayName = null, int startingUses = 1)
        {
            this.kind = kind;
            this.displayName = displayName;
            this.startingUses = Mathf.Max(1, startingUses);
        }

        public static string DefaultDisplayName(CombatItemKind itemKind)
        {
            switch (itemKind)
            {
                case CombatItemKind.Rewinder:
                    return "Rebobinador temporal";
                case CombatItemKind.DarkSeal:
                    return "Sello del oscuro";
                case CombatItemKind.LoadedDie:
                    return "Dado trucado";
                case CombatItemKind.Poison:
                    return "Una pizca de veneno";
                case CombatItemKind.StepBack:
                    return "Un paso atrás";
                case CombatItemKind.LightFragment:
                    return "Fragmento de luz";
                case CombatItemKind.LightBoots:
                    return "Botas ligeras";
                case CombatItemKind.GlassCannon:
                    return "Cañón de cristal";
                default:
                    return itemKind.ToString();
            }
        }
    }

}
