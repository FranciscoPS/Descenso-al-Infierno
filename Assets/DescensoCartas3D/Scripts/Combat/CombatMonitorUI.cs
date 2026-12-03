using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The combat log in the corner. The panel is the prefab Resources/UI/RegistroCombate
    /// (<see cref="CombatMonitorView"/>): size, font and the number of lines are edited there.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatMonitorUI : MonoBehaviour
    {
        public const string PrefabName = "RegistroCombate";

        [SerializeField] private CombatController controller;
        [Tooltip("Vista del registro. Vacío = se usa la instancia del canvas CombatUI o se instancia Resources/UI/RegistroCombate.")]
        [SerializeField] private CombatMonitorView view;

        private Text logText;
        private int maxLines = 4;

        private readonly Queue<string> _lines = new Queue<string>();
        private readonly StringBuilder _builder = new StringBuilder(512);
        private CombatController _boundController;
        private string _lastLine;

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
        }

        private void Unbind()
        {
            if (_boundController != null) _boundController.EventRaised -= OnCombatEvent;
            _boundController = null;
        }

        private void OnCombatEvent(CombatEvent combatEvent)
        {
            Push(SpanishCombatLogFormatter.Format(combatEvent));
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

        /// <summary>Find the authored log panel (scene instance or Resources prefab). Nothing is built here.</summary>
        private void EnsureView()
        {
            if (logText != null) return;
            if (view == null)
                view = CombatUIViews.Resolve<CombatMonitorView>(CombatUIFactory.FindOrCreateCanvas().transform, PrefabName);
            if (view == null) return;
            logText = view.logText;
            maxLines = Mathf.Max(2, view.maxLines);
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
                        return string.Empty;
                    return combatEvent.Source is HeroCombatantState
                        ? $"Turno: {combatEvent.Source.DisplayName}"
                        : "Turno del jefe";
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
                case CombatEventType.Chain:
                    return combatEvent.Target != null
                        ? $"{combatEvent.Target.DisplayName} queda encadenado: no puede moverse."
                        : combatEvent.Message;
                case CombatEventType.PhaseChange:
                case CombatEventType.BossQuake:
                case CombatEventType.BossGavel:
                    return combatEvent.Message;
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
