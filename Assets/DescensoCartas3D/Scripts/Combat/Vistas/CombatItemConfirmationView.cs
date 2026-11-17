using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Vista de la pregunta de confirmación al usar un objeto (Resources/UI/ConfirmacionObjeto).</summary>
    [DisallowMultipleComponent]
    public sealed class CombatItemConfirmationView : MonoBehaviour
    {
        public RectTransform panel;
        [Tooltip("Carta del objeto: una instancia anidada del prefab CartaObjeto.")]
        public CombatItemCardUI itemCard;
        public Vector2 cardSize = new Vector2(190f, 264f);
        public Text actorText;
        public Text itemNameText;
        public Text descriptionText;
        public Text impactText;
        public Button confirmButton;
        public Button cancelButton;
    }
}
