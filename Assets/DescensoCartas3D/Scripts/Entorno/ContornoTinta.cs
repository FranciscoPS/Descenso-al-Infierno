using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>
    /// Contorno de tinta de todo lo sólido (plataforma, ruinas, rocas, marcos de carta): una línea donde hay silueta o
    /// arista. Va en la cámara y se aplica antes de los transparentes, así que los efectos y los sprites de las cartas
    /// no reciben líneas encima. Todo se ajusta desde el Inspector.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ContornoTinta : MonoBehaviour
    {
        [SerializeField] private Shader shader;
        public Color tinta = new Color(0.03f, 0.10f, 0.11f, 1f);
        [Range(0.5f, 4f)] public float grosor = 1.25f;
        [Tooltip("Salto relativo de profundidad que cuenta como silueta.")]
        [Range(0.001f, 0.2f)] public float umbralProfundidad = 0.02f;
        [Tooltip("Cambio de normal que cuenta como arista.")]
        [Range(0.01f, 2f)] public float umbralNormal = 0.35f;
        [Range(0f, 1f)] public float fuerza = 0.95f;
        [Tooltip("Fuerza de la línea a partir de la distancia 'lejos': las ruinas del fondo se dibujan más suaves.")]
        [Range(0f, 1f)] public float fuerzaLejos = 0.35f;
        [Min(1f)] public float lejos = 60f;

        private Material _material;
        private Camera _camera;

        private static readonly int ColorTintaId = Shader.PropertyToID("_ColorTinta");
        private static readonly int GrosorId = Shader.PropertyToID("_Grosor");
        private static readonly int UmbralProfId = Shader.PropertyToID("_UmbralProf");
        private static readonly int UmbralNormalId = Shader.PropertyToID("_UmbralNormal");
        private static readonly int FuerzaId = Shader.PropertyToID("_Fuerza");
        private static readonly int FuerzaLejosId = Shader.PropertyToID("_FuerzaLejos");
        private static readonly int LejosId = Shader.PropertyToID("_Lejos");

        public void AsignarShader(Shader value) => shader = value;

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            if (_camera != null) _camera.depthTextureMode |= DepthTextureMode.DepthNormals;
        }

        private void OnDisable()
        {
            if (_material != null)
            {
                if (Application.isPlaying) Destroy(_material); else DestroyImmediate(_material);
                _material = null;
            }
        }

        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (shader == null || !shader.isSupported)
            {
                Graphics.Blit(source, destination);
                return;
            }
            if (_material == null) _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _material.SetColor(ColorTintaId, tinta);
            // El grosor se da para 1080 líneas y se escala con la resolución, para que el dibujo no cambie.
            _material.SetFloat(GrosorId, grosor * Mathf.Max(0.5f, source.height / 1080f));
            _material.SetFloat(UmbralProfId, umbralProfundidad);
            _material.SetFloat(UmbralNormalId, umbralNormal);
            _material.SetFloat(FuerzaId, fuerza);
            _material.SetFloat(FuerzaLejosId, fuerzaLejos);
            _material.SetFloat(LejosId, lejos);
            Graphics.Blit(source, destination, _material);
        }
    }
}
