using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    /// <summary>
    /// Hace girar una pieza de un efecto sobre sus propios ejes: las dos estelas que se enroscan alrededor del orbe del
    /// Mago, un sello que gira despacio. Los grados por segundo se editan en el prefab. Con un congelado de golpe
    /// (<see cref="VfxCel.Congelar"/>) se para con el resto del efecto.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxGiro : MonoBehaviour
    {
        [Tooltip("Grados por segundo sobre los ejes locales X, Y y Z.")]
        public Vector3 gradosPorSegundo = new Vector3(720f, 0f, 0f);

        private void Update()
        {
            if (VfxCel.Congelado) return;
            Avanzar(Time.deltaTime);
        }

        /// <summary>Gira <paramref name="segundos"/>. Lo llama Update; el banco de pruebas lo llama cuadro a cuadro.</summary>
        public void Avanzar(float segundos)
        {
            transform.localRotation *= Quaternion.Euler(gradosPorSegundo * segundos);
        }
    }
}
