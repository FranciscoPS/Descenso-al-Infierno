using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Una ficha de la ecuación de la tirada (plantilla dentro de VentanaTirada).</summary>
    [DisallowMultipleComponent]
    public sealed class CombatRollChipView : MonoBehaviour
    {
        public Image background;
        public Outline outline;
        [Tooltip("Resplandor que respira detrás de la ficha (solo en la del total).")]
        public Graphic glow;
        public RawImage icon;
        public Text value;
        public Text caption;
        [Tooltip("Cuánto se oscurece el color del término en el fondo de la ficha.")]
        [Range(0f, 1f)] public float darken = 0.72f;
        [Range(0f, 1f)] public float outlineAlpha = 0.7f;
        [Tooltip("Si está activo el número va en blanco; si no, toma el color del término aclarado.")]
        public bool whiteValue;

        public RectTransform Rect => (RectTransform)transform;
    }
}
