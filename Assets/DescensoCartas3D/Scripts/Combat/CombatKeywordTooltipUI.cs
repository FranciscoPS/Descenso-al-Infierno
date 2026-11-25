using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// The drawing of a keyword, next to the pointer: a 3 × 2 section with the boss at the front, the
    /// hero's card and the cells the word refers to blinking. "Adyacentes" lights the cells to the sides and
    /// behind the card (never the diagonals), "detrás" the cell behind it, "frente" the row next to the boss.
    /// The front is always where the boss is: for a card in the bottom section the boss is on top, for one in
    /// the right section it is on the left (so "detrás" is to the right), as the camera sees the table
    /// (<see cref="UseCard"/>). The panel is the prefab Resources/UI/TooltipPalabraClave
    /// (<see cref="CombatKeywordTooltipView"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CombatKeywordTooltipView))]
    public sealed class CombatKeywordTooltipUI : MonoBehaviour
    {
        public const string PrefabName = "TooltipPalabraClave";
        private const int Columns = 3;
        private const float ScreenMargin = 6f;

        private static CombatKeywordTooltipUI _instance;
        /// <summary>Quarter turns (counterclockwise) of the drawing for the card being read; 0 = boss on top.</summary>
        private static int _quarterTurns;

        private readonly bool[] _lit = new bool[6];
        private CombatKeywordTooltipView _view;
        private CanvasGroup _group;
        private RectTransform _rect;
        private CombatKeyword _keyword;
        private int _heroCell = -1;
        private float _shownAt;

        /// <summary>Show the drawing of <paramref name="keyword"/> next to a screen point.</summary>
        public static void Show(CombatKeyword keyword, Vector2 screenPoint, Canvas canvas)
        {
            if (keyword == CombatKeyword.None)
            {
                Hide();
                return;
            }
            CombatKeywordTooltipUI tooltip = Resolve(canvas);
            if (tooltip != null) tooltip.Present(keyword, screenPoint);
        }

        public static void Hide()
        {
            if (_instance != null && _instance.gameObject.activeSelf) _instance.gameObject.SetActive(false);
        }

        /// <summary>
        /// The card whose text is being read (the open hero card). Its section decides where the front is: the
        /// direction away from the boss ("detrás") is taken as the main camera sees it from that slot, so the drawing
        /// matches the table. A card that is not on the board (or no card) leaves the boss on top.
        /// </summary>
        public static void UseCard(Card3D card)
        {
            int turns = QuarterTurnsFor(card, Camera.main);
            if (turns == _quarterTurns) return;
            _quarterTurns = turns;
            if (_instance != null && _instance.gameObject.activeSelf) _instance.Configure(_instance._keyword);
        }

        private static int QuarterTurnsFor(Card3D card, Camera camera)
        {
            BoardSlot slot = card != null ? card.Slot : null;
            BoardSection section = slot != null ? slot.Section : null;
            if (section == null) return 0;
            Vector3 outward = BoardSection.SideToDirection(section.SectionSide);
            if (camera == null) return QuarterTurns(new Vector2(outward.x, outward.z));
            Vector3 from = camera.WorldToScreenPoint(slot.transform.position);
            Vector3 to = camera.WorldToScreenPoint(slot.transform.position + outward);
            if (from.z <= 0f || to.z <= 0f) return QuarterTurns(new Vector2(outward.x, outward.z));
            return QuarterTurns(new Vector2(to.x - from.x, to.y - from.y));
        }

        /// <summary>
        /// Quarter turns (counterclockwise, 0–3) that bring the drawing's "detrás", which points down in the prefab,
        /// onto <paramref name="behindOnScreen"/>: down 0, right 1, up 2, left 3. The nearest of the four wins.
        /// </summary>
        internal static int QuarterTurns(Vector2 behindOnScreen)
        {
            if (behindOnScreen.sqrMagnitude < 1e-8f) return 0;
            float degrees = Mathf.Atan2(behindOnScreen.y, behindOnScreen.x) * Mathf.Rad2Deg + 90f;
            int turns = Mathf.RoundToInt(degrees / 90f) % 4;
            return turns < 0 ? turns + 4 : turns;
        }

        private static CombatKeywordTooltipUI Resolve(Canvas canvas)
        {
            if (_instance != null) return _instance;
            Canvas root = canvas != null ? canvas.rootCanvas : CombatUIFactory.FindOrCreateCanvas();
            CombatKeywordTooltipView view = CombatUIViews.Resolve<CombatKeywordTooltipView>(root.transform, PrefabName);
            if (view == null) return null;
            _instance = view.GetComponent<CombatKeywordTooltipUI>();
            if (_instance == null) _instance = view.gameObject.AddComponent<CombatKeywordTooltipUI>();
            _instance.Initialize();
            return _instance;
        }

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (_view != null) return;
            _view = GetComponent<CombatKeywordTooltipView>();
            _rect = (RectTransform)transform;
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Present(CombatKeyword keyword, Vector2 screenPoint)
        {
            Initialize();
            bool appearing = !gameObject.activeSelf;
            if (appearing || keyword != _keyword)
            {
                Configure(keyword);
                if (appearing) _shownAt = Time.unscaledTime;
            }
            if (appearing)
            {
                gameObject.SetActive(true);
                _group.alpha = 0f;
            }
            transform.SetAsLastSibling();
            Position(screenPoint);
            Animate();
        }

        private void Configure(CombatKeyword keyword)
        {
            _keyword = keyword;
            Orient();
            System.Array.Clear(_lit, 0, _lit.Length);
            _heroCell = -1;
            switch (keyword)
            {
                case CombatKeyword.Adjacent:
                    _heroCell = Cell(1, 0);
                    Light(0, 0);
                    Light(2, 0);
                    Light(1, 1);
                    break;
                case CombatKeyword.Behind:
                    _heroCell = Cell(1, 0);
                    Light(1, 1);
                    break;
                case CombatKeyword.Front:
                    _heroCell = Cell(1, 1);
                    Light(0, 0);
                    Light(1, 0);
                    Light(2, 0);
                    break;
            }

            if (_view.hero != null)
            {
                bool hasHero = _heroCell >= 0 && _heroCell < _view.cells.Length && _view.cells[_heroCell] != null;
                _view.hero.gameObject.SetActive(hasHero);
                if (hasHero) _view.hero.position = _view.cells[_heroCell].rectTransform.position;
            }
            if (_view.bossGlow != null) _view.bossGlow.gameObject.SetActive(keyword == CombatKeyword.Front);
        }

        /// <summary>
        /// Turns the drawing so the boss sits where the table shows it; the pieces that must read upright (the
        /// Judge's portrait and frame, the hero's card) turn back. Done before the hero is placed on its cell.
        /// </summary>
        private void Orient()
        {
            if (_view.dibujo == null) return;
            float degrees = 90f * _quarterTurns;
            _view.dibujo.localRotation = Quaternion.Euler(0f, 0f, degrees);
            if (_view.derechos != null)
                for (int i = 0; i < _view.derechos.Length; i++)
                    if (_view.derechos[i] != null) _view.derechos[i].localRotation = Quaternion.Euler(0f, 0f, -degrees);
            // On its side the panel is narrower where the Judge sits: its landscape portrait shrinks to fit.
            float judgeScale = (_quarterTurns & 1) == 1 ? _view.escalaJefeDeLado : 1f;
            if (_view.jefe != null)
                for (int i = 0; i < _view.jefe.Length; i++)
                    if (_view.jefe[i] != null) _view.jefe[i].localScale = Vector3.one * judgeScale;
        }

        private static int Cell(int column, int row) => row * Columns + column;
        private void Light(int column, int row) => _lit[Cell(column, row)] = true;

        private void Update()
        {
            Animate();
            PerformanceFrameBudget.RequestFullRate(0.1f);
        }

        private void Animate()
        {
            if (_view == null) return;
            float now = Time.unscaledTime;
            float wave = 0.5f + 0.5f * Mathf.Cos((now - _shownAt) * _view.blinkRate * Mathf.PI * 2f);
            for (int i = 0; i < _view.cells.Length; i++)
            {
                if (_view.cells[i] == null) continue;
                _view.cells[i].color = _lit[i] ? Color.Lerp(_view.cellLitDim, _view.cellLit, wave) : _view.cellNormal;
            }
            if (_view.bossGlow != null && _view.bossGlow.gameObject.activeSelf)
            {
                Color glow = _view.bossGlow.color;
                glow.a = 0.25f + 0.6f * wave;
                _view.bossGlow.color = glow;
            }
            _group.alpha = _view.fadeIn > 0f ? Mathf.Clamp01((now - _shownAt) / _view.fadeIn) : 1f;
        }

        /// <summary>
        /// Below and to the right of the pointer; when that side has no room the panel flips to the other side of
        /// the pointer instead of sliding under it, so it never covers the word being read.
        /// </summary>
        private void Position(Vector2 screenPoint)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            Canvas root = canvas.rootCanvas;
            var canvasRect = (RectTransform)root.transform;
            Camera camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, camera, out Vector2 pointer))
                return;
            Rect area = canvasRect.rect;
            Vector2 size = _rect.rect.size;
            Vector2 offset = _view.pointerOffset;
            float x = pointer.x + offset.x;
            if (x + size.x > area.xMax - ScreenMargin) x = pointer.x - offset.x - size.x;
            float y = pointer.y + offset.y;
            if (y - size.y < area.yMin + ScreenMargin) y = pointer.y - offset.y + size.y;
            x = Mathf.Clamp(x, area.xMin + ScreenMargin, area.xMax - size.x - ScreenMargin);
            y = Mathf.Clamp(y, area.yMin + size.y + ScreenMargin, area.yMax - ScreenMargin);
            _rect.anchoredPosition = new Vector2(x, y);
        }
    }
}
