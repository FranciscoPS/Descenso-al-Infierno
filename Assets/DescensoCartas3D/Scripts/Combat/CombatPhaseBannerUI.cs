using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The phase and turn band at the top. The panel is the prefab Resources/UI/BannerFase
    /// (<see cref="CombatPhaseBannerView"/>): size, fonts, colours per phase and the pulse are edited there.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatPhaseBannerUI : MonoBehaviour
    {
        public const string PrefabName = "BannerFase";

        [SerializeField] private CombatController controller;
        [Tooltip("Vista de la banda. Vacío = se usa la instancia del canvas CombatUI o se instancia Resources/UI/BannerFase.")]
        [SerializeField] private CombatPhaseBannerView view;

        private CombatController _boundController;
        private RectTransform root;
        private Text phaseText;
        private Text instructionText;
        private Image _background;
        private Coroutine _pulseRoutine;
        private string _lastMessage;
        private float _restAlpha = 1f;
        private float pulseDuration => view != null ? view.pulseDuration : 0.7f;
        private float pulseScale => view != null ? view.pulseScale : 1.13f;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (controller == null) controller = FindAnyObjectByType<CombatController>();
            EnsureView();
        }

        private void OnEnable()
        {
            Bind();
            Refresh(true);
        }

        private void OnDisable()
        {
            Unbind();
            if (_pulseRoutine != null)
            {
                StopCoroutine(_pulseRoutine);
                _pulseRoutine = null;
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Configure(CombatController combatController)
        {
            if (controller == combatController) return;
            Unbind();
            controller = combatController;
            if (isActiveAndEnabled)
            {
                Bind();
                Refresh(true);
            }
        }

        private void Bind()
        {
            if (_boundController == controller || controller == null) return;
            _boundController = controller;
            _boundController.ViewStateChanged += Refresh;
        }

        private void Unbind()
        {
            if (_boundController != null) _boundController.ViewStateChanged -= Refresh;
            _boundController = null;
        }

        private void Refresh()
        {
            Refresh(false);
        }

        private void Refresh(bool force)
        {
            EnsureView();
            if (phaseText == null || instructionText == null) return;
            CombatSession session = controller != null ? controller.Session : null;
            bool visible = session == null || session.Phase != CombatPhase.RollDecision;
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible) return;
            bool busy = controller != null && controller.IsPresentationBusy;
            string title = BuildTitle(session);
            string instruction;
            // DAI-37: the Judge's hit waits for the player. The presentation is still busy, but nothing is resolving.
            if (controller != null && controller.IsReactionPaused)
                instruction = session.Reaction.AwaitingHeroFor.HasValue
                    ? "Haz clic en un héroe que parpadea."
                    : "Usa un objeto o acepta el golpe.";
            else if (busy && session != null && !session.IsTerminal) instruction = "Resolviendo…";
            else instruction = BuildInstruction(session);
            string message = title + "\n" + instruction;
            if (!force && message == _lastMessage) return;

            _lastMessage = message;
            phaseText.text = title;
            phaseText.color = ResolveTextColor(session);
            instructionText.text = instruction;
            if (_pulseRoutine != null) StopCoroutine(_pulseRoutine);
            PerformanceFrameBudget.RequestFullRate(pulseDuration + 0.1f);
            _pulseRoutine = StartCoroutine(Pulse());
        }

        /// <summary>Find the authored band (scene instance or Resources prefab). Nothing is built here.</summary>
        private void EnsureView()
        {
            if (root != null) return;
            if (view == null)
                view = CombatUIViews.Resolve<CombatPhaseBannerView>(CombatUIFactory.FindOrCreateCanvas().transform, PrefabName);
            if (view == null) return;
            root = (RectTransform)view.transform;
            phaseText = view.phaseText;
            instructionText = view.instructionText;
            _background = view.background != null ? view.background : root.GetComponent<Image>();
            if (_background != null) _restAlpha = _background.color.a;
        }

        private IEnumerator Pulse()
        {
            float elapsed = 0f;
            while (elapsed < pulseDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / pulseDuration);
                float wave = Mathf.Sin(progress * Mathf.PI);
                root.localScale = Vector3.one * Mathf.Lerp(1f, pulseScale, wave);
                if (_background != null)
                {
                    Color color = _background.color;
                    color.a = Mathf.Lerp(_restAlpha, 1f, wave);
                    _background.color = color;
                }
                yield return null;
            }

            if (root != null) root.localScale = Vector3.one;
            if (_background != null)
            {
                Color color = _background.color;
                color.a = _restAlpha;
                _background.color = color;
            }
            _pulseRoutine = null;
        }

        private static string BuildTitle(CombatSession session)
        {
            if (session == null) return "FASE: PREPARACIÓN";

            string actor = session.CurrentHero != null ? session.CurrentHero.DisplayName : "HÉROE";
            switch (session.Phase)
            {
                case CombatPhase.PlayerAction:
                    return $"RONDA {session.Round} · TURNO DE {actor.ToUpperInvariant()}";
                case CombatPhase.RollDecision:
                case CombatPhase.Movement:
                case CombatPhase.PostAction:
                case CombatPhase.ItemTargeting:
                    return $"RONDA {session.Round} · TURNO DE {actor.ToUpperInvariant()}";
                case CombatPhase.ItemReward:
                    return $"RONDA {session.Round} · FASE: ELECCIÓN DE OBJETO";
                case CombatPhase.BossTurn:
                    return $"RONDA {session.Round} · TURNO DEL JEFE";
                case CombatPhase.Victory:
                    return "VICTORIA";
                case CombatPhase.Defeat:
                    return "DERROTA";
                default:
                    return "FASE: PREPARACIÓN";
            }
        }

        private static string BuildInstruction(CombatSession session)
        {
            if (session == null) return "Coloca 3 pecadores y pulsa READY.";

            switch (session.Phase)
            {
                case CombatPhase.PlayerAction:
                    return session.CurrentHero != null && session.CurrentHero.IsChained
                        ? "Encadenado: no puedes moverte."
                        : "Ataca, usa tu habilidad o muévete.";
                case CombatPhase.RollDecision:
                    return "Acepta o usa un objeto.";
                case CombatPhase.Movement:
                    return "Elige una casilla libre · Esc cancela.";
                case CombatPhase.PostAction:
                    return session.CanCurrentHeroMove
                        ? "Muévete, usa objetos o termina el turno."
                        : session.CurrentHero != null && session.CurrentHero.IsChained
                            ? "Encadenado: usa objetos o termina el turno."
                            : "Usa objetos o termina el turno.";
                case CombatPhase.ItemTargeting:
                    return "Haz clic en un héroe que parpadea.";
                case CombatPhase.ItemReward:
                    return "Elige un objeto.";
                case CombatPhase.BossTurn:
                    return "Turno del jefe.";
                case CombatPhase.Victory:
                    return "El jefe ha sido derrotado.";
                case CombatPhase.Defeat:
                    return "Los pecadores han caído.";
                default:
                    return "";
            }
        }

        private Color ResolveTextColor(CombatSession session)
        {
            if (session == null) return view.preparationColor;
            switch (session.Phase)
            {
                case CombatPhase.BossTurn:
                case CombatPhase.Defeat:
                    return view.bossColor;
                case CombatPhase.Victory:
                    return view.victoryColor;
                case CombatPhase.RollDecision:
                    return view.rollColor;
                default:
                    return view.normalColor;
            }
        }
    }
}
