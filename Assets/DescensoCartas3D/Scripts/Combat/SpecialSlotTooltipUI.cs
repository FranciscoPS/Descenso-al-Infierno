using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class SpecialSlotTooltipUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private Camera interactionCamera;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform panel;
        [SerializeField] private Text tooltipText;
        [SerializeField, Min(1f)] private float maxPickDistance = 2000f;

        private CombatController _boundController;
        private SlotEffectDefinition _visibleEffect;
        private bool _ownsPanel;
        private readonly RaycastHit[] _raycastHits = new RaycastHit[16];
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
            if (controller == null || !controller.HasActiveSlotEffect)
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

            BoardSlot slot = FindHoveredSlot(pointerPosition);
            if (slot == null || !controller.TryGetSlotEffect(slot, out SlotEffectDefinition effect))
            {
                Hide();
                return;
            }

            if (_visibleEffect != effect)
            {
                _visibleEffect = effect;
                tooltipText.text = $"<b>{effect.DisplayName}</b>\n{effect.Description}";
            }

            PositionPanel(pointerPosition);
            Show();
        }

        private void OnDestroy()
        {
            Unbind();
            if (_ownsPanel && panel != null) Destroy(panel.gameObject);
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

        private void RefreshAvailability()
        {
            bool active = controller != null && controller.HasActiveSlotEffect;
            if (!active) Hide();
            if (active) _refreshRequested = true;
            enabled = active;
        }

        private BoardSlot FindHoveredSlot(Vector2 pointerPosition)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return null;
            if (interactionCamera == null) interactionCamera = Camera.main;
            if (interactionCamera == null) return null;

            Ray ray = interactionCamera.ScreenPointToRay(pointerPosition);
            PhysicsQuerySync.BeforeQuery();
            int hitCount = Physics.RaycastNonAlloc(
                ray,
                _raycastHits,
                maxPickDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            BoardSlot closestSlot = null;
            float closestDistance = float.PositiveInfinity;
            bool foundInteractiveHit = false;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _raycastHits[i];
                Card3D card = hit.collider.GetComponentInParent<Card3D>();
                BoardSlot slot = card != null ? card.Slot : hit.collider.GetComponentInParent<BoardSlot>();
                if (card == null && slot == null || hit.distance >= closestDistance) continue;
                closestDistance = hit.distance;
                closestSlot = slot;
                foundInteractiveHit = true;
            }

            return foundInteractiveHit ? closestSlot : null;
        }

        private void EnsureView()
        {
            if (canvas == null && panel != null) canvas = panel.GetComponentInParent<Canvas>();
            if (canvas == null) canvas = CombatUIFactory.FindOrCreateCanvas();
            if (panel != null && tooltipText != null) return;

            if (panel == null)
            {
                Transform existing = canvas.transform.Find("SpecialSlotTooltip");
                if (existing != null) panel = existing as RectTransform;
            }

            if (panel == null)
            {
                var panelObject = new GameObject("SpecialSlotTooltip", typeof(RectTransform), typeof(Image));
                panelObject.transform.SetParent(canvas.transform, false);
                panel = (RectTransform)panelObject.transform;
                _ownsPanel = true;
            }

            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0f, 1f);
            panel.sizeDelta = new Vector2(330f, 78f);
            Image background = panel.GetComponent<Image>();
            if (background == null) background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.025f, 0.025f, 0.04f, 0.92f);
            background.raycastTarget = false;

            if (tooltipText == null) tooltipText = panel.GetComponentInChildren<Text>(true);
            if (tooltipText == null) tooltipText = CombatUIFactory.CreateText("Description", panel, string.Empty);

            RectTransform textRect = tooltipText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 9f);
            textRect.offsetMax = new Vector2(-12f, -9f);
            tooltipText.fontSize = 14;
            tooltipText.alignment = TextAnchor.UpperLeft;
            tooltipText.supportRichText = true;
            tooltipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            tooltipText.verticalOverflow = VerticalWrapMode.Truncate;
            tooltipText.raycastTarget = false;
        }

        private void PositionPanel(Vector2 pointerPosition)
        {
            RectTransform canvasRect = (RectTransform)canvas.transform;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 screenPoint = pointerPosition + new Vector2(18f, -18f);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, canvasCamera, out Vector2 localPoint))
                return;

            float width = panel.sizeDelta.x;
            float height = panel.sizeDelta.y;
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
            if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
        }
    }
}
