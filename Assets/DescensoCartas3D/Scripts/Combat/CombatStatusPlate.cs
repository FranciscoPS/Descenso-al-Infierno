using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Root of a name/health plate prefab (Resources/UI/PlacaEstadoHeroe and PlacaEstadoJefe).
    /// The prefab owns the look: size, fonts, colours, the bar, the shield chip. The code only
    /// writes values into these references and moves the plate above its card, so anything you
    /// change in the prefab shows up as is. Leave a reference empty to drop that element.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatStatusPlate : MonoBehaviour
    {
        [Tooltip("Elevación de la placa sobre el centro de la carta, a lo largo del 'arriba' de la cámara (unidades de mundo).")]
        [SerializeField, Min(0f)] private float lift = 0.32f;
        [SerializeField] private Text nameText;
        [SerializeField] private Text healthText;
        [SerializeField] private Text shieldText;
        [SerializeField] private Image healthFill;
        [SerializeField] private Image ghostFill;
        [SerializeField] private Image flashOverlay;
        [SerializeField] private Image shieldChip;
        [SerializeField] private RawImage shieldIcon;

        public float Lift => lift;
        public RectTransform Rect => (RectTransform)transform;
        public Text NameText => nameText;
        public Text HealthText => healthText;
        public Text ShieldText => shieldText;
        public Image HealthFill => healthFill;
        public Image GhostFill => ghostFill;
        public Image FlashOverlay => flashOverlay;
        public Image ShieldChip => shieldChip;
        public RawImage ShieldIcon => shieldIcon;
    }
}
