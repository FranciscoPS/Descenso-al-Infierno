using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Name, health bar and shield of one combatant, drawn on a small world-space plate
    /// that lives INSIDE the screen footprint of its own card (or of the boss body). Because
    /// the plate never leaves that footprint it can never overlap a neighbouring card, the
    /// boss or another plate, whatever the layout. It is billboarded towards the camera and
    /// scales with distance like the card itself. The health number sits on the bar, the
    /// shield is a blue chip with the shield pictogram, and there is no other text.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatCardStatusUI : MonoBehaviour
    {
        [SerializeField] private Card3D card;
        [SerializeField] private Transform target;
        [SerializeField] private CombatController controller;
        [SerializeField] private RectTransform viewRoot;
        [SerializeField] private Text nameText;
        [SerializeField] private Text healthText;
        [SerializeField] private Text shieldText;
        [SerializeField] private Image healthFill;

        // Plate metrics in world units. A card is a 0.85 cube seen from a 47° camera: its
        // on-screen footprint is ~0.85 wide and ~0.66 tall (along camera up). The plate stays
        // inside that, lifted so its bottom edge clears the card's top face.
        private const float CanvasWidth = 420f;
        private const float HeroWidth = 1.2f;
        private const float HeroHeight = 0.46f;
        private const float HeroLift = 0.3f;
        private const float BossWidth = 1.6f;
        private const float BossHeight = 0.6f;
        private const float BossLift = 0.5f;
        private const float HoldTimeout = 12f; // beats hold ≥4 s each; the release always comes from the feedback
        private const float DrainDuration = 0.55f;
        private const float GhostDelay = 0.45f;
        private const float GhostDuration = 0.5f;

        private CombatantState _combatant;
        private string _previewName;
        private int _previewMaximumHealth;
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
        private bool _displayedAlive;
        private bool _hasDisplayedAlive;
        private static Transform _worldRoot;

        // Animated presentation: the bar drains after the impact is shown, a pale ghost
        // segment lags behind it (fighting-game style) and the plate flashes and punches.
        private Image _ghostFill;
        private Image _flashOverlay;
        private Image _shieldChip;
        private RawImage _shieldIcon;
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
            CombatCameraRig.CameraFramed += ApplyPose;
            Refresh();
        }

        private void OnDisable()
        {
            CombatCameraRig.CameraFramed -= ApplyPose;
            UnbindController();
            UnbindCard();
            if (viewRoot != null) viewRoot.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            UnbindController();
            UnbindCard();
            if (viewRoot != null) Destroy(viewRoot.gameObject);
        }

        public void Configure(Card3D cardView, HeroCombatantState hero, CombatController combatController)
        {
            ConfigureTarget(
                cardView != null ? cardView.transform : transform,
                cardView,
                hero,
                hero?.Definition?.DisplayName,
                hero?.Definition?.MaxHealth ?? 1,
                combatController,
                false);
        }

        public void Bind(HeroCombatantState hero, CombatController combatController)
        {
            Configure(card != null ? card : GetComponent<Card3D>(), hero, combatController);
        }

        public void Configure(Card3D cardView, HeroDefinition definition, CombatController combatController)
        {
            ConfigureTarget(
                cardView != null ? cardView.transform : transform,
                cardView,
                null,
                definition?.DisplayName,
                definition?.MaxHealth ?? 1,
                combatController,
                false);
        }

        public void Configure(Transform targetView, BossCombatantState boss, CombatController combatController)
        {
            ConfigureTarget(
                targetView,
                null,
                boss,
                boss?.Definition?.DisplayName,
                boss?.Definition?.MaxHealth ?? 1,
                combatController,
                true);
        }

        public void Configure(Transform targetView, BossDefinition definition, CombatController combatController)
        {
            ConfigureTarget(
                targetView,
                null,
                null,
                definition?.DisplayName,
                definition?.MaxHealth ?? 1,
                combatController,
                true);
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

        private void ConfigureTarget(
            Transform targetView,
            Card3D cardView,
            CombatantState combatant,
            string previewName,
            int previewMaximumHealth,
            CombatController combatController,
            bool isBoss)
        {
            UnbindController();
            UnbindCard();
            card = cardView != null ? cardView : GetComponent<Card3D>();
            target = targetView != null ? targetView : card != null ? card.transform : transform;
            _combatant = combatant;
            _previewName = previewName;
            _previewMaximumHealth = Mathf.Max(1, previewMaximumHealth);
            _isBoss = isBoss || combatant is BossCombatantState;
            controller = combatController;
            _presentationConfigured = false;
            InvalidatePresentationState();
            EnsureView();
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
                nameText.text = displayName;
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
                    Flash(lost ? new Color(1f, 0.25f, 0.2f) : new Color(0.35f, 1f, 0.6f));
                    Punch(lost ? 0.2f : 0.14f);
                }
            }

            if (_displayedShield != currentShield)
            {
                int previousShield = _displayedShield;
                _displayedShield = currentShield;
                bool showShield = currentShield > 0;
                shieldText.text = showShield ? currentShield.ToString() : string.Empty;
                if (_shieldChip != null && _shieldChip.gameObject.activeSelf != showShield) _shieldChip.gameObject.SetActive(showShield);
                ConfigureVitalsLayout(showShield);
                if (previousShield != int.MinValue && _combatant != null)
                {
                    Flash(new Color(0.45f, 0.78f, 1f));
                    Punch(0.12f);
                }
            }

            if (!_hasDisplayedAlive || _displayedAlive != alive)
            {
                _hasDisplayedAlive = true;
                _displayedAlive = alive;
                Color textColor = alive ? Color.white : new Color(0.68f, 0.68f, 0.68f, 1f);
                nameText.color = textColor;
                healthText.color = textColor;
                shieldText.color = Color.white;
                if (_shieldChip != null) _shieldChip.color = alive ? new Color(0.2f, 0.5f, 0.95f, 0.95f) : new Color(0.4f, 0.42f, 0.5f, 0.95f);
            }
        }

        private void InvalidatePresentationState()
        {
            _displayedName = null;
            _displayedHealth = int.MinValue;
            _displayedMaximumHealth = int.MinValue;
            _displayedShield = int.MinValue;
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
            ApplyHealthVisual(health, maximumHealth);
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

        private void ApplyHealthVisual(float health, int maximumHealth)
        {
            float ratio = Mathf.Clamp01(health / Mathf.Max(1, maximumHealth));
            healthText.text = $"{Mathf.RoundToInt(health)}/{maximumHealth}";
            healthFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            healthFill.color = Color.Lerp(
                new Color(0.82f, 0.12f, 0.12f, 1f),
                new Color(0.18f, 0.78f, 0.36f, 1f),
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
                ApplyHealthVisual(_shownHealth, maximumHealth);
                if (t >= 1f) _healthAnimStart = -1f;
                else active = true;
            }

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
            if (viewRoot != null && nameText != null && healthText != null && shieldText != null && healthFill != null)
            {
                ConfigurePresentation();
                return;
            }
            if (card == null) card = GetComponent<Card3D>();
            if (target == null) target = card != null ? card.transform : transform;
            if (target == null) return;

            Transform worldRoot = GetWorldRoot();
            Transform existing = worldRoot.Find($"CardStatusUI_{target.GetInstanceID()}");
            if (existing == null && card != null) existing = card.transform.Find("CardStatusUI");
            if (existing != null)
            {
                viewRoot = existing as RectTransform;
                if (viewRoot != null)
                {
                    nameText = FindText(viewRoot, "Name");
                    healthText = FindText(viewRoot, "Health");
                    shieldText = FindText(viewRoot, "Shield");
                    if (shieldText == null) shieldText = FindText(viewRoot, "ShieldChip/Shield");
                    Transform fill = viewRoot.Find("HealthBar/Fill");
                    if (fill != null) healthFill = fill.GetComponent<Image>();
                    Transform ghost = viewRoot.Find("HealthBar/Ghost");
                    if (ghost != null) _ghostFill = ghost.GetComponent<Image>();
                    Transform flash = viewRoot.Find("Flash");
                    if (flash != null) _flashOverlay = flash.GetComponent<Image>();
                    Transform chip = viewRoot.Find("ShieldChip");
                    if (chip != null) _shieldChip = chip.GetComponent<Image>();
                }
            }

            if (viewRoot == null) CreateView();
            else EnsureShieldChip();
            EnsureAnimationGraphics();
            ConfigurePresentation();
        }

        private void EnsureAnimationGraphics()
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

        private void CreateView()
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
            background.color = new Color(0.025f, 0.025f, 0.045f, 0.84f);
            background.raycastTarget = false;

            Outline outline = rootObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.9f, 0.58f, 0.2f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            // Bar first so the texts created after it draw on top of the fill.
            var barObject = new GameObject("HealthBar", typeof(RectTransform), typeof(Image));
            barObject.transform.SetParent(viewRoot, false);
            RectTransform barRect = (RectTransform)barObject.transform;
            Image barBackground = barObject.GetComponent<Image>();
            barBackground.color = new Color(0.1f, 0.1f, 0.14f, 1f);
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

            nameText = CreateText("Name", viewRoot, 60, FontStyle.Bold, TextAnchor.MiddleCenter);
            healthText = CreateText("Health", viewRoot, 52, FontStyle.Bold, TextAnchor.MiddleCenter);
            EnsureShieldChip();
        }

        private void ConfigurePresentation()
        {
            if (_presentationConfigured || viewRoot == null) return;
            viewRoot.SetParent(GetWorldRoot(), false);
            viewRoot.name = $"CardStatusUI_{target.GetInstanceID()}";
            float width = _isBoss ? BossWidth : HeroWidth;
            float height = _isBoss ? BossHeight : HeroHeight;
            float scale = width / CanvasWidth;
            viewRoot.sizeDelta = new Vector2(CanvasWidth, height / scale);
            viewRoot.localScale = Vector3.one * scale;

            Canvas canvas = viewRoot.GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 90;
            }

            Image background = viewRoot.GetComponent<Image>();
            if (background != null)
            {
                background.color = new Color(0.025f, 0.025f, 0.045f, 0.84f);
                background.raycastTarget = false;
            }

            Outline outline = viewRoot.GetComponent<Outline>();
            if (outline == null) outline = viewRoot.gameObject.AddComponent<Outline>();
            outline.effectColor = _isBoss ? new Color(0.95f, 0.3f, 0.2f, 0.95f) : new Color(0.9f, 0.58f, 0.2f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            RectTransform nameRect = nameText.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 0.52f);
            nameRect.anchorMax = Vector2.one;
            nameRect.offsetMin = new Vector2(10f, 0f);
            nameRect.offsetMax = new Vector2(-10f, -3f);
            nameText.fontSize = _isBoss ? 68 : 64;
            nameText.resizeTextForBestFit = true;
            nameText.resizeTextMinSize = 34;
            nameText.resizeTextMaxSize = _isBoss ? 68 : 64;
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
            healthText.resizeTextMaxSize = _isBoss ? 60 : 56;
            healthText.rectTransform.SetAsLastSibling();
            if (_shieldChip != null) _shieldChip.rectTransform.SetAsLastSibling();
            if (_flashOverlay != null) _flashOverlay.rectTransform.SetAsLastSibling();

            ConfigureVitalsLayout(_combatant != null && _combatant.Shield > 0);
            _presentationConfigured = true;
            ApplyPose();
        }

        private void EnsureShieldChip()
        {
            if (_shieldChip == null && viewRoot != null)
            {
                Transform existing = viewRoot.Find("ShieldChip");
                if (existing != null) _shieldChip = existing.GetComponent<Image>();
            }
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
                Transform existingIcon = _shieldChip.transform.Find("Icon");
                if (existingIcon != null) _shieldIcon = existingIcon.GetComponent<RawImage>();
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
                iconRect.anchorMin = new Vector2(0f, 0.5f);
                iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.sizeDelta = new Vector2(44f, 44f);
                iconRect.anchoredPosition = new Vector2(8f, 0f);
            }
            if (shieldText == null) shieldText = FindText(_shieldChip.transform, "Shield");
            if (shieldText == null)
                shieldText = CreateText("Shield", _shieldChip.transform, 46, FontStyle.Bold, TextAnchor.MiddleCenter);
            RectTransform textRect = shieldText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(52f, 0f);
            textRect.offsetMax = new Vector2(-6f, 0f);
            shieldText.color = Color.white;
            shieldText.raycastTarget = false;
            _shieldChip.gameObject.SetActive(_combatant != null && _combatant.Shield > 0);
        }

        /// <summary>The health number sits on the bar; with a shield it leaves room for the chip at the right.</summary>
        private void ConfigureVitalsLayout(bool showShield)
        {
            if (healthText == null) return;
            RectTransform healthRect = healthText.rectTransform;
            healthRect.anchorMin = new Vector2(0f, 0.08f);
            healthRect.anchorMax = new Vector2(showShield ? 0.68f : 1f, 0.5f);
            healthRect.offsetMin = new Vector2(10f, 0f);
            healthRect.offsetMax = new Vector2(-10f, 0f);
        }

        private void ApplyPose()
        {
            if (viewRoot == null || target == null) return;
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
                if (_camera == null) _camera = FindAnyObjectByType<Camera>();
            }

            float width = _isBoss ? BossWidth : HeroWidth;
            float lift = _isBoss ? BossLift : HeroLift;
            float scale = width / CanvasWidth * _punch;
            if (_camera == null)
            {
                viewRoot.SetPositionAndRotation(
                    target.position + new Vector3(0f, 0.3f, 0.2f),
                    Quaternion.Euler(45f, 0f, 0f));
                viewRoot.localScale = Vector3.one * scale;
                return;
            }

            viewRoot.SetPositionAndRotation(
                target.position + _camera.transform.up * lift,
                _camera.transform.rotation);
            viewRoot.localScale = Vector3.one * scale;
        }

        private static Transform GetWorldRoot()
        {
            if (_worldRoot != null) return _worldRoot;
            GameObject existing = GameObject.Find("CombatCardStatusWorld");
            if (existing == null) existing = new GameObject("CombatCardStatusWorld");
            _worldRoot = existing.transform;
            return _worldRoot;
        }

        private Text CreateText(
            string objectName,
            Transform parent,
            int fontSize,
            FontStyle fontStyle,
            TextAnchor alignment)
        {
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text), typeof(Shadow));
            textObject.transform.SetParent(parent, false);
            Text text = textObject.GetComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            Shadow shadow = textObject.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        private static Text FindText(Transform root, string childName)
        {
            Transform child = root.Find(childName);
            return child != null ? child.GetComponent<Text>() : null;
        }
    }
}
