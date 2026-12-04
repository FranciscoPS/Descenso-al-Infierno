using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatController : MonoBehaviour
    {
        private static readonly ICombatCommand BasicAttack = new BasicAttackCommand();
        private static readonly ICombatCommand Ability = new AbilityCommand();
        private static readonly ICombatCommand Move = new MoveCommand();
        private static readonly ICombatCommand EndTurnAction = new EndTurnCommand();

        [SerializeField] private BoardManager3D board;
        [SerializeField] private TableInteractionController interaction;
        [SerializeField] private ReadyController readyController;
        [SerializeField] private CombatCatalog catalog;
        [SerializeField] private GameObject bossVisual;
        [SerializeField] private int randomSeed;
        [Tooltip("Dados justos (DAI-39): las caras salen de un mazo por tipo de dado, uno para los héroes y otro para el Juez. "
            + "Apagado, decide la física como antes. Se lee al empezar el combate.")]
        [SerializeField] private FairDiceSettings fairDice = new FairDiceSettings();
        [Tooltip("Duraciones de la presentación del combate (telegrafiado, proyectil, impacto, avisos...).")]
        [SerializeField] private CombatPacingProfile pacing = new CombatPacingProfile();

        private readonly List<Card3D> _selectedCards = new List<Card3D>(3);
        private readonly List<HeroCombatantState> _selectedHeroes = new List<HeroCombatantState>(3);

        private ReadyController _boundReady;
        private TableInteractionController _boundInteraction;
        private BoardCombatAdapter _spatial;
        private CombatSession _session;
        private Coroutine _bossRoutine;
        private IRandomSource _targetRandom;
        private IRandomSource _spatialRandom;
        private IRandomSource _rewardRandom;
        private IDiceRoller _diceRoller;
        private IRandomSource _launchRandom;
        private FairDiceDeck _heroDeck;
        private FairDiceDeck _bossDeck;
        private bool _sessionEventsBound;
        private bool _ownsCatalog;
        private bool _firstRoundEffectPrepared;
        private CombatPhaseBannerUI _phaseBanner;
        private CombatActionMenuUI _actionMenu;
        private SpecialSlotTooltipUI _slotTooltip;
        private StatusMarkTooltipUI _markTooltip;
        private CombatItemHandUI _itemHand;
        private CombatReactionNoticeUI _reactionNotice;
        private CombatItemOfferUI _itemOffer;
        private CombatRollUI _rollUI;
        private CombatItemConfirmationUI _itemConfirmation;
        private Card3D _turnCard;
        private CardTurnIndicator _turnIndicator;
        private CombatFeedbackVfx _feedback;
        private CombatDiceStageUI _bossDiceStage;
        private PendingBossAction _presentedBossAction;
        // The Judge's hit hangs in the air, or has no projectile to hang, and the player decides (DAI-37).
        private bool _reactionWaiting;
        private Coroutine _feedbackRoutine;
        private bool _bossPresentationActive;
        private bool _hideBossAfterFeedback;
        private bool _regenerateSlotEffectsAfterFeedback;
        private bool _lockedForSlotIntro;
        private bool _started;

        public event Action<CombatEvent> EventRaised;
        public event Action ViewStateChanged;

        public CombatSession Session => _session;

        /// <summary>
        /// The main menu sits over this table (MesaAuto, since 03-12-2026): until <see cref="StartPreparation"/> the plates
        /// stay hidden, the special slots are not dealt and the hero cards cannot be inspected. Set it before <c>Start</c>
        /// (<c>MainMenuIntro</c> does, in its <c>Awake</c>).
        /// </summary>
        public bool DeferPreparation { get; set; }

        /// <summary>
        /// Ends <see cref="DeferPreparation"/>: the plates appear and the special slots are dealt, as when a match starts
        /// without the menu. Does nothing when nothing was deferred.
        /// </summary>
        public void StartPreparation()
        {
            if (!DeferPreparation) return;
            DeferPreparation = false;
            // Called before Start: Start prepares as usual.
            if (!_started) return;
            InitializeCardStatusViews();
            PrepareFirstRoundEffect();
            _actionMenu?.SetInspectionEnabled(CanInspectHeroCards);
        }

        /// <summary>The catalog's base multiplier (×10 in the game), for the views that word a change to it as a share ("+50%").</summary>
        public int BaseMultiplier => catalog != null ? catalog.BaseMultiplier : CombatCatalog.DefaultBaseMultiplier;
        /// <summary>
        /// The Judge's reward thresholds (percent of his maximum health, highest first) as the catalog sets them, for the views that mark
        /// them (DAI-42). A new list on every read: keep it, do not poll it.
        /// </summary>
        public IReadOnlyList<int> RewardThresholds
            => catalog != null ? catalog.RewardThresholds : CombatCatalog.CreateDefaultRewardThresholds();
        public bool HasStarted => _session != null && _session.Phase != CombatPhase.Preparation;
        public bool IsPresentationBusy => _bossPresentationActive || (_feedback != null && _feedback.IsBusy)
                                          || (_rollUI != null && _rollUI.IsPresentingDice);
        /// <summary>
        /// DAI-37: the Judge's hit is held and waits for the player: the hand is open and only <see cref="AcceptReaction"/>
        /// lets it through. <see cref="IsPresentationBusy"/> stays true for everything else.
        /// </summary>
        public bool IsReactionPaused => _reactionWaiting && _session != null && _session.Reaction != null;
        public bool CanChoosePrimaryAction => !IsPresentationBusy && _session != null && _session.Phase == CombatPhase.PlayerAction;
        public Card3D ActiveCard => CanChoosePrimaryAction ? _spatial?.GetCard(_session.CurrentHero) : null;
        public Card3D CurrentHeroCard => _session != null ? _spatial?.GetCard(_session.CurrentHero) : null;
        public AbilityDefinition ActiveAbility => CanChoosePrimaryAction ? _session.CurrentHero?.Definition.Ability : null;
        public int ActiveAbilityCooldownRemaining
            => CanChoosePrimaryAction ? _session.CurrentHero?.AbilityCooldownRemaining ?? 0 : 0;
        public bool CanMoveActiveCard => !IsPresentationBusy && _session != null && _session.CanCurrentHeroMove;
        public bool HasActiveSlotEffect => _spatial != null && _spatial.HasActiveSlotEffect;
        /// <summary>The Judge's gavels have broken some slot of the board (DAI-28).</summary>
        public bool HasBrokenSlots => _spatial != null && _spatial.BrokenSlots.Count > 0;
        /// <summary>The pointer is on a mark or chip of a plate and its tooltip is open: the card and slot tooltips step aside (DAI-44).</summary>
        public bool IsExplainingMark => _markTooltip != null && _markTooltip.IsShowing;
        public IReadOnlyList<CombatItemDefinition> ItemDefinitions
            => catalog != null ? catalog.StartingItems : Array.Empty<CombatItemDefinition>();
        public bool CanInspectHeroCards
        {
            get
            {
                if (IsPresentationBusy) return false;
                if (_session == null) return catalog != null && !DeferPreparation;
                if (_session.IsTerminal) return false;
                return _session.Phase == CombatPhase.PlayerAction
                       || _session.Phase == CombatPhase.PostAction
                       || _session.Phase == CombatPhase.BossTurn;
            }
        }

        private void Awake()
        {
            if (pacing == null) pacing = new CombatPacingProfile();
            pacing.Apply();
            ResolveReferences();
            _feedback = GetComponent<CombatFeedbackVfx>();
            if (_feedback == null) _feedback = gameObject.AddComponent<CombatFeedbackVfx>();
            _feedback.Configure(this);
            CombatMonitorUI monitor = GetComponent<CombatMonitorUI>();
            if (monitor == null) monitor = gameObject.AddComponent<CombatMonitorUI>();
            monitor.Configure(this);
            _phaseBanner = GetComponent<CombatPhaseBannerUI>();
            if (_phaseBanner == null) _phaseBanner = gameObject.AddComponent<CombatPhaseBannerUI>();
            _phaseBanner.Configure(this);
            _actionMenu = GetComponent<CombatActionMenuUI>();
            if (_actionMenu == null) _actionMenu = gameObject.AddComponent<CombatActionMenuUI>();
            _actionMenu.Configure(this);
            _slotTooltip = GetComponent<SpecialSlotTooltipUI>();
            if (_slotTooltip == null) _slotTooltip = gameObject.AddComponent<SpecialSlotTooltipUI>();
            _slotTooltip.Configure(this);
            _markTooltip = GetComponent<StatusMarkTooltipUI>();
            if (_markTooltip == null) _markTooltip = gameObject.AddComponent<StatusMarkTooltipUI>();
            _markTooltip.Configure(this);
            _itemHand = GetComponent<CombatItemHandUI>();
            if (_itemHand == null) _itemHand = gameObject.AddComponent<CombatItemHandUI>();
            _itemHand.Configure(this);
            _reactionNotice = GetComponent<CombatReactionNoticeUI>();
            if (_reactionNotice == null) _reactionNotice = gameObject.AddComponent<CombatReactionNoticeUI>();
            _reactionNotice.Configure(this, _itemHand);
            _itemOffer = GetComponent<CombatItemOfferUI>();
            if (_itemOffer == null) _itemOffer = gameObject.AddComponent<CombatItemOfferUI>();
            _itemOffer.Configure(this);
            _rollUI = GetComponent<CombatRollUI>();
            if (_rollUI == null) _rollUI = gameObject.AddComponent<CombatRollUI>();
            _rollUI.Configure(this);
            _itemConfirmation = GetComponent<CombatItemConfirmationUI>();
            if (_itemConfirmation == null) _itemConfirmation = gameObject.AddComponent<CombatItemConfirmationUI>();
            _itemConfirmation.Configure(this, _reactionNotice);
        }

        private void OnEnable()
        {
            BindHostEvents();
            BindSessionEvents();
            RestoreSessionIntegration();
        }

        private void Start()
        {
            _started = true;
            Emit(CombatEventType.Session, "Sistema listo. Coloca 3 héroes y pulsa READY.");
            if (!DeferPreparation)
            {
                InitializeCardStatusViews();
                PrepareFirstRoundEffect();
            }
            if (readyController == null)
                Emit(CombatEventType.Warning, "No se encontró ReadyController en la escena.");
        }

        private void OnDisable()
        {
            if (_session != null && _session.Phase == CombatPhase.Movement)
            {
                interaction?.LockInteraction();
                if (_session.Phase == CombatPhase.Movement) _session.CancelMovement();
            }

            ClearTurnPresentation();
            _actionMenu?.SetInspectionEnabled(false);
            UnbindHostEvents();
            UnbindSessionEvents();
            // All of them, not one by one: FlyToImpact is nested in the boss routine and starts the held flight on its own, and
            // Unity does not document that stopping the outer routine stops those. Clear, below, ends the hold and brings the
            // speed back. The session keeps its open reaction, so enabling again presents the same hit.
            StopAllCoroutines();
            _bossRoutine = null;
            _feedbackRoutine = null;
            _reactionWaiting = false;
            _bossPresentationActive = false;
            if (_bossDiceStage != null) _bossDiceStage.Hide();
            _feedback?.Clear();
            FinalizeVictoryVisuals();
        }

        private void OnDestroy()
        {
            ClearTurnPresentation();
            if (_spatial != null) _spatial.ClearEffects();
            if (_ownsCatalog && catalog != null) Destroy(catalog);
            if (_bossDiceStage != null) Destroy(_bossDiceStage.gameObject);
        }

        private void OnValidate()
        {
            if (pacing == null) pacing = new CombatPacingProfile();
            if (Application.isPlaying) pacing.Apply();
        }

        public void Configure(
            BoardManager3D boardManager,
            TableInteractionController interactionController,
            ReadyController ready,
            CombatCatalog combatCatalog,
            GameObject boss)
        {
            bool rebind = Application.isPlaying && isActiveAndEnabled;
            if (rebind) UnbindHostEvents();

            board = boardManager;
            interaction = interactionController;
            readyController = ready;
            catalog = combatCatalog;
            bossVisual = boss;
            _ownsCatalog = false;
            ResolveReferences();
            if (_slotTooltip != null) _slotTooltip.Configure(this);
            if (Application.isPlaying) InitializeCardStatusViews();

            if (rebind) BindHostEvents();
        }

        public void HideItemUI()
        {
            _itemHand?.Hide();
            _reactionNotice?.Hide();
            _itemOffer?.Hide();
            _rollUI?.Hide();
            _itemConfirmation?.Hide();
        }

        public void ChooseBasicAttack()
        {
            ChooseBasicAttack(CurrentHeroCard);
        }

        public void ChooseAbility()
        {
            ChooseAbility(CurrentHeroCard);
        }

        public void ChooseMove()
        {
            ChooseMove(CurrentHeroCard);
        }

        public void ChooseBasicAttack(Card3D expectedCard)
        {
            if (!CanExecuteForCurrentHero(expectedCard, out string reason))
            {
                Report(CombatCommandResult.Failure(reason));
                return;
            }

            ExecuteRollAction(BasicAttack);
        }

        public void ChooseAbility(Card3D expectedCard)
        {
            if (!CanExecuteForCurrentHero(expectedCard, out string reason))
            {
                Report(CombatCommandResult.Failure(reason));
                return;
            }

            ExecuteRollAction(Ability);
        }

        public void ChooseMove(Card3D expectedCard)
        {
            if (!CanExecuteForCurrentHero(expectedCard, out string reason))
            {
                Report(CombatCommandResult.Failure(reason));
                return;
            }

            _session.Execute(Move);
        }

        public void UseItem(CombatItemKind item)
        {
            if (_session == null || IsPresentationBusy) return;
            Report(_session.Execute(new UseItemCommand(item)));
        }

        public void ConfirmRoll()
        {
            if (_session == null || IsPresentationBusy) return;
            // Anticipation is queued before the rules resolve so the wind-up plays
            // ahead of the damage, heal and shield beats the confirmation publishes.
            PendingRoll pending = _session.PendingRoll;
            if (pending != null && pending.Roll != null && pending.Roll.IsResolved
                && _session.Phase == CombatPhase.RollDecision && !_session.PendingItemConfirmation.HasValue)
                _feedback?.PresentRollCommitted(pending);
            Report(_session.ConfirmPendingRoll());
        }

        public void ConfirmItemUse()
        {
            if (_session == null || IsPresentationBusy) return;
            Report(_session.ConfirmItemUse());
        }

        public void CancelItemUse()
        {
            if (_session == null) return;
            Report(_session.CancelItemUse());
        }

        public void EndTurn()
        {
            if (_session == null || IsPresentationBusy) return;
            Report(_session.Execute(EndTurnAction));
        }

        public void SelectItemTarget(int partyIndex)
        {
            if (_session == null || IsPresentationBusy) return;
            Report(_session.SelectItemTarget(partyIndex));
        }

        public void CancelItemTargeting()
        {
            if (_session == null) return;
            Report(_session.CancelItemTargeting());
        }

        // DAI-37: the commands of the reaction. Putting an item in use, cancelling it and accepting publish no event, so each
        // command refreshes the views itself.

        /// <summary>
        /// Starts using an item of the hand on the Judge's hit that waits: the window that confirms it opens or, if several heroes
        /// can take it, their choice starts. Nothing is spent yet.
        /// </summary>
        public void UseReactionItem(CombatItemKind item)
        {
            if (!IsReactionPaused) return;
            Report(_session.UseReactionItem(item));
            RefreshPresentationState();
        }

        /// <summary>Uses the reaction item that waits for its confirmation.</summary>
        public void ConfirmReactionItem()
        {
            if (!IsReactionPaused) return;
            Report(_session.ConfirmReactionItem());
            RefreshPresentationState();
        }

        /// <summary>Gives the reaction item that waits for a hero to this one.</summary>
        public void SelectReactionHero(int partyIndex)
        {
            if (!IsReactionPaused) return;
            Report(_session.SelectReactionHero(partyIndex));
            RefreshPresentationState();
        }

        /// <summary>Puts the reaction item in use (waiting for its hero or its confirmation) back in the hand, unspent. The hit keeps waiting.</summary>
        public void CancelReactionItem()
        {
            if (!IsReactionPaused) return;
            Report(_session.CancelReactionItem());
            RefreshPresentationState();
        }

        /// <summary>Lets the Judge's hit through as it stands. Nothing else ends the reaction.</summary>
        public void AcceptReaction()
        {
            if (!IsReactionPaused) return;
            Report(_session.AcceptBossReaction());
            RefreshPresentationState();
        }

        public void AcceptItemReward(int optionIndex)
        {
            if (_session == null || IsPresentationBusy) return;
            Report(_session.AcceptItemReward(optionIndex));
        }

        public bool TryGetSlotEffect(BoardSlot slot, out SlotEffectDefinition effect)
        {
            if (_spatial != null) return _spatial.TryGetSlotEffect(slot, out effect);
            effect = null;
            return false;
        }

        public bool CanInspectCard(Card3D card)
        {
            if (card == null || catalog == null) return false;
            if (_session == null) return catalog.ResolveHero(card.CardKey) != null;
            HeroCombatantState hero = _spatial?.GetHero(card);
            return hero != null && hero.IsAlive;
        }

        public bool TryGetHero(Card3D card, out HeroCombatantState hero)
        {
            hero = _spatial?.GetHero(card);
            return hero != null;
        }

        public Transform GetCombatantVisual(CombatantState combatant)
        {
            if (combatant is HeroCombatantState hero) return _spatial?.GetCard(hero)?.transform;
            return combatant != null && combatant == _session?.Boss && bossVisual != null
                ? bossVisual.transform : null;
        }

        /// <summary>Status panel of a combatant, used by the feedback to time the bar drain.</summary>
        public CombatCardStatusUI GetStatusView(CombatantState combatant)
        {
            Transform visual = GetCombatantVisual(combatant);
            return visual != null ? visual.GetComponent<CombatCardStatusUI>() : null;
        }

        internal void RefreshPresentationState()
        {
            RefreshTurnPresentation();
            ViewStateChanged?.Invoke();
        }

        public AbilityDefinition GetAbility(Card3D card)
        {
            return GetHeroDefinition(card)?.Ability;
        }

        public HeroDefinition GetHeroDefinition(Card3D card)
        {
            if (TryGetHero(card, out HeroCombatantState hero)) return hero.Definition;
            return catalog != null ? catalog.ResolveHero(card != null ? card.CardKey : null) : null;
        }

        public int GetAbilityCooldown(Card3D card)
        {
            return TryGetHero(card, out HeroCombatantState hero) ? hero.AbilityCooldownRemaining : 0;
        }

        public bool CanMove(Card3D card, out string reason)
        {
            if (!CanExecuteForCurrentHero(card, out reason)) return false;
            if (_session.CanCurrentHeroMove)
            {
                reason = string.Empty;
                return true;
            }

            reason = _session.CurrentHero != null && _session.CurrentHero.IsChained
                ? CombatSession.ChainedMovementReason(_session.CurrentHero)
                : "Esta carta ya se movió durante su turno.";
            return false;
        }

        public bool CanAttack(Card3D card, out string reason)
        {
            if (!CanExecuteForCurrentHero(card, out reason)) return false;
            return _session.CanBeginBasicAttack(out reason);
        }

        public bool CanUseAbility(Card3D card, out string reason)
        {
            if (!CanExecuteForCurrentHero(card, out reason)) return false;
            return _session.CanBeginHeroAbility(out reason);
        }

        private void ExecuteRollAction(ICombatCommand command)
        {
            if (_session == null) return;
            Report(_session.Execute(command));
        }

        private bool CanExecuteForCurrentHero(Card3D card, out string reason)
        {
            if (IsPresentationBusy)
            {
                reason = "Espera a que termine la animación de la acción.";
                return false;
            }
            if (_session == null || _spatial == null || _session.CurrentHero == null)
            {
                reason = "No hay un héroe activo.";
                return false;
            }

            if (_spatial.GetCard(_session.CurrentHero) != card)
            {
                reason = "No es el turno de esta carta.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private void ResolveReferences()
        {
            if (board == null) board = FindAnyObjectByType<BoardManager3D>();
            if (interaction == null) interaction = FindAnyObjectByType<TableInteractionController>();
            if (readyController == null) readyController = FindAnyObjectByType<ReadyController>();
            if (bossVisual == null)
            {
                GameObject found = GameObject.Find("Jefe");
                if (found == null) found = GameObject.Find("Boss");
                bossVisual = found;
            }

            if (catalog != null) return;
            catalog = Resources.Load<CombatCatalog>("CombatData/DefaultCombatCatalog");
            if (catalog != null) return;
            catalog = CombatCatalog.CreateRuntimeDefaults();
            _ownsCatalog = true;
        }

        private void EnsureRandomStreams()
        {
            if (_targetRandom != null && _spatialRandom != null && _rewardRandom != null && _diceRoller != null
                && _launchRandom != null) return;
            int seed = randomSeed == 0 ? CombatRandomSeed.FromSystemEntropy() : randomSeed;
            _targetRandom = new SystemRandomSource(MixSeed(seed, 1));
            _spatialRandom = new SystemRandomSource(MixSeed(seed, 2));
            _rewardRandom = new SystemRandomSource(MixSeed(seed, 4));
            // DAI-39: stream 5 seeds every physical launch; 6 and 7 are the decks, one per side so the Judge's
            // throws never thin the heroes' pile. Stream 3 stays the free automatic dice when fair dice are off.
            _launchRandom = new SystemRandomSource(MixSeed(seed, 5));
            if (fairDice == null) fairDice = new FairDiceSettings();
            if (fairDice.enabled)
            {
                _heroDeck = new FairDiceDeck(new SystemRandomSource(MixSeed(seed, 6)), fairDice.copiesPerFace, fairDice.repeatWeight);
                _bossDeck = new FairDiceDeck(new SystemRandomSource(MixSeed(seed, 7)), fairDice.copiesPerFace, fairDice.repeatWeight);
                _diceRoller = new FairDiceRoller(_heroDeck);
            }
            else
            {
                _heroDeck = null;
                _bossDeck = null;
                _diceRoller = new SeededDiceRoller(new SystemRandomSource(MixSeed(seed, 3)));
            }
        }

        /// <summary>
        /// The plan of one physical throw (DAI-39): a launch seed from its own stream and, with fair dice on, one card
        /// per die from the deck of whoever throws. With fair dice off it brings no faces and the physics decides.
        /// </summary>
        public DiceThrowPlan PlanThrow(DiceSpec spec, bool bossThrow)
        {
            EnsureRandomStreams();
            return new DiceThrowPlan(_launchRandom.NextInclusive(1, int.MaxValue - 1),
                (bossThrow ? _bossDeck : _heroDeck)?.Draw(spec));
        }

        private void PrepareFirstRoundEffect()
        {
            if (_session != null || _firstRoundEffectPrepared || board == null || catalog == null) return;
            EnsureRandomStreams();
            EnsureSpatial();
            IReadOnlyList<SlotEffectSpawn> spawns = _spatial.SpawnRoundEffects(catalog.SlotEffects, _spatialRandom);
            _firstRoundEffectPrepared = spawns.Count > 0;
            for (int i = 0; i < spawns.Count; i++)
            {
                SlotEffectSpawn spawn = spawns[i];
                if (!spawn.IsValid) continue;
                Emit(
                    CombatEventType.SlotEffect,
                    $"Casilla especial: {spawn.Effect.DisplayName} en {spawn.Location}. {spawn.Effect.Describe(BaseMultiplier)}");
            }
        }

        private void EnsureSpatial()
        {
            if (_spatial != null) return;
            _spatial = new BoardCombatAdapter(board);
            _spatial.SlotEffectSpawned += OnSlotEffectSpawned;
        }

        private void OnSlotEffectSpawned(BoardSlot slot, SlotEffectDefinition effect)
        {
            if (_session == null && interaction != null && _feedback != null && !_lockedForSlotIntro)
            {
                // Before READY the special slots are dealt one by one and the camera visits each:
                // cards cannot be placed until the presentation ends (WaitForFeedback unlocks them).
                _lockedForSlotIntro = true;
                interaction.LockInteraction();
            }
            if (_feedback != null)
            {
                _feedback.PresentSlotSpawn(slot, effect);
                EnsureFeedbackWait();
            }
            else slot.SetSpecialEffectColor(effect.Color);
        }

        /// <summary>Tops up special slots after a boss phase change finishes presenting, filling only
        /// the grids that need it (see <see cref="BoardCombatAdapter.RegenerateSlotEffects"/>).</summary>
        private void RegenerateSlotEffects()
        {
            if (_spatial == null || catalog == null) return;
            IReadOnlyList<SlotEffectSpawn> spawns = _spatial.RegenerateSlotEffects(catalog.SlotEffects, _spatialRandom);
            for (int i = 0; i < spawns.Count; i++)
            {
                SlotEffectSpawn spawn = spawns[i];
                if (!spawn.IsValid) continue;
                Emit(
                    CombatEventType.SlotEffect,
                    $"Casilla especial: {spawn.Effect.DisplayName} reaparece en {spawn.Location}. {spawn.Effect.Describe(BaseMultiplier)}");
            }
        }

        internal static int MixSeed(int seed, int stream)
        {
            int mixed = unchecked(seed * 486187739 + stream * 16777619);
            return mixed == 0 ? stream : mixed;
        }

        private void RestoreSessionIntegration()
        {
            if (_regenerateSlotEffectsAfterFeedback || _lockedForSlotIntro || (_feedback != null && _feedback.IsBusy))
                EnsureFeedbackWait();
            RefreshTurnPresentation();
            if (_session == null) return;
            if (_session.Phase == CombatPhase.BossTurn)
            {
                if (_bossRoutine != null) StopCoroutine(_bossRoutine);
                _bossRoutine = StartCoroutine(RunBossTurn());
                // DAI-37: disabled with the reaction open, the hand is still on screen; it comes back when the hit hangs again.
                ViewStateChanged?.Invoke();
                return;
            }

            if (_session.Phase == CombatPhase.Movement)
            {
                Card3D card = _spatial?.GetCard(_session.MovementHero);
                if (interaction != null && interaction.BeginCombatMove(card)) return;
                StartCoroutine(CancelUnavailableMovement());
                return;
            }

            interaction?.LockInteraction();
        }

        private void BindHostEvents()
        {
            if (_boundReady != readyController)
            {
                if (_boundReady != null) _boundReady.ReadyPressed -= StartCombat;
                _boundReady = readyController;
                if (_boundReady != null) _boundReady.ReadyPressed += StartCombat;
            }

            if (_boundInteraction == interaction) return;
            if (_boundInteraction != null)
            {
                _boundInteraction.PlacementCommitted -= OnPlacementCommitted;
                _boundInteraction.InteractionCanceled -= OnInteractionCanceled;
            }

            _boundInteraction = interaction;
            if (_boundInteraction != null)
            {
                _boundInteraction.PlacementCommitted += OnPlacementCommitted;
                _boundInteraction.InteractionCanceled += OnInteractionCanceled;
            }
        }

        private void UnbindHostEvents()
        {
            if (_boundReady != null) _boundReady.ReadyPressed -= StartCombat;
            if (_boundInteraction != null)
            {
                _boundInteraction.PlacementCommitted -= OnPlacementCommitted;
                _boundInteraction.InteractionCanceled -= OnInteractionCanceled;
            }

            _boundReady = null;
            _boundInteraction = null;
        }

        private void BindSessionEvents()
        {
            if (_session == null || _sessionEventsBound) return;
            _session.EventRaised += OnSessionEvent;
            _session.PhaseChanged += OnPhaseChanged;
            _sessionEventsBound = true;
        }

        private void UnbindSessionEvents()
        {
            if (_session == null || !_sessionEventsBound) return;
            _session.EventRaised -= OnSessionEvent;
            _session.PhaseChanged -= OnPhaseChanged;
            _sessionEventsBound = false;
        }

        private void StartCombat()
        {
            if (_session != null)
            {
                Emit(CombatEventType.Warning, "El combate ya está activo.");
                return;
            }

            if (!TryBuildParty(out string error))
            {
                RejectStart(error);
                return;
            }

            EnsureRandomStreams();
            EnsureSpatial();
            _selectedHeroes.Clear();

            for (int i = 0; i < _selectedCards.Count; i++)
            {
                Card3D card = _selectedCards[i];
                HeroDefinition definition = catalog.ResolveHero(card.CardKey);
                if (definition == null)
                {
                    _selectedHeroes.Clear();
                    RejectStart($"No existe una definición de héroe para la clave {card.CardKey}.");
                    return;
                }

                var hero = new HeroCombatantState(definition, i);
                _selectedHeroes.Add(hero);
                _spatial.Register(hero, card);
            }

            if (catalog.Boss == null)
            {
                _selectedHeroes.Clear();
                RejectStart("No existe una definición de jefe.");
                return;
            }

            _session = new CombatSession(
                catalog,
                _spatial,
                _targetRandom,
                _diceRoller,
                _spatialRandom,
                _firstRoundEffectPrepared,
                _rewardRandom,
                physicalPlayerRolls: true,
                physicalBossRolls: true);
            BindSessionEvents();
            interaction?.LockInteraction();

            CombatCommandResult result = _session.Start(_selectedHeroes, new BossCombatantState(catalog.Boss));
            if (result.Succeeded)
            {
                for (int i = 0; i < _selectedCards.Count && i < _selectedHeroes.Count; i++)
                {
                    Card3D selectedCard = _selectedCards[i];
                    CombatCardStatusUI status = selectedCard.GetComponent<CombatCardStatusUI>();
                    if (status == null) status = selectedCard.gameObject.AddComponent<CombatCardStatusUI>();
                    status.Configure(selectedCard, _selectedHeroes[i], this);
                }
                ConfigureBossStatus(_session.Boss);
                HidePreparationCards();
                readyController?.HidePreparationUI();
                ViewStateChanged?.Invoke();
                return;
            }

            UnbindSessionEvents();
            _session = null;
            _spatial.ClearEffects();
            _firstRoundEffectPrepared = false;
            RejectStart(result.Error);
            PrepareFirstRoundEffect();
        }

        private bool TryBuildParty(out string error)
        {
            _selectedCards.Clear();
            if (board == null)
            {
                error = "No existe un tablero configurado.";
                return false;
            }

            IReadOnlyList<BoardSlot> slots = board.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                Card3D card = slots[i] != null ? slots[i].Occupant : null;
                if (card != null && !_selectedCards.Contains(card)) _selectedCards.Add(card);
            }

            if (_selectedCards.Count != 3)
            {
                error = $"Se requieren exactamente 3 héroes; hay {_selectedCards.Count}.";
                return false;
            }

            _selectedCards.Sort((left, right) => string.Compare(left.CardKey, right.CardKey, StringComparison.Ordinal));
            error = string.Empty;
            return true;
        }

        private void HidePreparationCards()
        {
            Card3D[] cards = FindObjectsByType<Card3D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cards.Length; i++)
            {
                Card3D card = cards[i];
                if (card == null || _selectedCards.Contains(card)) continue;
                if (catalog.ResolveHero(card.CardKey) == null) continue;
                card.SetColliderEnabled(false);
                card.gameObject.SetActive(false);
            }
        }

        private void InitializeCardStatusViews()
        {
            if (catalog == null) return;
            Card3D[] cards = FindObjectsByType<Card3D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < cards.Length; i++)
            {
                Card3D card = cards[i];
                if (card == null) continue;
                HeroDefinition definition = catalog.ResolveHero(card.CardKey);
                if (definition == null) continue;
                CombatCardStatusUI status = card.GetComponent<CombatCardStatusUI>();
                if (status == null) status = card.gameObject.AddComponent<CombatCardStatusUI>();
                status.Configure(card, definition, this);
            }

            ConfigureBossStatus(_session != null ? _session.Boss : null);
        }

        private void ConfigureBossStatus(BossCombatantState boss)
        {
            if (bossVisual == null || catalog == null || catalog.Boss == null) return;
            CombatCardStatusUI status = bossVisual.GetComponent<CombatCardStatusUI>();
            if (status == null) status = bossVisual.AddComponent<CombatCardStatusUI>();
            if (boss != null) status.Configure(bossVisual.transform, boss, this);
            else status.Configure(bossVisual.transform, catalog.Boss, this);
        }

        private void Report(CombatCommandResult result)
        {
            if (!result.Succeeded) Emit(CombatEventType.Warning, result.Error, _session?.CurrentHero);
        }

        private void RejectStart(string error)
        {
            Emit(CombatEventType.Warning, error);
            interaction?.UsePreparationPolicy();
            readyController?.ResetPreparation();
        }

        private void OnPlacementCommitted(CardPlacementChange change)
        {
            if (_session == null || _session.Phase != CombatPhase.Movement) return;
            if (_spatial.GetHero(change.Card) != _session.MovementHero || !change.IsMove) return;
            CombatCommandResult result = _session.CompleteMovement();
            Report(result);
            interaction?.LockInteraction();
        }

        private void OnInteractionCanceled(Card3D card)
        {
            if (_session == null || _session.Phase != CombatPhase.Movement) return;
            if (_spatial.GetHero(card) != _session.MovementHero) return;
            Report(_session.CancelMovement());
            interaction?.LockInteraction();
        }

        private void OnSessionEvent(CombatEvent combatEvent)
        {
            _feedback?.Present(combatEvent);
            if (combatEvent.Type == CombatEventType.Death && combatEvent.Target is HeroCombatantState hero)
            {
                // The corpse keeps its slot: it stays on the board blocking that space instead of
                // freeing it up, and is no longer interactive (collider off, never a turn card again).
                Card3D card = _spatial?.GetCard(hero);
                if (card != null)
                {
                    if (card == _turnCard) ClearTurnPresentation();
                    card.SetColliderEnabled(false);
                }
            }
            if (combatEvent.Type == CombatEventType.Victory && bossVisual != null)
                _hideBossAfterFeedback = true;
            if (combatEvent.Type == CombatEventType.PhaseChange)
                _regenerateSlotEffectsAfterFeedback = true;

            EnsureFeedbackWait();

            EventRaised?.Invoke(combatEvent);
            _actionMenu?.SetInspectionEnabled(CanInspectHeroCards);
            ViewStateChanged?.Invoke();
        }

        private void EnsureFeedbackWait()
        {
            if (_feedbackRoutine == null && isActiveAndEnabled)
                _feedbackRoutine = StartCoroutine(WaitForFeedback());
        }

        private IEnumerator WaitForFeedback()
        {
            yield return null;
            while (true)
            {
                while (_feedback != null && _feedback.IsBusy) yield return null;
                if (!_regenerateSlotEffectsAfterFeedback) break;
                _regenerateSlotEffectsAfterFeedback = false;
                // The transformation finishes first; spawning tiles queues another set of VFX.
                // Keep the same waiter alive until those finish, then reveal the reward/action UI.
                RegenerateSlotEffects();
            }
            FinalizeVictoryVisuals();
            _feedbackRoutine = null;
            if (_lockedForSlotIntro)
            {
                _lockedForSlotIntro = false;
                if (_session == null) interaction?.UsePreparationPolicy();
            }
            RefreshPresentationState();
        }

        /// <summary>Only the boss is hidden after a delay (on victory); fallen heroes stay on the board.</summary>
        private void FinalizeVictoryVisuals()
        {
            if (_hideBossAfterFeedback && bossVisual != null) bossVisual.SetActive(false);
            _hideBossAfterFeedback = false;
        }

        private void OnPhaseChanged(CombatPhase phase)
        {
            RefreshTurnPresentation();
            _feedback?.SetThreat(phase == CombatPhase.BossTurn);
            switch (phase)
            {
                case CombatPhase.Movement:
                    Card3D card = _spatial.GetCard(_session.MovementHero);
                    if (interaction == null || !interaction.BeginCombatMove(card))
                        StartCoroutine(CancelUnavailableMovement());
                    break;
                case CombatPhase.BossTurn:
                    interaction?.LockInteraction();
                    if (_bossRoutine != null) StopCoroutine(_bossRoutine);
                    _bossRoutine = StartCoroutine(RunBossTurn());
                    break;
                default:
                    interaction?.LockInteraction();
                    break;
            }

            ViewStateChanged?.Invoke();
        }

        private IEnumerator CancelUnavailableMovement()
        {
            yield return null;
            if (_session != null && _session.Phase == CombatPhase.Movement)
            {
                Emit(CombatEventType.Warning, "No se pudo habilitar el movimiento de la carta activa.", _session.CurrentHero);
                Report(_session.CancelMovement());
            }
        }

        private IEnumerator RunBossTurn()
        {
            _bossPresentationActive = true;
            // Gavels whose presentation was cut short leave their slots broken in the rules: they look it from here on.
            _spatial?.ShowBrokenSlots();
            yield return null;
            while (_session != null && _session.Phase == CombatPhase.BossTurn)
            {
                while (_feedback != null && _feedback.IsBusy) yield return null;
                CombatSession session = _session;
                CombatCommandResult prepared = session.PrepareNextBossAction();
                Report(prepared);
                PendingBossAction action = session.PendingBossAction;
                if (!prepared.Succeeded || action == null) break;

                // The target is fixed before showing it; the dice cannot choose another victim later.
                if (_feedback != null)
                {
                    switch (action.Kind)
                    {
                        case BossActionKind.Chain:
                            yield return _feedback.Chain(action.Actor, action.Targets, action.ActionNumber, session.BossActionBudget);
                            break;
                        case BossActionKind.Quake:
                            yield return _feedback.Quake(action.Actor, action.Targets, action.Purpose);
                            break;
                        case BossActionKind.Gavel:
                            break; // Shown once it is resolved, below.
                        case BossActionKind.ChargedStrike:
                            yield return _feedback.Charge(action.Actor, action.Targets, action.Purpose, action.ActionNumber, session.BossActionBudget);
                            break;
                        default:
                            yield return _feedback.Telegraph(action.Actor, action.Targets, action.Purpose, action.ActionNumber, session.BossActionBudget);
                            break;
                    }
                }
                if (!IsCurrentBossAction(session, action)) break;
                if (action.Roll != null)
                {
                    EnsureBossDiceStage();
                    if (_presentedBossAction != action)
                        BeginBossThrow(session, action);
                    else if (!_bossDiceStage.IsComplete) _bossDiceStage.Show();
                    // Failure keeps the same action pending and exposes the stage's retry button.
                    while (!_bossDiceStage.IsComplete && IsCurrentBossAction(session, action)) yield return null;
                    if (!IsCurrentBossAction(session, action)) break;
                    _bossDiceStage.Hide();
                }

                if (action.Roll != null && action.Targets.Count > 0) yield return FlyToImpact(session, action);
                if (!IsCurrentBossAction(session, action)) break;
                Report(session.ResolvePendingBossAction(action));
                _presentedBossAction = null;
                // The rules already moved the cards; they now fly (visually only) to their new slots. The gavels (DAI-28) are
                // presented the same way, one iteration of this loop later: the slots are already broken in the rules.
                if (_feedback != null && action.Kind == BossActionKind.Quake)
                    yield return _feedback.QuakeFlight(action.Targets);
                if (action.Kind == BossActionKind.Gavel)
                {
                    if (_feedback != null) yield return _feedback.Gavels(action.Actor, _spatial.BrokenSlots, action.Purpose);
                    _spatial.ShowBrokenSlots();
                }
                if (_bossDiceStage != null) _bossDiceStage.Clear();
                while (_feedback != null && _feedback.IsBusy) yield return null;
                FinalizeVictoryVisuals();
                if (session.Phase != CombatPhase.BossTurn) break;
                float remaining = CombatPacing.BossActionDelay;
                while (remaining > 0f)
                {
                    remaining -= Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            if (_bossDiceStage != null) _bossDiceStage.Hide();
            _bossPresentationActive = false;
            _bossRoutine = null;
            RefreshPresentationState();
        }

        /// <summary>
        /// The flight of the Judge's hit, up to the impact (DAI-37). When no item of the hand improves the hit, it is the plain
        /// flight. When one does, the flight brakes until it hangs in the air, the player uses items or accepts
        /// (<see cref="IsReactionPaused"/>), and only then it goes on. The phase stays BossTurn and the roll is the one
        /// already thrown; the damage lands once, after this routine. A hold that is Done without having been held (the
        /// flight was cut) still waits for the player, with nothing in the air: the game cannot get stuck with the hand
        /// hidden.
        /// </summary>
        private IEnumerator FlyToImpact(CombatSession session, PendingBossAction action)
        {
            bool charged = action.Kind == BossActionKind.ChargedStrike;
            if (!session.TryOpenBossReaction())
            {
                if (_feedback != null) yield return _feedback.Travel(action.Actor, action.Targets, charged);
                yield break;
            }

            var hold = new ReactionHold();
            Coroutine flight = null;
            if (_feedback != null)
            {
                _feedback.SuppressItemBeats = true;
                flight = StartCoroutine(_feedback.Travel(action.Actor, action.Targets, charged, hold));
                while (!hold.IsHeld && !hold.IsDone) yield return null;
            }

            _reactionWaiting = true;
            // The physics runs by script, so nothing moves the colliders to where the cards hang: the next pick syncs them.
            PhysicsQuerySync.MarkTransformsDirty();
            RefreshPresentationState();
            while (session.Reaction != null && IsCurrentBossAction(session, action)) yield return null;
            _reactionWaiting = false;
            RefreshPresentationState();

            hold.Release();
            if (flight != null) yield return flight;
            if (_feedback != null) _feedback.SuppressItemBeats = false;
        }

        private bool IsCurrentBossAction(CombatSession session, PendingBossAction action)
            => _session == session && session.Phase == CombatPhase.BossTurn && session.PendingBossAction == action;

        private void EnsureBossDiceStage()
        {
            if (_bossDiceStage != null) return;
            _bossDiceStage = CombatDiceStageUI.Create(CombatUIFactory.FindOrCreateCanvas(), RetryBossThrow);
            _bossDiceStage.name = "BossDiceStage";
            _bossDiceStage.ThrowPlanner = spec => PlanThrow(spec, true);
            _bossDiceStage.PresentationChanged += RefreshPresentationState;
        }

        private void BeginBossThrow(CombatSession session, PendingBossAction action)
        {
            _presentedBossAction = action;
            int revision = action.Roll.Revision;
            string targets = DescribeTargets(action.Targets);
            _bossDiceStage.Begin($"{action.Actor.DisplayName} · Acción {action.ActionNumber}/{session.BossActionBudget}",
                $"{action.Purpose}  →  {targets}", action.Roll, CombatColorPalette.Damage,
                faces => session.CompletePhysicalBossRoll(action, revision, faces));
            RefreshPresentationState();
        }

        private static string DescribeTargets(IReadOnlyList<HeroCombatantState> targets)
        {
            if (targets == null || targets.Count == 0) return "NADIE";
            if (targets.Count == 1) return targets[0].DisplayName.ToUpperInvariant();
            if (targets.Count >= 3) return "TODOS LOS PECADORES";
            var builder = new System.Text.StringBuilder();
            for (int i = 0; i < targets.Count; i++)
            {
                if (i > 0) builder.Append(i == targets.Count - 1 ? " Y " : ", ");
                builder.Append(targets[i].DisplayName.ToUpperInvariant());
            }
            return builder.ToString();
        }

        private void RetryBossThrow()
        {
            PendingBossAction action = _session?.PendingBossAction;
            if (action == null || _bossDiceStage == null || !_bossDiceStage.HasFailed) return;
            BeginBossThrow(_session, action);
        }

        private void RefreshTurnPresentation()
        {
            Card3D nextCard = null;
            if (_session != null && !_session.IsTerminal)
            {
                switch (_session.Phase)
                {
                    case CombatPhase.PlayerAction:
                    case CombatPhase.RollDecision:
                    case CombatPhase.PostAction:
                    case CombatPhase.ItemReward:
                        nextCard = _spatial?.GetCard(_session.CurrentHero);
                        break;
                    case CombatPhase.Movement:
                        nextCard = _spatial?.GetCard(_session.MovementHero);
                        break;
                }
            }

            SetTurnCard(nextCard);
            _actionMenu?.SetInspectionEnabled(CanInspectHeroCards);
        }

        private void SetTurnCard(Card3D card)
        {
            if (_turnCard == card) return;
            if (_turnIndicator != null) _turnIndicator.SetHighlighted(false);

            _turnCard = card;
            _turnIndicator = null;
            if (_turnCard == null) return;

            _turnIndicator = _turnCard.GetComponent<CardTurnIndicator>();
            if (_turnIndicator == null) _turnIndicator = _turnCard.gameObject.AddComponent<CardTurnIndicator>();
            _turnIndicator.SetHighlighted(true);
        }

        private void ClearTurnPresentation()
        {
            if (_turnIndicator != null) _turnIndicator.SetHighlighted(false);
            _turnIndicator = null;
            _turnCard = null;
            _actionMenu?.SetInspectionEnabled(CanInspectHeroCards);
        }

        private void Emit(
            CombatEventType type,
            string message,
            CombatantState source = null,
            CombatantState target = null,
            int amount = 0)
        {
            int round = _session != null ? _session.Round : 0;
            EventRaised?.Invoke(new CombatEvent(type, round, message, source, target, amount));
            ViewStateChanged?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeController()
        {
            if (FindAnyObjectByType<CombatController>() != null) return;
            BoardManager3D foundBoard = FindAnyObjectByType<BoardManager3D>();
            if (foundBoard == null) return;

            var combatObject = new GameObject("CombatSystem");
            combatObject.AddComponent<CombatController>();
        }
    }
}
