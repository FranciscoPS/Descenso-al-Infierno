using System.Collections;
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
        [SerializeField] private CombatDiceVfx diceVfx;
        [SerializeField] private RectTransform rollSequenceRoot;
        [SerializeField] private RectTransform leftDoor;
        [SerializeField] private RectTransform rightDoor;
        [SerializeField] private Text rollSequenceText;
        [SerializeField, Min(0f)] private float closedDoorDuration = 0.14f;
        [SerializeField, Min(0.05f)] private float doorOpenDuration = 0.42f;
        [SerializeField, Min(0f)] private float resultRevealDelay = 0.14f;

        private readonly List<Text> _faceTexts = new List<Text>();
        private readonly List<CombatItemCardUI> _itemCards = new List<CombatItemCardUI>();
        private readonly List<CombatItemKind> _rollItems = new List<CombatItemKind>();
        private CombatController _boundController;
        private bool _wasVisible;
        private Image _dimBackground;
        private Coroutine _rollSequenceRoutine;
        private PendingRoll _sequenceRoll;
        private int _sequenceRevision = -1;
        private bool _resultReady;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            if (controller == null) controller = FindAnyObjectByType<CombatController>();
            ResolveDiceVfx();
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
            StopRollSequence(true);
            if (root != null) root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Unbind();
            StopRollSequence(false);
        }

        public void Configure(CombatController combatController)
        {
            Unbind();
            controller = combatController;
            ResolveDiceVfx();
            EnsureView();
            if (Application.isPlaying && isActiveAndEnabled)
            {
                Bind();
                Refresh();
            }
        }

        public void ConfigureDiceVfx(CombatDiceVfx presentation)
        {
            diceVfx = presentation;
        }

        private void OnValidate()
        {
            closedDoorDuration = Mathf.Max(0f, closedDoorDuration);
            doorOpenDuration = Mathf.Max(0.05f, doorOpenDuration);
            resultRevealDelay = Mathf.Max(0f, resultRevealDelay);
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
            EnsureView();
            CombatSession session = controller != null ? controller.Session : null;
            PendingRoll pending = session != null ? session.PendingRoll : null;
            bool visible = session != null
                           && session.Phase == CombatPhase.RollDecision
                           && pending != null;

            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible)
            {
                StopRollSequence(false);
                _wasVisible = false;
                return;
            }

            bool requiresSequence = !ReferenceEquals(pending, _sequenceRoll)
                                    || pending.Revision != _sequenceRevision;
            if (requiresSequence) BeginRollSequence(pending);

            actorText.text = pending.Actor != null
                ? $"{pending.Actor.DisplayName} · {pending.Actor.Health}/{pending.Actor.MaxHealth} PV"
                : "TIRADA";
            purposeText.text = pending.Purpose.ToUpperInvariant();
            diceText.text = pending.Roll.Spec.Notation.ToUpperInvariant();
            totalText.text = pending.Roll.Total.ToString();
            RefreshFaces(pending.Roll);
            RefreshBreakdown(pending);
            RefreshAbility(session, pending);
            RefreshItems(session, _resultReady);
            confirmButton.interactable = _resultReady;

            Text confirmLabel = confirmButton.GetComponentInChildren<Text>(true);
            if (confirmLabel != null) confirmLabel.text = $"ACEPTAR RESULTADO  ·  {pending.Roll.Total}";

            if (_resultReady && !_wasVisible && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(confirmButton.gameObject);
            _wasVisible = _resultReady;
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
                if (_faceTexts[i].transform.parent.gameObject.activeSelf != active)
                    _faceTexts[i].transform.parent.gameObject.SetActive(active);
                if (!active) continue;

                int row = rows == 1 ? 0 : i / columns;
                int rowStart = row * columns;
                int rowCount = Mathf.Min(columns, faces.Count - rowStart);
                int column = i - rowStart;
                RectTransform faceRect = (RectTransform)_faceTexts[i].transform.parent;
                faceRect.sizeDelta = new Vector2(width, height);
                faceRect.anchoredPosition = new Vector2(
                    (column - (rowCount - 1) * 0.5f) * spacing,
                    rows == 1 ? 0f : 34f - row * 68f);
                _faceTexts[i].fontSize = faces.Count > 8 ? 24 : 30;
                _faceTexts[i].text = faces[i].ToString();
            }
        }

        private void RefreshBreakdown(PendingRoll pending)
        {
            DiceRoll roll = pending.Roll;
            var equation = new StringBuilder();
            equation.Append("Dados  ").Append(FormatSigned(roll.FaceTotal, false));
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

        private void RefreshItems(CombatSession session, bool allowInteraction)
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
                bool rulesAllow = session.CanUseItem(kind, out string reason);
                bool canUse = allowInteraction && rulesAllow;
                card.Bind(ResolveDefinition(kind));
                card.SetInteraction(
                    canUse,
                    canUse
                        ? "APLICAR A LA TIRADA"
                        : allowInteraction ? FormatUnavailable(reason) : "ESPERA EL RESULTADO");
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

        private void BeginRollSequence(PendingRoll pending)
        {
            if (_rollSequenceRoutine != null) StopCoroutine(_rollSequenceRoutine);
            ResolveDiceVfx();
            diceVfx?.Stop();

            _sequenceRoll = pending;
            _sequenceRevision = pending.Revision;
            _resultReady = false;
            _wasVisible = false;
            controller?.SetRollPresentationReady(pending, pending.Revision, false);

            panel.gameObject.SetActive(false);
            rollSequenceRoot.gameObject.SetActive(true);
            SetDoorProgress(0f);
            SetDimAlpha(0.2f);
            rollSequenceText.text = "ABRIENDO PUERTA DE BALDOR";

            float diceDuration = diceVfx != null ? diceVfx.MaximumAnimationDuration : 0.9f;
            float sequenceDuration = closedDoorDuration + doorOpenDuration + diceDuration + resultRevealDelay;
            PerformanceFrameBudget.RequestFullRate(sequenceDuration + 0.15f);
            _rollSequenceRoutine = StartCoroutine(PlayRollSequence(pending, pending.Revision));
        }

        private IEnumerator PlayRollSequence(PendingRoll pending, int revision)
        {
            if (closedDoorDuration > 0f)
            {
                float closedElapsed = 0f;
                while (closedElapsed < closedDoorDuration)
                {
                    if (!IsCurrentSequence(pending, revision)) yield break;
                    closedElapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            else
            {
                yield return null;
            }

            float openElapsed = 0f;
            while (openElapsed < doorOpenDuration)
            {
                if (!IsCurrentSequence(pending, revision)) yield break;
                openElapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(openElapsed / doorOpenDuration);
                SetDoorProgress(progress * progress * (3f - 2f * progress));
                yield return null;
            }

            SetDoorProgress(1f);
            rollSequenceText.text = $"TIRANDO {pending.Roll.Spec.Notation.ToUpperInvariant()}";
            float diceDuration = diceVfx != null
                ? diceVfx.PlayPlayerRoll(pending.Roll.Spec)
                : 0.9f;
            float diceElapsed = 0f;
            while ((diceVfx != null ? diceVfx.IsAnimating : diceElapsed < diceDuration)
                   && diceElapsed < diceDuration + 0.25f)
            {
                if (!IsCurrentSequence(pending, revision)) yield break;
                diceElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (diceVfx != null && diceVfx.IsAnimating) diceVfx.Stop();

            float revealElapsed = 0f;
            while (revealElapsed < resultRevealDelay)
            {
                if (!IsCurrentSequence(pending, revision)) yield break;
                revealElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!IsCurrentSequence(pending, revision)) yield break;
            _rollSequenceRoutine = null;
            _resultReady = true;
            rollSequenceRoot.gameObject.SetActive(false);
            panel.gameObject.SetActive(true);
            SetDimAlpha(0.62f);
            controller?.SetRollPresentationReady(pending, revision, true);
        }

        private bool IsCurrentSequence(PendingRoll pending, int revision)
        {
            CombatSession session = controller != null ? controller.Session : null;
            return session != null
                   && session.Phase == CombatPhase.RollDecision
                   && ReferenceEquals(session.PendingRoll, pending)
                   && pending.Revision == revision
                   && ReferenceEquals(_sequenceRoll, pending)
                   && _sequenceRevision == revision;
        }

        private void StopRollSequence(bool releasePresentation)
        {
            bool ownsDicePresentation = _sequenceRoll != null || _rollSequenceRoutine != null;
            if (_rollSequenceRoutine != null)
            {
                StopCoroutine(_rollSequenceRoutine);
                _rollSequenceRoutine = null;
            }

            if (ownsDicePresentation) diceVfx?.Stop();
            if (releasePresentation && _sequenceRoll != null)
                controller?.SetRollPresentationReady(_sequenceRoll, _sequenceRevision, true);
            _sequenceRoll = null;
            _sequenceRevision = -1;
            _resultReady = false;
            _wasVisible = false;
            if (rollSequenceRoot != null) rollSequenceRoot.gameObject.SetActive(false);
            if (panel != null) panel.gameObject.SetActive(true);
            SetDimAlpha(0.62f);
        }

        private void SetDoorProgress(float progress)
        {
            if (rollSequenceRoot == null || leftDoor == null || rightDoor == null) return;
            float halfWidth = rollSequenceRoot.sizeDelta.x * 0.25f;
            float travel = rollSequenceRoot.sizeDelta.x * 0.5f + 24f;
            leftDoor.anchoredPosition = new Vector2(-halfWidth - travel * progress, 0f);
            rightDoor.anchoredPosition = new Vector2(halfWidth + travel * progress, 0f);
        }

        private void SetDimAlpha(float alpha)
        {
            if (_dimBackground == null && root != null) _dimBackground = root.GetComponent<Image>();
            if (_dimBackground == null) return;
            Color color = _dimBackground.color;
            color.a = Mathf.Clamp01(alpha);
            _dimBackground.color = color;
        }

        private void ResolveDiceVfx()
        {
            if (diceVfx == null && controller != null) diceVfx = controller.GetComponent<CombatDiceVfx>();
        }

        private void EnsureFaceCount(int count)
        {
            while (_faceTexts.Count < count)
            {
                var faceObject = new GameObject($"Face_{_faceTexts.Count}", typeof(RectTransform), typeof(Image));
                faceObject.transform.SetParent(facesRoot, false);
                RectTransform faceRect = (RectTransform)faceObject.transform;
                faceRect.anchorMin = faceRect.anchorMax = new Vector2(0.5f, 0.5f);
                faceRect.pivot = new Vector2(0.5f, 0.5f);
                Image image = faceObject.GetComponent<Image>();
                image.color = new Color(0.72f, 0.23f, 0.16f, 1f);
                image.raycastTarget = false;

                Text value = CombatUIFactory.CreateText("Value", faceObject.transform, string.Empty);
                RectTransform valueRect = value.rectTransform;
                valueRect.anchorMin = Vector2.zero;
                valueRect.anchorMax = Vector2.one;
                valueRect.offsetMin = Vector2.zero;
                valueRect.offsetMax = Vector2.zero;
                value.alignment = TextAnchor.MiddleCenter;
                value.fontStyle = FontStyle.Bold;
                value.color = Color.white;
                _faceTexts.Add(value);
            }
        }

        private void EnsureView()
        {
            if (root != null && panel != null && confirmButton != null)
            {
                _dimBackground = root.GetComponent<Image>();
                if (rollSequenceRoot == null || leftDoor == null || rightDoor == null || rollSequenceText == null)
                    EnsureRollSequenceView();
                return;
            }
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();

            if (root == null)
            {
                Transform existing = canvas.transform.Find("CombatRollGate");
                if (existing != null) root = existing as RectTransform;
            }

            if (root == null) CreateView();
            _dimBackground = root.GetComponent<Image>();
            EnsureRollSequenceView();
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
                confirmText.fontSize = 15;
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

        private void EnsureRollSequenceView()
        {
            if (root == null) return;
            bool initializeState = rollSequenceRoot == null;
            if (rollSequenceRoot == null)
            {
                Transform existing = root.Find("BaldorRollSequence");
                if (existing != null) rollSequenceRoot = existing as RectTransform;
            }

            if (rollSequenceRoot == null)
            {
                var sequenceObject = new GameObject("BaldorRollSequence", typeof(RectTransform));
                sequenceObject.transform.SetParent(root, false);
                rollSequenceRoot = (RectTransform)sequenceObject.transform;
            }

            rollSequenceRoot.anchorMin = rollSequenceRoot.anchorMax = new Vector2(0.5f, 0.5f);
            rollSequenceRoot.pivot = new Vector2(0.5f, 0.5f);
            rollSequenceRoot.anchoredPosition = Vector2.zero;
            rollSequenceRoot.sizeDelta = new Vector2(1180f, 800f);
            rollSequenceRoot.SetAsLastSibling();

            if (leftDoor == null) leftDoor = FindRect(rollSequenceRoot, "LeftDoor");
            if (rightDoor == null) rightDoor = FindRect(rollSequenceRoot, "RightDoor");
            if (leftDoor == null) leftDoor = CreateDoor("LeftDoor", rollSequenceRoot, false);
            if (rightDoor == null) rightDoor = CreateDoor("RightDoor", rollSequenceRoot, true);
            ConfigureDoor(leftDoor, false);
            ConfigureDoor(rightDoor, true);

            if (rollSequenceText == null)
            {
                Transform existingText = rollSequenceRoot.Find("SequenceText");
                if (existingText != null) rollSequenceText = existingText.GetComponent<Text>();
            }
            if (rollSequenceText == null)
                rollSequenceText = CreateText("SequenceText", rollSequenceRoot, string.Empty, 24, FontStyle.Bold, TextAnchor.LowerCenter);
            RectTransform textRect = rollSequenceText.rectTransform;
            textRect.anchorMin = new Vector2(0f, 0f);
            textRect.anchorMax = new Vector2(1f, 0.22f);
            textRect.offsetMin = new Vector2(32f, 24f);
            textRect.offsetMax = new Vector2(-32f, -10f);
            rollSequenceText.color = new Color(1f, 0.82f, 0.38f, 1f);
            rollSequenceText.raycastTarget = false;
            rollSequenceText.transform.SetAsLastSibling();
            if (initializeState)
            {
                SetDoorProgress(0f);
                rollSequenceRoot.gameObject.SetActive(false);
            }
        }

        private static RectTransform CreateDoor(string objectName, Transform parent, bool rightSide)
        {
            RectTransform door = CreatePanel(objectName, parent, new Color(0.1f, 0.025f, 0.03f, 0.99f));
            var outline = door.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.82f, 0.52f, 0.18f, 0.95f);
            outline.effectDistance = new Vector2(rightSide ? -3f : 3f, -3f);

            RectTransform accent = CreatePanel("InnerAccent", door, new Color(0.86f, 0.55f, 0.18f, 1f));
            accent.anchorMin = new Vector2(rightSide ? 0f : 1f, 0f);
            accent.anchorMax = new Vector2(rightSide ? 0f : 1f, 1f);
            accent.pivot = new Vector2(rightSide ? 0f : 1f, 0.5f);
            accent.sizeDelta = new Vector2(10f, 0f);
            accent.anchoredPosition = Vector2.zero;
            return door;
        }

        private static void ConfigureDoor(RectTransform door, bool rightSide)
        {
            door.anchorMin = door.anchorMax = new Vector2(0.5f, 0.5f);
            door.pivot = new Vector2(0.5f, 0.5f);
            door.sizeDelta = new Vector2(590f, 800f);
            Image image = door.GetComponent<Image>();
            if (image != null)
            {
                image.color = new Color(0.1f, 0.025f, 0.03f, 0.99f);
                image.raycastTarget = true;
            }

            Transform accent = door.Find("InnerAccent");
            if (accent == null) return;
            RectTransform accentRect = (RectTransform)accent;
            accentRect.anchorMin = new Vector2(rightSide ? 0f : 1f, 0f);
            accentRect.anchorMax = new Vector2(rightSide ? 0f : 1f, 1f);
            accentRect.pivot = new Vector2(rightSide ? 0f : 1f, 0.5f);
            accentRect.sizeDelta = new Vector2(10f, 0f);
            accentRect.anchoredPosition = Vector2.zero;
        }

        private static RectTransform FindRect(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            return child as RectTransform;
        }

        private void OnItemClicked(CombatItemCardUI card)
        {
            if (card != null) controller?.UseItem(card.Kind);
        }

        private void OnConfirm()
        {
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
