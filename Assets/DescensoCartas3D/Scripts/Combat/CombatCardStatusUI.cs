using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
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
        [SerializeField, Min(0.1f)] private float screenUpOffset = 1.6f;
        [SerializeField, Min(0.0001f)] private float worldScale = 0.0055f;
        [SerializeField, Min(0.1f)] private float enemyScreenUpOffset = 1.35f;
        [SerializeField, Min(0.0001f)] private float enemyWorldScale = 0.0043f;

        private CombatantState _combatant;
        private string _previewName;
        private int _previewMaximumHealth;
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
        private const float ReferenceDepth = 16f;
        private const float LaneSpacing = 0.95f;

        public HeroCombatantState Hero => _combatant as HeroCombatantState;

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
            if (viewRoot != null) Destroy(viewRoot.gameObject);
        }

        private void OnValidate()
        {
            screenUpOffset = Mathf.Max(0.1f, screenUpOffset);
            worldScale = Mathf.Max(0.0001f, worldScale);
            enemyScreenUpOffset = Mathf.Max(0.1f, enemyScreenUpOffset);
            enemyWorldScale = Mathf.Max(0.0001f, enemyWorldScale);
        }

        public void Configure(Card3D cardView, HeroCombatantState hero, CombatController combatController)
        {
            ConfigureTarget(
                cardView != null ? cardView.transform : transform,
                cardView,
                hero,
                hero?.Definition?.DisplayName,
                hero?.Definition?.MaxHealth ?? 1,
                combatController);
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
                combatController);
        }

        public void Configure(Transform targetView, BossCombatantState boss, CombatController combatController)
        {
            ConfigureTarget(
                targetView,
                null,
                boss,
                boss?.Definition?.DisplayName,
                boss?.Definition?.MaxHealth ?? 1,
                combatController);
        }

        public void Configure(Transform targetView, BossDefinition definition, CombatController combatController)
        {
            ConfigureTarget(
                targetView,
                null,
                null,
                definition?.DisplayName,
                definition?.MaxHealth ?? 1,
                combatController);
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
            CombatController combatController)
        {
            UnbindController();
            UnbindCard();
            card = cardView != null ? cardView : GetComponent<Card3D>();
            target = targetView != null ? targetView : card != null ? card.transform : transform;
            _combatant = combatant;
            _previewName = previewName;
            _previewMaximumHealth = Mathf.Max(1, previewMaximumHealth);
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

            int currentHealth = _combatant != null ? _combatant.Health : _previewMaximumHealth;
            int maximumHealth = Mathf.Max(1, _combatant != null ? _combatant.MaxHealth : _previewMaximumHealth);
            int currentShield = _combatant != null ? _combatant.Shield : 0;
            float healthRatio = Mathf.Clamp01(currentHealth / (float)maximumHealth);
            string displayName = (_combatant != null ? _combatant.DisplayName : _previewName) ?? string.Empty;
            bool alive = _combatant == null || _combatant.IsAlive;

            if (_displayedName != displayName)
            {
                _displayedName = displayName;
                nameText.text = displayName;
            }

            if (_displayedHealth != currentHealth || _displayedMaximumHealth != maximumHealth)
            {
                _displayedHealth = currentHealth;
                _displayedMaximumHealth = maximumHealth;
                healthText.text = $"{currentHealth} / {maximumHealth} PV";
                healthFill.rectTransform.anchorMax = new Vector2(healthRatio, 1f);
                healthFill.color = Color.Lerp(
                    new Color(0.82f, 0.12f, 0.12f, 1f),
                    new Color(0.18f, 0.78f, 0.36f, 1f),
                    healthRatio);
            }

            if (_displayedShield != currentShield)
            {
                _displayedShield = currentShield;
                bool showShield = currentShield > 0;
                shieldText.text = showShield ? $"ESCUDO {currentShield}" : string.Empty;
                if (shieldText.gameObject.activeSelf != showShield) shieldText.gameObject.SetActive(showShield);
                ConfigureVitalsLayout(showShield);
                shieldText.color = alive ? CombatColorPalette.Shield : new Color(0.68f, 0.68f, 0.68f, 1f);
            }

            if (!_hasDisplayedAlive || _displayedAlive != alive)
            {
                _hasDisplayedAlive = true;
                _displayedAlive = alive;
                Color textColor = alive ? Color.white : new Color(0.68f, 0.68f, 0.68f, 1f);
                nameText.color = textColor;
                healthText.color = textColor;
                shieldText.color = alive ? CombatColorPalette.Shield : textColor;
            }
        }

        private void InvalidatePresentationState()
        {
            _displayedName = null;
            _displayedHealth = int.MinValue;
            _displayedMaximumHealth = int.MinValue;
            _displayedShield = int.MinValue;
            _hasDisplayedAlive = false;
        }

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
                    Transform fill = viewRoot.Find("HealthBar/Fill");
                    if (fill != null) healthFill = fill.GetComponent<Image>();
                }
            }

            if (viewRoot == null) CreateView();
            else EnsureShieldText();
            ConfigurePresentation();
        }

        private void CreateView()
        {
            var rootObject = new GameObject("CardStatusUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            rootObject.transform.SetParent(GetWorldRoot(), false);
            viewRoot = (RectTransform)rootObject.transform;
            viewRoot.name = $"CardStatusUI_{target.GetInstanceID()}";
            viewRoot.sizeDelta = new Vector2(560f, 210f);
            viewRoot.localScale = Vector3.one * ResolveWorldScale();

            Canvas canvas = rootObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 90;

            CanvasScaler scaler = rootObject.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 12f;
            scaler.referencePixelsPerUnit = 100f;

            Image background = rootObject.AddComponent<Image>();
            background.color = new Color(0.025f, 0.025f, 0.045f, 0.97f);
            background.raycastTarget = false;

            Outline outline = rootObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.9f, 0.58f, 0.2f, 0.95f);
            outline.effectDistance = new Vector2(3f, -3f);

            nameText = CreateText("Name", viewRoot, 54, FontStyle.Bold, TextAnchor.MiddleCenter);
            RectTransform nameRect = nameText.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 0.56f);
            nameRect.anchorMax = Vector2.one;
            nameRect.offsetMin = new Vector2(12f, 0f);
            nameRect.offsetMax = new Vector2(-12f, -4f);

            healthText = CreateText("Health", viewRoot, 42, FontStyle.Bold, TextAnchor.MiddleCenter);
            EnsureShieldText();
            ConfigureVitalsLayout(false);

            var barObject = new GameObject("HealthBar", typeof(RectTransform), typeof(Image));
            barObject.transform.SetParent(viewRoot, false);
            RectTransform barRect = (RectTransform)barObject.transform;
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(1f, 0.15f);
            barRect.offsetMin = new Vector2(14f, 10f);
            barRect.offsetMax = new Vector2(-14f, -2f);
            Image barBackground = barObject.GetComponent<Image>();
            barBackground.color = new Color(0.12f, 0.12f, 0.16f, 1f);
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
        }

        private void ConfigurePresentation()
        {
            if (_presentationConfigured || viewRoot == null) return;
            viewRoot.SetParent(GetWorldRoot(), false);
            viewRoot.name = $"CardStatusUI_{target.GetInstanceID()}";
            viewRoot.sizeDelta = new Vector2(560f, 210f);
            viewRoot.localScale = Vector3.one * ResolveWorldScale();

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
                background.color = new Color(0.025f, 0.025f, 0.045f, 0.97f);
                background.raycastTarget = false;
            }

            Outline outline = viewRoot.GetComponent<Outline>();
            if (outline == null) outline = viewRoot.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.9f, 0.58f, 0.2f, 0.95f);
            outline.effectDistance = new Vector2(3f, -3f);

            nameText.fontSize = 54;
            nameText.resizeTextForBestFit = true;
            nameText.resizeTextMinSize = 36;
            nameText.resizeTextMaxSize = 54;
            healthText.fontSize = 42;
            shieldText.fontSize = 36;
            shieldText.fontStyle = FontStyle.Bold;
            shieldText.alignment = TextAnchor.MiddleCenter;
            ConfigureVitalsLayout(_combatant != null && _combatant.Shield > 0);
            _presentationConfigured = true;
            ApplyPose();
        }

        private void EnsureShieldText()
        {
            if (shieldText == null) shieldText = FindText(viewRoot, "Shield");
            if (shieldText == null)
                shieldText = CreateText("Shield", viewRoot, 36, FontStyle.Bold, TextAnchor.MiddleCenter);
            shieldText.color = CombatColorPalette.Shield;
            shieldText.raycastTarget = false;
        }

        private void ConfigureVitalsLayout(bool showShield)
        {
            if (healthText == null || shieldText == null) return;
            RectTransform healthRect = healthText.rectTransform;
            healthRect.anchorMin = new Vector2(0f, showShield ? 0.31f : 0.18f);
            healthRect.anchorMax = new Vector2(1f, showShield ? 0.57f : 0.53f);
            healthRect.offsetMin = new Vector2(12f, 0f);
            healthRect.offsetMax = new Vector2(-12f, 0f);

            RectTransform shieldRect = shieldText.rectTransform;
            shieldRect.anchorMin = new Vector2(0f, 0.14f);
            shieldRect.anchorMax = new Vector2(1f, 0.36f);
            shieldRect.offsetMin = new Vector2(12f, 0f);
            shieldRect.offsetMax = new Vector2(-12f, 0f);
        }

        private void ApplyPose()
        {
            if (viewRoot == null || target == null) return;
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
                if (_camera == null) _camera = FindAnyObjectByType<Camera>();
            }

            if (_camera == null)
            {
                viewRoot.SetPositionAndRotation(
                    target.position + new Vector3(0f, 0.55f, 1f),
                    Quaternion.Euler(45f, 0f, 0f));
                return;
            }

            float depthScale = ResolveDepthScale();
            viewRoot.SetPositionAndRotation(
                target.position + _camera.transform.up * ResolveScreenUpOffset(depthScale),
                _camera.transform.rotation);
            viewRoot.localScale = Vector3.one * ResolveWorldScale() * depthScale;
        }

        private float ResolveDepthScale()
        {
            if (_camera == null || target == null) return 1f;
            float depth = Vector3.Dot(
                target.position - _camera.transform.position,
                _camera.transform.forward);
            return Mathf.Clamp(depth / ReferenceDepth, 0.65f, 1.5f);
        }

        private float ResolveScreenUpOffset(float depthScale)
        {
            if (card == null) return enemyScreenUpOffset * depthScale;

            int lane = 0;
            string key = card.CardKey;
            if (!string.IsNullOrEmpty(key))
            {
                char suffix = key[key.Length - 1];
                if (suffix >= '0' && suffix <= '9') lane = (suffix - '0') & 1;
            }

            return (screenUpOffset + lane * LaneSpacing) * depthScale;
        }

        private float ResolveWorldScale()
        {
            return card == null ? enemyWorldScale : worldScale;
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
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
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
