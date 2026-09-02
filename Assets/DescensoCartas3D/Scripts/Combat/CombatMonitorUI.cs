using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatMonitorUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private Text logText;
        [SerializeField, Min(2)] private int maxLines = 4;

        private readonly Queue<string> _lines = new Queue<string>();
        private readonly StringBuilder _builder = new StringBuilder(512);
        private CombatController _boundController;
        private string _lastLine;
        private string _deferredRollLine;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (controller == null) controller = FindAnyObjectByType<CombatController>();
            EnsureView();
        }

        private void OnEnable()
        {
            Bind();
        }

        private void Start()
        {
            EnsureView();
            if (_lines.Count == 0) Push("Coloca 3 héroes y pulsa READY.");
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void OnValidate()
        {
            maxLines = Mathf.Max(2, maxLines);
        }

        public void Configure(CombatController combatController)
        {
            Unbind();
            controller = combatController;
            if (isActiveAndEnabled) Bind();
        }

        private void Bind()
        {
            if (_boundController == controller || controller == null) return;
            _boundController = controller;
            _boundController.EventRaised += OnCombatEvent;
            _boundController.ViewStateChanged += OnViewStateChanged;
        }

        private void Unbind()
        {
            if (_boundController != null)
            {
                _boundController.EventRaised -= OnCombatEvent;
                _boundController.ViewStateChanged -= OnViewStateChanged;
            }
            _boundController = null;
        }

        private void OnCombatEvent(CombatEvent combatEvent)
        {
            string line = SpanishCombatLogFormatter.Format(combatEvent);
            if (ShouldDeferRoll(combatEvent))
            {
                _deferredRollLine = line;
                return;
            }

            Push(line);
        }

        private void OnViewStateChanged()
        {
            if (string.IsNullOrWhiteSpace(_deferredRollLine)) return;
            CombatSession session = controller != null ? controller.Session : null;
            if (session == null || session.PendingRoll == null)
            {
                _deferredRollLine = null;
                return;
            }

            if (!controller.IsPendingRollPresentationReady) return;
            string line = _deferredRollLine;
            _deferredRollLine = null;
            Push(line);
        }

        private bool ShouldDeferRoll(CombatEvent combatEvent)
        {
            if (combatEvent.Type != CombatEventType.Roll || !(combatEvent.Source is HeroCombatantState)) return false;
            CombatSession session = controller != null ? controller.Session : null;
            return session != null
                   && session.PendingRoll != null
                   && !controller.IsPendingRollPresentationReady;
        }

        private void Push(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || string.Equals(_lastLine, line, StringComparison.Ordinal)) return;
            _lastLine = line;
            _lines.Enqueue(line);
            while (_lines.Count > maxLines) _lines.Dequeue();
            Rebuild();
        }

        private void Rebuild()
        {
            EnsureView();
            if (logText == null) return;

            _builder.Clear();
            foreach (string line in _lines)
            {
                if (_builder.Length > 0) _builder.AppendLine();
                _builder.Append(line);
            }

            logText.text = _builder.ToString();
        }

        private void EnsureView()
        {
            if (logText != null) return;

            Canvas canvas = CombatUIFactory.FindOrCreateCanvas();
            Transform existing = canvas.transform.Find("CombatMonitor");
            RectTransform panelRect;

            if (existing != null)
            {
                panelRect = existing as RectTransform;
                logText = existing.GetComponentInChildren<Text>(true);
            }
            else
            {
                var panelObject = new GameObject("CombatMonitor", typeof(RectTransform), typeof(Image));
                panelObject.transform.SetParent(canvas.transform, false);
                panelRect = (RectTransform)panelObject.transform;
            }

            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(16f, -16f);
            panelRect.sizeDelta = new Vector2(390f, 124f);
            Image image = panelRect.GetComponent<Image>();
            if (image == null) image = panelRect.gameObject.AddComponent<Image>();
            image.color = new Color(0.025f, 0.025f, 0.04f, 0.82f);
            image.raycastTarget = false;

            if (logText == null) logText = CombatUIFactory.CreateText("Log", panelRect, string.Empty);

            RectTransform textRect = logText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 10f);
            textRect.offsetMax = new Vector2(-12f, -10f);
            logText.fontSize = 16;
            logText.alignment = TextAnchor.UpperLeft;
            logText.color = new Color(0.95f, 0.94f, 0.88f);
            logText.horizontalOverflow = HorizontalWrapMode.Wrap;
            logText.verticalOverflow = VerticalWrapMode.Truncate;
            logText.raycastTarget = false;
        }
    }

    public static class SpanishCombatLogFormatter
    {
        public static string Format(CombatEvent combatEvent)
        {
            switch (combatEvent.Type)
            {
                case CombatEventType.Session:
                    if (combatEvent.Message.StartsWith("Sistema listo", StringComparison.OrdinalIgnoreCase))
                        return "Coloca 3 héroes y pulsa READY.";
                    if (combatEvent.Message.StartsWith("Comienza", StringComparison.OrdinalIgnoreCase))
                        return combatEvent.Message;
                    return string.Empty;
                case CombatEventType.Round:
                    return $"Ronda {combatEvent.Round}";
                case CombatEventType.Turn:
                    if (combatEvent.Message.StartsWith("Acción del jefe", StringComparison.OrdinalIgnoreCase))
                        return combatEvent.Message;
                    return combatEvent.Source is HeroCombatantState
                        ? $"Turno: {combatEvent.Source.DisplayName}"
                        : "Turno del jefe";
                case CombatEventType.BossIntent:
                    return combatEvent.Message;
                case CombatEventType.Roll:
                    return combatEvent.Message.StartsWith("Resultado aceptado", StringComparison.OrdinalIgnoreCase)
                        ? string.Empty
                        : FormatRoll(combatEvent);
                case CombatEventType.Damage:
                    if (combatEvent.Source == null || combatEvent.Target == null) return combatEvent.Message;
                    return combatEvent.Amount > 0
                        ? $"{combatEvent.Source.DisplayName} hace {combatEvent.Amount} de daño a {combatEvent.Target.DisplayName} ({combatEvent.Target.Health}/{combatEvent.Target.MaxHealth} PV)."
                        : $"{combatEvent.Target.DisplayName} no recibe daño.";
                case CombatEventType.Heal:
                    return combatEvent.Target == null
                        ? combatEvent.Message
                        : $"{combatEvent.Target.DisplayName} recupera {combatEvent.Amount} PV ({combatEvent.Target.Health}/{combatEvent.Target.MaxHealth}).";
                case CombatEventType.Shield:
                    return combatEvent.Target == null
                        ? combatEvent.Message
                        : $"{combatEvent.Target.DisplayName} obtiene {combatEvent.Amount} de escudo.";
                case CombatEventType.Ability:
                    return combatEvent.Message;
                case CombatEventType.Item:
                case CombatEventType.ItemReward:
                    return combatEvent.Message;
                case CombatEventType.SlotEffect:
                    return combatEvent.Message;
                case CombatEventType.Movement:
                    return combatEvent.Target != null
                        ? $"{combatEvent.Target.DisplayName} se movió."
                        : combatEvent.Message;
                case CombatEventType.PhaseChange:
                    return combatEvent.Message;
                case CombatEventType.State:
                    return combatEvent.Source is BossCombatantState
                           && combatEvent.Message.StartsWith("Cooldown", StringComparison.OrdinalIgnoreCase)
                        ? combatEvent.Message
                        : string.Empty;
                case CombatEventType.Death:
                case CombatEventType.Victory:
                case CombatEventType.Defeat:
                case CombatEventType.Warning:
                    return combatEvent.Message;
                default:
                    return string.Empty;
            }
        }

        private static string FormatRoll(CombatEvent combatEvent)
        {
            int separator = combatEvent.Message.LastIndexOf(" = ", StringComparison.Ordinal);
            if (separator < 0) return string.Empty;
            string result = combatEvent.Message.Substring(separator + 3).Trim().TrimEnd('.');
            string actor = combatEvent.Source != null ? combatEvent.Source.DisplayName : "La tirada";
            return $"{actor} obtuvo {result}.";
        }
    }
}
