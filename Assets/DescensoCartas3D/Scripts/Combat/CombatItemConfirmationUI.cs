using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatItemConfirmationUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private CombatItemCardUI itemCard;
        [SerializeField] private Text actorText;
        [SerializeField] private Text itemNameText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private Text impactText;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;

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
            Refresh();
        }

        private void OnDisable()
        {
            Unbind();
            Hide();
        }

        public void Hide()
        {
            if (root != null) root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Configure(CombatController combatController)
        {
            Unbind();
            controller = combatController;
            EnsureView();
            if (Application.isPlaying && isActiveAndEnabled)
            {
                Bind();
                Refresh();
            }
        }

        private void Bind()
        {
            if (_boundController == controller) return;
            Unbind();
            _boundController = controller;
            if (_boundController != null) _boundController.ViewStateChanged += Refresh;
        }

        private void Unbind()
        {
            if (_boundController != null) _boundController.ViewStateChanged -= Refresh;
            _boundController = null;
        }

        private void Refresh()
        {
            CombatSession session = controller != null ? controller.Session : null;
            CombatItemKind? pending = session?.PendingItemConfirmation;
            bool visible = pending.HasValue && !session.IsTerminal;
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible) return;

            CombatItemKind kind = pending.Value;
            CombatItemDefinition definition = ResolveDefinition(kind);
            HeroCombatantState actor = session.CurrentHero;
            root.SetAsLastSibling();
            actorText.text = actor != null
                ? $"{actor.DisplayName} · {actor.Health}/{actor.MaxHealth} PV"
                : "HÉROE ACTIVO";
            itemNameText.text = definition.DisplayName.ToUpperInvariant();
            descriptionText.text = definition.Description;
            impactText.text = BuildImpactText(session, kind);
            itemCard.Bind(definition);
            itemCard.SetCardSize(new Vector2(190f, 264f));
            itemCard.SetHoverPresentation(0f, 1f);
            itemCard.SetInteraction(true, $"{session.GetItemUses(kind)} DISPONIBLE(S)");
            itemCard.SetSelected(true);
            itemCard.SetClickHandler(null);
            itemCard.SetHoverHandler(null);
            itemCard.SetRestSiblingIndex(0);
            itemCard.SetRestPose(Vector2.zero, 0f, 1f, true);
            confirmButton.interactable = true;
            cancelButton.interactable = true;
        }

        private void EnsureView()
        {
            if (root != null && panel != null && itemCard != null && confirmButton != null && cancelButton != null)
                return;

            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();
            Transform existing = canvas.transform.Find("CombatItemConfirmation");
            if (existing != null) root = existing as RectTransform;
            if (root == null) CreateView();
            root.gameObject.SetActive(false);
        }

        private void CreateView()
        {
            var rootObject = new GameObject(
                "CombatItemConfirmation",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(GraphicRaycaster),
                typeof(Image));
            rootObject.transform.SetParent(canvas.transform, false);
            root = (RectTransform)rootObject.transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            Canvas overlay = rootObject.GetComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = 180;
            Image dim = rootObject.GetComponent<Image>();
            dim.color = new Color(0.025f, 0.008f, 0.018f, 0.74f);
            dim.raycastTarget = true;

            panel = CreatePanel("Gate", root, Color.white);
            CombatUITheme.SkinPlate(panel.GetComponent<Image>(), PlateStyle.Dark, 1f);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(820f, 470f);
            panel.anchoredPosition = Vector2.zero;

            Image rule = CombatUITheme.AddDivider(panel, Vector2.zero, 420f, CombatUITheme.Gold, "TitleRule");
            rule.rectTransform.anchorMin = rule.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rule.rectTransform.anchoredPosition = new Vector2(0f, -60f);

            Text title = CreateText("Title", panel, "¿USAR ESTE OBJETO?", 25, FontStyle.Normal, TextAnchor.UpperCenter);
            SetTopRect(title.rectTransform, 18f, 54f, 24f);
            CombatUITheme.StyleText(title, TextRole.TitleGold);
            CombatUITheme.AddShadow(title, 2f, 0.9f);

            actorText = CreateText("Actor", panel, string.Empty, 15, FontStyle.Normal, TextAnchor.UpperCenter);
            SetTopRect(actorText.rectTransform, 66f, 92f, 24f);
            CombatUITheme.StyleText(actorText, TextRole.Caption);

            var cardSlotObject = new GameObject("Card", typeof(RectTransform));
            cardSlotObject.transform.SetParent(panel, false);
            RectTransform cardSlot = (RectTransform)cardSlotObject.transform;
            cardSlot.anchorMin = cardSlot.anchorMax = new Vector2(0f, 0.5f);
            cardSlot.pivot = new Vector2(0f, 0.5f);
            cardSlot.sizeDelta = new Vector2(210f, 292f);
            cardSlot.anchoredPosition = new Vector2(36f, -18f);
            itemCard = CombatItemCardUI.Create(cardSlot, "SelectedItem");

            RectTransform details = CreatePanel("Details", panel, Color.white);
            CombatUITheme.SkinPlate(details.GetComponent<Image>(), PlateStyle.Inset, 1f);
            details.anchorMin = Vector2.zero;
            details.anchorMax = Vector2.one;
            details.offsetMin = new Vector2(270f, 100f);
            details.offsetMax = new Vector2(-28f, -104f);

            itemNameText = CreateText("ItemName", details, string.Empty, 23, FontStyle.Normal, TextAnchor.UpperLeft);
            SetTopRect(itemNameText.rectTransform, 16f, 52f, 20f);
            CombatUITheme.StyleText(itemNameText, TextRole.TitleGold);

            descriptionText = CreateText("Description", details, string.Empty, 17, FontStyle.Normal, TextAnchor.UpperLeft);
            SetTopRect(descriptionText.rectTransform, 58f, 136f, 20f);
            CombatUITheme.StyleText(descriptionText, TextRole.Body);

            impactText = CreateText("Impact", details, string.Empty, 16, FontStyle.Normal, TextAnchor.UpperLeft);
            SetTopRect(impactText.rectTransform, 146f, 252f, 20f);
            CombatUITheme.StyleText(impactText, TextRole.BodyBold, CombatUITheme.Ice);

            confirmButton = CombatUIFactory.CreateButton("Confirm", panel, "USAR OBJETO");
            ConfigureButton(confirmButton, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(220f, 56f), new Vector2(-28f, 24f));
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(OnConfirm);

            cancelButton = CombatUIFactory.CreateButton("Cancel", panel, "CANCELAR");
            ConfigureButton(cancelButton, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(180f, 56f), new Vector2(-264f, 24f));
            CombatUITheme.StyleButton(cancelButton, ButtonStyle.Secondary);
            cancelButton.onClick.RemoveAllListeners();
            cancelButton.onClick.AddListener(OnCancel);
        }

        private void OnConfirm()
        {
            confirmButton.interactable = false;
            cancelButton.interactable = false;
            controller?.ConfirmItemUse();
        }

        private void OnCancel()
        {
            confirmButton.interactable = false;
            cancelButton.interactable = false;
            controller?.CancelItemUse();
        }

        private CombatItemDefinition ResolveDefinition(CombatItemKind kind)
        {
            IReadOnlyList<CombatItemDefinition> definitions = controller != null ? controller.ItemDefinitions : null;
            int count = definitions?.Count ?? 0;
            for (int i = 0; i < count; i++)
            {
                CombatItemDefinition definition = definitions[i];
                if (definition != null && definition.Kind == kind) return definition;
            }

            return CombatItemCardUI.GetDefaultDefinition(kind);
        }

        private static string BuildImpactText(CombatSession session, CombatItemKind kind)
        {
            DiceRoll roll = session.PendingRoll?.Roll;
            if (roll != null)
            {
                switch (kind)
                {
                    case CombatItemKind.Rewinder:
                        return $"Tirada pendiente: {session.PendingRoll.Purpose}\nSe reemplazará el total actual de {roll.Total} por una nueva tirada.";
                    case CombatItemKind.DarkSeal:
                        return BuildModifiedRollImpact(session, roll.Total * 2);
                    case CombatItemKind.LoadedDie:
                        int loadedTotal = Mathf.Max(0, Mathf.Max(roll.Minimum, roll.Subtotal + 4) * roll.Multiplier);
                        return BuildModifiedRollImpact(session, loadedTotal);
                    case CombatItemKind.StepBack:
                        int stepBackTotal = Mathf.Max(0, Mathf.Max(roll.Minimum, roll.Subtotal - 10) * roll.Multiplier);
                        return BuildModifiedRollImpact(session, stepBackTotal)
                            + "\nSi sobrevive, el usuario recuperará 10 PV después de resolver la tirada, incluso por encima de sus PV máximos.";
                }
            }

            switch (kind)
            {
                case CombatItemKind.LightFragment:
                    return "Elige un héroe tras confirmar. El objeto se consume al elegirlo, pero su protección permanece hasta detener un golpe letal, aunque cambie el turno o la ronda.";
                case CombatItemKind.LightBoots:
                    return "Después de confirmar, elige al héroe activo para darle un movimiento adicional antes de terminar su turno. No recupera la acción principal. El objeto se consume al elegirlo.";
                case CombatItemKind.GlassCannon:
                    return "Al confirmar se abrirá una nueva tirada de 10d10 antes de resolver el efecto.";
                default:
                    return "El efecto se aplicará inmediatamente y se consumirá un uso.";
            }
        }

        private static string BuildModifiedRollImpact(CombatSession session, int projectedTotal)
        {
            PendingRoll pending = session.PendingRoll;
            return $"Tirada pendiente: {pending.Purpose}\nEl resultado cambiará de {pending.Roll.Total} a {projectedTotal}.\n"
                + pending.BuildPreview(session, projectedTotal);
        }

        private static RectTransform CreatePanel(string objectName, Transform parent, Color color)
        {
            var panelObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            panelObject.transform.SetParent(parent, false);
            Image image = panelObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return (RectTransform)panelObject.transform;
        }

        private static Text CreateText(
            string objectName,
            Transform parent,
            string value,
            int fontSize,
            FontStyle style,
            TextAnchor alignment)
        {
            Text text = CombatUIFactory.CreateText(objectName, parent, value);
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void ConfigureButton(
            Button button,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 size,
            Vector2 position)
        {
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null) label.fontSize = 17;
        }

        private static void SetTopRect(RectTransform rect, float top, float bottom, float horizontal)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(horizontal, -bottom);
            rect.offsetMax = new Vector2(-horizontal, -top);
        }
    }
}
