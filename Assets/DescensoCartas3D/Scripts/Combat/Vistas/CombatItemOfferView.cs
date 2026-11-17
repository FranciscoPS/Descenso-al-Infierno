using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Vista de la oferta de objetos tras una ronda (Resources/UI/OfertaObjetos).</summary>
    [DisallowMultipleComponent]
    public sealed class CombatItemOfferView : MonoBehaviour
    {
        public Text titleText;
        public Text promptText;
        public RectTransform cardsRoot;
        public Button confirmButton;
        public Text confirmLabel;

        [Header("Cartas")]
        public Vector2 cardSize = new Vector2(244f, 338f);
        public float cardSpacing = 278f;
        [Min(0f)] public float hoverLift = 28f;
        [Min(1f)] public float hoverScale = 1.07f;
    }
}
