using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    public sealed class PendingRoll
    {
        private readonly IRollResolution _resolution;

        public HeroCombatantState Actor { get; }
        public string Purpose { get; }
        public DiceRoll Roll { get; }
        public AbilityDefinition Ability { get; }
        public bool ConsumesPrimaryAction { get; }
        public CombatPhase ReturnPhase { get; }
        public int HealAfterResolution { get; internal set; }
        public int Revision { get; internal set; }

        internal PendingRoll(
            HeroCombatantState actor,
            string purpose,
            DiceRoll roll,
            IRollResolution resolution,
            bool consumesPrimaryAction,
            CombatPhase returnPhase,
            AbilityDefinition ability = null)
        {
            Actor = actor;
            Purpose = purpose;
            Roll = roll;
            Ability = ability;
            _resolution = resolution;
            ConsumesPrimaryAction = consumesPrimaryAction;
            ReturnPhase = returnPhase;
        }

        internal void Resolve(CombatSession session)
        {
            _resolution.Resolve(session, this);
        }

        internal string BuildPreview(CombatSession session)
        {
            return _resolution.BuildPreview(session, this);
        }
    }

    public sealed class CombatSession
    {
        private readonly CombatCatalog _catalog;
        private readonly ICombatSpatialService _spatial;
        private readonly IRandomSource _random;
        private readonly IRandomSource _spatialRandom;
        private readonly IDiceRoller _dice;
        private readonly List<HeroCombatantState> _heroes = new List<HeroCombatantState>();
        private readonly List<HeroCombatantState> _turnOrder = new List<HeroCombatantState>();
        private readonly List<HeroCombatantState> _adjacentHeroes = new List<HeroCombatantState>(4);
        private readonly List<HeroCombatantState> _bossTargetCandidates = new List<HeroCombatantState>(3);
        private readonly List<HeroCombatantState> _bossExcludedTargets = new List<HeroCombatantState>(2);
        private readonly List<HeroCombatantState> _chainedTargets = new List<HeroCombatantState>(2);
        private readonly List<BossPhaseDefinition> _bossPhases = new List<BossPhaseDefinition>();
        private readonly CombatInventory _inventory = new CombatInventory();
        private readonly Dictionary<CombatItemKind, ICombatItemBehavior> _itemBehaviors;
        private readonly Dictionary<CombatPhase, ICombatState> _states;
        private readonly Queue<int> _pendingRewardMilestones = new Queue<int>();
        private readonly BossRewardMilestoneTracker _rewardMilestones = new BossRewardMilestoneTracker();
        private readonly ItemRewardOfferGenerator _rewardOffers;
        private readonly HashSet<CombatItemKind> _acquiredItemKinds = new HashSet<CombatItemKind>();

        private ICombatState _state;
        private IBossAbilityBehavior _bossAbilityBehavior;
        private int _heroTurnIndex;
        private int _bossActionBudget;
        private int _bossActionsExecuted;
        private BossIntent _bossOpeningIntent;
        private bool _bossOpeningIntentPending;
        private int _nextBossRollModifier;
        private bool _movementUsesBonus;
        private CombatPhase _movementReturnPhase;
        private ICombatItemBehavior _pendingConfirmationItem;
        private ICombatItemBehavior _pendingTargetItem;
        private CombatPhase _itemTargetReturnPhase;
        private CombatPhase _rewardReturnPhase;
        private bool _finishHeroAfterReward;
        private bool _firstRoundEffectPrepared;
        private int _initialRewardsAccepted;

        private const int InitialRewardCount = 3;

        public event Action<CombatEvent> EventRaised;
        public event Action<CombatPhase> PhaseChanged;

        public IReadOnlyList<HeroCombatantState> Heroes => _heroes;
        public IReadOnlyList<CombatItemKind> Items => _inventory.Items;
        public BossCombatantState Boss { get; private set; }
        public HeroCombatantState CurrentHero { get; private set; }
        public HeroCombatantState MovementHero { get; private set; }
        public PendingRoll PendingRoll { get; private set; }
        public CombatItemKind? PendingItemConfirmation => _pendingConfirmationItem?.Kind;
        public CombatItemKind? PendingTargetItem => _pendingTargetItem?.Kind;
        public ItemRewardOffer ActiveRewardOffer { get; private set; }
        public CombatPhase Phase => _state.Phase;
        public int Round { get; private set; }
        public int BossActionBudget => _bossActionBudget;
        public int BossActionsExecuted => _bossActionsExecuted;
        public int BossActionsRemaining => Mathf.Max(0, _bossActionBudget - _bossActionsExecuted);
        public int BossTurnNumber { get; private set; }
        public BossIntent BossIntent { get; private set; }
        public int PreviewBossActionBudget => Mathf.Max(1, CountLivingHeroes() - 1);
        public bool IsTerminal => Phase == CombatPhase.Victory || Phase == CombatPhase.Defeat;
        public bool CanCurrentHeroMove
            => (Phase == CombatPhase.PlayerAction || Phase == CombatPhase.PostAction)
               && CurrentHero != null
               && CurrentHero.IsAlive
               && CurrentHero.CanMoveThisTurn;
        public bool HasUsableItem
        {
            get
            {
                IReadOnlyList<CombatItemKind> items = _inventory.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    if (CanUseItem(items[i], out _)) return true;
                }

                return false;
            }
        }
        public bool ShouldSuggestEndTurn
            => Phase == CombatPhase.PostAction
               && !PendingItemConfirmation.HasValue
               && PendingRoll == null
               && !CanCurrentHeroMove
               && !HasUsableItem
               && !CanBeginBasicAttack(out _)
               && !CanBeginHeroAbility(out _);

        public bool CanBeginBasicAttack(out string reason)
        {
            return CanBeginPrimaryAction(out reason);
        }

        public bool CanBeginHeroAbility(out string reason)
        {
            if (!CanBeginPrimaryAction(out reason)) return false;

            AbilityDefinition ability = CurrentHero.Definition.Ability;
            if (ability == null)
            {
                reason = "Este héroe no tiene habilidad.";
                return false;
            }

            if (CurrentHero.AbilityCooldownRemaining > 0)
            {
                reason = $"{ability.DisplayName} estará lista en {CurrentHero.AbilityCooldownRemaining} turno(s).";
                return false;
            }

            if (ability.TargetPattern == CombatTargetPattern.AdjacentAllies)
            {
                _spatial.FillAdjacentAllies(CurrentHero, _adjacentHeroes);
                if (_adjacentHeroes.Count == 0)
                {
                    reason = "No hay aliados ortogonalmente adyacentes para la habilidad.";
                    return false;
                }
            }

            reason = string.Empty;
            return true;
        }

        public CombatSession(
            CombatCatalog catalog,
            ICombatSpatialService spatial,
            IRandomSource random,
            IDiceRoller diceRoller = null,
            IRandomSource spatialRandom = null,
            bool firstRoundEffectPrepared = false,
            IRandomSource rewardRandom = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _spatial = spatial ?? throw new ArgumentNullException(nameof(spatial));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _spatialRandom = spatialRandom ?? random;
            _dice = diceRoller ?? new SeededDiceRoller(random);
            _firstRoundEffectPrepared = firstRoundEffectPrepared;
            _itemBehaviors = CombatItemBehaviorFactory.Create();
            _rewardOffers = new ItemRewardOfferGenerator(_catalog.StartingItems, rewardRandom ?? random);
            _states = new Dictionary<CombatPhase, ICombatState>
            {
                { CombatPhase.Preparation, new PreparationCombatState() },
                { CombatPhase.PlayerAction, new PlayerActionCombatState() },
                { CombatPhase.RollDecision, new RollDecisionCombatState() },
                { CombatPhase.Movement, new MovementCombatState() },
                { CombatPhase.PostAction, new PostActionCombatState() },
                { CombatPhase.ItemTargeting, new ItemTargetingCombatState() },
                { CombatPhase.ItemReward, new ItemRewardCombatState() },
                { CombatPhase.BossTurn, new BossTurnCombatState() },
                { CombatPhase.Victory, new VictoryCombatState() },
                { CombatPhase.Defeat, new DefeatCombatState() }
            };
            _state = _states[CombatPhase.Preparation];
        }

        public CombatCommandResult Start(IReadOnlyList<HeroCombatantState> heroes, BossCombatantState boss)
        {
            if (Phase != CombatPhase.Preparation)
                return CombatCommandResult.Failure("El combate ya fue iniciado.");
            if (heroes == null || heroes.Count != 3)
                return CombatCommandResult.Failure("El combate requiere exactamente 3 héroes.");
            if (boss == null)
                return CombatCommandResult.Failure("No existe un jefe configurado.");
            if (!boss.IsAlive)
                return CombatCommandResult.Failure("El jefe configurado no está vivo.");

            var uniqueHeroes = new HashSet<HeroCombatantState>();
            var uniqueHeroIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < heroes.Count; i++)
            {
                HeroCombatantState hero = heroes[i];
                if (hero == null) return CombatCommandResult.Failure("La selección contiene un héroe inválido.");
                if (!hero.IsAlive) return CombatCommandResult.Failure("La selección contiene un héroe derrotado.");
                if (!uniqueHeroes.Add(hero)) return CombatCommandResult.Failure("La selección contiene héroes duplicados.");
                if (!uniqueHeroIds.Add(hero.Id)) return CombatCommandResult.Failure("La selección contiene definiciones de héroe duplicadas.");
            }

            _heroes.Clear();
            for (int i = 0; i < heroes.Count; i++) _heroes.Add(heroes[i]);

            Boss = boss;
            _bossAbilityBehavior = BossAbilityBehaviorFactory.Create(Boss.Definition.TimedAbilityKind);
            BuildBossPhases();
            _bossExcludedTargets.Clear();
            _chainedTargets.Clear();
            BossTurnNumber = 0;
            BossIntent = ResolveUpcomingBossIntent();
            _inventory.Clear();
            _pendingConfirmationItem = null;
            _pendingTargetItem = null;
            _pendingRewardMilestones.Clear();
            _rewardMilestones.Reset();
            _acquiredItemKinds.Clear();
            _initialRewardsAccepted = 0;
            ActiveRewardOffer = null;
            Publish(CombatEventType.Session, $"Comienza el combate contra {Boss.DisplayName} ({Boss.Health} PV).", target: Boss);
            for (int i = 0; i < _heroes.Count; i++)
            {
                HeroCombatantState hero = _heroes[i];
                Publish(
                    CombatEventType.Session,
                    $"{hero.DisplayName}: {hero.Health} PV, {hero.Definition.BasicAttackDice.Notation}, velocidad {hero.Speed}.",
                    hero);
            }

            OpenInitialReward();
            return CombatCommandResult.Success();
        }

        public CombatCommandResult Execute(ICombatCommand command)
        {
            if (command == null) return CombatCommandResult.Failure("Comando inválido.");
            if (_pendingConfirmationItem != null)
                return CombatCommandResult.Failure("Confirma o cancela el objeto seleccionado.");
            CombatCommandResult result = command.Execute(this);
            if (!result.Succeeded) Publish(CombatEventType.Warning, result.Error, CurrentHero);
            return result;
        }

        public CombatCommandResult ConfirmPendingRoll()
        {
            if (_pendingConfirmationItem != null)
                return CombatCommandResult.Failure("Confirma o cancela el objeto antes de aceptar la tirada.");
            if (Phase != CombatPhase.RollDecision || PendingRoll == null)
                return CombatCommandResult.Failure("No hay una tirada pendiente.");

            PendingRoll pending = PendingRoll;
            PendingRoll = null;
            Publish(CombatEventType.Roll, $"Resultado aceptado: {pending.Roll.Describe()}.", pending.Actor);
            pending.Resolve(this);

            if (pending.HealAfterResolution > 0 && pending.Actor.IsAlive)
                ApplyHealing(pending.Actor, pending.Actor, pending.HealAfterResolution);

            if (IsTerminal) return CombatCommandResult.Success();

            if (_pendingRewardMilestones.Count > 0)
            {
                _rewardReturnPhase = pending.ConsumesPrimaryAction ? CombatPhase.PostAction : pending.ReturnPhase;
                _finishHeroAfterReward = !pending.Actor.IsAlive;
                OpenNextMilestoneReward();
                return CombatCommandResult.Success();
            }

            if (!pending.Actor.IsAlive)
            {
                FinishHeroTurn();
                return CombatCommandResult.Success();
            }

            if (pending.ConsumesPrimaryAction) CompletePrimaryAction();
            else TransitionTo(pending.ReturnPhase);
            return CombatCommandResult.Success();
        }

        public CombatCommandResult CompleteMovement()
        {
            if (Phase != CombatPhase.Movement || CurrentHero == null)
                return CombatCommandResult.Failure("No hay un movimiento pendiente.");

            HeroCombatantState movingHero = MovementHero;
            if (movingHero == null || !movingHero.IsAlive)
                return CombatCommandResult.Failure("La unidad de movimiento ya no está disponible.");
            if (!movingHero.CommitMove())
                return CombatCommandResult.Failure("Esta carta ya se movió durante su turno.");

            Publish(
                CombatEventType.Movement,
                $"{movingHero.DisplayName} se mueve a {_spatial.GetLocation(movingHero)}.",
                CurrentHero,
                movingHero);

            if (_movementUsesBonus)
            {
                Publish(
                    CombatEventType.Item,
                    $"{movingHero.DisplayName} usa un movimiento adicional.",
                    CurrentHero,
                    movingHero);
            }

            MovementHero = null;
            _movementUsesBonus = false;
            ResolveSlotEffect(movingHero);
            if (IsTerminal) return CombatCommandResult.Success();
            if (!movingHero.IsAlive)
            {
                FinishHeroTurn();
                return CombatCommandResult.Success();
            }

            TransitionTo(_movementReturnPhase);

            return CombatCommandResult.Success();
        }

        public CombatCommandResult CancelMovement()
        {
            if (Phase != CombatPhase.Movement)
                return CombatCommandResult.Failure("No hay un movimiento pendiente.");
            Publish(
                CombatEventType.Movement,
                $"Movimiento de {MovementHero?.DisplayName ?? CurrentHero?.DisplayName} cancelado; la acción sigue disponible.",
                CurrentHero,
                MovementHero);
            MovementHero = null;
            _movementUsesBonus = false;
            TransitionTo(_movementReturnPhase);
            return CombatCommandResult.Success();
        }

        internal CombatCommandResult EndCurrentHeroTurn()
        {
            if (Phase != CombatPhase.PostAction)
                return CombatCommandResult.Failure("Primero debes completar la acción principal.");
            FinishHeroTurn();
            return CombatCommandResult.Success();
        }

        public CombatCommandResult ExecuteNextBossAction()
        {
            if (Phase != CombatPhase.BossTurn)
                return CombatCommandResult.Failure("No es el turno del jefe.");
            if (_bossActionsExecuted >= _bossActionBudget)
            {
                EndBossPhase();
                return CombatCommandResult.Success();
            }

            _bossActionsExecuted++;
            Publish(
                CombatEventType.Turn,
                $"Acción del jefe {_bossActionsExecuted}/{_bossActionBudget}.",
                Boss);

            bool usedAbility = false;
            if (_bossOpeningIntentPending)
            {
                _bossOpeningIntentPending = false;
                switch (_bossOpeningIntent.Kind)
                {
                    case BossIntentKind.Chain:
                    case BossIntentKind.TimedAbility:
                        if (_bossAbilityBehavior.CanExecute(Boss))
                            usedAbility = _bossAbilityBehavior.Execute(this, Boss);
                        if (!usedAbility) ResolveBossBasicAttack();
                        break;
                    case BossIntentKind.ChargedAttack:
                        ResolveBossChargedAttack();
                        break;
                    default:
                        ResolveBossBasicAttack();
                        break;
                }
            }
            else
            {
                ResolveBossBasicAttack();
            }

            Boss.CompleteAction(usedAbility);
            if (!IsTerminal)
                Publish(
                    CombatEventType.State,
                    $"Cooldown de {Boss.Definition.TimedAbilityName}: {Boss.AbilityCountdown} acción(es).",
                    Boss);

            if (!IsTerminal && _bossActionsExecuted >= _bossActionBudget)
            {
                EndBossPhase();
            }
            else if (!IsTerminal)
            {
                SetBossIntent(BuildBasicAttackIntent(), true);
            }
            return CombatCommandResult.Success();
        }

        public int GetItemUses(CombatItemKind item)
            => _inventory.GetUses(item);

        public bool CanUseItem(CombatItemKind item, out string reason)
        {
            if (_pendingConfirmationItem != null)
            {
                reason = "Ya hay un objeto esperando confirmación.";
                return false;
            }

            if (IsTerminal
                || (Phase != CombatPhase.PlayerAction
                    && Phase != CombatPhase.RollDecision
                    && Phase != CombatPhase.PostAction))
            {
                reason = "Los ítems solo pueden usarse durante el turno de un héroe.";
                return false;
            }

            if (CurrentHero == null || !CurrentHero.IsAlive)
            {
                reason = "No hay un héroe activo.";
                return false;
            }

            if (GetItemUses(item) <= 0)
            {
                reason = $"Ya no quedan usos de {GetItemName(item)}.";
                return false;
            }

            if (!_itemBehaviors.TryGetValue(item, out ICombatItemBehavior behavior))
            {
                reason = "Ese ítem no tiene un comportamiento configurado.";
                return false;
            }

            reason = behavior.Validate(this);
            return string.IsNullOrEmpty(reason);
        }

        public CombatCommandResult AcceptItemReward(int optionIndex)
        {
            if (Phase != CombatPhase.ItemReward || ActiveRewardOffer == null)
                return CombatCommandResult.Failure("No hay una recompensa esperando confirmación.");

            ItemRewardOffer offer = ActiveRewardOffer;
            if (offer.Options.Count == 0)
                return CombatCommandResult.Failure("La recompensa no contiene objetos.");

            if (offer.Rule == ItemRewardSelectionRule.GrantAll)
            {
                for (int i = 0; i < offer.Options.Count; i++)
                {
                    CombatItemDefinition definition = offer.Options[i];
                    GrantRewardItem(definition);
                }
            }
            else
            {
                if (optionIndex < 0 || optionIndex >= offer.Options.Count)
                    return CombatCommandResult.Failure("Selecciona uno de los tres objetos.");
                GrantRewardItem(offer.Options[optionIndex]);
            }

            ItemRewardSource source = offer.Source;
            ActiveRewardOffer = null;
            if (source == ItemRewardSource.CombatStart)
            {
                _initialRewardsAccepted += offer.Rule == ItemRewardSelectionRule.GrantAll
                    ? offer.Options.Count
                    : 1;
                if (_initialRewardsAccepted < InitialRewardCount)
                {
                    OpenNextInitialReward();
                    return CombatCommandResult.Success();
                }

                Publish(CombatEventType.ItemReward, $"Mano inicial completada con {InitialRewardCount} objetos.");
                BeginRound();
                return CombatCommandResult.Success();
            }

            if (_pendingRewardMilestones.Count > 0)
            {
                OpenNextMilestoneReward();
                return CombatCommandResult.Success();
            }

            if (_finishHeroAfterReward)
            {
                _finishHeroAfterReward = false;
                FinishHeroTurn();
            }
            else
            {
                TransitionTo(_rewardReturnPhase);
            }

            return CombatCommandResult.Success();
        }

        internal CombatCommandResult BeginBasicAttack()
        {
            if (!CanBeginBasicAttack(out string reason)) return CombatCommandResult.Failure(reason);

            DiceRoll roll = _dice.Roll(CurrentHero.Definition.BasicAttackDice);
            int attackBonus = CurrentHero.ConsumeNextAttackBonus();
            int rollBonus = CurrentHero.ConsumeNextRollBonus();
            if (attackBonus != 0) roll.AddModifier("Rabia", attackBonus);
            if (rollBonus != 0) roll.AddModifier("Casilla", rollBonus);
            return BeginPendingRoll("Ataque básico", roll, new BasicAttackResolution());
        }

        internal CombatCommandResult BeginHeroAbility()
        {
            if (!CanBeginHeroAbility(out string reason)) return CombatCommandResult.Failure(reason);
            AbilityDefinition ability = CurrentHero.Definition.Ability;
            IReadOnlyList<CombatantState> targets = ResolveTargets(CurrentHero, ability.TargetPattern);

            DiceRoll roll = _dice.Roll(ability.Dice);
            int rollBonus = CurrentHero.ConsumeNextRollBonus();
            if (rollBonus != 0) roll.AddModifier("Casilla", rollBonus);
            return BeginPendingRoll(ability.DisplayName, roll, new AbilityRollResolution(ability, targets), ability);
        }

        internal CombatCommandResult BeginMovement()
        {
            if (CurrentHero == null || !CurrentHero.IsAlive)
                return CombatCommandResult.Failure("No hay un héroe activo.");
            if (Phase != CombatPhase.PlayerAction && Phase != CombatPhase.PostAction)
                return CombatCommandResult.Failure("No hay un movimiento disponible en este momento.");
            if (CurrentHero.IsMovementLocked)
                return CombatCommandResult.Failure($"{CurrentHero.DisplayName} está encadenado y no puede moverse hasta recibir el ataque cargado.");
            if (!CurrentHero.CanMoveThisTurn)
                return CombatCommandResult.Failure("Esta carta ya se movió durante su turno.");

            _movementUsesBonus = CurrentHero.HasMovedThisTurn;
            _movementReturnPhase = Phase;
            MovementHero = CurrentHero;
            TransitionTo(CombatPhase.Movement);
            return CombatCommandResult.Success();
        }

        internal CombatCommandResult UseItem(CombatItemKind item)
        {
            if (!CanUseItem(item, out string invalidReason)) return CombatCommandResult.Failure(invalidReason);
            _pendingConfirmationItem = _itemBehaviors[item];
            Publish(
                CombatEventType.Prompt,
                $"Confirma si quieres usar {GetItemName(item)}.",
                CurrentHero);
            return CombatCommandResult.Success();
        }

        public CombatCommandResult ConfirmItemUse()
        {
            if (_pendingConfirmationItem == null)
                return CombatCommandResult.Failure("No hay un objeto esperando confirmación.");

            ICombatItemBehavior behavior = _pendingConfirmationItem;
            _pendingConfirmationItem = null;

            if (behavior.RequiresTarget)
            {
                _pendingTargetItem = behavior;
                _itemTargetReturnPhase = Phase;
                TransitionTo(CombatPhase.ItemTargeting);
                return CombatCommandResult.Success();
            }

            ApplyItem(behavior, CurrentHero);
            return CombatCommandResult.Success();
        }

        public CombatCommandResult CancelItemUse()
        {
            if (_pendingConfirmationItem == null)
                return CombatCommandResult.Failure("No hay un objeto esperando confirmación.");

            CombatItemKind item = _pendingConfirmationItem.Kind;
            _pendingConfirmationItem = null;
            Publish(
                CombatEventType.State,
                $"Uso de {GetItemName(item)} cancelado.",
                CurrentHero);
            return CombatCommandResult.Success();
        }

        public CombatCommandResult SelectItemTarget(int partyIndex)
        {
            if (!CanSelectItemTarget(partyIndex, out string invalidReason, out HeroCombatantState target))
                return CombatCommandResult.Failure(invalidReason);

            ICombatItemBehavior behavior = _pendingTargetItem;
            CombatPhase returnPhase = _itemTargetReturnPhase;
            _pendingTargetItem = null;
            ApplyItem(behavior, target);
            if (!IsTerminal && Phase == CombatPhase.ItemTargeting) TransitionTo(returnPhase);
            return CombatCommandResult.Success();
        }

        public bool CanSelectItemTarget(int partyIndex, out string reason)
            => CanSelectItemTarget(partyIndex, out reason, out _);

        public CombatCommandResult CancelItemTargeting()
        {
            if (Phase != CombatPhase.ItemTargeting || _pendingTargetItem == null)
                return CombatCommandResult.Failure("No hay una selección de objetivo pendiente.");

            _pendingTargetItem = null;
            TransitionTo(_itemTargetReturnPhase);
            return CombatCommandResult.Success();
        }

        private bool CanSelectItemTarget(
            int partyIndex,
            out string reason,
            out HeroCombatantState target)
        {
            target = null;
            if (Phase != CombatPhase.ItemTargeting || _pendingTargetItem == null)
            {
                reason = "No hay un ítem esperando objetivo.";
                return false;
            }

            for (int i = 0; i < _heroes.Count; i++)
            {
                if (_heroes[i].PartyIndex == partyIndex)
                {
                    target = _heroes[i];
                    break;
                }
            }

            if (target == null || !target.IsAlive)
            {
                reason = "Ese objetivo no está disponible.";
                return false;
            }

            reason = _pendingTargetItem.ValidateTarget(this, target);
            return string.IsNullOrEmpty(reason);
        }

        internal void ApplyDamage(CombatantState source, CombatantState target, int amount, DamageType type)
        {
            if (target == null || IsTerminal) return;
            int previousHealth = target.Health;
            bool releasedMovementLock = false;
            DamageResult result = DamageResolver.Apply(target, Mathf.Max(0, amount), type);

            if (result.PreventedByImmunity)
            {
                Publish(CombatEventType.Damage, $"{target.DisplayName} es inmune durante el resto del turno.", source, target);
                return;
            }

            var builder = new StringBuilder();
            builder.Append(source?.DisplayName ?? "El efecto").Append(" inflige ").Append(result.HealthLost).Append(" de daño a ").Append(target.DisplayName);
            if (result.Absorbed > 0) builder.Append(" (").Append(result.Absorbed).Append(" absorbido por escudo)");
            builder.Append($". PV {target.Health}/{target.MaxHealth}, escudo {target.Shield}.");
            Publish(CombatEventType.Damage, builder.ToString(), source, target, result.HealthLost);

            if (result.DeathPrevented)
                Publish(CombatEventType.Item, $"Fragmento de luz salva a {target.DisplayName} con 1 PV.", target, target, 1);

            if (result.Died)
            {
                if (target is HeroCombatantState fallenHero)
                    releasedMovementLock = fallenHero.ReleaseMovementLock();
                Publish(CombatEventType.Death, $"{target.DisplayName} ha caído.", source, target);
            }

            if (target == Boss && Boss.IsAlive)
            {
                EvaluateBossPhase();
                IReadOnlyList<int> crossed = _rewardMilestones.CaptureCrossings(
                    previousHealth,
                    Boss.Health,
                    Boss.MaxHealth);
                for (int i = 0; i < crossed.Count; i++) _pendingRewardMilestones.Enqueue(crossed[i]);
            }
            bool reachedTerminal = CheckTerminalState();
            if (releasedMovementLock && !reachedTerminal && Phase != CombatPhase.BossTurn)
            {
                PruneChainedTargets();
                SetBossIntent(ResolveUpcomingBossIntent(), true);
            }
        }

        internal void ApplyHealing(CombatantState source, CombatantState target, int amount)
        {
            int healed = DamageResolver.Heal(target, amount);
            Publish(
                CombatEventType.Heal,
                $"{target.DisplayName} recupera {healed} PV. PV {target.Health}/{target.MaxHealth}.",
                source,
                target,
                healed);
        }

        internal void ApplyShield(CombatantState source, CombatantState target, int amount)
        {
            int applied = DamageResolver.AddShield(target, amount);
            Publish(
                CombatEventType.Shield,
                $"{target.DisplayName} obtiene {applied} de escudo. Escudo total {target.Shield}.",
                source,
                target,
                applied);
        }

        internal void Publish(
            CombatEventType type,
            string message,
            CombatantState source = null,
            CombatantState target = null,
            int amount = 0,
            DiceSpec dice = default)
        {
            EventRaised?.Invoke(new CombatEvent(type, Round, message, source, target, amount, dice));
        }

        internal string BuildPlayerPrompt()
        {
            if (CurrentHero == null) return string.Empty;
            return $"Pasa el cursor sobre {CurrentHero.DisplayName} y elige una acción.";
        }

        internal string BuildRollPrompt()
        {
            return PendingRoll == null
                ? string.Empty
                : $"{PendingRoll.Purpose}: {PendingRoll.Roll.Describe()}.";
        }

        internal string BuildPostActionPrompt()
        {
            if (CurrentHero == null) return string.Empty;
            return $"{CurrentHero.DisplayName} completó su acción.";
        }

        internal string BuildItemTargetPrompt()
        {
            if (_pendingTargetItem == null) return string.Empty;
            var builder = new StringBuilder();
            builder.Append("Selecciona objetivo para ").Append(GetItemName(_pendingTargetItem.Kind)).Append(':');
            for (int i = 0; i < _heroes.Count; i++)
            {
                HeroCombatantState hero = _heroes[i];
                if (!hero.IsAlive) continue;
                builder.Append(" [").Append(hero.PartyIndex + 1).Append("] ").Append(hero.DisplayName);
            }

            builder.Append(". Usa CANCELAR para volver.");
            return builder.ToString();
        }

        internal string BuildItemRewardPrompt()
        {
            if (ActiveRewardOffer == null) return string.Empty;
            return $"{ActiveRewardOffer.Title}: {ActiveRewardOffer.Prompt}";
        }

        private CombatCommandResult BeginPendingRoll(
            string purpose,
            DiceRoll roll,
            IRollResolution resolution,
            AbilityDefinition ability = null)
        {
            PendingRoll = new PendingRoll(
                CurrentHero,
                purpose,
                roll,
                resolution,
                true,
                CombatPhase.PostAction,
                ability);
            Publish(CombatEventType.Roll, $"{CurrentHero.DisplayName} tira {roll.Describe()}.", CurrentHero);
            TransitionTo(CombatPhase.RollDecision);
            return CombatCommandResult.Success();
        }

        internal void BeginGlassCannonRoll()
        {
            CombatPhase returnPhase = Phase;
            DiceRoll roll = _dice.Roll(new DiceSpec(10, 10));
            PendingRoll = new PendingRoll(
                CurrentHero,
                "Cañón de cristal",
                roll,
                new GlassCannonResolution(),
                false,
                returnPhase);
            Publish(CombatEventType.Roll, $"Cañón de cristal: {roll.Describe()}.", CurrentHero);
            TransitionTo(CombatPhase.RollDecision);
        }

        internal void RerollPending()
        {
            _dice.Reroll(PendingRoll.Roll);
            PendingRoll.Revision++;
            Publish(CombatEventType.Roll, $"Nueva tirada: {PendingRoll.Roll.Describe()}.", CurrentHero);
        }

        internal void MultiplyPendingRoll(int multiplier, string label = null)
        {
            PendingRoll.Roll.Multiply(multiplier, label);
            Publish(CombatEventType.Roll, $"Tirada modificada: {PendingRoll.Roll.Describe()}.", CurrentHero);
        }

        internal void AddPendingRollModifier(string label, int amount)
        {
            PendingRoll.Roll.AddModifier(label, amount);
            Publish(CombatEventType.Roll, $"Tirada modificada: {PendingRoll.Roll.Describe()}.", CurrentHero);
        }

        internal void ConfigurePendingRoll(string label, int modifier, int minimum, int healing)
        {
            PendingRoll.Roll.AddModifier(label, modifier);
            PendingRoll.Roll.SetMinimum(minimum, label);
            PendingRoll.HealAfterResolution += Mathf.Max(0, healing);
            Publish(CombatEventType.Roll, $"Tirada modificada: {PendingRoll.Roll.Describe()}.", CurrentHero);
        }

        internal void AddNextBossRollModifier(int amount)
        {
            _nextBossRollModifier += amount;
        }

        private bool CanBeginPrimaryAction(out string reason)
        {
            if (Phase != CombatPhase.PlayerAction)
            {
                reason = "Ahora no puede elegirse una acción de héroe.";
                return false;
            }
            if (CurrentHero == null || !CurrentHero.IsAlive)
            {
                reason = "No hay un héroe activo.";
                return false;
            }
            if (Boss == null || !Boss.IsAlive)
            {
                reason = "El jefe ya fue derrotado.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private void OpenInitialReward()
        {
            _initialRewardsAccepted = 0;
            OpenNextInitialReward();
        }

        private void OpenNextInitialReward()
        {
            int step = _initialRewardsAccepted + 1;
            ActiveRewardOffer = _rewardOffers.CreateInitial(
                _acquiredItemKinds,
                step,
                InitialRewardCount);
            if (ActiveRewardOffer.Options.Count == 0)
            {
                Publish(CombatEventType.Warning, "No hay objetos configurados para la mano inicial.");
                ActiveRewardOffer = null;
                BeginRound();
                return;
            }

            Publish(
                CombatEventType.ItemReward,
                $"Elige tu objeto inicial {step}/{InitialRewardCount}.",
                CurrentHero);
            TransitionTo(CombatPhase.ItemReward);
        }

        private void OpenNextMilestoneReward()
        {
            if (_pendingRewardMilestones.Count == 0) return;
            int threshold = _pendingRewardMilestones.Dequeue();
            ItemRewardSource source = threshold == 75
                ? ItemRewardSource.Boss75
                : threshold == 50
                    ? ItemRewardSource.Boss50
                    : ItemRewardSource.Boss25;
            ActiveRewardOffer = _rewardOffers.Create(
                source,
                ItemRewardSelectionRule.ChooseOne,
                threshold,
                excludedKinds: _acquiredItemKinds);
            if (ActiveRewardOffer.Options.Count == 0)
            {
                Publish(CombatEventType.Warning, $"No hay objetos configurados para la recompensa del {threshold}%.");
                ActiveRewardOffer = null;
                if (_pendingRewardMilestones.Count > 0)
                {
                    OpenNextMilestoneReward();
                    return;
                }

                if (_finishHeroAfterReward)
                {
                    _finishHeroAfterReward = false;
                    FinishHeroTurn();
                }
                else
                {
                    TransitionTo(_rewardReturnPhase);
                }
                return;
            }

            Publish(
                CombatEventType.ItemReward,
                $"El jefe llegó al {threshold}% de vida. Elige una recompensa.",
                CurrentHero,
                Boss);
            TransitionTo(CombatPhase.ItemReward);
        }

        private void GrantRewardItem(CombatItemDefinition definition)
        {
            if (definition == null || !_acquiredItemKinds.Add(definition.Kind)) return;
            _inventory.Add(definition);
            Publish(
                CombatEventType.ItemReward,
                $"{definition.DisplayName} se agrega a la mano.",
                CurrentHero);
        }

        private string GetItemName(CombatItemKind kind)
        {
            IReadOnlyList<CombatItemDefinition> items = _catalog.StartingItems;
            for (int i = 0; i < items.Count; i++)
            {
                CombatItemDefinition item = items[i];
                if (item != null && item.Kind == kind) return item.DisplayName;
            }

            return kind.ToString();
        }

        private void ApplyItem(ICombatItemBehavior behavior, HeroCombatantState target)
        {
            if (!_inventory.TryConsume(behavior.Kind)) return;
            string targetText = target != null && target != CurrentHero ? $" sobre {target.DisplayName}" : string.Empty;
            Publish(
                CombatEventType.Item,
                $"{CurrentHero.DisplayName} usa {GetItemName(behavior.Kind)}{targetText}.",
                CurrentHero,
                target);
            behavior.Apply(this, target);
        }

        internal void ResolveGlassCannon(HeroCombatantState actor, int total)
        {
            if (actor == null || !actor.IsAlive) return;

            if (total <= 50)
            {
                DiceRoll backlash = _dice.Roll(new DiceSpec(1, 6));
                Publish(CombatEventType.Roll, $"El cañón falla. Retroceso compartido: {backlash.Describe()}.", actor);
                HeroCombatantState[] living = GetLivingHeroesSnapshot();
                for (int i = 0; i < living.Length && !IsTerminal; i++)
                    ApplyDamage(actor, living[i], backlash.Total, DamageType.Normal);
                return;
            }

            int damage = GlassCannonResolution.ResolveDamage(total);
            ApplyDamage(actor, Boss, damage, DamageType.Normal);
        }

        private void BeginRound()
        {
            if (CheckTerminalState()) return;
            Round++;
            Publish(CombatEventType.Round, $"RONDA {Round}.");

            if (Round == 1 && _firstRoundEffectPrepared)
            {
                _firstRoundEffectPrepared = false;
            }
            else
            {
                PublishRoundEffects(_spatial.SpawnRoundEffects(_catalog.SlotEffects, _spatialRandom));
            }

            _turnOrder.Clear();
            for (int i = 0; i < _heroes.Count; i++)
            {
                if (_heroes[i].IsAlive) _turnOrder.Add(_heroes[i]);
            }

            _turnOrder.Sort(CompareHeroes);
            _heroTurnIndex = -1;
            AdvanceToNextHero();
        }

        private void PublishRoundEffects(IReadOnlyList<SlotEffectSpawn> spawns)
        {
            int count = spawns?.Count ?? 0;
            for (int i = 0; i < count; i++)
            {
                SlotEffectSpawn spawn = spawns[i];
                if (!spawn.IsValid) continue;
                Publish(
                    CombatEventType.SlotEffect,
                    $"Casilla especial: {spawn.Effect.DisplayName} en {spawn.Location}. {spawn.Effect.Description}");
            }
        }

        private static int CompareHeroes(HeroCombatantState left, HeroCombatantState right)
        {
            int speed = right.Speed.CompareTo(left.Speed);
            return speed != 0 ? speed : left.PartyIndex.CompareTo(right.PartyIndex);
        }

        private void AdvanceToNextHero()
        {
            if (CheckTerminalState()) return;

            while (++_heroTurnIndex < _turnOrder.Count)
            {
                HeroCombatantState candidate = _turnOrder[_heroTurnIndex];
                if (!candidate.IsAlive) continue;

                CurrentHero = candidate;
                CurrentHero.BeginTurn();
                Publish(
                    CombatEventType.Turn,
                    $"Turno de {CurrentHero.DisplayName}. PV {CurrentHero.Health}/{CurrentHero.MaxHealth}, escudo {CurrentHero.Shield}.",
                    CurrentHero);
                ResolveSlotEffect(CurrentHero);
                if (IsTerminal) return;
                if (!CurrentHero.IsAlive) continue;
                TransitionTo(CombatPhase.PlayerAction);
                return;
            }

            CurrentHero = null;
            BeginBossPhase();
        }

        private void CompletePrimaryAction()
        {
            PendingRoll = null;
            if (CurrentHero == null || !CurrentHero.IsAlive)
            {
                FinishHeroTurn();
                return;
            }

            TransitionTo(CombatPhase.PostAction);
        }

        private void FinishHeroTurn()
        {
            PendingRoll = null;
            MovementHero = null;
            _pendingConfirmationItem = null;
            _pendingTargetItem = null;
            for (int i = 0; i < _heroes.Count; i++)
            {
                _heroes[i].ClearTurnProtection();
                _heroes[i].ClearBonusMoves();
            }

            AdvanceToNextHero();
        }

        private void BeginBossPhase()
        {
            if (CheckTerminalState()) return;
            int livingCount = CountLivingHeroes();
            _bossActionBudget = Mathf.Max(1, livingCount - 1);
            _bossActionsExecuted = 0;
            BossTurnNumber++;
            _bossExcludedTargets.Clear();
            PruneChainedTargets();
            _bossOpeningIntent = ResolveUpcomingBossIntent();
            _bossOpeningIntentPending = true;
            SetBossIntent(_bossOpeningIntent, true);
            TransitionTo(CombatPhase.BossTurn);
            Publish(
                CombatEventType.Turn,
                $"Turno {BossTurnNumber} de {Boss.DisplayName}: {_bossActionBudget} acción(es).",
                Boss);
        }

        private void EndBossPhase()
        {
            if (CheckTerminalState()) return;
            PruneChainedTargets();
            SetBossIntent(ResolveUpcomingBossIntent(), true);
            BeginRound();
        }

        private void ResolveBossBasicAttack()
        {
            DiceRoll roll = RollBossAttack(Boss.Definition.BasicAttackDice, "Ataque básico");
            if (Boss.ConsumeAreaAttack())
            {
                Publish(
                    CombatEventType.Ability,
                    $"{Boss.Definition.TimedAbilityName} golpea a todos los héroes vivos.",
                    Boss);
                ApplyBossDamageToAll(roll.Total);
                return;
            }

            HeroCombatantState target = SelectRandomLivingHero(_bossExcludedTargets);
            if (target != null) ApplyDamage(Boss, target, roll.Total, DamageType.Normal);
        }

        internal bool ResolveBossChainAbility()
        {
            FillBossTargetCandidates(null, false);
            int targetCount = Mathf.Min(Boss.MaxChainedTargets, _bossTargetCandidates.Count);
            if (targetCount <= 0) return false;

            Publish(
                CombatEventType.Ability,
                $"{Boss.DisplayName} usa {Boss.Definition.TimedAbilityName} y encadena {targetCount} objetivo(s).",
                Boss);

            for (int i = 0; i < targetCount; i++)
            {
                HeroCombatantState target = TakeRandomBossCandidate();
                if (target == null || !target.ApplyMovementLock()) continue;
                _chainedTargets.Add(target);
                _bossExcludedTargets.Add(target);
                Publish(
                    CombatEventType.BossIntent,
                    $"{target.DisplayName} queda encadenado: no puede moverse hasta que {Boss.DisplayName} ejecute su ataque cargado.",
                    Boss,
                    target);
            }

            return _bossExcludedTargets.Count > 0;
        }

        private void ResolveBossChargedAttack()
        {
            PruneChainedTargets();
            if (_chainedTargets.Count == 0)
            {
                ResolveBossBasicAttack();
                return;
            }

            Publish(
                CombatEventType.Ability,
                $"{Boss.DisplayName} libera su ataque cargado contra {_chainedTargets.Count} objetivo(s).",
                Boss);

            for (int i = _chainedTargets.Count - 1; i >= 0; i--)
            {
                HeroCombatantState target = _chainedTargets[i];
                _chainedTargets.RemoveAt(i);
                if (target == null) continue;
                if (!target.IsAlive)
                {
                    target.ReleaseMovementLock();
                    continue;
                }
                _bossExcludedTargets.Add(target);
                DiceRoll roll = RollBossAttack(Boss.Definition.ChargedAttackDice, "Ataque cargado");
                ApplyDamage(Boss, target, roll.Total, DamageType.Normal);
                target.ReleaseMovementLock();
                Publish(
                    CombatEventType.BossIntent,
                    $"Las cadenas de {target.DisplayName} se rompen después del impacto.",
                    Boss,
                    target);
                if (IsTerminal) break;
            }
        }

        internal void ResolveImmediateBossAreaAttack()
        {
            DiceRoll roll = RollBossAttack(Boss.Definition.BasicAttackDice, Boss.Definition.TimedAbilityName);
            ApplyBossDamageToAll(roll.Total);
        }

        private DiceRoll RollBossAttack(DiceSpec dice, string purpose)
        {
            DiceRoll roll = _dice.Roll(dice);
            if (Boss.AttackBonus != 0) roll.AddModifier("Fase", Boss.AttackBonus);
            if (_nextBossRollModifier != 0)
            {
                roll.AddModifier("Veneno", _nextBossRollModifier);
                _nextBossRollModifier = 0;
            }

            Publish(CombatEventType.Roll, $"{Boss.DisplayName} · {purpose}: {roll.Describe()}.", Boss, dice: dice);
            return roll;
        }

        private void ApplyBossDamageToAll(int amount)
        {
            HeroCombatantState[] living = GetLivingHeroesSnapshot();
            for (int i = 0; i < living.Length && !IsTerminal; i++)
                ApplyDamage(Boss, living[i], amount, DamageType.Normal);
        }

        private void ResolveSlotEffect(HeroCombatantState hero)
        {
            SlotEffectDefinition effect = _spatial.ConsumeEffect(hero);
            if (effect == null || effect.Effect == null) return;

            Publish(
                CombatEventType.SlotEffect,
                $"{hero.DisplayName} activa {effect.DisplayName}. {effect.Description}",
                hero,
                hero);

            int amount;
            if (effect.Effect.AmountMode == EffectAmountMode.RollTotal)
            {
                DiceRoll roll = _dice.Roll(effect.Dice);
                amount = roll.Total;
                Publish(CombatEventType.Roll, $"{effect.DisplayName}: {roll.Describe()}.", hero);
            }
            else
            {
                amount = effect.Effect.ResolveAmount(0);
            }

            CombatEffectResolver.Apply(this, hero, hero, effect.Effect.Kind, amount);
        }

        private IReadOnlyList<CombatantState> ResolveTargets(HeroCombatantState actor, CombatTargetPattern pattern)
        {
            var targets = new List<CombatantState>();
            switch (pattern)
            {
                case CombatTargetPattern.Self:
                    targets.Add(actor);
                    break;
                case CombatTargetPattern.Boss:
                    if (Boss != null && Boss.IsAlive) targets.Add(Boss);
                    break;
                case CombatTargetPattern.SelfAndBehind:
                    targets.Add(actor);
                    HeroCombatantState behind = _spatial.GetBehind(actor);
                    if (behind != null && behind.IsAlive && behind != actor) targets.Add(behind);
                    break;
                case CombatTargetPattern.AdjacentAllies:
                    _spatial.FillAdjacentAllies(actor, _adjacentHeroes);
                    for (int i = 0; i < _adjacentHeroes.Count; i++)
                    {
                        HeroCombatantState target = _adjacentHeroes[i];
                        if (target != null && target.IsAlive && target != actor) targets.Add(target);
                    }
                    break;
                case CombatTargetPattern.AllHeroes:
                    for (int i = 0; i < _heroes.Count; i++)
                    {
                        if (_heroes[i].IsAlive) targets.Add(_heroes[i]);
                    }
                    break;
            }

            return targets;
        }

        private void EvaluateBossPhase()
        {
            float healthRatio = Boss.Health / (float)Boss.MaxHealth;
            int nextIndex = Boss.PhaseIndex + 1;
            while (nextIndex < _bossPhases.Count && healthRatio <= _bossPhases[nextIndex].HealthThreshold)
            {
                BossPhaseDefinition phase = _bossPhases[nextIndex];
                if (Boss.ApplyPhase(nextIndex, phase))
                {
                    string phaseMessage = Boss.Definition.TimedAbilityKind == BossAbilityKind.ChainTargets
                        ? $"{Boss.DisplayName} entra en fase {nextIndex + 2}: {phase.DisplayName}. Ahora puede encadenar hasta {phase.ChainedTargetCount} héroe(s)."
                        : $"{Boss.DisplayName} entra en fase {nextIndex + 2}: {phase.DisplayName}. Bonus de ataque {phase.AttackBonus:+#;-#;0}.";
                    Publish(
                        CombatEventType.PhaseChange,
                        phaseMessage,
                        Boss);
                    if (Phase != CombatPhase.BossTurn) SetBossIntent(ResolveUpcomingBossIntent(), true);
                }
                nextIndex++;
            }
        }

        private void BuildBossPhases()
        {
            _bossPhases.Clear();
            IReadOnlyList<BossPhaseDefinition> configured = Boss.Definition.Phases;
            for (int i = 0; i < configured.Count; i++)
            {
                if (configured[i] != null) _bossPhases.Add(configured[i]);
            }

            _bossPhases.Sort((left, right) => right.HealthThreshold.CompareTo(left.HealthThreshold));
        }

        private bool CheckTerminalState()
        {
            if (Boss != null && !Boss.IsAlive)
            {
                ReleaseAllMovementLocks();
                PendingRoll = null;
                MovementHero = null;
                _pendingConfirmationItem = null;
                _pendingTargetItem = null;
                ActiveRewardOffer = null;
                _pendingRewardMilestones.Clear();
                _finishHeroAfterReward = false;
                _spatial.ClearEffects();
                TransitionTo(CombatPhase.Victory);
                return true;
            }

            if (Boss != null && CountLivingHeroes() == 0)
            {
                ReleaseAllMovementLocks();
                PendingRoll = null;
                MovementHero = null;
                _pendingConfirmationItem = null;
                _pendingTargetItem = null;
                ActiveRewardOffer = null;
                _pendingRewardMilestones.Clear();
                _finishHeroAfterReward = false;
                _spatial.ClearEffects();
                TransitionTo(CombatPhase.Defeat);
                return true;
            }

            return false;
        }

        private int CountLivingHeroes()
        {
            int count = 0;
            for (int i = 0; i < _heroes.Count; i++)
            {
                if (_heroes[i].IsAlive) count++;
            }
            return count;
        }

        private HeroCombatantState[] GetLivingHeroesSnapshot()
        {
            var living = new List<HeroCombatantState>();
            for (int i = 0; i < _heroes.Count; i++)
            {
                if (_heroes[i].IsAlive) living.Add(_heroes[i]);
            }
            return living.ToArray();
        }

        private BossIntent ResolveUpcomingBossIntent()
        {
            int chainedCount = CountLivingChainedTargets();
            if (chainedCount > 0)
            {
                var names = new StringBuilder();
                int addedNames = 0;
                for (int i = 0; i < _chainedTargets.Count; i++)
                {
                    HeroCombatantState target = _chainedTargets[i];
                    if (target == null || !target.IsAlive || !target.IsMovementLocked) continue;
                    if (addedNames > 0) names.Append(addedNames == chainedCount - 1 ? " y " : ", ");
                    names.Append(target.DisplayName);
                    addedNames++;
                }

                string targets = names.Length > 0 ? names.ToString() : "los héroes encadenados";
                return new BossIntent(
                    BossIntentKind.ChargedAttack,
                    "Ataque cargado",
                    $"Atacará a {targets} con {Boss.Definition.ChargedAttackDice.Notation}. Las cadenas se romperán después del impacto.",
                    Boss.Definition.ChargedAttackDice,
                    chainedCount);
            }

            if (Boss.IsAbilityReady)
            {
                if (Boss.Definition.TimedAbilityKind == BossAbilityKind.ChainTargets)
                {
                    int targetCount = Mathf.Min(Boss.MaxChainedTargets, CountLivingHeroes());
                    return new BossIntent(
                        BossIntentKind.Chain,
                        Boss.Definition.TimedAbilityName,
                        $"Gastará una acción para encadenar a {targetCount} héroe(s). No podrán moverse hasta recibir el ataque cargado del siguiente turno.",
                        default,
                        targetCount);
                }

                bool immediateArea = Boss.Definition.TimedAbilityKind == BossAbilityKind.ImmediateAreaAttack;
                string description = immediateArea
                    ? $"Ejecutará automáticamente {Boss.Definition.TimedAbilityName} con {Boss.Definition.BasicAttackDice.Notation} contra todos los héroes vivos."
                    : $"Ejecutará automáticamente {Boss.Definition.TimedAbilityName} al iniciar su turno.";
                return new BossIntent(
                    BossIntentKind.TimedAbility,
                    Boss.Definition.TimedAbilityName,
                    description,
                    Boss.Definition.BasicAttackDice,
                    immediateArea ? CountLivingHeroes() : 1);
            }

            return BuildBasicAttackIntent();
        }

        private BossIntent BuildBasicAttackIntent()
        {
            if (Boss.AreaAttackArmed)
            {
                return new BossIntent(
                    BossIntentKind.TimedAbility,
                    "Ataque de área preparado",
                    $"Su siguiente ataque con {Boss.Definition.BasicAttackDice.Notation} golpeará a todos los héroes vivos.",
                    Boss.Definition.BasicAttackDice,
                    CountLivingHeroes());
            }

            return new BossIntent(
                BossIntentKind.BasicAttack,
                "Ataque básico",
                $"Atacará objetivos aleatorios con {Boss.Definition.BasicAttackDice.Notation} por acción.",
                Boss.Definition.BasicAttackDice,
                1);
        }

        private void SetBossIntent(BossIntent intent, bool publish)
        {
            BossIntent = intent;
            if (publish)
                Publish(
                    CombatEventType.BossIntent,
                    $"Intención de {Boss.DisplayName}: {intent.DisplayName}. {intent.Description}",
                    Boss);
        }

        private int CountLivingChainedTargets()
        {
            int count = 0;
            for (int i = 0; i < _chainedTargets.Count; i++)
            {
                HeroCombatantState target = _chainedTargets[i];
                if (target != null && target.IsAlive && target.IsMovementLocked) count++;
            }
            return count;
        }

        private void PruneChainedTargets()
        {
            for (int i = _chainedTargets.Count - 1; i >= 0; i--)
            {
                HeroCombatantState target = _chainedTargets[i];
                if (target != null && target.IsAlive && target.IsMovementLocked) continue;
                if (target != null) target.ReleaseMovementLock();
                _chainedTargets.RemoveAt(i);
            }
        }

        private void ReleaseAllMovementLocks()
        {
            for (int i = 0; i < _heroes.Count; i++) _heroes[i].ReleaseMovementLock();
            _chainedTargets.Clear();
            _bossExcludedTargets.Clear();
        }

        private void FillBossTargetCandidates(List<HeroCombatantState> excluded, bool includeLocked)
        {
            _bossTargetCandidates.Clear();
            for (int i = 0; i < _heroes.Count; i++)
            {
                HeroCombatantState hero = _heroes[i];
                if (!hero.IsAlive || (!includeLocked && hero.IsMovementLocked)) continue;
                if (excluded != null && excluded.Contains(hero)) continue;
                _bossTargetCandidates.Add(hero);
            }
        }

        private HeroCombatantState TakeRandomBossCandidate()
        {
            if (_bossTargetCandidates.Count == 0) return null;
            int index = _random.NextInclusive(0, _bossTargetCandidates.Count - 1);
            int lastIndex = _bossTargetCandidates.Count - 1;
            HeroCombatantState result = _bossTargetCandidates[index];
            _bossTargetCandidates[index] = _bossTargetCandidates[lastIndex];
            _bossTargetCandidates.RemoveAt(lastIndex);
            return result;
        }

        private HeroCombatantState SelectRandomLivingHero(List<HeroCombatantState> excluded)
        {
            FillBossTargetCandidates(excluded, true);
            if (_bossTargetCandidates.Count == 0) FillBossTargetCandidates(null, true);
            return TakeRandomBossCandidate();
        }

        private void TransitionTo(CombatPhase phase)
        {
            if (_state.Phase == phase) return;
            _state.Exit(this);
            _state = _states[phase];
            PhaseChanged?.Invoke(phase);
            _state.Enter(this);
        }
    }

    internal interface ICombatState
    {
        CombatPhase Phase { get; }
        void Enter(CombatSession session);
        void Exit(CombatSession session);
    }

    internal abstract class CombatStateBase : ICombatState
    {
        public abstract CombatPhase Phase { get; }
        public abstract void Enter(CombatSession session);
        public virtual void Exit(CombatSession session) { }
    }

    internal sealed class PreparationCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.Preparation;
        public override void Enter(CombatSession session) { }
    }

    internal sealed class PlayerActionCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.PlayerAction;

        public override void Enter(CombatSession session)
        {
            session.Publish(CombatEventType.State, "Esperando acción del héroe.", session.CurrentHero);
            session.Publish(CombatEventType.Prompt, session.BuildPlayerPrompt(), session.CurrentHero);
        }
    }

    internal sealed class RollDecisionCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.RollDecision;

        public override void Enter(CombatSession session)
        {
            session.Publish(CombatEventType.State, "Ventana de modificación de dados.", session.CurrentHero);
            session.Publish(CombatEventType.Prompt, session.BuildRollPrompt(), session.CurrentHero);
        }
    }

    internal sealed class MovementCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.Movement;

        public override void Enter(CombatSession session)
        {
            session.Publish(
                CombatEventType.Prompt,
                $"Mueve a {session.MovementHero.DisplayName} a otra casilla libre. Escape cancela sin gastar el movimiento.",
                session.CurrentHero,
                session.MovementHero);
        }
    }

    internal sealed class PostActionCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.PostAction;

        public override void Enter(CombatSession session)
        {
            session.Publish(CombatEventType.State, "Ventana de ítems posterior a la acción.", session.CurrentHero);
            session.Publish(CombatEventType.Prompt, session.BuildPostActionPrompt(), session.CurrentHero);
        }
    }

    internal sealed class ItemTargetingCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.ItemTargeting;

        public override void Enter(CombatSession session)
        {
            session.Publish(CombatEventType.State, "Selección de objetivo de ítem.", session.CurrentHero);
            session.Publish(CombatEventType.Prompt, session.BuildItemTargetPrompt(), session.CurrentHero);
        }
    }

    internal sealed class ItemRewardCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.ItemReward;

        public override void Enter(CombatSession session)
        {
            session.Publish(CombatEventType.State, "Selección de objetos.", session.CurrentHero);
            session.Publish(CombatEventType.Prompt, session.BuildItemRewardPrompt(), session.CurrentHero);
        }
    }

    internal sealed class BossTurnCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.BossTurn;

        public override void Enter(CombatSession session)
        {
            session.Publish(CombatEventType.State, "Fase del jefe.", session.Boss);
        }
    }

    internal sealed class VictoryCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.Victory;

        public override void Enter(CombatSession session)
        {
            session.Publish(CombatEventType.Victory, $"VICTORIA: {session.Boss.DisplayName} ha sido derrotado.", target: session.Boss);
        }
    }

    internal sealed class DefeatCombatState : CombatStateBase
    {
        public override CombatPhase Phase => CombatPhase.Defeat;

        public override void Enter(CombatSession session)
        {
            session.Publish(CombatEventType.Defeat, "DERROTA: todos los héroes han caído.");
        }
    }
}
