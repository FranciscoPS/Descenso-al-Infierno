using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DescensoCartas3D
{
    /// <summary>
    /// Habilita el botón "Ready" solo cuando hay al menos <see cref="requiredCards"/>
    /// cartas colocadas en el tablero. Muestra el conteo y, al pulsar, dispara onReady.
    /// </summary>
    public class ReadyController : MonoBehaviour
    {
        [SerializeField] private BoardManager3D board;
        [SerializeField] private Button readyButton;
        [SerializeField] private Text counterLabel;
        [SerializeField] private int requiredCards = 3;

        [Tooltip("Se invoca al pulsar Ready cuando hay suficientes cartas (aquí engancha tu 'continuar').")]
        public UnityEvent onReady;

        private int _lastCount = -1;
        private bool _ready;

        private void Awake()
        {
            if (board == null) board = FindAnyObjectByType<BoardManager3D>();
            if (readyButton != null) readyButton.onClick.AddListener(OnReadyPressed);
        }

        private void Update()
        {
            if (board == null) return;

            int count = board.CountOccupied();
            if (count == _lastCount) return;   // solo refresca cuando cambia el conteo

            _lastCount = count;
            _ready = count >= requiredCards;
            if (readyButton != null) readyButton.interactable = _ready;
            if (counterLabel != null) counterLabel.text = $"Cartas en tablero: {count}/{requiredCards}";
        }

        private void OnReadyPressed()
        {
            if (!_ready) return;
            Debug.Log($"[Descenso] Ready confirmado con {_lastCount} cartas.");
            onReady?.Invoke();
        }
    }
}
