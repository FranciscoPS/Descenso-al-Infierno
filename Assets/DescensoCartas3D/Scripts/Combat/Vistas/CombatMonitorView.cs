using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>Vista del registro de combate de la esquina (Resources/UI/RegistroCombate).</summary>
    [DisallowMultipleComponent]
    public sealed class CombatMonitorView : MonoBehaviour
    {
        public Text logText;
        [Min(2)] public int maxLines = 4;
    }
}
