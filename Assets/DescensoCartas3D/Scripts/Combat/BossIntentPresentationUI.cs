using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class BossIntentPresentationUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private Transform bossTarget;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform bossPanel;
        [SerializeField] private Text phaseText;
        [SerializeField] private Text actionsText;
        [SerializeField] private Image intentIcon;
        [SerializeField] private Text intentBadgeText;
        [SerializeField] private RectTransform tooltip;
        [SerializeField] private Text tooltipText;
        [SerializeField] private Sprite basicIntentSprite;
        [SerializeField] private Sprite chainIntentSprite;
        [SerializeField] private Sprite chargedIntentSprite;
        [SerializeField] private Sprite chainLinkSprite;
        [SerializeField] private Sprite lockedSprite;
        [SerializeField, Min(0f)] private float bossWorldOffset = 0.45f;
        [SerializeField] private Vector2 bossScreenOffset = new Vector2(0f, 26f);
        [SerializeField] private Vector2 defaultCardOverlaySize = new Vector2(145f, 205f);
        [SerializeField, Range(1f, 12f)] private float blinkUpdatesPerSecond = 10f;
        [SerializeField, Min(0.2f)] private float blinkPeriod = 0.9f;

        private readonly Dictionary<Card3D, LockedCardView> _lockedViews = new Dictionary<Card3D, LockedCardView>();
        private readonly HashSet<Card3D> _activeLockedCards = new HashSet<Card3D>();
        private readonly List<Card3D> _staleCards = new List<Card3D>();
        private CombatController _boundController;
        private Camera _camera;
        private bool _ownsBossPanel;
        private bool _ownsTooltip;
        private bool _tooltipConfigured;
        private RectTransform _intentFallbackRoot;
        private Image _intentFallbackA;
        private Image _intentFallbackB;
        private Image _intentFallbackC;
        private EventTrigger _intentTrigger;
        private EventTrigger.Entry _intentEnterEntry;
        private EventTrigger.Entry _intentExitEntry;
        private UnityEngine.Object _tooltipOwner;
        private float _nextBlinkTick;

        private const int LinksPerDiagonal = 7;
        private const float MaximumBlinkRate = 12f;

        private sealed class LockedCardView
        {
            public Card3D Card;
            public HeroCombatantState Hero;
            public RectTransform Root;
            public RectTransform ChainRoot;
            public CanvasGroup ChainGroup;
            public Image[] Links;
            public Image LockedIcon;
            public Image LockedFallbackA;
            public Image LockedFallbackB;
            public Action PoseHandler;
        }

        private void Awake()
        {
            ResolveReferences();
            EnsurePresentation();
            BindController();
            Refresh();
        }

        private void OnEnable()
        {
            BindController();
            Refresh();
        }

        private void OnDisable()
        {
            HideTooltip();
        }

        private void OnDestroy()
        {
            UnbindController();
            UnbindIntentHover();
            ClearLockedViews();
            if (_ownsBossPanel && bossPanel != null) DestroyOwnedObject(bossPanel.gameObject);
            if (_ownsTooltip && tooltip != null) DestroyOwnedObject(tooltip.gameObject);
        }

        private void OnValidate()
        {
            bossWorldOffset = Mathf.Max(0f, bossWorldOffset);
            defaultCardOverlaySize.x = Mathf.Max(48f, defaultCardOverlaySize.x);
            defaultCardOverlaySize.y = Mathf.Max(64f, defaultCardOverlaySize.y);
            blinkUpdatesPerSecond = Mathf.Clamp(blinkUpdatesPerSecond, 1f, MaximumBlinkRate);
            blinkPeriod = Mathf.Max(0.2f, blinkPeriod);
        }

        private void Update()
        {
            if (_lockedViews.Count == 0)
            {
                enabled = false;
                return;
            }

            float now = Time.unscaledTime;
            if (now < _nextBlinkTick) return;
            float refreshRate = Mathf.Clamp(blinkUpdatesPerSecond, 1f, MaximumBlinkRate);
            _nextBlinkTick = now + 1f / refreshRate;
            float wave = 0.5f + 0.5f * Mathf.Sin(now * Mathf.PI * 2f / blinkPeriod);
            float alpha = Mathf.Lerp(0.3f, 1f, wave);
            foreach (LockedCardView view in _lockedViews.Values)
            {
                if (view.ChainGroup != null) view.ChainGroup.alpha = alpha;
            }
        }

        public void Configure(CombatController combatController, Transform target)
        {
            UnbindController();
            controller = combatController;
            bossTarget = target;
            ResolveReferences();
            EnsurePresentation();
            BindController();
            Refresh();
        }

        public void SetHostActive(bool active)
        {
            if (active)
            {
                BindController();
                Refresh();
                return;
            }

            HideTooltip();
            if (bossPanel != null) bossPanel.gameObject.SetActive(false);
            ClearLockedViews();
            enabled = false;
        }

        private void ResolveReferences()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (controller == null) controller = FindAnyObjectByType<CombatController>();
            if (canvas == null && bossPanel != null) canvas = bossPanel.GetComponentInParent<Canvas>();
            if (canvas == null && tooltip != null) canvas = tooltip.GetComponentInParent<Canvas>();
            if (canvas == null) canvas = CombatUIFactory.FindOrCreateCanvas();
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
                if (_camera == null) _camera = FindAnyObjectByType<Camera>();
            }
        }

        private void BindController()
        {
            if (_boundController == controller) return;
            UnbindController();
            _boundController = controller;
            if (_boundController != null) _boundController.ViewStateChanged += Refresh;
        }

        private void UnbindController()
        {
            if (_boundController != null) _boundController.ViewStateChanged -= Refresh;
            _boundController = null;
        }

        private void Refresh()
        {
            ResolveReferences();
            EnsurePresentation();
            CombatSession session = controller != null ? controller.Session : null;
            bool combatActive = session != null && !session.IsTerminal;
            bool showBossIntent = combatActive && session.Boss != null && session.Boss.IsAlive;
            if (bossPanel != null && bossPanel.gameObject.activeSelf != showBossIntent)
                bossPanel.gameObject.SetActive(showBossIntent);

            if (showBossIntent)
            {
                RefreshBossIntent(session);
            }
            else if (_tooltipOwner == intentIcon)
            {
                HideTooltip();
            }

            RefreshLockedCards(combatActive ? session : null);
            bool shouldBlink = _lockedViews.Count > 0;
            if (shouldBlink)
            {
                if (!enabled)
                {
                    _nextBlinkTick = 0f;
                    enabled = true;
                }
            }
            else if (enabled)
            {
                enabled = false;
            }
        }

        private void RefreshBossIntent(CombatSession session)
        {
            BossCombatantState boss = session.Boss;
            int phase = Mathf.Max(1, boss.PhaseIndex + 2);
            phaseText.text = $"JEFE EN FASE {phase}";

            if (session.Phase == CombatPhase.BossTurn)
            {
                int budget = Mathf.Max(1, session.BossActionBudget);
                int executed = Mathf.Clamp(session.BossActionsExecuted, 0, budget);
                actionsText.text = $"ATAQUES  {executed}/{budget}  ·  RESTAN {session.BossActionsRemaining}";
            }
            else
            {
                int preview = Mathf.Max(1, session.PreviewBossActionBudget);
                actionsText.text = preview == 1
                    ? "PRÓXIMO TURNO  ·  HARÁ 1 ATAQUE"
                    : $"PRÓXIMO TURNO  ·  HARÁ {preview} ATAQUES";
            }

            BossIntent intent = session.BossIntent;
            Sprite sprite = ResolveIntentSprite(intent.Kind);
            intentIcon.sprite = sprite;
            intentIcon.preserveAspect = sprite != null;
            intentIcon.color = sprite != null ? Color.white : ResolveIntentColor(intent.Kind);
            ConfigureIntentFallback(intent.Kind, sprite == null);
            intentBadgeText.text = BuildIntentBadge(intent);
        }

        private Sprite ResolveIntentSprite(BossIntentKind kind)
        {
            switch (kind)
            {
                case BossIntentKind.Chain:
                    return chainIntentSprite;
                case BossIntentKind.ChargedAttack:
                case BossIntentKind.TimedAbility:
                    return chargedIntentSprite;
                default:
                    return basicIntentSprite;
            }
        }

        private static Color ResolveIntentColor(BossIntentKind kind)
        {
            switch (kind)
            {
                case BossIntentKind.Chain:
                    return new Color(0.64f, 0.42f, 0.2f, 1f);
                case BossIntentKind.ChargedAttack:
                    return new Color(0.92f, 0.2f, 0.12f, 1f);
                case BossIntentKind.TimedAbility:
                    return new Color(0.56f, 0.24f, 0.76f, 1f);
                default:
                    return new Color(0.78f, 0.16f, 0.16f, 1f);
            }
        }

        private static string BuildIntentBadge(BossIntent intent)
        {
            string dice = intent.Dice.IsConfigured ? intent.Dice.Notation.ToUpperInvariant() : string.Empty;
            string targets = intent.TargetCount > 1 ? $"×{intent.TargetCount}" : string.Empty;
            if (dice.Length == 0) return targets;
            if (targets.Length == 0) return dice;
            return $"{dice}  {targets}";
        }

        private void RefreshLockedCards(CombatSession session)
        {
            _activeLockedCards.Clear();
            if (session != null && controller != null)
            {
                IReadOnlyList<HeroCombatantState> heroes = session.Heroes;
                for (int i = 0; i < heroes.Count; i++)
                {
                    HeroCombatantState hero = heroes[i];
                    if (hero == null || !hero.IsAlive || !hero.IsMovementLocked) continue;
                    Card3D card = controller.GetCard(hero);
                    if (card == null) continue;
                    if (!controller.TryGetHero(card, out HeroCombatantState mappedHero) || mappedHero != hero) continue;
                    _activeLockedCards.Add(card);
                    LockedCardView view = GetOrCreateLockedView(card, hero);
                    view.Hero = hero;
                    ApplyLockedVisuals(view);
                    ApplyCardPose(view);
                }
            }

            _staleCards.Clear();
            foreach (Card3D card in _lockedViews.Keys)
            {
                if (card == null || !_activeLockedCards.Contains(card)) _staleCards.Add(card);
            }
            for (int i = 0; i < _staleCards.Count; i++) RemoveLockedView(_staleCards[i]);
        }

        private LockedCardView GetOrCreateLockedView(Card3D card, HeroCombatantState hero)
        {
            if (_lockedViews.TryGetValue(card, out LockedCardView existing)) return existing;

            var rootObject = new GameObject($"LockedCardOverlay_{card.GetInstanceID()}", typeof(RectTransform));
            rootObject.transform.SetParent(canvas.transform, false);
            RectTransform root = (RectTransform)rootObject.transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = defaultCardOverlaySize;

            var chainObject = new GameObject("ChainCross", typeof(RectTransform), typeof(CanvasGroup));
            chainObject.transform.SetParent(root, false);
            RectTransform chainRoot = (RectTransform)chainObject.transform;
            chainRoot.anchorMin = Vector2.zero;
            chainRoot.anchorMax = Vector2.one;
            chainRoot.offsetMin = Vector2.zero;
            chainRoot.offsetMax = Vector2.zero;

            Image[] links = new Image[LinksPerDiagonal * 2];
            for (int i = 0; i < links.Length; i++)
            {
                var linkObject = new GameObject($"Link_{i + 1:00}", typeof(RectTransform), typeof(Image), typeof(Outline));
                linkObject.transform.SetParent(chainRoot, false);
                Image link = linkObject.GetComponent<Image>();
                link.raycastTarget = false;
                Outline outline = linkObject.GetComponent<Outline>();
                outline.effectColor = new Color(0.12f, 0.045f, 0.015f, 0.95f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
                links[i] = link;
            }

            var iconObject = new GameObject("MovementLockedIcon", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(EventTrigger));
            iconObject.transform.SetParent(root, false);
            RectTransform iconRect = (RectTransform)iconObject.transform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 1f);
            iconRect.pivot = new Vector2(0.5f, 0f);
            iconRect.anchoredPosition = new Vector2(0f, 10f);
            iconRect.sizeDelta = new Vector2(48f, 48f);
            Image lockedIcon = iconObject.GetComponent<Image>();
            lockedIcon.raycastTarget = true;
            Outline iconOutline = iconObject.GetComponent<Outline>();
            iconOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            iconOutline.effectDistance = new Vector2(2f, -2f);

            Image fallbackA = CreateGeometryImage("FallbackSlashA", iconRect, new Vector2(7f, 30f), 45f);
            Image fallbackB = CreateGeometryImage("FallbackSlashB", iconRect, new Vector2(7f, 30f), -45f);

            var view = new LockedCardView
            {
                Card = card,
                Hero = hero,
                Root = root,
                ChainRoot = chainRoot,
                ChainGroup = chainObject.GetComponent<CanvasGroup>(),
                Links = links,
                LockedIcon = lockedIcon,
                LockedFallbackA = fallbackA,
                LockedFallbackB = fallbackB
            };

            EventTrigger trigger = iconObject.GetComponent<EventTrigger>();
            trigger.triggers = new List<EventTrigger.Entry>();
            AddTrigger(trigger, EventTriggerType.PointerEnter, _ => ShowLockedTooltip(view));
            AddTrigger(trigger, EventTriggerType.PointerExit, _ => HideTooltipFor(view.Root));
            view.PoseHandler = () => ApplyCardPose(view);
            card.PoseChanged += view.PoseHandler;
            _lockedViews.Add(card, view);
            ApplyLockedVisuals(view);
            return view;
        }

        private void ApplyLockedVisuals(LockedCardView view)
        {
            bool hasLinkSprite = chainLinkSprite != null;
            for (int i = 0; i < view.Links.Length; i++)
            {
                Image link = view.Links[i];
                link.sprite = chainLinkSprite;
                link.preserveAspect = hasLinkSprite;
                link.color = hasLinkSprite ? Color.white : new Color(0.78f, 0.48f, 0.18f, 1f);
            }

            bool hasLockedSprite = lockedSprite != null;
            view.LockedIcon.sprite = lockedSprite;
            view.LockedIcon.preserveAspect = hasLockedSprite;
            view.LockedIcon.color = hasLockedSprite ? Color.white : new Color(0.72f, 0.08f, 0.08f, 0.98f);
            view.LockedFallbackA.gameObject.SetActive(!hasLockedSprite);
            view.LockedFallbackB.gameObject.SetActive(!hasLockedSprite);
        }

        private void ApplyCardPose(LockedCardView view)
        {
            if (view == null || view.Root == null || view.Card == null || canvas == null) return;
            ResolveCamera();
            if (_camera == null) return;

            Bounds bounds;
            bool hasBounds = TryGetWorldBounds(view.Card.transform, out bounds);
            Vector3 worldCenter = hasBounds ? bounds.center : view.Card.transform.position;
            Vector3 screenCenter = _camera.WorldToScreenPoint(worldCenter);
            if (screenCenter.z <= 0f)
            {
                view.Root.gameObject.SetActive(false);
                return;
            }

            if (!view.Root.gameObject.activeSelf) view.Root.gameObject.SetActive(true);
            RectTransform canvasRect = (RectTransform)canvas.transform;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenCenter, canvasCamera, out Vector2 localCenter))
                view.Root.anchoredPosition = localCenter;

            Vector2 size = defaultCardOverlaySize;
            if (hasBounds && TryProjectBounds(bounds, canvasRect, canvasCamera, out Vector2 projectedSize))
            {
                size = new Vector2(
                    Mathf.Clamp(projectedSize.x * 0.94f, defaultCardOverlaySize.x * 0.65f, defaultCardOverlaySize.x * 1.8f),
                    Mathf.Clamp(projectedSize.y * 0.94f, defaultCardOverlaySize.y * 0.65f, defaultCardOverlaySize.y * 1.8f));
            }

            view.Root.sizeDelta = size;
            LayoutChainLinks(view, size);
            if (tooltip != null && tooltip.gameObject.activeSelf && _tooltipOwner == view.Root)
                PositionTooltip(view.LockedIcon.rectTransform);
        }

        private bool TryProjectBounds(Bounds bounds, RectTransform canvasRect, Camera canvasCamera, out Vector2 size)
        {
            Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            bool projected = false;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 world = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));
                        Vector3 screen = _camera.WorldToScreenPoint(world);
                        if (screen.z <= 0f) continue;
                        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, canvasCamera, out Vector2 local))
                            continue;
                        minimum = Vector2.Min(minimum, local);
                        maximum = Vector2.Max(maximum, local);
                        projected = true;
                    }
                }
            }

            size = projected ? maximum - minimum : defaultCardOverlaySize;
            return projected && size.x > 1f && size.y > 1f;
        }

        private static bool TryGetWorldBounds(Transform target, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.gameObject.activeInHierarchy) continue;
                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            if (found) return true;
            Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider == null || !collider.gameObject.activeInHierarchy) continue;
                if (!found)
                {
                    bounds = collider.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(collider.bounds);
                }
            }
            return found;
        }

        private static void LayoutChainLinks(LockedCardView view, Vector2 size)
        {
            float width = size.x * 0.7f;
            float height = size.y * 0.72f;
            float baseAngle = Mathf.Atan2(height, width) * Mathf.Rad2Deg;
            float linkWidth = Mathf.Clamp(size.x * 0.18f, 20f, 38f);
            float linkHeight = Mathf.Clamp(linkWidth * 0.34f, 7f, 13f);
            for (int diagonal = 0; diagonal < 2; diagonal++)
            {
                for (int i = 0; i < LinksPerDiagonal; i++)
                {
                    float progress = LinksPerDiagonal == 1 ? 0.5f : i / (float)(LinksPerDiagonal - 1);
                    float x = Mathf.Lerp(-width * 0.5f, width * 0.5f, progress);
                    float y = diagonal == 0
                        ? Mathf.Lerp(-height * 0.5f, height * 0.5f, progress)
                        : Mathf.Lerp(height * 0.5f, -height * 0.5f, progress);
                    float angle = diagonal == 0 ? baseAngle : -baseAngle;
                    angle += (i & 1) == 0 ? -8f : 8f;
                    RectTransform linkRect = view.Links[diagonal * LinksPerDiagonal + i].rectTransform;
                    linkRect.anchorMin = linkRect.anchorMax = new Vector2(0.5f, 0.5f);
                    linkRect.pivot = new Vector2(0.5f, 0.5f);
                    linkRect.anchoredPosition = new Vector2(x, y);
                    linkRect.sizeDelta = new Vector2(linkWidth, linkHeight);
                    linkRect.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
        }

        private void RemoveLockedView(Card3D card)
        {
            if (!_lockedViews.TryGetValue(card, out LockedCardView view)) return;
            if (view.Card != null && view.PoseHandler != null) view.Card.PoseChanged -= view.PoseHandler;
            if (_tooltipOwner == view.Root) HideTooltip();
            if (view.Root != null)
            {
                view.Root.gameObject.SetActive(false);
                DestroyOwnedObject(view.Root.gameObject);
            }
            _lockedViews.Remove(card);
        }

        private void ClearLockedViews()
        {
            _staleCards.Clear();
            foreach (Card3D card in _lockedViews.Keys) _staleCards.Add(card);
            for (int i = 0; i < _staleCards.Count; i++) RemoveLockedView(_staleCards[i]);
            _activeLockedCards.Clear();
            _staleCards.Clear();
        }

        private void ApplyBossPose()
        {
            if (bossPanel == null || bossTarget == null || canvas == null) return;
            ResolveCamera();
            if (_camera == null) return;

            Vector3 worldAnchor = bossTarget.position;
            if (TryGetWorldBounds(bossTarget, out Bounds bounds))
                worldAnchor = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            worldAnchor += Vector3.up * bossWorldOffset;
            Vector3 screenPoint = _camera.WorldToScreenPoint(worldAnchor);
            if (screenPoint.z <= 0f)
            {
                bossPanel.gameObject.SetActive(false);
                return;
            }

            RectTransform canvasRect = (RectTransform)canvas.transform;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, canvasCamera, out Vector2 localPoint))
                return;
            localPoint += bossScreenOffset;
            Vector2 halfSize = bossPanel.sizeDelta * 0.5f;
            localPoint.x = Mathf.Clamp(localPoint.x, canvasRect.rect.xMin + halfSize.x + 6f, canvasRect.rect.xMax - halfSize.x - 6f);
            localPoint.y = Mathf.Clamp(localPoint.y, canvasRect.rect.yMin + halfSize.y + 6f, canvasRect.rect.yMax - halfSize.y - 6f);
            bossPanel.anchoredPosition = localPoint;
            if (tooltip != null && tooltip.gameObject.activeSelf && _tooltipOwner == intentIcon)
                PositionTooltip(intentIcon.rectTransform);
        }

        private void ResolveCamera()
        {
            if (_camera != null && _camera.isActiveAndEnabled) return;
            _camera = Camera.main;
            if (_camera == null) _camera = FindAnyObjectByType<Camera>();
        }

        private void EnsurePresentation()
        {
            if (canvas == null) return;
            CombatUIFactory.EnsureEventSystem();
            EnsureBossPanel();
            EnsureTooltip();
            ConfigureIntentHover();
        }

        private void EnsureBossPanel()
        {
            if (bossPanel == null)
            {
                Transform existing = canvas.transform.Find("BossIntentPresentation");
                if (existing != null) bossPanel = existing as RectTransform;
            }
            if (bossPanel == null)
            {
                var panelObject = new GameObject("BossIntentPresentation", typeof(RectTransform), typeof(Image), typeof(Outline));
                panelObject.transform.SetParent(canvas.transform, false);
                bossPanel = (RectTransform)panelObject.transform;
                _ownsBossPanel = true;
            }

            bossPanel.SetParent(canvas.transform, false);
            bossPanel.anchorMin = bossPanel.anchorMax = Vector2.one;
            bossPanel.pivot = Vector2.one;
            bossPanel.anchoredPosition = new Vector2(-24f, -24f);
            bossPanel.sizeDelta = new Vector2(390f, 108f);
            bossPanel.localScale = Vector3.one;

            Image background = bossPanel.GetComponent<Image>();
            if (background == null) background = bossPanel.gameObject.AddComponent<Image>();
            background.color = new Color(0.025f, 0.02f, 0.035f, 0.94f);
            background.raycastTarget = false;
            Outline panelOutline = bossPanel.GetComponent<Outline>();
            if (panelOutline == null) panelOutline = bossPanel.gameObject.AddComponent<Outline>();
            panelOutline.effectColor = new Color(0.86f, 0.2f, 0.14f, 0.96f);
            panelOutline.effectDistance = new Vector2(2f, -2f);

            if (phaseText == null) phaseText = FindText(bossPanel, "Phase");
            if (phaseText == null) phaseText = CombatUIFactory.CreateText("Phase", bossPanel, string.Empty);
            ConfigureText(phaseText, 22, FontStyle.Bold, TextAnchor.MiddleLeft);
            RectTransform phaseRect = phaseText.rectTransform;
            phaseRect.anchorMin = new Vector2(0.29f, 0.5f);
            phaseRect.anchorMax = Vector2.one;
            phaseRect.offsetMin = new Vector2(12f, 0f);
            phaseRect.offsetMax = new Vector2(-12f, -4f);

            if (actionsText == null) actionsText = FindText(bossPanel, "Actions");
            if (actionsText == null) actionsText = CombatUIFactory.CreateText("Actions", bossPanel, string.Empty);
            ConfigureText(actionsText, 15, FontStyle.Bold, TextAnchor.MiddleLeft);
            actionsText.color = new Color(0.92f, 0.75f, 0.4f, 1f);
            RectTransform actionsRect = actionsText.rectTransform;
            actionsRect.anchorMin = new Vector2(0.29f, 0f);
            actionsRect.anchorMax = new Vector2(1f, 0.54f);
            actionsRect.offsetMin = new Vector2(12f, 4f);
            actionsRect.offsetMax = new Vector2(-12f, 0f);

            if (intentIcon == null)
            {
                Transform existingIcon = bossPanel.Find("IntentIcon");
                if (existingIcon != null) intentIcon = existingIcon.GetComponent<Image>();
            }
            if (intentIcon == null)
            {
                var iconObject = new GameObject("IntentIcon", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(EventTrigger));
                iconObject.transform.SetParent(bossPanel, false);
                intentIcon = iconObject.GetComponent<Image>();
            }
            RectTransform iconRect = intentIcon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(15f, 0f);
            iconRect.sizeDelta = new Vector2(88f, 80f);
            intentIcon.raycastTarget = true;
            Outline iconOutline = intentIcon.GetComponent<Outline>();
            if (iconOutline == null) iconOutline = intentIcon.gameObject.AddComponent<Outline>();
            iconOutline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            iconOutline.effectDistance = new Vector2(2f, -2f);

            EnsureIntentFallbackGeometry();

            if (intentBadgeText == null) intentBadgeText = FindText(intentIcon.transform, "Badge");
            if (intentBadgeText == null) intentBadgeText = CombatUIFactory.CreateText("Badge", intentIcon.transform, string.Empty);
            ConfigureText(intentBadgeText, 14, FontStyle.Bold, TextAnchor.LowerCenter);
            intentBadgeText.color = new Color(1f, 0.9f, 0.62f, 1f);
            RectTransform badgeRect = intentBadgeText.rectTransform;
            badgeRect.anchorMin = Vector2.zero;
            badgeRect.anchorMax = Vector2.one;
            badgeRect.offsetMin = new Vector2(2f, 2f);
            badgeRect.offsetMax = new Vector2(-2f, -2f);
            intentBadgeText.raycastTarget = false;
        }

        private void EnsureIntentFallbackGeometry()
        {
            if (_intentFallbackRoot == null)
            {
                Transform existing = intentIcon.transform.Find("IntentFallback");
                if (existing != null) _intentFallbackRoot = existing as RectTransform;
            }
            if (_intentFallbackRoot == null)
            {
                var fallbackObject = new GameObject("IntentFallback", typeof(RectTransform));
                fallbackObject.transform.SetParent(intentIcon.transform, false);
                _intentFallbackRoot = (RectTransform)fallbackObject.transform;
            }
            _intentFallbackRoot.anchorMin = Vector2.zero;
            _intentFallbackRoot.anchorMax = Vector2.one;
            _intentFallbackRoot.offsetMin = Vector2.zero;
            _intentFallbackRoot.offsetMax = Vector2.zero;
            if (_intentFallbackA == null) _intentFallbackA = FindOrCreateGeometryImage("MarkA", _intentFallbackRoot);
            if (_intentFallbackB == null) _intentFallbackB = FindOrCreateGeometryImage("MarkB", _intentFallbackRoot);
            if (_intentFallbackC == null) _intentFallbackC = FindOrCreateGeometryImage("MarkC", _intentFallbackRoot);
        }

        private void ConfigureIntentFallback(BossIntentKind kind, bool visible)
        {
            if (_intentFallbackRoot == null) return;
            _intentFallbackRoot.gameObject.SetActive(visible);
            if (!visible) return;

            _intentFallbackA.gameObject.SetActive(true);
            _intentFallbackB.gameObject.SetActive(true);
            _intentFallbackC.gameObject.SetActive(true);
            switch (kind)
            {
                case BossIntentKind.Chain:
                    ConfigureGeometry(_intentFallbackA.rectTransform, new Vector2(27f, 10f), new Vector2(-13f, 5f), 18f);
                    ConfigureGeometry(_intentFallbackB.rectTransform, new Vector2(27f, 10f), new Vector2(13f, -5f), 18f);
                    ConfigureGeometry(_intentFallbackC.rectTransform, new Vector2(20f, 6f), Vector2.zero, 18f);
                    break;
                case BossIntentKind.ChargedAttack:
                    ConfigureGeometry(_intentFallbackA.rectTransform, new Vector2(9f, 39f), new Vector2(0f, 8f), 0f);
                    ConfigureGeometry(_intentFallbackB.rectTransform, new Vector2(11f, 11f), new Vector2(0f, -20f), 0f);
                    _intentFallbackC.gameObject.SetActive(false);
                    break;
                case BossIntentKind.TimedAbility:
                    ConfigureGeometry(_intentFallbackA.rectTransform, new Vector2(7f, 28f), new Vector2(0f, 7f), 0f);
                    ConfigureGeometry(_intentFallbackB.rectTransform, new Vector2(7f, 22f), new Vector2(7f, 0f), -48f);
                    ConfigureGeometry(_intentFallbackC.rectTransform, new Vector2(9f, 9f), Vector2.zero, 0f);
                    break;
                default:
                    ConfigureGeometry(_intentFallbackA.rectTransform, new Vector2(8f, 48f), new Vector2(2f, 3f), -42f);
                    ConfigureGeometry(_intentFallbackB.rectTransform, new Vector2(29f, 7f), new Vector2(-9f, -9f), 42f);
                    ConfigureGeometry(_intentFallbackC.rectTransform, new Vector2(7f, 17f), new Vector2(18f, -18f), -42f);
                    break;
            }
        }

        private void EnsureTooltip()
        {
            if (tooltip == null)
            {
                Transform existing = canvas.transform.Find("BossIntentTooltip");
                if (existing != null) tooltip = existing as RectTransform;
            }
            if (tooltip == null)
            {
                var tooltipObject = new GameObject("BossIntentTooltip", typeof(RectTransform), typeof(Image), typeof(Outline));
                tooltipObject.transform.SetParent(canvas.transform, false);
                tooltip = (RectTransform)tooltipObject.transform;
                _ownsTooltip = true;
            }

            tooltip.SetParent(canvas.transform, false);
            tooltip.anchorMin = tooltip.anchorMax = new Vector2(0.5f, 0.5f);
            tooltip.pivot = new Vector2(0f, 1f);
            tooltip.sizeDelta = new Vector2(420f, 150f);
            Image background = tooltip.GetComponent<Image>();
            if (background == null) background = tooltip.gameObject.AddComponent<Image>();
            background.color = new Color(0.018f, 0.016f, 0.028f, 0.98f);
            background.raycastTarget = false;
            Outline outline = tooltip.GetComponent<Outline>();
            if (outline == null) outline = tooltip.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.88f, 0.42f, 0.18f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            if (tooltipText == null) tooltipText = FindText(tooltip, "Content");
            if (tooltipText == null) tooltipText = CombatUIFactory.CreateText("Content", tooltip, string.Empty);
            ConfigureText(tooltipText, 15, FontStyle.Normal, TextAnchor.UpperLeft);
            tooltipText.supportRichText = true;
            tooltipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            tooltipText.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform textRect = tooltipText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(14f, 11f);
            textRect.offsetMax = new Vector2(-14f, -11f);
            tooltipText.raycastTarget = false;
            if (!_tooltipConfigured)
            {
                tooltip.gameObject.SetActive(false);
                _tooltipConfigured = true;
            }
        }

        private void ConfigureIntentHover()
        {
            if (intentIcon == null) return;
            EventTrigger trigger = intentIcon.GetComponent<EventTrigger>();
            if (trigger == null) trigger = intentIcon.gameObject.AddComponent<EventTrigger>();
            if (_intentTrigger == trigger && _intentEnterEntry != null && _intentExitEntry != null) return;
            UnbindIntentHover();
            _intentTrigger = trigger;
            if (_intentTrigger.triggers == null) _intentTrigger.triggers = new List<EventTrigger.Entry>();
            _intentEnterEntry = AddTrigger(_intentTrigger, EventTriggerType.PointerEnter, _ => ShowIntentTooltip());
            _intentExitEntry = AddTrigger(_intentTrigger, EventTriggerType.PointerExit, _ => HideTooltipFor(intentIcon));
        }

        private void UnbindIntentHover()
        {
            if (_intentTrigger != null && _intentTrigger.triggers != null)
            {
                if (_intentEnterEntry != null) _intentTrigger.triggers.Remove(_intentEnterEntry);
                if (_intentExitEntry != null) _intentTrigger.triggers.Remove(_intentExitEntry);
            }
            _intentTrigger = null;
            _intentEnterEntry = null;
            _intentExitEntry = null;
        }

        private void ShowIntentTooltip()
        {
            CombatSession session = controller != null ? controller.Session : null;
            if (session == null || session.Boss == null || intentIcon == null) return;
            BossIntent intent = session.BossIntent;
            var builder = new StringBuilder();
            builder.Append("<b>").Append(string.IsNullOrWhiteSpace(intent.DisplayName) ? "INTENCIÓN" : intent.DisplayName).Append("</b>");
            if (!string.IsNullOrWhiteSpace(intent.Description)) builder.Append('\n').Append(intent.Description);
            if (intent.Dice.IsConfigured) builder.Append("\nDados: ").Append(intent.Dice.Notation);
            if (intent.TargetCount > 1) builder.Append(" · Objetivos: ").Append(intent.TargetCount);
            tooltip.sizeDelta = new Vector2(420f, intent.Description != null && intent.Description.Length > 115 ? 174f : 150f);
            tooltipText.text = builder.ToString();
            _tooltipOwner = intentIcon;
            PositionTooltip(intentIcon.rectTransform);
            tooltip.SetAsLastSibling();
            tooltip.gameObject.SetActive(true);
        }

        private void ShowLockedTooltip(LockedCardView view)
        {
            if (view == null || view.Root == null || view.LockedIcon == null) return;
            string heroName = view.Hero != null ? view.Hero.DisplayName : "Esta carta";
            tooltip.sizeDelta = new Vector2(330f, 82f);
            tooltipText.text = $"<b>ENCADENADO · {heroName}</b>\nNo puede moverse hasta recibir el ataque cargado.";
            _tooltipOwner = view.Root;
            PositionTooltip(view.LockedIcon.rectTransform);
            tooltip.SetAsLastSibling();
            tooltip.gameObject.SetActive(true);
        }

        private void PositionTooltip(RectTransform owner)
        {
            if (tooltip == null || owner == null || canvas == null) return;
            RectTransform canvasRect = (RectTransform)canvas.transform;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(canvasCamera, owner.TransformPoint(new Vector3(owner.rect.xMax, owner.rect.yMax, 0f)));
            screenPoint += new Vector2(16f, 12f);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, canvasCamera, out Vector2 localPoint))
                return;
            float width = tooltip.sizeDelta.x;
            float height = tooltip.sizeDelta.y;
            localPoint.x = Mathf.Clamp(localPoint.x, canvasRect.rect.xMin + 6f, canvasRect.rect.xMax - width - 6f);
            localPoint.y = Mathf.Clamp(localPoint.y, canvasRect.rect.yMin + height + 6f, canvasRect.rect.yMax - 6f);
            tooltip.anchoredPosition = localPoint;
        }

        private void HideTooltipFor(UnityEngine.Object owner)
        {
            if (_tooltipOwner == owner) HideTooltip();
        }

        private void HideTooltip()
        {
            _tooltipOwner = null;
            if (tooltip != null && tooltip.gameObject.activeSelf) tooltip.gameObject.SetActive(false);
        }

        private static EventTrigger.Entry AddTrigger(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> callback)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(callback);
            trigger.triggers.Add(entry);
            return entry;
        }

        private static Image CreateGeometryImage(string objectName, Transform parent, Vector2 size, float rotation)
        {
            Image image = FindOrCreateGeometryImage(objectName, parent);
            ConfigureGeometry(image.rectTransform, size, Vector2.zero, rotation);
            return image;
        }

        private static Image FindOrCreateGeometryImage(string objectName, Transform parent)
        {
            Transform existing = parent.Find(objectName);
            Image image = existing != null ? existing.GetComponent<Image>() : null;
            if (image == null)
            {
                var imageObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
                imageObject.transform.SetParent(parent, false);
                image = imageObject.GetComponent<Image>();
            }
            image.color = new Color(1f, 0.88f, 0.62f, 1f);
            image.raycastTarget = false;
            return image;
        }

        private static void ConfigureGeometry(RectTransform rect, Vector2 size, Vector2 position, float rotation)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
        }

        private static void ConfigureText(Text text, int fontSize, FontStyle style, TextAnchor alignment)
        {
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
        }

        private static Text FindText(Transform root, string childName)
        {
            Transform child = root.Find(childName);
            return child != null ? child.GetComponent<Text>() : null;
        }

        private static void DestroyOwnedObject(GameObject target)
        {
            if (target == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(target);
            else UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
