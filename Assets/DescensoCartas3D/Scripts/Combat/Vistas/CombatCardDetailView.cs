using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Vista de la carta en grande que se abre al elegir acción (Resources/UI/DetalleCarta). El juego sólo le pone el
    /// sprite de la carta elegida; dónde va la ilustración, su tamaño y su recorte se editan en el prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatCardDetailView : MonoBehaviour
    {
        [Tooltip("Imagen que recibe la ilustración de la carta elegida (el sprite 'Card Image' de su Card3D).")]
        public Image ilustracion;
        [Tooltip("Se muestra en lugar de la ilustración cuando la carta no tiene sprite asignado. Puede quedar vacío.")]
        public Sprite ilustracionPorDefecto;
        [Tooltip("Reloj con los turnos que faltan, sobre el botón Habilidad (solo se ve mientras la habilidad está en recarga).")]
        public CombatRecargaView recargaHabilidad;
        [Tooltip("Las cadenas del Juez sobre el botón Mover (solo se ven mientras el héroe está encadenado).")]
        public CombatCadenasBotonView cadenasMover;

        public void Mostrar(Sprite sprite)
        {
            if (ilustracion == null) return;
            Sprite shown = sprite != null ? sprite : ilustracionPorDefecto;
            ilustracion.sprite = shown;
            ilustracion.enabled = shown != null;
        }
    }
}
