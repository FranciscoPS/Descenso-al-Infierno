using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Reloj de recarga del botón Habilidad en la carta en grande (Resources/UI/DetalleCarta, hijo
    /// Content/ActionsColumn/Ability/Recarga): un chip con el reloj de arena y los turnos que faltan para volver a
    /// usar la habilidad. Sólo se ve mientras la habilidad está en recarga. <see cref="CombatButtonFx"/> lo deja fuera
    /// de su gris, así el número se lee aunque el botón esté apagado. Colores, tamaños y posición se editan en el prefab;
    /// el juego sólo escribe el número.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatRecargaView : MonoBehaviour
    {
        [Tooltip("Pictograma del reloj de arena (Resources/UI/Iconos/Icono_Hourglass).")]
        public RawImage icono;
        [Tooltip("Turnos que faltan para poder usar la habilidad.")]
        public Text numero;

        /// <summary>Muestra los turnos que faltan; con 0 o menos (habilidad lista) el chip se oculta.</summary>
        public void Mostrar(int turnos)
        {
            bool visible = turnos > 0;
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
            if (!visible) return;
            if (icono != null && icono.texture == null) icono.texture = CombatVfxIcons.Get(VfxIcon.Hourglass);
            if (numero != null)
            {
                string texto = turnos.ToString();
                if (numero.text != texto) numero.text = texto;
            }
        }
    }
}
