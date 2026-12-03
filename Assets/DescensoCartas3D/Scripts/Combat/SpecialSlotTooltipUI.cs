using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Tooltip of a special board slot, and of one the Judge's gavel broke (DAI-28). The panel is the prefab Resources/UI/TooltipCasilla
    /// (<see cref="SpecialSlotTooltipView"/>): size, font, header colour and pointer offset are edited there.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpecialSlotTooltipUI : MonoBehaviour
    {
        public const string PrefabName = "TooltipCasilla";

        [SerializeField] private CombatController controller;
        [SerializeField] private Camera interactionCamera;
        [SerializeField] private Canvas canvas;
        [Tooltip("Vista del tooltip. Vacío = se usa la instancia del canvas CombatUI o se instancia Resources/UI/TooltipCasilla.")]
        [SerializeField] private SpecialSlotTooltipView view;
        [SerializeField, Min(1f)] private float maxPickDistance = 2000f;

        private RectTransform panel;
        private Text tooltipText;
        private string _headerHex = "C98CFF";
        private float _authoredHeight;
        private CombatController _boundController;
        private SlotEffectDefinition _visibleEffect;
        private bool _brokenVisible;
        private Vector2 _lastPointerPosition;
        private bool _pointerInitialized;
        private bool _refreshRequested = true;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (interactionCamera == null) interactionCamera = Camera.main;
            EnsureView();
            Bind();
            RefreshAvailability();
            Hide();
        }

        private void OnValidate()
        {
            maxPickDistance = Mathf.Max(1f, maxPickDistance);
        }

        private void Update()
        {
            RuntimePerformanceCounters.RecordUpdate(RuntimeUpdateKind.SlotTooltip);
            if (panel == null || tooltipText == null) return;
            if (!HasSomethingToExplain)
            {
                RefreshAvailability();
                return;
            }

            Vector2 pointerPosition = Input.mousePosition;
            bool pointerMoved = !_pointerInitialized
                                || (pointerPosition - _lastPointerPosition).sqrMagnitude > 0.01f;
            if (!pointerMoved && !_refreshRequested) return;

            _pointerInitialized = true;
            _lastPointerPosition = pointerPosition;
            _refreshRequested = false;
            ExplainAt(pointerPosition);
        }

        /// <summary>
        /// Opens the tooltip of the slot under this point of the screen, or hides it. True when there was something to explain.
        /// Update calls it with the pointer; the captures call it with the centre of a slot.
        /// </summary>
        internal bool ExplainAt(Vector2 pointerPosition)
        {
            if (panel == null || tooltipText == null || controller == null) return false;
            BoardSlot slot = FindHoveredSlot(pointerPosition);
            if (slot != null && slot.LooksBroken && ExplainsBroken)
            {
                if (!_brokenVisible)
                {
                    _brokenVisible = true;
                    _visibleEffect = null;
                    tooltipText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(view.brokenHeaderColor)}><b>{view.brokenTitle}</b></color>\n{view.brokenText}";
                    // Its text is shorter than any effect's: the panel closes around it, with the margins of the prefab.
                    float margins = panel.rect.height - tooltipText.rectTransform.rect.height;
                    panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, tooltipText.preferredHeight + margins + view.brokenBottomMargin);
                }

                PositionPanel(pointerPosition);
                Show();
                return true;
            }

            if (slot == null || !controller.TryGetSlotEffect(slot, out SlotEffectDefinition effect))
            {
                Hide();
                return false;
            }

            if (_visibleEffect != effect || _brokenVisible)
            {
                _visibleEffect = effect;
                _brokenVisible = false;
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _authoredHeight);
                tooltipText.text = $"<color=#{_headerHex}><b>{effect.DisplayName}</b></color>\n{effect.Describe(controller.BaseMultiplier)}";
            }

            PositionPanel(pointerPosition);
            Show();
            return true;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Configure(CombatController combatController)
        {
            if (_boundController != null && _boundController != combatController)
                _boundController.EventRaised -= OnCombatEvent;

            controller = combatController;
            if (!Application.isPlaying) return;
            EnsureView();
            Bind();
            RefreshAvailability();
        }

        private void Bind()
        {
            if (_boundController == controller || controller == null) return;
            Unbind();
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
            _refreshRequested = true;
            RefreshAvailability();
        }

        private bool HasSomethingToExplain => controller != null && (controller.HasActiveSlotEffect || controller.HasBrokenSlots);

        private bool ExplainsBroken
            => view != null && (!string.IsNullOrWhiteSpace(view.brokenTitle) || !string.IsNullOrWhiteSpace(view.brokenText));

        private void RefreshAvailability()
        {
            bool active = HasSomethingToExplain;
            if (!active) Hide();
            if (active) _refreshRequested = true;
            enabled = active;
        }

        private BoardSlot FindHoveredSlot(Vector2 pointerPosition)
        {
            // A mark of the plate over this slot has the word while the pointer is on it.
            if (controller.IsExplainingMark) return null;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return null;
            if (interactionCamera == null) interactionCamera = Camera.main;
            if (interactionCamera == null) return null;

            BoardPointerHitService.Query(
                interactionCamera,
                pointerPosition,
                maxPickDistance,
                Physics.DefaultRaycastLayers,
                out _,
                out BoardSlot slot);
            return slot;
        }

        /// <summary>Find the authored tooltip (scene instance or Resources prefab). Nothing is built here.</summary>
        private void EnsureView()
        {
            if (panel != null && tooltipText != null) return;
            if (canvas == null) canvas = CombatUIFactory.FindOrCreateCanvas();
            if (view == null) view = CombatUIViews.Resolve<SpecialSlotTooltipView>(canvas.transform, PrefabName);
            if (view == null) return;
            panel = (RectTransform)view.transform;
            tooltipText = view.tooltipText;
            _headerHex = ColorUtility.ToHtmlStringRGB(view.headerColor);
            _authoredHeight = panel.rect.height;
            Canvas own = panel.GetComponentInParent<Canvas>();
            if (own != null) canvas = own.rootCanvas;
        }

        private void PositionPanel(Vector2 pointerPosition)
        {
            RectTransform canvasRect = (RectTransform)canvas.transform;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 screenPoint = pointerPosition + (view != null ? view.pointerOffset : new Vector2(18f, -18f));
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, canvasCamera, out Vector2 localPoint))
                return;

            float width = panel.rect.width;
            float height = panel.rect.height;
            localPoint.x = Mathf.Clamp(localPoint.x, canvasRect.rect.xMin + 4f, canvasRect.rect.xMax - width - 4f);
            localPoint.y = Mathf.Clamp(localPoint.y, canvasRect.rect.yMin + height + 4f, canvasRect.rect.yMax - 4f);
            panel.anchoredPosition = localPoint;
        }

        private void Show()
        {
            if (panel != null && !panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
        }

        private void Hide()
        {
            _visibleEffect = null;
            _brokenVisible = false;
            if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
        }
    }
}
