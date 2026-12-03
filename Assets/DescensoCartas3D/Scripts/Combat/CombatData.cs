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
        AllHeroes,
        /// <summary>The caster and its adjacent allies: never left without a target by an empty neighbourhood.</summary>
        SelfAndAdjacentAllies
    }

    public enum CombatEffectKind
    {
        Damage,
        TrueDamage,
        Heal,
        Shield,
        NextAttackBonus,
        NextRollBonus,
        /// <summary>Adds to the multiplier of the hero's next attack or ability roll (Furia: +5).</summary>
        NextRollMultiplier,
        /// <summary>Takes away from the multiplier of the next Judge strike against the hero (Guardia: -5).</summary>
        IncomingBossMultiplier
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
        /// <summary>"Turno extra" (was "Botas ligeras"): the active hero plays another turn. Same serialized value.</summary>
        ExtraTurn,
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

        /// <summary>
        /// One short sentence per effect: what it does, how much and to whom. "Adyacentes" and "detrás" are
        /// keywords the card panel explains with a drawing (see <see cref="CombatKeywords"/>).
        /// </summary>
        private static string DescribeEffect(CombatEffectKind kind, string amount, CombatTargetPattern target)
        {
            bool self = target == CombatTargetPattern.Self;
            string to = DescribeRecipient(target);
            switch (kind)
            {
                case CombatEffectKind.Damage:
                    return self ? $"Se hace {amount} de daño." : $"{amount} de daño{to}.";
                case CombatEffectKind.TrueDamage:
                    return self ? $"Se hace {amount} de daño (ignora escudo)." : $"{amount} de daño{to} (ignora escudo).";
                case CombatEffectKind.Heal:
                    return self ? $"Se cura {amount} PV (puede superar el máximo)." : $"Cura {amount} PV{to} (puede superar el máximo).";
                case CombatEffectKind.Shield:
                    return self ? $"Gana {amount} de escudo." : $"{amount} de escudo{to}.";
                case CombatEffectKind.NextAttackBonus:
                    return self ? $"+{amount} a su próximo ataque." : $"+{amount} al próximo ataque{to}.";
                case CombatEffectKind.NextRollBonus:
                    return self ? $"+{amount} a su próxima tirada." : $"+{amount} a la próxima tirada{to}.";
                case CombatEffectKind.NextRollMultiplier:
                    return self ? $"+{amount} al multiplicador de su próxima tirada." : $"+{amount} al multiplicador de la próxima tirada{to}.";
                case CombatEffectKind.IncomingBossMultiplier:
                    return self ? $"−{amount} al multiplicador del próximo golpe del enemigo que reciba." : $"−{amount} al multiplicador del próximo golpe del enemigo{to}.";
                default:
                    return "Efecto de habilidad no configurado.";
            }
        }

        private static string DescribeRecipient(CombatTargetPattern target)
        {
            switch (target)
            {
                case CombatTargetPattern.Boss:
                    return " al jefe";
                case CombatTargetPattern.SelfAndBehind:
                    return " para él y el aliado de detrás";
                case CombatTargetPattern.AdjacentAllies:
                    return " a los aliados adyacentes";
                case CombatTargetPattern.AllHeroes:
                    return " a todos los héroes";
                case CombatTargetPattern.SelfAndAdjacentAllies:
                    return " a sí mismo y a los aliados adyacentes";
                default:
                    return " al objetivo";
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
    /// charged strike. Entering it may also strike the ground (DAI-27, DAI-43) and then chain at once,
    /// restarting the charged-strike cycle (DAI-45).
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
        [Tooltip("Al entrar en esta fase, el Juez golpea el suelo al terminar el turno del héroe que la provocó y todas las cartas de héroes vivos caen en otra casilla (DAI-27, DAI-43).")]
        [SerializeField] private bool quakeOnEnter;
        [Tooltip("Cuántas cartas pueden caer en una casilla especial con efecto disponible; las demás caen en casillas sin efecto. 0: todas en casillas normales (DAI-43).")]
        [SerializeField, Min(0)] private int cardsOnSpecial;
        [Tooltip("Al entrar en esta fase, el Juez encadena en el acto, justo después de su golpe al suelo (o al terminar el turno del héroe que la provocó, si no hay golpe). Los ya encadenados siguen y se suman otros hasta las cadenas de la fase. Su siguiente turno abre con el golpe cargado y el ciclo sigue desde ahí (DAI-45).")]
        [SerializeField] private bool chainOnEnter;
        [Tooltip("Cuánto más valen todas las tiradas del Juez desde que entra en esta fase, en % de su multiplicador (20 = ×10 pasa a ×12). No se suma al de otra fase ni baja: manda el mayor. 0 = no cambia.")]
        [SerializeField, Min(0)] private int multiplierPercent;

        public string DisplayName => displayName;
        public bool QuakeOnEnter => quakeOnEnter;
        public int CardsOnSpecial => Mathf.Max(0, cardsOnSpecial);
        /// <summary>Entering this phase chains its victims at once and makes the boss's next turn a strike turn (DAI-45).</summary>
        public bool ChainOnEnter => chainOnEnter;
        public float HealthThreshold => Mathf.Clamp01(healthThreshold);
        public DiceSpec AttackDice => attackDice;
        public int AttackBonus => attackBonus;
        public int ChainTargets => Mathf.Max(1, chainTargets);
        /// <summary>How much more every roll of the boss is worth from this phase on, in percent (20 = ×10 becomes ×12). 0: no change.</summary>
        public int MultiplierPercent => Mathf.Max(0, multiplierPercent);

        /// <summary>
        /// Needed by serialization: phases saved before the ground strike existed get <c>cardsOnSpecial = 0</c>, and those
        /// saved before DAI-45 get <c>chainOnEnter = false</c>.
        /// </summary>
        public BossPhaseDefinition() { }

        public BossPhaseDefinition(string displayName, float healthThreshold, DiceSpec attackDice, int chainTargets, int attackBonus = 0,
            bool quakeOnEnter = false, int cardsOnSpecial = 0, bool chainOnEnter = false, int multiplierPercent = 0)
        {
            this.multiplierPercent = Mathf.Max(0, multiplierPercent);
            this.quakeOnEnter = quakeOnEnter;
            this.cardsOnSpecial = Mathf.Max(0, cardsOnSpecial);
            this.chainOnEnter = chainOnEnter;
            this.displayName = displayName;
            this.healthThreshold = Mathf.Clamp01(healthThreshold);
            this.attackDice = attackDice;
            this.attackBonus = attackBonus;
            this.chainTargets = Mathf.Max(1, chainTargets);
        }
    }

    /// <summary>
    /// Something the boss does once when its health falls to a threshold, without changing phase (DAI-28): same dice, same
    /// chains, no announcement. It plays when the turn of the hero who caused it ends: the ground strike first, then the gavels
    /// that break slots.
    /// </summary>
    [Serializable]
    public sealed class BossLifeEventDefinition
    {
        [Tooltip("Lo que el Juez dicta mientras sus mazos rompen casillas: el título dice «EL JUEZ DICTA» y este nombre.")]
        [SerializeField] private string gavelName;
        [Tooltip("Parte de la vida máxima a la que ocurre (0,3 = al quedar en 30 % o menos). Una vez por combate.")]
        [SerializeField, Range(0.01f, 1f)] private float healthThreshold;
        [Tooltip("Golpe al suelo antes de los mazos: las cartas de héroes vivos caen en otra casilla, como al cambiar de fase.")]
        [SerializeField] private bool quake;
        [Tooltip("Cuántas cartas pueden caer en una casilla especial con efecto en ese golpe. 0: todas en casillas normales.")]
        [SerializeField, Min(0)] private int cardsOnSpecial;
        [Tooltip("Cuántas casillas libres se rompen en cada sección. Quedan rotas hasta el final del combate. 0: no hay mazos.")]
        [SerializeField, Min(0)] private int gavelsPerSection;
        [Tooltip("De las que se rompen en cada sección, cuántas son especiales: siempre que la sección las tenga libres, y nunca más. Pierden su efecto.")]
        [SerializeField, Min(0)] private int gavelSpecialsPerSection;
        [Tooltip("Cuánto más valen todas las tiradas del Juez desde que baja a esta vida, en % de su multiplicador (25 = ×10 pasa a ×12,5). No se suma al de la fase ni baja: manda el mayor. 0 = no cambia.")]
        [SerializeField, Min(0)] private int multiplierPercent;

        public string GavelName => string.IsNullOrWhiteSpace(gavelName) ? "Sentencia" : gavelName;
        public float HealthThreshold => Mathf.Clamp01(healthThreshold);
        public bool Quake => quake;
        public int CardsOnSpecial => Mathf.Max(0, cardsOnSpecial);
        public int GavelsPerSection => Mathf.Max(0, gavelsPerSection);
        public int GavelSpecialsPerSection => Mathf.Max(0, gavelSpecialsPerSection);
        /// <summary>How much more every roll of the boss is worth from this health on, in percent (25 = ×10 becomes ×12.5). 0: no change.</summary>
        public int MultiplierPercent => Mathf.Max(0, multiplierPercent);

        /// <summary>Needed by serialization.</summary>
        public BossLifeEventDefinition() { }

        public BossLifeEventDefinition(string gavelName, float healthThreshold, bool quake, int gavelsPerSection,
            int gavelSpecialsPerSection, int cardsOnSpecial = 0, int multiplierPercent = 0)
        {
            this.multiplierPercent = Mathf.Max(0, multiplierPercent);
            this.gavelName = gavelName;
            this.healthThreshold = Mathf.Clamp01(healthThreshold);
            this.quake = quake;
            this.gavelsPerSection = Mathf.Max(0, gavelsPerSection);
            this.gavelSpecialsPerSection = Mathf.Max(0, gavelSpecialsPerSection);
            this.cardsOnSpecial = Mathf.Max(0, cardsOnSpecial);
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
        [Tooltip("Nombre del golpe al suelo que reacomoda las cartas al cambiar de fase (título de una línea).")]
        [SerializeField] private string quakeName = "Golpe del Veredicto";
        [SerializeField] private BossPhaseDefinition[] phases;
        [Tooltip("Lo que hace una vez al bajar a cierta vida, aparte de las fases: golpe al suelo, casillas que se rompen y tiradas que valen más (DAI-28).")]
        [SerializeField] private BossLifeEventDefinition[] lifeEvents;

        public string Id => id;
        public string QuakeName => string.IsNullOrWhiteSpace(quakeName) ? "Golpe al suelo" : quakeName;
        public string DisplayName => displayName;
        public int MaxHealth => Mathf.Max(1, maxHealth);
        public DiceSpec BasicAttackDice => basicAttackDice;
        public string ChargedStrikeName => string.IsNullOrWhiteSpace(chargedStrikeName) ? "Golpe cargado" : chargedStrikeName;
        public int ChargedStrikeInterval => Mathf.Max(1, chargedStrikeInterval);
        public int ChainTargets => Mathf.Max(1, chainTargets);
        public IReadOnlyList<BossPhaseDefinition> Phases => phases ?? Array.Empty<BossPhaseDefinition>();
        /// <summary>What the boss does once at a health threshold, apart from its phases (DAI-28).</summary>
        public IReadOnlyList<BossLifeEventDefinition> LifeEvents => lifeEvents ?? Array.Empty<BossLifeEventDefinition>();

        public BossDefinition(
            string id,
            string displayName,
            int maxHealth,
            DiceSpec basicAttackDice,
            string chargedStrikeName,
            int chargedStrikeInterval,
            int chainTargets,
            params BossPhaseDefinition[] phases)
            : this(id, displayName, maxHealth, basicAttackDice, chargedStrikeName, chargedStrikeInterval, chainTargets, (string)null, phases)
        {
        }

        public BossDefinition(
            string id,
            string displayName,
            int maxHealth,
            DiceSpec basicAttackDice,
            string chargedStrikeName,
            int chargedStrikeInterval,
            int chainTargets,
            string quakeName,
            params BossPhaseDefinition[] phases)
        {
            if (!string.IsNullOrWhiteSpace(quakeName)) this.quakeName = quakeName;
            this.id = id;
            this.displayName = displayName;
            this.maxHealth = Mathf.Max(1, maxHealth);
            this.basicAttackDice = basicAttackDice;
            this.chargedStrikeName = chargedStrikeName;
            this.chargedStrikeInterval = Mathf.Max(1, chargedStrikeInterval);
            this.chainTargets = Mathf.Max(1, chainTargets);
            this.phases = phases ?? Array.Empty<BossPhaseDefinition>();
        }

        /// <summary>Sets the events by health and returns this same definition, for bosses built in code.</summary>
        public BossDefinition WithLifeEvents(params BossLifeEventDefinition[] events)
        {
            lifeEvents = events ?? Array.Empty<BossLifeEventDefinition>();
            return this;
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

        /// <summary>
        /// The slot's tooltip line, written from the effect and its amount. A slot that changes the multiplier says it
        /// as a share of <paramref name="baseMultiplier"/> (+5 on a base of ×10 reads "50%"), so the text follows the
        /// catalog when either value changes.
        /// </summary>
        public string Describe(int baseMultiplier)
        {
            if (effect == null) return "Sin efecto configurado.";
            bool rolled = effect.AmountMode == EffectAmountMode.RollTotal;
            string amount = rolled ? dice.Notation : effect.ResolveAmount(0).ToString();
            // The rules count the multiplier in points (+5); the player reads a share of the base (50%).
            string share = rolled
                ? amount
                : $"un {CombatCatalog.MultiplierPercent(effect.ResolveAmount(0), baseMultiplier)}%";

            const string when = "Al entrar o empezar tu turno aquí: ";
            switch (effect.Kind)
            {
                case CombatEffectKind.Damage:
                    return $"{when}{amount} de daño.";
                case CombatEffectKind.TrueDamage:
                    return $"{when}{amount} de daño (ignora escudo).";
                case CombatEffectKind.Heal:
                    return $"{when}cura {amount} PV.";
                case CombatEffectKind.Shield:
                    return $"{when}{amount} de escudo.";
                case CombatEffectKind.NextAttackBonus:
                    return $"{when}+{amount} a tu próximo ataque.";
                case CombatEffectKind.NextRollBonus:
                    return $"{when}+{amount} a tu próxima tirada.";
                case CombatEffectKind.NextRollMultiplier:
                    return $"{when}agrega {share} al multiplicador de tu próxima tirada de ataque o habilidad.";
                case CombatEffectKind.IncomingBossMultiplier:
                    return $"{when}quita {share} al multiplicador del próximo golpe del enemigo contra ti.";
                default:
                    return "Efecto especial al entrar o empezar tu turno aquí.";
            }
        }
    }

    /// <summary>
    /// One step of the glass cannon's damage ladder (DAI-33): a base roll (the sum of the 10d10, before items and the
    /// multiplier) of at most <see cref="MaxBaseTotal"/> deals <see cref="Damage"/> to the boss.
    /// </summary>
    [Serializable]
    public struct GlassCannonTier
    {
        [Tooltip("Tirada base máxima de este tramo: la suma de los dados, antes de objetos y de multiplicador.")]
        [SerializeField, Min(0)] private int maxBaseTotal;
        [Tooltip("Daño al jefe de este tramo.")]
        [SerializeField, Min(0)] private int damage;

        public int MaxBaseTotal => maxBaseTotal;
        public int Damage => damage;

        public GlassCannonTier(int maxBaseTotal, int damage)
        {
            this.maxBaseTotal = maxBaseTotal;
            this.damage = damage;
        }
    }

    /// <summary>
    /// The numbers of Cañón de cristal (DAI-33), edited on the item's definition in the catalog: when the shot fails and
    /// what each tier of base roll deals. The tiers go from the lowest roll to the highest; anything above the last one
    /// deals <see cref="TopDamage"/>.
    /// </summary>
    [Serializable]
    public sealed class GlassCannonRules
    {
        [Tooltip("Falla si el total modificado (caras + bonos, por el multiplicador) es igual o menor.")]
        [SerializeField, Min(0)] private int failThreshold = 500;
        [Tooltip("Tramos de daño, de la tirada base más baja a la más alta. Cada uno cubre hasta su tirada base máxima.")]
        [SerializeField] private GlassCannonTier[] tiers =
        {
            new GlassCannonTier(60, 150), new GlassCannonTier(70, 250), new GlassCannonTier(80, 350), new GlassCannonTier(90, 500)
        };
        [Tooltip("Daño con una tirada base por encima del último tramo.")]
        [SerializeField, Min(0)] private int topDamage = 700;

        public int FailThreshold => failThreshold;
        public IReadOnlyList<GlassCannonTier> Tiers => tiers ?? Array.Empty<GlassCannonTier>();
        public int TopDamage => topDamage;
        /// <summary>The least a hit deals: the first tier, or the top damage when there are no tiers.</summary>
        public int MinimumDamage => Tiers.Count > 0 ? Tiers[0].Damage : topDamage;
    }

    [Serializable]
    public sealed class CombatItemDefinition
    {
        [SerializeField] private CombatItemKind kind;
        [SerializeField] private string displayName;
        [SerializeField, Min(1)] private int startingUses;
        [Header("Cifras propias del objeto (solo las usa el objeto que las nombra)")]
        [Tooltip("Fragmento de luz: PV con los que sobrevive el héroe al golpe letal.")]
        [SerializeField, Min(1)] private int savedHealth = 10;
        [Tooltip("Un paso atrás: PV que cura a quien tiró, después de resolver la tirada.")]
        [SerializeField, Min(0)] private int healing = 100;
        [Tooltip("Cañón de cristal: cuándo falla y cuánto daña cada tramo.")]
        [SerializeField] private GlassCannonRules glassCannon = new GlassCannonRules();

        public CombatItemKind Kind => kind;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? DefaultDisplayName(kind) : displayName;
        public int StartingUses => Mathf.Max(1, startingUses);
        /// <summary>Fragmento de luz: the health it leaves a hero with.</summary>
        public int SavedHealth => Mathf.Max(1, savedHealth);
        /// <summary>Un paso atrás: the health it gives back once the roll resolves.</summary>
        public int Healing => Mathf.Max(0, healing);
        /// <summary>Cañón de cristal: its failure threshold and damage tiers.</summary>
        public GlassCannonRules GlassCannon => glassCannon ?? new GlassCannonRules();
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
                        return "Repite la tirada.";
                    case CombatItemKind.DarkSeal:
                        return "Duplica el multiplicador de la tirada.";
                    case CombatItemKind.LoadedDie:
                        return "Agrega +4 al resultado de tu dado.";
                    case CombatItemKind.Poison:
                        return "Resta 5 al resultado del próximo dado del jefe.";
                    case CombatItemKind.StepBack:
                        return $"Resta 10 al resultado de tu dado; después te curas {Healing} PV.";
                    case CombatItemKind.LightFragment:
                        return $"Salva a un héroe de un golpe letal: queda con {SavedHealth} PV e inmune ese turno.";
                    case CombatItemKind.ExtraTurn:
                        return "El héroe activo gana otra acción y otro movimiento este turno, y su recarga avanza.";
                    case CombatItemKind.GlassCannon:
                        return $"Tira 10d10. Más de {GlassCannon.FailThreshold}: de {GlassCannon.MinimumDamage} a {GlassCannon.TopDamage} de daño al jefe. Si no: 1d6 a todos los héroes.";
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
                    case CombatItemKind.ExtraTurn:
                        return CombatColorPalette.Utility;
                    case CombatItemKind.GlassCannon:
                        return CombatColorPalette.Damage;
                    default:
                        return Color.gray;
                }
            }
        }

        /// <summary>Needed by serialization: items saved before their numbers were data keep these defaults.</summary>
        public CombatItemDefinition() { }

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
                case CombatItemKind.ExtraTurn:
                    return "Turno extra";
                case CombatItemKind.GlassCannon:
                    return "Cañón de cristal";
                default:
                    return itemKind.ToString();
            }
        }
    }

}
