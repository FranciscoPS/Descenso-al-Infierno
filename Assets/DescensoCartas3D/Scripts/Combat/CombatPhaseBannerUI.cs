using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatPhaseBannerUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private RectTransform root;
        [SerializeField] private Text phaseText;
        [SerializeField] private Text instructionText;
        [SerializeField, Min(0.1f)] private float pulseDuration = 0.7f;
        [SerializeField, Min(1f)] private float pulseScale = 1.13f;

        private CombatController _boundController;
        private Image _background;
        private Coroutine _pulseRoutine;
        private string _lastMessage;
        private bool _ownsRoot;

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
            if (_ownsRoot && root != null) Destroy(root.gameObject);
        }

        private void OnValidate()
        {
            pulseDuration = Mathf.Max(0.1f, pulseDuration);
            pulseScale = Mathf.Max(1f, pulseScale);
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
            string instruction = busy && session != null && !session.IsTerminal
                ? "Resolviendo… observa el tablero."
                : BuildInstruction(session);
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

        private void EnsureView()
        {
            if (root != null && phaseText != null && instructionText != null) return;

            Canvas canvas = CombatUIFactory.FindOrCreateCanvas();
            Transform existing = canvas.transform.Find("CombatPhaseBanner");
            if (existing != null)
            {
                root = existing as RectTransform;
                Transform phase = existing.Find("Phase");
                if (phase != null) phaseText = phase.GetComponent<Text>();
                Transform instruction = existing.Find("Instruction");
                if (instruction != null) instructionText = instruction.GetComponent<Text>();
            }
            else
            {
                var rootObject = new GameObject("CombatPhaseBanner", typeof(RectTransform), typeof(Image));
                rootObject.transform.SetParent(canvas.transform, false);
                root = (RectTransform)rootObject.transform;
                _ownsRoot = true;
            }

            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.anchoredPosition = new Vector2(0f, -18f);
            root.sizeDelta = new Vector2(780f, 92f);
            root.localScale = Vector3.one;

            _background = root.GetComponent<Image>();
            if (_background == null) _background = root.gameObject.AddComponent<Image>();
            // Gothic plate: near-black crimson with a double gold line and corner gems.
            CombatUITheme.SkinPlate(_background, PlateStyle.Dark, 0.94f);
            _background.raycastTarget = false;
            if (root.Find("GemLeft") == null)
            {
                CombatUITheme.AddDiamond(root, new Vector2(-root.sizeDelta.x * 0.5f, 0f), 22f, CombatUITheme.GoldLight, "GemLeft");
                CombatUITheme.AddDiamond(root, new Vector2(root.sizeDelta.x * 0.5f, 0f), 22f, CombatUITheme.GoldLight, "GemRight");
            }

            if (phaseText == null) phaseText = CombatUIFactory.CreateText("Phase", root, string.Empty);
            RectTransform textRect = phaseText.rectTransform;
            textRect.anchorMin = new Vector2(0f, 0.48f);
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(16f, 0f);
            textRect.offsetMax = new Vector2(-16f, -8f);
            CombatUITheme.StyleText(phaseText, TextRole.Title);
            CombatUITheme.AddShadow(phaseText, 2f, 0.9f);
            phaseText.fontSize = 25;
            phaseText.alignment = TextAnchor.MiddleCenter;
            phaseText.horizontalOverflow = HorizontalWrapMode.Overflow;
            phaseText.verticalOverflow = VerticalWrapMode.Truncate;
            phaseText.raycastTarget = false;

            if (instructionText == null) instructionText = CombatUIFactory.CreateText("Instruction", root, string.Empty);
            RectTransform instructionRect = instructionText.rectTransform;
            instructionRect.anchorMin = Vector2.zero;
            instructionRect.anchorMax = new Vector2(1f, 0.5f);
            instructionRect.offsetMin = new Vector2(16f, 8f);
            instructionRect.offsetMax = new Vector2(-16f, 0f);
            CombatUITheme.StyleText(instructionText, TextRole.Body, CombatUITheme.Muted);
            instructionText.fontSize = 18;
            instructionText.alignment = TextAnchor.MiddleCenter;
            instructionText.horizontalOverflow = HorizontalWrapMode.Wrap;
            instructionText.verticalOverflow = VerticalWrapMode.Truncate;
            instructionText.raycastTarget = false;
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
                    color.a = Mathf.Lerp(0.94f, 1f, wave);
                    _background.color = color;
                }
                yield return null;
            }

            if (root != null) root.localScale = Vector3.one;
            if (_background != null)
            {
                Color color = _background.color;
                color.a = 0.94f;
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
                        ? "Encadenado: ataca o usa tu habilidad. No puedes moverte."
                        : "Ataca, usa tu habilidad o muévete.";
                case CombatPhase.RollDecision:
                    return "Acepta la tirada o modifícala con un objeto.";
                case CombatPhase.Movement:
                    return "Elige una casilla libre · Esc cancela.";
                case CombatPhase.PostAction:
                    return session.CanCurrentHeroMove
                        ? "Muévete, usa objetos o termina el turno."
                        : session.CurrentHero != null && session.CurrentHero.IsChained
                            ? "Encadenado: usa objetos o termina el turno."
                            : "Usa objetos o termina el turno.";
                case CombatPhase.ItemTargeting:
                    return "Elige al héroe objetivo.";
                case CombatPhase.ItemReward:
                    return "Escoge un objeto para tu mano.";
                case CombatPhase.BossTurn:
                    return "El Juez está actuando. Observa el tablero.";
                case CombatPhase.Victory:
                    return "El jefe ha sido derrotado.";
                case CombatPhase.Defeat:
                    return "Los pecadores han caído.";
                default:
                    return "";
            }
        }

        private static Color ResolveTextColor(CombatSession session)
        {
            if (session == null) return CombatUITheme.GoldLight;
            switch (session.Phase)
            {
                case CombatPhase.BossTurn:
                case CombatPhase.Defeat:
                    return CombatUITheme.Salmon;
                case CombatPhase.Victory:
                    return CombatUITheme.TealLight;
                case CombatPhase.RollDecision:
                    return CombatUITheme.Ice;
                default:
                    return CombatUITheme.Ivory;
            }
        }
    }
}
