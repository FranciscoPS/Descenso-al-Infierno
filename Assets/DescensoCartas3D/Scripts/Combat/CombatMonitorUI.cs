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
        [SerializeField, Min(5)] private int maxLines = 18;

        private readonly Queue<string> _lines = new Queue<string>();
        private readonly StringBuilder _builder = new StringBuilder(2048);
        private CombatController _boundController;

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
            if (_lines.Count == 0) Push("MONITOR DE COMBATE\nColoca exactamente 3 héroes y pulsa READY.");
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void OnValidate()
        {
            maxLines = Mathf.Max(5, maxLines);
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
            if (string.IsNullOrWhiteSpace(line)) return;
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

            Canvas canvas = FindCanvas();
            if (canvas == null)
            {
                var canvasObject = new GameObject("CombatUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvasObject.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            Transform existing = canvas.transform.Find("CombatMonitor");
            if (existing != null)
            {
                logText = existing.GetComponentInChildren<Text>(true);
                if (logText != null) return;
            }

            var panelObject = new GameObject("CombatMonitor", typeof(RectTransform), typeof(Image));
            panelObject.transform.SetParent(canvas.transform, false);
            var panelRect = (RectTransform)panelObject.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(24f, -96f);
            panelRect.sizeDelta = new Vector2(780f, 500f);
            var image = panelObject.GetComponent<Image>();
            image.color = new Color(0.025f, 0.025f, 0.04f, 0.84f);
            image.raycastTarget = false;

            var textObject = new GameObject("Log", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(panelObject.transform, false);
            var textRect = (RectTransform)textObject.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(18f, 16f);
            textRect.offsetMax = new Vector2(-18f, -16f);

            logText = textObject.GetComponent<Text>();
            logText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            logText.fontSize = 22;
            logText.alignment = TextAnchor.UpperLeft;
            logText.color = new Color(0.94f, 0.92f, 0.84f);
            logText.horizontalOverflow = HorizontalWrapMode.Wrap;
            logText.verticalOverflow = VerticalWrapMode.Truncate;
            logText.raycastTarget = false;
        }

        private static Canvas FindCanvas()
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i].renderMode == RenderMode.ScreenSpaceOverlay) return canvases[i];
            }
            return canvases.Length > 0 ? canvases[0] : null;
        }
    }

    public static class SpanishCombatLogFormatter
    {
        public static string Format(CombatEvent combatEvent)
        {
            switch (combatEvent.Type)
            {
                case CombatEventType.Round:
                    return $"--- {combatEvent.Message}";
                case CombatEventType.Prompt:
                    return $"> {combatEvent.Message}";
                case CombatEventType.Warning:
                    return $"! {combatEvent.Message}";
                case CombatEventType.Victory:
                case CombatEventType.Defeat:
                    return $"*** {combatEvent.Message}";
                default:
                    return combatEvent.Message;
            }
        }
    }
}
