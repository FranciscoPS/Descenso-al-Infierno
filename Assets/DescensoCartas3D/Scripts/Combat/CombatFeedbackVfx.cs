using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Transient board presentation only. Every number comes from a resolved combat event;
    /// effects never change a card transform, a material, or combat state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatFeedbackVfx : MonoBehaviour
    {
        private static readonly Color AttackColor = new Color(1f, 0.27f, 0.16f);
        private static readonly Color HealColor = new Color(0.32f, 1f, 0.63f);
        private static readonly Color ShieldColor = new Color(0.35f, 0.77f, 1f);
        private static readonly Color GoldColor = new Color(1f, 0.78f, 0.32f);
        private const float TelegraphDuration = 0.95f;
        private const float TravelDuration = 0.42f;

        private sealed class Anchor
        {
            public Transform Transform;
            public Renderer Renderer;
            public Vector3 LastPosition;
            public float Radius = 60f;
        }

        private sealed class Effect
        {
            public CombatVfxShape Shape;
            public CombatVfxShape LabelLeader;
            public Anchor Origin;
            public Anchor Target;
            public Text Label;
            public float Started;
            public float Duration;
            public int Lane;
            public bool FloatLabel;
        }

        private sealed class Banner
        {
            public string Title;
            public string Detail;
            public Color Color;
            public float Duration;
            public int Frame;
            public CombatantState Source;
            public CombatEventType Type;
        }

        private readonly List<Effect> _effects = new List<Effect>();
        private readonly List<CombatVfxShape> _shapes = new List<CombatVfxShape>();
        private readonly List<Rect> _labelBounds = new List<Rect>();
        private readonly Queue<Banner> _banners = new Queue<Banner>();
        private CombatController _controller;
        private RectTransform _root;
        private Canvas _canvas;
        private CombatVfxGraphic _graphic;
        private RectTransform _bannerRoot;
        private CanvasGroup _bannerGroup;
        private Image _bannerAccent;
        private Text _bannerTitle;
        private Text _bannerDetail;
        private Banner _currentBanner;
        private Banner _lastImpactBanner;
        private float _bannerStarted;
        private Camera _camera;
        private int _generation;

        public bool IsBusy => isActiveAndEnabled &&
            (_effects.Count > 0 || _currentBanner != null || _banners.Count > 0);

        public void Configure(CombatController controller)
        {
            if (_controller != controller) Clear();
            _controller = controller;
            EnsureView();
        }

        /// <summary>Show the already selected target(s) before opening the dice stage.</summary>
        public IEnumerator Telegraph(CombatantState source, IReadOnlyList<HeroCombatantState> targets, string purpose)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            float end = Time.unscaledTime + TelegraphDuration;
            Anchor origin = Capture(source);
            Color color = source is BossCombatantState ? AttackColor : GoldColor;
            int targetCount = targets?.Count ?? 0;
            string targetName = targetCount == 1 ? targets[0].DisplayName.ToUpperInvariant()
                : targetCount > 1 ? "TODOS LOS PECADORES" : "PREPARA SU HABILIDAD";

            QueueBanner(new Banner
            {
                Title = $"{Name(source)} → {targetName}",
                Detail = string.IsNullOrWhiteSpace(purpose) ? "Objetivo seleccionado" : purpose,
                Color = color,
                Duration = TelegraphDuration,
                Type = CombatEventType.Prompt
            });
            if (origin != null) AddEffect(CombatVfxKind.Focus, origin, null, color, TelegraphDuration);
            for (int i = 0; i < targetCount; i++)
            {
                Anchor target = Capture(targets[i]);
                if (target == null) continue;
                AddEffect(CombatVfxKind.Target, target, null, color, TelegraphDuration,
                    "OBJETIVO · " + Name(targets[i]), false);
                if (origin != null)
                    AddEffect(CombatVfxKind.Aim, origin, target, color, TelegraphDuration);
            }
            while (isActiveAndEnabled && generation == _generation && Time.unscaledTime < end)
                yield return null;
        }

        /// <summary>Finish the projectile flight before the controller commits damage.</summary>
        public IEnumerator Travel(CombatantState source, IReadOnlyList<HeroCombatantState> targets)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            float end = Time.unscaledTime + TravelDuration;
            Anchor origin = Capture(source);
            Color color = source is BossCombatantState ? AttackColor : GoldColor;
            if (origin != null)
            {
                AddEffect(CombatVfxKind.Focus, origin, null, color, TravelDuration);
                for (int i = 0; i < (targets?.Count ?? 0); i++)
                {
                    Anchor target = Capture(targets[i]);
                    if (target != null)
                        AddEffect(CombatVfxKind.Projectile, origin, target, color, TravelDuration);
                }
            }
            PerformanceFrameBudget.RequestFullRate(TravelDuration + 0.1f);
            while (isActiveAndEnabled && generation == _generation && Time.unscaledTime < end)
                yield return null;
        }

        public void Present(CombatEvent combatEvent)
        {
            if (!isActiveAndEnabled) return;
            EnsureView();
            Anchor target;
            switch (combatEvent.Type)
            {
                case CombatEventType.Damage:
                    target = Capture(combatEvent.Target);
                    bool defended = combatEvent.PreventedByImmunity || combatEvent.AbsorbedAmount > 0;
                    Color damageColor = combatEvent.Amount > 0 ? AttackColor : defended ? ShieldColor : GoldColor;
                    if (target != null)
                    {
                        AddEffect(combatEvent.Amount > 0 ? CombatVfxKind.Impact : defended ? CombatVfxKind.Shield : CombatVfxKind.Focus,
                            target, null, damageColor, 0.85f,
                            combatEvent.PreventedByImmunity ? "INMUNE" : combatEvent.Amount > 0
                                ? $"−{combatEvent.Amount} PV" : combatEvent.AbsorbedAmount > 0
                                    ? $"−{combatEvent.AbsorbedAmount} ESC" : "0 DAÑO", true);
                        if (combatEvent.Amount > 0 && combatEvent.AbsorbedAmount > 0)
                            AddEffect(CombatVfxKind.Shield, target, null, ShieldColor, 0.85f,
                                $"−{combatEvent.AbsorbedAmount} ESC", true);
                        // Boss projectiles were already shown by Travel. Player attacks are
                        // resolved synchronously, so their short connecting flash accompanies impact.
                        if (combatEvent.Source != combatEvent.Target && !(combatEvent.Source is BossCombatantState))
                        {
                            Anchor source = Capture(combatEvent.Source);
                            if (source != null)
                                AddEffect(CombatVfxKind.Beam, source, target, GoldColor, 0.3f);
                        }
                    }
                    PresentImpactBanner(combatEvent, damageColor);
                    break;
                case CombatEventType.Heal:
                    target = Capture(combatEvent.Target);
                    if (target != null)
                        AddEffect(CombatVfxKind.Heal, target, null, HealColor, 0.85f,
                            $"+{combatEvent.Amount} PV", true);
                    PresentImpactBanner(combatEvent, HealColor);
                    break;
                case CombatEventType.Shield:
                    target = Capture(combatEvent.Target);
                    if (target != null)
                        AddEffect(CombatVfxKind.Shield, target, null, ShieldColor, 0.85f,
                            $"+{combatEvent.Amount} ESC", true);
                    PresentImpactBanner(combatEvent, ShieldColor);
                    break;
                case CombatEventType.Death:
                    target = Capture(combatEvent.Target);
                    if (target != null)
                        AddEffect(CombatVfxKind.Death, target, null, AttackColor, 1.05f, "CAÍDO", true);
                    QueueBanner(new Banner
                    {
                        Title = Name(combatEvent.Target) + " HA CAÍDO",
                        Detail = "Fuera del combate",
                        Color = AttackColor,
                        Duration = 0.8f,
                        Type = combatEvent.Type
                    });
                    break;
                case CombatEventType.Ability:
                    target = Capture(combatEvent.Source);
                    Color abilityColor = combatEvent.Source is BossCombatantState ? AttackColor : GoldColor;
                    if (target != null) AddEffect(CombatVfxKind.Focus, target, null, abilityColor, 0.7f);
                    QueueBanner(new Banner
                    {
                        Title = Name(combatEvent.Source) + " · HABILIDAD",
                        Detail = combatEvent.Message,
                        Color = abilityColor,
                        Duration = 0.75f,
                        Type = combatEvent.Type
                    });
                    break;
                case CombatEventType.PhaseChange:
                    target = Capture(combatEvent.Source);
                    if (target != null) AddEffect(CombatVfxKind.Phase, target, null, AttackColor, 1f);
                    QueueBanner(new Banner
                    {
                        Title = Name(combatEvent.Source) + " · NUEVA FASE",
                        Detail = combatEvent.Message,
                        Color = AttackColor,
                        Duration = 1.15f,
                        Type = combatEvent.Type
                    });
                    break;
                case CombatEventType.Turn:
                    target = Capture(combatEvent.Source);
                    Color turnColor = combatEvent.Source is BossCombatantState ? AttackColor : GoldColor;
                    if (target != null) AddEffect(CombatVfxKind.Focus, target, null, turnColor, 0.75f);
                    QueueBanner(new Banner
                    {
                        Title = "TURNO DE " + Name(combatEvent.Source),
                        Detail = combatEvent.Source is BossCombatantState
                            ? "El jefe prepara sus acciones" : "Elige la siguiente acción de tu pecador",
                        Color = turnColor,
                        Duration = 0.75f,
                        Type = combatEvent.Type
                    });
                    break;
                case CombatEventType.Movement:
                    target = Capture(combatEvent.Target ?? combatEvent.Source);
                    if (target != null) AddEffect(CombatVfxKind.Focus, target, null, GoldColor, 0.55f);
                    break;
                case CombatEventType.Victory:
                case CombatEventType.Defeat:
                    bool victory = combatEvent.Type == CombatEventType.Victory;
                    QueueBanner(new Banner
                    {
                        Title = victory ? "VICTORIA" : "DERROTA",
                        Detail = victory ? Name(combatEvent.Target) + " ha sido derrotado" : "Todos los pecadores han caído",
                        Color = victory ? GoldColor : AttackColor,
                        Duration = 1.2f,
                        Type = combatEvent.Type
                    });
                    break;
            }
        }

        public void ShowMessage(string message, Color color, float duration = 0.9f)
        {
            if (!isActiveAndEnabled || string.IsNullOrWhiteSpace(message)) return;
            EnsureView();
            QueueBanner(new Banner { Title = message, Color = color, Duration = Mathf.Max(0.1f, duration) });
        }

        /// <summary>Cancel presentation without undoing any resolved game events.</summary>
        public void Clear()
        {
            _generation++;
            for (int i = 0; i < _effects.Count; i++)
                if (_effects[i].Label != null) Destroy(_effects[i].Label.gameObject);
            _effects.Clear();
            _shapes.Clear();
            _banners.Clear();
            _currentBanner = null;
            _lastImpactBanner = null;
            if (_graphic != null) _graphic.SetVerticesDirty();
            if (_bannerRoot != null) _bannerRoot.gameObject.SetActive(false);
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            Clear();
            if (_root != null) Destroy(_root.gameObject);
        }

        private void LateUpdate()
        {
            if (_root == null) return;
            float now = Time.unscaledTime;
            bool hadEffects = _effects.Count > 0;
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                Effect effect = _effects[i];
                float progress = Mathf.Clamp01((now - effect.Started) / effect.Duration);
                if (progress >= 1f)
                {
                    if (effect.Label != null) Destroy(effect.Label.gameObject);
                    _shapes.Remove(effect.Shape);
                    if (effect.LabelLeader != null) _shapes.Remove(effect.LabelLeader);
                    _effects.RemoveAt(i);
                    continue;
                }
                effect.Shape.Progress = progress;
                effect.Shape.Visible = TryProject(effect.Origin, out Vector2 position);
                effect.Shape.Position = position;
                effect.Shape.Radius = effect.Origin.Radius;
                if (effect.Target != null)
                {
                    effect.Shape.Visible &= TryProject(effect.Target, out Vector2 end);
                    effect.Shape.End = end;
                }
                if (effect.Label != null)
                {
                    effect.Label.gameObject.SetActive(effect.Shape.Visible);
                    float lift = effect.FloatLabel ? 42f * EaseOut(progress) : 0f;
                    // Status panels occupy the space above cards. Values move away below
                    // the impact so health/shield labels stay readable throughout the hit.
                    float y = effect.FloatLabel ? -effect.Shape.Radius - 26f - effect.Lane * 40f - lift * 0.65f
                        : -effect.Shape.Radius - 27f;
                    effect.Label.rectTransform.anchoredPosition = position + new Vector2(0f, y);
                    float scale = effect.FloatLabel ? 1f + 0.25f * Mathf.Pow(1f - progress, 5f) : 1f;
                    effect.Label.rectTransform.localScale = Vector3.one * scale;
                    Color color = effect.Shape.Color;
                    color.a = Mathf.Min(1f, (1f - progress) * 4f);
                    effect.Label.color = color;
                }
            }
            if (hadEffects)
            {
                ArrangeFloatingLabels();
                _graphic.SetVerticesDirty();
            }
            UpdateBanner(now);
        }

        private void ArrangeFloatingLabels()
        {
            _labelBounds.Clear();
            for (int i = 0; i < _effects.Count; i++)
            {
                Effect effect = _effects[i];
                if (effect.LabelLeader == null) continue;
                effect.LabelLeader.Visible = false;
                if (!effect.Shape.Visible || effect.Label == null) continue;
                RectTransform rect = effect.Label.rectTransform;
                Vector2 size = new Vector2(effect.Label.preferredWidth, effect.Label.preferredHeight)
                    * rect.localScale.x + new Vector2(10f, 10f);
                Vector2 preferred = rect.anchoredPosition;
                Rect placement = new Rect(preferred - size * 0.5f, size);
                float bestDistance = float.PositiveInfinity;
                // A few nearby positions keep simultaneous area values distinct. Search
                // below the cards, away from their health panels, and stay inside the canvas.
                for (int row = 0; row < 7; row++)
                for (int column = -3; column <= 3; column++)
                {
                    Vector2 center = preferred + new Vector2(column * (size.x + 8f), -row * (size.y + 8f));
                    center.x = Mathf.Clamp(center.x, _root.rect.xMin + size.x * 0.5f + 12f,
                        _root.rect.xMax - size.x * 0.5f - 12f);
                    center.y = Mathf.Clamp(center.y, _root.rect.yMin + size.y * 0.5f + 12f,
                        _root.rect.yMax - size.y * 0.5f - 12f);
                    float distance = (center - preferred).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    Rect candidate = new Rect(center - size * 0.5f, size);
                    bool overlaps = false;
                    for (int occupied = 0; occupied < _labelBounds.Count; occupied++)
                        if (candidate.Overlaps(_labelBounds[occupied])) { overlaps = true; break; }
                    if (overlaps) continue;
                    placement = candidate;
                    bestDistance = distance;
                }
                _labelBounds.Add(placement);
                rect.anchoredPosition = placement.center;
                CombatVfxShape leader = effect.LabelLeader;
                leader.Visible = (placement.center - preferred).sqrMagnitude > 16f;
                leader.Progress = effect.Shape.Progress;
                leader.Position = effect.Shape.Position + Vector2.down * effect.Shape.Radius * 0.6f;
                leader.End = new Vector2(placement.center.x, placement.yMax);
            }
        }

        private void PresentImpactBanner(CombatEvent combatEvent, Color color)
        {
            // Area and adjacent effects arrive in the same frame. Keep one action caption
            // while every target receives its own exact floating value.
            if (_lastImpactBanner != null && _lastImpactBanner.Frame == Time.frameCount &&
                _lastImpactBanner.Source == combatEvent.Source && _lastImpactBanner.Type == combatEvent.Type)
            {
                _lastImpactBanner.Title = Name(combatEvent.Source) + " · VARIOS OBJETIVOS";
                _lastImpactBanner.Detail = combatEvent.Type == CombatEventType.Damage ? "Impacto en los objetivos señalados"
                    : combatEvent.Type == CombatEventType.Heal ? "Curación aplicada" : "Escudos aplicados";
                if (_currentBanner == _lastImpactBanner) SetBannerText();
                return;
            }
            string amount = combatEvent.Type == CombatEventType.Damage
                ? DamageSummary(combatEvent)
                : combatEvent.Type == CombatEventType.Heal ? $"+{combatEvent.Amount} PV" : $"+{combatEvent.Amount} ESC";
            CombatantState target = combatEvent.Target;
            string state = target == null ? "" : $" · {target.Health}/{target.MaxHealth} PV · {target.Shield} ESC";
            _lastImpactBanner = new Banner
            {
                Title = combatEvent.Source == combatEvent.Target ? Name(target)
                    : Name(combatEvent.Source) + " → " + Name(target),
                Detail = amount + state,
                Color = color,
                Duration = 0.85f,
                Frame = Time.frameCount,
                Source = combatEvent.Source,
                Type = combatEvent.Type
            };
            QueueBanner(_lastImpactBanner);
        }

        private void QueueBanner(Banner banner)
        {
            // FIFO preserves damage → phase/death → next turn when model events are
            // synchronous. A later turn can never replace an unread impact caption.
            _banners.Enqueue(banner);
            PerformanceFrameBudget.RequestFullRate(banner.Duration + 0.1f);
            if (_currentBanner == null) BeginNextBanner(Time.unscaledTime);
        }

        private void BeginNextBanner(float now)
        {
            if (_banners.Count == 0)
            {
                _currentBanner = null;
                _bannerRoot.gameObject.SetActive(false);
                return;
            }
            _currentBanner = _banners.Dequeue();
            _bannerStarted = now;
            _bannerRoot.gameObject.SetActive(true);
            _bannerGroup.alpha = 0f;
            SetBannerText();
            PerformanceFrameBudget.RequestFullRate(_currentBanner.Duration + 0.1f);
        }

        private void SetBannerText()
        {
            _bannerTitle.text = _currentBanner.Title;
            _bannerTitle.color = _currentBanner.Color;
            _bannerDetail.text = _currentBanner.Detail ?? string.Empty;
            _bannerAccent.color = _currentBanner.Color;
        }

        private void UpdateBanner(float now)
        {
            if (_currentBanner == null) return;
            float progress = Mathf.Clamp01((now - _bannerStarted) / _currentBanner.Duration);
            if (progress >= 1f)
            {
                BeginNextBanner(now);
                return;
            }
            _bannerGroup.alpha = Mathf.Min(Mathf.Clamp01(progress * 7f), Mathf.Clamp01((1f - progress) * 6f));
            _bannerRoot.anchoredPosition = new Vector2(0f, -118f - 10f * (1f - EaseOut(Mathf.Min(1f, progress * 5f))));
            _bannerRoot.localScale = Vector3.one * (1f + 0.025f * Mathf.Pow(1f - progress, 4f));
        }

        private void AddEffect(CombatVfxKind kind, Anchor origin, Anchor target, Color color,
            float duration, string label = null, bool floatLabel = false)
        {
            var shape = new CombatVfxShape { Kind = kind, Color = color, Radius = origin.Radius };
            var effect = new Effect
            {
                Shape = shape, Origin = origin, Target = target,
                Started = Time.unscaledTime, Duration = duration, FloatLabel = floatLabel
            };
            if (!string.IsNullOrWhiteSpace(label))
            {
                for (int i = 0; i < _effects.Count; i++)
                    if (_effects[i].Label != null && _effects[i].Origin.Transform == origin.Transform &&
                        _effects[i].FloatLabel) effect.Lane++;
                effect.Label = CombatUIFactory.CreateText("CombatValue", _root, label);
                effect.Label.fontSize = floatLabel ? 32 : 17;
                effect.Label.fontStyle = FontStyle.Bold;
                effect.Label.alignment = TextAnchor.MiddleCenter;
                effect.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
                effect.Label.verticalOverflow = VerticalWrapMode.Overflow;
                effect.Label.supportRichText = false;
                effect.Label.rectTransform.anchorMin = effect.Label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                effect.Label.rectTransform.sizeDelta = new Vector2(420f, 52f);
                Outline outline = effect.Label.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.025f, 0.015f, 0.025f, 0.96f);
                outline.effectDistance = new Vector2(2f, -2f);
                if (floatLabel)
                {
                    effect.LabelLeader = new CombatVfxShape { Kind = CombatVfxKind.Leader, Color = color };
                    _shapes.Add(effect.LabelLeader);
                }
            }
            _effects.Add(effect);
            _shapes.Add(shape);
            _graphic.SetVerticesDirty();
            PerformanceFrameBudget.RequestFullRate(duration + 0.1f);
        }

        private Anchor Capture(CombatantState combatant)
        {
            Transform target = combatant != null && _controller != null
                ? _controller.GetCombatantVisual(combatant) : null;
            if (target == null) return null;
            Renderer renderer = target.GetComponent<Renderer>();
            if (renderer == null) renderer = target.GetComponentInChildren<Renderer>();
            return new Anchor
            {
                Transform = target,
                Renderer = renderer,
                LastPosition = renderer != null ? renderer.bounds.center : target.position
            };
        }

        private bool TryProject(Anchor anchor, out Vector2 point)
        {
            point = Vector2.zero;
            if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if (anchor == null || _camera == null) return false;
            if (anchor.Transform != null && anchor.Transform.gameObject.activeInHierarchy)
            {
                anchor.LastPosition = anchor.Renderer != null ? anchor.Renderer.bounds.center : anchor.Transform.position;
            }
            Vector3 screen = _camera.WorldToScreenPoint(anchor.LastPosition);
            if (screen.z <= 0f) return false;
            Canvas rootCanvas = _canvas.rootCanvas;
            Camera uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, uiCamera, out point);
            if (anchor.Renderer != null && anchor.Transform != null && anchor.Transform.gameObject.activeInHierarchy)
            {
                Bounds bounds = anchor.Renderer.bounds;
                Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 world = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                        (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                    Vector3 cornerScreen = _camera.WorldToScreenPoint(world);
                    if (cornerScreen.z <= 0f) continue;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, cornerScreen, uiCamera, out Vector2 local);
                    minimum = Vector2.Min(minimum, local);
                    maximum = Vector2.Max(maximum, local);
                }
                anchor.Radius = Mathf.Clamp(Mathf.Max(maximum.x - minimum.x, maximum.y - minimum.y) * 0.6f, 42f, 125f);
            }
            return true;
        }

        private void EnsureView()
        {
            if (_root != null) return;
            Canvas parentCanvas = CombatUIFactory.FindOrCreateCanvas();
            var rootObject = new GameObject("CombatFeedbackOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            rootObject.transform.SetParent(parentCanvas.transform, false);
            _root = (RectTransform)rootObject.transform;
            Stretch(_root);
            _canvas = rootObject.GetComponent<Canvas>();
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = 110;
            CanvasGroup group = rootObject.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var graphicObject = new GameObject("ProjectedEffects", typeof(RectTransform), typeof(CanvasRenderer), typeof(CombatVfxGraphic));
            graphicObject.transform.SetParent(_root, false);
            Stretch((RectTransform)graphicObject.transform);
            _graphic = graphicObject.GetComponent<CombatVfxGraphic>();
            _graphic.raycastTarget = false;
            _graphic.Shapes = _shapes;

            var bannerObject = new GameObject("ActionCaption", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            bannerObject.transform.SetParent(_root, false);
            _bannerRoot = (RectTransform)bannerObject.transform;
            _bannerRoot.anchorMin = _bannerRoot.anchorMax = new Vector2(0.5f, 1f);
            _bannerRoot.pivot = new Vector2(0.5f, 1f);
            _bannerRoot.anchoredPosition = new Vector2(0f, -118f);
            _bannerRoot.sizeDelta = new Vector2(880f, 88f);
            Image background = bannerObject.GetComponent<Image>();
            background.color = new Color(0.035f, 0.018f, 0.036f, 0.93f);
            background.raycastTarget = false;
            _bannerGroup = bannerObject.GetComponent<CanvasGroup>();
            _bannerGroup.blocksRaycasts = false;

            var accentObject = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            accentObject.transform.SetParent(_bannerRoot, false);
            _bannerAccent = accentObject.GetComponent<Image>();
            _bannerAccent.raycastTarget = false;
            RectTransform accent = (RectTransform)accentObject.transform;
            accent.anchorMin = new Vector2(0f, 0f);
            accent.anchorMax = new Vector2(1f, 0f);
            accent.pivot = new Vector2(0.5f, 0f);
            accent.sizeDelta = new Vector2(0f, 3f);
            accent.anchoredPosition = Vector2.zero;

            _bannerTitle = CombatUIFactory.CreateText("Action", _bannerRoot, "");
            _bannerTitle.fontSize = 26;
            _bannerTitle.fontStyle = FontStyle.Bold;
            _bannerTitle.alignment = TextAnchor.MiddleCenter;
            _bannerTitle.supportRichText = false;
            _bannerTitle.resizeTextForBestFit = true;
            _bannerTitle.resizeTextMinSize = 18;
            _bannerTitle.resizeTextMaxSize = 26;
            SetTextRect(_bannerTitle.rectTransform, new Vector2(16f, 38f), new Vector2(-16f, -5f));
            _bannerDetail = CombatUIFactory.CreateText("Detail", _bannerRoot, "");
            _bannerDetail.fontSize = 18;
            _bannerDetail.alignment = TextAnchor.MiddleCenter;
            _bannerDetail.supportRichText = false;
            _bannerDetail.resizeTextForBestFit = true;
            _bannerDetail.resizeTextMinSize = 14;
            _bannerDetail.resizeTextMaxSize = 18;
            _bannerDetail.color = new Color(0.94f, 0.91f, 0.88f);
            SetTextRect(_bannerDetail.rectTransform, new Vector2(18f, 8f), new Vector2(-18f, -44f));
            _bannerRoot.gameObject.SetActive(false);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void SetTextRect(RectTransform rect, Vector2 minimum, Vector2 maximum)
        {
            Stretch(rect);
            rect.offsetMin = minimum;
            rect.offsetMax = maximum;
        }

        private static string Name(CombatantState state) => state?.DisplayName?.ToUpperInvariant() ?? "EFECTO";
        private static string DamageSummary(CombatEvent combatEvent)
        {
            if (combatEvent.PreventedByImmunity) return "INMUNE";
            string damage = combatEvent.Amount > 0 ? $"−{combatEvent.Amount} PV" : "0 DAÑO";
            return combatEvent.AbsorbedAmount > 0 ? damage + $" · {combatEvent.AbsorbedAmount} absorbidos por escudo" : damage;
        }
        private static float EaseOut(float value) => 1f - (1f - value) * (1f - value) * (1f - value);
    }
}
