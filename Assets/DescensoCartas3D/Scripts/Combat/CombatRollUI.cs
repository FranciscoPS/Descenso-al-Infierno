using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatRollUI : MonoBehaviour
    {
        [SerializeField] private CombatController controller;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private Text actorText;
        [SerializeField] private Text purposeText;
        [SerializeField] private Text diceText;
        [SerializeField] private RectTransform facesRoot;
        [SerializeField] private Text totalText;
        [SerializeField] private Text equationText;
        [SerializeField] private Text modifiersText;
        [SerializeField] private Text abilityText;
        [SerializeField] private RectTransform itemsRoot;
        [SerializeField] private Text itemsEmptyText;
        [SerializeField] private Button confirmButton;

        private CombatDiceStageUI _diceStage;
        private CombatDiceView _diceView;
        private PendingRoll _displayedRoll;
        private int _displayedRevision;
        private readonly List<Text> _faceTexts = new List<Text>();
        private readonly List<CombatItemCardUI> _itemCards = new List<CombatItemCardUI>();
        private readonly List<CombatItemKind> _rollItems = new List<CombatItemKind>();
        private CombatController _boundController;
        private bool _wasVisible;
        private bool _hasPhysicalPresentation;

        public bool IsPresentingDice => _displayedRoll != null && _hasPhysicalPresentation
                                         && _diceStage != null && !_diceStage.IsComplete;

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
            _wasVisible = false;
            if (root != null) root.gameObject.SetActive(false);
            if (_diceStage != null) _diceStage.Hide();
        }

        private void OnDestroy()
        {
            Unbind();
            if (_diceStage != null)
            {
                _diceStage.PresentationChanged -= OnPresentationChanged;
                _diceStage.Clear();
            }
            if (_diceStage != null) Destroy(_diceStage.gameObject);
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
            if (!isActiveAndEnabled) return;
            CombatSession session = controller != null ? controller.Session : null;
            PendingRoll pending = session != null ? session.PendingRoll : null;
            bool visible = session != null
                           && session.Phase == CombatPhase.RollDecision
                           && pending != null;

            if (!visible)
            {
                if (root != null) root.gameObject.SetActive(false);
                if (_diceStage != null) _diceStage.Hide();
                if (_displayedRoll != null)
                {
                    _diceStage?.Clear();
                    _displayedRoll = null;
                    _hasPhysicalPresentation = false;
                }
                _wasVisible = false;
                return;
            }

            EnsureDiceView();
            if (_displayedRoll != pending || _displayedRevision != pending.Roll.Revision)
            {
                _displayedRoll = pending;
                _displayedRevision = pending.Roll.Revision;
                StartPhysicalThrow(session, pending);
            }

            // Opening shutters, physical throw, glow and exit complete before the result gate.
            bool resultReady = pending.Roll.IsResolved && (!_hasPhysicalPresentation || _diceStage.IsComplete);
            if (root != null && root.gameObject.activeSelf != resultReady) root.gameObject.SetActive(resultReady);
            if (!resultReady)
            {
                bool enteringStage = !_diceStage.gameObject.activeSelf;
                _diceStage.RefreshPresentation();
                _diceStage.Show();
                confirmButton.interactable = false;
                if (enteringStage && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                _wasVisible = false;
                return;
            }
            _diceStage.Hide();

            actorText.text = pending.Actor != null
                ? $"{pending.Actor.DisplayName} · {pending.Actor.Health}/{pending.Actor.MaxHealth} PV"
                : "TIRADA";
            purposeText.text = pending.Purpose.ToUpperInvariant();
            diceText.text = pending.Roll.Spec.Notation.ToUpperInvariant();
            totalText.text = pending.Roll.Total.ToString();
            RefreshFaces(pending.Roll);
            RefreshBreakdown(pending);
            RefreshAbility(session, pending);
            RefreshItems(session);
            confirmButton.interactable = !session.PendingItemConfirmation.HasValue;

            Text confirmLabel = confirmButton.GetComponentInChildren<Text>(true);
            if (confirmLabel != null) confirmLabel.text = $"ACEPTAR RESULTADO  ·  {pending.Roll.Total}";

            if (!_wasVisible && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(confirmButton.gameObject);
            _wasVisible = true;
        }

        private void EnsureDiceView()
        {
            if (_diceView != null) return;
            if (canvas == null && root.parent != null) canvas = root.parent.GetComponentInParent<Canvas>();
            if (canvas == null) canvas = CombatUIFactory.FindOrCreateCanvas();
            _diceStage = CombatDiceStageUI.Create(canvas, OnRetry);
            _diceView = _diceStage.DiceView;
            _diceStage.PresentationChanged += OnPresentationChanged;
        }

        private void OnPresentationChanged()
        {
            Refresh();
            controller?.RefreshPresentationState();
        }

        private void RefreshFaces(DiceRoll roll)
        {
            IReadOnlyList<int> faces = roll.Faces;
            EnsureFaceCount(faces.Count);
            int columns = faces.Count > 6 ? Mathf.CeilToInt(faces.Count * 0.5f) : faces.Count;
            float width = faces.Count > 8 ? 46f : faces.Count > 5 ? 54f : 66f;
            float height = faces.Count > 8 ? 54f : faces.Count > 5 ? 64f : 76f;
            float spacing = width + 10f;
            int rows = faces.Count > 6 ? 2 : 1;
            for (int i = 0; i < _faceTexts.Count; i++)
            {
                bool active = i < faces.Count;
                _faceTexts[i].transform.parent.gameObject.SetActive(active);
                if (!active) continue;
                int row = rows == 1 ? 0 : i / columns;
                int rowStart = row * columns;
                int rowCount = Mathf.Min(columns, faces.Count - rowStart);
                RectTransform faceRect = (RectTransform)_faceTexts[i].transform.parent;
                faceRect.sizeDelta = new Vector2(width, height);
                faceRect.anchoredPosition = new Vector2(
                    (i - rowStart - (rowCount - 1) * 0.5f) * spacing,
                    rows == 1 ? 0f : 34f - row * 68f);
                _faceTexts[i].fontSize = faces.Count > 8 ? 24 : 30;
                _faceTexts[i].text = faces[i].ToString();
            }
        }

        private void EnsureFaceCount(int count)
        {
            while (_faceTexts.Count < count)
            {
                RectTransform faceRect = CreatePanel($"Face_{_faceTexts.Count}", facesRoot,
                    new Color(0.72f, 0.23f, 0.16f, 1f));
                faceRect.anchorMin = faceRect.anchorMax = new Vector2(0.5f, 0.5f);
                faceRect.GetComponent<Image>().raycastTarget = false;
                Text value = CreateText("Value", faceRect, string.Empty, 30, FontStyle.Bold, TextAnchor.MiddleCenter);
                value.rectTransform.anchorMin = Vector2.zero;
                value.rectTransform.anchorMax = Vector2.one;
                value.rectTransform.offsetMin = value.rectTransform.offsetMax = Vector2.zero;
                _faceTexts.Add(value);
            }
        }

        private void StartPhysicalThrow(CombatSession session, PendingRoll pending)
        {
            if (pending.Roll.IsResolved) return;
            _hasPhysicalPresentation = true;
            Color color = CombatColorPalette.Utility;
            Card3D card = controller.CurrentHeroCard;
            Material material = card != null ? card.GetComponent<Renderer>()?.sharedMaterial : null;
            if (material != null && material.HasProperty("_Color")) color = material.GetColor("_Color");
            int revision = pending.Roll.Revision;
            _diceStage.Begin(pending.Actor?.DisplayName ?? "TIRADA", pending.Purpose, pending.Roll, color,
                faces => session.CompletePhysicalRoll(pending, revision, faces));
        }

        private void RefreshBreakdown(PendingRoll pending)
        {
            DiceRoll roll = pending.Roll;
            var equation = new StringBuilder();
            equation.Append("Caras superiores  ");
            for (int i = 0; i < roll.Faces.Count; i++)
            {
                if (i > 0) equation.Append(" + ");
                equation.Append(roll.Faces[i]);
            }
            equation.Append("\nDados  ").Append(FormatSigned(roll.FaceTotal, false));
            if (roll.Spec.Bonus != 0)
                equation.Append("\nBono base  ").Append(FormatSigned(roll.Spec.Bonus, true));
            equation.Append("\nSubtotal base  ").Append(FormatSigned(roll.BaseTotal, false));
            equation.Append("\nBono aditivo  ").Append(FormatSigned(roll.ModifierTotal, true));
            equationText.text = equation.ToString();

            var modifiers = new StringBuilder();
            IReadOnlyList<RollModifier> activeModifiers = roll.Modifiers;
            if (activeModifiers.Count == 0)
            {
                modifiers.Append("Sin modificadores aplicados");
            }
            else
            {
                for (int i = 0; i < activeModifiers.Count; i++)
                {
                    if (i > 0) modifiers.Append('\n');
                    RollModifier modifier = activeModifiers[i];
                    modifiers.Append(string.IsNullOrWhiteSpace(modifier.Label) ? "Modificador" : modifier.Label);
                    modifiers.Append("  ").Append(FormatSigned(modifier.Value, true));
                }
            }

            if (roll.Minimum > 0)
            {
                modifiers.Append('\n');
                if (!string.IsNullOrWhiteSpace(roll.MinimumLabel))
                    modifiers.Append(roll.MinimumLabel).Append(" · ");
                modifiers.Append("Mínimo  ").Append(roll.Minimum);
            }
            if (roll.Multiplier > 1)
            {
                IReadOnlyList<string> multiplierLabels = roll.MultiplierLabels;
                if (multiplierLabels.Count > 0)
                {
                    for (int i = 0; i < multiplierLabels.Count; i++)
                        modifiers.Append('\n').Append(multiplierLabels[i]);
                    modifiers.Append("\nMultiplicador total  ×").Append(roll.Multiplier);
                }
                else
                {
                    modifiers.Append("\nMultiplicador final  ×").Append(roll.Multiplier);
                }
            }
            if (pending.HealAfterResolution > 0)
                modifiers.Append("\nAl aceptar  +").Append(pending.HealAfterResolution).Append(" PV");
            modifiers.Append("\n\nSubtotal  ").Append(roll.Subtotal);
            if (roll.AdjustedSubtotal != roll.Subtotal)
                modifiers.Append("  →  ").Append(roll.AdjustedSubtotal);
            modifiers.Append("\nTOTAL  ").Append(roll.Total);
            modifiersText.text = modifiers.ToString();
        }

        private void RefreshAbility(CombatSession session, PendingRoll pending)
        {
            string preview = pending.BuildPreview(session);
            if (pending.Ability != null)
            {
                abilityText.text = $"EFECTO AL ACEPTAR\n{preview}\n\nHABILIDAD ACTIVA · {pending.Ability.DisplayName} · cooldown {pending.Ability.Cooldown}";
                return;
            }

            abilityText.text = $"EFECTO AL ACEPTAR\n{preview}\n\nHABILIDADES DE TIRADA · No hay una reacción disponible.";
        }

        private void RefreshItems(CombatSession session)
        {
            IReadOnlyList<CombatItemKind> items = session.Items;
            _rollItems.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                CombatItemDefinition definition = ResolveDefinition(items[i]);
                if (definition != null && definition.InfluencesPendingRoll) _rollItems.Add(items[i]);
            }

            int visibleCount = _rollItems.Count;
            itemsEmptyText.gameObject.SetActive(visibleCount == 0);
            if (visibleCount == 0) itemsEmptyText.text = "No hay objetos que modifiquen esta tirada.";

            for (int i = 0; i < visibleCount; i++)
            {
                CombatItemCardUI card = AcquireItemCard(i);
                CombatItemKind kind = _rollItems[i];
                bool canUse = session.CanUseItem(kind, out string reason);
                card.Bind(ResolveDefinition(kind));
                canUse &= !IsPresentingDice;
                card.SetInteraction(canUse, canUse ? "APLICAR A LA TIRADA" : FormatUnavailable(reason));
                card.SetSelected(false);
                card.SetClickHandler(OnItemClicked);
                card.SetHoverHandler(null);
                card.SetCardSize(new Vector2(126f, 174f));
                card.SetHoverPresentation(28f, 1.1f);
                card.SetRestSiblingIndex(i);
                card.SetRestPose(CalculateItemPosition(i, visibleCount), 0f, 1f, false);
            }

            for (int i = visibleCount; i < _itemCards.Count; i++)
            {
                _itemCards[i].SetClickHandler(null);
                if (_itemCards[i].gameObject.activeSelf) _itemCards[i].gameObject.SetActive(false);
            }
        }

        private CombatItemCardUI AcquireItemCard(int index)
        {
            while (_itemCards.Count <= index)
            {
                CombatItemCardUI card = CombatItemCardUI.Create(itemsRoot, $"RollItem_{_itemCards.Count}");
                card.gameObject.SetActive(false);
                _itemCards.Add(card);
            }

            CombatItemCardUI result = _itemCards[index];
            if (!result.gameObject.activeSelf) result.gameObject.SetActive(true);
            return result;
        }

        private static Vector2 CalculateItemPosition(int index, int count)
        {
            float spacing = count <= 1 ? 0f : Mathf.Min(138f, 980f / (count - 1));
            return new Vector2((index - (count - 1) * 0.5f) * spacing, 0f);
        }

        private void EnsureView()
        {
            if (root != null && panel != null && confirmButton != null) return;
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();

            if (root == null)
            {
                Transform existing = canvas.transform.Find("CombatRollGate");
                if (existing != null) root = existing as RectTransform;
            }

            if (root == null) CreateView();
            root.gameObject.SetActive(false);
        }

        private void CreateView()
        {
            var rootObject = new GameObject("CombatRollGate", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            rootObject.transform.SetParent(canvas.transform, false);
            root = (RectTransform)rootObject.transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            Canvas overlay = rootObject.GetComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = 160;
            Image dim = rootObject.GetComponent<Image>();
            dim.color = new Color(0.008f, 0.008f, 0.016f, 0.62f);
            dim.raycastTarget = true;

            panel = CreatePanel("Gate", root, new Color(0.035f, 0.032f, 0.05f, 1f));
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(1180f, 800f);
            panel.anchoredPosition = Vector2.zero;

            RectTransform accent = CreatePanel("TopAccent", panel, new Color(0.72f, 0.23f, 0.16f, 1f));
            accent.anchorMin = new Vector2(0f, 1f);
            accent.anchorMax = Vector2.one;
            accent.pivot = new Vector2(0.5f, 1f);
            accent.offsetMin = new Vector2(0f, -7f);
            accent.offsetMax = Vector2.zero;

            actorText = CreateText("Actor", panel, string.Empty, 14, FontStyle.Bold, TextAnchor.UpperCenter);
            SetTopRect(actorText.rectTransform, 18f, 44f, 24f);
            actorText.color = new Color(0.82f, 0.78f, 0.72f, 1f);

            purposeText = CreateText("Purpose", panel, string.Empty, 28, FontStyle.Bold, TextAnchor.UpperCenter);
            SetTopRect(purposeText.rectTransform, 44f, 86f, 24f);

            RectTransform rollPanel = CreatePanel("Roll", panel, new Color(0.065f, 0.058f, 0.083f, 1f));
            rollPanel.anchorMin = rollPanel.anchorMax = new Vector2(0f, 1f);
            rollPanel.pivot = new Vector2(0f, 1f);
            rollPanel.sizeDelta = new Vector2(480f, 365f);
            rollPanel.anchoredPosition = new Vector2(28f, -100f);

            Text rollTitle = CreateText("Title", rollPanel, "RESULTADO DE LOS DADOS", 13, FontStyle.Bold, TextAnchor.UpperCenter);
            SetTopRect(rollTitle.rectTransform, 16f, 42f, 18f);
            rollTitle.color = new Color(0.9f, 0.7f, 0.45f, 1f);

            diceText = CreateText("Notation", rollPanel, string.Empty, 22, FontStyle.Bold, TextAnchor.UpperCenter);
            SetTopRect(diceText.rectTransform, 48f, 82f, 18f);

            var facesObject = new GameObject("Faces", typeof(RectTransform));
            facesObject.transform.SetParent(rollPanel, false);
            facesRoot = (RectTransform)facesObject.transform;
            facesRoot.anchorMin = facesRoot.anchorMax = new Vector2(0.5f, 0.5f);
            facesRoot.pivot = new Vector2(0.5f, 0.5f);
            facesRoot.sizeDelta = new Vector2(440f, 150f);
            facesRoot.anchoredPosition = new Vector2(0f, 10f);

            Text totalLabel = CreateText("TotalLabel", rollPanel, "TOTAL", 13, FontStyle.Bold, TextAnchor.LowerCenter);
            SetBottomRect(totalLabel.rectTransform, 84f, 116f, 18f);
            totalLabel.color = new Color(0.9f, 0.7f, 0.45f, 1f);

            totalText = CreateText("Total", rollPanel, string.Empty, 54, FontStyle.Bold, TextAnchor.LowerCenter);
            SetBottomRect(totalText.rectTransform, 10f, 86f, 18f);

            RectTransform breakdownPanel = CreatePanel("Breakdown", panel, new Color(0.052f, 0.048f, 0.069f, 1f));
            breakdownPanel.anchorMin = breakdownPanel.anchorMax = new Vector2(1f, 1f);
            breakdownPanel.pivot = new Vector2(1f, 1f);
            breakdownPanel.sizeDelta = new Vector2(616f, 365f);
            breakdownPanel.anchoredPosition = new Vector2(-28f, -100f);

            Text breakdownTitle = CreateText("Title", breakdownPanel, "DESGLOSE Y MODIFICADORES", 13, FontStyle.Bold, TextAnchor.UpperLeft);
            SetTopRect(breakdownTitle.rectTransform, 15f, 43f, 18f);
            breakdownTitle.color = new Color(0.9f, 0.7f, 0.45f, 1f);

            equationText = CreateText("Equation", breakdownPanel, string.Empty, 16, FontStyle.Normal, TextAnchor.UpperLeft);
            SetRect(equationText.rectTransform, new Vector2(0f, 0.5f), Vector2.one, new Vector2(18f, 0f), new Vector2(-316f, -48f));

            modifiersText = CreateText("Modifiers", breakdownPanel, string.Empty, 15, FontStyle.Normal, TextAnchor.UpperLeft);
            SetRect(modifiersText.rectTransform, new Vector2(0.5f, 0.5f), Vector2.one, new Vector2(8f, 0f), new Vector2(-18f, -48f));

            RectTransform abilityPanel = CreatePanel("Ability", breakdownPanel, new Color(0.11f, 0.08f, 0.15f, 1f));
            abilityPanel.anchorMin = Vector2.zero;
            abilityPanel.anchorMax = new Vector2(1f, 0.5f);
            abilityPanel.offsetMin = new Vector2(14f, 14f);
            abilityPanel.offsetMax = new Vector2(-14f, -8f);
            abilityText = CreateText("Text", abilityPanel, string.Empty, 13, FontStyle.Normal, TextAnchor.UpperLeft);
            abilityText.rectTransform.anchorMin = Vector2.zero;
            abilityText.rectTransform.anchorMax = Vector2.one;
            abilityText.rectTransform.offsetMin = new Vector2(14f, 12f);
            abilityText.rectTransform.offsetMax = new Vector2(-14f, -12f);

            RectTransform itemPanel = CreatePanel("Items", panel, new Color(0.045f, 0.041f, 0.061f, 1f));
            itemPanel.anchorMin = itemPanel.anchorMax = new Vector2(0.5f, 0f);
            itemPanel.pivot = new Vector2(0.5f, 0f);
            itemPanel.sizeDelta = new Vector2(1124f, 260f);
            itemPanel.anchoredPosition = new Vector2(0f, 82f);

            Text itemsTitle = CreateText("Title", itemPanel, "OBJETOS DISPONIBLES · CLIC PARA APLICAR", 13, FontStyle.Bold, TextAnchor.UpperCenter);
            SetTopRect(itemsTitle.rectTransform, 10f, 36f, 18f);
            itemsTitle.color = new Color(0.9f, 0.7f, 0.45f, 1f);

            var itemsObject = new GameObject("Cards", typeof(RectTransform));
            itemsObject.transform.SetParent(itemPanel, false);
            itemsRoot = (RectTransform)itemsObject.transform;
            itemsRoot.anchorMin = itemsRoot.anchorMax = new Vector2(0.5f, 0.5f);
            itemsRoot.pivot = new Vector2(0.5f, 0.5f);
            itemsRoot.sizeDelta = new Vector2(1080f, 194f);
            itemsRoot.anchoredPosition = new Vector2(0f, -17f);

            itemsEmptyText = CreateText("Empty", itemPanel, "No quedan objetos en la mano.", 15, FontStyle.Normal, TextAnchor.MiddleCenter);
            itemsEmptyText.rectTransform.anchorMin = Vector2.zero;
            itemsEmptyText.rectTransform.anchorMax = Vector2.one;
            itemsEmptyText.rectTransform.offsetMin = new Vector2(18f, 18f);
            itemsEmptyText.rectTransform.offsetMax = new Vector2(-18f, -42f);

            confirmButton = CombatUIFactory.CreateButton("Confirm", panel, string.Empty);
            RectTransform confirmRect = confirmButton.GetComponent<RectTransform>();
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(1f, 0f);
            confirmRect.pivot = new Vector2(1f, 0f);
            confirmRect.sizeDelta = new Vector2(286f, 56f);
            confirmRect.anchoredPosition = new Vector2(-28f, 16f);
            confirmButton.GetComponent<Image>().color = new Color(0.72f, 0.23f, 0.16f, 1f);
            Text confirmText = confirmButton.GetComponentInChildren<Text>(true);
            if (confirmText != null)
            {
                confirmText.fontSize = 17;
                confirmText.fontStyle = FontStyle.Bold;
            }
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(OnConfirm);

            Text hint = CreateText("Hint", panel, "Puedes modificar la tirada antes de aceptarla.", 13, FontStyle.Normal, TextAnchor.MiddleLeft);
            RectTransform hintRect = hint.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(0f, 0f);
            hintRect.pivot = new Vector2(0f, 0f);
            hintRect.sizeDelta = new Vector2(650f, 56f);
            hintRect.anchoredPosition = new Vector2(28f, 16f);
            hint.color = new Color(0.75f, 0.72f, 0.76f, 1f);
        }

        private void OnItemClicked(CombatItemCardUI card)
        {
            if (card != null) controller?.UseItem(card.Kind);
        }

        private void OnRetry()
        {
            if (_diceStage == null || !_diceStage.HasFailed) return;
            CombatSession session = controller != null ? controller.Session : null;
            if (session?.PendingRoll != null) StartPhysicalThrow(session, session.PendingRoll);
            Refresh();
        }

        private void OnConfirm()
        {
            if (!confirmButton.interactable || IsPresentingDice) return;
            confirmButton.interactable = false;
            controller?.ConfirmRoll();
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

        private static string FormatUnavailable(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return "NO DISPONIBLE";
            return reason.Length <= 38 ? reason.ToUpperInvariant() : "NO MODIFICA ESTA TIRADA";
        }

        private static string FormatSigned(int value, bool includePlus)
            => includePlus && value > 0 ? $"+{value}" : value.ToString();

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
            text.fontStyle = style;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void SetTopRect(RectTransform rect, float top, float bottom, float horizontal)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(horizontal, -bottom);
            rect.offsetMax = new Vector2(-horizontal, -top);
        }

        private static void SetBottomRect(RectTransform rect, float bottom, float top, float horizontal)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.offsetMin = new Vector2(horizontal, bottom);
            rect.offsetMax = new Vector2(-horizontal, top);
        }

        private static void SetRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
