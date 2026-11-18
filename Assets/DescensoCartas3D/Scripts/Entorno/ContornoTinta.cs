using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DescensoCartas3D.Entorno
{
    /// <summary>
    /// Contorno de tinta de todo lo sólido (plataforma, ruinas, rocas, marcos de carta): una línea donde hay silueta o
    /// arista. Va en la cámara y se aplica antes de los transparentes, así que los efectos y los sprites de las cartas
    /// no reciben líneas encima. Todo se ajusta desde el Inspector.
    ///
    /// Las piezas cuyo material tiene activo "Sin aristas de tinta" (<c>_SinAristasDeTinta</c> en PiedraCel) reciben
    /// línea solo en su silueta, no en las aristas entre sus caras: antes del posproceso se dibujan en una máscara con
    /// el paso <see cref="PasoMascara"/> de su propio shader (que comprueba la profundidad contra la escena, así una
    /// pieza tapada no enmascara lo que tiene delante) y el contorno ignora allí el salto de normal. La lista de
    /// piezas se toma de la escena al activar el componente y, en el editor, al cambiar la jerarquía;
    /// <see cref="Refrescar"/> la vuelve a leer.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ContornoTinta : MonoBehaviour
    {
        /// <summary>Nombre del paso que un shader ofrece para dibujarse en la máscara sin aristas.</summary>
        public const string PasoMascara = "MascaraSinAristas";
        /// <summary>Propiedad del material que pide quedar fuera de las aristas de tinta.</summary>
        public const string PropiedadSinAristas = "_SinAristasDeTinta";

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
        private CommandBuffer _mascara;
        private readonly List<Renderer> _sinAristas = new List<Renderer>();

        private static readonly int ColorTintaId = Shader.PropertyToID("_ColorTinta");
        private static readonly int GrosorId = Shader.PropertyToID("_Grosor");
        private static readonly int UmbralProfId = Shader.PropertyToID("_UmbralProf");
        private static readonly int UmbralNormalId = Shader.PropertyToID("_UmbralNormal");
        private static readonly int FuerzaId = Shader.PropertyToID("_Fuerza");
        private static readonly int FuerzaLejosId = Shader.PropertyToID("_FuerzaLejos");
        private static readonly int LejosId = Shader.PropertyToID("_Lejos");
        private static readonly int MascaraId = Shader.PropertyToID("_MascaraSinAristas");

        public void AsignarShader(Shader value) => shader = value;

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            if (_camera != null)
            {
                // Normales para las aristas; profundidad para que la máscara compruebe qué hay delante.
                _camera.depthTextureMode |= DepthTextureMode.DepthNormals | DepthTextureMode.Depth;
                _mascara = new CommandBuffer { name = "ContornoTinta: mascara sin aristas" };
                _camera.AddCommandBuffer(CameraEvent.BeforeImageEffectsOpaque, _mascara);
            }
            Refrescar();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.hierarchyChanged += Refrescar;
#endif
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.hierarchyChanged -= Refrescar;
#endif
            if (_camera != null && _mascara != null) _camera.RemoveCommandBuffer(CameraEvent.BeforeImageEffectsOpaque, _mascara);
            _mascara?.Release();
            _mascara = null;
            _sinAristas.Clear();
            Shader.SetGlobalTexture(MascaraId, Texture2D.blackTexture);
            if (_material != null)
            {
                if (Application.isPlaying) Destroy(_material); else DestroyImmediate(_material);
                _material = null;
            }
        }

        /// <summary>Vuelve a buscar en la escena las piezas cuyo material pide quedar sin aristas de tinta.</summary>
        public void Refrescar()
        {
            _sinAristas.Clear();
            foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (PideSinAristas(renderer)) _sinAristas.Add(renderer);
        }

        private static bool PideSinAristas(Renderer renderer)
        {
            foreach (Material material in renderer.sharedMaterials)
                if (PideSinAristas(material)) return true;
            return false;
        }

        private static bool PideSinAristas(Material material)
            => material != null
               && material.HasProperty(PropiedadSinAristas)
               && material.GetFloat(PropiedadSinAristas) > 0.5f
               && material.FindPass(PasoMascara) >= 0;

        private void OnPreRender()
        {
            if (_mascara == null) return;
            _mascara.Clear();
            _sinAristas.RemoveAll(renderer => renderer == null);
            if (_sinAristas.Count == 0)
            {
                Shader.SetGlobalTexture(MascaraId, Texture2D.blackTexture);
                return;
            }

            RenderTextureFormat formato = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8) ? RenderTextureFormat.R8 : RenderTextureFormat.Default;
            _mascara.GetTemporaryRT(MascaraId, -1, -1, 0, FilterMode.Point, formato);
            _mascara.SetRenderTarget(MascaraId);
            _mascara.ClearRenderTarget(false, true, Color.clear);
            foreach (Renderer renderer in _sinAristas)
            {
                Material[] materials = renderer.sharedMaterials;
                for (int submesh = 0; submesh < materials.Length; submesh++)
                {
                    Material material = materials[submesh];
                    if (PideSinAristas(material)) _mascara.DrawRenderer(renderer, material, submesh, material.FindPass(PasoMascara));
                }
            }
            _mascara.SetGlobalTexture(MascaraId, MascaraId);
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
