using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// A separate dice theatre: doors open, dice settle and glow, then the board returns. The whole stage is the
    /// prefab Resources/UI/TeatroDados: frame, doors, seal, texts and the retry button are edited there. The doors
    /// slide from wherever the prefab leaves them closed, by their own width.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatDiceStageUI : MonoBehaviour
    {
        public const string PrefabName = "TeatroDados";

        private enum StagePhase { Idle, Opening, Rolling, Closing, Complete, Failed }

        private static float OpeningDuration => CombatPacing.DiceOpening;
        private static float ClosingDuration => CombatPacing.DiceClosing;

        [Header("Escenario")]
        [SerializeField] private CanvasGroup group;
        [Tooltip("Velo oscuro detrás del teatro.")]
        [SerializeField] private Image dim;
        [SerializeField] private RectTransform content;
        [SerializeField] private CombatDiceView diceView;

        [Header("Puertas")]
        [SerializeField] private RectTransform leftDoor;
        [SerializeField] private RectTransform rightDoor;
        [Tooltip("Cuánto más allá de su propio ancho se desliza cada hoja al abrirse.")]
        [SerializeField] private float doorOvershoot = 12f;
        [SerializeField] private RectTransform seal;
        [SerializeField] private CanvasGroup sealGroup;

        [Header("Textos")]
        [SerializeField] private Image accent;
        [SerializeField] private Text actor;
        [SerializeField] private Text purpose;
        [SerializeField] private Text notation;
        [Tooltip("Estado mientras los dados ruedan.")]
        [SerializeField] private Text status;
        [Tooltip("Resultado de los dados, que aparece de golpe cuando se asientan. Sin bonos: el cálculo completo solo se ve en la ventana de resultado.")]
        [SerializeField] private Text total;
        [SerializeField] private Button retry;

        [Header("Animación")]
        [Tooltip("Opacidad del velo al empezar a abrir y con el teatro abierto.")]
        [SerializeField, Range(0f, 1f)] private float dimAlphaStart = 0.25f;
        [SerializeField, Range(0f, 1f)] private float dimAlphaOpen = 0.76f;
        [Tooltip("Escala del contenido mientras abre y cierra.")]
        [SerializeField, Range(0.5f, 1f)] private float closedScale = 0.96f;
        [Tooltip("Escala desde la que cae el total al aparecer.")]
        [SerializeField, Min(1f)] private float totalPopScale = 2.1f;
        [Tooltip("Tamaño de la línea «×N = M» bajo el resultado, como fracción del tamaño del resultado.")]
        [SerializeField, Range(0.3f, 1f)] private float multiplierLineScale = 0.5f;
        [Tooltip("Mezcla del color del héroe con el dorado en el nombre y el filete.")]
        [SerializeField] private Color accentBlend = new Color(0.850f, 0.640f, 0.255f, 1f);
        [SerializeField] private Color totalBlend = new Color(0.965f, 0.850f, 0.540f, 1f);

        private StagePhase _phase;
        private DiceRoll _roll;
        private Color _color;
        private Action<IReadOnlyList<int>> _onSettled;
        private Action _onRetry;
        private Vector2 _leftClosed;
        private Vector2 _rightClosed;
        private float _elapsed;
        private int _generation;
        private float _resultPopStarted = -10f;
        private bool _resultShown;
        private bool _initialized;

        public CombatDiceView DiceView => diceView;
        /// <summary>
        /// Asked on every launch (first throw, retry and reroll alike) for the seed and, with fair dice on, the faces
        /// of the throw (DAI-39). Unset: free physics with a seed from the system's entropy.
        /// </summary>
        public Func<DiceSpec, DiceThrowPlan> ThrowPlanner { get; set; }
        public event Action PresentationChanged;
        public bool IsBusy => _phase == StagePhase.Opening || _phase == StagePhase.Rolling
            || _phase == StagePhase.Closing;
        public bool IsComplete => _phase == StagePhase.Complete;
        public bool HasFailed => _phase == StagePhase.Failed;

        /// <summary>A new theatre from the prefab, hidden until <see cref="Begin"/>.</summary>
        public static CombatDiceStageUI Create(Canvas canvas, Action onRetry)
        {
            CombatDiceStageUI stage = CombatUIViews.Spawn<CombatDiceStageUI>(canvas.transform, PrefabName);
            if (stage == null) return null;
            stage._onRetry = onRetry;
            stage.Initialize();
            stage.gameObject.SetActive(false);
            return stage;
        }

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            if (leftDoor != null) _leftClosed = leftDoor.anchoredPosition;
            if (rightDoor != null) _rightClosed = rightDoor.anchoredPosition;
            if (diceView != null) diceView.PresentationChanged += OnDicePresentationChanged;
            if (retry != null)
            {
                retry.onClick.AddListener(() => _onRetry?.Invoke());
                retry.gameObject.SetActive(false);
            }
            if (total != null) total.gameObject.SetActive(false);
            SetDoorProgress(0f);
        }

        /// <summary>The caller owns the roll and validates the physical faces in the settled callback.</summary>
        public void Begin(string actorName, string purposeText, DiceRoll roll, Color color,
            Action<IReadOnlyList<int>> onSettled)
        {
            if (roll == null) throw new ArgumentNullException(nameof(roll));
            Initialize();
            Clear();
            _roll = roll;
            _color = color;
            _onSettled = onSettled;
            if (actor != null) actor.text = string.IsNullOrWhiteSpace(actorName) ? "TIRADA" : actorName.ToUpperInvariant();
            if (purpose != null) purpose.text = purposeText ?? string.Empty;
            if (notation != null) notation.text = roll.Spec.Notation.ToUpperInvariant();
            Color accentColor = Color.Lerp(color, accentBlend, 0.45f);
            if (actor != null) actor.color = accentColor;
            if (accent != null) accent.color = accentColor;
            _phase = StagePhase.Opening;
            _elapsed = 0f;
            if (group != null) group.alpha = 1f;
            if (content != null) content.localScale = Vector3.one * closedScale;
            SetDimAlpha(dimAlphaStart);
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
            if (actor != null) actor.text = pending.Actor != null ? pending.Actor.DisplayName.ToUpperInvariant() : "TIRADA";
            if (purpose != null) purpose.text = pending.Purpose;
            if (notation != null) notation.text = pending.Roll.Spec.Notation.ToUpperInvariant();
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
            if (retry != null) retry.gameObject.SetActive(HasFailed);
            bool resolved = !HasFailed && _phase != StagePhase.Opening && _roll != null && _roll.IsResolved;
            string message;
            if (HasFailed) message = "La tirada se ha detenido. Vuelve a lanzar.";
            else if (_phase == StagePhase.Opening) message = "PREPARANDO TIRADA";
            else message = "DADOS EN MOVIMIENTO";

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
                if (total != null) total.rectTransform.localScale = Vector3.one;
            }

            if (status != null)
            {
                status.text = message;
                status.gameObject.SetActive(!resolved || total == null);
            }
            if (total != null)
            {
                total.gameObject.SetActive(resolved);
                if (resolved)
                {
                    // The big number is the sum of the faces; under it, what that comes to with the multiplier ("×10 = 80").
                    total.text = ResultLabel(_roll)
                        + "\n<size=" + Mathf.RoundToInt(total.fontSize * multiplierLineScale) + ">" + MultiplierLine(_roll) + "</size>";
                    total.color = Color.Lerp(_color, totalBlend, 0.6f);
                }
            }
            else if (resolved && status != null) status.text = ResultLabel(_roll);
            if (resolved && notation != null) notation.text = DiceLabel(_roll);
        }

        private void Update()
        {
            if (!IsBusy) return;
            PerformanceFrameBudget.RequestFullRate();
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_resultShown && total != null)
            {
                float pop = Mathf.Clamp01((Time.unscaledTime - _resultPopStarted) / 0.38f);
                float t = pop - 1f;
                float eased = 1f + t * t * (2.6f * t + 1.6f);
                total.rectTransform.localScale = Vector3.one * Mathf.Lerp(totalPopScale, 1f, eased);
            }
            if (_phase == StagePhase.Opening)
            {
                _elapsed += delta;
                float progress = Mathf.Clamp01(_elapsed / OpeningDuration);
                float eased = Smooth(progress);
                SetDoorProgress(eased);
                SetDimAlpha(Mathf.Lerp(dimAlphaStart, dimAlphaOpen, Smooth(Mathf.Clamp01(progress * 2.5f))));
                if (content != null) content.localScale = Vector3.one * Mathf.Lerp(closedScale, 1f, eased);
                if (progress >= 1f) StartDice();
            }
            else if (_phase == StagePhase.Closing)
            {
                _elapsed += delta;
                float progress = Mathf.Clamp01(_elapsed / ClosingDuration);
                float eased = Smooth(progress);
                SetDoorProgress(1f - eased);
                if (group != null) group.alpha = 1f - eased;
                if (content != null) content.localScale = Vector3.one * Mathf.Lerp(1f, closedScale, eased);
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
            DiceThrowPlan plan = ThrowPlanner != null ? ThrowPlanner(_roll.Spec) : DiceThrowPlan.Free();
            diceView.Begin(_roll.Spec, _color, plan, faces =>
            {
                if (generation != _generation) return;
                Action<IReadOnlyList<int>> settled = _onSettled;
                _onSettled = null;
                settled?.Invoke(faces);
                if (generation == _generation) RefreshPresentation();
            });
            if (diceView.HasFailed) OnDicePresentationChanged();
            else RefreshPresentation();
        }

        private void OnDicePresentationChanged()
        {
            if (_phase != StagePhase.Rolling) return;
            if (diceView.HasFailed)
            {
                _phase = StagePhase.Failed;
                _onSettled = null;
                RefreshPresentation();
                PresentationChanged?.Invoke();
            }
            else if (!diceView.IsBusy)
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
            if (total != null) total.rectTransform.localScale = Vector3.one;
            if (diceView != null) diceView.Clear();
            Hide();
        }

        private void OnDisable()
        {
            // Also pause when just this component is disabled, not only its hierarchy.
            if (diceView != null) diceView.enabled = false;
        }

        private void OnEnable()
        {
            if (diceView != null) diceView.enabled = true;
        }

        private void OnDestroy()
        {
            if (diceView != null) diceView.PresentationChanged -= OnDicePresentationChanged;
        }

        private void SetDoorProgress(float progress)
        {
            if (leftDoor != null)
                leftDoor.anchoredPosition = _leftClosed + Vector2.left * ((leftDoor.rect.width + doorOvershoot) * progress);
            if (rightDoor != null)
                rightDoor.anchoredPosition = _rightClosed + Vector2.right * ((rightDoor.rect.width + doorOvershoot) * progress);
            if (sealGroup != null) sealGroup.alpha = Mathf.Clamp01(1f - progress * 2.7f);
            if (seal != null) seal.localScale = Vector3.one * (1f + progress * 0.45f);
        }

        private void SetDimAlpha(float alpha)
        {
            if (dim == null) return;
            Color color = dim.color;
            color.a = alpha;
            dim.color = color;
        }

        private static float Smooth(float value) => value * value * (3f - 2f * value);

        /// <summary>
        /// What the dice stage says once the dice settle: only what the dice show. Bonuses, multipliers and minimums are
        /// the calculation, and that belongs to the result window that opens next, never before it.
        /// </summary>
        public static string ResultLabel(DiceRoll roll) => roll != null ? "RESULTADO  " + roll.FaceTotal : string.Empty;

        /// <summary>
        /// Under the faces' sum: what they come to once multiplied ("×10 = 80"), also for the Judge's rolls, with the percentage
        /// of his phase already in it ("×12 = 96"). Only the dice and the multiplier in force, never bonuses or the minimum,
        /// which still wait for the result window (DAI-33).
        /// </summary>
        public static string MultiplierLine(DiceRoll roll)
            => roll != null ? $"×{roll.MultiplierText} = {roll.FaceResult}" : string.Empty;

        /// <summary>The dice thrown, without the roll's bonus or modifiers ("2D6").</summary>
        public static string DiceLabel(DiceRoll roll) => roll != null ? $"{roll.Spec.Count}D{roll.Spec.Sides}" : string.Empty;
    }
}
