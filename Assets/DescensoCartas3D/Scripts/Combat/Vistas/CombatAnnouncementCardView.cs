using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Una tarjeta de título dentro de Resources/UI/Anuncios. Hay tres, una por peso (evento, mayor, desenlace):
    /// su posición, tamaño, fuente e icono se editan en el prefab. El tamaño de fuente del título es el máximo;
    /// si la frase no cabe se reduce hasta <see cref="minFontSize"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatAnnouncementCardView : MonoBehaviour
    {
        public CanvasGroup group;
        public RectTransform plate;
        public Image plateImage;
        public Image accentTop;
        public Image accentBottom;
        public Graphic glow;
        public Image timer;
        public RectTransform content;
        public RawImage icon;
        public Text title;
        public Shadow titleOutline;
        public Image gemLeft;
        public Image gemRight;

        [Header("Ajuste del texto")]
        [Min(8)] public int minFontSize = 26;
        [Tooltip("Margen horizontal entre la placa y el contenido.")]
        public float padX = 44f;
        public float iconGap = 22f;
        [Range(0f, 1f)] public float glowAlpha = 0.28f;

        public RectTransform Rect => (RectTransform)transform;
    }
}
