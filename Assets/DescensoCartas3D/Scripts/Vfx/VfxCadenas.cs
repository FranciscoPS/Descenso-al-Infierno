using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Vfx
{
    /// <summary>
    /// Las cadenas del Juez sobre una carta (y, con el mismo prefab, sobre el botón Mover del detalle): dos cadenas de
    /// hierro cruzan el rectángulo de esquina a esquina, clavadas con una estaca un poco más allá de cada esquina, y un
    /// candado las cierra en el cruce.
    /// <list type="bullet">
    /// <item>Al atar se clavan las estacas, los eslabones se tensan desde las estacas hacia el centro y el candado cae y
    /// se cierra con chispas.</item>
    /// <item>En reposo el candado se mece apenas y la cerradura late en carmesí.</item>
    /// <item>Al tensarse (la carga del golpe del Juez) los eslabones tiemblan y la cerradura arde.</item>
    /// <item>Al romperse, los eslabones saltan, giran y caen; el arco del candado se abre.</item>
    /// </list>
    /// Todo lo que se ve es del prefab (<c>Prefabs/Vfx/Volumen/Vol_Cadenas</c>): el eslabón de muestra, el candado y las
    /// estacas con sus mallas y materiales. Este componente sólo los coloca y los anima. El plano XZ local es el de la
    /// carta (+Z hacia el fondo de la mesa) y +Y es arriba.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxCadenas : MonoBehaviour
    {
        [Header("Forma")]
        [Tooltip("Ancho (X) y fondo (Z) del rectángulo encadenado, en unidades locales. La carta mide 0,72 × 0,9.")]
        public Vector2 tamano = new Vector2(0.72f, 0.9f);
        [Tooltip("Desplazamiento del centro del rectángulo (X, Z).")]
        public Vector2 centro;
        [Tooltip("Cuánto más allá de cada esquina se clavan las estacas, a lo largo de la diagonal.")]
        [Min(0f)] public float margen = 0.12f;
        [Tooltip("Altura de las cadenas sobre el rectángulo.")]
        public float alturaCruce = 0.05f;
        [Tooltip("Altura de las estacas respecto del rectángulo (negativa = más abajo: la mesa queda bajo la carta).")]
        public float alturaEstacas = -0.035f;
        [Tooltip("Distancia entre eslabones consecutivos.")]
        [Min(0.02f)] public float paso = 0.12f;
        [Tooltip("Cuánto se eleva la segunda cadena en el cruce para pasar por encima de la primera.")]
        [Min(0f)] public float cruceEncima = 0.035f;

        [Header("Piezas del prefab")]
        [Tooltip("Eslabón de muestra (oculto): se copia a lo largo de las dos cadenas. Malla, material y escala se editan en él.")]
        public Transform eslabon;
        [Tooltip("El candado. Su origen es el punto del que cuelga (lo alto del arco); el cuerpo cae hacia su -Y y su cara mira a -Z.")]
        public Transform candado;
        [Tooltip("El arco del candado: baja al cerrarse y salta al romperse.")]
        public Transform arco;
        [Tooltip("Largo del candado desde el punto del que cuelga hasta el pie del cuerpo (unidades del candado), para que no se hunda en la carta.")]
        [Min(0f)] public float largoCandado = 0.3f;
        [Tooltip("Grosor del cuerpo del candado (unidades del candado).")]
        [Min(0f)] public float grosorCandado = 0.07f;
        [Tooltip("Las cuatro estacas, en este orden: atrás-izquierda, delante-derecha, atrás-derecha, delante-izquierda.")]
        public Transform[] estacas = new Transform[4];
        [Tooltip("Lo que arde en carmesí (la cerradura): late en reposo y se enciende al tensarse.")]
        public Renderer[] brillos = new Renderer[0];
        [Tooltip("Chispas al cerrarse el candado (no se reproducen solas).")]
        public ParticleSystem chispasCierre;
        [Tooltip("Chispas al romperse (no se reproducen solas).")]
        public ParticleSystem chispasRotura;

        [Header("Candado")]
        [Tooltip("Grados que el candado se levanta hacia quien mira: 0 = tumbado sobre la carta con la cara arriba.")]
        [Range(0f, 80f)] public float inclinacion = 22f;
        [Tooltip("Cuánto se adelanta (hacia +Z, el fondo) el punto del que cuelga el candado respecto del cruce. Con la mitad de su largo, el cuerpo queda centrado sobre el cruce.")]
        public float adelantoCandado = 0.02f;
        [Tooltip("Vaivén del candado en reposo: grados a cada lado y segundos por ciclo.")]
        public float vaivenGrados = 4f;
        [Min(0.5f)] public float vaivenSegundos = 3.4f;

        [Header("Cerradura")]
        [Tooltip("Latido de la cerradura en reposo (multiplica la emisión de su material): mínimo y máximo.")]
        public Vector2 latido = new Vector2(0.55f, 1.35f);
        [Min(0.3f)] public float latidoSegundos = 2.2f;
        [Tooltip("Brillo de la cerradura mientras las cadenas se tensan.")]
        [Min(0f)] public float brilloTenso = 3.2f;
        [Tooltip("Temblor de los eslabones mientras se tensan (unidades locales).")]
        [Min(0f)] public float temblor = 0.008f;

        [Header("Tiempos (segundos)")]
        [Min(0.05f)] public float duracionAtar = 0.85f;
        [Min(0.05f)] public float caidaCandado = 0.24f;
        [Min(0.1f)] public float duracionRomper = 0.95f;
        [Tooltip("Ata solo al nacer si nadie lo pidió antes (el banco de pruebas, un prefab suelto en la escena).")]
        public bool atarAlNacer = true;

        private enum Estado { Suelta, Atando, Atada, Rota }

        private sealed class Pieza
        {
            public Transform T;
            public Vector3 Pos;
            public Quaternion Rot;
            public Vector3 Escala;
            public float Aparece;
            public Vector3 Llega;
            public Vector3 Vel;
            public Vector3 GiroVel;
            public float Fase;
            /// <summary>No se veía cuando se rompió (aún no había aparecido): no sale volando.</summary>
            public bool Oculta;
        }

        private static readonly int EmisionId = Shader.PropertyToID("_ColorEmision");
        private const float Pop = 0.14f;
        private const float Gravedad = 6.5f;

        private readonly List<Pieza> _eslabones = new List<Pieza>();
        private readonly List<Pieza> _estacas = new List<Pieza>();
        private Pieza _candado;
        private Transform _raiz;
        private Vector3 _arcoReposo;
        private Color[] _emisionBase = new Color[0];
        private MaterialPropertyBlock _bloque;
        private Estado _estado = Estado.Suelta;
        private bool _pedido;
        private bool _chispasCierre;
        private float _t;
        private float _reloj;
        private float _tenso;

        /// <summary>Segundos que dura la rotura: hasta entonces hay que dejar vivo el efecto.</summary>
        public float DuracionRomper => duracionRomper;
        /// <summary>Si ya se rompió (o se está rompiendo).</summary>
        public bool Rota => _estado == Estado.Rota;
        /// <summary>Se están atando, tensando o rompiendo: hay que verlas a ritmo completo. Puestas y quietas, no.</summary>
        public bool Animando => _estado == Estado.Atando || _estado == Estado.Rota || _tenso > 0f;

        private void Start()
        {
            if (!_pedido && atarAlNacer) Atar(false);
        }

        private void Update()
        {
            if (VfxCel.Congelado) return;
            Avanzar(Time.deltaTime);
        }

        /// <summary>Encadena: con <paramref name="instantaneo"/> aparece ya cerrada (estado restaurado sin ceremonia).</summary>
        public void Atar(bool instantaneo)
        {
            _pedido = true;
            Construir();
            _estado = instantaneo ? Estado.Atada : Estado.Atando;
            _t = instantaneo ? duracionAtar + caidaCandado : 0f;
            _chispasCierre = instantaneo;
            Avanzar(0f);
        }

        /// <summary>Las suelta sin romperlas: se esconden hasta el próximo <see cref="Atar"/> (la carta despega en el golpe del Juez).</summary>
        public void Soltar()
        {
            _pedido = true;
            Construir();
            _estado = Estado.Suelta;
            Avanzar(0f);
        }

        /// <summary>Las cadenas se tensan durante <paramref name="segundos"/>: tiemblan y la cerradura arde.</summary>
        public void Tensar(float segundos) => _tenso = Mathf.Max(_tenso, segundos);

        /// <summary>Se rompen: los eslabones saltan hacia fuera (más lejos y más alto si el golpe es <paramref name="violento"/>) y caen.</summary>
        public void Romper(bool violento)
        {
            _pedido = true;
            Construir();
            if (_estado == Estado.Rota) return;
            _estado = Estado.Rota;
            _t = 0f;
            float fuerza = violento ? 1.6f : 0.85f;
            var azar = new System.Random(GetInstanceID());
            Vector3 medio = new Vector3(centro.x, alturaCruce, centro.y);
            foreach (Pieza p in _eslabones) Lanzar(p, medio, fuerza, azar);
            foreach (Pieza p in _estacas) Lanzar(p, medio, fuerza * 0.4f, azar);
            if (_candado != null)
            {
                Lanzar(_candado, medio + Vector3.back * 0.2f, fuerza * 0.7f, azar);
                _candado.Vel += Vector3.up * 0.6f * fuerza;
            }
            if (chispasRotura != null) chispasRotura.Play(true);
        }

        /// <summary>Vuelve a colocar las piezas (si cambió <see cref="tamano"/> en tiempo de juego, como en el botón Mover).</summary>
        public void Rehacer()
        {
            Estado estado = _estado;
            float t = _t;
            Deshacer();
            Construir();
            _estado = estado;
            _t = t;
            Avanzar(0f);
        }

        /// <summary>Avanza la animación <paramref name="segundos"/>. Lo llama Update; el banco de pruebas lo llama cuadro a cuadro.</summary>
        public void Avanzar(float segundos)
        {
            if (!_construida) return;
            _t += segundos;
            _reloj += segundos;
            if (_tenso > 0f) _tenso = Mathf.Max(0f, _tenso - segundos);
            switch (_estado)
            {
                case Estado.Suelta: Mostrar(false); break;
                case Estado.Rota: Caer(segundos); break;
                default: Colocar(); break;
            }
            Brillar();
        }

        // ------------------------------------------------------------------ construcción
        private bool _construida;

        private void Construir()
        {
            if (_construida) return;
            _construida = true;
            if (eslabon != null) eslabon.gameObject.SetActive(false);
            _raiz = new GameObject("Eslabones").transform;
            _raiz.gameObject.hideFlags = HideFlags.DontSave;
            _raiz.SetParent(transform, false);

            Vector2 mitad = tamano * 0.5f;
            Vector2[] esquinas = { new Vector2(-mitad.x, -mitad.y), new Vector2(mitad.x, mitad.y), new Vector2(mitad.x, -mitad.y), new Vector2(-mitad.x, mitad.y) };
            var puntas = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                Vector2 fuera = esquinas[i].sqrMagnitude > 1e-8f ? esquinas[i].normalized : Vector2.right;
                Vector2 p = centro + esquinas[i] + fuera * margen;
                puntas[i] = new Vector3(p.x, alturaEstacas, p.y);
            }
            float semidiagonal = mitad.magnitude;
            float bordeCarta = semidiagonal / Mathf.Max(1e-4f, semidiagonal + margen);

            for (int cadena = 0; cadena < 2; cadena++)
            {
                Vector3 a = puntas[cadena * 2], b = puntas[cadena * 2 + 1];
                float largo = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                int cuantos = Mathf.Max(3, Mathf.RoundToInt(largo / paso) + 1);
                float encima = cadena == 1 ? cruceEncima : 0f;
                for (int i = 0; i < cuantos; i++)
                {
                    float t = i / (cuantos - 1f);
                    Vector3 pos = Punto(a, b, t, bordeCarta, encima);
                    Vector3 tangente = Punto(a, b, Mathf.Min(1f, t + 0.01f), bordeCarta, encima) - Punto(a, b, Mathf.Max(0f, t - 0.01f), bordeCarta, encima);
                    if (tangente.sqrMagnitude < 1e-10f) tangente = b - a;
                    Quaternion rot = Quaternion.LookRotation(tangente.normalized, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
                    if ((i & 1) == 1) rot *= Quaternion.Euler(90f, 0f, 0f);
                    float u = Mathf.Abs(t * 2f - 1f);
                    Vector3 haciaDentro = new Vector3(centro.x, pos.y, centro.y) - pos;
                    var pieza = new Pieza
                    {
                        T = eslabon != null ? Copia(eslabon, $"Eslabon_{cadena}_{i}") : null,
                        Pos = pos,
                        Rot = rot,
                        Escala = eslabon != null ? eslabon.localScale : Vector3.one,
                        Aparece = (1f - u) * duracionAtar * 0.75f,
                        Llega = haciaDentro.sqrMagnitude > 1e-8f ? haciaDentro.normalized : Vector3.zero,
                        Fase = cadena * 7.3f + i * 1.7f
                    };
                    _eslabones.Add(pieza);
                }
            }

            for (int i = 0; i < 4; i++)
            {
                Transform estaca = estacas != null && i < estacas.Length ? estacas[i] : null;
                if (estaca == null) continue;
                Vector3 hacia = new Vector3(puntas[i].x - centro.x, 0f, puntas[i].z - centro.y);
                _estacas.Add(new Pieza
                {
                    T = estaca,
                    Pos = puntas[i],
                    Rot = hacia.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(hacia.normalized, Vector3.up) : Quaternion.identity,
                    Escala = estaca.localScale,
                    Aparece = 0f
                });
            }

            if (candado != null)
            {
                float escalaCandado = candado.localScale.y;
                float levantado = inclinacion * Mathf.Deg2Rad;
                // Tumbado con la cara arriba (90°) y levantado hacia quien mira lo que diga la inclinación; el punto del
                // que cuelga sube lo justo para que el pie del cuerpo no se hunda en la carta.
                float alto = alturaCruce + cruceEncima + Mathf.Sin(levantado) * largoCandado * escalaCandado + grosorCandado * 0.5f * escalaCandado;
                _candado = new Pieza
                {
                    T = candado,
                    Pos = new Vector3(centro.x, alto, centro.y + adelantoCandado),
                    Rot = Quaternion.Euler(90f - inclinacion, 0f, 0f),
                    Escala = candado.localScale,
                    Aparece = duracionAtar * 0.72f
                };
            }
            if (arco != null) _arcoReposo = arco.localPosition;

            _bloque = new MaterialPropertyBlock();
            _emisionBase = new Color[brillos != null ? brillos.Length : 0];
            for (int i = 0; i < _emisionBase.Length; i++)
            {
                Material material = brillos[i] != null ? brillos[i].sharedMaterial : null;
                _emisionBase[i] = material != null && material.HasProperty(EmisionId) ? material.GetColor(EmisionId) : Color.black;
            }
        }

        /// <summary>
        /// Punto de una cadena entre dos estacas: recta sobre la mesa, a la altura del cruce mientras pasa sobre la carta
        /// y bajando hacia la estaca después del borde; la segunda cadena se eleva un poco en el centro para cruzar por encima.
        /// </summary>
        private Vector3 Punto(Vector3 a, Vector3 b, float t, float bordeCarta, float encima)
        {
            Vector3 p = Vector3.Lerp(a, b, t);
            float u = Mathf.Abs(t * 2f - 1f);
            float bajada = u <= bordeCarta ? 0f : Mathf.SmoothStep(0f, 1f, (u - bordeCarta) / Mathf.Max(1e-4f, 1f - bordeCarta));
            float cruce = encima * (1f - Mathf.SmoothStep(0f, 1f, u / 0.3f));
            p.y = Mathf.Lerp(alturaCruce, alturaEstacas, bajada) + cruce;
            return p;
        }

        private Transform Copia(Transform muestra, string nombre)
        {
            Transform copia = Instantiate(muestra, _raiz, false);
            copia.name = nombre;
            copia.gameObject.hideFlags = HideFlags.DontSave;
            copia.gameObject.SetActive(true);
            return copia;
        }

        private void Deshacer()
        {
            foreach (Pieza p in _eslabones)
            {
                if (p.T == null) continue;
                if (Application.isPlaying) Destroy(p.T.gameObject);
                else DestroyImmediate(p.T.gameObject);
            }
            _eslabones.Clear();
            _estacas.Clear();
            _candado = null;
            if (_raiz != null)
            {
                if (Application.isPlaying) Destroy(_raiz.gameObject);
                else DestroyImmediate(_raiz.gameObject);
            }
            _raiz = null;
            _construida = false;
        }

        // ------------------------------------------------------------------ animación
        private void Mostrar(bool visible)
        {
            foreach (Pieza p in _eslabones) if (p.T != null) p.T.gameObject.SetActive(visible);
            foreach (Pieza p in _estacas) if (p.T != null) p.T.gameObject.SetActive(visible);
            if (_candado != null && _candado.T != null) _candado.T.gameObject.SetActive(visible);
        }

        private static float Rebote(float k)
        {
            // Sale un poco por encima de su tamaño y vuelve: el eslabón se tensa con un tirón.
            const float c = 1.9f;
            float x = k - 1f;
            return 1f + (c + 1f) * x * x * x + c * x * x;
        }

        /// <summary>Atando o atada: cada pieza en su sitio, con su aparición y, si se tensan, su temblor.</summary>
        private void Colocar()
        {
            float tension = Mathf.Clamp01(_tenso * 4f);
            foreach (Pieza p in _estacas)
            {
                float k = Mathf.Clamp01((_t - p.Aparece) / 0.12f);
                Poner(p, p.Pos + Vector3.up * ((1f - k) * (1f - k) * 0.12f), p.Rot, k <= 0f ? 0f : 1f);
            }
            foreach (Pieza p in _eslabones)
            {
                float k = Mathf.Clamp01((_t - p.Aparece) / Pop);
                Vector3 temblando = tension > 0f
                    ? new Vector3(Mathf.Sin(_reloj * 53f + p.Fase), Mathf.Sin(_reloj * 61f + p.Fase * 1.3f), Mathf.Sin(_reloj * 47f + p.Fase * 0.7f)) * (temblor * tension)
                    : Vector3.zero;
                Vector3 pos = p.Pos - p.Llega * ((1f - k) * (1f - k) * 0.07f) + temblando;
                Poner(p, pos, p.Rot, k <= 0f ? 0f : Rebote(k));
            }
            if (_candado != null)
            {
                float k = Mathf.Clamp01((_t - _candado.Aparece) / caidaCandado);
                float caida = 1f - k * k;
                float vaiven = Mathf.Sin(_reloj * Mathf.PI * 2f / vaivenSegundos) * vaivenGrados * (_estado == Estado.Atada ? 1f : k);
                if (tension > 0f) vaiven += Mathf.Sin(_reloj * 38f) * 3f * tension;
                float punch = k >= 1f ? 1f + 0.14f * Mathf.Max(0f, 1f - (_t - _candado.Aparece - caidaCandado) / 0.16f) : 1f;
                Poner(_candado, _candado.Pos + Vector3.up * (caida * 0.24f), _candado.Rot * Quaternion.Euler(0f, 0f, vaiven), k <= 0f ? 0f : punch);
                if (arco != null)
                {
                    float cierre = Mathf.Clamp01((_t - _candado.Aparece - caidaCandado) / 0.07f);
                    arco.localPosition = _arcoReposo + Vector3.up * ((1f - cierre) * 0.05f);
                }
                if (!_chispasCierre && k >= 1f)
                {
                    _chispasCierre = true;
                    if (chispasCierre != null) chispasCierre.Play(true);
                }
            }
            if (_estado == Estado.Atando && _t >= duracionAtar + caidaCandado + 0.2f) _estado = Estado.Atada;
        }

        private void Lanzar(Pieza p, Vector3 medio, float fuerza, System.Random azar)
        {
            Vector3 fuera = p.Pos - medio;
            fuera.y = 0f;
            fuera = fuera.sqrMagnitude > 1e-6f ? fuera.normalized : new Vector3((float)azar.NextDouble() - 0.5f, 0f, (float)azar.NextDouble() - 0.5f).normalized;
            float r() => (float)azar.NextDouble() * 2f - 1f;
            p.Vel = (fuera * (0.7f + 0.5f * (float)azar.NextDouble()) + Vector3.up * (1.1f + 0.6f * (float)azar.NextDouble())) * fuerza
                    + new Vector3(r(), 0f, r()) * 0.25f * fuerza;
            p.GiroVel = new Vector3(r(), r(), r()) * 540f * fuerza;
            p.Oculta = p.T == null || !p.T.gameObject.activeSelf;
            if (p.Oculta) return;
            p.Pos = p.T.localPosition;
            p.Rot = p.T.localRotation;
        }

        /// <summary>Rotas: cada pieza vuela con su impulso, gira, cae y se encoge hasta desaparecer.</summary>
        private void Caer(float dt)
        {
            float vida = Mathf.Clamp01(_t / duracionRomper);
            float encoge = vida < 0.55f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (vida - 0.55f) / 0.45f);
            void Mover(Pieza p)
            {
                if (p == null || p.T == null || p.Oculta) return;
                p.Vel += Vector3.down * (Gravedad * dt);
                p.Pos += p.Vel * dt;
                p.Rot = Quaternion.Euler(p.GiroVel * dt) * p.Rot;
                Poner(p, p.Pos, p.Rot, encoge);
            }
            foreach (Pieza p in _eslabones) Mover(p);
            foreach (Pieza p in _estacas) Mover(p);
            Mover(_candado);
            if (arco != null) arco.localPosition = _arcoReposo + Vector3.up * (Mathf.Clamp01(_t / 0.08f) * 0.06f);
            if (vida >= 1f) Mostrar(false);
        }

        private static void Poner(Pieza p, Vector3 posicion, Quaternion rotacion, float escala)
        {
            if (p.T == null) return;
            bool visible = escala > 1e-3f;
            if (p.T.gameObject.activeSelf != visible) p.T.gameObject.SetActive(visible);
            if (!visible) return;
            p.T.localPosition = posicion;
            p.T.localRotation = rotacion;
            p.T.localScale = p.Escala * escala;
        }

        /// <summary>La cerradura: apagada hasta que el candado cierra, luego late; al tensarse arde; rota se apaga.</summary>
        private void Brillar()
        {
            if (_bloque == null || brillos == null) return;
            float fuerza;
            if (_estado == Estado.Rota) fuerza = Mathf.Max(0f, 1f - _t / 0.3f);
            else if (_estado == Estado.Suelta) fuerza = 0f;
            else
            {
                float cerrada = _candado != null ? Mathf.Clamp01((_t - _candado.Aparece - caidaCandado) / 0.1f) : 1f;
                float onda = 0.5f - 0.5f * Mathf.Cos(_reloj * Mathf.PI * 2f / latidoSegundos);
                fuerza = cerrada * Mathf.Lerp(latido.x, latido.y, onda);
                fuerza = Mathf.Lerp(fuerza, brilloTenso, Mathf.Clamp01(_tenso * 4f));
            }
            for (int i = 0; i < brillos.Length && i < _emisionBase.Length; i++)
            {
                if (brillos[i] == null) continue;
                brillos[i].GetPropertyBlock(_bloque);
                _bloque.SetColor(EmisionId, _emisionBase[i] * fuerza);
                brillos[i].SetPropertyBlock(_bloque);
            }
        }

        private void OnDestroy()
        {
            if (_raiz != null)
            {
                if (Application.isPlaying) Destroy(_raiz.gameObject);
                else DestroyImmediate(_raiz.gameObject);
            }
        }
    }
}
