using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DescensoCartas3D
{
    public class ReadyController : MonoBehaviour
    {
        [SerializeField] private BoardManager3D board;
        [SerializeField] private Button readyButton;
        [SerializeField] private Text counterLabel;
        [SerializeField, Min(1)] private int requiredCards = 3;

        public UnityEvent onReady;

        private int _lastCount = -1;
        private bool _ready;
        private BoardManager3D _boundBoard;
        private Button _boundButton;

        private void Awake()
        {
            if (board == null) board = FindAnyObjectByType<BoardManager3D>();
        }

        private void OnEnable()
        {
            if (Application.isPlaying) Bind();
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void OnValidate()
        {
            requiredCards = Mathf.Max(1, requiredCards);
        }

        public void Configure(BoardManager3D boardManager, Button button, Text label)
        {
            bool rebind = Application.isPlaying && isActiveAndEnabled;
            if (rebind) Unbind();

            board = boardManager;
            readyButton = button;
            counterLabel = label;
            _lastCount = -1;

            if (rebind) Bind();
        }

        private void Bind()
        {
            _boundBoard = board;
            _boundButton = readyButton;
            if (_boundBoard != null) _boundBoard.OccupancyChanged += Refresh;
            if (_boundButton != null) _boundButton.onClick.AddListener(OnReadyPressed);
            _lastCount = -1;
            Refresh();
        }

        private void Unbind()
        {
            if (_boundBoard != null) _boundBoard.OccupancyChanged -= Refresh;
            if (_boundButton != null) _boundButton.onClick.RemoveListener(OnReadyPressed);
            _boundBoard = null;
            _boundButton = null;
        }

        private void Refresh()
        {
            int count = board != null ? board.CountOccupied() : 0;
            if (count == _lastCount) return;

            _lastCount = count;
            _ready = count >= requiredCards;
            if (readyButton != null) readyButton.interactable = _ready;
            if (counterLabel != null) counterLabel.text = $"Cartas en tablero: {count}/{requiredCards}";
        }

        private void OnReadyPressed()
        {
            if (_ready) onReady?.Invoke();
        }
    }
}
