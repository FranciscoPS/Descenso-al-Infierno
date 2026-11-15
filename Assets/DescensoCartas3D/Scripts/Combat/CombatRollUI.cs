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
    /// The static frame lives in the scene (CombatUI/CombatRollGate) so it can be edited by hand;
    /// only tiles, chips and item cards are created here. If the frame is missing it is built in code.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatRollUI : MonoBehaviour
    {
        private static readonly Color DiceColor = CombatUITheme.Crimson;
        private static readonly Color HeroColor = new Color(1f, 0.80f, 0.36f, 1f);
        private static readonly Color UtilityColor = CombatUITheme.Violet;
        private static readonly Color HealColor = CombatUITheme.Teal;
        private static readonly Color ShieldColor = CombatUITheme.Ice;
        private static readonly Color DamageColor = new Color(0.92f, 0.16f, 0.24f, 1f);
        private static readonly Color NeutralColor = CombatUITheme.Ivory;
        private static readonly Color MutedColor = CombatUITheme.Muted;
        private static readonly Color GoldColor = CombatUITheme.GoldLight;

        [SerializeField] private CombatController controller;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private RawImage headerIcon;
        [SerializeField] private Text purposeText;
        [SerializeField] private Text actorText;
        [SerializeField] private RectTransform facesRoot;
        [SerializeField] private RectTransform equationRoot;
        [SerializeField] private RawImage effectIcon;
        [SerializeField] private Text effectText;
        [SerializeField] private Text effectNote;
        [SerializeField] private RectTransform itemsRoot;
        [SerializeField] private Text itemsEmptyText;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Text hintText;

        private struct Term
        {
            public string Value;
            public string Caption;
            public string Operator;
            public Color Color;
            public VfxIcon Icon;
            public bool Total;
        }

        private sealed class Chip
        {
            public RectTransform Root;
            public Image Background;
            public Outline Outline;
            public RawImage Glow;
            public RawImage Icon;
            public Text Value;
            public Text Caption;
            public Text Operator;
        }

        private CombatDiceStageUI _diceStage;
        private CombatDiceView _diceView;
        private PendingRoll _displayedRoll;
        private int _displayedRevision;
        private readonly List<Text> _faceTexts = new List<Text>();
        private readonly List<Chip> _chips = new List<Chip>();
        private readonly List<Term> _terms = new List<Term>();
        private readonly List<CombatItemCardUI> _itemCards = new List<CombatItemCardUI>();
        private readonly List<CombatItemKind> _rollItems = new List<CombatItemKind>();
        private CombatController _boundController;
        private bool _wasVisible;
        private bool _hasPhysicalPresentation;
        private float _totalPulse;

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
            if (root != null) root.gameObject.SetActive(false);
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
            if (root == null || !root.gameObject.activeSelf) return;
            _totalPulse += Time.unscaledDeltaTime;
            for (int i = 0; i < _chips.Count; i++)
            {
                Chip chip = _chips[i];
                if (chip.Glow == null || !chip.Glow.gameObject.activeSelf) continue;
                float wave = 0.5f + 0.5f * Mathf.Sin(_totalPulse * 2.6f);
                chip.Glow.color = new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0.28f + 0.22f * wave);
                chip.Glow.rectTransform.localScale = Vector3.one * (1f + 0.06f * wave);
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
            if (!isActiveAndEnabled) return;
            CombatSession session = controller != null ? controller.Session : null;
            PendingRoll pending = session != null ? session.PendingRoll : null;
            bool visible = session != null && session.Phase == CombatPhase.RollDecision && pending != null;

            if (!visible)
            {
                Hide();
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

            RefreshHeader(pending);
            RefreshFaces(pending.Roll);
            RefreshEquation(pending);
            RefreshEffect(session, pending);
            RefreshItems(session);
            confirmButton.interactable = !session.PendingItemConfirmation.HasValue;

            Text confirmLabel = confirmButton.GetComponentInChildren<Text>(true);
            if (confirmLabel != null) confirmLabel.text = $"ACEPTAR  ·  {pending.Roll.Total}";
            if (hintText != null)
                hintText.text = _rollItems.Count > 0 ? "Aplica un objeto o acepta el resultado." : "Acepta el resultado para resolver la acción.";

            if (!_wasVisible && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(confirmButton.gameObject);
            _wasVisible = true;
        }

        private void RefreshHeader(PendingRoll pending)
        {
            string purpose = string.IsNullOrWhiteSpace(pending.Purpose) ? "TIRADA" : pending.Purpose.ToUpperInvariant();
            purposeText.text = purpose;
            VfxIcon icon = pending.Ability != null ? VfxIcon.Star
                : purpose.Contains("CAÑÓN") ? VfxIcon.Flame
                : VfxIcon.Sword;
            if (headerIcon != null)
            {
                headerIcon.texture = CombatVfxIcons.Get(icon);
                headerIcon.color = HeroColor;
                // Sit the pictogram just left of the (centred) action name.
                float half = purposeText.preferredWidth * 0.5f;
                headerIcon.rectTransform.anchoredPosition = new Vector2(-half - 44f, headerIcon.rectTransform.anchoredPosition.y);
            }
            actorText.text = pending.Actor != null
                ? $"{pending.Actor.DisplayName}  ·  {pending.Actor.Health}/{pending.Actor.MaxHealth} PV"
                : string.Empty;
        }

        private void RefreshFaces(DiceRoll roll)
        {
            IReadOnlyList<int> faces = roll.Faces;
            EnsureFaceCount(faces.Count);
            int columns = faces.Count > 6 ? Mathf.CeilToInt(faces.Count * 0.5f) : faces.Count;
            float width = faces.Count > 8 ? 50f : faces.Count > 4 ? 64f : 88f;
            float height = faces.Count > 8 ? 58f : faces.Count > 4 ? 74f : 100f;
            float spacing = width + 12f;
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
                _faceTexts[i].fontSize = faces.Count > 8 ? 26 : faces.Count > 4 ? 32 : 46;
                _faceTexts[i].text = faces[i].ToString();
            }
        }

        private void EnsureFaceCount(int count)
        {
            while (_faceTexts.Count < count)
            {
                RectTransform faceRect = CreatePanel($"Face_{_faceTexts.Count}", facesRoot, Color.white);
                faceRect.anchorMin = faceRect.anchorMax = new Vector2(0.5f, 0.5f);
                Image faceImage = faceRect.GetComponent<Image>();
                CombatUITheme.SkinPlate(faceImage, PlateStyle.Crimson, 1f);
                faceImage.raycastTarget = false;
                Text value = CreateText("Value", faceRect, string.Empty, 46, FontStyle.Bold, TextAnchor.MiddleCenter);
                CombatUITheme.StyleText(value, TextRole.Number, CombatUITheme.GoldLight);
                value.rectTransform.anchorMin = Vector2.zero;
                value.rectTransform.anchorMax = Vector2.one;
                value.rectTransform.offsetMin = value.rectTransform.offsetMax = Vector2.zero;
                value.horizontalOverflow = HorizontalWrapMode.Overflow;
                AddShadow(value.gameObject);
                _faceTexts.Add(value);
            }
        }

        /// <summary>
        /// One chip per term that changed the result, left to right in the order the rules
        /// apply them: dice, base bonus, each modifier, the minimum if it kicked in, the
        /// multiplier, then the total. A roll without modifiers shows the total alone.
        /// </summary>
        private void RefreshEquation(PendingRoll pending)
        {
            DiceRoll roll = pending.Roll;
            _terms.Clear();
            bool multiDice = roll.Faces.Count > 1;
            _terms.Add(new Term
            {
                Value = roll.FaceTotal.ToString(),
                Caption = multiDice ? roll.Spec.Notation.ToUpperInvariant() : "DADO",
                Operator = null, Color = DiceColor, Icon = VfxIcon.Dice
            });
            if (roll.Spec.Bonus != 0)
                _terms.Add(new Term { Value = Signed(roll.Spec.Bonus), Caption = "BONO", Operator = "+", Color = HeroColor, Icon = VfxIcon.Sword });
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
                _terms.Add(new Term { Value = "≥ " + roll.Minimum, Caption = label, Operator = "→", Color = NeutralColor, Icon = VfxIcon.None });
            }
            if (roll.Multiplier > 1)
            {
                string label = roll.MultiplierLabels.Count > 0 ? roll.MultiplierLabels[0].ToUpperInvariant() : "MULTIPLICADOR";
                _terms.Add(new Term { Value = "×" + roll.Multiplier, Caption = label, Operator = "×", Color = UtilityColor, Icon = VfxIcon.Flask });
            }
            bool onlyDice = _terms.Count == 1;
            if (onlyDice) _terms.Clear();
            _terms.Add(new Term { Value = roll.Total.ToString(), Caption = "TOTAL", Operator = onlyDice ? null : "=", Color = GoldColor, Icon = VfxIcon.None, Total = true });

            // Layout: chips centred as a row, operators between them.
            const float chipWidth = 122f, totalWidth = 176f, operatorWidth = 44f, gap = 10f;
            float width = 0f;
            for (int i = 0; i < _terms.Count; i++)
            {
                if (_terms[i].Operator != null) width += operatorWidth + gap;
                width += (_terms[i].Total ? totalWidth : chipWidth) + (i > 0 ? gap : 0f);
            }
            float x = -width * 0.5f;
            for (int i = 0; i < _terms.Count; i++)
            {
                Term term = _terms[i];
                Chip chip = EnsureChip(i);
                chip.Root.gameObject.SetActive(true);
                float chipW = term.Total ? totalWidth : chipWidth;
                float chipH = term.Total ? 122f : 96f;
                if (term.Operator != null)
                {
                    chip.Operator.gameObject.SetActive(true);
                    chip.Operator.text = term.Operator;
                    chip.Operator.rectTransform.anchoredPosition = new Vector2(x + operatorWidth * 0.5f, 0f);
                    x += operatorWidth + gap;
                }
                else chip.Operator.gameObject.SetActive(false);
                chip.Root.sizeDelta = new Vector2(chipW, chipH);
                chip.Root.anchoredPosition = new Vector2(x + chipW * 0.5f, 0f);
                x += chipW + gap;

                Color dark = Color.Lerp(term.Color, new Color(0.05f, 0.04f, 0.07f, 1f), term.Total ? 0.55f : 0.72f);
                chip.Background.color = dark;
                chip.Outline.effectColor = new Color(term.Color.r, term.Color.g, term.Color.b, term.Total ? 1f : 0.7f);
                chip.Outline.effectDistance = term.Total ? new Vector2(3f, -3f) : new Vector2(1.5f, -1.5f);
                chip.Value.text = term.Value;
                chip.Value.fontSize = term.Total ? 66 : 42;
                chip.Value.color = term.Total ? Color.white : Color.Lerp(term.Color, Color.white, 0.55f);
                chip.Caption.text = term.Caption;
                chip.Caption.color = Color.Lerp(term.Color, Color.white, 0.25f);
                chip.Caption.fontSize = term.Total ? 15 : 13;
                bool hasIcon = term.Icon != VfxIcon.None;
                chip.Icon.gameObject.SetActive(hasIcon);
                if (hasIcon)
                {
                    chip.Icon.texture = CombatVfxIcons.Get(term.Icon);
                    chip.Icon.color = Color.Lerp(term.Color, Color.white, 0.2f);
                }
                chip.Glow.gameObject.SetActive(term.Total);
                if (term.Total) chip.Glow.rectTransform.sizeDelta = new Vector2(chipW * 1.7f, chipH * 2.1f);
            }
            // Operators live beside the chips (not inside them), so hide both for every unused term.
            for (int i = _terms.Count; i < _chips.Count; i++)
            {
                _chips[i].Root.gameObject.SetActive(false);
                _chips[i].Operator.gameObject.SetActive(false);
            }
        }

        private Chip EnsureChip(int index)
        {
            while (_chips.Count <= index)
            {
                var chip = new Chip();
                chip.Root = CreatePanel($"Chip_{_chips.Count}", equationRoot, Color.black);
                chip.Root.anchorMin = chip.Root.anchorMax = new Vector2(0.5f, 0.5f);
                chip.Background = chip.Root.GetComponent<Image>();
                chip.Background.raycastTarget = false;
                chip.Outline = chip.Root.gameObject.AddComponent<Outline>();

                var glowObject = new GameObject("Glow", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                glowObject.transform.SetParent(chip.Root, false);
                chip.Glow = glowObject.GetComponent<RawImage>();
                chip.Glow.texture = CombatVfxLibrary.Dot;
                chip.Glow.material = CombatVfxLibrary.MaterialFor(VfxTexture.Dot, true);
                chip.Glow.raycastTarget = false;
                chip.Glow.rectTransform.anchorMin = chip.Glow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                chip.Glow.rectTransform.SetAsFirstSibling();

                var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                iconObject.transform.SetParent(chip.Root, false);
                chip.Icon = iconObject.GetComponent<RawImage>();
                chip.Icon.raycastTarget = false;
                RectTransform iconRect = chip.Icon.rectTransform;
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 1f);
                iconRect.pivot = new Vector2(0f, 1f);
                iconRect.sizeDelta = new Vector2(24f, 24f);
                iconRect.anchoredPosition = new Vector2(8f, -8f);

                chip.Value = CreateText("Value", chip.Root, string.Empty, 42, FontStyle.Bold, TextAnchor.MiddleCenter);
                CombatUITheme.StyleText(chip.Value, TextRole.Number);
                SetRect(chip.Value.rectTransform, new Vector2(0f, 0.28f), Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, -6f));
                chip.Value.horizontalOverflow = HorizontalWrapMode.Overflow;
                AddShadow(chip.Value.gameObject);

                chip.Caption = CreateText("Caption", chip.Root, string.Empty, 13, FontStyle.Bold, TextAnchor.MiddleCenter);
                SetRect(chip.Caption.rectTransform, Vector2.zero, new Vector2(1f, 0.3f), new Vector2(4f, 4f), new Vector2(-4f, 0f));
                chip.Caption.horizontalOverflow = HorizontalWrapMode.Overflow;

                chip.Operator = CreateText($"Operator_{_chips.Count}", equationRoot, string.Empty, 40, FontStyle.Bold, TextAnchor.MiddleCenter);
                chip.Operator.rectTransform.anchorMin = chip.Operator.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                chip.Operator.rectTransform.sizeDelta = new Vector2(44f, 60f);
                chip.Operator.color = MutedColor;
                chip.Operator.horizontalOverflow = HorizontalWrapMode.Overflow;
                _chips.Add(chip);
            }
            return _chips[index];
        }

        private void RefreshEffect(CombatSession session, PendingRoll pending)
        {
            string preview = pending.BuildPreview(session) ?? string.Empty;
            string lower = preview.ToLowerInvariant();
            VfxIcon icon = VfxIcon.Star;
            Color color = HeroColor;
            if (lower.Contains("daño")) { icon = VfxIcon.Sword; color = DamageColor; }
            else if (lower.Contains("escudo")) { icon = VfxIcon.Shield; color = ShieldColor; }
            else if (lower.Contains("cura") || lower.Contains(" pv")) { icon = VfxIcon.Cross; color = HealColor; }
            if (effectIcon != null)
            {
                effectIcon.texture = CombatVfxIcons.Get(icon);
                effectIcon.color = color;
            }
            effectText.text = preview.TrimEnd('.');
            effectText.color = Color.Lerp(color, Color.white, 0.35f);

            string note = string.Empty;
            if (pending.Ability != null) note = $"{pending.Ability.DisplayName}  ·  vuelve en {pending.Ability.Cooldown} turnos";
            if (pending.HealAfterResolution > 0)
                note += (note.Length > 0 ? "   ·   " : string.Empty)
                    + $"Si sobrevive, recupera +{pending.HealAfterResolution} PV · permite sobrecuración";
            if (effectNote != null)
            {
                effectNote.text = note;
                effectNote.gameObject.SetActive(note.Length > 0);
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
            if (itemsEmptyText != null)
            {
                itemsEmptyText.gameObject.SetActive(visibleCount == 0);
                if (visibleCount == 0) itemsEmptyText.text = "Sin objetos que modifiquen esta tirada";
            }

            for (int i = 0; i < visibleCount; i++)
            {
                CombatItemCardUI card = AcquireItemCard(i);
                CombatItemKind kind = _rollItems[i];
                bool canUse = session.CanUseItem(kind, out string reason);
                card.Bind(ResolveDefinition(kind));
                canUse &= !IsPresentingDice;
                card.SetInteraction(canUse, canUse ? "APLICAR" : FormatUnavailable(reason));
                card.SetSelected(false);
                card.SetClickHandler(OnItemClicked);
                card.SetHoverHandler(null);
                card.SetCardSize(new Vector2(132f, 182f));
                card.SetHoverPresentation(24f, 1.1f);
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
            float spacing = count <= 1 ? 0f : Mathf.Min(146f, 980f / (count - 1));
            return new Vector2((index - (count - 1) * 0.5f) * spacing, 0f);
        }

        private void EnsureDiceView()
        {
            if (_diceView != null) return;
            if (canvas == null && root != null && root.parent != null) canvas = root.parent.GetComponentInParent<Canvas>();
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

        // ------------------------------------------------------------ text helpers
        private static string Signed(int value) => value > 0 ? "+" + value : value < 0 ? "−" + Mathf.Abs(value) : "0";

        private static Color ColorForModifier(string label)
        {
            string key = (label ?? string.Empty).ToLowerInvariant();
            if (key.Contains("casilla")) return UtilityColor;
            if (key.Contains("rabia") || key.Contains("fase") || key.Contains("ataque")) return HeroColor;
            if (key.Contains("veneno")) return HealColor;
            return UtilityColor;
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
        private void EnsureView()
        {
            if (root == null)
            {
                canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
                Transform existing = canvas.transform.Find("CombatRollGate");
                if (existing != null) root = existing as RectTransform;
            }
            canvas = canvas != null ? canvas : CombatUIFactory.FindOrCreateCanvas();
            CombatUIFactory.EnsureEventSystem();
            if (root != null && panel == null) AdoptView();
            if (root == null) CreateView();
            ApplyTheme();
            if (confirmButton != null)
            {
                confirmButton.onClick.RemoveListener(OnConfirm);
                confirmButton.onClick.AddListener(OnConfirm);
            }
            root.gameObject.SetActive(false);
        }

        /// <summary>Dress the gate (authored in the scene or built here) in the gothic plates and serif of the theme.</summary>
        private void ApplyTheme()
        {
            if (root == null || panel == null) return;
            Image dim = root.GetComponent<Image>();
            if (dim != null) dim.color = new Color(0.025f, 0.008f, 0.018f, 0.72f);
            Image plate = panel.GetComponent<Image>();
            if (plate != null) CombatUITheme.SkinPlate(plate, PlateStyle.Dark, 1f);
            Transform accent = panel.Find("TopAccent");
            if (accent != null) accent.gameObject.SetActive(false);
            if (panel.Find("TitleRule") == null)
            {
                Image rule = CombatUITheme.AddDivider(panel, Vector2.zero, 640f, CombatUITheme.Gold, "TitleRule");
                rule.rectTransform.anchorMin = rule.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                rule.rectTransform.anchoredPosition = new Vector2(0f, -118f);
                rule.transform.SetSiblingIndex(1);
            }
            CombatUITheme.StyleText(purposeText, TextRole.TitleGold);
            CombatUITheme.AddShadow(purposeText, 2.5f, 0.9f);
            CombatUITheme.StyleText(actorText, TextRole.Caption);
            Transform effectRow = panel.Find("EffectRow");
            Image effectPlate = effectRow != null ? effectRow.GetComponent<Image>() : null;
            if (effectPlate != null) CombatUITheme.SkinPlate(effectPlate, PlateStyle.Inset, 1f);
            CombatUITheme.StyleText(effectText, TextRole.BodyBold);
            CombatUITheme.StyleText(effectNote, TextRole.Caption);
            Text itemsTitle = Find<Text>(panel, "ItemsTitle");
            if (itemsTitle != null) CombatUITheme.StyleText(itemsTitle, TextRole.TitleGold);
            CombatUITheme.StyleText(itemsEmptyText, TextRole.Caption);
            CombatUITheme.StyleText(hintText, TextRole.Caption);
            if (confirmButton != null)
            {
                CombatUITheme.StyleButton(confirmButton, ButtonStyle.Primary);
                Text confirmLabel = confirmButton.GetComponentInChildren<Text>(true);
                if (confirmLabel != null) confirmLabel.fontSize = 24;
            }
        }

        /// <summary>The frame was authored in the scene: pick its parts by name.</summary>
        private void AdoptView()
        {
            panel = Find<RectTransform>(root, "Gate");
            if (panel == null) return;
            headerIcon = Find<RawImage>(panel, "HeaderIcon");
            purposeText = Find<Text>(panel, "Purpose");
            actorText = Find<Text>(panel, "Actor");
            facesRoot = Find<RectTransform>(panel, "Faces");
            equationRoot = Find<RectTransform>(panel, "Equation");
            effectIcon = Find<RawImage>(panel, "EffectRow/EffectIcon");
            effectText = Find<Text>(panel, "EffectRow/EffectText");
            effectNote = Find<Text>(panel, "EffectRow/EffectNote");
            itemsRoot = Find<RectTransform>(panel, "Cards");
            itemsEmptyText = Find<Text>(panel, "ItemsEmpty");
            confirmButton = Find<Button>(panel, "Confirm");
            hintText = Find<Text>(panel, "Hint");
            if (purposeText == null || actorText == null || facesRoot == null || equationRoot == null || effectText == null
                || itemsRoot == null || confirmButton == null)
            {
                Debug.LogWarning("[CombatRollUI] CombatRollGate en escena incompleto; se reconstruye por código.");
                Destroy(root.gameObject);
                root = null;
                panel = null;
            }
        }

        private static T Find<T>(Transform parent, string path) where T : Component
        {
            Transform child = parent.Find(path);
            return child != null ? child.GetComponent<T>() : null;
        }

        /// <summary>Fallback: the same frame the scene carries, built in code.</summary>
        private void CreateView()
        {
            var rootObject = new GameObject("CombatRollGate", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            rootObject.transform.SetParent(canvas.transform, false);
            root = (RectTransform)rootObject.transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            Canvas overlay = rootObject.GetComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = 160;
            Image dim = rootObject.GetComponent<Image>();
            dim.color = new Color(0.008f, 0.008f, 0.016f, 0.66f);
            dim.raycastTarget = true;

            panel = CreatePanel("Gate", root, new Color(0.035f, 0.032f, 0.05f, 1f));
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(1180f, 760f);
            panel.anchoredPosition = Vector2.zero;

            RectTransform accent = CreatePanel("TopAccent", panel, DiceColor);
            SetRect(accent, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -6f), Vector2.zero);

            var iconObject = new GameObject("HeaderIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            iconObject.transform.SetParent(panel, false);
            headerIcon = iconObject.GetComponent<RawImage>();
            headerIcon.raycastTarget = false;
            headerIcon.rectTransform.anchorMin = headerIcon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            headerIcon.rectTransform.sizeDelta = new Vector2(52f, 52f);
            headerIcon.rectTransform.anchoredPosition = new Vector2(-260f, -50f);

            purposeText = CreateText("Purpose", panel, string.Empty, 40, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetRect(purposeText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -78f), new Vector2(-40f, -22f));
            purposeText.horizontalOverflow = HorizontalWrapMode.Overflow;
            AddShadow(purposeText.gameObject);

            actorText = CreateText("Actor", panel, string.Empty, 18, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetRect(actorText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -108f), new Vector2(-40f, -80f));
            actorText.color = MutedColor;

            facesRoot = CreateEmpty("Faces", panel, new Vector2(1100f, 160f), new Vector2(0f, -196f));
            equationRoot = CreateEmpty("Equation", panel, new Vector2(1100f, 140f), new Vector2(0f, -352f));

            RectTransform effectRow = CreatePanel("EffectRow", panel, new Color(0.09f, 0.07f, 0.12f, 1f));
            SetRect(effectRow, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -512f), new Vector2(-40f, -436f));
            var effectIconObject = new GameObject("EffectIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            effectIconObject.transform.SetParent(effectRow, false);
            effectIcon = effectIconObject.GetComponent<RawImage>();
            effectIcon.raycastTarget = false;
            effectIcon.rectTransform.anchorMin = effectIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            effectIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            effectIcon.rectTransform.sizeDelta = new Vector2(40f, 40f);
            effectIcon.rectTransform.anchoredPosition = new Vector2(18f, 0f);
            effectText = CreateText("EffectText", effectRow, string.Empty, 24, FontStyle.Bold, TextAnchor.MiddleLeft);
            SetRect(effectText.rectTransform, new Vector2(0f, 0.45f), Vector2.one, new Vector2(74f, 0f), new Vector2(-16f, -6f));
            AddShadow(effectText.gameObject);
            effectNote = CreateText("EffectNote", effectRow, string.Empty, 15, FontStyle.Normal, TextAnchor.MiddleLeft);
            SetRect(effectNote.rectTransform, Vector2.zero, new Vector2(1f, 0.45f), new Vector2(74f, 6f), new Vector2(-16f, 0f));
            effectNote.color = MutedColor;

            Text itemsTitle = CreateText("ItemsTitle", panel, "OBJETOS  ·  CLIC PARA APLICAR A LA TIRADA", 15, FontStyle.Bold, TextAnchor.MiddleCenter);
            SetRect(itemsTitle.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -550f), new Vector2(-40f, -524f));
            itemsTitle.color = GoldColor;

            itemsRoot = CreateEmpty("Cards", panel, new Vector2(1100f, 150f), new Vector2(0f, -640f));
            itemsEmptyText = CreateText("ItemsEmpty", panel, string.Empty, 16, FontStyle.Normal, TextAnchor.MiddleCenter);
            SetRect(itemsEmptyText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -700f), new Vector2(-40f, -580f));
            itemsEmptyText.color = MutedColor;

            confirmButton = CombatUIFactory.CreateButton("Confirm", panel, string.Empty);
            RectTransform confirmRect = confirmButton.GetComponent<RectTransform>();
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(1f, 0f);
            confirmRect.pivot = new Vector2(1f, 0f);
            confirmRect.sizeDelta = new Vector2(320f, 64f);
            confirmRect.anchoredPosition = new Vector2(-40f, 22f);
            confirmButton.GetComponent<Image>().color = DiceColor;
            Text confirmText = confirmButton.GetComponentInChildren<Text>(true);
            if (confirmText != null)
            {
                confirmText.fontSize = 24;
                confirmText.fontStyle = FontStyle.Bold;
            }

            hintText = CreateText("Hint", panel, string.Empty, 15, FontStyle.Normal, TextAnchor.MiddleLeft);
            RectTransform hintRect = hintText.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(0f, 0f);
            hintRect.pivot = new Vector2(0f, 0f);
            hintRect.sizeDelta = new Vector2(700f, 64f);
            hintRect.anchoredPosition = new Vector2(40f, 22f);
            hintText.color = MutedColor;
        }

        private static RectTransform CreateEmpty(string objectName, Transform parent, Vector2 size, Vector2 position)
        {
            var obj = new GameObject(objectName, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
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

        private static Text CreateText(string objectName, Transform parent, string value, int fontSize, FontStyle style, TextAnchor alignment)
        {
            Text text = CombatUIFactory.CreateText(objectName, parent, value);
            if (style == FontStyle.Bold) CombatUITheme.StyleText(text, TextRole.BodyBold);
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void AddShadow(GameObject target)
        {
            Shadow shadow = target.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
