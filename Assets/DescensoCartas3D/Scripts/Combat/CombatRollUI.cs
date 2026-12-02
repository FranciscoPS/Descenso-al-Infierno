using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The result gate after a physical throw: one screen that answers, top to bottom, three
    /// questions in reading order. WHAT is being rolled and by whom (pictogram + action name,
    /// actor and health as a quiet subtitle). WHAT CAME OUT: the dice faces as tiles and a single
    /// equation made of chips, one per term that actually changed the result
    /// (dice · +bonus · ×multiplier · = TOTAL), the total emphasised; nothing that did not
    /// apply is listed. WHAT HAPPENS and WHAT CAN STILL CHANGE IT: a one-line effect preview with
    /// its icon, the items that modify this roll, and a single accept button carrying the total.
    /// The whole window is the prefab Resources/UI/VentanaTirada (<see cref="CombatRollView"/>):
    /// frame, texts, colours and the templates of face, chip and operator are edited there. This
    /// component only clones those templates and writes values.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatRollUI : MonoBehaviour
    {
        public const string PrefabName = "VentanaTirada";

        [SerializeField] private CombatController controller;
        [SerializeField] private Canvas canvas;
        [Tooltip("Vista de la ventana. Vacío = se usa la instancia del canvas CombatUI o se instancia Resources/UI/VentanaTirada.")]
        [SerializeField] private CombatRollView view;

        private struct Term
        {
            public string Value;
            public string Caption;
            public string Operator;
            public Color Color;
            public VfxIcon Icon;
            public bool Total;
            /// <summary>A chip whose caption has several lines (a multiplier with several origins) is taller, so every line fits.</summary>
            public bool Tall;
        }

        private RectTransform _root;
        private CombatDiceStageUI _diceStage;
        private CombatDiceView _diceView;
        private PendingRoll _displayedRoll;
        private int _displayedRevision;
        private readonly List<CombatRollFaceView> _faces = new List<CombatRollFaceView>();
        private readonly List<CombatRollChipView> _chips = new List<CombatRollChipView>();
        private readonly List<CombatRollChipView> _totalChips = new List<CombatRollChipView>();
        private readonly List<Text> _operators = new List<Text>();
        private readonly List<Term> _terms = new List<Term>();
        private readonly List<CombatItemCardUI> _itemCards = new List<CombatItemCardUI>();
        private readonly List<CombatItemKind> _rollItems = new List<CombatItemKind>();
        private CombatController _boundController;
        private Vector2 _headerIconRest;
        private bool _wasVisible;
        private bool _hasPhysicalPresentation;
        private float _totalPulse;
        private ModalDismiss _dismiss;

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
            Hide();
        }

        public void Hide()
        {
            _wasVisible = false;
            if (_root != null) _root.gameObject.SetActive(false);
            if (_diceStage != null) _diceStage.Hide();
            if (_displayedRoll != null) _diceStage?.Clear();
            _displayedRoll = null;
            _hasPhysicalPresentation = false;
        }

        private void OnDestroy()
        {
            Unbind();
            if (_diceStage != null)
            {
                _diceStage.PresentationChanged -= OnPresentationChanged;
                _diceStage.Clear();
                Destroy(_diceStage.gameObject);
            }
        }

        private void Update()
        {
            // Soft breathing of the total chip's glow while the gate is open.
            if (_root == null || !_root.gameObject.activeSelf) return;
            _totalPulse += Time.unscaledDeltaTime;
            float wave = 0.5f + 0.5f * Mathf.Sin(_totalPulse * 2.6f);
            for (int i = 0; i < _totalChips.Count; i++)
            {
                CombatRollChipView chip = _totalChips[i];
                if (chip.glow == null || !chip.gameObject.activeSelf) continue;
                Color glow = view.totalColor;
                glow.a = 0.28f + 0.22f * wave;
                chip.glow.color = glow;
                chip.glow.rectTransform.localScale = Vector3.one * (1f + 0.06f * wave);
            }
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

        // ----------------------------------------------------------------- refresh
        private void Refresh()
        {
            if (!isActiveAndEnabled || view == null) return;
            CombatSession session = controller != null ? controller.Session : null;
            PendingRoll pending = session != null ? session.PendingRoll : null;
            bool visible = session != null && session.Phase == CombatPhase.RollDecision && pending != null;

            if (!visible)
            {
                Hide();
                return;
            }

            EnsureDiceView();
            if (_diceStage == null) return;
            if (_displayedRoll != pending || _displayedRevision != pending.Roll.Revision)
            {
                _displayedRoll = pending;
                _displayedRevision = pending.Roll.Revision;
                StartPhysicalThrow(session, pending);
            }

            // Opening shutters, physical throw, glow and exit complete before the result gate.
            bool resultReady = pending.Roll.IsResolved && (!_hasPhysicalPresentation || _diceStage.IsComplete);
            if (_root.gameObject.activeSelf != resultReady) _root.gameObject.SetActive(resultReady);
            if (!resultReady)
            {
                bool enteringStage = !_diceStage.gameObject.activeSelf;
                _diceStage.RefreshPresentation();
                _diceStage.Show();
                SetConfirmInteractable(false);
                if (enteringStage && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                _wasVisible = false;
                return;
            }
            _diceStage.Hide();

            RefreshHeader(pending);
            RefreshFaces(pending.Roll);
            RefreshEquation(pending);
            RefreshEffect(session, pending);
            RefreshItems(session);
            SetConfirmInteractable(!session.PendingItemConfirmation.HasValue);
            if (view.confirmLabel != null) view.confirmLabel.text = $"ACEPTAR  ·  {pending.Roll.Total}";
            if (view.hintText != null)
                view.hintText.text = _rollItems.Count > 0 ? "Usa un objeto o acepta." : "Acepta para resolver.";

            if (!_wasVisible && EventSystem.current != null && view.confirmButton != null)
                EventSystem.current.SetSelectedGameObject(view.confirmButton.gameObject);
            _wasVisible = true;
        }

        private void RefreshHeader(PendingRoll pending)
        {
            string purpose = string.IsNullOrWhiteSpace(pending.Purpose) ? "TIRADA" : pending.Purpose.ToUpperInvariant();
            if (view.purposeText != null) view.purposeText.text = purpose;
            VfxIcon icon = pending.Ability != null ? VfxIcon.Star
                : purpose.Contains("CAÑÓN") ? VfxIcon.Flame
                : VfxIcon.Sword;
            if (view.headerIcon != null)
            {
                view.headerIcon.texture = CombatVfxIcons.Get(icon);
                view.headerIcon.color = view.heroColor;
                // Sit the pictogram just left of the (centred) action name; its height stays where the prefab put it.
                if (view.purposeText != null)
                {
                    float half = view.purposeText.preferredWidth * 0.5f;
                    view.headerIcon.rectTransform.anchoredPosition = new Vector2(-half - view.headerIconGap, _headerIconRest.y);
                }
            }
            if (view.actorText != null)
                view.actorText.text = pending.Actor != null
                    ? $"{pending.Actor.DisplayName}  ·  {pending.Actor.Health}/{pending.Actor.MaxHealth} PV"
                    : string.Empty;
        }

        private void RefreshFaces(DiceRoll roll)
        {
            if (view.faceTemplate == null) return;
            IReadOnlyList<int> faces = roll.Faces;
            while (_faces.Count < faces.Count)
                _faces.Add(CombatUIViews.Clone(view.faceTemplate, $"Cara_{_faces.Count}"));

            int columns = faces.Count > 6 ? Mathf.CeilToInt(faces.Count * 0.5f) : faces.Count;
            float scale = faces.Count > 8 ? view.faceScaleSmall : faces.Count > 4 ? view.faceScaleMedium : 1f;
            float spacing = view.faceTemplate.Rect.rect.width * scale + view.faceGap;
            int rows = faces.Count > 6 ? 2 : 1;
            for (int i = 0; i < _faces.Count; i++)
            {
                bool active = i < faces.Count;
                CombatRollFaceView face = _faces[i];
                if (face.gameObject.activeSelf != active) face.gameObject.SetActive(active);
                if (!active) continue;
                int row = rows == 1 ? 0 : i / columns;
                int rowStart = row * columns;
                int rowCount = Mathf.Min(columns, faces.Count - rowStart);
                face.Rect.localScale = Vector3.one * scale;
                face.Rect.anchoredPosition = new Vector2(
                    (i - rowStart - (rowCount - 1) * 0.5f) * spacing,
                    rows == 1 ? 0f : view.faceRowOffset - row * view.faceRowStep);
                if (face.value != null) face.value.text = faces[i].ToString();
            }
        }

        /// <summary>
        /// One chip per term that changed the result, left to right in the order the rules
        /// apply them: dice, base bonus, each modifier, the minimum if it kicked in, the
        /// multiplier (always, ×10 at least; each change with its origin), then the total.
        /// </summary>
        private void RefreshEquation(PendingRoll pending)
        {
            if (view.chipTemplate == null || view.totalChipTemplate == null) return;
            DiceRoll roll = pending.Roll;
            _terms.Clear();
            bool multiDice = roll.Faces.Count > 1;
            _terms.Add(new Term
            {
                Value = roll.FaceTotal.ToString(),
                Caption = multiDice ? roll.Spec.Notation.ToUpperInvariant() : "DADO",
                Operator = null, Color = view.diceColor, Icon = VfxIcon.Dice
            });
            if (roll.Spec.Bonus != 0)
                _terms.Add(new Term { Value = Signed(roll.Spec.Bonus), Caption = "BONO", Operator = "+", Color = view.heroColor, Icon = VfxIcon.Sword });
            IReadOnlyList<RollModifier> modifiers = roll.Modifiers;
            for (int i = 0; i < modifiers.Count; i++)
            {
                RollModifier modifier = modifiers[i];
                if (modifier.Value == 0) continue;
                string label = string.IsNullOrWhiteSpace(modifier.Label) ? "BONO" : modifier.Label.ToUpperInvariant();
                _terms.Add(new Term
                {
                    Value = Signed(modifier.Value), Caption = label, Operator = modifier.Value < 0 ? "−" : "+",
                    Color = ColorForModifier(modifier.Label), Icon = IconForModifier(modifier.Label)
                });
            }
            if (roll.AdjustedSubtotal != roll.Subtotal)
            {
                string label = string.IsNullOrWhiteSpace(roll.MinimumLabel) ? "MÍNIMO" : roll.MinimumLabel.ToUpperInvariant();
                _terms.Add(new Term { Value = "≥ " + roll.Minimum, Caption = label, Operator = "→", Color = view.neutralColor, Icon = VfxIcon.None });
            }
            // Always there (DAI-33): the multiplier is x10 even when nothing changed it, and every change shows with its origin,
            // one per line and in the order it was made ("SELLO DEL OSCURO ×2").
            string multiplierCaption = roll.MultiplierLabels.Count > 0
                ? string.Join("\n", roll.MultiplierLabels).ToUpperInvariant()
                : "MULTIPLICADOR";
            _terms.Add(new Term
            {
                Value = "×" + roll.Multiplier, Caption = multiplierCaption, Operator = "×", Color = view.utilityColor, Icon = VfxIcon.Flask,
                Tall = roll.MultiplierLabels.Count > 1
            });
            _terms.Add(new Term { Value = roll.Total.ToString(), Caption = "TOTAL", Operator = "=", Color = view.totalColor, Icon = VfxIcon.None, Total = true });

            // Layout: chips centred as a row, operators between them. Sizes come from the templates.
            float chipWidth = view.chipTemplate.Rect.rect.width;
            float chipHeight = view.chipTemplate.Rect.rect.height;
            float totalWidth = view.totalChipTemplate.Rect.rect.width;
            float operatorWidth = view.operatorTemplate != null ? view.operatorTemplate.rectTransform.rect.width : 44f;
            float gap = view.equationGap;
            float width = 0f;
            for (int i = 0; i < _terms.Count; i++)
            {
                if (_terms[i].Operator != null) width += operatorWidth + gap;
                width += (_terms[i].Total ? totalWidth : chipWidth) + (i > 0 ? gap : 0f);
            }

            int usedChips = 0, usedTotals = 0, usedOperators = 0;
            float x = -width * 0.5f;
            for (int i = 0; i < _terms.Count; i++)
            {
                Term term = _terms[i];
                if (term.Operator != null && view.operatorTemplate != null)
                {
                    Text symbol = AcquireOperator(usedOperators++);
                    symbol.text = term.Operator;
                    symbol.rectTransform.anchoredPosition = new Vector2(x + operatorWidth * 0.5f, symbol.rectTransform.anchoredPosition.y);
                    x += operatorWidth + gap;
                }
                else if (term.Operator != null) x += operatorWidth + gap;

                CombatRollChipView chip = term.Total ? AcquireChip(_totalChips, view.totalChipTemplate, usedTotals++, "FichaTotal")
                    : AcquireChip(_chips, view.chipTemplate, usedChips++, "Ficha");
                float chipW = term.Total ? totalWidth : chipWidth;
                // Pooled chips are reused for other terms: always reset the height (a multiplier with several origins is taller).
                if (!term.Total) chip.Rect.sizeDelta = new Vector2(chipWidth, term.Tall ? view.multiplierChipHeight : chipHeight);
                chip.Rect.anchoredPosition = new Vector2(x + chipW * 0.5f, chip.Rect.anchoredPosition.y);
                x += chipW + gap;

                if (chip.background != null) chip.background.color = Color.Lerp(term.Color, view.chipDark, chip.darken);
                if (chip.outline != null) chip.outline.effectColor = new Color(term.Color.r, term.Color.g, term.Color.b, chip.outlineAlpha);
                if (chip.value != null)
                {
                    chip.value.text = term.Value;
                    chip.value.color = chip.whiteValue ? Color.white : Color.Lerp(term.Color, Color.white, 0.55f);
                }
                if (chip.caption != null)
                {
                    chip.caption.text = term.Caption;
                    chip.caption.color = Color.Lerp(term.Color, Color.white, 0.25f);
                }
                if (chip.icon != null)
                {
                    bool hasIcon = term.Icon != VfxIcon.None;
                    chip.icon.gameObject.SetActive(hasIcon);
                    if (hasIcon)
                    {
                        chip.icon.texture = CombatVfxIcons.Get(term.Icon);
                        chip.icon.color = Color.Lerp(term.Color, Color.white, 0.2f);
                    }
                }
            }
            HideUnused(_chips, usedChips);
            HideUnused(_totalChips, usedTotals);
            for (int i = usedOperators; i < _operators.Count; i++) _operators[i].gameObject.SetActive(false);
        }

        private static CombatRollChipView AcquireChip(List<CombatRollChipView> pool, CombatRollChipView template, int index, string name)
        {
            while (pool.Count <= index) pool.Add(CombatUIViews.Clone(template, $"{name}_{pool.Count}"));
            CombatRollChipView chip = pool[index];
            if (!chip.gameObject.activeSelf) chip.gameObject.SetActive(true);
            return chip;
        }

        private Text AcquireOperator(int index)
        {
            while (_operators.Count <= index) _operators.Add(CombatUIViews.Clone(view.operatorTemplate, $"Operador_{_operators.Count}"));
            Text symbol = _operators[index];
            if (!symbol.gameObject.activeSelf) symbol.gameObject.SetActive(true);
            return symbol;
        }

        private static void HideUnused(List<CombatRollChipView> pool, int used)
        {
            for (int i = used; i < pool.Count; i++)
                if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }

        private void RefreshEffect(CombatSession session, PendingRoll pending)
        {
            string preview = pending.BuildPreview(session) ?? string.Empty;
            string lower = preview.ToLowerInvariant();
            VfxIcon icon = VfxIcon.Star;
            Color color = view.heroColor;
            if (lower.Contains("daño")) { icon = VfxIcon.Sword; color = view.damageColor; }
            else if (lower.Contains("escudo")) { icon = VfxIcon.Shield; color = view.shieldColor; }
            else if (lower.Contains("cura") || lower.Contains(" pv")) { icon = VfxIcon.Cross; color = view.healColor; }
            if (view.effectIcon != null)
            {
                view.effectIcon.texture = CombatVfxIcons.Get(icon);
                view.effectIcon.color = color;
            }
            if (view.effectText != null)
            {
                view.effectText.text = preview.TrimEnd('.');
                view.effectText.color = Color.Lerp(color, Color.white, 0.35f);
            }

            string note = string.Empty;
            if (pending.Ability != null) note = $"{pending.Ability.DisplayName}  ·  recarga {pending.Ability.Cooldown} turnos";
            if (pending.HealAfterResolution > 0)
                note += (note.Length > 0 ? "   ·   " : string.Empty)
                    + $"Después: +{pending.HealAfterResolution} PV";
            if (view.effectNote != null)
            {
                view.effectNote.text = note;
                view.effectNote.gameObject.SetActive(note.Length > 0);
            }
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
            if (view.itemsEmptyText != null)
            {
                view.itemsEmptyText.gameObject.SetActive(visibleCount == 0);
                if (visibleCount == 0) view.itemsEmptyText.text = "Sin objetos para esta tirada";
            }

            int shown = 0;
            for (int i = 0; i < visibleCount; i++)
            {
                CombatItemCardUI card = AcquireItemCard(i);
                if (card == null) break;
                CombatItemKind kind = _rollItems[i];
                bool canUse = session.CanUseItem(kind, out string reason);
                card.Bind(ResolveDefinition(kind));
                canUse &= !IsPresentingDice;
                card.SetInteraction(canUse, canUse ? "APLICAR" : FormatUnavailable(reason));
                card.SetSelected(false);
                card.SetClickHandler(OnItemClicked);
                card.SetHoverHandler(null);
                card.SetCardSize(view.itemCardSize);
                card.SetHoverPresentation(view.itemHoverLift, view.itemHoverScale);
                card.SetRestSiblingIndex(i);
                card.SetRestPose(CalculateItemPosition(i, visibleCount), 0f, 1f, false);
                shown++;
            }

            for (int i = shown; i < _itemCards.Count; i++)
            {
                _itemCards[i].SetClickHandler(null);
                if (_itemCards[i].gameObject.activeSelf) _itemCards[i].gameObject.SetActive(false);
            }
        }

        private CombatItemCardUI AcquireItemCard(int index)
        {
            while (_itemCards.Count <= index)
            {
                CombatItemCardUI card = CombatItemCardUI.Create(view.itemsRoot, $"Carta_{_itemCards.Count}");
                if (card == null) return null;
                card.gameObject.SetActive(false);
                _itemCards.Add(card);
            }
            CombatItemCardUI result = _itemCards[index];
            if (!result.gameObject.activeSelf) result.gameObject.SetActive(true);
            return result;
        }

        private Vector2 CalculateItemPosition(int index, int count)
        {
            float spacing = count <= 1 ? 0f : Mathf.Min(view.itemMaxSpacing, view.itemMaxSpan / (count - 1));
            return new Vector2((index - (count - 1) * 0.5f) * spacing, 0f);
        }

        private void EnsureDiceView()
        {
            if (_diceView != null) return;
            if (canvas == null) canvas = CombatUIFactory.FindOrCreateCanvas();
            _diceStage = CombatDiceStageUI.Create(canvas, OnRetry);
            if (_diceStage == null) return;
            _diceStage.ThrowPlanner = spec => controller != null ? controller.PlanThrow(spec, false) : DiceThrowPlan.Free();
            _diceView = _diceStage.DiceView;
            _diceStage.PresentationChanged += OnPresentationChanged;
        }

        private void OnPresentationChanged()
        {
            Refresh();
            controller?.RefreshPresentationState();
        }

        private void StartPhysicalThrow(CombatSession session, PendingRoll pending)
        {
            if (pending.Roll.IsResolved) return;
            _hasPhysicalPresentation = true;
            // The card's own material is a neutral white multiply over a painted texture now, so it
            // can no longer tell the dice what colour to be; each hero carries its own accent colour.
            Color color = pending.Actor?.Definition != null ? pending.Actor.Definition.AccentColor : CombatColorPalette.Utility;
            int revision = pending.Roll.Revision;
            _diceStage.Begin(pending.Actor?.DisplayName ?? "TIRADA", pending.Purpose, pending.Roll, color,
                faces => session.CompletePhysicalRoll(pending, revision, faces));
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

        /// <summary>[X], clic afuera y Escape: aceptan el resultado tal como está, igual que ACEPTAR.</summary>
        private void OnDismiss() => OnConfirm();

        private void OnConfirm()
        {
            if (view.confirmButton == null || !view.confirmButton.interactable || IsPresentingDice) return;
            SetConfirmInteractable(false);
            controller?.ConfirmRoll();
        }

        /// <summary>ACEPTAR y la [X] se activan y se apagan juntos (la [X] acepta lo mismo).</summary>
        private void SetConfirmInteractable(bool interactable)
        {
            if (view.confirmButton != null) view.confirmButton.interactable = interactable;
            if (_dismiss != null) _dismiss.Interactable = interactable;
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

        // ------------------------------------------------------------ text helpers
        private static string Signed(int value) => value > 0 ? "+" + value : value < 0 ? "−" + Mathf.Abs(value) : "0";

        private Color ColorForModifier(string label)
        {
            string key = (label ?? string.Empty).ToLowerInvariant();
            if (key.Contains("casilla")) return view.utilityColor;
            if (key.Contains("rabia") || key.Contains("fase") || key.Contains("ataque")) return view.heroColor;
            if (key.Contains("veneno")) return view.healColor;
            return view.utilityColor;
        }

        private static VfxIcon IconForModifier(string label)
        {
            string key = (label ?? string.Empty).ToLowerInvariant();
            if (key.Contains("casilla")) return VfxIcon.Star;
            if (key.Contains("rabia") || key.Contains("fase") || key.Contains("ataque")) return VfxIcon.Sword;
            if (key.Contains("veneno") || key.Contains("dado") || key.Contains("paso") || key.Contains("sello")) return VfxIcon.Flask;
            return VfxIcon.Star;
        }

        private static string FormatUnavailable(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return "NO DISPONIBLE";
            return reason.Length <= 30 ? reason.ToUpperInvariant() : "NO MODIFICA ESTA TIRADA";
        }

        // -------------------------------------------------------------- view setup
        /// <summary>Find the authored window (scene instance or Resources prefab) and hook its button. Nothing is built here.</summary>
        private void EnsureView()
        {
            if (_root != null) return;
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();
            if (view == null) view = CombatUIViews.Resolve<CombatRollView>(canvas.transform, PrefabName);
            if (view == null) return;
            _root = (RectTransform)view.transform;
            if (view.headerIcon != null) _headerIconRest = view.headerIcon.rectTransform.anchoredPosition;
            if (view.faceTemplate != null) view.faceTemplate.gameObject.SetActive(false);
            if (view.chipTemplate != null) view.chipTemplate.gameObject.SetActive(false);
            if (view.totalChipTemplate != null) view.totalChipTemplate.gameObject.SetActive(false);
            if (view.operatorTemplate != null) view.operatorTemplate.gameObject.SetActive(false);
            if (view.confirmButton != null)
            {
                if (view.confirmLabel == null) view.confirmLabel = view.confirmButton.GetComponentInChildren<Text>(true);
                view.confirmButton.onClick.RemoveListener(OnConfirm);
                view.confirmButton.onClick.AddListener(OnConfirm);
            }
            _dismiss = _root.GetComponent<ModalDismiss>();
            if (_dismiss != null)
            {
                _dismiss.Dismissed -= OnDismiss;
                _dismiss.Dismissed += OnDismiss;
            }
            _root.gameObject.SetActive(false);
        }
    }
}
