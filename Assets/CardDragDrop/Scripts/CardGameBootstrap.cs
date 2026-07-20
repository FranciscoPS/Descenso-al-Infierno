using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardDragDrop
{
    /// <summary>
    /// Arma TODA la escena de prueba en tiempo de ejecucion: camara, EventSystem,
    /// Canvas, tablero de casillas y mano de cartas, y conecta todas las referencias.
    ///
    /// USO: crea un GameObject vacio en una escena vacia, agregale este componente
    /// y dale Play. No hace falta configurar nada mas en el Inspector (aunque puedes
    /// ajustar los valores de abajo).
    /// </summary>
    public class CardGameBootstrap : MonoBehaviour
    {
        [Header("Tablero")]
        [SerializeField] private int columns = 5;
        [SerializeField] private int rows = 3;
        [SerializeField] private Vector2 cellSize = new Vector2(130f, 180f);
        [SerializeField] private float cellSpacing = 12f;
        [SerializeField] private float boardVerticalOffset = 90f;

        [Header("Mano")]
        [SerializeField] private int cardCount = 5;
        [SerializeField] private Vector2 cardSize = new Vector2(118f, 168f);
        [SerializeField] private float cardSpacing = 16f;
        [SerializeField] private float handBottomOffset = 150f;

        private Canvas _canvas;
        private RectTransform _dragLayer;
        private BoardManager _board;
        private HandManager _hand;
        private Font _font;

        private static readonly Color[] CardPalette =
        {
            new Color(0.79f, 0.24f, 0.24f),
            new Color(0.24f, 0.45f, 0.79f),
            new Color(0.28f, 0.66f, 0.36f),
            new Color(0.72f, 0.55f, 0.20f),
            new Color(0.55f, 0.32f, 0.71f),
            new Color(0.20f, 0.63f, 0.66f),
            new Color(0.80f, 0.45f, 0.62f),
        };

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureCamera();
            EnsureEventSystem();
            BuildCanvas();
            BuildBoard();
            BuildHand();
            BuildInstructions();
            _dragLayer.SetAsLastSibling();   // asegura que las cartas arrastradas queden arriba
        }

        // ---------------------------------------------------------------- Infra basica
        private void EnsureCamera()
        {
            if (Camera.main != null) return;
            var camGO = new GameObject("Main Camera", typeof(Camera));
            camGO.tag = "MainCamera";
            var cam = camGO.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.07f, 0.10f);
            cam.orthographic = true;
        }

        private void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private void BuildCanvas()
        {
            var canvasGO = new GameObject("Canvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGO.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Managers (solo logica): los colgamos del bootstrap para no ensuciar el Canvas.
            _board = new GameObject("BoardManager").AddComponent<BoardManager>();
            _board.transform.SetParent(transform, false);
            _hand = new GameObject("HandManager").AddComponent<HandManager>();
            _hand.transform.SetParent(transform, false);

            // Capa de arrastre: rect vacio (sin Image => no bloquea raycasts).
            _dragLayer = CreateFullScreenChild("DragLayer", _canvas.transform);
        }

        // ---------------------------------------------------------------- Tablero
        private void BuildBoard()
        {
            var panel = CreateUIObject("Board", _canvas.transform, out RectTransform rt, out Image img);
            img.color = new Color(0.10f, 0.11f, 0.16f, 0.85f);
            img.raycastTarget = false;

            const float padding = 24f;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            float w = columns * cellSize.x + (columns - 1) * cellSpacing + padding * 2f;
            float h = rows * cellSize.y + (rows - 1) * cellSpacing + padding * 2f;
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(0f, boardVerticalOffset);

            var grid = panel.AddComponent<GridLayoutGroup>();
            grid.cellSize = cellSize;
            grid.spacing = new Vector2(cellSpacing, cellSpacing);
            grid.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.childAlignment = TextAnchor.MiddleCenter;

            int total = rows * columns;
            for (int i = 0; i < total; i++)
                CreateCell(panel.transform, i);
        }

        private void CreateCell(Transform parent, int index)
        {
            var go = new GameObject($"Cell_{index}", typeof(RectTransform), typeof(Image), typeof(GridCell));
            go.transform.SetParent(parent, false);
            var cell = go.GetComponent<GridCell>();
            cell.Init();
            _board.Register(cell);
        }

        // ---------------------------------------------------------------- Mano
        private void BuildHand()
        {
            var panel = CreateUIObject("Hand", _canvas.transform, out RectTransform rt, out Image img);
            img.color = new Color(0f, 0f, 0f, 0f);   // contenedor invisible
            img.raycastTarget = false;

            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            float totalW = cardCount * cardSize.x + (cardCount - 1) * cardSpacing;
            rt.sizeDelta = new Vector2(totalW + 80f, cardSize.y + 60f);
            rt.anchoredPosition = new Vector2(0f, handBottomOffset);

            _hand.Init(_board, rt);

            float startX = -totalW / 2f + cardSize.x / 2f;
            for (int i = 0; i < cardCount; i++)
            {
                var home = new Vector2(startX + i * (cardSize.x + cardSpacing), 0f);
                CreateCard(rt, i, home);
            }
        }

        private void CreateCard(RectTransform handRect, int index, Vector2 home)
        {
            var go = new GameObject($"Card_{index}",
                typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Outline), typeof(Card));
            var rt = (RectTransform)go.transform;
            rt.SetParent(handRect, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = cardSize;

            go.GetComponent<Image>().color = CardPalette[index % CardPalette.Length];

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
            outline.effectDistance = new Vector2(3f, -3f);

            CreateLabel(rt, (index + 1).ToString());

            var card = go.GetComponent<Card>();
            card.Initialize(_canvas, _dragLayer, _hand, home);
            _hand.Register(card);
        }

        // ---------------------------------------------------------------- UI helpers
        private void CreateLabel(RectTransform parent, string text)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = _font;
            t.fontSize = 48;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;
        }

        private void BuildInstructions()
        {
            var go = new GameObject("Instructions", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_canvas.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(1400f, 60f);
            rt.anchoredPosition = new Vector2(0f, -24f);

            var t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = 28;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(1f, 1f, 1f, 0.85f);
            t.raycastTarget = false;
            t.text = "Click en una carta para seleccionarla  -  arrastrala a una casilla verde para colocarla";
        }

        private GameObject CreateUIObject(string name, Transform parent, out RectTransform rt, out Image img)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            img = go.GetComponent<Image>();
            return go;
        }

        private RectTransform CreateFullScreenChild(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }
    }
}
