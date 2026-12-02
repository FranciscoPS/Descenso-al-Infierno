using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Entorno
{
    /// <summary>
    /// La isla partida en trozos 3D (DAI-31): una sola malla con la losa, el muro y las paredes de las hendiduras,
    /// generada cerrada por <c>IslaRotaBuilder</c> (cerrada es la isla de siempre). Lo que se mueve se mueve deformando los
    /// vértices de una copia de la malla, con el Transform quieto en el centro de la isla (la semilla de tono de
    /// PiedraCel sale de la posición del objeto: así nada cambia de tono).
    /// <list type="bullet">
    /// <item>Cada hendidura se abre con su grieta: el labio se aparta de la línea lo mismo que el shader de la grieta abre
    /// su cinta (medio ancho × apertura × lo que ya pasó la punta), así la cinta del fondo llena la hendidura.</item>
    /// <item>Los trozos libres ceden: se hunden y se inclinan hacia fuera sobre su punta más cercana al Juez.</item>
    /// <item>Donde cada grieta rompe el borde, el bloque real del muro cae girando hacia fuera y deja la muesca.</item>
    /// </list>
    /// La maneja <see cref="EscaladaJuez"/> (que es quien sabe cuándo): abre, cede, suelta y quita, y la avanza cada cuadro
    /// (en el banco de pruebas, a mano). Las cintas de las grietas y las llamas del anillo de fuego que están sobre un trozo
    /// que cede lo siguen.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class IslaRota : MonoBehaviour
    {
        /// <summary>Un trozo libre: gira sobre un eje horizontal que pasa por su punta más cercana al Juez.</summary>
        [Serializable]
        public sealed class Trozo
        {
            [Tooltip("Nombre con el que lo nombran los trozos que ceden de EscaladaJuez.")]
            public string nombre;
            [Tooltip("Punto (en la isla) sobre el que gira: su punta más cercana al Juez, a ras de losa.")]
            public Vector3 pivote;
            [Tooltip("Eje horizontal del giro: inclinar en positivo baja su lado de fuera.")]
            public Vector3 eje = Vector3.right;
            [Tooltip("Trozo que lo lleva consigo (índice), o -1.")]
            public int padre = -1;
        }

        /// <summary>Un bloque del borde que se suelta cuando su grieta llega al borde.</summary>
        [Serializable]
        public sealed class Bloque
        {
            [Tooltip("Grieta (índice en Grietas) que lo suelta.")]
            public int grieta;
            [Tooltip("Centro del bloque (en la isla): cae girando alrededor de él.")]
            public Vector3 centro;
            [Tooltip("Hacia fuera de la isla (horizontal).")]
            public Vector3 fuera = Vector3.forward;
        }

        /// <summary>Una celda de la malla: qué trozo la mueve y si es un bloque del borde.</summary>
        [Serializable]
        public sealed class Celda
        {
            public string nombre;
            [Tooltip("Trozo que la mueve (índice en Trozos), o -1 si no cede.")]
            public int trozo = -1;
            [Tooltip("Bloque que es (índice en Bloques), o -1.")]
            public int bloque = -1;
        }

        /// <summary>Cómo cae un bloque del borde. Lo pone cada etapa de <see cref="EscaladaJuez"/>.</summary>
        [Serializable]
        public sealed class CaidaBloque
        {
            [Tooltip("Aceleración hacia abajo (unidades por segundo²).")]
            [Min(0f)] public float gravedad = 7f;
            [Tooltip("Velocidad hacia fuera de la isla al soltarse.")]
            [Min(0f)] public float empuje = 0.8f;
            [Tooltip("Grados por segundo que gira hacia fuera.")]
            public float giro = 75f;
            [Tooltip("Segundos que se ve caer; al final se encoge y desaparece.")]
            [Min(0.2f)] public float duracion = 1.6f;
        }

        /// <summary>Altura de la losa (en la isla): los trozos giran a ras de ella.</summary>
        public const float AlturaLosa = -0.03f;
        /// <summary>Largo (en avance) del borde blando de la punta de la grieta: el mismo que el del shader Grieta.</summary>
        private const float Cabeza = 0.035f;
        /// <summary>Segundos del final de la caída en que el bloque se encoge hasta desaparecer.</summary>
        private const float Encoge = 0.4f;

        [Tooltip("Las cintas de las grietas, en orden (0–4 la fase 2, 5–9 el 25 %): cada una abre su hendidura.")]
        public Renderer[] grietas = new Renderer[0];
        [Tooltip("Los trozos libres que pueden ceder (los nombra EscaladaJuez).")]
        public Trozo[] trozos = new Trozo[0];
        [Tooltip("Los bloques del borde, uno por grieta.")]
        public Bloque[] bloques = new Bloque[0];
        [Tooltip("Las celdas de la malla (UV4.x de cada vértice): la quieta, los trozos libres y los bloques.")]
        public Celda[] celdas = new Celda[0];
        [Tooltip("Llamas que bajan con su trozo (las del anillo de fuego que quedan sobre un trozo que cede).")]
        public Transform[] llamas = new Transform[0];
        [Tooltip("Celda de cada llama (en el orden de Llamas).")]
        public int[] celdaDeLlama = new int[0];

        // Estado.
        private float[] _avance, _apertura;
        private float[] _hundimiento, _inclinacion;
        private int[] _estadoBloque;          // 0 en su sitio, 1 cayendo, 2 ya no está
        private float[] _tiempoBloque;
        private CaidaBloque[] _caida;
        private bool _sucio;

        // La malla de la isla.
        private MeshFilter _filtro;
        private Mesh _compartida, _instancia;
        private Vector3[] _base, _normalesBase, _pos, _nor;
        private Vector4[] _grietaVertice, _desplazamiento;
        private int[] _celdaVertice;

        // Las cintas de las grietas y las llamas.
        private MeshFilter[] _cintas;
        private Mesh[] _cintaCompartida, _cintaInstancia;
        private Vector3[][] _cintaBase, _cintaPos;
        private int[][] _cintaCelda;
        private Vector3[] _llamaBase;

        // Transformación de cada celda.
        private Matrix4x4[] _matriz;
        private Quaternion[] _giro;
        private bool[] _mueve;

        /// <summary>Hay bloques cayendo: hay que seguir avanzándola aunque la etapa haya terminado.</summary>
        public bool Animando
        {
            get
            {
                if (_estadoBloque == null) return false;
                foreach (int estado in _estadoBloque) if (estado == 1) return true;
                return false;
            }
        }

        /// <summary>
        /// Abre la hendidura de la grieta cuya cinta es <paramref name="grieta"/>, con los mismos valores que su material
        /// (avance de la punta y apertura).
        /// </summary>
        public void Abrir(Renderer grieta, float avance, float apertura)
        {
            int k = Array.IndexOf(grietas, grieta);
            if (k < 0) return;
            Asegurar();
            if (Mathf.Approximately(_avance[k], avance) && Mathf.Approximately(_apertura[k], apertura)) return;
            _avance[k] = avance;
            _apertura[k] = apertura;
            _sucio = true;
        }

        /// <summary>El trozo <paramref name="trozo"/> se hunde <paramref name="hundimiento"/> y se inclina <paramref name="inclinacion"/> grados.</summary>
        public void Ceder(string trozo, float hundimiento, float inclinacion)
        {
            int i = IndiceTrozo(trozo);
            if (i < 0) return;
            Asegurar();
            if (Mathf.Approximately(_hundimiento[i], hundimiento) && Mathf.Approximately(_inclinacion[i], inclinacion)) return;
            _hundimiento[i] = hundimiento;
            _inclinacion[i] = inclinacion;
            _sucio = true;
        }

        /// <summary>Suelta el bloque del borde de esa grieta: empieza a caer.</summary>
        public void Soltar(Renderer grieta, CaidaBloque caida)
        {
            int b = BloqueDe(grieta);
            if (b < 0 || _estadoBloque[b] != 0) return;
            _estadoBloque[b] = 1;
            _tiempoBloque[b] = 0f;
            _caida[b] = caida ?? new CaidaBloque();
            _sucio = true;
        }

        /// <summary>El bloque del borde de esa grieta desaparece al momento (una etapa que se salta).</summary>
        public void Quitar(Renderer grieta)
        {
            int b = BloqueDe(grieta);
            if (b < 0 || _estadoBloque[b] == 2) return;
            _estadoBloque[b] = 2;
            _sucio = true;
        }

        /// <summary>La isla entera otra vez: todo cerrado, en su sitio, y la malla compartida de vuelta.</summary>
        public void Restablecer()
        {
            Asegurar();
            Array.Clear(_avance, 0, _avance.Length);
            Array.Clear(_apertura, 0, _apertura.Length);
            Array.Clear(_hundimiento, 0, _hundimiento.Length);
            Array.Clear(_inclinacion, 0, _inclinacion.Length);
            Array.Clear(_estadoBloque, 0, _estadoBloque.Length);
            Array.Clear(_tiempoBloque, 0, _tiempoBloque.Length);
            _sucio = true;
            Aplicar();
        }

        /// <summary>Avanza la caída de los bloques y aplica a la malla lo que haya cambiado.</summary>
        public void Avanzar(float segundos)
        {
            if (_estadoBloque != null)
            {
                for (int b = 0; b < _estadoBloque.Length; b++)
                {
                    if (_estadoBloque[b] != 1) continue;
                    _tiempoBloque[b] += segundos;
                    if (_tiempoBloque[b] >= _caida[b].duracion) _estadoBloque[b] = 2;
                    _sucio = true;
                }
            }
            if (_sucio) Aplicar();
        }

        /// <summary>Las posiciones de los vértices de la isla ahora mismo (las de la malla compartida si está entera).</summary>
        internal Vector3[] VerticesActuales
        {
            get
            {
                AsegurarMalla();
                return _instancia != null ? _pos : _base;
            }
        }

        /// <summary>Qué tanto está abierta la grieta <paramref name="k"/> en el avance <paramref name="u"/> (0–1).</summary>
        internal float AperturaEn(int k, float u)
        {
            if (_avance == null || k < 0 || k >= _avance.Length) return 0f;
            return _apertura[k] * Mathf.Clamp01((_avance[k] - u) / Cabeza);
        }

        private void OnDestroy() => SoltarInstancias();

        private int IndiceTrozo(string nombre)
        {
            for (int i = 0; i < trozos.Length; i++) if (trozos[i] != null && trozos[i].nombre == nombre) return i;
            return -1;
        }

        private int BloqueDe(Renderer grieta)
        {
            int k = Array.IndexOf(grietas, grieta);
            if (k < 0) return -1;
            Asegurar();
            for (int b = 0; b < bloques.Length; b++) if (bloques[b] != null && bloques[b].grieta == k) return b;
            return -1;
        }

        private void Asegurar()
        {
            if (_avance != null && _avance.Length == grietas.Length && _hundimiento.Length == trozos.Length && _estadoBloque.Length == bloques.Length &&
                _matriz.Length == celdas.Length) return;
            _avance = new float[grietas.Length];
            _apertura = new float[grietas.Length];
            _hundimiento = new float[trozos.Length];
            _inclinacion = new float[trozos.Length];
            _estadoBloque = new int[bloques.Length];
            _tiempoBloque = new float[bloques.Length];
            _caida = new CaidaBloque[bloques.Length];
            _matriz = new Matrix4x4[celdas.Length];
            _giro = new Quaternion[celdas.Length];
            _mueve = new bool[celdas.Length];
        }

        private void AsegurarMalla()
        {
            if (_base != null) return;
            _filtro = GetComponent<MeshFilter>();
            _compartida = _filtro.sharedMesh;
            if (_compartida == null) { _base = new Vector3[0]; return; }
            _base = _compartida.vertices;
            _normalesBase = _compartida.normals;
            var cuatro = new List<Vector4>();
            _compartida.GetUVs(1, cuatro);
            _grietaVertice = cuatro.Count == _base.Length ? cuatro.ToArray() : Relleno(_base.Length, new Vector4(-1f, 0f, -1f, 0f));
            cuatro.Clear();
            _compartida.GetUVs(2, cuatro);
            _desplazamiento = cuatro.Count == _base.Length ? cuatro.ToArray() : Relleno(_base.Length, Vector4.zero);
            var dos = new List<Vector2>();
            _compartida.GetUVs(3, dos);
            _celdaVertice = new int[_base.Length];
            if (dos.Count == _base.Length) for (int i = 0; i < _base.Length; i++) _celdaVertice[i] = Mathf.RoundToInt(dos[i].x);

            _cintas = new MeshFilter[grietas.Length];
            _cintaCompartida = new Mesh[grietas.Length];
            _cintaInstancia = new Mesh[grietas.Length];
            _cintaBase = new Vector3[grietas.Length][];
            _cintaPos = new Vector3[grietas.Length][];
            _cintaCelda = new int[grietas.Length][];
            for (int k = 0; k < grietas.Length; k++)
            {
                MeshFilter cinta = grietas[k] != null ? grietas[k].GetComponent<MeshFilter>() : null;
                if (cinta == null || cinta.sharedMesh == null) continue;
                _cintas[k] = cinta;
                _cintaCompartida[k] = cinta.sharedMesh;
                _cintaBase[k] = cinta.sharedMesh.vertices;
                dos.Clear();
                cinta.sharedMesh.GetUVs(1, dos);
                _cintaCelda[k] = new int[_cintaBase[k].Length];
                if (dos.Count == _cintaBase[k].Length) for (int i = 0; i < dos.Count; i++) _cintaCelda[k][i] = Mathf.RoundToInt(dos[i].x);
            }

            _llamaBase = new Vector3[llamas.Length];
            for (int i = 0; i < llamas.Length; i++) if (llamas[i] != null) _llamaBase[i] = llamas[i].localPosition;
        }

        private static Vector4[] Relleno(int n, Vector4 valor)
        {
            var arreglo = new Vector4[n];
            for (int i = 0; i < n; i++) arreglo[i] = valor;
            return arreglo;
        }

        /// <summary>Lleva a la malla (y a las cintas y llamas) el estado actual.</summary>
        internal void Aplicar()
        {
            _sucio = false;
            Asegurar();
            AsegurarMalla();
            if (_base.Length == 0) return;
            bool entera = CalcularCeldas();
            for (int k = 0; k < _apertura.Length && entera; k++) if (_apertura[k] > 0f && _avance[k] > 0f) entera = false;
            if (entera)
            {
                // Cerrada y en su sitio: la malla compartida, tal cual (la isla de siempre).
                SoltarInstancias();
                return;
            }

            if (_instancia == null)
            {
                _instancia = Instantiate(_compartida);
                _instancia.name = _compartida.name + " (rota)";
                _instancia.MarkDynamic();
                _pos = new Vector3[_base.Length];
                _nor = new Vector3[_base.Length];
                _filtro.sharedMesh = _instancia;
            }
            for (int i = 0; i < _base.Length; i++)
            {
                Vector3 p = _base[i];
                Vector4 g = _grietaVertice[i], d = _desplazamiento[i];
                if (g.x >= 0f)
                {
                    float f = AperturaEn((int)g.x, g.y);
                    p.x += d.x * f;
                    p.z += d.y * f;
                }
                if (g.z >= 0f)
                {
                    float f = AperturaEn((int)g.z, g.w);
                    p.x += d.z * f;
                    p.z += d.w * f;
                }
                int c = _celdaVertice[i];
                if (c >= 0 && c < _mueve.Length && _mueve[c])
                {
                    _pos[i] = _matriz[c].MultiplyPoint3x4(p);
                    _nor[i] = _giro[c] * _normalesBase[i];
                }
                else
                {
                    _pos[i] = p;
                    _nor[i] = _normalesBase[i];
                }
            }
            _instancia.SetVertices(_pos);
            _instancia.SetNormals(_nor);
            _instancia.RecalculateBounds();

            AplicarCintas();
            AplicarLlamas();
        }

        /// <summary>Las cintas siguen a su trozo (la apertura la hace su shader): solo las que tocan un trozo que se movió.</summary>
        private void AplicarCintas()
        {
            for (int k = 0; k < _cintas.Length; k++)
            {
                if (_cintas[k] == null) continue;
                int[] celdasCinta = _cintaCelda[k];
                bool mueve = false;
                for (int i = 0; i < celdasCinta.Length && !mueve; i++) mueve = celdasCinta[i] < _mueve.Length && _mueve[celdasCinta[i]];
                if (!mueve)
                {
                    if (_cintaInstancia[k] != null) RestaurarCinta(k);
                    continue;
                }
                if (_cintaInstancia[k] == null)
                {
                    _cintaInstancia[k] = Instantiate(_cintaCompartida[k]);
                    _cintaInstancia[k].name = _cintaCompartida[k].name + " (rota)";
                    _cintaInstancia[k].MarkDynamic();
                    _cintaPos[k] = new Vector3[_cintaBase[k].Length];
                    _cintas[k].sharedMesh = _cintaInstancia[k];
                }
                Vector3[] baseCinta = _cintaBase[k], pos = _cintaPos[k];
                for (int i = 0; i < baseCinta.Length; i++)
                {
                    int c = celdasCinta[i];
                    pos[i] = c < _mueve.Length && _mueve[c] ? _matriz[c].MultiplyPoint3x4(baseCinta[i]) : baseCinta[i];
                }
                _cintaInstancia[k].SetVertices(pos);
                _cintaInstancia[k].RecalculateBounds();
            }
        }

        /// <summary>Las llamas del anillo de fuego bajan con su trozo, solo en altura (su semilla sale de X/Z).</summary>
        private void AplicarLlamas()
        {
            for (int i = 0; i < llamas.Length && i < celdaDeLlama.Length && i < _llamaBase.Length; i++)
            {
                if (llamas[i] == null) continue;
                int c = celdaDeLlama[i];
                Vector3 b = _llamaBase[i];
                float sube = 0f;
                if (c >= 0 && c < _mueve.Length && _mueve[c]) sube = _matriz[c].MultiplyPoint3x4(new Vector3(b.x, AlturaLosa, b.z)).y - AlturaLosa;
                llamas[i].localPosition = new Vector3(b.x, b.y + sube, b.z);
            }
        }

        /// <summary>Calcula la transformación de cada celda. Devuelve si ninguna se mueve.</summary>
        private bool CalcularCeldas()
        {
            bool quieta = true;
            for (int c = 0; c < celdas.Length; c++)
            {
                Matrix4x4 m = Matrix4x4.identity;
                Quaternion q = Quaternion.identity;
                Celda celda = celdas[c];
                if (celda != null)
                {
                    // El trozo y los que lo llevan: primero el de más arriba (el padre mueve al hijo con su giro ya hecho).
                    for (int t = celda.trozo, vueltas = 0; t >= 0 && t < trozos.Length && vueltas < 8; t = trozos[t].padre, vueltas++)
                    {
                        if (_hundimiento[t] == 0f && _inclinacion[t] == 0f) continue;
                        Trozo trozo = trozos[t];
                        Quaternion giro = Quaternion.AngleAxis(_inclinacion[t], trozo.eje);
                        Matrix4x4 local = Matrix4x4.Translate(Vector3.down * _hundimiento[t] + trozo.pivote) * Matrix4x4.Rotate(giro) * Matrix4x4.Translate(-trozo.pivote);
                        m = local * m;
                        q = giro * q;
                    }
                    if (celda.bloque >= 0 && celda.bloque < bloques.Length && _estadoBloque[celda.bloque] != 0)
                    {
                        Matrix4x4 caida = Caida(celda.bloque, out Quaternion giroCaida);
                        m = m * caida;
                        q = q * giroCaida;
                    }
                }
                _matriz[c] = m;
                _giro[c] = q;
                _mueve[c] = m != Matrix4x4.identity;
                if (_mueve[c]) quieta = false;
            }
            return quieta;
        }

        /// <summary>El bloque cae hacia fuera girando sobre su centro, y al final se encoge hasta desaparecer.</summary>
        private Matrix4x4 Caida(int b, out Quaternion giro)
        {
            Bloque bloque = bloques[b];
            if (_estadoBloque[b] == 2)
            {
                giro = Quaternion.identity;
                return Matrix4x4.Translate(bloque.centro) * Matrix4x4.Scale(Vector3.zero) * Matrix4x4.Translate(-bloque.centro);
            }
            CaidaBloque caida = _caida[b] ?? new CaidaBloque();
            float t = _tiempoBloque[b];
            Vector3 fuera = bloque.fuera;
            fuera.y = 0f;
            fuera = fuera.sqrMagnitude > 1e-6f ? fuera.normalized : Vector3.forward;
            giro = Quaternion.AngleAxis(caida.giro * t, new Vector3(fuera.z, 0f, -fuera.x));
            Vector3 mover = fuera * (caida.empuje * t) + Vector3.down * (0.5f * caida.gravedad * t * t);
            float escala = 1f - Mathf.SmoothStep(0f, 1f, (t - (caida.duracion - Encoge)) / Encoge);
            return Matrix4x4.Translate(bloque.centro + mover) * Matrix4x4.Rotate(giro) * Matrix4x4.Scale(Vector3.one * escala) * Matrix4x4.Translate(-bloque.centro);
        }

        private void SoltarInstancias()
        {
            if (_filtro != null && _instancia != null)
            {
                _filtro.sharedMesh = _compartida;
                Destruir(_instancia);
                _instancia = null;
            }
            if (_cintaInstancia != null)
                for (int k = 0; k < _cintaInstancia.Length; k++) if (_cintaInstancia[k] != null) RestaurarCinta(k);
            if (_llamaBase != null)
                for (int i = 0; i < llamas.Length && i < _llamaBase.Length; i++) if (llamas[i] != null) llamas[i].localPosition = _llamaBase[i];
        }

        private void RestaurarCinta(int k)
        {
            if (_cintas[k] != null) _cintas[k].sharedMesh = _cintaCompartida[k];
            Destruir(_cintaInstancia[k]);
            _cintaInstancia[k] = null;
        }

        private static void Destruir(UnityEngine.Object objeto)
        {
            if (objeto == null) return;
            if (Application.isPlaying) Destroy(objeto);
            else DestroyImmediate(objeto);
        }
    }
}
