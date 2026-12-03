using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    /// <summary>
    /// The Judge's fire on one slot (DAI-28): the paper-cut flames of its prefab grow from the floor, burn and are eaten away
    /// by their own erosion (never a fade). The object destroys itself at the end. Flames, sizes and material are edited in the
    /// prefab; how long it burns comes from the combat pacing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FuegoCasilla : MonoBehaviour
    {
        [Tooltip("Las llamas: planos con el pivote en la base y el material LlamaPlana.")]
        [SerializeField] private Renderer[] llamas;
        [Tooltip("Segundos que tardan las llamas en crecer desde el suelo al encenderse (dentro del tiempo que arde).")]
        [SerializeField, Min(0f)] private float encendido = 0.3f;
        [Tooltip("Erosión con la que no queda nada de la llama (_Ero0 del material). Al deshacerse sube hasta aquí.")]
        [SerializeField, Min(1f)] private float erosionFinal = 7f;
        [Tooltip("Cómo avanza la erosión mientras se deshace (0 = recién empieza, 1 = no queda llama).")]
        [SerializeField] private AnimationCurve erosion = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private static readonly int Ero0Id = Shader.PropertyToID("_Ero0");
        private static readonly int ResplandorId = Shader.PropertyToID("_Resplandor");
        private static readonly int PavesasId = Shader.PropertyToID("_Pavesas");

        private MaterialPropertyBlock _block;
        private Vector3[] _sizes;
        private float _burn;
        private float _dissolve;
        private float _elapsed;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _sizes = new Vector3[llamas != null ? llamas.Length : 0];
            for (int i = 0; i < _sizes.Length; i++)
                if (llamas[i] != null) _sizes[i] = llamas[i].transform.localScale;
        }

        /// <summary>Lights the fire: it burns for <paramref name="burn"/> seconds and dissolves in <paramref name="dissolve"/>.</summary>
        public void Arder(float burn, float dissolve)
        {
            _burn = Mathf.Max(0f, burn);
            _dissolve = Mathf.Max(0.01f, dissolve);
            _elapsed = 0f;
            Pose();
        }

        private void Update()
        {
            if (VfxCel.Congelado) return;
            _elapsed += Time.deltaTime;
            if (_elapsed >= _burn + _dissolve)
            {
                Destroy(gameObject);
                return;
            }
            Pose();
        }

        private void Pose()
        {
            float grown = encendido > 0f ? Mathf.SmoothStep(0f, 1f, _elapsed / encendido) : 1f;
            float gone = Mathf.Clamp01((_elapsed - _burn) / _dissolve);
            for (int i = 0; i < _sizes.Length; i++)
            {
                Renderer flame = llamas[i];
                if (flame == null) continue;
                // The quad never reaches zero: the shader reads its proportions from the scale.
                flame.transform.localScale = new Vector3(_sizes[i].x, _sizes[i].y * Mathf.Max(0.02f, grown), _sizes[i].z);
                Material material = flame.sharedMaterial;
                if (gone <= 0f || material == null) continue;
                flame.GetPropertyBlock(_block);
                _block.SetFloat(Ero0Id, Mathf.Lerp(material.GetFloat(Ero0Id), erosionFinal, erosion.Evaluate(gone)));
                _block.SetFloat(ResplandorId, material.GetFloat(ResplandorId) * (1f - gone));
                _block.SetFloat(PavesasId, material.GetFloat(PavesasId) * (1f - gone));
                flame.SetPropertyBlock(_block);
            }
        }
    }
}
