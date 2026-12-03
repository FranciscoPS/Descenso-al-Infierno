using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Vista de la pregunta de confirmación al usar un objeto (Resources/UI/ConfirmacionObjeto), en el turno de un héroe y en la
    /// reacción al golpe del Juez (DAI-37).
    /// </summary>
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

        [Tooltip("En lugar del héroe, en la reacción al golpe del Juez, cuando el golpe cae sobre varios y el objeto no va a uno solo (Una pizca de veneno).")]
        public string contraElGolpe = "CONTRA EL GOLPE DEL JUEZ";
    }
}
