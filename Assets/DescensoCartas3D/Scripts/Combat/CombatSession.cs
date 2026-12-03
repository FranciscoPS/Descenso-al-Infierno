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

        internal string BuildPreview(CombatSession session, int? projectedTotal = null)
        {
            return _resolution.BuildPreview(session, this, projectedTotal ?? Roll.Total);
        }
    }

    public sealed class CombatSession
    {
        private readonly CombatCatalog _catalog;
        private readonly ICombatSpatialService _spatial;
        private readonly IRandomSource _random;
        private readonly IRandomSource _spatialRandom;
        private readonly IDiceRoller _dice;
        private readonly bool _physicalPlayerRolls;
        private readonly bool _physicalBossRolls;
        private readonly List<HeroCombatantState> _heroes = new List<HeroCombatantState>();
        private readonly List<HeroCombatantState> _turnOrder = new List<HeroCombatantState>();
        private readonly List<HeroCombatantState> _adjacentHeroes = new List<HeroCombatantState>(4);
        private readonly List<BossPhaseDefinition> _bossPhases = new List<BossPhaseDefinition>();
        private readonly CombatInventory _inventory = new CombatInventory();
        private readonly Dictionary<CombatItemKind, ICombatItemBehavior> _itemBehaviors;
        private readonly Dictionary<CombatPhase, ICombatState> _states;
        private readonly Queue<int> _pendingRewardMilestones = new Queue<int>();
        private readonly BossRewardMilestoneTracker _rewardMilestones;
        private readonly ItemRewardOfferGenerator _rewardOffers;
        private readonly HashSet<CombatItemKind> _acquiredItemKinds = new HashSet<CombatItemKind>();

        private ICombatState _state;
        private int _heroTurnIndex;
        private int _bossActionBudget;
        private int _bossActionsExecuted;
        private bool _bossChainStepDone;
        // DAI-27: a phase that strikes the ground was entered and the strike is still owed (once per phase, however many thresholds one blow crosses).
        // DAI-43: it lands when the turn of the hero who entered the phase ends.
        private bool _quakePending;
        private int _quakeCardsOnSpecial;
        // DAI-43: the strike interrupts the round between two turns. The session sits in BossTurn with no hero until
        // the next PrepareNextBossAction resumes the round (the next hero, or the Judge's own turn). DAI-45: the entry
        // chain plays in the same interrupt, after the strike, or opens one on its own when there is no strike.
        private bool _quakeInterrupt;
        // DAI-45: a phase that chains on entry was entered and its chain is still owed (once, however many thresholds one
        // blow crosses).
        private bool _phaseChainPending;
        // DAI-28: events by health, apart from the phases, from the highest threshold down; each happens once. Their ground
        // strike is the same _quakePending as a phase's (one strike per turn) and their fires wait here, after it.
        private readonly List<BossLifeEventDefinition> _bossLifeEvents = new List<BossLifeEventDefinition>();
        private readonly Queue<BossLifeEventDefinition> _gavelsPending = new Queue<BossLifeEventDefinition>();
        private readonly List<int> _gavelPlan = new List<int>();
        private int _nextLifeEvent;
        private readonly List<QuakeSlot> _quakeSlots = new List<QuakeSlot>();
        private readonly List<HeroRelocation> _quakePlan = new List<HeroRelocation>();
        private int _nextBossRollModifier;
        // DAI-37: the reaction to the Judge's hit that is rolled but has not landed (a sub-state of BossTurn); null when closed.
        private BossReaction _reaction;
        private bool _resolvingBossAction;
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
        public PendingBossAction PendingBossAction { get; private set; }
        /// <summary>
        /// DAI-37: the reaction to the Judge's pending hit, open while the player may use items from the hand on it before
        /// it lands; null otherwise. A sub-state of <see cref="CombatPhase.BossTurn"/>: the phase never changes. It only
        /// exists for the current <see cref="PendingBossAction"/>: a reaction whose action went away reads as null.
        /// </summary>
        public BossReaction Reaction
            => _reaction != null && Phase == CombatPhase.BossTurn && _reaction.Pending == PendingBossAction ? _reaction : null;
        /// <summary>DAI-37: a reaction is open (<see cref="Reaction"/> is not null).</summary>
        public bool IsBossReactionOpen => Reaction != null;
        public CombatItemKind? PendingItemConfirmation => _pendingConfirmationItem?.Kind;
        public CombatItemKind? PendingTargetItem => _pendingTargetItem?.Kind;
        /// <summary>What the boss's next roll will get from items (Una pizca de veneno), shown on its plate until it lands.</summary>
        public int NextBossRollModifier => _nextBossRollModifier;
        public ItemRewardOffer ActiveRewardOffer { get; private set; }
        public CombatPhase Phase => _state.Phase;
        /// <summary>What every roll's multiplier starts at in this combat: the catalog's base (×10 in the game).</summary>
        public int BaseMultiplier => _catalog.BaseMultiplier;
        public int Round { get; private set; }
        public int BossActionBudget => _bossActionBudget;
        public int BossActionsExecuted => _bossActionsExecuted;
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
                    reason = "No hay aliados adyacentes.";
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
            IRandomSource rewardRandom = null,
            bool physicalPlayerRolls = false,
            bool physicalBossRolls = false)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _spatial = spatial ?? throw new ArgumentNullException(nameof(spatial));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _spatialRandom = spatialRandom ?? random;
            _dice = diceRoller ?? new SeededDiceRoller(random);
            _physicalPlayerRolls = physicalPlayerRolls;
            _physicalBossRolls = physicalBossRolls;
            _firstRoundEffectPrepared = firstRoundEffectPrepared;
            _itemBehaviors = CombatItemBehaviorFactory.Create();
            _rewardOffers = new ItemRewardOfferGenerator(_catalog.StartingItems, rewardRandom ?? random);
            _rewardMilestones = new BossRewardMilestoneTracker(_catalog.RewardThresholds);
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
            BuildBossPhases();
            BuildBossLifeEvents();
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
            if (!PendingRoll.Roll.IsResolved)
                return CombatCommandResult.Failure("Espera a que los dados se detengan.");

            PendingRoll pending = PendingRoll;
            PendingRoll = null;
            Publish(CombatEventType.Roll, $"Resultado aceptado: {pending.Roll.Describe()}.", pending.Actor);
            pending.Resolve(this);

            if (pending.HealAfterResolution > 0 && pending.Actor.IsAlive)
                ApplyHealing(pending.Actor, pending.Actor, pending.HealAfterResolution);

            if (IsTerminal) return CombatCommandResult.Success();

            if (_pendingRewardMilestones.Count > 0)
            {
                _rewardReturnPhase = pending.ConsumesPrimaryAction ? PhaseAfterPrimaryAction() : pending.ReturnPhase;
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
                $"Movimiento de {MovementHero?.DisplayName ?? CurrentHero?.DisplayName} cancelado; no se gastó el movimiento.",
                CurrentHero,
                MovementHero);
            MovementHero = null;
            _movementUsesBonus = false;
            TransitionTo(_movementReturnPhase);
            return CombatCommandResult.Success();
        }

        /// <summary>
        /// End the active hero's turn: after acting, or without acting at all (a hero may just move, or wait). Not in the
        /// middle of a roll, a movement or the choice of an item's hero.
        /// </summary>
        internal CombatCommandResult EndCurrentHeroTurn()
        {
            if (Phase != CombatPhase.PostAction && Phase != CombatPhase.PlayerAction)
                return CombatCommandResult.Failure("Ahora no se puede terminar el turno.");
            FinishHeroTurn();
            return CombatCommandResult.Success();
        }

        /// <summary>
        /// "Turno extra": the active hero gets one more turn's worth of play: one more main action and one more move, and
        /// its ability recharge advances a turn. Used after acting, the new action is there at once; used before, the hero
        /// acts and then gets to act again without ending the turn. What is not spent expires when the turn ends, and the
        /// turn order does not change.
        /// </summary>
        internal void GrantExtraTurn()
        {
            HeroCombatantState hero = CurrentHero;
            if (hero == null || !hero.IsAlive) return;
            hero.AdvanceAbilityRecharge();
            hero.AddBonusMove();
            Publish(CombatEventType.State, $"{hero.DisplayName} gana una acción y un movimiento más este turno.", hero);
            if (Phase == CombatPhase.PostAction) TransitionTo(CombatPhase.PlayerAction);
            else hero.AddExtraAction();
        }

        public CombatCommandResult ExecuteNextBossAction()
        {
            CombatCommandResult prepared = PrepareNextBossAction();
            if (!prepared.Succeeded || PendingBossAction == null) return prepared;
            return ResolvePendingBossAction(PendingBossAction);
        }

        public CombatCommandResult PrepareNextBossAction()
        {
            if (Phase != CombatPhase.BossTurn)
                return CombatCommandResult.Failure("No es el turno del jefe.");
            if (_resolvingBossAction)
                return CombatCommandResult.Failure("El jefe está resolviendo su acción.");
            if (PendingBossAction != null) return CombatCommandResult.Success();
            // DAI-43: the ground strike that ended a hero's turn is resolved, so the round resumes. If that hero
            // was the last one, the Judge's own turn begins in this same call and its first action is prepared below.
            // DAI-45: the entry chain still owed comes first, inside the same interrupt.
            if (_quakeInterrupt)
            {
                if (TryPreparePhaseEntryStep()) return CombatCommandResult.Success();
                _quakeInterrupt = false;
                AdvanceToNextHero();
                if (Phase != CombatPhase.BossTurn) return CombatCommandResult.Success();
            }
            // The ground strike and the entry chain normally end the turn of the hero who entered the phase
            // (FinishHeroTurn). A phase entered during the Judge's own turn would play them here as free steps
            // (ActionNumber 0); nothing does that today. DAI-28: the gavels of an event by health come after the strike.
            if (TryPreparePhaseEntryStep()) return CombatCommandResult.Success();
            if (_bossActionsExecuted >= _bossActionBudget)
            {
                // Chain turns close with a free step after every action: binding the next victims.
                // It costs no action (ActionNumber 0) and happens once per turn.
                if (Boss.IsChainTurn && !_bossChainStepDone && CountChainedHeroes() == 0)
                {
                    HeroCombatantState[] victims = SelectRandomUnchainedHeroes(Boss.ChainTargets);
                    if (victims.Length > 0)
                    {
                        PendingBossAction = new PendingBossAction(Boss, BossActionKind.Chain, victims, null,
                            "Encadenar", 0, 0);
                        return CombatCommandResult.Success();
                    }
                }
                EndBossPhase();
                return CombatCommandResult.Success();
            }

            // Strike turns open with the guaranteed hit on the chained sinners (one action, however
            // many are chained); everything else is a plain attack on a random living sinner.
            BossActionKind kind = BossActionKind.Attack;
            HeroCombatantState[] targets;
            if (_bossActionsExecuted == 0 && Boss.IsStrikeTurn && CountChainedHeroes() > 0)
            {
                kind = BossActionKind.ChargedStrike;
                targets = GetChainedHeroesSnapshot();
            }
            else
            {
                HeroCombatantState target = SelectRandomLivingHero();
                targets = target != null ? new[] { target } : Array.Empty<HeroCombatantState>();
            }

            DiceRoll roll = CreateBossAttackRoll();
            string purpose = kind == BossActionKind.ChargedStrike ? Boss.Definition.ChargedStrikeName : "Ataque básico";
            PendingBossAction = new PendingBossAction(Boss, kind, targets, roll, purpose,
                _bossActionsExecuted + 1, _nextBossRollModifier);
            return CombatCommandResult.Success();
        }

        public bool CompletePhysicalBossRoll(PendingBossAction pending, int revision, IReadOnlyList<int> faces)
        {
            if (!_physicalBossRolls || Phase != CombatPhase.BossTurn || _resolvingBossAction
                || pending == null || pending != PendingBossAction || pending.Roll == null
                || !pending.Roll.TrySetPhysicalFaces(revision, faces)) return false;
            Publish(CombatEventType.Roll, $"{pending.Actor.DisplayName}: resultado físico {pending.Roll.Describe()}.", pending.Actor);
            return true;
        }

        public CombatCommandResult ResolvePendingBossAction(PendingBossAction pending)
        {
            if (Phase != CombatPhase.BossTurn || _resolvingBossAction
                || pending == null || pending != PendingBossAction)
                return CombatCommandResult.Failure("La acción del jefe ya no está pendiente.");
            if (pending.Roll != null && !pending.Roll.IsResolved)
                return CombatCommandResult.Failure("Espera a que los dados del jefe se detengan.");

            // Clear before publishing: event handlers must never commit this impact twice.
            _resolvingBossAction = true;
            PendingBossAction = null;
            // DAI-37: resolving with a reaction still open closes it, so the game is never left stuck. Accepting first is the normal way.
            CloseBossReaction();
            bool chainStep = pending.Kind == BossActionKind.Chain;
            bool entryStep = pending.Kind == BossActionKind.Quake || pending.Kind == BossActionKind.Gavel;
            bool freeStep = chainStep || entryStep;
            if (chainStep) _bossChainStepDone = true;
            else if (!freeStep) _bossActionsExecuted++;
            try
            {
                if (!freeStep)
                    Publish(
                        CombatEventType.State,
                        $"Acción del jefe {_bossActionsExecuted}/{_bossActionBudget}.",
                        Boss);
                if (pending.Roll != null)
                {
                    _nextBossRollModifier -= pending.PoisonModifier;
                    Publish(CombatEventType.Roll, $"{Boss.DisplayName} tira {pending.Roll.Describe()}.", Boss);
                }

                switch (pending.Kind)
                {
                    case BossActionKind.Chain:
                        ApplyChains(pending);
                        break;
                    case BossActionKind.Quake:
                        ApplyQuake(pending);
                        break;
                    case BossActionKind.Gavel:
                        ApplyGavels(pending);
                        break;
                    case BossActionKind.ChargedStrike:
                        Publish(CombatEventType.State,
                            $"{Boss.DisplayName} descarga {Boss.Definition.ChargedStrikeName} sobre {DescribeTargets(pending.Targets)}.",
                            Boss);
                        ApplyPreparedBossDamage(pending);
                        ReleaseAllChains("Las cadenas se rompen.");
                        break;
                    default:
                        ApplyPreparedBossDamage(pending);
                        break;
                }

                // DAI-37: what the items used in the reaction heal after the impact, to the heroes still standing.
                ApplyHealsAfterImpact(pending);
            }
            finally { _resolvingBossAction = false; }

            // The turn ends after the last action unless the free chain step is still due. A strike that interrupts the
            // round (DAI-43) never closes a turn of the Judge: the next PrepareNextBossAction resumes the round. Neither does an
            // entry step (it is shown after resolving, before anything else happens) nor an action with entry steps still owed
            // (DAI-28): the next PrepareNextBossAction plays them and then closes the turn.
            if (!IsTerminal && !_quakeInterrupt && !entryStep && !OwesEntrySteps && _bossActionsExecuted >= _bossActionBudget
                && (chainStep || !Boss.IsChainTurn || _bossChainStepDone || CountChainedHeroes() > 0))
                EndBossPhase();
            return CombatCommandResult.Success();
        }

        /// <summary>
        /// DAI-37: the Judge's pending hit as it stands now, on every living target of the pending Attack or Charged strike:
        /// the damage after each hero's own Guardia, his shield, death ward and immunity, and what he is left with. Read-only:
        /// the roll, the heroes and the inventory do not change and no Guardia is spent. Empty when no rolled hit is pending.
        /// </summary>
        public IReadOnlyList<BossHitPreview> PreviewPendingBossHit()
        {
            var hits = new List<BossHitPreview>(3);
            PendingBossAction pending = PendingBossAction;
            if (pending != null && pending.Roll != null && pending.Roll.IsResolved) BossHitProjection.Fill(pending, hits);
            return hits;
        }

        /// <summary>
        /// DAI-37: the controller calls this once the Judge's roll is resolved and before the hit lands. Opens the reaction
        /// and returns true only when some item of the hand improves the hit (see <see cref="BossReaction"/>). False for a
        /// Chain or a Quake (no roll), an unresolved roll, outside BossTurn, while resolving, and for an action the player
        /// already accepted. Idempotent: with the reaction already open for this action it stays open, keeps the items
        /// already used and returns true even if nothing helps any more (the pause never ends by itself). Nothing is spent,
        /// rolled or applied by opening it; <see cref="ExecuteNextBossAction"/> never calls it.
        /// </summary>
        public bool TryOpenBossReaction()
        {
            PendingBossAction pending = PendingBossAction;
            if (Phase != CombatPhase.BossTurn || _resolvingBossAction || pending == null) return false;
            if ((pending.Kind != BossActionKind.Attack && pending.Kind != BossActionKind.ChargedStrike)
                || pending.Roll == null || !pending.Roll.IsResolved) return false;
            if (Reaction != null) return true;

            CloseBossReaction();
            if (pending.ReactionAccepted) return false;

            var reaction = new BossReaction(pending);
            reaction.Refresh(CollectReactionHand());
            if (!reaction.AnyItemHelps) return false;
            _reaction = reaction;
            return true;
        }

        /// <summary>
        /// DAI-37: starts using an item of the hand on the pending hit. It must be in the hand and help (see
        /// <see cref="BossReactionOption.Helps"/>). When several heroes can receive it the reaction waits for
        /// <see cref="SelectReactionHero"/>: picking him is the confirmation, as in a hero's turn. Otherwise it waits for
        /// <see cref="ConfirmReactionItem"/>, with the window that says what it will do. <see cref="CancelReactionItem"/> takes
        /// either back. Nothing is spent or changed yet.
        /// </summary>
        public CombatCommandResult UseReactionItem(CombatItemKind kind)
        {
            BossReaction reaction = Reaction;
            if (reaction == null)
                return CombatCommandResult.Failure("No hay un golpe del jefe esperando una decisión.");
            if (reaction.AwaitingHeroFor.HasValue)
                return CombatCommandResult.Failure($"Elige el héroe que recibirá {GetItemName(reaction.AwaitingHeroFor.Value)} o cancela la elección.");
            if (reaction.AwaitingConfirmationFor.HasValue)
                return CombatCommandResult.Failure("Ya hay un objeto esperando confirmación.");
            if (GetItemUses(kind) <= 0)
                return CombatCommandResult.Failure($"Ya no quedan usos de {GetItemName(kind)}.");

            BossReactionOption option = reaction.GetOption(kind);
            if (option == null)
                return CombatCommandResult.Failure($"{GetItemName(kind)} no sirve contra el golpe del jefe.");
            if (!option.Helps)
                return CombatCommandResult.Failure($"{GetItemName(kind)} no mejora este golpe.");

            if (option.NeedsHero && option.OnlyRecipient == null) reaction.AwaitingHeroFor = kind;
            else reaction.AwaitingConfirmationFor = kind;
            reaction.Touch();
            return CombatCommandResult.Success();
        }

        /// <summary>
        /// DAI-37: the player says yes to the item that waits for it. One use is spent, the Judge's roll (not the next one) and
        /// the hero who receives it are changed, an Item event is published and the reaction recomputes. The reaction stays open.
        /// </summary>
        public CombatCommandResult ConfirmReactionItem()
        {
            BossReaction reaction = Reaction;
            if (reaction == null || !reaction.AwaitingConfirmationFor.HasValue)
                return CombatCommandResult.Failure("No hay un objeto esperando confirmación.");

            CombatItemKind kind = reaction.AwaitingConfirmationFor.Value;
            return ApplyReactionItem(reaction, kind, reaction.GetOption(kind).OnlyRecipient);
        }

        /// <summary>
        /// DAI-37: chooses the hero (by party index) who receives the item that waits for one. Only a hero the item helps
        /// (see <see cref="BossReaction.AwaitingHeroCandidates"/>) is valid; on any other the choice stays open. Applies the
        /// item like <see cref="ConfirmReactionItem"/>.
        /// </summary>
        public CombatCommandResult SelectReactionHero(int partyIndex)
        {
            BossReaction reaction = Reaction;
            if (reaction == null || !reaction.AwaitingHeroFor.HasValue)
                return CombatCommandResult.Failure("No hay un objeto esperando héroe.");

            CombatItemKind kind = reaction.AwaitingHeroFor.Value;
            IReadOnlyList<HeroCombatantState> candidates = reaction.AwaitingHeroCandidates;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].PartyIndex == partyIndex) return ApplyReactionItem(reaction, kind, candidates[i]);
            }

            return CombatCommandResult.Failure($"{GetItemName(kind)} no puede ir a ese héroe.");
        }

        /// <summary>
        /// DAI-37: the item in use, waiting for its hero or for its confirmation, goes back to the hand: nothing is spent and the
        /// reaction stays open.
        /// </summary>
        public CombatCommandResult CancelReactionItem()
        {
            BossReaction reaction = Reaction;
            if (reaction == null || !reaction.ItemInUse.HasValue)
                return CombatCommandResult.Failure("No hay un objeto en uso que cancelar.");

            reaction.ReleaseItem();
            reaction.Touch();
            return CombatCommandResult.Success();
        }

        /// <summary>
        /// DAI-37: the player accepts the hit as it stands. Closes the reaction (the phase stays BossTurn) and remembers it for
        /// this action, so it never reopens for it. The controller then calls <see cref="ResolvePendingBossAction"/>,
        /// which applies the corrected roll once and then the heals queued for after the impact.
        /// </summary>
        public CombatCommandResult AcceptBossReaction()
        {
            BossReaction reaction = Reaction;
            if (reaction == null)
                return CombatCommandResult.Failure("No hay un golpe del jefe esperando una decisión.");

            reaction.Pending.ReactionAccepted = true;
            CloseBossReaction();
            return CombatCommandResult.Success();
        }

        /// <summary>DAI-37: closes the reaction (accepted, resolved, or its action went away). Safe to call when none is open.</summary>
        internal void CloseBossReaction()
        {
            if (_reaction == null) return;
            _reaction.Close();
            _reaction = null;
        }

        /// <summary>The items of the hand that react to a Judge's hit, each with its uses left and what it would do.</summary>
        private List<ReactionItem> CollectReactionHand()
        {
            IReadOnlyList<CombatItemKind> items = _inventory.Items;
            var hand = new List<ReactionItem>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                CombatItemKind kind = items[i];
                int uses = _inventory.GetUses(kind);
                if (uses <= 0 || !_itemBehaviors.TryGetValue(kind, out ICombatItemBehavior behavior) || !behavior.ReactsToBossHit)
                    continue;
                hand.Add(new ReactionItem(kind, uses, behavior.ReactionNeedsHero, behavior.DescribeReaction(this)));
            }

            return hand;
        }

        /// <summary>
        /// Spends one use of the item and applies what <see cref="ICombatItemBehavior.DescribeReaction"/> says to the pending
        /// hit: the roll part to the Judge's roll (never <c>_nextBossRollModifier</c>), the hero part to
        /// <paramref name="recipient"/>. The hit is not landed here: damage is applied once, by <see cref="ResolvePendingBossAction"/>.
        /// </summary>
        private CombatCommandResult ApplyReactionItem(BossReaction reaction, CombatItemKind kind, HeroCombatantState recipient)
        {
            reaction.ReleaseItem();
            if (!_inventory.TryConsume(kind))
                return CombatCommandResult.Failure($"Ya no quedan usos de {GetItemName(kind)}.");

            PendingBossAction pending = reaction.Pending;
            BossHitEffect effect = _itemBehaviors[kind].DescribeReaction(this);
            string itemName = GetItemName(kind);

            if (effect.RollModifier != 0) pending.Roll.AddModifier(effect.Label, effect.RollModifier);
            if (effect.RollMinimum > 0) pending.Roll.SetMinimum(effect.RollMinimum, effect.Label);
            if (recipient != null)
            {
                if (effect.WardHealth > 0) recipient.GrantDeathWard(effect.WardHealth);
                if (effect.HealAfterImpact > 0) pending.AddHealAfterImpact(recipient, effect.HealAfterImpact);
            }

            reaction.RecordUse(kind);
            reaction.Refresh(CollectReactionHand());

            HeroCombatantState user = reaction.UserOf(recipient);
            Publish(
                CombatEventType.Item,
                user != null
                    ? $"{user.DisplayName} usa {itemName} contra el golpe de {Boss.DisplayName}."
                    : $"Se usa {itemName} contra el golpe de {Boss.DisplayName}.",
                user,
                recipient);
            if (effect.ChangesRoll)
                Publish(CombatEventType.Roll, $"Tirada del jefe modificada: {pending.Roll.Describe()}.", Boss);
            if (recipient != null && effect.WardHealth > 0)
                Publish(
                    CombatEventType.Item,
                    $"{recipient.DisplayName} queda protegido hasta su próximo golpe letal: sobrevivirá con {effect.WardHealth} PV y será inmune al daño el resto del turno en que se active.",
                    recipient,
                    recipient);
            if (recipient != null && effect.HealAfterImpact > 0)
                Publish(
                    CombatEventType.Item,
                    $"{recipient.DisplayName} recuperará {effect.HealAfterImpact} PV después del impacto si sigue en pie.",
                    recipient,
                    recipient);
            return CombatCommandResult.Success();
        }

        /// <summary>The heals the reaction queued land once the whole hit has landed, on each hero still alive, unless the combat ended.</summary>
        private void ApplyHealsAfterImpact(PendingBossAction pending)
        {
            IReadOnlyList<KeyValuePair<HeroCombatantState, int>> heals = pending.HealsAfterImpact;
            for (int i = 0; i < heals.Count && !IsTerminal; i++)
            {
                HeroCombatantState hero = heals[i].Key;
                if (hero.IsAlive) ApplyHealing(hero, hero, heals[i].Value);
            }
        }

        public int GetItemUses(CombatItemKind item)
            => _inventory.GetUses(item);

        public bool CanUseItem(CombatItemKind item, out string reason)
        {
            if (PendingRoll != null && !PendingRoll.Roll.IsResolved)
            {
                reason = "Espera a que los dados se detengan.";
                return false;
            }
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

            DiceRoll roll = CreatePlayerRoll(CurrentHero.Definition.BasicAttackDice);
            int attackBonus = CurrentHero.ConsumeNextAttackBonus();
            int rollBonus = CurrentHero.ConsumeNextRollBonus();
            if (attackBonus != 0) roll.AddModifier("Pacto", attackBonus);
            if (rollBonus != 0) roll.AddModifier("Casilla", rollBonus);
            roll.AddMultiplier(CurrentHero.ConsumeNextRollMultiplier(), "Furia");
            return BeginPendingRoll("Ataque básico", roll, new BasicAttackResolution());
        }

        internal CombatCommandResult BeginHeroAbility()
        {
            if (!CanBeginHeroAbility(out string reason)) return CombatCommandResult.Failure(reason);
            AbilityDefinition ability = CurrentHero.Definition.Ability;
            IReadOnlyList<CombatantState> targets = ResolveTargets(CurrentHero, ability.TargetPattern);

            DiceRoll roll = CreatePlayerRoll(ability.Dice);
            int rollBonus = CurrentHero.ConsumeNextRollBonus();
            if (rollBonus != 0) roll.AddModifier("Casilla", rollBonus);
            roll.AddMultiplier(CurrentHero.ConsumeNextRollMultiplier(), "Furia");
            return BeginPendingRoll(ability.DisplayName, roll, new AbilityRollResolution(ability, targets), ability);
        }

        internal CombatCommandResult BeginMovement()
        {
            if (CurrentHero == null || !CurrentHero.IsAlive)
                return CombatCommandResult.Failure("No hay un héroe activo.");
            if (Phase != CombatPhase.PlayerAction && Phase != CombatPhase.PostAction)
                return CombatCommandResult.Failure("No hay un movimiento disponible en este momento.");
            if (CurrentHero.IsChained)
                return CombatCommandResult.Failure(ChainedMovementReason(CurrentHero));
            if (!CurrentHero.CanMoveThisTurn)
                return CombatCommandResult.Failure("Esta carta ya se movió durante su turno.");

            _movementUsesBonus = CurrentHero.HasMovedThisTurn;
            _movementReturnPhase = Phase;
            MovementHero = CurrentHero;
            TransitionTo(CombatPhase.Movement);
            return CombatCommandResult.Success();
        }

        /// <summary>
        /// Starts using an item. One that needs a hero goes straight to choosing it on the board: picking the hero is the
        /// confirmation. The rest wait for <see cref="ConfirmItemUse"/>, which shows what they will do first.
        /// </summary>
        internal CombatCommandResult UseItem(CombatItemKind item)
        {
            if (!CanUseItem(item, out string invalidReason)) return CombatCommandResult.Failure(invalidReason);
            ICombatItemBehavior behavior = _itemBehaviors[item];
            if (behavior.RequiresTarget)
            {
                _pendingTargetItem = behavior;
                _itemTargetReturnPhase = Phase;
                TransitionTo(CombatPhase.ItemTargeting);
                return CombatCommandResult.Success();
            }

            _pendingConfirmationItem = behavior;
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
            DamageResult result = DamageResolver.Apply(target, Mathf.Max(0, amount), type);

            if (result.PreventedByImmunity)
            {
                Publish(CombatEventType.Damage, $"{target.DisplayName} es inmune durante el resto del turno.",
                    source, target, preventedByImmunity: true);
                return;
            }

            var builder = new StringBuilder();
            builder.Append(source?.DisplayName ?? "El efecto").Append(" inflige ").Append(result.HealthLost).Append(" de daño a ").Append(target.DisplayName);
            if (result.Absorbed > 0) builder.Append(" (").Append(result.Absorbed).Append(" absorbido por escudo)");
            builder.Append($". PV {target.Health}/{target.MaxHealth}, escudo {target.Shield}.");
            Publish(CombatEventType.Damage, builder.ToString(), source, target, result.HealthLost, result.Absorbed);

            if (result.DeathPrevented)
                Publish(CombatEventType.Item, $"Fragmento de luz salva a {target.DisplayName} con {target.Health} PV: inmune al daño hasta que termine este turno.", target, target, target.Health);

            if (result.Died)
            {
                if (target is HeroCombatantState fallen) fallen.ReleaseChain();
                Publish(CombatEventType.Death, $"{target.DisplayName} ha caído.", source, target);
            }

            if (target == Boss && Boss.IsAlive)
            {
                EvaluateBossPhase();
                EvaluateBossLifeEvents();
                IReadOnlyList<int> crossed = _rewardMilestones.CaptureCrossings(
                    previousHealth,
                    Boss.Health,
                    Boss.MaxHealth);
                for (int i = 0; i < crossed.Count; i++) _pendingRewardMilestones.Enqueue(crossed[i]);
            }
            CheckTerminalState();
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
            int absorbedAmount = 0,
            bool preventedByImmunity = false,
            CombatEffectKind? effectKind = null)
        {
            EventRaised?.Invoke(new CombatEvent(type, Round, message, source, target, amount, absorbedAmount, preventedByImmunity, effectKind));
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
            DiceRoll roll = CreatePlayerRoll(new DiceSpec(10, 10));
            PendingRoll = new PendingRoll(
                CurrentHero,
                "Cañón de cristal",
                roll,
                new GlassCannonResolution(GetItemDefinition(CombatItemKind.GlassCannon).GlassCannon),
                false,
                returnPhase);
            Publish(CombatEventType.Roll, $"Cañón de cristal: {roll.Describe()}.", CurrentHero);
            TransitionTo(CombatPhase.RollDecision);
        }

        internal void RerollPending()
        {
            if (_physicalPlayerRolls) PendingRoll.Roll.BeginPhysicalRoll();
            else _dice.Reroll(PendingRoll.Roll);
            Publish(CombatEventType.Roll, $"Nueva tirada: {PendingRoll.Roll.Describe()}.", CurrentHero);
        }

        private DiceRoll CreatePlayerRoll(DiceSpec spec) => CreateRoll(spec, _physicalPlayerRolls);

        /// <summary>
        /// The one place the session makes a roll (DAI-33): attacks, abilities, the cannon, its backlash, slot effects and
        /// the Judge's attacks all leave here with the catalog's base multiplier. A physical roll waits for its faces; an
        /// automatic one comes from the dice roller already thrown.
        /// </summary>
        private DiceRoll CreateRoll(DiceSpec spec, bool physical)
        {
            DiceRoll roll;
            if (physical)
            {
                roll = new DiceRoll(spec);
                roll.BeginPhysicalRoll();
            }
            else roll = _dice.Roll(spec);
            roll.SetBaseMultiplier(_catalog.BaseMultiplier);
            return roll;
        }

        public bool CompletePhysicalRoll(PendingRoll pending, int revision, IReadOnlyList<int> faces)
        {
            if (!_physicalPlayerRolls || Phase != CombatPhase.RollDecision
                || pending == null || pending != PendingRoll
                || !pending.Roll.TrySetPhysicalFaces(revision, faces)) return false;
            Publish(CombatEventType.Roll, $"Resultado físico: {pending.Roll.Describe()}.", pending.Actor);
            return true;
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
            ActiveRewardOffer = _rewardOffers.Create(
                ItemRewardSource.BossHealthMilestone,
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

        /// <summary>The catalog's definition of an item, where its numbers live (Fragmento de luz, Un paso atrás, Cañón de cristal); a default one if the catalog does not list it.</summary>
        internal CombatItemDefinition GetItemDefinition(CombatItemKind kind)
        {
            IReadOnlyList<CombatItemDefinition> items = _catalog.StartingItems;
            for (int i = 0; i < items.Count; i++)
            {
                CombatItemDefinition item = items[i];
                if (item != null && item.Kind == kind) return item;
            }

            return new CombatItemDefinition(kind);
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

        internal void ResolveGlassCannon(HeroCombatantState actor, DiceRoll roll, GlassCannonRules rules)
        {
            if (actor == null || !actor.IsAlive) return;

            int damage = GlassCannonResolution.ResolveDamage(rules, roll.BaseTotal, roll.Total);
            if (damage == 0)
            {
                DiceRoll backlash = CreateRoll(new DiceSpec(1, 6), false);
                Publish(CombatEventType.Roll, $"El cañón falla. Retroceso compartido: {backlash.Describe()}.", actor);
                HeroCombatantState[] living = GetLivingHeroesSnapshot();
                for (int i = 0; i < living.Length && !IsTerminal; i++)
                    ApplyDamage(actor, living[i], backlash.Total, DamageType.Normal);
                return;
            }

            ApplyDamage(actor, Boss, damage, DamageType.Normal);
        }

        private void BeginRound()
        {
            if (CheckTerminalState()) return;
            Round++;
            Publish(CombatEventType.Round, $"RONDA {Round}.");

            // Special slots are rolled once here, before the first round; a round change never
            // rerolls them again. They do regenerate later, but only when the boss crosses a health
            // threshold and changes phase - that top-up is driven by CombatController once the
            // phase-change presentation finishes, not by the round counter.
            if (Round == 1)
            {
                if (_firstRoundEffectPrepared) _firstRoundEffectPrepared = false;
                else PublishRoundEffects(_spatial.SpawnRoundEffects(_catalog.SlotEffects, _spatialRandom));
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
                    $"Casilla especial: {spawn.Effect.DisplayName} en {spawn.Location}. {spawn.Effect.Describe(BaseMultiplier)}");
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

            TransitionTo(PhaseAfterPrimaryAction());
        }

        /// <summary>After a main action: back to choosing one when a "Turno extra" left one to spend, else the turn's leftovers.</summary>
        private CombatPhase PhaseAfterPrimaryAction()
            => CurrentHero != null && CurrentHero.ConsumeExtraAction() ? CombatPhase.PlayerAction : CombatPhase.PostAction;

        private void FinishHeroTurn()
        {
            PendingRoll = null;
            MovementHero = null;
            _pendingConfirmationItem = null;
            _pendingTargetItem = null;
            for (int i = 0; i < _heroes.Count; i++)
            {
                _heroes[i].ClearTurnImmunity();
                _heroes[i].ClearBonusMoves();
                _heroes[i].ClearExtraActions();
            }

            // DAI-43: the turn that entered a striking phase ends with the Judge's ground strike, after the reward
            // and the movement of that turn and before the next turn begins. DAI-45: a phase that chains on entry
            // chains right after the strike, or on its own when there is no strike.
            // DAI-28: the gavels of an event by health go between the strike and the chain.
            if (OwesEntrySteps && !CheckTerminalState() && TryPreparePhaseEntryStep())
            {
                BeginQuakeInterrupt();
                return;
            }

            AdvanceToNextHero();
        }

        /// <summary>
        /// The prepared strike (and the entry chain after it, DAI-45) is played in BossTurn with no current hero, without
        /// touching the Judge's turn: no actions spent. Only the entry chain restarts the charged-strike cycle. The
        /// controller presents each step like any boss step.
        /// </summary>
        private void BeginQuakeInterrupt()
        {
            _quakeInterrupt = true;
            CurrentHero = null;
            TransitionTo(CombatPhase.BossTurn);
        }

        private void BeginBossPhase()
        {
            if (CheckTerminalState()) return;
            int livingCount = CountLivingHeroes();
            _bossActionBudget = Mathf.Max(1, livingCount - 1);
            _bossActionsExecuted = 0;
            _bossChainStepDone = false;
            PendingBossAction = null;
            CloseBossReaction();
            Boss.BeginTurn();
            TransitionTo(CombatPhase.BossTurn);
            Publish(
                CombatEventType.Turn,
                $"Turno de {Boss.DisplayName}: {_bossActionBudget} acción(es).",
                Boss);
        }

        private void EndBossPhase()
        {
            if (CheckTerminalState()) return;
            // A ward triggered by the boss covers all its remaining attacks, then expires.
            for (int i = 0; i < _heroes.Count; i++) _heroes[i].ClearTurnImmunity();
            BeginRound();
        }

        private DiceRoll CreateBossAttackRoll()
        {
            DiceRoll roll = CreateRoll(Boss.AttackDice, _physicalBossRolls);
            roll.SetMultiplierPercent(Boss.MultiplierPercent);
            if (Boss.AttackBonus != 0) roll.AddModifier("Fase", Boss.AttackBonus);
            if (_nextBossRollModifier != 0)
                roll.AddModifier(PoisonItemBehavior.RollLabel, _nextBossRollModifier);
            return roll;
        }

        internal void ApplyPreparedBossDamage(PendingBossAction pending)
        {
            for (int i = 0; i < pending.Targets.Count && !IsTerminal; i++)
            {
                HeroCombatantState target = pending.Targets[i];
                if (!target.IsAlive) continue;
                // A Guardia only changes this hero's part of the strike and is spent when it lands. An immune hero
                // takes nothing from the strike, so he keeps it for the next one that can hurt him.
                int reduction = target.IsDamageImmune ? 0 : target.ConsumeIncomingBossReduction();
                int damage = reduction == 0 ? pending.Roll.Total : pending.Roll.TotalWithMultiplierSum(-reduction);
                if (reduction != 0)
                    Publish(CombatEventType.Ward, $"Guardia: {target.DisplayName} evita {pending.Roll.Total - damage} de daño del golpe.",
                        pending.Actor, target, pending.Roll.Total - damage, effectKind: CombatEffectKind.IncomingBossMultiplier);
                ApplyDamage(pending.Actor, target, damage, DamageType.Normal);
            }
        }

        /// <summary>
        /// Plans the ground strike (DAI-27): every living hero, chained ones included, gets a landing slot, after
        /// the hero's own movement (DAI-43). With no board slots to land on (or no way to give each a different one
        /// without using more special slots than the phase allows) the strike is dropped.
        /// </summary>
        private bool TryPrepareQuake()
        {
            _quakePending = false;
            var flyers = new List<HeroCombatantState>();
            for (int i = 0; i < _heroes.Count; i++)
                if (_heroes[i].IsAlive) flyers.Add(_heroes[i]);
            if (flyers.Count == 0) return false;

            _quakeSlots.Clear();
            _spatial.FillQuakeSlots(_quakeSlots);
            if (!BossQuakeRule.TryPlan(_quakeSlots, flyers, _quakeCardsOnSpecial, _random, _quakePlan)) return false;

            var order = new HeroRelocation[_quakePlan.Count];
            _quakePlan.CopyTo(order);
            var targets = new HeroCombatantState[order.Length];
            for (int i = 0; i < order.Length; i++) targets[i] = order[i].Hero;
            PendingBossAction = new PendingBossAction(Boss, BossActionKind.Quake, targets, null,
                Boss.Definition.QuakeName, 0, 0, order);
            return true;
        }

        /// <summary>A threshold was crossed and some of its free steps have not been played yet.</summary>
        private bool OwesEntrySteps => _quakePending || _gavelsPending.Count > 0 || _phaseChainPending;

        /// <summary>
        /// The next free step owed by a threshold just crossed: the ground strike first, then the gavels (DAI-28), then the entry
        /// chain of the phase (DAI-45). A step with nothing to do is dropped and the next one follows.
        /// </summary>
        private bool TryPreparePhaseEntryStep()
        {
            if (_quakePending && TryPrepareQuake()) return true;
            while (_gavelsPending.Count > 0)
                if (TryPrepareGavels(_gavelsPending.Dequeue())) return true;
            return _phaseChainPending && TryPrepareEntryChain();
        }

        /// <summary>
        /// Plans which slots the gavels break (DAI-28) with the cards already on the slots the strike gave them. The board keeps
        /// at least one empty slot per living hero. False when nothing can break.
        /// </summary>
        private bool TryPrepareGavels(BossLifeEventDefinition lifeEvent)
        {
            _quakeSlots.Clear();
            _spatial.FillQuakeSlots(_quakeSlots);
            if (!BossGavelRule.TryPlan(_quakeSlots, lifeEvent.GavelsPerSection, lifeEvent.GavelSpecialsPerSection,
                    CountLivingHeroes(), _random, _gavelPlan)) return false;
            PendingBossAction = new PendingBossAction(Boss, BossActionKind.Gavel, Array.Empty<HeroCombatantState>(), null,
                lifeEvent.GavelName, 0, 0, gavelSlots: _gavelPlan.ToArray());
            return true;
        }

        /// <summary>
        /// DAI-45: a phase that chains on entry restarts the charged-strike cycle, so the Judge's next turn opens with the
        /// strike. Whoever is already chained stays chained; random living sinners who are not are added until the phase's
        /// <see cref="BossCombatantState.ChainTargets"/> are bound. The step is free (ActionNumber 0) and only exists when
        /// somebody new is chained; the next turn is a strike turn either way.
        /// </summary>
        private bool TryPrepareEntryChain()
        {
            _phaseChainPending = false;
            Boss.ForceStrikeNextTurn();
            HeroCombatantState[] victims = SelectRandomUnchainedHeroes(Boss.ChainTargets - CountChainedHeroes());
            if (victims.Length == 0) return false;
            PendingBossAction = new PendingBossAction(Boss, BossActionKind.Chain, victims, null, "Encadenar", 0, 0);
            return true;
        }

        /// <summary>Applies the planned landings. No damage, no shields, no actions spent; chains stay on.</summary>
        private void ApplyQuake(PendingBossAction pending)
        {
            Publish(CombatEventType.State, $"{Boss.DisplayName} descarga {pending.Purpose}: las cartas salen despedidas.", Boss);
            if (!_spatial.Relocate(pending.Relocations))
            {
                Publish(CombatEventType.Warning, $"{pending.Purpose}: no se pudo recolocar las cartas.", Boss);
                return;
            }

            for (int i = 0; i < pending.Relocations.Count; i++)
            {
                HeroCombatantState hero = pending.Relocations[i].Hero;
                Publish(CombatEventType.BossQuake, $"{hero.DisplayName} cae en {_spatial.GetLocation(hero)}.", Boss, hero);
            }
        }

        /// <summary>Breaks the planned slots (DAI-28). No damage, no shields, no actions spent; a special one loses its effect for good.</summary>
        private void ApplyGavels(PendingBossAction pending)
        {
            int broken = _spatial.BreakSlots(pending.GavelSlots);
            if (broken <= 0) return;
            Publish(CombatEventType.BossGavel,
                $"{Boss.DisplayName} dicta {pending.Purpose}: {broken} casilla(s) rotas hasta el final del combate.{BossMultiplierNote}",
                Boss, amount: broken);
        }

        private void ApplyChains(PendingBossAction pending)
        {
            for (int i = 0; i < pending.Targets.Count; i++)
            {
                HeroCombatantState target = pending.Targets[i];
                if (target == null || !target.IsAlive) continue;
                target.Chain();
                Publish(
                    CombatEventType.Chain,
                    $"{Boss.DisplayName} encadena a {target.DisplayName}: no podrá moverse y recibirá {Boss.Definition.ChargedStrikeName} en el próximo turno del jefe.",
                    Boss,
                    target);
            }
        }

        private void ReleaseAllChains(string message)
        {
            bool released = false;
            for (int i = 0; i < _heroes.Count; i++) released |= _heroes[i].ReleaseChain();
            if (released && !string.IsNullOrEmpty(message)) Publish(CombatEventType.State, message, Boss);
        }

        public static string ChainedMovementReason(HeroCombatantState hero)
            => $"{hero.DisplayName} está encadenado y no puede moverse.";

        private static string DescribeTargets(IReadOnlyList<HeroCombatantState> targets)
        {
            if (targets == null || targets.Count == 0) return "nadie";
            if (targets.Count == 1) return targets[0].DisplayName;
            var builder = new StringBuilder();
            for (int i = 0; i < targets.Count; i++)
            {
                if (i > 0) builder.Append(i == targets.Count - 1 ? " y " : ", ");
                builder.Append(targets[i].DisplayName);
            }
            return builder.ToString();
        }

        private void ResolveSlotEffect(HeroCombatantState hero)
        {
            SlotEffectDefinition effect = _spatial.ConsumeEffect(hero);
            if (effect == null || effect.Effect == null) return;

            Publish(
                CombatEventType.SlotEffect,
                $"{hero.DisplayName} activa {effect.DisplayName}. {effect.Describe(BaseMultiplier)}",
                hero,
                hero);

            int amount;
            if (effect.Effect.AmountMode == EffectAmountMode.RollTotal)
            {
                DiceRoll roll = CreateRoll(effect.Dice, false);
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
                case CombatTargetPattern.SelfAndAdjacentAllies:
                    targets.Add(actor);
                    _spatial.FillAdjacentAllies(actor, _adjacentHeroes);
                    for (int i = 0; i < _adjacentHeroes.Count; i++)
                    {
                        HeroCombatantState target = _adjacentHeroes[i];
                        if (target != null && target.IsAlive && target != actor) targets.Add(target);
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
                    if (phase.QuakeOnEnter)
                    {
                        _quakePending = true;
                        _quakeCardsOnSpecial = phase.CardsOnSpecial;
                    }
                    if (phase.ChainOnEnter) _phaseChainPending = true;
                    Publish(
                        CombatEventType.PhaseChange,
                        $"{Boss.DisplayName} entra en fase {nextIndex + 2}: {phase.DisplayName}. Ataca con {phase.AttackDice.Notation} y encadena a {phase.ChainTargets}."
                        + BossMultiplierNote,
                        Boss);
                }
                nextIndex++;
            }
        }

        /// <summary>What the log adds to the steps that make the Judge's rolls worth more; empty while they are worth what they always were.</summary>
        private string BossMultiplierNote
            => Boss.MultiplierPercent > 0 ? $" Sus tiradas valen un {Boss.MultiplierPercent}% más." : string.Empty;

        /// <summary>
        /// DAI-28: marks as owed every event by health whose threshold was just reached, once per combat. A phase entered by the
        /// same blow shares its ground strike with them: there is only one.
        /// </summary>
        private void EvaluateBossLifeEvents()
        {
            float healthRatio = Boss.Health / (float)Boss.MaxHealth;
            for (; _nextLifeEvent < _bossLifeEvents.Count && healthRatio <= _bossLifeEvents[_nextLifeEvent].HealthThreshold; _nextLifeEvent++)
            {
                BossLifeEventDefinition lifeEvent = _bossLifeEvents[_nextLifeEvent];
                if (lifeEvent.Quake)
                {
                    _quakeCardsOnSpecial = _quakePending
                        ? Math.Min(_quakeCardsOnSpecial, lifeEvent.CardsOnSpecial)
                        : lifeEvent.CardsOnSpecial;
                    _quakePending = true;
                }
                if (lifeEvent.GavelsPerSection > 0) _gavelsPending.Enqueue(lifeEvent);
                Boss.RaiseMultiplierPercent(lifeEvent.MultiplierPercent);
            }
        }

        private void BuildBossLifeEvents()
        {
            _bossLifeEvents.Clear();
            _gavelsPending.Clear();
            _nextLifeEvent = 0;
            IReadOnlyList<BossLifeEventDefinition> configured = Boss.Definition.LifeEvents;
            for (int i = 0; i < configured.Count; i++)
            {
                if (configured[i] != null) _bossLifeEvents.Add(configured[i]);
            }

            _bossLifeEvents.Sort((left, right) => right.HealthThreshold.CompareTo(left.HealthThreshold));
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
                PendingRoll = null;
                PendingBossAction = null;
                CloseBossReaction();
                MovementHero = null;
                _pendingConfirmationItem = null;
                _pendingTargetItem = null;
                ActiveRewardOffer = null;
                _pendingRewardMilestones.Clear();
                _finishHeroAfterReward = false;
                _spatial.ClearEffects();
                ReleaseAllChains(null);
                TransitionTo(CombatPhase.Victory);
                return true;
            }

            if (Boss != null && CountLivingHeroes() == 0)
            {
                PendingRoll = null;
                PendingBossAction = null;
                CloseBossReaction();
                MovementHero = null;
                _pendingConfirmationItem = null;
                _pendingTargetItem = null;
                ActiveRewardOffer = null;
                _pendingRewardMilestones.Clear();
                _finishHeroAfterReward = false;
                _spatial.ClearEffects();
                ReleaseAllChains(null);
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

        private HeroCombatantState SelectRandomLivingHero()
        {
            HeroCombatantState[] living = GetLivingHeroesSnapshot();
            if (living.Length == 0) return null;
            return living[_random.NextInclusive(0, living.Length - 1)];
        }

        /// <summary>Up to <paramref name="count"/> distinct living heroes who are not chained yet, in party order.</summary>
        private HeroCombatantState[] SelectRandomUnchainedHeroes(int count)
        {
            var pool = new List<HeroCombatantState>(GetLivingHeroesSnapshot());
            pool.RemoveAll(hero => hero.IsChained);
            var chosen = new List<HeroCombatantState>(Mathf.Clamp(count, 0, pool.Count));
            while (chosen.Count < count && pool.Count > 0)
            {
                int index = _random.NextInclusive(0, pool.Count - 1);
                chosen.Add(pool[index]);
                pool.RemoveAt(index);
            }
            chosen.Sort((left, right) => left.PartyIndex.CompareTo(right.PartyIndex));
            return chosen.ToArray();
        }

        private int CountChainedHeroes()
        {
            int count = 0;
            for (int i = 0; i < _heroes.Count; i++)
                if (_heroes[i].IsAlive && _heroes[i].IsChained) count++;
            return count;
        }

        private HeroCombatantState[] GetChainedHeroesSnapshot()
        {
            var chained = new List<HeroCombatantState>();
            for (int i = 0; i < _heroes.Count; i++)
                if (_heroes[i].IsAlive && _heroes[i].IsChained) chained.Add(_heroes[i]);
            return chained.ToArray();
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

        // DAI-37: the reaction is a sub-state of this phase; leaving the phase leaves it.
        public override void Exit(CombatSession session)
        {
            session.CloseBossReaction();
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
