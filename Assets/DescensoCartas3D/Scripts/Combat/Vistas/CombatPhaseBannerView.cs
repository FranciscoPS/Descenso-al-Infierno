using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Vista de la banda superior de fase y turno (Resources/UI/BannerFase).</summary>
    [DisallowMultipleComponent]
    public sealed class CombatPhaseBannerView : MonoBehaviour
    {
        public Image background;
        public Text phaseText;
        public Text instructionText;

        [Header("Pulso al cambiar el mensaje")]
        [Min(0.1f)] public float pulseDuration = 0.7f;
        [Min(1f)] public float pulseScale = 1.13f;

        [Header("Color del título según la fase")]
        public Color normalColor = new Color(0.955f, 0.905f, 0.810f, 1f);
        public Color preparationColor = new Color(0.965f, 0.850f, 0.540f, 1f);
        public Color bossColor = new Color(0.945f, 0.385f, 0.430f, 1f);
        public Color victoryColor = new Color(0.700f, 1.000f, 0.900f, 1f);
        public Color rollColor = new Color(0.560f, 0.820f, 1.000f, 1f);
    }
}
