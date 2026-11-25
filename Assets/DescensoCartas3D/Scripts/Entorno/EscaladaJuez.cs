using System;
using DescensoCartas3D.Combat;
using DescensoCartas3D.Vfx;
using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>
    /// El escenario acompaña la pelea: cada vez que el Juez entra en una fase nueva, la isla cambia y se queda así hasta
    /// el final. Cada etapa (una por fase nueva, en orden) se dispara mientras se anuncia la fase:
    /// <list type="bullet">
    /// <item>grietas que corren por la losa desde el Juez hasta el borde, con luz carmesí desde abajo y brasas que suben;</item>
    /// <item>donde cada grieta llega al borde se desprende un trozo de la isla que cae al abismo;</item>
    /// <item>los braseros cambian de fuego (las llamas cian pasan a carmesí) con una llamarada.</item>
    /// </list>
    /// Va en la raíz de Isla.prefab y todo lo que mueve es hijo de la isla, así que flota con ella. Lo dispara el anuncio
    /// de fase de <see cref="CombatFeedbackVfx"/>; el banco de pruebas lo llama a mano con <see cref="Entrar"/> y
    /// <see cref="Avanzar"/>. Todo lo que se ve (grietas, brasas, materiales de las llamas) se edita en el prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EscaladaJuez : MonoBehaviour
    {
        [Serializable]
        public sealed class Etapa
        {
            [Tooltip("Solo para leer en el Inspector.")]
            public string nombre = "Veredicto final: se parte la isla";
            [Tooltip("Lo que se enciende y se queda (el grupo de las grietas, con sus brasas y su luz).")]
            public GameObject[] encender = new GameObject[0];
            [Tooltip("Las grietas (material Descenso/VFX/Grieta): corren desde su origen y se abren, una tras otra.")]
            public Renderer[] grietas = new Renderer[0];
            [Tooltip("Luz carmesí bajo cada grieta (material de resplandor, en el mismo orden): aparece con su grieta.")]
            public Renderer[] resplandores = new Renderer[0];
            [Tooltip("Segundos que tarda cada grieta en llegar a su punta.")]
            [Min(0.1f)] public float apertura = 1.3f;
            [Tooltip("Retraso entre una grieta y la siguiente.")]
            [Min(0f)] public float escalonado = 0.16f;
            [Tooltip("Un trozo del borde que se desprende y cae (Vol_Isla_Desprendimiento).")]
            public VfxCel desprendimiento;
            [Tooltip("Dónde se desprende cada trozo: el final de cada grieta en el borde (en el orden de las grietas).")]
            public Transform[] bordes = new Transform[0];
            [Tooltip("Llamas que cambian de fuego al entrar en la etapa, y el material que toman.")]
            public Renderer[] llamas = new Renderer[0];
            public Material llamaNueva;
            [Tooltip("Halos de esas llamas, y el material que toman.")]
            public Renderer[] halos = new Renderer[0];
            public Material haloNuevo;
            [Tooltip("Cuánto crece cada llama en la llamarada del cambio (1 = no crece) y cuánto dura.")]
            [Min(1f)] public float llamarada = 1.45f;
            [Min(0.05f)] public float duracionLlamarada = 0.75f;
        }

        [Tooltip("Una etapa por fase nueva del Juez, en orden: la primera es su segunda fase (Veredicto final).")]
        public Etapa[] etapas = new Etapa[0];

        private static readonly int AvanceId = Shader.PropertyToID("_Avance");
        private static readonly int AperturaId = Shader.PropertyToID("_Apertura");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        /// <summary>Lo que se pasa del final de la grieta para que su punta quede abierta del todo.</summary>
        private const float AvanceFinal = 1.06f;
        /// <summary>Fracción de su apertura en que la grieta llega al borde y el trozo se desprende.</summary>
        private const float LlegaAlBorde = 0.88f;

        private int _aplicadas;
        private int _animando = -1;
        private float _t;
        private bool[] _desprendido = new bool[0];
        private Vector3[] _escalaLlamas = new Vector3[0];
        private Color[] _colorResplandor = new Color[0];
        private MaterialPropertyBlock _bloque;

        private void Awake()
        {
            _bloque = new MaterialPropertyBlock();
            // Al empezar la pelea la isla está entera: nada de las etapas se ve, aunque el prefab se haya guardado abierto.
            for (int i = 0; i < etapas.Length; i++) Preparar(etapas[i]);
        }

        private void OnEnable() => CombatFeedbackVfx.BossPhasePresented += Entrar;
        private void OnDisable() => CombatFeedbackVfx.BossPhasePresented -= Entrar;

        private void Update()
        {
            if (_animando >= 0) Avanzar(Time.deltaTime);
        }

        /// <summary>
        /// El Juez entró en su fase nueva número <paramref name="fase"/> (0 = la primera). Las etapas anteriores que no se
        /// vieron (dos fases de golpe) quedan aplicadas al momento; la de esta fase se anima.
        /// </summary>
        public void Entrar(int fase)
        {
            if (_bloque == null) _bloque = new MaterialPropertyBlock();
            if (fase < _aplicadas || fase >= etapas.Length) return;
            if (_animando >= 0) Terminar(etapas[_animando]);
            while (_aplicadas < fase) Terminar(etapas[_aplicadas++]);
            _animando = fase;
            _aplicadas = fase + 1;
            _t = 0f;
            Comenzar(etapas[fase]);
            Avanzar(0f);
        }

        /// <summary>Avanza la etapa en curso <paramref name="segundos"/>. Lo llama Update; el banco de pruebas, cuadro a cuadro.</summary>
        public void Avanzar(float segundos)
        {
            if (_animando < 0 || _animando >= etapas.Length) return;
            Etapa etapa = etapas[_animando];
            _t += segundos;
            float fin = 0f;

            for (int i = 0; i < etapa.grietas.Length; i++)
            {
                float inicio = i * etapa.escalonado;
                float k = Mathf.Clamp01((_t - inicio) / etapa.apertura);
                fin = Mathf.Max(fin, inicio + etapa.apertura);
                // La punta corre rápido al principio y frena al llegar; el ancho se abre detrás de ella.
                float corre = 1f - (1f - k) * (1f - k);
                Abrir(etapa.grietas[i], corre * AvanceFinal, Mathf.SmoothStep(0f, 1f, k / 0.6f));
                if (i < etapa.resplandores.Length) Encender(etapa.resplandores[i], i, Mathf.SmoothStep(0f, 1f, k));
                if (k >= LlegaAlBorde && i < _desprendido.Length && !_desprendido[i]) Desprender(etapa, i);
            }

            float l = Mathf.Clamp01(_t / etapa.duracionLlamarada);
            float crece = Mathf.Lerp(1f, etapa.llamarada, Mathf.Sin(l * Mathf.PI));
            for (int i = 0; i < etapa.llamas.Length && i < _escalaLlamas.Length; i++)
                if (etapa.llamas[i] != null) etapa.llamas[i].transform.localScale = _escalaLlamas[i] * crece;
            fin = Mathf.Max(fin, etapa.duracionLlamarada);

            if (_t >= fin + 0.1f) Terminar(etapa);
        }

        /// <summary>Estado inicial de una etapa: apagada, con las grietas cerradas.</summary>
        private void Preparar(Etapa etapa)
        {
            if (etapa == null) return;
            foreach (GameObject go in etapa.encender) if (go != null) go.SetActive(false);
            foreach (Renderer grieta in etapa.grietas) Abrir(grieta, 0f, 0f);
        }

        private void Comenzar(Etapa etapa)
        {
            foreach (GameObject go in etapa.encender) if (go != null) go.SetActive(true);
            _desprendido = new bool[etapa.grietas.Length];
            _colorResplandor = new Color[etapa.resplandores.Length];
            for (int i = 0; i < etapa.resplandores.Length; i++)
            {
                Material material = etapa.resplandores[i] != null ? etapa.resplandores[i].sharedMaterial : null;
                _colorResplandor[i] = material != null && material.HasProperty(ColorId) ? material.GetColor(ColorId) : Color.red;
            }
            _escalaLlamas = new Vector3[etapa.llamas.Length];
            for (int i = 0; i < etapa.llamas.Length; i++)
            {
                if (etapa.llamas[i] == null) continue;
                _escalaLlamas[i] = etapa.llamas[i].transform.localScale;
                if (etapa.llamaNueva != null) etapa.llamas[i].sharedMaterial = etapa.llamaNueva;
            }
            if (etapa.haloNuevo != null)
                foreach (Renderer halo in etapa.halos) if (halo != null) halo.sharedMaterial = etapa.haloNuevo;
        }

        /// <summary>La etapa queda en su estado final (abierta del todo) y deja de animarse.</summary>
        private void Terminar(Etapa etapa)
        {
            if (etapa == null) return;
            if (_animando < 0 || etapas[_animando] != etapa) Comenzar(etapa);
            for (int i = 0; i < etapa.grietas.Length; i++) Abrir(etapa.grietas[i], AvanceFinal, 1f);
            for (int i = 0; i < etapa.resplandores.Length; i++) Encender(etapa.resplandores[i], i, 1f);
            for (int i = 0; i < etapa.llamas.Length && i < _escalaLlamas.Length; i++)
                if (etapa.llamas[i] != null) etapa.llamas[i].transform.localScale = _escalaLlamas[i];
            if (_animando >= 0 && etapas[_animando] == etapa) _animando = -1;
        }

        private void Abrir(Renderer grieta, float avance, float apertura)
        {
            if (grieta == null) return;
            if (_bloque == null) _bloque = new MaterialPropertyBlock();
            grieta.GetPropertyBlock(_bloque);
            _bloque.SetFloat(AvanceId, avance);
            _bloque.SetFloat(AperturaId, apertura);
            grieta.SetPropertyBlock(_bloque);
        }

        private void Encender(Renderer resplandor, int indice, float fuerza)
        {
            if (resplandor == null) return;
            Color color = indice < _colorResplandor.Length ? _colorResplandor[indice] : Color.red;
            color.a *= fuerza;
            resplandor.GetPropertyBlock(_bloque);
            _bloque.SetColor(ColorId, color);
            resplandor.SetPropertyBlock(_bloque);
        }

        private void Desprender(Etapa etapa, int indice)
        {
            _desprendido[indice] = true;
            if (etapa.desprendimiento == null || indice >= etapa.bordes.Length || etapa.bordes[indice] == null) return;
            Transform borde = etapa.bordes[indice];
            Vector3 fuera = borde.position - transform.position;
            fuera.y = 0f;
            // Los trozos caen en el mundo: no siguen a la isla que flota.
            VfxCel.Lanzar(etapa.desprendimiento, borde.position, fuera.sqrMagnitude > 1e-6f ? fuera.normalized : borde.right);
        }
    }
}
