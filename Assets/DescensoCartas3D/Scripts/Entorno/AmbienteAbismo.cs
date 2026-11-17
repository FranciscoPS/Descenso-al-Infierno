using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>
    /// La atmósfera del nivel, editable desde el Inspector: dirección de la luz de las piedras y niebla por distancia y
    /// por profundidad. Publica los valores como globales de shader, de modo que todas las piezas con
    /// Descenso/Entorno/PiedraCel se funden igual con el fondo. Va en la raíz del prefab del entorno.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class AmbienteAbismo : MonoBehaviour
    {
        [Header("Luz de las piedras")]
        [Tooltip("Hacia dónde está la luz (no hace falta normalizar). La luz cenital aclara las caras que miran arriba.")]
        public Vector3 haciaLaLuz = new Vector3(-0.4f, 0.8f, -0.45f);

        [Header("Niebla por distancia a la cámara")]
        public Color nieblaCerca = new Color(0.10f, 0.36f, 0.38f);
        public Color nieblaLejos = new Color(0.25f, 0.64f, 0.62f);
        [Min(0f)] public float inicio = 16f;
        [Min(0.1f)] public float fin = 62f;
        [Range(0f, 1f)] public float maximo = 0.94f;

        [Header("Niebla por profundidad (bajo la plataforma)")]
        [Tooltip("Altura del mundo por debajo de la cual la niebla empieza a espesar.")]
        public float alturaInicio = -2f;
        [Min(0.1f)] public float espesor = 22f;
        [Range(0f, 1f)] public float fuerzaProfundidad = 0.9f;

        private static readonly int LuzDirId = Shader.PropertyToID("_AbLuzDir");
        private static readonly int NieblaCercaId = Shader.PropertyToID("_AbNieblaCerca");
        private static readonly int NieblaLejosId = Shader.PropertyToID("_AbNieblaLejos");
        private static readonly int NieblaRangoId = Shader.PropertyToID("_AbNieblaRango");
        private static readonly int NieblaAlturaId = Shader.PropertyToID("_AbNieblaAltura");

        private void OnEnable() => Aplicar();
        private void OnValidate() => Aplicar();
        private void Update() => Aplicar();

        public void Aplicar()
        {
            Vector3 light = haciaLaLuz.sqrMagnitude > 1e-4f ? haciaLaLuz.normalized : Vector3.up;
            Shader.SetGlobalVector(LuzDirId, new Vector4(light.x, light.y, light.z, 0f));
            Shader.SetGlobalColor(NieblaCercaId, nieblaCerca);
            Shader.SetGlobalColor(NieblaLejosId, nieblaLejos);
            Shader.SetGlobalVector(NieblaRangoId, new Vector4(inicio, Mathf.Max(inicio + 0.1f, fin), maximo, 0f));
            Shader.SetGlobalVector(NieblaAlturaId, new Vector4(alturaInicio, espesor, fuerzaProfundidad, 0f));
        }
    }
}
