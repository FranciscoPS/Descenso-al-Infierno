using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Tooltip of the marks under the status plates and of their shield and recharge chips (DAI-44): name, value right now,
    /// what it does and when it is spent. The panel and every text are the prefab Resources/UI/TooltipMarca
    /// (<see cref="StatusMarkTooltipView"/>); the code only finds the mark under the pointer and writes its value.
    /// It works when the pointer moves, when the combat changes or when the plate behind the open panel does. It runs before
    /// the card and slot tooltips, which step aside while a mark is explained (<see cref="CombatController.IsExplainingMark"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    public sealed class StatusMarkTooltipUI : MonoBehaviour
    {
        public const string PrefabName = "TooltipMarca";
        private const string ValuePlaceholder = "{valor}";
        private const float ScreenMargin = 6f;

        private static readonly Vector3[] Corners = new Vector3[4];

        [SerializeField] private CombatController controller;
        [SerializeField] private Camera interactionCamera;
        [SerializeField] private Canvas canvas;
        [Tooltip("Vista del tooltip. Vacío = se usa la instancia del canvas CombatUI o se instancia Resources/UI/TooltipMarca.")]
        [SerializeField] private StatusMarkTooltipView view;

        private readonly List<ShownStatusMark> _candidates = new List<ShownStatusMark>(16);
        private RectTransform _panel;
        private Text _text;
        private float _textMargin;
        private CombatController _boundController;
        private ShownStatusMark _explained;
        private int _explainedVersion;
        private Vector2 _lastPointerPosition;
        private bool _pointerInitialized;
        private bool _refreshRequested = true;

        /// <summary>A mark is being explained right now.</summary>
        public bool IsShowing => _panel != null && _panel.gameObject.activeSelf;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (interactionCamera == null) interactionCamera = Camera.main;
            EnsureView();
            Bind();
            RefreshAvailability();
            Hide();
        }

        private void Update()
        {
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.MarkTooltip);
            if (_panel == null || controller == null || controller.Session == null)
            {
                RefreshAvailability();
                return;
            }

            Vector2 pointerPosition = Input.mousePosition;
            bool pointerMoved = !_pointerInitialized
                                || (pointerPosition - _lastPointerPosition).sqrMagnitude > 0.01f;
            if (!pointerMoved && !_refreshRequested && !IsExplanationStale()) return;

            _pointerInitialized = true;
            _lastPointerPosition = pointerPosition;
            _refreshRequested = false;

            // Nothing to explain under the HUD, nor while a card is carried: its plate travels with it under the pointer.
            bool free = !Input.GetMouseButton(0)
                        && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
            if (free) ExplainAt(pointerPosition);
            else Hide();
        }

        private void OnDisable()
        {
            Hide();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Configure(CombatController combatController)
        {
            controller = combatController;
            if (!Application.isPlaying) return;
            EnsureView();
            Bind();
            RefreshAvailability();
        }

        /// <summary>
        /// Explains the mark or chip under a screen point, or hides the panel when there is none. The pointer uses it on every
        /// move; the evidence captures call it with the place of each mark, as there is no pointer in batch.
        /// </summary>
        internal bool ExplainAt(Vector2 pointerPosition)
        {
            if (interactionCamera == null) interactionCamera = Camera.main;
            if (_panel == null || interactionCamera == null || controller == null || controller.Session == null
                || !TryFindMark(pointerPosition, out ShownStatusMark found)
                || !view.TryGetText(found.Mark.Kind, out StatusMarkText text))
            {
                Hide();
                return false;
            }

            bool opening = !IsShowing;
            // Opened before writing: the text only measures itself well inside an active canvas.
            if (opening) _panel.gameObject.SetActive(true);
            if (opening || !_explained.Mark.Matches(found.Mark)) Write(text, found.Mark);
            _explained = found;
            _explainedVersion = found.Plate.MarksVersion;
            PositionPanel(found.Rect, pointerPosition);
            return true;
        }

        internal void Hide()
        {
            if (IsShowing) _panel.gameObject.SetActive(false);
        }

        /// <summary>The panel's text: name and value in the mark's colour, what it does and, dimmer, when it is spent.</summary>
        internal static string Compose(StatusMarkText text, StatusMark mark, Color spentColor)
        {
            string title = mark.Value.Length > 0 ? $"{text.nombre} {mark.Value}" : text.nombre;
            string panel = $"<color=#{ColorUtility.ToHtmlStringRGB(text.color)}><b>{title}</b></color>";
            if (!string.IsNullOrWhiteSpace(text.queHace))
                panel += "\n" + text.queHace.Replace(ValuePlaceholder, mark.Amount);
            if (!string.IsNullOrWhiteSpace(text.cuandoSeGasta))
                panel += $"\n<color=#{ColorUtility.ToHtmlStringRGB(spentColor)}>{text.cuandoSeGasta.Replace(ValuePlaceholder, mark.Amount)}</color>";
            return panel;
        }

        /// <summary>
        /// Top-left corner of the panel, in the space of <paramref name="area"/>: beside the pointer and below the mark, or
        /// above it when there is no room below. It never covers the mark and never leaves the screen; sideways it can slide
        /// under the pointer, because it is always above or below.
        /// </summary>
        internal static Vector2 PlacePanel(Rect area, Rect mark, Vector2 pointer, Vector2 size, Vector2 offset, float gap)
        {
            float left = area.xMin + ScreenMargin;
            float x = Mathf.Max(left, Mathf.Min(pointer.x + offset.x, area.xMax - size.x - ScreenMargin));
            float top = Mathf.Min(mark.yMin - gap, pointer.y + offset.y);
            if (top - size.y < area.yMin + ScreenMargin)
                top = Mathf.Max(mark.yMax + gap, pointer.y - offset.y) + size.y;
            return new Vector2(x, Mathf.Min(top, area.yMax - ScreenMargin));
        }

        private void Bind()
        {
            if (_boundController == controller) return;
            Unbind();
            if (controller == null) return;
            _boundController = controller;
            _boundController.ViewStateChanged += OnViewStateChanged;
        }

        private void Unbind()
        {
            if (_boundController != null) _boundController.ViewStateChanged -= OnViewStateChanged;
            _boundController = null;
        }

        private void OnViewStateChanged()
        {
            _refreshRequested = true;
            RefreshAvailability();
        }

        /// <summary>There are no marks before the combat starts: until then this component sleeps.</summary>
        private void RefreshAvailability()
        {
            bool active = _panel != null && controller != null && controller.Session != null;
            if (!active) Hide();
            enabled = active;
        }

        /// <summary>The plate behind the open panel changed a mark (a beat let go of it) or is no longer drawn.</summary>
        private bool IsExplanationStale()
            => IsShowing
               && (_explained.Plate == null
                   || _explained.Plate.MarksVersion != _explainedVersion
                   || !_explained.Plate.IsPlateVisible);

        private bool TryFindMark(Vector2 pointerPosition, out ShownStatusMark found)
        {
            found = default;
            _candidates.Clear();
            CombatSession session = controller.Session;
            for (int i = 0; i < session.Heroes.Count; i++) AddMarksOf(session.Heroes[i]);
            AddMarksOf(session.Boss);

            // Two plates can cross on screen: the nearer one is the one on top.
            float nearest = float.PositiveInfinity;
            Vector3 eye = interactionCamera.transform.position;
            for (int i = 0; i < _candidates.Count; i++)
            {
                RectTransform rect = _candidates[i].Rect;
                float distance = (rect.position - eye).sqrMagnitude;
                if (distance >= nearest || !IsPointerOn(rect, pointerPosition)) continue;
                nearest = distance;
                found = _candidates[i];
            }
            return nearest < float.PositiveInfinity;
        }

        private void AddMarksOf(CombatantState combatant)
        {
            CombatCardStatusUI plate = combatant != null ? controller.GetStatusView(combatant) : null;
            if (plate != null) plate.AddShownMarks(_candidates);
        }

        private bool IsPointerOn(RectTransform rect, Vector2 pointerPosition)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, pointerPosition, interactionCamera, out Vector2 point))
                return false;
            Rect area = rect.rect;
            float margin = view.margenDelPuntero;
            return point.x >= area.xMin - margin && point.x <= area.xMax + margin
                   && point.y >= area.yMin - margin && point.y <= area.yMax + margin;
        }

        private void Write(StatusMarkText text, StatusMark mark)
        {
            _text.text = Compose(text, mark, view.colorCuandoSeGasta);
            // The width is the prefab's; the height follows the text, so a longer one typed in the Inspector still fits.
            _panel.sizeDelta = new Vector2(_panel.sizeDelta.x, _text.preferredHeight + _textMargin);
        }

        private void PositionPanel(RectTransform mark, Vector2 pointerPosition)
        {
            var canvasRect = (RectTransform)canvas.transform;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, pointerPosition, canvasCamera, out Vector2 pointer))
                return;

            // The mark lies on the table: its corners, as the camera sees them, give the area to leave uncovered.
            Vector2 min = pointer;
            Vector2 max = pointer;
            mark.GetWorldCorners(Corners);
            for (int i = 0; i < Corners.Length; i++)
            {
                Vector2 onScreen = RectTransformUtility.WorldToScreenPoint(interactionCamera, Corners[i]);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, onScreen, canvasCamera, out Vector2 corner)) continue;
                min = Vector2.Min(min, corner);
                max = Vector2.Max(max, corner);
            }

            _panel.anchoredPosition = PlacePanel(
                canvasRect.rect,
                Rect.MinMaxRect(min.x, min.y, max.x, max.y),
                pointer,
                _panel.rect.size,
                view.pointerOffset,
                view.separacionDeLaMarca);
        }

        /// <summary>Find the authored tooltip (scene instance or Resources prefab). Nothing is built here.</summary>
        private void EnsureView()
        {
            if (_panel != null) return;
            if (canvas == null) canvas = CombatUIFactory.FindOrCreateCanvas();
            if (view == null) view = CombatUIViews.Resolve<StatusMarkTooltipView>(canvas.transform, PrefabName);
            if (view == null || view.tooltipText == null) return;
            _panel = (RectTransform)view.transform;
            _text = view.tooltipText;
            _textMargin = Mathf.Max(0f, _panel.rect.height - _text.rectTransform.rect.height);
            Canvas own = _panel.GetComponentInParent<Canvas>();
            if (own != null) canvas = own.rootCanvas;
        }
    }
}
