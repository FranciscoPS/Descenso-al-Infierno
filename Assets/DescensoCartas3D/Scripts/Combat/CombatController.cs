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
        [SerializeField, Min(0f)] private float bossActionDelay = 1.5f;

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
        private bool _sessionEventsBound;
        private bool _ownsCatalog;
        private bool _firstRoundEffectPrepared;
        private CombatPhaseBannerUI _phaseBanner;
        private CombatActionMenuUI _actionMenu;
        private SpecialSlotTooltipUI _slotTooltip;
        private CombatItemHandUI _itemHand;
        private CombatItemOfferUI _itemOffer;
        private CombatRollUI _rollUI;
        private CombatItemConfirmationUI _itemConfirmation;
        private BossIntentPresentationUI _bossIntentPresentation;
        private CombatDiceVfx _diceVfx;
        private Card3D _turnCard;
        private CardTurnIndicator _turnIndicator;
        private PendingRoll _presentedRoll;
        private int _presentedRollRevision = -1;
        private bool _rollPresentationReady = true;
        private bool _bossPresentationActive;

        public event Action<CombatEvent> EventRaised;
        public event Action ViewStateChanged;

        public CombatSession Session => _session;
        public bool HasStarted => _session != null && _session.Phase != CombatPhase.Preparation;
        public bool CanChoosePrimaryAction
            => _session != null && _session.Phase == CombatPhase.PlayerAction && !_bossPresentationActive;
        public Card3D ActiveCard => CanChoosePrimaryAction ? _spatial?.GetCard(_session.CurrentHero) : null;
        public Card3D CurrentHeroCard => _session != null ? _spatial?.GetCard(_session.CurrentHero) : null;
        public AbilityDefinition ActiveAbility => CanChoosePrimaryAction ? _session.CurrentHero?.Definition.Ability : null;
        public int ActiveAbilityCooldownRemaining
            => CanChoosePrimaryAction ? _session.CurrentHero?.AbilityCooldownRemaining ?? 0 : 0;
        public bool IsPendingRollPresentationReady => CanResolvePendingRoll();
        public bool CanMoveActiveCard => _session != null && _session.CanCurrentHeroMove;
        public bool HasActiveSlotEffect => _spatial != null && _spatial.HasActiveSlotEffect;
        public IReadOnlyList<CombatItemDefinition> ItemDefinitions
            => catalog != null ? catalog.StartingItems : Array.Empty<CombatItemDefinition>();
        public bool CanInspectHeroCards
        {
            get
            {
                if (_session == null) return catalog != null;
                if (_session.IsTerminal) return false;
                return _session.Phase == CombatPhase.PlayerAction
                       || _session.Phase == CombatPhase.PostAction
                       || _session.Phase == CombatPhase.BossTurn;
            }
        }

        private void Awake()
        {
            ResolveReferences();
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
            _itemHand = GetComponent<CombatItemHandUI>();
            if (_itemHand == null) _itemHand = gameObject.AddComponent<CombatItemHandUI>();
            _itemHand.Configure(this);
            _itemOffer = GetComponent<CombatItemOfferUI>();
            if (_itemOffer == null) _itemOffer = gameObject.AddComponent<CombatItemOfferUI>();
            _itemOffer.Configure(this);
            _rollUI = GetComponent<CombatRollUI>();
            if (_rollUI == null) _rollUI = gameObject.AddComponent<CombatRollUI>();
            _rollUI.Configure(this);
            _itemConfirmation = GetComponent<CombatItemConfirmationUI>();
            if (_itemConfirmation == null) _itemConfirmation = gameObject.AddComponent<CombatItemConfirmationUI>();
            _itemConfirmation.Configure(this);
            _bossIntentPresentation = GetComponent<BossIntentPresentationUI>();
            if (_bossIntentPresentation == null) _bossIntentPresentation = gameObject.AddComponent<BossIntentPresentationUI>();
            _bossIntentPresentation.Configure(this, bossVisual != null ? bossVisual.transform : null);
            _diceVfx = GetComponent<CombatDiceVfx>();
            if (_diceVfx == null) _diceVfx = gameObject.AddComponent<CombatDiceVfx>();
            _diceVfx.Configure(this, bossVisual != null ? bossVisual.transform : null);
            _rollUI.ConfigureDiceVfx(_diceVfx);
        }

        private void OnEnable()
        {
            BindHostEvents();
            BindSessionEvents();
            _bossIntentPresentation?.SetHostActive(true);
            RestoreSessionIntegration();
        }

        private void Start()
        {
            Emit(CombatEventType.Session, "Sistema listo. Coloca 3 héroes y pulsa READY.");
            InitializeCardStatusViews();
            PrepareFirstRoundEffect();
            if (readyController == null)
                Emit(CombatEventType.Warning, "No se encontró ReadyController en la escena.");
        }

        private void OnDisable()
        {
            _bossIntentPresentation?.SetHostActive(false);
            if (_session != null && _session.Phase == CombatPhase.Movement)
            {
                interaction?.LockInteraction();
                if (_session.Phase == CombatPhase.Movement) _session.CancelMovement();
            }

            ClearTurnPresentation();
            _actionMenu?.SetInspectionEnabled(false);
            UnbindHostEvents();
            UnbindSessionEvents();
            if (_bossRoutine != null)
            {
                StopCoroutine(_bossRoutine);
                _bossRoutine = null;
            }
            _bossPresentationActive = false;
            _diceVfx?.Stop();
        }

        private void OnDestroy()
        {
            ClearTurnPresentation();
            if (_spatial != null) _spatial.ClearEffects();
            if (_ownsCatalog && catalog != null) Destroy(catalog);
        }

        private void OnValidate()
        {
            bossActionDelay = Mathf.Max(0f, bossActionDelay);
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
            if (_bossIntentPresentation != null)
                _bossIntentPresentation.Configure(this, bossVisual != null ? bossVisual.transform : null);
            if (_diceVfx != null)
                _diceVfx.Configure(this, bossVisual != null ? bossVisual.transform : null);
            if (_rollUI != null) _rollUI.ConfigureDiceVfx(_diceVfx);
            if (Application.isPlaying) InitializeCardStatusViews();

            if (rebind) BindHostEvents();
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
            if (_session == null) return;
            if (!CanResolvePendingRoll())
            {
                Report(CombatCommandResult.Failure("Espera a que termine la tirada antes de usar un objeto."));
                return;
            }
            Report(_session.Execute(new UseItemCommand(item)));
        }

        public void ConfirmRoll()
        {
            if (_session == null) return;
            if (!CanResolvePendingRoll())
            {
                Report(CombatCommandResult.Failure("Espera a que los dados muestren el resultado."));
                return;
            }
            Report(_session.ConfirmPendingRoll());
        }

        internal void SetRollPresentationReady(PendingRoll pending, int revision, bool ready)
        {
            if (_session == null
                || !ReferenceEquals(_session.PendingRoll, pending)
                || pending == null
                || pending.Revision != revision)
                return;

            _presentedRoll = pending;
            _presentedRollRevision = revision;
            _rollPresentationReady = ready;
            if (ready) ViewStateChanged?.Invoke();
        }

        private bool CanResolvePendingRoll()
        {
            PendingRoll pending = _session != null ? _session.PendingRoll : null;
            return pending == null
                   || ReferenceEquals(pending, _presentedRoll)
                   && pending.Revision == _presentedRollRevision
                   && _rollPresentationReady;
        }

        public void ConfirmItemUse()
        {
            if (_session == null) return;
            Report(_session.ConfirmItemUse());
        }

        public void CancelItemUse()
        {
            if (_session == null) return;
            Report(_session.CancelItemUse());
        }

        public void EndTurn()
        {
            if (_session == null) return;
            Report(_session.Execute(EndTurnAction));
        }

        public void SelectItemTarget(int partyIndex)
        {
            if (_session == null) return;
            Report(_session.SelectItemTarget(partyIndex));
        }

        public void CancelItemTargeting()
        {
            if (_session == null) return;
            Report(_session.CancelItemTargeting());
        }

        public void AcceptItemReward(int optionIndex)
        {
            if (_session == null) return;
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

        public Card3D GetCard(HeroCombatantState hero)
        {
            return _spatial?.GetCard(hero);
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
            if (_session.CurrentHero.IsMovementLocked)
            {
                reason = "Esta carta está encadenada y no puede moverse hasta recibir el ataque cargado.";
                return false;
            }
            if (_session.CanCurrentHeroMove)
            {
                reason = string.Empty;
                return true;
            }

            reason = "Esta carta ya se movió durante su turno.";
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
            if (_bossPresentationActive)
            {
                reason = "Espera a que termine la tirada del jefe.";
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
            if (_targetRandom != null && _spatialRandom != null && _rewardRandom != null && _diceRoller != null) return;
            int seed = randomSeed == 0 ? Environment.TickCount : randomSeed;
            _targetRandom = new SystemRandomSource(MixSeed(seed, 1));
            _spatialRandom = new SystemRandomSource(MixSeed(seed, 2));
            _diceRoller = new SeededDiceRoller(new SystemRandomSource(MixSeed(seed, 3)));
            _rewardRandom = new SystemRandomSource(MixSeed(seed, 4));
        }

        private void PrepareFirstRoundEffect()
        {
            if (_session != null || _firstRoundEffectPrepared || board == null || catalog == null) return;
            EnsureRandomStreams();
            if (_spatial == null) _spatial = new BoardCombatAdapter(board);
            IReadOnlyList<SlotEffectSpawn> spawns = _spatial.SpawnRoundEffects(catalog.SlotEffects, _spatialRandom);
            _firstRoundEffectPrepared = spawns.Count > 0;
            for (int i = 0; i < spawns.Count; i++)
            {
                SlotEffectSpawn spawn = spawns[i];
                if (!spawn.IsValid) continue;
                Emit(
                    CombatEventType.SlotEffect,
                    $"Casilla especial: {spawn.Effect.DisplayName} en {spawn.Location}. {spawn.Effect.Description}");
            }
        }

        private static int MixSeed(int seed, int stream)
        {
            int mixed = unchecked(seed * 486187739 + stream * 16777619);
            return mixed == 0 ? stream : mixed;
        }

        private void RestoreSessionIntegration()
        {
            RefreshTurnPresentation();
            if (_session == null) return;
            if (_session.Phase == CombatPhase.BossTurn)
            {
                _bossPresentationActive = true;
                if (_bossRoutine != null) StopCoroutine(_bossRoutine);
                _bossRoutine = StartCoroutine(RunBossTurn());
                return;
            }

            _bossPresentationActive = false;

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
            _bossPresentationActive = false;
            _diceVfx?.Stop();
            if (_spatial == null) _spatial = new BoardCombatAdapter(board);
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
                _rewardRandom);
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
            if (combatEvent.Type == CombatEventType.Death && combatEvent.Target is HeroCombatantState hero)
                RemoveFallenHero(hero);
            if (combatEvent.Type == CombatEventType.Victory && bossVisual != null)
                bossVisual.SetActive(false);

            EventRaised?.Invoke(combatEvent);
            ViewStateChanged?.Invoke();
        }

        private void OnPhaseChanged(CombatPhase phase)
        {
            RefreshTurnPresentation();
            switch (phase)
            {
                case CombatPhase.Movement:
                    Card3D card = _spatial.GetCard(_session.MovementHero);
                    if (interaction == null || !interaction.BeginCombatMove(card))
                        StartCoroutine(CancelUnavailableMovement());
                    break;
                case CombatPhase.BossTurn:
                    _bossPresentationActive = true;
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
            yield return null;
            while (_session != null && _session.Phase == CombatPhase.BossTurn)
            {
                Report(_session.ExecuteNextBossAction());
                if (_diceVfx != null && _diceVfx.IsAnimating)
                {
                    float timeout = _diceVfx.MaximumAnimationDuration
                                    * Mathf.Max(1, _diceVfx.PendingBossRollCount + 1)
                                    + 0.5f;
                    float elapsed = 0f;
                    while (_diceVfx.IsAnimating && elapsed < timeout)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        yield return null;
                    }

                    if (_diceVfx.IsAnimating) _diceVfx.Stop();
                }

                if (_session == null || _session.Phase != CombatPhase.BossTurn) break;
                if (bossActionDelay > 0f) yield return new WaitForSecondsRealtime(bossActionDelay);
                else yield return null;
            }

            _bossPresentationActive = false;
            _bossRoutine = null;
            RefreshTurnPresentation();
            ViewStateChanged?.Invoke();
        }

        private void RemoveFallenHero(HeroCombatantState hero)
        {
            Card3D card = _spatial?.GetCard(hero);
            if (card == null) return;
            if (card == _turnCard) ClearTurnPresentation();
            if (card.Slot != null) board?.Remove(card);
            card.SetTargetImmediate(card.HomePos, card.HomeRot);
            card.SetColliderEnabled(false);
            card.gameObject.SetActive(false);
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
