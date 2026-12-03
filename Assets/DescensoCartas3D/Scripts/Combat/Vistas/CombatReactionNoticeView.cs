using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// El aviso de la reacción al golpe del Juez (DAI-37): un panel pequeño, sin velo ni [X], que no recibe clics. Dice si
    /// queda un objeto de la mano que mejore el golpe y, en una línea por héroe golpeado, cómo va a quedar. Es el prefab
    /// Resources/UI/AvisoObjeto: el sitio, el ancho, los textos y los colores se editan ahí; <see cref="CombatReactionNoticeUI"/>
    /// solo los rellena, lo muestra y lo esconde.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatReactionNoticeView : MonoBehaviour
    {
        [Header("Partes")]
        public Text titleText;
        [Tooltip("Una línea por héroe golpeado. El alto del panel sigue a este texto; el ancho y el sitio son los del prefab.")]
        public Text linesText;

        [Header("Título")]
        [Tooltip("Mientras algún objeto de la mano mejora el golpe.")]
        public string tituloConObjetos = "OBJETO DISPONIBLE";
        [Tooltip("Cuando ya no queda ninguno que lo mejore y solo falta aceptar.")]
        public string tituloSinObjetos = "SIN MÁS OBJETOS";

        [Header("Línea de cada héroe golpeado")]
        [Tooltip("{heroe}, {golpe} y {resultado}. Admite texto enriquecido.")]
        public string linea = "<b>{heroe}</b> · {golpe} · {resultado}";
        [Tooltip("{golpe} tal como está ahora: {valor} es el daño.")]
        public string golpe = "{valor} de daño";
        [Tooltip("{golpe} cuando el objeto bajo el cursor cambia el daño.")]
        public string golpeConObjeto = "{antes} → {despues}";
        public string cae = "CAE";
        [Tooltip("{valor}: los PV con los que queda tras el impacto.")]
        public string queda = "QUEDA CON {valor} PV";
        [Tooltip("Se añade a «queda» y a «si lo eliges» cuando después del impacto se cura (Un paso atrás).")]
        public string cura = " +{valor}";
        [Tooltip("En lugar de «queda», cuando el objeto va a un solo héroe y lo pueden recibir varios. {valor}: los PV con los que queda si lo recibe él.")]
        public string siLoEliges = "SI LO ELIGES: {valor} PV";

        [Header("Colores del resultado")]
        public Color colorCae = new Color(1f, 0.45f, 0.4f, 1f);
        public Color colorQueda = new Color(0.955f, 0.905f, 0.81f, 1f);
        [Tooltip("El resultado con el objeto que está bajo el cursor.")]
        public Color colorConObjeto = new Color(0.55f, 1f, 0.9f, 1f);
    }
}
