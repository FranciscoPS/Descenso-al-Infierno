using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>A separate dice theatre: doors open, dice settle and glow, then the board returns.</summary>
    [DisallowMultipleComponent]
    public sealed class CombatDiceStageUI : MonoBehaviour
    {
        private enum StagePhase { Idle, Opening, Rolling, Closing, Complete, Failed }

        private static float OpeningDuration => CombatPacing.DiceOpening;
        private static float ClosingDuration => CombatPacing.DiceClosing;
        private const float FrameWidth = 1360f;
        private const float FrameHeight = FrameWidth * 504f / 1056f;
        private static readonly Color Gold = CombatUITheme.Gold;
        private StagePhase _phase;
        private CanvasGroup _group;
        private Image _dim;
        private RectTransform _content;
        private RectTransform _leftDoor;
        private RectTransform _rightDoor;
        private RectTransform _seal;
        private CanvasGroup _sealGroup;
        private Image _accent;
        private Text _actor;
        private Text _purpose;
        private Text _notation;
        private Text _status;
        private Button _retry;
        private DiceRoll _roll;
        private Color _color;
        private Action<IReadOnlyList<int>> _onSettled;
        private float _elapsed;
        private int _generation;
        private float _resultPopStarted = -10f;
        private bool _resultShown;

        public CombatDiceView DiceView { get; private set; }
        public event Action PresentationChanged;
        public bool IsBusy => _phase == StagePhase.Opening || _phase == StagePhase.Rolling
            || _phase == StagePhase.Closing;
        public bool IsComplete => _phase == StagePhase.Complete;
        public bool HasFailed => _phase == StagePhase.Failed;

        public static CombatDiceStageUI Create(Canvas canvas, Action onRetry)
        {
            var screen = new GameObject("CombatDiceStage", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(Image), typeof(CombatDiceStageUI));
            screen.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)screen.transform;
            Stretch(rect);
            Canvas overlay = screen.GetComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = 160;

            CombatDiceStageUI stage = screen.GetComponent<CombatDiceStageUI>();
            stage._group = screen.GetComponent<CanvasGroup>();
            stage._dim = screen.GetComponent<Image>();
            stage._dim.color = new Color(0.025f, 0.008f, 0.018f, 0.78f);
            stage._dim.raycastTarget = true;
            stage._content = CreateRect("DiceTheatre", rect, new Vector2(1440f, 820f), Vector2.zero);

            stage._actor = CreateText("Actor", stage._content, 18, 378f, 28f);
            CombatUITheme.StyleText(stage._actor, TextRole.TitleGold);
            stage._purpose = CreateText("Purpose", stage._content, 28, 340f, 42f);
            CombatUITheme.StyleText(stage._purpose, TextRole.Title);
            stage._purpose.resizeTextForBestFit = true;
            stage._purpose.resizeTextMinSize = 19;
            stage._purpose.resizeTextMaxSize = 28;

            RectTransform frame = CreateRect("Frame", stage._content,
                new Vector2(FrameWidth + 8f, FrameHeight + 8f), new Vector2(0f, -12f));
            for (int side = -1; side <= 1; side += 2)
            {
                CreatePanel("HorizontalBorder", frame, new Vector2(FrameWidth + 8f, 3f),
                    new Vector2(0f, side * (FrameHeight * 0.5f + 2f)), Gold);
                CreatePanel("VerticalBorder", frame, new Vector2(3f, FrameHeight + 8f),
                    new Vector2(side * (FrameWidth * 0.5f + 2f), 0f), Gold);
            }
            RectTransform opening = CreatePanel("Opening", frame, new Vector2(FrameWidth, FrameHeight),
                Vector2.zero, new Color(0.018f, 0.016f, 0.027f, 0.65f));
            opening.gameObject.AddComponent<RectMask2D>();
            RectTransform preview = CreateRect("Dice", opening, new Vector2(FrameWidth, FrameHeight), Vector2.zero);
            stage.DiceView = preview.gameObject.AddComponent<CombatDiceView>();
            stage.DiceView.PresentationChanged += stage.OnDicePresentationChanged;

            // The two crimson leaves retain the original door/persiana presentation.
            stage._leftDoor = CreateDoor(opening, false);
            stage._rightDoor = CreateDoor(opening, true);
            stage._seal = CreateRect("Seal", opening, new Vector2(108f, 108f), Vector2.zero);
            stage._sealGroup = stage._seal.gameObject.AddComponent<CanvasGroup>();
            RectTransform sealEdge = CreatePanel("GoldDiamond", stage._seal, new Vector2(78f, 78f), Vector2.zero, Gold);
            sealEdge.localRotation = Quaternion.Euler(0f, 0f, 45f);
            CreatePanel("CrimsonDiamond", sealEdge, new Vector2(70f, 70f), Vector2.zero,
                new Color(0.15f, 0.025f, 0.038f));
            RectTransform jewel = CreatePanel("Heart", stage._seal, new Vector2(22f, 22f), Vector2.zero,
                new Color(1f, 0.80f, 0.44f));
            jewel.localRotation = Quaternion.Euler(0f, 0f, 45f);

            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                Vector2 corner = new Vector2(x * (FrameWidth * 0.5f - 26f), y * (FrameHeight * 0.5f + 3f));
                CreatePanel("CornerHorizontal", frame, new Vector2(60f, 7f), corner, Gold);
                CreatePanel("CornerVertical", frame, new Vector2(7f, 44f),
                    new Vector2(x * (FrameWidth * 0.5f + 3f), y * (FrameHeight * 0.5f - 17f)), Gold);
            }

            stage._notation = CreateText("Notation", stage._content, 16, -361f, 28f);
            CombatUITheme.StyleText(stage._notation, TextRole.Caption, Gold);
            stage._notation.resizeTextForBestFit = true;
            stage._notation.resizeTextMinSize = 12;
            stage._notation.resizeTextMaxSize = 16;
            stage._status = CreateText("Status", stage._content, 22, -396f, 64f);
            CombatUITheme.StyleText(stage._status, TextRole.Number);
            stage._status.horizontalOverflow = HorizontalWrapMode.Overflow;
            stage._status.verticalOverflow = VerticalWrapMode.Overflow;
            Outline statusOutline = stage._status.gameObject.AddComponent<Outline>();
            statusOutline.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.95f);
            statusOutline.effectDistance = new Vector2(2f, -2f);
            RectTransform accent = CreatePanel("TurnAccent", stage._content, new Vector2(190f, 3f),
                new Vector2(0f, 402f), Gold);
            stage._accent = accent.GetComponent<Image>();
            CombatUITheme.AddDiamond(stage._content, new Vector2(-110f, 402f), 16f, Gold, "AccentGemLeft");
            CombatUITheme.AddDiamond(stage._content, new Vector2(110f, 402f), 16f, Gold, "AccentGemRight");

            stage._retry = CombatUIFactory.CreateButton("Retry", stage._content, "VOLVER A LANZAR");
            Text retryLabel = stage._retry.GetComponentInChildren<Text>();
            retryLabel.fontSize = 16;
            RectTransform retryRect = stage._retry.GetComponent<RectTransform>();
            Center(retryRect, new Vector2(300f, 48f), new Vector2(0f, -250f));
            stage._retry.onClick.AddListener(() => onRetry?.Invoke());
            stage._retry.gameObject.SetActive(false);
            stage.SetDoorProgress(0f);
            screen.SetActive(false);
            return stage;
        }

        /// <summary>The caller owns the roll and validates the physical faces in the settled callback.</summary>
        public void Begin(string actor, string purpose, DiceRoll roll, Color color,
            Action<IReadOnlyList<int>> onSettled)
        {
            if (roll == null) throw new ArgumentNullException(nameof(roll));
            Clear();
            _roll = roll;
            _color = color;
            _onSettled = onSettled;
            _actor.text = string.IsNullOrWhiteSpace(actor) ? "TIRADA" : actor.ToUpperInvariant();
            _purpose.text = purpose ?? string.Empty;
            _notation.text = roll.Spec.Notation.ToUpperInvariant();
            Color accent = Color.Lerp(color, Gold, 0.45f);
            _actor.color = accent;
            _accent.color = accent;
            _phase = StagePhase.Opening;
            _elapsed = 0f;
            _group.alpha = 1f;
            _content.localScale = Vector3.one * 0.96f;
            SetDimAlpha(0.25f);
            SetDoorProgress(0f);
            Show();
            RefreshPresentation();
        }

        public void Show()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        public void Show(PendingRoll pending)
        {
            if (pending == null) return;
            _roll = pending.Roll;
            _actor.text = pending.Actor != null ? pending.Actor.DisplayName.ToUpperInvariant() : "TIRADA";
            _purpose.text = pending.Purpose;
            _notation.text = pending.Roll.Spec.Notation.ToUpperInvariant();
            RefreshPresentation();
            Show();
        }

        // Hiding or disabling pauses the exact stage and the independent physics scene.
        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        public void RefreshPresentation()
        {
            _retry.gameObject.SetActive(HasFailed);
            bool resolved = !HasFailed && _phase != StagePhase.Opening && _roll != null && _roll.IsResolved;
            if (HasFailed) _status.text = "La tirada se ha detenido. Vuelve a lanzar.";
            else if (_phase == StagePhase.Opening) _status.text = "PREPARANDO TIRADA";
            else if (resolved)
            {
                _status.text = "TOTAL  " + _roll.Total;
                _notation.text = DescribeResult(_roll);
            }
            else _status.text = "DADOS EN MOVIMIENTO";

            // The total slams in large the moment the dice settle so the number is read
            // during the glow, before the result window opens.
            if (resolved && !_resultShown)
            {
                _resultShown = true;
                _resultPopStarted = Time.unscaledTime;
            }
            else if (!resolved)
            {
                _resultShown = false;
                _status.rectTransform.localScale = Vector3.one;
            }
            _status.fontSize = resolved ? 44 : 22;
            _status.color = resolved ? Color.Lerp(_color, CombatUITheme.GoldLight, 0.6f) : CombatUITheme.Ivory;
        }

        private void Update()
        {
            if (!IsBusy) return;
            PerformanceFrameBudget.RequestFullRate();
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_resultShown)
            {
                float pop = Mathf.Clamp01((Time.unscaledTime - _resultPopStarted) / 0.38f);
                float t = pop - 1f;
                float eased = 1f + t * t * (2.6f * t + 1.6f);
                _status.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.1f, 1f, eased);
            }
            if (_phase == StagePhase.Opening)
            {
                _elapsed += delta;
                float progress = Mathf.Clamp01(_elapsed / OpeningDuration);
                float eased = Smooth(progress);
                SetDoorProgress(eased);
                SetDimAlpha(Mathf.Lerp(0.25f, 0.76f, Smooth(Mathf.Clamp01(progress * 2.5f))));
                _content.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, eased);
                if (progress >= 1f) StartDice();
            }
            else if (_phase == StagePhase.Closing)
            {
                _elapsed += delta;
                float progress = Mathf.Clamp01(_elapsed / ClosingDuration);
                float eased = Smooth(progress);
                SetDoorProgress(1f - eased);
                _group.alpha = 1f - eased;
                _content.localScale = Vector3.one * Mathf.Lerp(1f, 0.96f, eased);
                if (progress < 1f) return;
                _phase = StagePhase.Complete;
                Hide();
                PresentationChanged?.Invoke();
            }
        }

        private void StartDice()
        {
            _phase = StagePhase.Rolling;
            int generation = _generation;
            DiceView.Begin(_roll.Spec, _color, faces =>
            {
                if (generation != _generation) return;
                Action<IReadOnlyList<int>> settled = _onSettled;
                _onSettled = null;
                settled?.Invoke(faces);
                if (generation == _generation) RefreshPresentation();
            });
            if (DiceView.HasFailed) OnDicePresentationChanged();
            else RefreshPresentation();
        }

        private void OnDicePresentationChanged()
        {
            if (_phase != StagePhase.Rolling) return;
            if (DiceView.HasFailed)
            {
                _phase = StagePhase.Failed;
                _onSettled = null;
                RefreshPresentation();
                PresentationChanged?.Invoke();
            }
            else if (!DiceView.IsBusy)
            {
                // CombatDiceView emits this only after its full one-second result glow.
                _phase = StagePhase.Closing;
                _elapsed = 0f;
                RefreshPresentation();
            }
        }

        public void Clear()
        {
            _generation++;
            _onSettled = null;
            _roll = null;
            _phase = StagePhase.Idle;
            _elapsed = 0f;
            _resultShown = false;
            if (_status != null) _status.rectTransform.localScale = Vector3.one;
            if (DiceView != null) DiceView.Clear();
            Hide();
        }

        private void OnDisable()
        {
            // Also pause when just this component is disabled, not only its hierarchy.
            if (DiceView != null) DiceView.enabled = false;
        }

        private void OnEnable()
        {
            if (DiceView != null) DiceView.enabled = true;
        }

        private void OnDestroy()
        {
            if (DiceView != null) DiceView.PresentationChanged -= OnDicePresentationChanged;
        }

        private void SetDoorProgress(float progress)
        {
            float halfLeaf = FrameWidth * 0.25f;
            float travel = FrameWidth * 0.5f + 12f;
            _leftDoor.anchoredPosition = new Vector2(-halfLeaf - travel * progress, 0f);
            _rightDoor.anchoredPosition = new Vector2(halfLeaf + travel * progress, 0f);
            _sealGroup.alpha = Mathf.Clamp01(1f - progress * 2.7f);
            _seal.localScale = Vector3.one * (1f + progress * 0.45f);
        }

        private void SetDimAlpha(float alpha)
        {
            Color color = _dim.color;
            color.a = alpha;
            _dim.color = color;
        }

        private static RectTransform CreateDoor(RectTransform parent, bool right)
        {
            float width = FrameWidth * 0.5f;
            RectTransform door = CreatePanel(right ? "RightDoor" : "LeftDoor", parent,
                new Vector2(width, FrameHeight), Vector2.zero, new Color(0.105f, 0.018f, 0.030f));
            CreatePanel("RecessedPanel", door, new Vector2(width - 54f, FrameHeight - 54f), Vector2.zero,
                new Color(0.15f, 0.031f, 0.038f));
            CreatePanel("RecessedInterior", door, new Vector2(width - 60f, FrameHeight - 60f), Vector2.zero,
                new Color(0.09f, 0.018f, 0.027f));
            for (int i = -3; i <= 3; i++)
                CreatePanel("Slat", door, new Vector2(width - 64f, 2f), new Vector2(0f, i * 76f),
                    new Color(0.25f, 0.075f, 0.063f, 0.65f));
            CreatePanel("InnerGoldEdge", door, new Vector2(6f, FrameHeight),
                new Vector2((right ? -1f : 1f) * (width * 0.5f - 3f), 0f), Gold);
            return door;
        }

        private static float Smooth(float value) => value * value * (3f - 2f * value);

        private static string DescribeResult(DiceRoll roll)
        {
            var detail = new StringBuilder(roll.Spec.Notation.ToUpperInvariant());
            detail.Append("   ·   (").Append(string.Join(" + ", roll.Faces)).Append(')');
            if (roll.Spec.Bonus != 0)
                detail.Append("   ·   Base ").Append(roll.Spec.Bonus > 0 ? "+" : "").Append(roll.Spec.Bonus);
            foreach (RollModifier modifier in roll.Modifiers)
                detail.Append("   ·   ").Append(modifier.Label).Append(' ')
                    .Append(modifier.Value >= 0 ? "+" : "").Append(modifier.Value);
            if (roll.AdjustedSubtotal != roll.Subtotal)
                detail.Append("   ·   Mínimo ").Append(roll.Minimum);
            if (roll.Multiplier > 1)
                detail.Append("   ·   ").Append(roll.MultiplierLabels.Count > 0
                    ? string.Join(", ", roll.MultiplierLabels) : "×" + roll.Multiplier);
            return detail.ToString();
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            Center(rect, size, position);
            return rect;
        }

        private static RectTransform CreatePanel(string name, Transform parent, Vector2 size,
            Vector2 position, Color color)
        {
            RectTransform rect = CreateRect(name, parent, size, position);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Text CreateText(string name, Transform parent, int fontSize, float y, float height)
        {
            Text text = CombatUIFactory.CreateText(name, parent, string.Empty);
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            CombatUITheme.AddShadow(text, 2f, 0.85f);
            Center(text.rectTransform, new Vector2(1300f, height), new Vector2(0f, y));
            return text;
        }

        private static void Center(RectTransform rect, Vector2 size, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
