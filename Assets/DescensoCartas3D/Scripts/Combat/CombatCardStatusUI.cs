using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Name, health bar and shield of one combatant on a small world-space plate above its
    /// card (or the boss body). The look comes from a prefab (<see cref="CombatStatusPlate"/>,
    /// Resources/UI/PlacaEstadoHeroe and PlacaEstadoJefe, or the <see cref="platePrefab"/>
    /// reference on the card prefab and on the boss): size, fonts, colours and the lift above
    /// the card are edited there, never here. This component only instantiates the plate,
    /// billboards it towards the camera, keeps it above its card and writes the values: the
    /// health number on the bar, a blue chip with the shield pictogram, the threshold marks on
    /// the Judge's bar (<see cref="ThresholdMarks"/>), and the impact
    /// animation (drain, ghost segment, flash and punch). A plate never leaves the pitch of
    /// its own card, so it cannot overlap a neighbour. If no prefab can be found the plate is
    /// built in code as a fallback.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatCardStatusUI : MonoBehaviour
    {
        private const string HeroPlateResource = "UI/PlacaEstadoHeroe";
        private const string BossPlateResource = "UI/PlacaEstadoJefe";

        [Tooltip("Prefab de la placa (CombatStatusPlate). Vacío = se carga Resources/UI/PlacaEstadoHeroe o PlacaEstadoJefe.")]
        [SerializeField] private CombatStatusPlate platePrefab;
        [SerializeField] private Card3D card;
        [SerializeField] private Transform target;
        [SerializeField] private CombatController controller;
        [SerializeField] private RectTransform viewRoot;
        [SerializeField] private Text nameText;
        [SerializeField] private Text healthText;
        private Color _nameColor = Color.white;
        private Color _healthColor = Color.white;
        [SerializeField] private Text shieldText;
        [SerializeField] private Text cooldownText;
        [SerializeField] private Image healthFill;

        // Fallback (code-built) plate metrics in world units, only used when no prefab exists.
        private const float CanvasWidth = 420f;
        private const float HeroWidth = 1.2f;
        private const float HeroHeight = 0.5f;
        private const float HeroLift = 0.32f;
        private const float BossWidth = 1.6f;
        private const float BossHeight = 0.64f;
        private const float BossLift = 0.5f;
        private const float HoldTimeout = 12f; // beats hold ≥4 s each; the release always comes from the feedback
        private const float DrainDuration = 0.55f;
        private const float GhostDelay = 0.45f;
        private const float GhostDuration = 0.5f;

        private CombatantState _combatant;
        private string _previewName;
        private int _previewMaximumHealth;
        private BossDefinition _bossDefinition; // whose phases the bar marks, in preparation and in combat; null on a hero's plate
        private bool _isBoss;
        private CombatController _boundController;
        private Card3D _boundCard;
        private Camera _camera;
        private Font _font;
        private bool _presentationConfigured;
        private string _displayedName;
        private int _displayedHealth = int.MinValue;
        private int _displayedMaximumHealth = int.MinValue;
        private int _displayedShield = int.MinValue;
        private int _displayedCooldown = int.MinValue;
        private bool _displayedAlive;
        private bool _hasDisplayedAlive;
        private static Transform _worldRoot;

        // Plate: a child placed by hand in the card prefab / on the boss (authored pose), or an
        // instance of the Resources prefab kept above the card by code.
        private CombatStatusPlate _plate;
        private bool _fromPrefab;
        private bool _isChildPlate;
        private bool _plateIsBoss;
        private Vector3 _baseScale = Vector3.one;
        private float _lift;
        private float _healthAnchorMaxX = 1f;
        private float _healthAnchorMinX;

        // Animated presentation: the bar drains after the impact is shown, a pale ghost
        // segment lags behind it (fighting-game style) and the plate flashes and punches.
        private Image _ghostFill;
        private Image _flashOverlay;
        private Image _shieldChip;
        private RawImage _shieldIcon;
        private Image _cooldownChip;
        private RawImage _cooldownIcon;
        private RectTransform _effectsRow;
        private Image _effectTemplate;
        private readonly List<Image> _effectChips = new List<Image>(3);
        private readonly List<StatusMark> _marks = new List<StatusMark>(3); // one per chip of the row, as painted
        private string _displayedEffects;

        // Threshold marks on the Judge's bar (DAI-42): clones of the plate's template, set up again on every bind.
        private RectTransform _thresholdRoot;
        private RectTransform _thresholdTemplate;
        private readonly List<ThresholdMarkView> _thresholdViews = new List<ThresholdMarkView>(5);
        private readonly List<ThresholdMark> _thresholds = new List<ThresholdMark>(5); // what each view in use stands for
        private float _shownHealth = -1f;
        private float _healthFrom;
        private float _healthTo;
        private float _healthAnimStart = -1f;
        private float _ghostFrom;
        private float _ghostAnimStart = -1f;
        private float _flashStart = -10f;
        private Color _flashColor = Color.white;
        private float _punchStart = -10f;
        private float _punchStrength;
        private float _punch = 1f;
        private bool _animating;
        private bool _held;
        private float _holdUntil;

        public HeroCombatantState Hero => _combatant as HeroCombatantState;

        /// <summary>The world-space plate, so the feedback can stack its floating values right above it.</summary>
        public RectTransform ViewRoot => viewRoot;

        /// <summary>
        /// Freeze the displayed vitals until the feedback layer shows the impact, so the
        /// bar never drops before the hit lands. A timeout protects against a lost release.
        /// </summary>
        public void HoldPresentation()
        {
            _held = true;
            _holdUntil = Time.unscaledTime + HoldTimeout;
            _animating = true;
        }

        public void ReleasePresentation()
        {
            if (!_held) return;
            _held = false;
            Refresh();
        }

        /// <summary>
        /// Grows every time a mark or chip of this plate appears, leaves or changes its value on screen, so the open mark
        /// tooltip knows it has to read them again. It stays still while a beat holds the plate.
        /// </summary>
        internal int MarksVersion { get; private set; }

        /// <summary>The plate is drawn. It is not while its card flies to the detail panel (<see cref="CombatCardFlight"/>).</summary>
        internal bool IsPlateVisible
            => viewRoot != null && viewRoot.gameObject.activeInHierarchy
               && (!viewRoot.TryGetComponent(out Canvas plateCanvas) || plateCanvas.enabled);

        /// <summary>
        /// Adds the marks and chips this plate shows right now, each with the value written on it: while a beat holds the
        /// plate that is the value from before the blow, as on screen (DAI-44).
        /// </summary>
        internal void AddShownMarks(List<ShownStatusMark> shown)
        {
            if (!IsPlateVisible) return;
            for (int i = 0; i < _marks.Count && i < _effectChips.Count; i++)
                if (_effectChips[i] != null) shown.Add(new ShownStatusMark(this, _marks[i], _effectChips[i].rectTransform));
            if (_shieldChip != null && _shieldChip.gameObject.activeSelf)
                shown.Add(new ShownStatusMark(this, new StatusMark(StatusMarkKind.Shield, shieldText != null ? shieldText.text : null), _shieldChip.rectTransform));
            if (_cooldownChip != null && _cooldownChip.gameObject.activeSelf)
                shown.Add(new ShownStatusMark(this, new StatusMark(StatusMarkKind.Cooldown, cooldownText != null ? cooldownText.text : null), _cooldownChip.rectTransform));
        }

        private void Awake()
        {
            if (card == null) card = GetComponent<Card3D>();
            EnsureView();
            Refresh();
        }

        private void OnEnable()
        {
            BindController();
            BindCard();
            Refresh();
        }

        private void OnDisable()
        {
            UnbindController();
            UnbindCard();
            if (viewRoot != null) viewRoot.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            UnbindController();
            UnbindCard();
            if (viewRoot != null && !_isChildPlate) Destroy(viewRoot.gameObject);
        }

        public void Configure(Card3D cardView, HeroCombatantState hero, CombatController combatController)
        {
            ConfigureTarget(cardView != null ? cardView.transform : transform, cardView, hero,
                hero?.Definition?.DisplayName, hero?.Definition?.MaxHealth ?? 1, combatController, false);
        }

        public void Bind(HeroCombatantState hero, CombatController combatController)
        {
            Configure(card != null ? card : GetComponent<Card3D>(), hero, combatController);
        }

        public void Configure(Card3D cardView, HeroDefinition definition, CombatController combatController)
        {
            ConfigureTarget(cardView != null ? cardView.transform : transform, cardView, null,
                definition?.DisplayName, definition?.MaxHealth ?? 1, combatController, false);
        }

        public void Configure(Transform targetView, BossCombatantState boss, CombatController combatController)
        {
            ConfigureTarget(targetView, null, boss, boss?.Definition?.DisplayName, boss?.Definition?.MaxHealth ?? 1, combatController, true, boss?.Definition);
        }

        public void Configure(Transform targetView, BossDefinition definition, CombatController combatController)
        {
            ConfigureTarget(targetView, null, null, definition?.DisplayName, definition?.MaxHealth ?? 1, combatController, true, definition);
        }

        public void Clear()
        {
            UnbindController();
            UnbindCard();
            _combatant = null;
            _previewName = null;
            _previewMaximumHealth = 0;
            controller = null;
            InvalidatePresentationState();
            Refresh();
        }

        private void ConfigureTarget(Transform targetView, Card3D cardView, CombatantState combatant, string previewName,
            int previewMaximumHealth, CombatController combatController, bool isBoss, BossDefinition bossDefinition = null)
        {
            UnbindController();
            UnbindCard();
            card = cardView != null ? cardView : GetComponent<Card3D>();
            target = targetView != null ? targetView : card != null ? card.transform : transform;
            _combatant = combatant;
            _previewName = previewName;
            _previewMaximumHealth = Mathf.Max(1, previewMaximumHealth);
            _bossDefinition = bossDefinition;
            _isBoss = isBoss || combatant is BossCombatantState;
            controller = combatController;
            _presentationConfigured = false;
            InvalidatePresentationState();
            // A plate loaded from Resources before we knew the kind of combatant is swapped for the right one.
            if (_fromPrefab && !_isChildPlate && platePrefab == null && _plateIsBoss != _isBoss) DiscardView();
            EnsureView();
            SetUpThresholdMarks();
            if (isActiveAndEnabled)
            {
                BindController();
                BindCard();
            }
            Refresh();
        }

        private void BindController()
        {
            if (_boundController == controller || controller == null) return;
            UnbindController();
            _boundController = controller;
            _boundController.ViewStateChanged += Refresh;
        }

        private void UnbindController()
        {
            if (_boundController != null) _boundController.ViewStateChanged -= Refresh;
            _boundController = null;
        }

        private void BindCard()
        {
            if (_boundCard == card || card == null) return;
            UnbindCard();
            _boundCard = card;
            _boundCard.PoseChanged += ApplyPose;
            ApplyPose();
        }

        private void UnbindCard()
        {
            if (_boundCard != null) _boundCard.PoseChanged -= ApplyPose;
            _boundCard = null;
        }

        private void Refresh()
        {
            EnsureView();
            if (viewRoot == null) return;

            bool hasPresentation = _combatant != null || !string.IsNullOrWhiteSpace(_previewName);
            if (viewRoot.gameObject.activeSelf != hasPresentation) viewRoot.gameObject.SetActive(hasPresentation);
            if (!hasPresentation) return;
            if (_held && Time.unscaledTime < _holdUntil) return;
            _held = false;

            int currentHealth = _combatant != null ? _combatant.Health : _previewMaximumHealth;
            int maximumHealth = Mathf.Max(1, _combatant != null ? _combatant.MaxHealth : _previewMaximumHealth);
            int currentShield = _combatant != null ? _combatant.Shield : 0;
            string displayName = (_combatant != null ? _combatant.DisplayName : _previewName) ?? string.Empty;
            bool alive = _combatant == null || _combatant.IsAlive;

            if (_displayedName != displayName)
            {
                _displayedName = displayName;
                if (nameText != null) nameText.text = displayName;
            }

            if (_displayedHealth != currentHealth || _displayedMaximumHealth != maximumHealth)
            {
                int previousHealth = _displayedHealth;
                bool first = previousHealth == int.MinValue || _shownHealth < 0f || _combatant == null;
                _displayedHealth = currentHealth;
                _displayedMaximumHealth = maximumHealth;
                if (first)
                {
                    SetHealthImmediate(currentHealth, maximumHealth);
                }
                else
                {
                    BeginHealthAnimation(previousHealth, currentHealth);
                    bool lost = currentHealth < previousHealth;
                    Flash(lost ? (_plate != null ? _plate.DestelloDano : new Color(1f, 0.25f, 0.2f)) : (_plate != null ? _plate.DestelloCura : new Color(0.35f, 1f, 0.6f)));
                    Punch(lost ? 0.2f : 0.14f);
                }
            }

            if (_displayedShield != currentShield)
            {
                int previousShield = _displayedShield;
                _displayedShield = currentShield;
                MarksVersion++;
                bool showShield = currentShield > 0;
                if (shieldText != null) shieldText.text = showShield ? currentShield.ToString() : string.Empty;
                if (_shieldChip != null && _shieldChip.gameObject.activeSelf != showShield) _shieldChip.gameObject.SetActive(showShield);
                ConfigureVitalsLayout(showShield, _displayedCooldown > 0);
                if (previousShield != int.MinValue && _combatant != null)
                {
                    Flash(_plate != null ? _plate.DestelloEscudo : new Color(0.45f, 0.78f, 1f));
                    Punch(0.12f);
                }
            }

            // Ability cooldown: a purple chip with an hourglass and the turns left, only while it counts down.
            int currentCooldown = CurrentCooldown();
            if (_displayedCooldown != currentCooldown)
            {
                _displayedCooldown = currentCooldown;
                MarksVersion++;
                bool showCooldown = currentCooldown > 0;
                if (cooldownText != null) cooldownText.text = showCooldown ? currentCooldown.ToString() : string.Empty;
                if (_cooldownChip != null && _cooldownChip.gameObject.activeSelf != showCooldown) _cooldownChip.gameObject.SetActive(showCooldown);
                ConfigureVitalsLayout(currentShield > 0, showCooldown);
            }

            RefreshEffectMarks();

            if (!_hasDisplayedAlive || _displayedAlive != alive)
            {
                _hasDisplayedAlive = true;
                _displayedAlive = alive;
                MarksVersion++;
                // En vida, los textos llevan el color que tengan en el prefab de la placa; al caer, el que diga la placa.
                Color fallen = _plate != null ? _plate.TextoCaido : new Color(0.68f, 0.68f, 0.68f, 1f);
                if (nameText != null) nameText.color = alive ? _nameColor : fallen;
                if (healthText != null) healthText.color = alive ? _healthColor : fallen;
                if (_shieldChip != null && !alive) _shieldChip.color = _plate != null ? _plate.ChipEscudoCaido : new Color(0.4f, 0.42f, 0.5f, 0.95f);
                if (_cooldownChip != null && !alive) _cooldownChip.gameObject.SetActive(false);
            }
        }

        private void InvalidatePresentationState()
        {
            _displayedName = null;
            _displayedHealth = int.MinValue;
            _displayedMaximumHealth = int.MinValue;
            _displayedShield = int.MinValue;
            _displayedCooldown = int.MinValue;
            _hasDisplayedAlive = false;
            _shownHealth = -1f;
            _healthAnimStart = -1f;
            _ghostAnimStart = -1f;
            _held = false;
            _punch = 1f;
        }

        private void SetHealthImmediate(int health, int maximumHealth)
        {
            _shownHealth = health;
            _healthAnimStart = -1f;
            _ghostAnimStart = -1f;
            ApplyHealthVisual(health, maximumHealth, health);
            UpdateThresholdMarks(Time.unscaledTime, maximumHealth, false); // a bar that starts below a threshold shows it spent, with no flash
            if (_ghostFill != null)
                _ghostFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(health / (float)maximumHealth), 1f);
        }

        private void BeginHealthAnimation(int from, int to)
        {
            _healthFrom = _shownHealth >= 0f ? _shownHealth : from;
            _healthTo = to;
            _healthAnimStart = Time.unscaledTime;
            // The ghost keeps the larger of the two values so heals also read as growth.
            _ghostFrom = _ghostAnimStart >= 0f && _ghostFill != null
                ? _ghostFill.rectTransform.anchorMax.x * Mathf.Max(1, _displayedMaximumHealth)
                : Mathf.Max(_healthFrom, to);
            _ghostFrom = Mathf.Max(_ghostFrom, Mathf.Max(_healthFrom, to));
            _ghostAnimStart = Time.unscaledTime;
            _animating = true;
            PerformanceFrameBudget.RequestFullRate(GhostDelay + GhostDuration + 0.2f);
        }

        private void ApplyHealthVisual(float health, int maximumHealth, int? exactHealth = null)
        {
            // Overheal is real health, but both the green fill and ghost stay inside the bar.
            float ratio = Mathf.Clamp01(health / Mathf.Max(1, maximumHealth));
            int shown = exactHealth ?? (health >= int.MaxValue ? int.MaxValue : Mathf.RoundToInt(health));
            if (healthText != null) healthText.text = $"{shown}/{maximumHealth}";
            if (healthFill == null) return;
            healthFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            // Belmont's bars stay red: a full bar is deep crimson, a dying one burns orange.
            healthFill.color = Color.Lerp(
                _plate != null ? _plate.BarraVacia : new Color(1f, 0.46f, 0.22f, 1f),
                _plate != null ? _plate.BarraLlena : new Color(0.80f, 0.10f, 0.21f, 1f),
                ratio);
        }

        private void Flash(Color color)
        {
            _flashColor = color;
            _flashStart = Time.unscaledTime;
            _animating = true;
            PerformanceFrameBudget.RequestFullRate(0.7f);
        }

        private void Punch(float strength)
        {
            _punchStrength = strength;
            _punchStart = Time.unscaledTime;
            _animating = true;
        }

        private void Update()
        {
            if (!_animating) return;
            float now = Time.unscaledTime;
            if (_held)
            {
                if (now >= _holdUntil)
                {
                    _held = false;
                    Refresh();
                }
                else return;
            }
            bool active = false;
            int maximumHealth = Mathf.Max(1, _displayedMaximumHealth == int.MinValue ? 1 : _displayedMaximumHealth);

            if (_healthAnimStart >= 0f)
            {
                float t = Mathf.Clamp01((now - _healthAnimStart) / DrainDuration);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                _shownHealth = Mathf.Lerp(_healthFrom, _healthTo, eased);
                ApplyHealthVisual(_shownHealth, maximumHealth, t >= 1f ? _displayedHealth : (int?)null);
                if (t >= 1f) _healthAnimStart = -1f;
                else active = true;
            }

            if (UpdateThresholdMarks(now, maximumHealth, true)) active = true;

            if (_ghostAnimStart >= 0f && _ghostFill != null)
            {
                float t = Mathf.Clamp01((now - _ghostAnimStart - GhostDelay) / GhostDuration);
                float eased = t * t;
                float ghost = Mathf.Lerp(_ghostFrom, _healthTo, eased);
                _ghostFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ghost / maximumHealth), 1f);
                if (t >= 1f) _ghostAnimStart = -1f;
                else active = true;
            }

            if (_flashOverlay != null)
            {
                float t = Mathf.Clamp01((now - _flashStart) / 0.6f);
                Color color = _flashColor;
                color.a = 0.62f * (1f - t) * (1f - t);
                _flashOverlay.color = color;
                if (t < 1f) active = true;
            }

            float punchProgress = Mathf.Clamp01((now - _punchStart) / 0.45f);
            float punch = punchProgress < 1f ? 1f + _punchStrength * Mathf.Sin(punchProgress * Mathf.PI) * (1f - punchProgress * 0.5f) : 1f;
            if (!Mathf.Approximately(punch, _punch))
            {
                _punch = punch;
                ApplyPose();
            }
            if (punchProgress < 1f) active = true;

            if (active) PerformanceFrameBudget.RequestFullRate(0.1f);
            _animating = active;
        }

        // ------------------------------------------------------------------ view
        private void EnsureView()
        {
            if (viewRoot != null && nameText != null && healthText != null && healthFill != null)
            {
                ConfigurePresentation();
                return;
            }
            if (card == null) card = GetComponent<Card3D>();
            if (target == null) target = card != null ? card.transform : transform;
            if (target == null) return;

            if (viewRoot == null && !TryAdoptChildPlate() && !TryInstantiatePlate()) CreateFallbackView();
            if (!_fromPrefab) EnsureFallbackAnimationGraphics();
            ConfigurePresentation();
        }

        private void DiscardView()
        {
            if (viewRoot != null && !_isChildPlate) Destroy(viewRoot.gameObject);
            _isChildPlate = false;
            viewRoot = null;
            nameText = null;
            healthText = null;
            shieldText = null;
            cooldownText = null;
            healthFill = null;
            _ghostFill = null;
            _flashOverlay = null;
            _shieldChip = null;
            _shieldIcon = null;
            _cooldownChip = null;
            _cooldownIcon = null;
            _effectsRow = null;
            _effectTemplate = null;
            _effectChips.Clear();
            _displayedEffects = null;
            _thresholdRoot = null;
            _thresholdTemplate = null;
            _thresholdViews.Clear();
            _thresholds.Clear();
            _plate = null;
            _fromPrefab = false;
            _presentationConfigured = false;
        }

        /// <summary>A plate placed by hand under the card (or the boss): its pose is the truth, we only wire it.</summary>
        private bool TryAdoptChildPlate()
        {
            CombatStatusPlate plate = target != null ? target.GetComponentInChildren<CombatStatusPlate>(true) : null;
            if (plate == null) plate = GetComponentInChildren<CombatStatusPlate>(true);
            if (plate == null) return false;
            Wire(plate);
            _isChildPlate = true;
            return true;
        }

        private void Wire(CombatStatusPlate plate)
        {
            _plate = plate;
            viewRoot = plate.Rect;
            nameText = plate.NameText;
            healthText = plate.HealthText;
            shieldText = plate.ShieldText;
            healthFill = plate.HealthFill;
            _ghostFill = plate.GhostFill;
            _flashOverlay = plate.FlashOverlay;
            _shieldChip = plate.ShieldChip;
            _shieldIcon = plate.ShieldIcon;
            if (_shieldIcon != null && _shieldIcon.texture == null) _shieldIcon.texture = CombatVfxIcons.Get(VfxIcon.Shield);
            cooldownText = plate.CooldownText;
            _cooldownChip = plate.CooldownChip;
            _cooldownIcon = plate.CooldownIcon;
            if (_cooldownIcon != null && _cooldownIcon.texture == null) _cooldownIcon.texture = CombatVfxIcons.Get(VfxIcon.Hourglass);
            if (_cooldownChip == null && !_isBoss) EnsureFallbackCooldownChip(); // older plate prefab without the chip
            if (_cooldownChip != null) _cooldownChip.gameObject.SetActive(false);
            _effectsRow = plate.EffectsRow;
            _effectTemplate = plate.EffectChipTemplate;
            _effectChips.Clear();
            _displayedEffects = null;
            if (_effectTemplate != null) _effectTemplate.gameObject.SetActive(false);
            if (_effectsRow != null)
            {
                // A plate placed in the card keeps the marks made in an earlier wiring: reuse them.
                foreach (Transform child in _effectsRow)
                    if (child.name.StartsWith("Marca_") && child.TryGetComponent(out Image existing)) _effectChips.Add(existing);
            }
            _thresholdRoot = plate.ThresholdMarksRoot;
            _thresholdTemplate = plate.ThresholdMarkTemplate;
            _thresholdViews.Clear(); // a new plate makes its own marks: the ones of the old plate went with it
            _thresholds.Clear();
            if (_thresholdTemplate != null) _thresholdTemplate.gameObject.SetActive(false);
            if (_flashOverlay != null) _flashOverlay.color = new Color(1f, 1f, 1f, 0f);
            _baseScale = viewRoot.localScale;
            _lift = plate.Lift;
            _healthAnchorMaxX = healthText != null ? healthText.rectTransform.anchorMax.x : 1f;
            _nameColor = nameText != null ? nameText.color : Color.white;
            _healthColor = healthText != null ? healthText.color : Color.white;
            _healthAnchorMinX = healthText != null ? healthText.rectTransform.anchorMin.x : 0f;
            _fromPrefab = true;
            _plateIsBoss = _isBoss;
            if (nameText == null || healthText == null || healthFill == null)
                Debug.LogWarning($"[CombatCardStatusUI] La placa '{plate.name}' necesita nombre, texto de vida y relleno de barra asignados.", plate);
        }

        /// <summary>No child plate: instantiate the Resources prefab and keep it above the card by code.</summary>
        private bool TryInstantiatePlate()
        {
            CombatStatusPlate prefab = platePrefab;
            if (prefab == null) prefab = Resources.Load<CombatStatusPlate>(_isBoss ? BossPlateResource : HeroPlateResource);
            if (prefab == null) return false;
            CombatStatusPlate instance = Instantiate(prefab, GetWorldRoot(), false);
            instance.name = $"CardStatusUI_{target.GetInstanceID()}";
            Wire(instance);
            _isChildPlate = false;
            return true;
        }

        private void ConfigurePresentation()
        {
            if (_presentationConfigured || viewRoot == null) return;
            if (!_isChildPlate)
            {
                viewRoot.SetParent(GetWorldRoot(), false);
                viewRoot.name = $"CardStatusUI_{target.GetInstanceID()}";
            }
            if (!_fromPrefab) ConfigureFallbackPresentation();
            ConfigureVitalsLayout(_combatant != null && _combatant.Shield > 0, CurrentCooldown() > 0);
            _presentationConfigured = true;
            ApplyPose();
        }

        /// <summary>
        /// The health number leaves room for the chips that share its bar: the shield chip at the
        /// right and the cooldown chip at the left. Only the anchors of the number move; the chips keep
        /// the pose given in the prefab.
        /// </summary>
        private void ConfigureVitalsLayout(bool showShield, bool showCooldown)
        {
            if (healthText == null) return;
            RectTransform healthRect = healthText.rectTransform;
            if (_fromPrefab)
            {
                float shieldFraction = 0f;
                float cooldownFraction = 0f;
                if (viewRoot.sizeDelta.x > 1f)
                {
                    if (showShield && _shieldChip != null)
                        shieldFraction = Mathf.Clamp01((_shieldChip.rectTransform.sizeDelta.x + 16f) / viewRoot.sizeDelta.x);
                    if (showCooldown && _cooldownChip != null)
                        cooldownFraction = Mathf.Clamp01((_cooldownChip.rectTransform.sizeDelta.x + 16f) / viewRoot.sizeDelta.x);
                }
                float minX = showCooldown ? Mathf.Min(0.7f, _healthAnchorMinX + cooldownFraction) : _healthAnchorMinX;
                float maxX = showShield ? Mathf.Max(0.3f, _healthAnchorMaxX - shieldFraction) : _healthAnchorMaxX;
                if (maxX - minX < 0.2f)
                {
                    minX = _healthAnchorMinX;
                    maxX = _healthAnchorMaxX;
                }
                healthRect.anchorMin = new Vector2(minX, healthRect.anchorMin.y);
                healthRect.anchorMax = new Vector2(maxX, healthRect.anchorMax.y);
                return;
            }
            healthRect.anchorMin = new Vector2(showCooldown ? 0.32f : 0f, 0.08f);
            healthRect.anchorMax = new Vector2(showShield ? 0.68f : 1f, 0.5f);
            healthRect.offsetMin = new Vector2(10f, 0f);
            healthRect.offsetMax = new Vector2(-10f, 0f);
        }

        /// <summary>
        /// What waits for this combatant, as small marks under its plate (<see cref="StatusMarks"/> says which and with what
        /// value; this only paints them). Rebuilt only when it changes.
        /// </summary>
        private void RefreshEffectMarks()
        {
            if (_effectsRow == null || _effectTemplate == null || _plate == null) return;
            CombatController owner = _boundController != null ? _boundController : controller;
            StatusMarks.Collect(
                _combatant,
                owner != null && owner.Session != null ? owner.Session.NextBossRollModifier : 0,
                controller != null ? controller.BaseMultiplier : CombatCatalog.DefaultBaseMultiplier,
                _marks);

            var key = new System.Text.StringBuilder();
            for (int i = 0; i < _marks.Count; i++) key.Append((int)_marks[i].Kind).Append(_marks[i].Value).Append('|');
            string current = key.ToString();
            if (current == _displayedEffects) return;
            _displayedEffects = current;
            MarksVersion++;

            while (_effectChips.Count < _marks.Count)
            {
                Image chip = Instantiate(_effectTemplate, _effectsRow, false);
                chip.name = "Marca_" + _effectChips.Count;
                _effectChips.Add(chip);
            }
            // A mark is as wide as the template unless its text needs more room ("+50%" is longer than "+2"): each one
            // takes its own width and the row stays centred. The label stretches with the mark, inset by the icon.
            Vector2 templateSize = _effectTemplate.rectTransform.sizeDelta;
            Text templateLabel = _effectTemplate.GetComponentInChildren<Text>(true);
            float labelInset = templateLabel != null ? templateSize.x - templateLabel.rectTransform.rect.width : 0f;
            float rowWidth = 0f;
            for (int i = 0; i < _effectChips.Count; i++)
            {
                Image chip = _effectChips[i];
                if (chip == null) continue;
                bool used = i < _marks.Count;
                if (chip.gameObject.activeSelf != used) chip.gameObject.SetActive(used);
                if (!used) continue;
                StatusMark mark = _marks[i];
                Color color = MarkColor(mark.Kind);
                RawImage glyph = chip.GetComponentInChildren<RawImage>(true);
                if (glyph != null)
                {
                    glyph.texture = CombatVfxIcons.Get(StatusMarks.Icon(mark.Kind));
                    glyph.color = color;
                }
                float width = templateSize.x;
                Text label = chip.GetComponentInChildren<Text>(true);
                if (label != null)
                {
                    label.text = mark.Value;
                    label.color = color;
                    width = Mathf.Max(width, labelInset + label.preferredWidth);
                }
                chip.rectTransform.sizeDelta = new Vector2(width, templateSize.y);
                rowWidth += width + (i > 0 ? _plate.EffectSpacing : 0f);
            }
            float left = -rowWidth * 0.5f;
            for (int i = 0; i < _marks.Count && i < _effectChips.Count; i++)
            {
                Image chip = _effectChips[i];
                if (chip == null) continue;
                float width = chip.rectTransform.sizeDelta.x;
                chip.rectTransform.anchoredPosition = new Vector2(left + width * 0.5f, 0f);
                left += width + _plate.EffectSpacing;
            }
        }

        /// <summary>Furia and Guardia reuse existing mark colours: no new slot in the plate prefab.</summary>
        private Color MarkColor(StatusMarkKind kind)
        {
            switch (kind)
            {
                case StatusMarkKind.DeathWard:
                case StatusMarkKind.Guard:
                    return _plate.MarcaProteccion;
                case StatusMarkKind.ExtraAction:
                    return _plate.MarcaAccionExtra;
                case StatusMarkKind.AttackBonus:
                case StatusMarkKind.Fury:
                    return _plate.MarcaAtaque;
                case StatusMarkKind.Poison:
                    return _plate.MarcaVeneno;
                default:
                    return _plate.MarcaTirada;
            }
        }

        /// <summary>Turns left on the ability of a living hero; 0 for the boss, the fallen and previews.</summary>
        private int CurrentCooldown()
        {
            return _combatant is HeroCombatantState hero && hero.IsAlive ? hero.AbilityCooldownRemaining : 0;
        }

        private void ApplyPose()
        {
            if (viewRoot == null || target == null) return;
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
                if (_camera == null) _camera = FindAnyObjectByType<Camera>();
            }

            float lift = _fromPrefab ? _lift : _isBoss ? BossLift : HeroLift;
            Vector3 scale = _fromPrefab ? _baseScale * _punch : Vector3.one * ((_isBoss ? BossWidth : HeroWidth) / CanvasWidth * _punch);
            if (_isChildPlate)
            {
                // Authored pose: the plate moves with its card; only the impact punch and the optional billboard touch it.
                viewRoot.localScale = scale;
                if (_plate != null && _plate.FaceCamera && _camera != null) viewRoot.rotation = _camera.transform.rotation;
                return;
            }
            if (_camera == null)
            {
                viewRoot.SetPositionAndRotation(target.position + new Vector3(0f, 0.3f, 0.2f), Quaternion.Euler(45f, 0f, 0f));
                viewRoot.localScale = scale;
                return;
            }

            viewRoot.SetPositionAndRotation(target.position + _camera.transform.up * lift, _camera.transform.rotation);
            viewRoot.localScale = scale;
        }

        private static Transform GetWorldRoot()
        {
            if (_worldRoot != null) return _worldRoot;
            GameObject existing = GameObject.Find("CombatCardStatusWorld");
            if (existing == null) existing = new GameObject("CombatCardStatusWorld");
            _worldRoot = existing.transform;
            return _worldRoot;
        }

        // ------------------------------------------------- threshold marks on the Judge's bar (DAI-42)
        /// <summary>One threshold mark on the plate: the parts of its clone (null when the template lacks one) and how far its crossing has gone.</summary>
        private sealed class ThresholdMarkView
        {
            public RectTransform Root;
            public Image Line;
            public Image Arrow;
            public Vector2 ArrowRest; // the arrow's place in the template, over the line
            public bool Crossed;
            public float FlashStart = -1f;

            public void Paint(Color color, float arrowScale)
            {
                if (Line != null) Line.color = color;
                if (Arrow == null) return;
                Arrow.color = color;
                Arrow.rectTransform.localScale = new Vector3(arrowScale, arrowScale, 1f);
            }
        }

        /// <summary>
        /// One mark per threshold on the Judge's bar, all lit: the reward thresholds of the controller (the catalog's) and the
        /// health threshold of every phase of the boss this plate shows, in preparation or in combat. It runs on every bind, so
        /// a threshold changed in the data moves its mark. A plate without the container or the template has no marks.
        /// </summary>
        private void SetUpThresholdMarks()
        {
            _thresholds.Clear();
            if (_thresholdRoot != null && _thresholdTemplate != null && _bossDefinition != null && controller != null)
            {
                var phases = new List<float>(_bossDefinition.Phases.Count);
                foreach (BossPhaseDefinition phase in _bossDefinition.Phases)
                    if (phase != null) phases.Add(phase.HealthThreshold);
                ThresholdMarks.Build(controller.RewardThresholds, phases, _thresholds);
            }

            while (_thresholdViews.Count < _thresholds.Count) _thresholdViews.Add(CreateThresholdMark());
            for (int i = 0; i < _thresholdViews.Count; i++)
            {
                ThresholdMarkView view = _thresholdViews[i];
                bool used = i < _thresholds.Count;
                view.Root.gameObject.SetActive(used);
                if (!used) continue;

                ThresholdMark mark = _thresholds[i];
                bool reward = mark.Kind == ThresholdMarkKind.Reward;
                float x = ThresholdMarks.AnchorX(mark.Percent);
                view.Root.anchorMin = new Vector2(x, view.Root.anchorMin.y);
                view.Root.anchorMax = new Vector2(x, view.Root.anchorMax.y);
                if (view.Arrow != null)
                    view.Arrow.rectTransform.anchoredPosition = view.ArrowRest + new Vector2(0f, mark.OverReward ? _plate.SeparacionUmbrales : 0f);
                view.Crossed = false;
                view.FlashStart = -1f;
                view.Paint(reward ? _plate.UmbralRecompensa : _plate.UmbralFase, 1f);
            }
        }

        private ThresholdMarkView CreateThresholdMark()
        {
            RectTransform root = Instantiate(_thresholdTemplate, _thresholdRoot, false);
            root.name = "Umbral_" + _thresholdViews.Count;
            T Part<T>(string partName) where T : Component
            {
                Transform part = root.Find(partName);
                return part != null ? part.GetComponent<T>() : null;
            }

            var arrow = Part<Image>("Flecha");
            return new ThresholdMarkView
            {
                Root = root,
                Line = Part<Image>("Linea"),
                Arrow = arrow,
                ArrowRest = arrow != null ? arrow.rectTransform.anchoredPosition : Vector2.zero
            };
        }

        /// <summary>
        /// Turns grey, with a flash, every mark the bar has reached. It reads <c>_shownHealth</c>, the animated value, never the
        /// domain's: a mark goes out as the bar drains past it, not before, and a held plate does not get here. A crossed mark
        /// stays grey even if the health grows back, until the next bind. Returns true while a flash is playing.
        /// </summary>
        /// <param name="flash">False when the bar jumps to its value (the first one of a bind): the marks below it are already grey.</param>
        private bool UpdateThresholdMarks(float now, int maximumHealth, bool flash)
        {
            float shownPercent = _shownHealth * 100f / maximumHealth; // the reward tracker's own percent, of the health on screen
            bool flashing = false;
            for (int i = 0; i < _thresholds.Count; i++)
            {
                ThresholdMarkView view = _thresholdViews[i];
                if (!view.Crossed && ThresholdMarks.IsCrossed(shownPercent, _thresholds[i].Percent))
                {
                    view.Crossed = true;
                    view.FlashStart = flash ? now : -1f;
                    if (!flash) view.Paint(_plate.UmbralCruzado, 1f);
                }

                if (view.FlashStart < 0f) continue;
                float t = Mathf.Clamp01((now - view.FlashStart) / _plate.DuracionDestelloUmbral);
                float eased = 1f - (1f - t) * (1f - t);
                view.Paint(Color.Lerp(_plate.UmbralDestello, _plate.UmbralCruzado, eased), Mathf.Lerp(_plate.EscalaDestelloUmbral, 1f, eased));
                if (t >= 1f) view.FlashStart = -1f;
                else flashing = true;
            }
            return flashing;
        }

        // ------------------------------------------------- fallback (no prefab)
        private void CreateFallbackView()
        {
            var rootObject = new GameObject("CardStatusUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            rootObject.transform.SetParent(GetWorldRoot(), false);
            viewRoot = (RectTransform)rootObject.transform;
            viewRoot.name = $"CardStatusUI_{target.GetInstanceID()}";

            Canvas canvas = rootObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 90;

            CanvasScaler scaler = rootObject.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 12f;
            scaler.referencePixelsPerUnit = 100f;

            Image background = rootObject.AddComponent<Image>();
            CombatUITheme.SkinPlate(background, PlateStyle.Dark, 0.92f);
            background.raycastTarget = false;

            var barObject = new GameObject("HealthBar", typeof(RectTransform), typeof(Image));
            barObject.transform.SetParent(viewRoot, false);
            RectTransform barRect = (RectTransform)barObject.transform;
            Image barBackground = barObject.GetComponent<Image>();
            CombatUITheme.SkinPlate(barBackground, PlateStyle.Inset, 1f);
            barBackground.raycastTarget = false;

            var fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObject.transform.SetParent(barRect, false);
            RectTransform fillRect = (RectTransform)fillObject.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);
            healthFill = fillObject.GetComponent<Image>();
            healthFill.color = new Color(0.18f, 0.78f, 0.36f, 1f);
            healthFill.raycastTarget = false;

            nameText = CreateText("Name", viewRoot, 64, FontStyle.Bold, TextAnchor.MiddleCenter);
            healthText = CreateText("Health", viewRoot, 56, FontStyle.Bold, TextAnchor.MiddleCenter);
            EnsureFallbackShieldChip();
            if (!_isBoss) EnsureFallbackCooldownChip();
        }

        private void EnsureFallbackAnimationGraphics()
        {
            if (viewRoot == null || healthFill == null) return;
            if (_ghostFill == null)
            {
                RectTransform bar = healthFill.rectTransform.parent as RectTransform;
                if (bar != null)
                {
                    var ghostObject = new GameObject("Ghost", typeof(RectTransform), typeof(Image));
                    ghostObject.transform.SetParent(bar, false);
                    RectTransform ghostRect = (RectTransform)ghostObject.transform;
                    ghostRect.anchorMin = Vector2.zero;
                    ghostRect.anchorMax = Vector2.one;
                    ghostRect.offsetMin = new Vector2(2f, 2f);
                    ghostRect.offsetMax = new Vector2(-2f, -2f);
                    _ghostFill = ghostObject.GetComponent<Image>();
                    _ghostFill.color = new Color(1f, 0.86f, 0.7f, 0.85f);
                    _ghostFill.raycastTarget = false;
                    ghostRect.SetSiblingIndex(healthFill.rectTransform.GetSiblingIndex());
                }
            }
            if (_flashOverlay == null)
            {
                var flashObject = new GameObject("Flash", typeof(RectTransform), typeof(Image));
                flashObject.transform.SetParent(viewRoot, false);
                RectTransform flashRect = (RectTransform)flashObject.transform;
                flashRect.anchorMin = Vector2.zero;
                flashRect.anchorMax = Vector2.one;
                flashRect.offsetMin = flashRect.offsetMax = Vector2.zero;
                _flashOverlay = flashObject.GetComponent<Image>();
                _flashOverlay.color = new Color(1f, 1f, 1f, 0f);
                _flashOverlay.raycastTarget = false;
            }
            _flashOverlay.rectTransform.SetAsLastSibling();
        }

        private void ConfigureFallbackPresentation()
        {
            float width = _isBoss ? BossWidth : HeroWidth;
            float height = _isBoss ? BossHeight : HeroHeight;
            float scale = width / CanvasWidth;
            viewRoot.sizeDelta = new Vector2(CanvasWidth, height / scale);
            viewRoot.localScale = Vector3.one * scale;

            Outline outline = viewRoot.GetComponent<Outline>();
            if (outline != null) outline.effectColor = _isBoss ? new Color(0.95f, 0.3f, 0.2f, 0.95f) : new Color(0.9f, 0.58f, 0.2f, 0.95f);

            RectTransform nameRect = nameText.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 0.5f);
            nameRect.anchorMax = Vector2.one;
            nameRect.offsetMin = new Vector2(10f, 0f);
            nameRect.offsetMax = new Vector2(-10f, -3f);
            nameText.fontSize = _isBoss ? 76 : 72;
            nameText.resizeTextForBestFit = true;
            nameText.resizeTextMinSize = 38;
            nameText.resizeTextMaxSize = nameText.fontSize;
            nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
            nameText.verticalOverflow = VerticalWrapMode.Truncate;

            RectTransform barRect = healthFill.rectTransform.parent as RectTransform;
            if (barRect != null)
            {
                barRect.anchorMin = new Vector2(0f, 0.08f);
                barRect.anchorMax = new Vector2(1f, 0.5f);
                barRect.offsetMin = new Vector2(10f, 4f);
                barRect.offsetMax = new Vector2(-10f, -4f);
            }

            healthText.fontSize = _isBoss ? 60 : 56;
            healthText.resizeTextForBestFit = true;
            healthText.resizeTextMinSize = 30;
            healthText.resizeTextMaxSize = healthText.fontSize;
            healthText.rectTransform.SetAsLastSibling();
            if (_shieldChip != null) _shieldChip.rectTransform.SetAsLastSibling();
            if (_cooldownChip != null) _cooldownChip.rectTransform.SetAsLastSibling();
            if (_flashOverlay != null) _flashOverlay.rectTransform.SetAsLastSibling();
        }

        private void EnsureFallbackShieldChip()
        {
            if (_shieldChip == null)
            {
                var chipObject = new GameObject("ShieldChip", typeof(RectTransform), typeof(Image));
                chipObject.transform.SetParent(viewRoot, false);
                _shieldChip = chipObject.GetComponent<Image>();
                _shieldChip.color = new Color(0.2f, 0.5f, 0.95f, 0.95f);
                _shieldChip.raycastTarget = false;
                RectTransform chipRect = _shieldChip.rectTransform;
                chipRect.anchorMin = new Vector2(1f, 0.06f);
                chipRect.anchorMax = new Vector2(1f, 0.52f);
                chipRect.pivot = new Vector2(1f, 0.5f);
                chipRect.sizeDelta = new Vector2(118f, 0f);
                chipRect.anchoredPosition = new Vector2(-8f, 0f);
                Outline chipOutline = chipObject.AddComponent<Outline>();
                chipOutline.effectColor = new Color(0.02f, 0.02f, 0.05f, 0.8f);
                chipOutline.effectDistance = new Vector2(1.5f, -1.5f);
            }
            if (_shieldIcon == null)
            {
                var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                iconObject.transform.SetParent(_shieldChip.transform, false);
                _shieldIcon = iconObject.GetComponent<RawImage>();
                _shieldIcon.texture = CombatVfxIcons.Get(VfxIcon.Shield);
                _shieldIcon.color = new Color(0.85f, 0.94f, 1f, 1f);
                _shieldIcon.raycastTarget = false;
                RectTransform iconRect = _shieldIcon.rectTransform;
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.sizeDelta = new Vector2(44f, 44f);
                iconRect.anchoredPosition = new Vector2(8f, 0f);
            }
            if (shieldText == null)
                shieldText = CreateText("Shield", _shieldChip.transform, 46, FontStyle.Bold, TextAnchor.MiddleCenter);
            RectTransform textRect = shieldText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(52f, 0f);
            textRect.offsetMax = new Vector2(-6f, 0f);
            shieldText.color = Color.white;
            _shieldChip.gameObject.SetActive(_combatant != null && _combatant.Shield > 0);
        }

        /// <summary>Mirror of the shield chip on the left of the bar: hourglass icon and the turns left.</summary>
        private void EnsureFallbackCooldownChip()
        {
            if (viewRoot == null) return;
            if (_cooldownChip == null)
            {
                var chipObject = new GameObject("CooldownChip", typeof(RectTransform), typeof(Image));
                chipObject.transform.SetParent(viewRoot, false);
                _cooldownChip = chipObject.GetComponent<Image>();
                _cooldownChip.color = new Color(0.62f, 0.32f, 0.88f, 0.95f);
                _cooldownChip.raycastTarget = false;
                RectTransform chipRect = _cooldownChip.rectTransform;
                chipRect.anchorMin = new Vector2(0f, 0.06f);
                chipRect.anchorMax = new Vector2(0f, 0.52f);
                chipRect.pivot = new Vector2(0f, 0.5f);
                chipRect.sizeDelta = new Vector2(118f, 0f);
                chipRect.anchoredPosition = new Vector2(8f, 0f);
                Outline chipOutline = chipObject.AddComponent<Outline>();
                chipOutline.effectColor = new Color(0.02f, 0.02f, 0.05f, 0.8f);
                chipOutline.effectDistance = new Vector2(1.5f, -1.5f);
            }
            if (_cooldownIcon == null)
            {
                var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                iconObject.transform.SetParent(_cooldownChip.transform, false);
                _cooldownIcon = iconObject.GetComponent<RawImage>();
                _cooldownIcon.texture = CombatVfxIcons.Get(VfxIcon.Hourglass);
                _cooldownIcon.color = new Color(0.96f, 0.9f, 1f, 1f);
                _cooldownIcon.raycastTarget = false;
                RectTransform iconRect = _cooldownIcon.rectTransform;
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.sizeDelta = new Vector2(44f, 44f);
                iconRect.anchoredPosition = new Vector2(8f, 0f);
            }
            if (cooldownText == null)
                cooldownText = CreateText("Cooldown", _cooldownChip.transform, 46, FontStyle.Bold, TextAnchor.MiddleCenter);
            RectTransform textRect = cooldownText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(52f, 0f);
            textRect.offsetMax = new Vector2(-6f, 0f);
            cooldownText.color = Color.white;
            _cooldownChip.gameObject.SetActive(CurrentCooldown() > 0);
        }

        private Text CreateText(string objectName, Transform parent, int fontSize, FontStyle fontStyle, TextAnchor alignment)
        {
            if (_font == null) _font = CombatUITheme.Title;
            var textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text), typeof(Shadow));
            textObject.transform.SetParent(parent, false);
            Text text = textObject.GetComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Normal;
            text.alignment = alignment;
            text.color = CombatUITheme.Ivory;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            Shadow shadow = textObject.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
