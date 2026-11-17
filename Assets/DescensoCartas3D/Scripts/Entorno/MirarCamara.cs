using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>Mantiene un plano (un halo, un resplandor) de cara a la cámara principal.</summary>
    [ExecuteAlways]
    public sealed class MirarCamara : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera != null) transform.rotation = camera.transform.rotation;
        }
    }
}
