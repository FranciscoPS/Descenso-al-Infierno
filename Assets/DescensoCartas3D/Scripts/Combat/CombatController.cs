using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatController : MonoBehaviour
    {
        private static readonly ICombatCommand Move = new MoveCommand();
        private static readonly ICombatCommand EndTurn = new EndTurnCommand();

        private readonly struct CommandBinding
        {
            private readonly KeyCode[] _keys;

            public ICombatCommand Command { get; }

            public CommandBinding(ICombatCommand command, params KeyCode[] keys)
            {
                Command = command;
                _keys = keys;
            }

            public bool WasPressed()
            {
                for (int i = 0; i < _keys.Length; i++)
                {
                    if (Input.GetKeyDown(_keys[i])) return true;
                }

                return false;
            }
        }

        private static readonly CommandBinding[] PrimaryBindings =
        {
            new CommandBinding(new BasicAttackCommand(), KeyCode.Alpha1, KeyCode.Keypad1, KeyCode.A),
            new CommandBinding(new AbilityCommand(), KeyCode.Alpha2, KeyCode.Keypad2, KeyCode.H),
            new CommandBinding(Move, KeyCode.Alpha3, KeyCode.Keypad3, KeyCode.M)
        };

        private static readonly CommandBinding[] PostActionBindings =
        {
            new CommandBinding(Move, KeyCode.Alpha3, KeyCode.Keypad3, KeyCode.M)
        };

        private static readonly CommandBinding[] ItemBindings =
        {
            new CommandBinding(new UseItemCommand(CombatItemKind.Rewinder), KeyCode.R),
            new CommandBinding(new UseItemCommand(CombatItemKind.DarkSeal), KeyCode.X),
            new CommandBinding(new UseItemCommand(CombatItemKind.LoadedDie), KeyCode.F),
            new CommandBinding(new UseItemCommand(CombatItemKind.Poison), KeyCode.V),
            new CommandBinding(new UseItemCommand(CombatItemKind.StepBack), KeyCode.T),
            new CommandBinding(new UseItemCommand(CombatItemKind.LightFragment), KeyCode.L),
            new CommandBinding(new UseItemCommand(CombatItemKind.LightBoots), KeyCode.B),
            new CommandBinding(new UseItemCommand(CombatItemKind.GlassCannon), KeyCode.C)
        };

        [SerializeField] private BoardManager3D board;
        [SerializeField] private TableInteractionController interaction;
        [SerializeField] private ReadyController readyController;
        [SerializeField] private CombatCatalog catalog;
        [SerializeField] private GameObject bossVisual;
        [SerializeField] private int randomSeed;
        [SerializeField, Min(0f)] private float bossActionDelay = 0.65f;

        private readonly List<Card3D> _selectedCards = new List<Card3D>(3);
        private readonly List<HeroCombatantState> _selectedHeroes = new List<HeroCombatantState>(3);

        private ReadyController _boundReady;
        private TableInteractionController _boundInteraction;
        private BoardCombatAdapter _spatial;
        private CombatSession _session;
        private Coroutine _bossRoutine;
        private IRandomSource _targetRandom;
        private IRandomSource _spatialRandom;
        private IDiceRoller _diceRoller;
        private bool _sessionEventsBound;
        private bool _ownsCatalog;
        private bool _firstRoundEffectPrepared;

        public event Action<CombatEvent> EventRaised;

        public CombatSession Session => _session;
        public bool HasStarted => _session != null && _session.Phase != CombatPhase.Preparation;

        private void Awake()
        {
            ResolveReferences();
            CombatMonitorUI monitor = GetComponent<CombatMonitorUI>();
            if (monitor == null) monitor = gameObject.AddComponent<CombatMonitorUI>();
            monitor.Configure(this);
        }

        private void OnEnable()
        {
            BindHostEvents();
            BindSessionEvents();
            RestoreSessionIntegration();
        }

        private void Start()
        {
            Emit(CombatEventType.Session, "Sistema listo. Coloca exactamente 3 héroes y pulsa READY.");
            Emit(
                CombatEventType.Prompt,
                "Ítems: [R] Rebobinar, [X] Duplicar, [F] +4, [V] Veneno, [T] -10/curar, [L] Fragmento, [B] Botas, [C] Cañón.");
            PrepareFirstRoundEffect();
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

            UnbindHostEvents();
            UnbindSessionEvents();
            if (_bossRoutine != null)
            {
                StopCoroutine(_bossRoutine);
                _bossRoutine = null;
            }
        }

        private void OnDestroy()
        {
            if (_spatial != null) _spatial.ClearEffects();
            if (_ownsCatalog && catalog != null) Destroy(catalog);
        }

        private void OnValidate()
        {
            bossActionDelay = Mathf.Max(0f, bossActionDelay);
        }

        private void Update()
        {
            if (_session == null || _session.IsTerminal) return;

            switch (_session.Phase)
            {
                case CombatPhase.PlayerAction:
                    if (TryExecute(ItemBindings)) return;
                    TryExecute(PrimaryBindings);
                    break;
                case CombatPhase.RollDecision:
                    if (TryExecute(ItemBindings)) return;
                    if (Input.GetKeyDown(KeyCode.Return)
                        || Input.GetKeyDown(KeyCode.KeypadEnter)
                        || Input.GetKeyDown(KeyCode.Space))
                        Report(_session.ConfirmPendingRoll());
                    break;
                case CombatPhase.PostAction:
                    if (TryExecute(ItemBindings)) return;
                    if (TryExecute(PostActionBindings)) return;
                    if (Input.GetKeyDown(KeyCode.Return)
                        || Input.GetKeyDown(KeyCode.KeypadEnter)
                        || Input.GetKeyDown(KeyCode.Space))
                        _session.Execute(EndTurn);
                    break;
                case CombatPhase.ItemTargeting:
                    if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
                        Report(_session.SelectItemTarget(0));
                    else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
                        Report(_session.SelectItemTarget(1));
                    else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
                        Report(_session.SelectItemTarget(2));
                    else if (Input.GetKeyDown(KeyCode.Escape))
                        Report(_session.CancelItemTargeting());
                    break;
                case CombatPhase.Movement:
                    if (Input.GetKeyDown(KeyCode.Escape))
                    {
                        Report(_session.CancelMovement());
                        interaction?.LockInteraction();
                    }
                    break;
            }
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

            if (rebind) BindHostEvents();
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
            if (_targetRandom != null && _spatialRandom != null && _diceRoller != null) return;
            int seed = randomSeed == 0 ? Environment.TickCount : randomSeed;
            _targetRandom = new SystemRandomSource(MixSeed(seed, 1));
            _spatialRandom = new SystemRandomSource(MixSeed(seed, 2));
            _diceRoller = new SeededDiceRoller(new SystemRandomSource(MixSeed(seed, 3)));
        }

        private void PrepareFirstRoundEffect()
        {
            if (_session != null || _firstRoundEffectPrepared || board == null || catalog == null) return;
            EnsureRandomStreams();
            if (_spatial == null) _spatial = new BoardCombatAdapter(board);
            SlotEffectSpawn spawn = _spatial.SpawnRoundEffect(catalog.SlotEffects, _spatialRandom);
            _firstRoundEffectPrepared = spawn.IsValid;
            if (spawn.IsValid)
                Emit(
                    CombatEventType.SlotEffect,
                    $"Casilla inicial: {spawn.Effect.DisplayName} en {spawn.Location}. Puedes posicionarte sobre ella antes de READY.");
        }

        private static int MixSeed(int seed, int stream)
        {
            int mixed = unchecked(seed * 486187739 + stream * 16777619);
            return mixed == 0 ? stream : mixed;
        }

        private void RestoreSessionIntegration()
        {
            if (_session == null) return;
            if (_session.Phase == CombatPhase.BossTurn)
            {
                if (_bossRoutine != null) StopCoroutine(_bossRoutine);
                _bossRoutine = StartCoroutine(RunBossTurn());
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
                _firstRoundEffectPrepared);
            BindSessionEvents();
            interaction?.LockInteraction();

            CombatCommandResult result = _session.Start(_selectedHeroes, new BossCombatantState(catalog.Boss));
            if (result.Succeeded) return;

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

        private bool TryExecute(CommandBinding[] bindings)
        {
            for (int i = 0; i < bindings.Length; i++)
            {
                if (!bindings[i].WasPressed()) continue;
                _session.Execute(bindings[i].Command);
                return true;
            }

            return false;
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
            Report(_session.CompleteMovement());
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
        }

        private void OnPhaseChanged(CombatPhase phase)
        {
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
            yield return null;
            while (_session != null && _session.Phase == CombatPhase.BossTurn)
            {
                Report(_session.ExecuteNextBossAction());
                if (_session == null || _session.Phase != CombatPhase.BossTurn) break;
                if (bossActionDelay > 0f) yield return new WaitForSeconds(bossActionDelay);
                else yield return null;
            }

            _bossRoutine = null;
        }

        private void RemoveFallenHero(HeroCombatantState hero)
        {
            Card3D card = _spatial?.GetCard(hero);
            if (card == null) return;
            if (card.Slot != null) board?.Remove(card);
            card.SetTargetImmediate(card.HomePos, card.HomeRot);
            card.SetColliderEnabled(false);
            card.gameObject.SetActive(false);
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
