using System;
using System.Collections.Generic;
using DescensoCartas3D.Entorno;
using DescensoCartas3D.Vfx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Celda = DescensoCartas3D.Arte.Vfx;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// La isla se parte cuando el Juez entra en su segunda fase (Veredicto final): cinco grietas corren por la losa desde
    /// el Juez hasta el borde, entre las secciones, con luz carmesí desde abajo y brasas que suben; donde llegan al borde
    /// se desprende un trozo de la isla que cae al abismo, y los cuatro braseros cian pasan a fuego carmesí.
    /// Aquí se generan las mallas de las grietas, sus materiales, el efecto del desprendimiento y se instala todo en
    /// <c>Prefabs/Entorno/Isla.prefab</c> con su <see cref="EscaladaJuez"/> (solo lo que falte).
    /// </summary>
    public static partial class VfxVolumenBuilder
    {
        private const string RutaIsla = "Assets/DescensoCartas3D/Prefabs/Entorno/Isla.prefab";
        private const string RutaLlamaCarmesi = "Assets/DescensoCartas3D/Materials/EfectosCel/M_Cel_LlamaPlana_Sangre_Mundo.mat";
        private const string RutaHaloCarmesi = "Assets/DescensoCartas3D/Materials/Entorno/M_Halo_Carmesi.mat";
        /// <summary>
        /// La cinta de una rama va por debajo de la de la grieta de la que nace: donde se solapan, junto a la base, la
        /// principal la tapa siempre (a la misma altura, las dos se peleaban por el mismo píxel y parpadeaban).
        /// </summary>
        private const float BajadaRama = 0.003f;
        /// <summary>Cuánto sube cada tramo sobre el anterior: si dos tramos de una cinta se solapan en un giro, gana siempre el mismo.</summary>
        private const float SubidaPorTramo = 0.0004f;
        /// <summary>La luz carmesí tumbada sobre cada grieta: por encima del tramo más alto, para sumar su brillo a toda la grieta.</summary>
        private const float AlturaLuz = -0.012f;
        /// <summary>Cuánto del ancho de cada grieta se dibuja: Francisco las pidió más delgadas (la mitad) el 24-11-2026.</summary>
        private const float GrosorGrietas = 0.5f;
        /// <summary>Radio hasta el que llegan las grietas: el borde de la losa (polígono de radio ~5,7).</summary>
        private const float RadioBorde = 5.6f;
        /// <summary>
        /// Desde DAI-31 la isla se parte de verdad: la cinta de cada grieta, y la de cada rama fina, va al fondo de su
        /// hendidura (luz y brasas que suben). Nada queda dibujado sobre la losa.
        /// </summary>
        internal const float FondoGrieta = -0.75f;
        /// <summary>Las grietas que nacen de otra van un pelo más abajo en el fondo: donde se cruzan, gana la madre.</summary>
        private const float BajadaHija = 0.004f;
        /// <summary>La cinta del fondo acaba un poco antes de la cara del muro (apotema 5,54), para no asomar fuera.</summary>
        private const float ApotemaFinCinta = 5.5f;

        private readonly struct GrietaIsla
        {
            public readonly Vector2 Desde, Hasta;
            public readonly int Semilla;
            public readonly float Ancho;
            /// <summary>Grieta sobre la que nace (su origen se pega a ella), o -1.</summary>
            public readonly int Padre;
            /// <summary>Nace en medio de la losa, sin tocar otra grieta: su ancho empieza en cero.</summary>
            public readonly bool InicioCiego;
            public GrietaIsla(Vector2 desde, Vector2 hasta, int semilla, float ancho, int padre = -1, bool inicioCiego = false)
            {
                Desde = desde; Hasta = hasta; Semilla = semilla; Ancho = ancho; Padre = padre; InicioCiego = inicioCiego;
            }
        }

        // Desde las esquinas de la losa del Juez hacia el borde por el suelo libre: las dos diagonales de delante (entre la
        // sección de abajo y las de los lados), las dos de atrás y una detrás del Juez. En coordenadas de la isla (X, Z).
        // Las de atrás nacen en la costura bajo la carta del Juez (ver IslaRotaGeometria); las de delante, ciegas bajo ella.
        private static readonly GrietaIsla[] GrietasIsla =
        {
            new GrietaIsla(new Vector2(-0.6f, -0.85f), new Vector2(-3.98f, -3.96f), 11, 0.27f, inicioCiego: true),
            new GrietaIsla(new Vector2(0.6f, -0.85f), new Vector2(3.98f, -3.96f), 23, 0.27f, inicioCiego: true),
            new GrietaIsla(new Vector2(-0.55f, 1.0f), new Vector2(-3.12f, 4.64f), 37, 0.24f),
            new GrietaIsla(new Vector2(0.55f, 1.0f), new Vector2(3.18f, 4.6f), 41, 0.24f),
            new GrietaIsla(new Vector2(0.05f, 1.05f), new Vector2(-0.3f, 5.58f), 53, 0.2f),
        };

        // El derrumbe del 25 %: grietas a otros puntos del borde, desde los lados de fuera de las secciones laterales, desde
        // media grieta de delante hacia los costados de delante, y una detrás. Las tres últimas nacen sobre otra grieta.
        private static readonly GrietaIsla[] GrietasDerrumbe =
        {
            new GrietaIsla(new Vector2(-4.15f, 0.35f), new Vector2(-5.6f, -0.15f), 61, 0.22f, inicioCiego: true),
            new GrietaIsla(new Vector2(4.15f, -0.35f), new Vector2(5.6f, 0.2f), 67, 0.22f, inicioCiego: true),
            new GrietaIsla(new Vector2(-2.55f, -2.6f), new Vector2(-2.95f, -4.75f), 71, 0.2f, padre: 0),
            new GrietaIsla(new Vector2(2.55f, -2.6f), new Vector2(2.95f, -4.75f), 73, 0.2f, padre: 1),
            new GrietaIsla(new Vector2(-0.2f, 3.2f), new Vector2(1.9f, 5.26f), 79, 0.18f, padre: 4),
        };

        /// <summary>
        /// Una grieta lista para dibujarse y para partir la isla (una sola fuente para la cinta y para los trozos): su
        /// polilínea, el avance (u, 0 en el origen y 1 en el borde) y el medio ancho de cada lado (izquierda, derecha) en cada
        /// punto, y sus ramas finas (hasta dos). En coordenadas de la isla (X, Z).
        /// </summary>
        internal sealed class LineaGrieta
        {
            public int Indice;
            public int Padre = -1;
            public bool InicioCiego;
            public readonly List<Vector2> Puntos = new List<Vector2>();
            public readonly List<float> U = new List<float>();
            public readonly List<Vector2> Anchos = new List<Vector2>();
            public readonly List<RamaGrieta> Ramas = new List<RamaGrieta>();
        }

        /// <summary>
        /// Una rama fina: una hendidura de verdad (desde el 02-12-2026; antes iba dibujada sobre la losa) que nace en un
        /// vértice de su grieta y acaba ciega, en punta, dentro del mismo trozo. Se abre con la cuenta de su grieta: U lleva
        /// el avance de la madre en cada punto, así la rama crece hacia su punta mientras la madre avanza.
        /// </summary>
        internal sealed class RamaGrieta
        {
            public readonly List<Vector2> Puntos = new List<Vector2>();
            public readonly List<Vector2> Anchos = new List<Vector2>();
            /// <summary>El avance de la grieta madre en cada punto: <see cref="U0"/> en la base, <see cref="U1"/> en la punta.</summary>
            public readonly List<float> U = new List<float>();
            public float U0, U1;
            /// <summary>Largo del primer tramo, recto: desde ahí la rama ya está fuera del labio de la madre abierta.</summary>
            public float Salida;
            /// <summary>El vértice de su grieta en que nace.</summary>
            public int Nace;
            // Lo que le tocó del azar de su grieta: con esto se vuelve a trazar desde otro vértice (ver RecortarRamas).
            /// <summary>Hacia qué lado de su grieta se va: 1 a la izquierda, -1 a la derecha.</summary>
            public float Lado;
            /// <summary>Cuánto se aparta del rumbo de su grieta (radianes, con el signo del lado), antes de abrirla de la madre.</summary>
            public float Giro;
            /// <summary>Su largo antes de recortarla.</summary>
            public float Largo;
            /// <summary>El desvío (de -1 a 1) de cada punto tras la base; el primero no se usa (el primer tramo va recto).</summary>
            public readonly List<float> Desvios = new List<float>();
        }

        /// <summary>
        /// Las diez grietas de la isla en orden (las cinco de la fase 2 y las cinco del 25 %), con su zigzag y su ancho de
        /// semilla fija. Cada una llega justo al borde de la losa; las que nacen sobre otra empiezan en un punto de su madre.
        /// Sus ramas ya vienen recortadas (<see cref="RecortarRamas"/>).
        /// </summary>
        internal static List<LineaGrieta> LineasIsla()
        {
            var lineas = new List<LineaGrieta>();
            var definiciones = new List<GrietaIsla>(GrietasIsla);
            definiciones.AddRange(GrietasDerrumbe);
            for (int i = 0; i < definiciones.Count; i++)
            {
                GrietaIsla g = definiciones[i];
                Vector2 desde = g.Padre >= 0 ? PuntoMasCercano(lineas[g.Padre].Puntos, g.Desde) : g.Desde;
                if (g.Padre >= 0) desde = AlVerticeCercano(lineas[g.Padre].Puntos, desde, PegaUnion);
                lineas.Add(Linea(i, g, desde, AlBordeDeLaLosa(desde, g.Hasta)));
            }
            RecortarRamas(lineas);
            return lineas;
        }

        /// <summary>
        /// Una unión (donde nace una grieta sobre otra) a menos de esto de un vértice de la madre nace en ese vértice: un
        /// tramo muy corto junto a la unión haría que, al abrirse las dos hendiduras, la punta del trozo de entre las dos
        /// adelantara a su vecina.
        /// </summary>
        internal const float PegaUnion = 0.1f;

        /// <summary>El vértice de la polilínea (sin contar sus extremos) a menos de <paramref name="distancia"/> de p, o p.</summary>
        internal static Vector2 AlVerticeCercano(List<Vector2> polilinea, Vector2 p, float distancia)
        {
            Vector2 mejor = p;
            float mejorDistancia = distancia * distancia;
            for (int i = 1; i < polilinea.Count - 1; i++)
            {
                float d = (polilinea[i] - p).sqrMagnitude;
                if (d < mejorDistancia) { mejorDistancia = d; mejor = polilinea[i]; }
            }
            return mejor;
        }

        /// <summary>Dónde corta el borde de la losa (polígono de 16 lados, apotema 5,6) la recta que va de desde a hasta.</summary>
        internal static Vector2 AlBordeDeLaLosa(Vector2 desde, Vector2 hasta)
        {
            Vector2 dir = (hasta - desde).normalized;
            float mejor = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                // Lado i: su normal apunta a 22,5·i grados (los vértices van a 11,25 + 22,5·i).
                float a = i * 22.5f * Mathf.Deg2Rad;
                var normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float avance = Vector2.Dot(dir, normal);
                if (avance <= 1e-5f) continue;
                float t = (Arte.Losa.Radio - Vector2.Dot(desde, normal)) / avance;
                if (t > 0f && t < mejor) mejor = t;
            }
            return desde + dir * mejor;
        }

        private static Vector2 PuntoMasCercano(List<Vector2> polilinea, Vector2 p)
        {
            Vector2 mejor = polilinea[0];
            float distancia = float.MaxValue;
            for (int i = 0; i < polilinea.Count - 1; i++)
            {
                Vector2 a = polilinea[i], ab = polilinea[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                Vector2 q = a + ab * t;
                if ((q - p).sqrMagnitude < distancia) { distancia = (q - p).sqrMagnitude; mejor = q; }
            }
            return mejor;
        }

        /// <summary>
        /// La polilínea de una grieta con la misma secuencia de azar de siempre: zigzag más fuerte en el medio y nulo en los
        /// extremos, estrecha junto a su origen y ancha donde rompe el borde, y desigual (cada lado se abre a su manera). Las
        /// ramas nacen en un vértice de la grieta (su hendidura sale de la de la madre) y se van hacia el lado en que giran.
        /// </summary>
        private static LineaGrieta Linea(int indice, GrietaIsla g, Vector2 desde, Vector2 hasta)
        {
            var linea = new LineaGrieta { Indice = indice, Padre = g.Padre, InicioCiego = g.InicioCiego };
            var azar = new System.Random(g.Semilla);
            float R() => (float)azar.NextDouble() * 2f - 1f;
            Vector2 eje = hasta - desde;
            float largo = eje.magnitude;
            Vector2 dir = eje / largo;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            int tramos = Mathf.Max(6, Mathf.CeilToInt(largo / 0.32f));
            for (int i = 0; i <= tramos; i++)
            {
                float u = i / (float)tramos;
                float desvio = (i == 0 || i == tramos) ? 0f : R() * 0.17f * (1f - Mathf.Pow(2f * u - 1f, 2f));
                linea.Puntos.Add(desde + eje * u + perp * desvio);
                linea.U.Add(u);
                float ancho = g.Ancho * GrosorGrietas * (0.3f + 0.7f * Mathf.SmoothStep(0f, 1f, u / 0.32f)) * (1f - 0.15f * u);
                var anchos = new Vector2(ancho * (0.5f + 0.75f * (float)azar.NextDouble()), ancho * (0.5f + 0.75f * (float)azar.NextDouble()));
                // Una grieta ciega se cierra en su origen: la hendidura empieza en punta.
                linea.Anchos.Add(g.InicioCiego && i == 0 ? Vector2.zero : anchos);
            }

            float[] nacen = { 0.42f, 0.7f };
            for (int r = 0; r < nacen.Length; r++)
            {
                var rama = new RamaGrieta
                {
                    Nace = Mathf.Clamp(Mathf.RoundToInt(nacen[r] * tramos), 1, tramos - 1),
                    Lado = (r % 2 == 0 ? 1f : -1f) * (g.Semilla % 2 == 0 ? 1f : -1f),
                };
                rama.Giro = (32f + 14f * (float)azar.NextDouble()) * rama.Lado * Mathf.Deg2Rad;
                rama.Largo = 0.55f + 0.4f * (float)azar.NextDouble();
                for (int i = 1; i <= TramosRama; i++) rama.Desvios.Add(R());
                TrazarRama(linea, rama, rama.Nace);
                linea.Ramas.Add(rama);
            }
            return linea;
        }

        /// <summary>Tramos de una rama: el primero recto, los otros con su desvío.</summary>
        private const int TramosRama = 4;

        /// <summary>
        /// Traza la rama desde el vértice <paramref name="nace"/> de su grieta (en la isla partida, un vértice de las dos
        /// hendiduras), bien abierta de los dos tramos de la madre que llegan a él (en una cuña fina, la hendidura de la
        /// madre se comería la de la rama al abrirse). Sale recta hasta quedar fuera de la hendidura de la madre abierta
        /// (<see cref="SalidaDeLaMadre"/>) y de ahí sigue con su zigzag hasta la punta, cada vez más fina.
        /// </summary>
        private static void TrazarRama(LineaGrieta linea, RamaGrieta rama, int nace)
        {
            Vector2 desde = linea.Puntos[0], eje = linea.Puntos[linea.Puntos.Count - 1] - desde;
            float largo = eje.magnitude;
            Vector2 dir = eje / largo;
            float cos = Mathf.Cos(rama.Giro), sen = Mathf.Sin(rama.Giro);
            Vector2 rumbo = new Vector2(dir.x * cos - dir.y * sen, dir.x * sen + dir.y * cos);
            Vector2 origen = linea.Puntos[nace];
            rumbo = AbiertoDeLaMadre(rumbo, linea.Puntos[nace - 1], origen, linea.Puntos[nace + 1], rama.Lado);
            Vector2 perpRama = new Vector2(-rumbo.y, rumbo.x);
            float anchoNace = Mathf.Min(linea.Anchos[nace].x, linea.Anchos[nace].y) * 0.55f;
            rama.Salida = SalidaDeLaMadre(linea, origen, rumbo, rama.Lado, anchoNace);
            // Pasada la salida, la rama sigue como poco lo que pide AsomaRama (y algo de aire para su zigzag).
            float largoRama = Mathf.Max(rama.Largo, rama.Salida + AsomaRama + 0.15f);
            rama.U0 = linea.U[nace];
            rama.U1 = Mathf.Min(1f, rama.U0 + largoRama / largo);
            rama.Puntos.Clear();
            rama.Anchos.Clear();
            rama.U.Clear();
            for (int i = 0; i <= TramosRama; i++)
            {
                float s = i == 0 ? 0f : rama.Salida + (largoRama - rama.Salida) * (i - 1) / (TramosRama - 1f);
                float desvio = i < 2 ? 0f : rama.Desvios[i - 1] * 0.07f;
                rama.Puntos.Add(origen + rumbo * s + perpRama * desvio);
                float ancho = anchoNace * (1f - s / largoRama);
                rama.Anchos.Add(new Vector2(ancho, ancho));
                rama.U.Add(Mathf.Lerp(rama.U0, rama.U1, s / largoRama));
            }
        }

        /// <summary>
        /// Lo que la rama corre recta desde su base hasta que su hendidura abierta (de <paramref name="anchoNace"/> de medio
        /// ancho) queda a <see cref="HuecoConLaMadre"/> de la de la madre abierta, con el labio de la madre que da a la rama
        /// (<paramref name="lado"/>), y un pelo más.
        /// </summary>
        private static float SalidaDeLaMadre(LineaGrieta madre, Vector2 origen, Vector2 rumbo, float lado, float anchoNace)
        {
            const float tope = 1.5f, holgura = 0.02f;
            for (float s = PasoRama; s < tope; s += PasoRama)
            {
                float distancia = DistanciaAPolilinea(origen + rumbo * s, madre.Puntos, madre.Anchos, out float labio, lado);
                if (distancia >= labio + anchoNace + HuecoConLaMadre + holgura) return s;
            }
            return tope;
        }

        /// <summary>Lo menos que se aparta una rama, en su base, de cada uno de los dos tramos de su grieta (grados).</summary>
        private const float AnguloRama = 50f;

        /// <summary>
        /// El rumbo de la rama, girado lo justo para que en su base se aparte al menos <see cref="AnguloRama"/> del tramo que
        /// llega a ella (<paramref name="antes"/>) y del que sale (<paramref name="despues"/>), del lado hacia el que gira.
        /// </summary>
        private static Vector2 AbiertoDeLaMadre(Vector2 rumbo, Vector2 antes, Vector2 origen, Vector2 despues, float lado)
        {
            float adelante = Mathf.Atan2(despues.y - origen.y, despues.x - origen.x) * Mathf.Rad2Deg;
            float atras = Mathf.Atan2(antes.y - origen.y, antes.x - origen.x) * Mathf.Rad2Deg;
            float angulo = Mathf.Atan2(rumbo.y, rumbo.x) * Mathf.Rad2Deg;
            // Todo medido desde el tramo de adelante, hacia el lado de la rama (antihorario si gira a la izquierda).
            float hueco = lado > 0f ? Mathf.Repeat(atras - adelante, 360f) : Mathf.Repeat(adelante - atras, 360f);
            float gira = lado > 0f ? Mathf.DeltaAngle(adelante, angulo) : Mathf.DeltaAngle(angulo, adelante);
            float minimo = Mathf.Min(AnguloRama, hueco * 0.5f), maximo = Mathf.Max(hueco - AnguloRama, hueco * 0.5f);
            gira = Mathf.Clamp(gira, minimo, maximo);
            float nuevo = (adelante + (lado > 0f ? gira : -gira)) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(nuevo), Mathf.Sin(nuevo));
        }

        /// <summary>Normal (a la izquierda) de una polilínea en un punto: la de la tangente promediada con sus vecinos.</summary>
        internal static Vector2 NormalEn(List<Vector2> puntos, int i)
        {
            Vector2 antes = puntos[Mathf.Max(0, i - 1)], despues = puntos[Mathf.Min(puntos.Count - 1, i + 1)];
            Vector2 t = (despues - antes).normalized;
            return new Vector2(-t.y, t.x);
        }

        // ================================================================== ramas
        /// <summary>Cada cuánto (a lo largo de la rama) se mira si ya roza algo.</summary>
        private const float PasoRama = 0.02f;
        /// <summary>Una rama que, recortada, queda más corta que esto no se hace: sería una muesca, no una grieta.</summary>
        private const float LargoMinimoRama = 0.3f;
        /// <summary>Lo que una rama corre, como poco, pasada su salida de la hendidura de la madre: menos, apenas asomaría.</summary>
        private const float AsomaRama = 0.15f;
        /// <summary>
        /// Lo que una rama se aparta de la línea de otra grieta o de otra rama, y lo que queda, como poco, entre las dos
        /// hendiduras abiertas (el medio ancho de cada una aparte).
        /// </summary>
        internal const float MargenRama = 0.3f, HuecoEntreHendiduras = 0.1f;
        /// <summary>
        /// Lo que queda, como poco, entre la hendidura de la rama y la de su madre, las dos abiertas, una vez pasado el
        /// primer tramo (el zigzag de la madre puede volver hacia la rama).
        /// </summary>
        private const float HuecoConLaMadre = 0.06f;
        /// <summary>
        /// Lo que una rama se aparta del borde de la losa: en sus últimos 0,65 salen las roturas de los bloques que caen, y
        /// por fuera arde el anillo de fuego.
        /// </summary>
        internal const float MargenBorde = 0.8f;
        /// <summary>Lo que una rama se aparta de una casilla del tablero: abierta, no se mete bajo una carta.</summary>
        internal const float MargenCasilla = 0.12f;
        /// <summary>Radio alrededor de un brasero (su pie y algo de aire) en que no entra una rama.</summary>
        internal const float RadioBrasero = 0.55f;

        /// <summary>
        /// Medio tamaño de una casilla del tablero de MesaAuto (Tablero/Seccion_Abajo, _Izquierda y _Derecha, de 3 × 2): el
        /// de sus Renderers, como lo mide IslaRotaTests.
        /// </summary>
        internal static readonly Vector2 MedioTamanoCasilla = new Vector2(0.407f, 0.473f);
        /// <summary>Los braseros de Isla.prefab (los cuatro de las diagonales y los dos del Juez), donde los pone EntornoBuilder.</summary>
        internal static readonly Vector2[] Braseros =
        {
            new Vector2(-3.9f, -3f), new Vector2(3.9f, -3f), new Vector2(-4.5f, 1.9f), new Vector2(4.5f, 1.9f), new Vector2(-1.25f, 1.3f), new Vector2(1.25f, 1.3f)
        };

        /// <summary>
        /// El centro de cada casilla del tablero en el suelo de la isla: abajo (delante del Juez) tres columnas y dos filas
        /// hacia el jugador; a izquierda y derecha, dos columnas hacia fuera y tres filas. Paso 1,2 y primera fila a 2,4.
        /// </summary>
        internal static IEnumerable<Vector2> CentrosDeCasillas()
        {
            for (int col = -1; col <= 1; col++)
            for (int fila = 0; fila < 2; fila++)
                yield return new Vector2(col * 1.2f, -(2.4f + fila * 1.2f));
            for (int lado = -1; lado <= 1; lado += 2)
            for (int col = 0; col < 2; col++)
            for (int fila = -1; fila <= 1; fila++)
                yield return new Vector2(lado * (2.4f + col * 1.2f), fila * 1.2f);
        }

        /// <summary>
        /// Cada rama se corta antes del primer roce: con la hendidura de otra grieta o de una rama ya hecha, con la de su
        /// propia grieta pasado el primer tramo, con el borde de la losa, con una casilla o con un brasero (las medidas,
        /// arriba). Si roza antes de acabar, prueba a nacer en un vértice vecino (<see cref="MejorBase"/>). La que queda más
        /// corta que <see cref="LargoMinimoRama"/>, o que apenas asoma de la madre (<see cref="AsomaRama"/>), no se hace; las
        /// demás acaban en punta en el corte.
        /// </summary>
        private static void RecortarRamas(List<LineaGrieta> lineas)
        {
            var hechas = new List<RamaGrieta>();
            var casillas = new List<Vector2>(CentrosDeCasillas());
            foreach (LineaGrieta linea in lineas)
            {
                var quedan = new List<RamaGrieta>();
                foreach (RamaGrieta rama in linea.Ramas)
                {
                    float libre = MejorBase(rama, linea, lineas, hechas, casillas);
                    if (libre < Mathf.Max(LargoMinimoRama, rama.Salida + AsomaRama)) continue;
                    Cortar(rama, libre);
                    quedan.Add(rama);
                    hechas.Add(rama);
                }
                linea.Ramas.Clear();
                linea.Ramas.AddRange(quedan);
            }
        }

        /// <summary>
        /// Deja la rama trazada desde su vértice o, si desde ahí roza algo antes de acabar, desde un vértice vecino (ver
        /// <see cref="VerticesParaRama"/>): el primero desde el que corre entera o, si ninguno, el desde el que más corre.
        /// Devuelve lo que corre sin rozar nada.
        /// </summary>
        private static float MejorBase(RamaGrieta rama, LineaGrieta linea, List<LineaGrieta> lineas, List<RamaGrieta> hechas, List<Vector2> casillas)
        {
            int mejor = rama.Nace;
            float mejorLibre = -1f;
            foreach (int nace in VerticesParaRama(rama.Nace, linea.Puntos.Count))
            {
                TrazarRama(linea, rama, nace);
                float libre = LargoLibre(rama, linea, lineas, hechas, casillas);
                if (libre >= LargoDe(rama.Puntos) - 1e-3f)
                {
                    rama.Nace = nace;
                    return libre;
                }
                if (libre > mejorLibre) { mejorLibre = libre; mejor = nace; }
            }
            TrazarRama(linea, rama, mejor);
            rama.Nace = mejor;
            return mejorLibre;
        }

        /// <summary>
        /// El vértice de la grieta en que nace la rama y los vecinos, de cerca a lejos (primero hacia el origen de la grieta,
        /// lejos del borde), sin los extremos: la rama nace entre dos tramos de su madre.
        /// </summary>
        private static IEnumerable<int> VerticesParaRama(int nace, int puntos)
        {
            int[] pasos = { 0, -1, 1, -2, 2 };
            foreach (int paso in pasos)
            {
                int i = nace + paso;
                if (i >= 1 && i <= puntos - 2) yield return i;
            }
        }

        private static float LargoDe(List<Vector2> polilinea)
        {
            float largo = 0f;
            for (int i = 1; i < polilinea.Count; i++) largo += (polilinea[i] - polilinea[i - 1]).magnitude;
            return largo;
        }

        /// <summary>Lo que la rama corre desde su base sin rozar nada: todo su largo si no roza, cero si roza ya en la base.</summary>
        private static float LargoLibre(RamaGrieta rama, LineaGrieta madre, List<LineaGrieta> lineas, List<RamaGrieta> hechas, List<Vector2> casillas)
        {
            float recorrido = 0f, libre = 0f;
            for (int i = 0; i < rama.Puntos.Count - 1; i++)
            {
                Vector2 a = rama.Puntos[i], b = rama.Puntos[i + 1];
                float tramo = (b - a).magnitude;
                int pasos = Mathf.Max(1, Mathf.CeilToInt(tramo / PasoRama));
                for (int j = i == 0 ? 0 : 1; j <= pasos; j++)
                {
                    float s = recorrido + tramo * j / pasos;
                    if (!RamaLibre(rama, Vector2.Lerp(a, b, j / (float)pasos), s, madre, lineas, hechas, casillas)) return libre;
                    libre = s;
                }
                recorrido += tramo;
            }
            return libre;
        }

        /// <summary>El punto de una rama, a <paramref name="s"/> de su base, no roza nada de lo que mira <see cref="RecortarRamas"/>.</summary>
        private static bool RamaLibre(RamaGrieta rama, Vector2 p, float s, LineaGrieta madre, List<LineaGrieta> lineas, List<RamaGrieta> hechas, List<Vector2> casillas)
        {
            if (DistanciaAlBordeDeLaLosa(p) < MargenBorde) return false;
            foreach (Vector2 brasero in Braseros) if ((p - brasero).sqrMagnitude < RadioBrasero * RadioBrasero) return false;
            foreach (Vector2 c in casillas)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(p.x - c.x) - MedioTamanoCasilla.x), dz = Mathf.Max(0f, Mathf.Abs(p.y - c.y) - MedioTamanoCasilla.y);
                if (dx * dx + dz * dz < MargenCasilla * MargenCasilla) return false;
            }
            float propio = rama.Anchos[0].x;
            foreach (LineaGrieta otra in lineas)
            {
                if (otra != madre)
                {
                    if (DistanciaAPolilinea(p, otra.Puntos, otra.Anchos, out float suyo) < Mathf.Max(MargenRama, suyo + propio + HuecoEntreHendiduras)) return false;
                }
                // Con la madre cuenta solo su labio del lado de la rama: el otro se abre hacia el trozo de enfrente.
                else if (s >= rama.Salida - 1e-4f && DistanciaAPolilinea(p, otra.Puntos, otra.Anchos, out float labio, rama.Lado) < labio + propio + HuecoConLaMadre)
                    return false;
            }
            foreach (RamaGrieta otra in hechas)
                if (DistanciaAPolilinea(p, otra.Puntos, otra.Anchos, out float suyo) < Mathf.Max(MargenRama, suyo + propio + HuecoEntreHendiduras)) return false;
            return true;
        }

        /// <summary>
        /// Deja la rama en sus primeros <paramref name="largo"/>: la punta en el corte (sin un último tramo diminuto) y el
        /// ancho bajando de la base a cero en ella; el avance se corta con ella.
        /// </summary>
        private static void Cortar(RamaGrieta rama, float largo)
        {
            var puntos = new List<Vector2> { rama.Puntos[0] };
            var us = new List<float> { rama.U[0] };
            float recorrido = 0f;
            for (int i = 1; i < rama.Puntos.Count; i++)
            {
                float tramo = (rama.Puntos[i] - rama.Puntos[i - 1]).magnitude;
                if (recorrido + tramo < largo - 1e-4f)
                {
                    puntos.Add(rama.Puntos[i]);
                    us.Add(rama.U[i]);
                    recorrido += tramo;
                    continue;
                }
                float t = Mathf.Clamp01((largo - recorrido) / tramo);
                puntos.Add(Vector2.Lerp(rama.Puntos[i - 1], rama.Puntos[i], t));
                us.Add(Mathf.Lerp(rama.U[i - 1], rama.U[i], t));
                break;
            }
            // Un último tramo muy corto haría una punta mal formada: la punta se queda con el corte y pierde ese vértice.
            int n = puntos.Count;
            if (n > 2 && (puntos[n - 1] - puntos[n - 2]).magnitude < 0.06f)
            {
                puntos.RemoveAt(n - 2);
                us.RemoveAt(n - 2);
            }

            float nace = rama.Anchos[0].x, total = 0f;
            for (int i = 1; i < puntos.Count; i++) total += (puntos[i] - puntos[i - 1]).magnitude;
            rama.Puntos.Clear();
            rama.Anchos.Clear();
            rama.U.Clear();
            float s = 0f;
            for (int i = 0; i < puntos.Count; i++)
            {
                if (i > 0) s += (puntos[i] - puntos[i - 1]).magnitude;
                float ancho = i == puntos.Count - 1 ? 0f : nace * Mathf.Clamp01(1f - s / total);
                rama.Puntos.Add(puntos[i]);
                rama.Anchos.Add(new Vector2(ancho, ancho));
                rama.U.Add(us[i]);
            }
            rama.U1 = us[us.Count - 1];
        }

        /// <summary>Distancia de un punto (dentro de la losa) a su borde, el polígono de 16 lados de apotema <see cref="Arte.Losa.Radio"/>.</summary>
        internal static float DistanciaAlBordeDeLaLosa(Vector2 p)
        {
            float d = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                d = Mathf.Min(d, Arte.Losa.Radio - (p.x * Mathf.Cos(a) + p.y * Mathf.Sin(a)));
            }
            return d;
        }

        /// <summary>
        /// Distancia de un punto a una polilínea y el medio ancho de su hendidura en el punto más cercano: el del labio
        /// izquierdo (<paramref name="lado"/> 1) o el derecho (-1), o el mayor de los dos (0).
        /// </summary>
        internal static float DistanciaAPolilinea(Vector2 p, List<Vector2> polilinea, List<Vector2> anchos, out float ancho, float lado = 0f)
        {
            float d = float.MaxValue;
            ancho = 0f;
            for (int i = 0; i < polilinea.Count - 1; i++)
            {
                Vector2 a = polilinea[i], ab = polilinea[i + 1] - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                float aqui = (a + ab * t - p).magnitude;
                if (aqui >= d) continue;
                d = aqui;
                Vector2 w = Vector2.Lerp(anchos[i], anchos[i + 1], t);
                ancho = lado > 0f ? w.x : lado < 0f ? w.y : Mathf.Max(w.x, w.y);
            }
            return d;
        }

        // El anillo de fuego del derrumbe: cuántas llamas caben alrededor (se quitan las del hueco de delante), a qué radio
        // (sobre la losa, dentro del borde) y su ancho y alto (más chicas que las de los braseros, 1,8 × 1,1).
        private const int LlamasDelAnillo = 16;
        private const float RadioFuego = 5.35f;
        private static readonly Vector2 TamLlamaAnillo = new Vector2(1.5f, 1.1f);
        /// <summary>Grados (desde +X hacia +Z) sin llamas: delante, donde taparían la mano y la sección de abajo.</summary>
        private static readonly Vector2 HuecoDelante = new Vector2(240f, 300f);

        /// <summary>Rehace sólo las mallas de las grietas desde el código, conservando sus GUID (Isla.prefab las sigue usando).</summary>
        public static void RehacerMallasDeGrietas()
        {
            _forzar = true;
            try
            {
                Mallas.Clear();
                CrearMallasIsla();
                AssetDatabase.SaveAssets();
            }
            finally
            {
                _forzar = false;
            }
        }

        private static void CrearMallasIsla()
        {
            List<LineaGrieta> lineas = LineasIsla();
            // Cada vértice de la cinta lleva en UV2.x el trozo de la isla sobre el que queda: IslaRota la mueve con él.
            IslaRotaGeometria.MapaCeldas celdas = IslaRotaGeometria.Particion();
            foreach (LineaGrieta linea in lineas)
                GuardarMalla("Vfx_Grieta_Isla_" + linea.Indice, () => MallaGrieta(linea, celdas));
        }

        private static void CrearMaterialesIsla()
        {
            // Un surco en la piedra, no un rayo: borde de tinta ancho, carmesí hondo y apenas un hilo de brasa naranja.
            Mat("MV_Grieta", "Descenso/VFX/Grieta", m =>
            {
                m.SetColor("_ColorTinta", Hex("120305"));
                m.SetColor("_ColorCarmesi", Hdr("A80C1E", 1.15f));
                m.SetColor("_ColorBrasa", Hdr("FF7A30", 1.8f));
                m.SetFloat("_AnchoTinta", 0.4f);
                m.SetFloat("_AnchoBrasa", 0.22f);
                m.SetFloat("_Avance", 1f);
                m.SetFloat("_Apertura", 1f);
                m.SetFloat("_Latido", 0.3f);
                m.SetFloat("_Velocidad", 1.4f);
                m.SetFloat("_Ondas", 7f);
            });
            // La luz carmesí que sube por las grietas, tumbada en la losa alrededor de cada una.
            Mat("MV_Resplandor_Grieta", "Descenso/VFX/Resplandor", m =>
            {
                m.SetColor("_Color", new Color(1f, 0.12f, 0.14f, 0.6f));
                m.SetFloat("_Intensidad", 0.85f);
                m.SetFloat("_Caida", 2.4f);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            });
            // Los trozos de la isla que caen: la piedra verde del muro de la isla, en tres tonos y con tinta.
            Solido("MV_Isla_Trozo", "86B693", "4F7F67", "29493B", Hdr("C8FFF0", 1f), 0.28f, Color.black, 0.012f, "08160F", true);
        }

        /// <summary>
        /// Vol_Isla_Desprendimiento: un trozo del borde de la isla se suelta donde llega una grieta y cae al abismo con
        /// sus guijarros y una nube de polvo. +X apunta hacia fuera de la isla; las piezas caen en el mundo (no flotan).
        /// </summary>
        private static void CrearDesprendimiento()
        {
            Efecto("Vol_Isla_Desprendimiento", r =>
            {
                // Un bloque grande del borde que se suelta despacio, girando, y los trozos que lo acompañan.
                new CapaV(r, "Bloque", M("MV_Isla_Trozo"), 21, Flujo.Malla).Malla(Malla("Vfx_Roca_Grande")).Tiempo(0.3f).Rafaga(1)
                    .Vida(3.2f, 3.2f).Tam(0.85f, 1.05f).En(0.25f, -0.2f, 0f)
                    .Velocidad(new Vector3(0.45f, 0.1f, -0.05f), new Vector3(0.6f, 0.25f, 0.05f)).Gravedad(0.75f).Giro3D()
                    .RotaEjes(-45f, 45f).Mundo().EncogeAlFinal(0.85f);
                new CapaV(r, "Trozos", M("MV_Isla_Trozo"), 20, Flujo.Malla).Malla(Guijarros).Tiempo(0.5f).Rafaga(4, 0f, 2, 0.18f)
                    .Vida(2.6f, 3.4f).Tam(0.32f, 0.72f).Caja(0.3f, 0.1f, 1.1f).En(0.08f, -0.08f, 0f)
                    .Velocidad(new Vector3(0.35f, 0.05f, -0.3f), new Vector3(1.3f, 0.8f, 0.3f)).Gravedad(1f).Giro3D()
                    .RotaEjes(-160f, 160f).Mundo().EncogeAlFinal(0.8f);
                new CapaV(r, "Guijarros", M("MV_Isla_Trozo"), 19, Flujo.Malla).Malla(Guijarros).Tiempo(0.6f).Rafaga(6, 0.05f, 2, 0.2f)
                    .Vida(1.6f, 2.4f).Tam(0.06f, 0.14f).Caja(0.2f, 0.05f, 1f).En(0.05f, 0f, 0f)
                    .Velocidad(new Vector3(0.2f, 0.4f, -0.6f), new Vector3(1.2f, 1.5f, 0.6f)).Gravedad(1.2f).Giro3D()
                    .RotaEjes(-420f, 420f).Mundo().EncogeAlFinal(0.75f);
                new CapaV(r, "Polvo", M("MV_Humo_Polvo"), 11, Flujo.Volumen).Tiempo(0.4f).Rafaga(9).Vida(1f, 1.7f).Tam(0.45f, 0.85f)
                    .Caja(0.3f, 0.12f, 1.1f).En(0.1f, 0f, 0f).Velocidad(new Vector3(0.1f, -0.45f, -0.2f), new Vector3(0.55f, 0.15f, 0.2f))
                    .Freno(1.5f).Giro(0f, 360f).Crece(0f, 0.45f, 0.4f, 1f, 1f, 1.35f).Erosion(0.35f).Mundo();
                new CapaV(r, "Chispas", M("MV_Cel_Chispas"), 40, Flujo.Cel).Tiempo(0.3f).Rafaga(10).Vida(0.25f, 0.5f).Tam(0.08f, 0.14f)
                    .Caja(0.1f, 0.05f, 0.8f).Rapidez(1f, 2.5f).Velocidad(new Vector3(0.2f, 0.6f, 0f), new Vector3(0.6f, 1.2f, 0f))
                    .Celdas(Celda.Chispa).Estirado(2.4f).Tinte(CremaRoja, RojoClaro).Freno(2f).Gravedad(0.4f).Erosion(0.3f).Mundo();
            }, true, 0f, 0f);
        }

        // ================================================================== mallas de las grietas
        /// <summary>
        /// Una grieta: cinta en zigzag, estrecha junto a su origen y ancha donde rompe el borde, con sus ramas finas y
        /// puntiagudas. Todas van tumbadas en el fondo de la hendidura que abre IslaRota (se ven por la abertura, con su
        /// mismo ancho: el shader las abre igual que se separan los labios), la principal acaba antes de la cara del muro y
        /// cada rama un pelo por debajo de ella. UV.x recorre la grieta (la rama sigue la cuenta de la madre desde donde
        /// nace), UV.y cruza de un borde a otro (-1..1), UV2.x es el trozo de la isla de cada vértice y UV2.y vale 1 en las
        /// ramas. En coordenadas de la isla.
        ///
        /// La principal se parte donde sale la rotura del bloque del borde: hasta ahí cada lado va con su trozo; de ahí al
        /// borde la cinta entera va con el bloque, que cae y desaparece con ella (si un lado se quedara, la cinta colgaría
        /// estirada en la muesca).
        /// </summary>
        internal static Mesh MallaGrieta(LineaGrieta linea, IslaRotaGeometria.MapaCeldas mapa)
        {
            Func<Vector2, int> celdaEn = mapa.CeldaEn;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            var celdas = new List<Vector2>();

            var puntos = new List<Vector2>(linea.Puntos);
            var anchos = new List<Vector2>(linea.Anchos);
            var us = new List<float>(linea.U);
            var orden = new List<float>(puntos.Count);
            for (int i = 0; i < puntos.Count; i++) orden.Add(i);
            int corte = MeterPunto(puntos, anchos, us, orden, mapa.Roturas[linea.Indice]);
            int ultimo = puntos.Count - 1;
            puntos[ultimo] = AntesDelMuro(puntos[ultimo - 1], puntos[ultimo]);
            float fondo = FondoGrieta - (linea.Padre >= 0 ? BajadaHija : 0f);
            var alturas = new List<float>(puntos.Count);
            var normales = new List<Vector2>(puntos.Count);
            for (int i = 0; i < puntos.Count; i++)
            {
                alturas.Add(fondo + orden[i] * SubidaPorTramo);
                normales.Add(NormalEn(puntos, i));
            }

            // Hasta la rotura: el trozo de cada lado, un poco hacia dentro de la cinta (en su origen y en la rotura, hacia el medio).
            int hasta = corte + 1;
            Cinta(puntos.GetRange(0, hasta), anchos.GetRange(0, hasta), us.GetRange(0, hasta), alturas.GetRange(0, hasta), normales.GetRange(0, hasta), v, n, uv, tri);
            for (int i = 0; i < hasta; i++)
            {
                Vector2 normal = normales[i];
                Vector2 tangente = new Vector2(normal.y, -normal.x);
                Vector2 centro = puntos[i] + tangente * (i == 0 ? 0.05f : i == corte ? -0.05f : 0f);
                celdas.Add(new Vector2(CeldaDe(celdaEn, centro + normal * Mathf.Max(0.5f * anchos[i].x, 0.01f)), 0f));
                celdas.Add(new Vector2(CeldaDe(celdaEn, centro - normal * Mathf.Max(0.5f * anchos[i].y, 0.01f)), 0f));
            }
            // De la rotura al borde: con el bloque.
            int resto = puntos.Count - corte;
            Cinta(puntos.GetRange(corte, resto), anchos.GetRange(corte, resto), us.GetRange(corte, resto), alturas.GetRange(corte, resto), normales.GetRange(corte, resto), v, n, uv, tri);
            for (int i = 0; i < resto; i++)
            {
                celdas.Add(new Vector2(IslaRotaGeometria.PrimerBloque + linea.Indice, 0f));
                celdas.Add(new Vector2(IslaRotaGeometria.PrimerBloque + linea.Indice, 0f));
            }

            // Las ramas, en el fondo de su hendidura: van enteras con el trozo en que están (las dos orillas de una rama son
            // del mismo trozo).
            foreach (RamaGrieta rama in linea.Ramas)
            {
                var alturasRama = new List<float>(rama.Puntos.Count);
                var normalesRama = new List<Vector2>(rama.Puntos.Count);
                for (int i = 0; i < rama.Puntos.Count; i++)
                {
                    alturasRama.Add(fondo - BajadaRama + i * SubidaPorTramo);
                    normalesRama.Add(NormalEn(rama.Puntos, i));
                }
                Cinta(rama.Puntos, rama.Anchos, rama.U, alturasRama, normalesRama, v, n, uv, tri);
                int medio = rama.Puntos.Count / 2;
                int celda = CeldaDe(celdaEn, rama.Puntos[medio] + normalesRama[medio] * 0.05f);
                for (int i = 0; i < rama.Puntos.Count; i++)
                {
                    celdas.Add(new Vector2(celda, 1f));
                    celdas.Add(new Vector2(celda, 1f));
                }
            }

            var mesh = new Mesh { name = "Grieta" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, celdas);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int CeldaDe(Func<Vector2, int> celdaEn, Vector2 p) => Mathf.Max(0, celdaEn(p));

        /// <summary>
        /// Mete en la polilínea el punto p (que está sobre ella) con su ancho, su avance y su orden interpolados, como lo mete
        /// IslaRotaGeometria en la suya; si ya hay un vértice ahí, da ese.
        /// </summary>
        private static int MeterPunto(List<Vector2> puntos, List<Vector2> anchos, List<float> us, List<float> orden, Vector2 p)
        {
            int mejor = 0;
            float distancia = float.MaxValue, mejorT = 0f;
            for (int i = 0; i < puntos.Count - 1; i++)
            {
                Vector2 a = puntos[i], ab = puntos[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                float d = (a + ab * t - p).sqrMagnitude;
                if (d < distancia) { distancia = d; mejor = i; mejorT = t; }
            }
            if ((puntos[mejor] - p).sqrMagnitude < 1e-8f) return mejor;
            if ((puntos[mejor + 1] - p).sqrMagnitude < 1e-8f) return mejor + 1;
            puntos.Insert(mejor + 1, p);
            anchos.Insert(mejor + 1, Vector2.Lerp(anchos[mejor], anchos[mejor + 1], mejorT));
            us.Insert(mejor + 1, Mathf.Lerp(us[mejor], us[mejor + 1], mejorT));
            orden.Insert(mejor + 1, Mathf.Lerp(orden[mejor], orden[mejor + 1], mejorT));
            return mejor + 1;
        }

        /// <summary>El último punto de la cinta del fondo, recortado para que acabe antes de la cara del muro.</summary>
        private static Vector2 AntesDelMuro(Vector2 previo, Vector2 punta)
        {
            Vector2 ab = punta - previo;
            float t = 1f;
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                var normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float avance = Vector2.Dot(ab, normal);
                if (avance <= 1e-6f) continue;
                t = Mathf.Min(t, (ApotemaFinCinta - Vector2.Dot(previo, normal)) / avance);
            }
            return previo + ab * Mathf.Clamp01(t);
        }

        /// <summary>
        /// Cinta plana a lo largo de una polilínea en XZ, con medio ancho por lado (izquierdo, derecho), avance, altura y
        /// normal dados en cada punto (así una cinta se parte sin que se note).
        /// </summary>
        private static void Cinta(List<Vector2> puntos, List<Vector2> anchos, List<float> us, List<float> alturas, List<Vector2> normales,
                                  List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri)
        {
            int base0 = v.Count;
            for (int i = 0; i < puntos.Count; i++)
            {
                Vector2 izquierda = puntos[i] + normales[i] * anchos[i].x;
                Vector2 derecha = puntos[i] - normales[i] * anchos[i].y;
                v.Add(new Vector3(izquierda.x, alturas[i], izquierda.y));
                v.Add(new Vector3(derecha.x, alturas[i], derecha.y));
                n.Add(Vector3.up);
                n.Add(Vector3.up);
                uv.Add(new Vector2(us[i], 1f));
                uv.Add(new Vector2(us[i], -1f));
            }
            for (int i = 0; i < puntos.Count - 1; i++)
            {
                int a = base0 + i * 2, b = a + 1, c = a + 2, d = a + 3;
                // Cara hacia arriba (el shader no recorta caras, pero la normal debe mirar a la cámara).
                tri.Add(a); tri.Add(c); tri.Add(b);
                tri.Add(b); tri.Add(c); tri.Add(d);
            }
        }

        /// <summary>Las partículas de la capa nacen sobre la malla de la grieta.</summary>
        private static void DesdeLaGrieta(CapaV capa, Renderer grieta)
        {
            ParticleSystem.ShapeModule forma = capa.Ps.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.MeshRenderer;
            forma.meshRenderer = (MeshRenderer)grieta;
            forma.meshShapeType = ParticleSystemMeshShapeType.Triangle;
        }

        // ================================================================== instalación en la isla
        /// <summary>
        /// Instala en Isla.prefab el grupo "Grietas" (apagado: lo enciende la segunda fase), con cada grieta, su luz, sus
        /// brasas y el punto del borde donde se desprende el trozo, y la <see cref="EscaladaJuez"/> de la raíz con la etapa
        /// "Veredicto final" (incluidos los braseros cian que pasan a carmesí). Si ya están, no toca nada.
        /// </summary>
        public static bool InstalarEscaladaEnIsla(bool rehacer = false)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RutaIsla) == null)
            {
                Debug.LogWarning("[VfxVolumenBuilder] Falta " + RutaIsla + ": genera el entorno primero.");
                return false;
            }
            GameObject raiz = PrefabUtility.LoadPrefabContents(RutaIsla);
            try
            {
                if (!rehacer && raiz.transform.Find("Grietas") != null && raiz.GetComponent<EscaladaJuez>() != null) return false;
                Transform viejo = raiz.transform.Find("Grietas");
                if (viejo != null) Object.DestroyImmediate(viejo.gameObject);

                var grupo = new GameObject("Grietas").transform;
                grupo.SetParent(raiz.transform, false);
                var grietas = new List<Renderer>();
                var luces = new List<Renderer>();
                var bordes = new List<Transform>();
                ConstruirGrietas(grupo, GrietasIsla, 0, grietas, luces, bordes);
                grupo.gameObject.SetActive(false);

                var llamas = new List<Renderer>();
                var halos = new List<Renderer>();
                for (int i = 0; i < 4; i++)
                {
                    Transform brasero = raiz.transform.Find("Brasero_" + i);
                    if (brasero == null) continue;
                    Transform llama = brasero.Find("Llama");
                    Transform halo = brasero.Find("Halo");
                    if (llama != null && llama.GetComponent<Renderer>() != null) llamas.Add(llama.GetComponent<Renderer>());
                    if (halo != null && halo.GetComponent<Renderer>() != null) halos.Add(halo.GetComponent<Renderer>());
                }

                EscaladaJuez escalada = raiz.GetComponent<EscaladaJuez>();
                if (escalada == null) escalada = raiz.AddComponent<EscaladaJuez>();
                var etapa = new EscaladaJuez.Etapa
                {
                    nombre = "Veredicto final: se parte la isla",
                    disparo = DisparoEtapa.FaseDelJuez,
                    fase = 0,
                    encender = new[] { grupo.gameObject },
                    grietas = grietas.ToArray(),
                    resplandores = luces.ToArray(),
                    desprendimiento = Cargar<VfxCel>("Vol_Isla_Desprendimiento"),
                    bordes = bordes.ToArray(),
                    llamas = llamas.ToArray(),
                    llamaNueva = AssetDatabase.LoadAssetAtPath<Material>(RutaLlamaCarmesi),
                    halos = halos.ToArray(),
                    haloNuevo = AssetDatabase.LoadAssetAtPath<Material>(RutaHaloCarmesi)
                };
                // Rehacer esta etapa conserva las que vienen después (el derrumbe del 25 %).
                var etapas = new List<EscaladaJuez.Etapa>(escalada.etapas ?? new EscaladaJuez.Etapa[0]);
                if (etapas.Count == 0) etapas.Add(etapa);
                else etapas[0] = etapa;
                escalada.etapas = etapas.ToArray();
                PrefabUtility.SaveAsPrefabAsset(raiz, RutaIsla);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(raiz);
            }
        }

        /// <summary>
        /// Cada grieta con su luz carmesí tumbada encima, sus brasas, su gravilla y el punto del borde donde se desprende un
        /// trozo. <paramref name="primerIndice"/> numera los objetos y las mallas (Vfx_Grieta_Isla_N).
        /// </summary>
        private static void ConstruirGrietas(Transform grupo, GrietaIsla[] definiciones, int primerIndice, List<Renderer> grietas, List<Renderer> luces, List<Transform> bordes)
        {
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            for (int j = 0; j < definiciones.Length; j++)
            {
                int i = primerIndice + j;
                GrietaIsla g = definiciones[j];
                GameObject grieta = Pieza(grupo, "Grieta_" + i, Malla("Vfx_Grieta_Isla_" + i), M("MV_Grieta"), 1f);
                Renderer renderer = grieta.GetComponent<Renderer>();
                grietas.Add(renderer);

                // La luz de abajo: un resplandor alargado tumbado sobre la grieta.
                Vector2 medio = (g.Desde + g.Hasta) * 0.5f;
                Vector2 eje = g.Hasta - g.Desde;
                GameObject luz = Pieza(grupo, "Luz_" + i, quad, M("MV_Resplandor_Grieta"), 1f, new Vector3(medio.x, AlturaLuz, medio.y));
                luz.transform.localRotation = Quaternion.Euler(90f, -Mathf.Atan2(eje.y, eje.x) * Mathf.Rad2Deg, 0f);
                luz.transform.localScale = new Vector3(eje.magnitude * 1.15f, g.Ancho * GrosorGrietas * 9f, 1f);
                luces.Add(luz.GetComponent<Renderer>());

                // Brasas que suben de la grieta abierta.
                var brasas = new CapaV(grieta.transform, "Brasas", M("MV_Cel_Chispas"), 30, Flujo.Cel).Bucle().PorSegundo(5f).Vida(1.1f, 1.9f)
                    .Tam(0.05f, 0.1f).Celdas(Celda.Brasa).Tinte(RojoClaro, CremaRoja)
                    .Velocidad(new Vector3(-0.06f, 0.3f, -0.06f), new Vector3(0.06f, 0.75f, 0.06f)).Ruido(0.25f).Erosion(0.5f).Mundo();
                DesdeLaGrieta(brasas, renderer);

                // Gravilla de la losa rota que queda sobre la grieta a medida que se abre, y se queda (flota con la isla:
                // espacio local). Pequeña: es grano, no rocas que tapen las cartas. Sin curva de tamaño: vive toda la
                // pelea y una clave de entrada tan corta haría que la curva suavizada se disparara con los minutos.
                float abre = j * 0.16f;
                var escombros = new CapaV(grieta.transform, "Escombros", M("MV_Isla_Trozo"), 19, Flujo.Malla).Malla(Guijarros)
                    .Tiempo(1f, false, abre + 0.25f).Rafaga(4, 0f, 3, 0.3f).Vida(9999f, 9999f).Tam(0.025f, 0.06f).Giro3D();
                DesdeLaGrieta(escombros, renderer);

                // Donde la grieta rompe el borde se desprende un trozo (+X hacia fuera).
                Vector2 fuera = g.Hasta.normalized;
                var borde = new GameObject("Borde_" + i).transform;
                borde.SetParent(grupo, false);
                borde.localPosition = new Vector3(fuera.x * RadioBorde, -0.04f, fuera.y * RadioBorde);
                borde.localRotation = VfxCel.RotacionMundo(new Vector3(fuera.x, 0f, fuera.y), null);
                bordes.Add(borde);
            }
        }

        /// <summary>
        /// Instala en Isla.prefab la segunda etapa: al 25 % de vida del Juez la isla se desmorona (cinco grietas más hasta otros
        /// puntos del borde, con sus trozos que caen) y brota un anillo de fuego carmesí por el borde, con la misma llama de
        /// papel de los braseros, salvo delante (donde la mano y el tablero quedarían tapados). Los seis braseros dan una
        /// llamarada. Si el grupo "Derrumbe" ya existe, no toca nada.
        /// </summary>
        public static bool InstalarDerrumbeEnIsla()
        {
            GameObject raiz = PrefabUtility.LoadPrefabContents(RutaIsla);
            try
            {
                EscaladaJuez escalada = raiz.GetComponent<EscaladaJuez>();
                if (escalada == null || raiz.transform.Find("Derrumbe") != null) return false;
                Transform llamaJuez = raiz.transform.Find("Brasero_Juez_Izq/Llama");
                if (llamaJuez == null) throw new System.InvalidOperationException("Isla.prefab no tiene Brasero_Juez_Izq/Llama");

                var grupo = new GameObject("Derrumbe").transform;
                grupo.SetParent(raiz.transform, false);
                var grietas = new List<Renderer>();
                var luces = new List<Renderer>();
                var bordes = new List<Transform>();
                ConstruirGrietas(grupo, GrietasDerrumbe, GrietasIsla.Length, grietas, luces, bordes);

                // El anillo de fuego: llamas de pie sobre el borde, cada una con su semilla (la llama de papel la toma de su
                // posición), más chicas que las de los braseros y alternando tamaño para que no parezca una valla.
                var fuego = new GameObject("Fuego").transform;
                fuego.SetParent(grupo, false);
                var brotan = new List<Transform>();
                for (int k = 0; k < LlamasDelAnillo; k++)
                {
                    float grados = (k + 0.5f) * 360f / LlamasDelAnillo;
                    if (grados > HuecoDelante.x && grados < HuecoDelante.y) continue;
                    float a = grados * Mathf.Deg2Rad;
                    GameObject llama = Object.Instantiate(llamaJuez.gameObject, fuego, false);
                    llama.name = "Llama_" + k;
                    llama.transform.localPosition = new Vector3(Mathf.Cos(a) * RadioFuego, 0f, Mathf.Sin(a) * RadioFuego);
                    float tam = (k % 2 == 0) ? 1f : 0.78f;
                    llama.transform.localScale = new Vector3(TamLlamaAnillo.x * tam, TamLlamaAnillo.y * tam, 1f);
                    brotan.Add(llama.transform);
                }
                // Brasas que suben de todo el anillo.
                var brasas = new CapaV(fuego, "Brasas_Anillo", M("MV_Cel_Chispas"), 30, Flujo.Cel).Bucle().PorSegundo(14f).Vida(1.4f, 2.4f)
                    .Tam(0.06f, 0.12f).CirculoPlano(RadioFuego, 0.08f).Celdas(Celda.Brasa).Tinte(RojoClaro, CremaRoja)
                    .Velocidad(new Vector3(-0.1f, 0.5f, -0.1f), new Vector3(0.1f, 1.1f, 0.1f)).Ruido(0.3f).Erosion(0.5f).Mundo();
                brotan.Add(brasas.Go.transform);
                grupo.gameObject.SetActive(false);

                var llamas = new List<Renderer>();
                foreach (string brasero in new[] { "Brasero_0", "Brasero_1", "Brasero_2", "Brasero_3", "Brasero_Juez_Izq", "Brasero_Juez_Der" })
                {
                    Transform llama = raiz.transform.Find(brasero + "/Llama");
                    if (llama != null && llama.GetComponent<Renderer>() != null) llamas.Add(llama.GetComponent<Renderer>());
                }

                var etapas = new List<EscaladaJuez.Etapa>(escalada.etapas ?? new EscaladaJuez.Etapa[0])
                {
                    new EscaladaJuez.Etapa
                    {
                        nombre = "25 % de vida: la isla se desmorona y arde",
                        disparo = DisparoEtapa.VidaDelJuez,
                        vida = 0.25f,
                        encender = new[] { grupo.gameObject },
                        grietas = grietas.ToArray(),
                        resplandores = luces.ToArray(),
                        escalonado = 0.2f,
                        desprendimiento = Cargar<VfxCel>("Vol_Isla_Desprendimiento"),
                        bordes = bordes.ToArray(),
                        llamas = llamas.ToArray(),
                        llamarada = 1.7f,
                        duracionLlamarada = 0.9f,
                        brotan = brotan.ToArray(),
                        duracionBrote = 0.55f,
                        escalonadoBrote = 0.09f
                    }
                };
                escalada.etapas = etapas.ToArray();
                PrefabUtility.SaveAsPrefabAsset(raiz, RutaIsla);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(raiz);
            }
        }
    }
}
