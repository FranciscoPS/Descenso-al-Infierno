using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>
    /// Acabado de imagen de la mesa: resplandor de lo más claro (núcleos de los efectos, incrustaciones), saturación,
    /// contraste, tinte de sombras y luces, y viñeta. Va en la cámara; todo se ajusta desde el Inspector y se ve al
    /// instante en la vista de juego.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class PostBelmont : MonoBehaviour
    {
        [SerializeField] private Shader shader;

        [Header("Resplandor")]
        [Range(0f, 1f)] public float umbral = 0.80f;
        [Range(0.01f, 0.5f)] public float rodilla = 0.12f;
        [Range(0f, 3f)] public float intensidad = 0.65f;
        public Color tinteResplandor = new Color(1f, 0.96f, 0.90f, 1f);
        [Range(1, 5)] public int pasadas = 3;

        [Header("Color")]
        [Range(0f, 2f)] public float saturacion = 1.12f;
        [Range(0.5f, 1.6f)] public float contraste = 1.06f;
        [Tooltip("Gris medio = sin tinte.")]
        public Color tinteSombras = new Color(0.44f, 0.52f, 0.56f, 1f);
        public Color tinteLuces = new Color(0.53f, 0.51f, 0.47f, 1f);
        [Range(0f, 1f)] public float fuerzaTinte = 0.25f;

        [Header("Viñeta")]
        public Color colorVineta = new Color(0.10f, 0.26f, 0.30f, 1f);
        [Range(0f, 1f)] public float intensidadVineta = 0.55f;
        [Range(0f, 1.5f)] public float radioVineta = 0.62f;
        [Range(0.01f, 1f)] public float suavidadVineta = 0.5f;

        private Material _material;

        private static readonly int BloomTexId = Shader.PropertyToID("_BloomTex");
        private static readonly int DirId = Shader.PropertyToID("_Dir");
        private static readonly int UmbralId = Shader.PropertyToID("_Umbral");
        private static readonly int RodillaId = Shader.PropertyToID("_Rodilla");
        private static readonly int IntensidadId = Shader.PropertyToID("_Intensidad");
        private static readonly int TinteBloomId = Shader.PropertyToID("_TinteBloom");
        private static readonly int SaturacionId = Shader.PropertyToID("_Saturacion");
        private static readonly int ContrasteId = Shader.PropertyToID("_Contraste");
        private static readonly int TinteSombrasId = Shader.PropertyToID("_TinteSombras");
        private static readonly int TinteLucesId = Shader.PropertyToID("_TinteLuces");
        private static readonly int FuerzaTinteId = Shader.PropertyToID("_FuerzaTinte");
        private static readonly int ColorVinetaId = Shader.PropertyToID("_ColorVineta");
        private static readonly int VinetaIntensidadId = Shader.PropertyToID("_VinetaIntensidad");
        private static readonly int VinetaRadioId = Shader.PropertyToID("_VinetaRadio");
        private static readonly int VinetaSuavidadId = Shader.PropertyToID("_VinetaSuavidad");

        public void AsignarShader(Shader value) => shader = value;

        private void OnDisable()
        {
            if (_material != null)
            {
                if (Application.isPlaying) Destroy(_material); else DestroyImmediate(_material);
                _material = null;
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (shader == null || !shader.isSupported)
            {
                Graphics.Blit(source, destination);
                return;
            }
            if (_material == null) _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _material.SetFloat(UmbralId, umbral);
            _material.SetFloat(RodillaId, rodilla);

            int width = source.width / 2, height = source.height / 2;
            RenderTexture bright = RenderTexture.GetTemporary(width, height, 0, source.format);
            bright.filterMode = FilterMode.Bilinear;
            Graphics.Blit(source, bright, _material, 0);
            RenderTexture current = bright;
            for (int i = 0; i < pasadas; i++)
            {
                if (i > 0) { width = Mathf.Max(8, width / 2); height = Mathf.Max(8, height / 2); }
                RenderTexture horizontal = RenderTexture.GetTemporary(width, height, 0, source.format);
                horizontal.filterMode = FilterMode.Bilinear;
                _material.SetVector(DirId, new Vector4(1f, 0f, 0f, 0f));
                Graphics.Blit(current, horizontal, _material, 1);
                RenderTexture vertical = RenderTexture.GetTemporary(width, height, 0, source.format);
                vertical.filterMode = FilterMode.Bilinear;
                _material.SetVector(DirId, new Vector4(0f, 1f, 0f, 0f));
                Graphics.Blit(horizontal, vertical, _material, 1);
                RenderTexture.ReleaseTemporary(horizontal);
                RenderTexture.ReleaseTemporary(current);
                current = vertical;
            }

            _material.SetTexture(BloomTexId, current);
            _material.SetFloat(IntensidadId, intensidad);
            _material.SetColor(TinteBloomId, tinteResplandor);
            _material.SetFloat(SaturacionId, saturacion);
            _material.SetFloat(ContrasteId, contraste);
            _material.SetColor(TinteSombrasId, tinteSombras);
            _material.SetColor(TinteLucesId, tinteLuces);
            _material.SetFloat(FuerzaTinteId, fuerzaTinte);
            _material.SetColor(ColorVinetaId, colorVineta);
            _material.SetFloat(VinetaIntensidadId, intensidadVineta);
            _material.SetFloat(VinetaRadioId, radioVineta);
            _material.SetFloat(VinetaSuavidadId, suavidadVineta);
            Graphics.Blit(source, destination, _material, 2);
            RenderTexture.ReleaseTemporary(current);
        }
    }
}
