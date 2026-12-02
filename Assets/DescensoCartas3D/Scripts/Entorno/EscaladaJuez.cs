using System;
using DescensoCartas3D.Combat;
using DescensoCartas3D.Vfx;
using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>Qué dispara una etapa del escenario.</summary>
    public enum DisparoEtapa
    {
        /// <summary>El anuncio de una fase nueva del Juez (índice de la fase: 0 = la primera nueva, Veredicto final).</summary>
        FaseDelJuez,
        /// <summary>Un golpe que deja al Juez con esta fracción de vida o menos (se ve en su placa).</summary>
        VidaDelJuez
    }

    /// <summary>
    /// El escenario acompaña la pelea: según avanza contra el Juez, la isla cambia y se queda así hasta el final. Cada etapa
    /// dice cuándo se dispara (una fase nueva del Juez o un umbral de su vida) y qué hace mientras se ve:
    /// <list type="bullet">
    /// <item>grietas que corren por la losa hasta el borde, con luz carmesí desde abajo, brasas y gravilla;</item>
    /// <item>donde cada grieta llega al borde se desprende un trozo de la isla que cae al abismo;</item>
    /// <item>la isla se parte de verdad (<see cref="IslaRota"/>): cada hendidura se abre con su grieta, el bloque del muro
    /// cae donde la grieta rompe el borde y los trozos libres de la etapa ceden;</item>
    /// <item>llamas que cambian de fuego (los braseros cian pasan a carmesí) con una llamarada;</item>
    /// <item>cosas que brotan creciendo, una tras otra (el anillo de fuego del borde).</item>
    /// </list>
    /// Las etapas van en orden: si se dispara una cuando la anterior aún no se vio (un golpe que salta dos umbrales), la
    /// anterior queda aplicada al momento. Va en la raíz de Isla.prefab y todo lo que mueve es hijo de la isla, así que
    /// flota con ella. La disparan los avisos de <see cref="CombatFeedbackVfx"/> (fase anunciada, golpe al Juez); el banco
    /// de pruebas la llama a mano con <see cref="EntrarEtapa"/> y <see cref="Avanzar"/>. Todo se edita en el prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EscaladaJuez : MonoBehaviour
    {
        [Serializable]
        public sealed class Etapa
        {
            [Tooltip("Solo para leer en el Inspector.")]
            public string nombre = "Veredicto final: se parte la isla";

            [Header("Cuándo")]
            [Tooltip("Fase nueva del Juez o umbral de su vida.")]
            public DisparoEtapa disparo = DisparoEtapa.FaseDelJuez;
            [Tooltip("Con Fase del Juez: qué fase nueva (0 = la primera, Veredicto final).")]
            [Min(0)] public int fase;
            [Tooltip("Con Vida del Juez: fracción de vida (0–1) a la que se dispara.")]
            [Range(0f, 1f)] public float vida = 0.25f;

            [Header("Grietas")]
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

            [Header("Llamas")]
            [Tooltip("Llamas que cambian de fuego al entrar en la etapa, y el material que toman.")]
            public Renderer[] llamas = new Renderer[0];
            public Material llamaNueva;
            [Tooltip("Halos de esas llamas, y el material que toman.")]
            public Renderer[] halos = new Renderer[0];
            public Material haloNuevo;
            [Tooltip("Cuánto crece cada llama en la llamarada del cambio (1 = no crece) y cuánto dura.")]
            [Min(1f)] public float llamarada = 1.45f;
            [Min(0.05f)] public float duracionLlamarada = 0.75f;

            [Header("Lo que brota")]
            [Tooltip("Piezas que brotan creciendo desde cero, una tras otra (las llamas del anillo de fuego).")]
            public Transform[] brotan = new Transform[0];
            [Tooltip("Segundos que tarda cada pieza en brotar y retraso entre una y la siguiente.")]
            [Min(0.05f)] public float duracionBrote = 0.6f;
            [Min(0f)] public float escalonadoBrote = 0.07f;

            [Header("La isla se parte (IslaRota)")]
            [Tooltip("Trozos libres de la isla que ceden en esta etapa: se hunden y se inclinan hacia fuera, y se quedan así.")]
            public Cesion[] ceden = new Cesion[0];
            [Tooltip("Cómo cae el bloque del borde que suelta cada grieta al llegar al borde.")]
            public IslaRota.CaidaBloque caidaBloques = new IslaRota.CaidaBloque();
        }

        /// <summary>Un trozo libre de la isla que cede: cuánto se hunde, cuánto se inclina y cuándo.</summary>
        [Serializable]
        public sealed class Cesion
        {
            [Tooltip("Nombre del trozo en IslaRota (Trozos).")]
            public string trozo;
            [Tooltip("Cuánto baja (unidades de la isla).")]
            [Min(0f)] public float hundimiento = 0.1f;
            [Tooltip("Grados que se inclina hacia fuera, sobre su punta más cercana al Juez.")]
            public float inclinacion = 8f;
            [Tooltip("Segundos desde que empieza la etapa (cuando sus grietas ya llegaron cerca del borde).")]
            [Min(0f)] public float retraso = 1.5f;
            [Tooltip("Segundos que tarda en ceder: rápido al principio y frena al asentarse.")]
            [Min(0.05f)] public float duracion = 0.8f;
        }

        [Tooltip("Las etapas en el orden en que llegan: la segunda fase del Juez (se parte la isla) y su 25 % de vida (se desmorona y arde).")]
        public Etapa[] etapas = new Etapa[0];
        [Tooltip("La isla partida en trozos 3D: sus hendiduras se abren con las grietas, sus trozos libres ceden y sus bloques del borde caen.")]
        public IslaRota isla;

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
        private Vector3[] _escalaBrotes = new Vector3[0];
        private Color[] _colorResplandor = new Color[0];
        private MaterialPropertyBlock _bloque;

        private void Awake()
        {
            _bloque = new MaterialPropertyBlock();
            // Al empezar la pelea la isla está entera: nada de las etapas se ve, aunque el prefab se haya guardado abierto.
            for (int i = 0; i < etapas.Length; i++) Preparar(etapas[i]);
            if (isla != null) isla.Restablecer();
        }

        private void OnEnable()
        {
            CombatFeedbackVfx.BossPhasePresented += Entrar;
            CombatFeedbackVfx.BossHealthPresented += AlVerVida;
        }

        private void OnDisable()
        {
            CombatFeedbackVfx.BossPhasePresented -= Entrar;
            CombatFeedbackVfx.BossHealthPresented -= AlVerVida;
        }

        private void Update()
        {
            // Los bloques del borde pueden seguir cayendo cuando la etapa ya terminó.
            if (_animando >= 0 || (isla != null && isla.Animando)) Avanzar(Time.deltaTime);
        }

        /// <summary>Se anunció la fase nueva número <paramref name="fase"/> del Juez (0 = la primera).</summary>
        public void Entrar(int fase) => EntrarEtapa(EtapaDeFase(etapas, fase));

        /// <summary>Un golpe dejó al Juez con <paramref name="fraccion"/> de su vida.</summary>
        public void AlVerVida(float fraccion) => EntrarEtapa(UltimaEtapaPorVida(etapas, fraccion));

        /// <summary>
        /// Entra en la etapa <paramref name="indice"/> (en el orden de <see cref="etapas"/>): las anteriores que no se vieron
        /// quedan aplicadas al momento y esta se anima. Una etapa ya vista no se repite.
        /// </summary>
        public void EntrarEtapa(int indice)
        {
            if (indice < _aplicadas || indice >= etapas.Length) return;
            if (_bloque == null) _bloque = new MaterialPropertyBlock();
            if (_animando >= 0) Terminar(etapas[_animando]);
            while (_aplicadas < indice) Terminar(etapas[_aplicadas++]);
            _animando = indice;
            _aplicadas = indice + 1;
            _t = 0f;
            Comenzar(etapas[indice]);
            Avanzar(0f);
        }

        /// <summary>Índice de la etapa que dispara la fase nueva <paramref name="fase"/>, o -1.</summary>
        internal static int EtapaDeFase(Etapa[] etapas, int fase)
        {
            if (etapas == null) return -1;
            for (int i = 0; i < etapas.Length; i++)
                if (etapas[i] != null && etapas[i].disparo == DisparoEtapa.FaseDelJuez && etapas[i].fase == fase) return i;
            return -1;
        }

        /// <summary>Índice de la última etapa por vida cuyo umbral alcanza <paramref name="fraccion"/>, o -1.</summary>
        internal static int UltimaEtapaPorVida(Etapa[] etapas, float fraccion)
        {
            int indice = -1;
            if (etapas == null) return indice;
            for (int i = 0; i < etapas.Length; i++)
                if (etapas[i] != null && etapas[i].disparo == DisparoEtapa.VidaDelJuez && fraccion <= etapas[i].vida) indice = i;
            return indice;
        }

        /// <summary>
        /// Avanza la etapa en curso <paramref name="segundos"/>, y la caída de los bloques del borde aunque ya no haya
        /// etapa en curso. Lo llama Update; el banco de pruebas, cuadro a cuadro.
        /// </summary>
        public void Avanzar(float segundos)
        {
            if (_animando < 0 || _animando >= etapas.Length)
            {
                if (isla != null) isla.Avanzar(segundos);
                return;
            }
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

            for (int i = 0; i < etapa.brotan.Length && i < _escalaBrotes.Length; i++)
            {
                Transform brote = etapa.brotan[i];
                if (brote == null) continue;
                float inicio = i * etapa.escalonadoBrote;
                float k = Mathf.Clamp01((_t - inicio) / etapa.duracionBrote);
                fin = Mathf.Max(fin, inicio + etapa.duracionBrote);
                if (brote.gameObject.activeSelf != k > 0f) brote.gameObject.SetActive(k > 0f);
                brote.localScale = _escalaBrotes[i] * Rebote(k);
            }

            if (isla != null)
            {
                foreach (Cesion cesion in etapa.ceden)
                {
                    if (cesion == null) continue;
                    float k = Mathf.Clamp01((_t - cesion.retraso) / cesion.duracion);
                    fin = Mathf.Max(fin, cesion.retraso + cesion.duracion);
                    float cede = Asentar(k);
                    isla.Ceder(cesion.trozo, cesion.hundimiento * cede, cesion.inclinacion * cede);
                }
                isla.Avanzar(segundos);
            }

            if (_t >= fin + 0.1f) Terminar(etapa);
        }

        /// <summary>Cede rápido al principio y frena al asentarse.</summary>
        internal static float Asentar(float k) => 1f - Mathf.Pow(1f - Mathf.Clamp01(k), 2.5f);

        /// <summary>Sale un poco por encima de su tamaño y vuelve: lo que brota lo hace con un empujón.</summary>
        private static float Rebote(float k)
        {
            const float c = 1.6f;
            float x = k - 1f;
            return 1f + (c + 1f) * x * x * x + c * x * x;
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
            _escalaBrotes = new Vector3[etapa.brotan.Length];
            for (int i = 0; i < etapa.brotan.Length; i++)
            {
                if (etapa.brotan[i] == null) continue;
                _escalaBrotes[i] = etapa.brotan[i].localScale;
                etapa.brotan[i].gameObject.SetActive(false);
            }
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
            for (int i = 0; i < etapa.brotan.Length && i < _escalaBrotes.Length; i++)
            {
                if (etapa.brotan[i] == null) continue;
                etapa.brotan[i].localScale = _escalaBrotes[i];
                etapa.brotan[i].gameObject.SetActive(true);
            }
            if (isla != null)
            {
                foreach (Cesion cesion in etapa.ceden) if (cesion != null) isla.Ceder(cesion.trozo, cesion.hundimiento, cesion.inclinacion);
                // Los bloques que no llegaron a soltarse (una etapa que se salta) ya no están; los que caen siguen cayendo.
                for (int i = 0; i < etapa.grietas.Length; i++)
                {
                    if (i < _desprendido.Length && _desprendido[i]) continue;
                    isla.Quitar(etapa.grietas[i]);
                }
                isla.Avanzar(0f);
            }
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
            // La hendidura se abre con su grieta: los mismos dos valores.
            if (isla != null) isla.Abrir(grieta, avance, apertura);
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
            // El bloque real del muro cae y deja la muesca; el efecto pone el polvo y los guijarros.
            if (isla != null) isla.Soltar(etapa.grietas[indice], etapa.caidaBloques);
            if (etapa.desprendimiento == null || indice >= etapa.bordes.Length || etapa.bordes[indice] == null) return;
            Transform borde = etapa.bordes[indice];
            Vector3 fuera = borde.position - transform.position;
            fuera.y = 0f;
            // Los trozos caen en el mundo: no siguen a la isla que flota.
            VfxCel.Lanzar(etapa.desprendimiento, borde.position, fuera.sqrMagnitude > 1e-6f ? fuera.normalized : borde.right);
        }
    }
}
