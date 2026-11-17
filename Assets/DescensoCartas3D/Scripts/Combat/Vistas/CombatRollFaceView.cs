using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Una cara de dado en la ventana de tirada (plantilla dentro de VentanaTirada).</summary>
    [DisallowMultipleComponent]
    public sealed class CombatRollFaceView : MonoBehaviour
    {
        public Text value;

        public RectTransform Rect => (RectTransform)transform;
    }
}
