using System;
using System.Collections.Generic;
using DescensoCartas3D.Entorno;
using UnityEngine;
using UnityEngine.Rendering;
using Linea = DescensoCartas3D.EditorTools.VfxVolumenBuilder.LineaGrieta;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// La isla partida en trozos 3D (DAI-31), en coordenadas de la isla (X y Z en el suelo, Y arriba).
    ///
    /// Las diez grietas de <see cref="VfxVolumenBuilder.LineasIsla"/> (las mismas líneas que dibujan las cintas), la costura
    /// bajo la carta del Juez que une las tres de atrás y una línea de rotura por cada bloque del borde parten el suelo en
    /// celdas: la quieta (con las casillas, el Juez y la mano), cinco trozos libres que ceden y diez bloques del borde. Las
    /// ramas finas de cada grieta son líneas ciegas dentro de una celda: una rendija que se abre con su madre. Cada
    /// capa del cuerpo de la isla (la losa, el muro en sus tres alturas, la repisa y los contrafuertes, con las medidas de
    /// <c>Losa_Plano</c> e <c>Isla_Cuerpo</c>) se recorta por esas líneas, y las caras de cada celda salen de recorrer el
    /// grafo plano que queda.
    ///
    /// Cada vértice en el labio de una grieta guarda cuánto se mueve cuando su hendidura se abre del todo: UV2 lleva la grieta
    /// y su avance u (hasta dos grietas) y UV3 el desplazamiento en X/Z de cada una; UV4.x es su celda. <see cref="IslaRota"/>
    /// lo aplica: el labio se aparta de la línea lo mismo que el shader de la grieta abre su cinta. Donde el labio se
    /// encuentra con otra línea (el borde, la costura, la rotura de un bloque, otra grieta) el vértice se desliza por ella.
    ///
    /// La losa se triangula abierta, con puntos interiores para que ningún triángulo fino toque un labio, y se guarda
    /// cerrada: cerrada, la isla es la de siempre.
    /// </summary>
    internal static class IslaRotaGeometria
    {
        internal const float AlturaLosa = IslaRota.AlturaLosa;
        private const float TopeMuro = -0.035f;
        private const float BaseT = -0.8f, BaseL = -1.0f, BaseB = -1.3f;
        private const float TopeContrafuerte = -0.12f, BaseContrafuerte = -1.12f;
        private const float RadioDominio = 6.4f, RadioLejos = 7.2f;
        /// <summary>Cuánto entra cada bloque del borde a lo largo de su grieta.</summary>
        private const float FondoBloque = 0.62f;
        private const float AlturaCentroBloque = -0.6f;
        private static float ApotemaLosa => Arte.Losa.Radio;
        private static float ApotemaT => Arte.Losa.Radio - 0.06f;
        private static float ApotemaL => ApotemaT * 1.035f;
        private static float ApotemaB => ApotemaT * 0.975f;

        // Celdas.
        internal const int Quieta = 0, DetrasIzquierda = 1, DetrasDerecha = 2, TrozoDeAtras = 3, EsquinaIzquierda = 4, EsquinaDerecha = 5, PrimerBloque = 6;
        internal const int NumGrietas = 10;
        internal const int NumCeldas = PrimerBloque + NumGrietas;
        private static readonly string[] NombreCelda = { "Quieta", "Detrás izquierda", "Detrás derecha", "Trozo de atrás", "Esquina izquierda", "Esquina derecha" };
        /// <summary>Un punto dentro de cada celda libre (y de la quieta), lejos de toda línea.</summary>
        private static readonly Vector2[] Semillas =
        {
            new Vector2(0f, -1.5f), new Vector2(-1.2f, 3.2f), new Vector2(1.6f, 3.2f), new Vector2(0.6f, 4.9f), new Vector2(-3.3f, -4.3f), new Vector2(3.3f, -4.3f)
        };

        // Trozos que ceden (los nombra EscaladaJuez): qué celdas mueve cada uno y cuál lo lleva consigo.
        internal const string TrozoDetrasIzquierda = "Detrás izquierda";
        internal const string TrozoDetrasDerecha = "Detrás derecha";
        internal const string TrozoAtras = "Trozo de atrás";
        internal const string TrozoEsquinaIzquierda = "Esquina izquierda";
        internal const string TrozoEsquinaDerecha = "Esquina derecha";
        private static readonly string[] NombreTrozo = { TrozoDetrasIzquierda, TrozoDetrasDerecha, TrozoAtras, TrozoEsquinaIzquierda, TrozoEsquinaDerecha };
        private static readonly int[][] CeldasTrozo =
        {
            new[] { DetrasIzquierda }, new[] { DetrasDerecha, TrozoDeAtras }, new[] { TrozoDeAtras }, new[] { EsquinaIzquierda }, new[] { EsquinaDerecha }
        };
        private static readonly int[] PadreTrozo = { -1, -1, 1, -1, -1 };
        /// <summary>Trozo que mueve cada celda libre (por índice de celda, hasta las esquinas).</summary>
        private static readonly int[] TrozoDeCelda = { -1, 0, 1, 2, 3, 4 };

        // Un bloque por grieta, junto a su punta en el borde: de qué lado (+1 a la izquierda de la grieta, hacia ángulos
        // mayores) y cuántos grados de borde. Las esquinas de delante llevan el suyo para no quitar suelo bajo los braseros.
        private static readonly int[] LadoBloque = { 1, -1, 1, -1, 1, -1, -1, 1, -1, -1 };
        private static readonly float[] AnchoBloque = { 7f, 7f, 7f, 7f, 5f, 7f, 7f, 7f, 7f, 7f };

        /// <summary>Lo que necesitan el constructor y los tests.</summary>
        internal sealed class Resultado
        {
            public Mesh Malla;
            public MapaCeldas Celdas;
            public IslaRota.Trozo[] Trozos;
            public IslaRota.Bloque[] Bloques;
            public IslaRota.Celda[] CeldasIsla;
            public float AreaLosa;
            public readonly List<string> Avisos = new List<string>();
        }

        /// <summary>Las celdas cerradas en el suelo: para saber en cuál queda un punto.</summary>
        internal sealed class MapaCeldas
        {
            public readonly Vector2[][] Poligonos = new Vector2[NumCeldas][];
            /// <summary>Dónde sale de cada grieta la rotura de su bloque: desde ahí hasta el borde, la grieta linda con el bloque.</summary>
            public readonly Vector2[] Roturas = new Vector2[NumGrietas];
            public readonly List<string> Avisos = new List<string>();

            /// <summary>Celda que contiene el punto (en el suelo de la isla), o -1 fuera de la isla.</summary>
            public int CeldaEn(Vector2 p)
            {
                for (int c = 0; c < Poligonos.Length; c++) if (Poligonos[c] != null && Dentro(Poligonos[c], p)) return c;
                return -1;
            }
        }

        // ================================================================== grafo de líneas
        private struct Dato
        {
            /// <summary>La línea del grafo: una grieta (0–9) o una rama (de <see cref="NumGrietas"/> en adelante).</summary>
            public int K;
            /// <summary>La grieta de IslaRota cuya cuenta la abre: la misma K o, en una rama, la grieta de la que nace.</summary>
            public int Madre;
            /// <summary>El avance en la cuenta de <see cref="Madre"/>.</summary>
            public float U;
            public Vector2 Anchos;
        }

        private struct Lado
        {
            public int A, B;
            /// <summary>k ≥ 0: grieta k (A→B en su sentido); -1: costura o rotura de un bloque (no se abre).</summary>
            public int Grieta;
        }

        private sealed class Grafo
        {
            public readonly List<Vector2> P = new List<Vector2>();
            public readonly List<List<Dato>> Datos = new List<List<Dato>>();
            public readonly List<Lado> Lados = new List<Lado>();
            public int[] Izquierda, Derecha;

            public int Vertice(Vector2 p)
            {
                for (int i = 0; i < P.Count; i++) if ((P[i] - p).sqrMagnitude < 1e-10f) return i;
                P.Add(p);
                Datos.Add(new List<Dato>());
                return P.Count - 1;
            }

            /// <summary>El vértice v está en la línea k, en el avance u de la grieta <paramref name="madre"/> (por defecto, k).</summary>
            public void Grieta(int v, int k, float u, Vector2 anchos, int madre = -1)
            {
                foreach (Dato d in Datos[v]) if (d.K == k) return;
                Datos[v].Add(new Dato { K = k, Madre = madre >= 0 ? madre : k, U = u, Anchos = anchos });
            }
        }

        private struct PuntoLinea
        {
            public Vector2 P;
            public float U;
            public Vector2 Anchos;
        }

        /// <summary>Dónde están los bloques del borde (para semillas, celdas anfitrionas y centros).</summary>
        private sealed class Rotura
        {
            public int K;
            public Vector2 Q, M, Q2, Borde, Punta;
        }

        private static Grafo Lineas(out List<Rotura> roturas)
        {
            List<Linea> lineas = VfxVolumenBuilder.LineasIsla();
            var puntos = new List<List<PuntoLinea>>();
            foreach (Linea l in lineas)
            {
                var lista = new List<PuntoLinea>();
                for (int i = 0; i < l.Puntos.Count; i++) lista.Add(new PuntoLinea { P = l.Puntos[i], U = l.U[i], Anchos = l.Anchos[i] });
                puntos.Add(lista);
            }
            // Donde nace una grieta hija, su madre lleva un vértice: el mismo punto en las dos (si cae junto a un vértice que
            // ya tenía la madre, la hija empieza en él).
            for (int k = 0; k < lineas.Count; k++)
            {
                if (lineas[k].Padre < 0) continue;
                PuntoLinea inicio = puntos[k][0];
                inicio.P = Insertar(puntos[lineas[k].Padre], inicio.P);
                puntos[k][0] = inicio;
            }

            // Un bloque por grieta: la rotura sale de la grieta un poco antes del borde y va hasta el borde, unos grados al lado.
            roturas = new List<Rotura>();
            for (int k = 0; k < lineas.Count; k++)
            {
                List<PuntoLinea> lista = puntos[k];
                Vector2 punta = lista[lista.Count - 1].P;
                float fondo = k == 4 ? FondoBloque - 0.07f : FondoBloque;
                // Como las uniones de las grietas hijas: junto a un vértice de la grieta, la rotura sale de él.
                Vector2 q = PuntoAntesDeLaPunta(lista, fondo);
                var vertices = new List<Vector2>(lista.Count);
                foreach (PuntoLinea p in lista) vertices.Add(p.P);
                q = Insertar(lista, VfxVolumenBuilder.AlVerticeCercano(vertices, q, VfxVolumenBuilder.PegaUnion));
                float angulo = Mathf.Atan2(punta.y, punta.x) * Mathf.Rad2Deg + LadoBloque[k] * AnchoBloque[k];
                Vector2 radial = new Vector2(Mathf.Cos(angulo * Mathf.Deg2Rad), Mathf.Sin(angulo * Mathf.Deg2Rad));
                Vector2 borde = VfxVolumenBuilder.AlBordeDeLaLosa(Vector2.zero, radial);
                Vector2 q2 = borde - radial * (fondo - 0.04f);
                // La rotura no es recta: un quiebro de piedra a medio camino.
                var azar = new System.Random(101 + k * 7);
                Vector2 travesia = q2 - q;
                Vector2 perp = new Vector2(-travesia.y, travesia.x).normalized;
                Vector2 m = (q + q2) * 0.5f + perp * (((float)azar.NextDouble() * 2f - 1f) * 0.07f);
                roturas.Add(new Rotura { K = k, Q = q, M = m, Q2 = q2, Borde = borde, Punta = punta });
            }

            // Cada grieta sigue recta más allá del borde, para cortar el muro, la repisa y los contrafuertes.
            for (int k = 0; k < lineas.Count; k++)
            {
                List<PuntoLinea> lista = puntos[k];
                PuntoLinea punta = lista[lista.Count - 1];
                Vector2 dir = (punta.P - lista[0].P).normalized;
                float b = Vector2.Dot(punta.P, dir), c = punta.P.sqrMagnitude - RadioLejos * RadioLejos;
                float s = -b + Mathf.Sqrt(b * b - c);
                lista.Add(new PuntoLinea { P = punta.P + dir * s, U = 1f, Anchos = punta.Anchos });
            }

            var grafo = new Grafo();
            for (int k = 0; k < puntos.Count; k++)
            {
                int previo = -1;
                foreach (PuntoLinea p in puntos[k])
                {
                    int v = grafo.Vertice(p.P);
                    grafo.Grieta(v, k, p.U, p.Anchos);
                    if (previo >= 0) grafo.Lados.Add(new Lado { A = previo, B = v, Grieta = k });
                    previo = v;
                }
            }
            // Las ramas: líneas ciegas que nacen en un vértice de su grieta y acaban en punta (ancho cero) dentro del mismo
            // trozo. Cada una es una línea más (de NumGrietas en adelante) cuyos labios abre la cuenta de su madre.
            int rama = NumGrietas;
            foreach (Linea l in lineas)
            {
                foreach (VfxVolumenBuilder.RamaGrieta r in l.Ramas)
                {
                    int previo = -1;
                    for (int i = 0; i < r.Puntos.Count; i++)
                    {
                        int v = grafo.Vertice(r.Puntos[i]);
                        grafo.Grieta(v, rama, r.U[i], r.Anchos[i], l.Indice);
                        if (previo >= 0) grafo.Lados.Add(new Lado { A = previo, B = v, Grieta = rama });
                        previo = v;
                    }
                    rama++;
                }
            }
            // La costura bajo la carta del Juez: une el origen de las tres grietas de atrás (2, 4, 3).
            int c2 = grafo.Vertice(lineas[2].Puntos[0]), c4 = grafo.Vertice(lineas[4].Puntos[0]), c3 = grafo.Vertice(lineas[3].Puntos[0]);
            grafo.Lados.Add(new Lado { A = c2, B = c4, Grieta = -1 });
            grafo.Lados.Add(new Lado { A = c4, B = c3, Grieta = -1 });
            foreach (Rotura r in roturas)
            {
                Vector2 radial = r.Borde.normalized;
                int a = grafo.Vertice(r.Q), b = grafo.Vertice(r.M), c = grafo.Vertice(r.Q2), d = grafo.Vertice(radial * RadioLejos);
                grafo.Lados.Add(new Lado { A = a, B = b, Grieta = -1 });
                grafo.Lados.Add(new Lado { A = b, B = c, Grieta = -1 });
                grafo.Lados.Add(new Lado { A = c, B = d, Grieta = -1 });
            }
            return grafo;
        }

        /// <summary>Mete en la polilínea un punto que está sobre ella (o devuelve el vértice que ya está ahí).</summary>
        private static Vector2 Insertar(List<PuntoLinea> lista, Vector2 p)
        {
            int mejor = 0;
            float distancia = float.MaxValue, mejorT = 0f;
            for (int i = 0; i < lista.Count - 1; i++)
            {
                Vector2 a = lista[i].P, ab = lista[i + 1].P - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                float d = (a + ab * t - p).sqrMagnitude;
                if (d < distancia) { distancia = d; mejor = i; mejorT = t; }
            }
            PuntoLinea p0 = lista[mejor], p1 = lista[mejor + 1];
            if ((p0.P - p).sqrMagnitude < 1e-8f) return p0.P;
            if ((p1.P - p).sqrMagnitude < 1e-8f) return p1.P;
            lista.Insert(mejor + 1, new PuntoLinea { P = p, U = Mathf.Lerp(p0.U, p1.U, mejorT), Anchos = Vector2.Lerp(p0.Anchos, p1.Anchos, mejorT) });
            return p;
        }

        private static Vector2 PuntoAntesDeLaPunta(List<PuntoLinea> lista, float distancia)
        {
            for (int i = lista.Count - 1; i > 0; i--)
            {
                float tramo = (lista[i].P - lista[i - 1].P).magnitude;
                if (tramo >= distancia) return Vector2.Lerp(lista[i].P, lista[i - 1].P, distancia / tramo);
                distancia -= tramo;
            }
            return lista[0].P;
        }

        // ================================================================== caras de una huella
        /// <summary>Una esquina de una cara: su posición cerrada y lo que se desplaza con cada grieta (abierta del todo).</summary>
        internal sealed class Esquina
        {
            public Vector2 P;
            public int K1 = -1, K2 = -1;
            public float U1, U2;
            public Vector2 D1, D2;
            public Vector2 Abierta => P + (K1 >= 0 ? D1 : Vector2.zero) + (K2 >= 0 ? D2 : Vector2.zero);

            /// <summary>Dónde está con cada grieta abierta lo que diga <paramref name="apertura"/> (0–1, por grieta y avance).</summary>
            public Vector2 En(Func<int, float, float> apertura) =>
                P + (K1 >= 0 ? D1 * apertura(K1, U1) : Vector2.zero) + (K2 >= 0 ? D2 * apertura(K2, U2) : Vector2.zero);
        }

        /// <summary>
        /// Estados de la isla en que toda tapa tiene que verse bien (ningún triángulo del revés): cerrada, abierta, a medias,
        /// la fase 2 hecha (grietas 0–4) y las grietas corriendo, con su borde blando de avance (como el shader), en las dos
        /// etapas.
        /// </summary>
        internal static IEnumerable<Func<int, float, float>> EstadosDePrueba()
        {
            yield return (k, u) => 0f;
            yield return (k, u) => 1f;
            yield return (k, u) => 0.5f;
            yield return (k, u) => k < 5 ? 1f : 0f;
            for (int i = 1; i <= 22; i++)
            {
                float avance = i * 0.05f;
                yield return (k, u) => k < 5 ? Corre(avance, u) : 0f;
                yield return (k, u) => k < 5 ? 1f : Corre(avance, u);
            }
        }

        /// <summary>Lo abierta que está una grieta en el avance u cuando su punta va por <paramref name="avance"/> (como Grieta.shader).</summary>
        internal static float Corre(float avance, float u) => Mathf.Clamp01((avance - u) / 0.035f);

        private sealed class Cara
        {
            public int Celda = -1;
            public readonly List<Esquina> Esquinas = new List<Esquina>();
            /// <summary>Lado que sale de cada esquina: k ≥ 0 grieta, -1 costura o rotura, -2 borde de la huella.</summary>
            public readonly List<int> Tipos = new List<int>();
            /// <summary>La celda al otro lado de ese lado (-1 en el borde de la huella o si aún no se sabe).</summary>
            public readonly List<int> Vecinas = new List<int>();
            public readonly List<Vector2> Cerrado = new List<Vector2>();
        }

        private struct LadoLocal
        {
            public int A, B, Tipo, Global;
        }

        /// <summary>
        /// Las caras en que las líneas parten una huella convexa (en sentido antihorario, el interior a la izquierda de cada
        /// lado). Con <paramref name="semillas"/>, la celda de cada cara sale de qué semilla contiene; si no, de qué celda
        /// queda a la izquierda de sus lados de grieta (ya conocida por el grafo).
        /// </summary>
        private static List<Cara> TrazarCaras(Grafo g, Vector2[] huella, Vector2[] semillas, MapaCeldas particion)
        {
            var lp = new List<Vector2>();
            var ld = new List<List<Dato>>();
            var global = new Dictionary<int, int>();
            var lados = new List<LadoLocal>();
            var enBorde = new List<(int lado, float t, int v)>();

            int Local(Vector2 p, List<Dato> datos)
            {
                for (int i = 0; i < lp.Count; i++)
                {
                    if ((lp[i] - p).sqrMagnitude > 1e-10f) continue;
                    foreach (Dato d in datos) if (!ld[i].Exists(x => x.K == d.K)) ld[i].Add(d);
                    return i;
                }
                lp.Add(p);
                ld.Add(new List<Dato>(datos));
                return lp.Count - 1;
            }

            int DeGlobal(int v)
            {
                if (global.TryGetValue(v, out int local)) return local;
                local = Local(g.P[v], g.Datos[v]);
                global[v] = local;
                return local;
            }

            void MirarBorde(int v)
            {
                for (int j = 0; j < huella.Length; j++)
                {
                    Vector2 a = huella[j], ab = huella[(j + 1) % huella.Length] - a;
                    float t = Vector2.Dot(lp[v] - a, ab) / ab.sqrMagnitude;
                    if (t < -1e-4f || t > 1f + 1e-4f) continue;
                    if ((a + ab * t - lp[v]).sqrMagnitude < 1e-8f) enBorde.Add((j, Mathf.Clamp01(t), v));
                }
            }

            for (int e = 0; e < g.Lados.Count; e++)
            {
                Lado lado = g.Lados[e];
                Vector2 a = g.P[lado.A], b = g.P[lado.B];
                if (!Recortar(huella, a, b, out float t0, out float t1)) continue;
                if ((t1 - t0) * (b - a).magnitude < 1e-5f) continue;
                int va = t0 <= 1e-6f ? DeGlobal(lado.A) : Local(Vector2.Lerp(a, b, t0), Interpolar(g, lado, t0));
                int vb = t1 >= 1f - 1e-6f ? DeGlobal(lado.B) : Local(Vector2.Lerp(a, b, t1), Interpolar(g, lado, t1));
                if (va == vb) continue;
                lados.Add(new LadoLocal { A = va, B = vb, Tipo = lado.Grieta, Global = e });
                MirarBorde(va);
                MirarBorde(vb);
            }
            // El borde de la huella, partido donde lo tocan las líneas.
            var esquinasHuella = new int[huella.Length];
            for (int j = 0; j < huella.Length; j++) esquinasHuella[j] = Local(huella[j], new List<Dato>());
            for (int j = 0; j < huella.Length; j++)
            {
                var tramo = new List<(float t, int v)> { (0f, esquinasHuella[j]), (1f, esquinasHuella[(j + 1) % huella.Length]) };
                foreach (var b in enBorde) if (b.lado == j) tramo.Add((b.t, b.v));
                tramo.Sort((x, y) => x.t.CompareTo(y.t));
                for (int i = 0; i < tramo.Count - 1; i++)
                    if (tramo[i].v != tramo[i + 1].v) lados.Add(new LadoLocal { A = tramo[i].v, B = tramo[i + 1].v, Tipo = -2, Global = -1 });
            }

            // Medias aristas: 2e va de A a B, 2e+1 de B a A. Las que salen de cada vértice, ordenadas por ángulo.
            int Origen(int h) => (h & 1) == 0 ? lados[h >> 1].A : lados[h >> 1].B;
            int Destino(int h) => (h & 1) == 0 ? lados[h >> 1].B : lados[h >> 1].A;
            var salen = new List<int>[lp.Count];
            for (int i = 0; i < lp.Count; i++) salen[i] = new List<int>();
            for (int h = 0; h < lados.Count * 2; h++) salen[Origen(h)].Add(h);
            for (int i = 0; i < lp.Count; i++)
            {
                Vector2 o = lp[i];
                salen[i].Sort((x, y) =>
                {
                    Vector2 dx = lp[Destino(x)] - o, dy = lp[Destino(y)] - o;
                    return Mathf.Atan2(dx.y, dx.x).CompareTo(Mathf.Atan2(dy.y, dy.x));
                });
            }
            int Siguiente(int h)
            {
                List<int> lista = salen[Destino(h)];
                int i = lista.IndexOf(h ^ 1);
                return lista[(i - 1 + lista.Count) % lista.Count];
            }

            var caras = new List<Cara>();
            var visto = new bool[lados.Count * 2];
            for (int h0 = 0; h0 < visto.Length; h0++)
            {
                if (visto[h0]) continue;
                var ciclo = new List<int>();
                int h = h0;
                do
                {
                    visto[h] = true;
                    ciclo.Add(h);
                    h = Siguiente(h);
                } while (h != h0 && ciclo.Count <= visto.Length);
                var cerrado = new List<Vector2>();
                foreach (int x in ciclo) cerrado.Add(lp[Origen(x)]);
                if (Area(cerrado) <= 1e-6f) continue;

                var cara = new Cara();
                for (int i = 0; i < ciclo.Count; i++)
                {
                    int hin = ciclo[(i - 1 + ciclo.Count) % ciclo.Count], hout = ciclo[i];
                    int v = Origen(hout);
                    cara.Esquinas.Add(CalcularEsquina(lp[v], lp[Origen(hin)], lp[Destino(hout)], Tipo(lados, hin), (hin & 1) == 0, Tipo(lados, hout), (hout & 1) == 0, ld[v]));
                    cara.Tipos.Add(lados[hout >> 1].Tipo);
                    int linea = lados[hout >> 1].Global;
                    cara.Vecinas.Add(linea < 0 ? -1 : (hout & 1) == 0 ? g.Derecha[linea] : g.Izquierda[linea]);
                    cara.Cerrado.Add(lp[v]);
                }
                LimitarPorElFrente(cara);
                if (semillas != null)
                {
                    for (int s = 0; s < semillas.Length; s++) if (Dentro(cara.Cerrado, semillas[s])) cara.Celda = s;
                    foreach (int x in ciclo)
                    {
                        int e = lados[x >> 1].Global;
                        if (e < 0) continue;
                        if ((x & 1) == 0) g.Izquierda[e] = cara.Celda;
                        else g.Derecha[e] = cara.Celda;
                    }
                }
                else
                {
                    foreach (int x in ciclo)
                    {
                        int e = lados[x >> 1].Global;
                        if (e < 0) continue;
                        cara.Celda = (x & 1) == 0 ? g.Izquierda[e] : g.Derecha[e];
                        break;
                    }
                    if (cara.Celda < 0 && particion != null)
                    {
                        var abierto = new List<Vector2>();
                        foreach (Esquina esquina in cara.Esquinas) abierto.Add(esquina.Abierta);
                        cara.Celda = particion.CeldaEn(Centroide(abierto));
                    }
                }
                caras.Add(cara);
            }
            return caras;
        }

        private static int Tipo(List<LadoLocal> lados, int h) => lados[h >> 1].Tipo;

        private static List<Dato> Interpolar(Grafo g, Lado lado, float t)
        {
            var datos = new List<Dato>();
            if (lado.Grieta < 0) return datos;
            Dato a = g.Datos[lado.A].Find(d => d.K == lado.Grieta), b = g.Datos[lado.B].Find(d => d.K == lado.Grieta);
            datos.Add(new Dato { K = lado.Grieta, Madre = a.Madre, U = Mathf.Lerp(a.U, b.U, t), Anchos = Vector2.Lerp(a.Anchos, b.Anchos, t) });
            return datos;
        }

        /// <summary>
        /// Cuánto se mueve una esquina cuando sus grietas se abren del todo. Cada lado de grieta se aparta de su línea, hacia
        /// dentro de la cara, el medio ancho de ese lado; la esquina va al cruce de los dos lados ya apartados (un lado que no
        /// se abre se queda donde está, y la esquina se desliza por él). Lineal en la apertura de cada grieta. La esquina
        /// guarda la grieta de IslaRota que abre cada lado: donde nace una rama, las dos son su madre.
        /// </summary>
        private static Esquina CalcularEsquina(Vector2 v, Vector2 previo, Vector2 siguiente, int kin, bool directaIn, int kout, bool directaOut, List<Dato> datos)
        {
            var esquina = new Esquina { P = v };
            Vector2 tin = (v - previo).normalized, tout = (siguiente - v).normalized;
            Vector2 nin = new Vector2(-tin.y, tin.x), nout = new Vector2(-tout.y, tout.x);
            Dato din = default, dout = default;
            bool hayIn = kin >= 0 && Buscar(datos, kin, out din);
            bool hayOut = kout >= 0 && Buscar(datos, kout, out dout);
            float anchoIn = directaIn ? din.Anchos.x : din.Anchos.y;
            float anchoOut = directaOut ? dout.Anchos.x : dout.Anchos.y;

            if (hayIn && hayOut && kin == kout)
            {
                // A lo largo de una misma grieta: inglete de los dos tramos.
                float coseno = Vector2.Dot(nin, nout);
                if (coseno < -0.8f || anchoIn <= 0f) return esquina;
                esquina.K1 = din.Madre;
                esquina.U1 = din.U;
                esquina.D1 = (nin + nout) / (1f + coseno) * anchoIn;
            }
            else
            {
                float det = nin.x * nout.y - nin.y * nout.x;
                bool degenerada = Mathf.Abs(det) < 0.15f;
                if (hayIn && anchoIn > 0f)
                {
                    esquina.K1 = din.Madre;
                    esquina.U1 = din.U;
                    esquina.D1 = (degenerada ? nin : new Vector2(nout.y, -nout.x) / det) * anchoIn;
                }
                if (hayOut && anchoOut > 0f)
                {
                    Vector2 d = (degenerada ? nout : new Vector2(-nin.y, nin.x) / det) * anchoOut;
                    if (esquina.K1 < 0) { esquina.K1 = dout.Madre; esquina.U1 = dout.U; esquina.D1 = d; }
                    else { esquina.K2 = dout.Madre; esquina.U2 = dout.U; esquina.D2 = d; }
                }
            }
            Limitar(esquina, tin, (v - previo).magnitude, tout, (siguiente - v).magnitude);
            return esquina;
        }

        /// <summary>Lo que una esquina puede correrse a lo largo de cada lado suyo, en fracción del lado.</summary>
        private const float TopeLado = 0.4f;
        /// <summary>Lo que una esquina puede correrse hacia el otro lado de su cara, en fracción de lo que hay hasta él.</summary>
        private const float TopeFrente = 0.45f;

        /// <summary>
        /// Ningún labio llega al de enfrente: cada esquina corre como mucho <see cref="TopeFrente"/> de lo que hay, en la
        /// dirección en que se mueve, hasta otro lado de su cara (con cualquier mezcla de sus dos grietas). Solo cuenta en
        /// las cuñas finas, como la punta del trozo de entre una grieta y la que nace de ella: ahí las dos hendiduras se
        /// comerían la punta, y el labio se queda un poco antes.
        /// </summary>
        private static void LimitarPorElFrente(Cara cara)
        {
            int n = cara.Esquinas.Count;
            for (int i = 0; i < n; i++)
            {
                Esquina e = cara.Esquinas[i];
                if (e.K1 < 0) continue;
                float Escala(Vector2 d)
                {
                    float largo = d.magnitude;
                    if (largo < 1e-7f) return 1f;
                    Vector2 dir = d / largo;
                    float hasta = float.MaxValue;
                    for (int j = 0; j < n; j++)
                    {
                        int j2 = (j + 1) % n;
                        if (j == i || j2 == i) continue;
                        if (Rayo(e.P, dir, cara.Esquinas[j].P, cara.Esquinas[j2].P, out float t) && t > 1e-5f) hasta = Mathf.Min(hasta, t);
                    }
                    return largo > TopeFrente * hasta ? TopeFrente * hasta / largo : 1f;
                }
                e.D1 *= Escala(e.D1);
                if (e.K2 < 0) continue;
                e.D2 *= Escala(e.D2);
                float juntas = Escala(e.D1 + e.D2);
                e.D1 *= juntas;
                e.D2 *= juntas;
            }
        }

        /// <summary>Dónde corta el rayo p + t·dir (t &gt; 0) al segmento a–b.</summary>
        private static bool Rayo(Vector2 p, Vector2 dir, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a, ap = a - p;
            float den = dir.x * ab.y - dir.y * ab.x;
            t = 0f;
            if (Mathf.Abs(den) < 1e-9f) return false;
            t = (ap.x * ab.y - ap.y * ab.x) / den;
            float s = (ap.x * dir.y - ap.y * dir.x) / den;
            return s >= 0f && s <= 1f && t > 0f;
        }

        /// <summary>
        /// La esquina no adelanta a sus vecinas: a lo largo de cada lado no corre más de <see cref="TopeLado"/> de él (las
        /// dos puntas juntas, menos que el lado entero), con cualquier mezcla de sus dos grietas. Pasa en las uniones en
        /// ángulo agudo y donde una grieta toca el borde junto a un vértice: ahí el labio se abre un poco menos.
        /// </summary>
        private static void Limitar(Esquina e, Vector2 tin, float largoIn, Vector2 tout, float largoOut)
        {
            float Escala(Vector2 d)
            {
                float escala = 1f;
                float a = Mathf.Abs(Vector2.Dot(d, tin)), b = Mathf.Abs(Vector2.Dot(d, tout));
                if (a > TopeLado * largoIn) escala = Mathf.Min(escala, TopeLado * largoIn / a);
                if (b > TopeLado * largoOut) escala = Mathf.Min(escala, TopeLado * largoOut / b);
                return escala;
            }
            if (e.K1 >= 0) e.D1 *= Escala(e.D1);
            if (e.K2 < 0) return;
            e.D2 *= Escala(e.D2);
            float juntas = Escala(e.D1 + e.D2);
            e.D1 *= juntas;
            e.D2 *= juntas;
        }

        private static bool Buscar(List<Dato> datos, int k, out Dato dato)
        {
            foreach (Dato d in datos) if (d.K == k) { dato = d; return true; }
            dato = default;
            return false;
        }

        /// <summary>Recorte de un segmento por un polígono convexo antihorario (Cyrus–Beck).</summary>
        private static bool Recortar(Vector2[] poligono, Vector2 a, Vector2 b, out float t0, out float t1)
        {
            double inicio = 0d, fin = 1d;
            double dx = b.x - a.x, dy = b.y - a.y;
            for (int i = 0; i < poligono.Length; i++)
            {
                Vector2 p = poligono[i], q = poligono[(i + 1) % poligono.Length];
                double nx = -(q.y - p.y), ny = q.x - p.x;
                double numerador = nx * (a.x - p.x) + ny * (a.y - p.y);
                double denominador = nx * dx + ny * dy;
                if (Math.Abs(denominador) < 1e-12)
                {
                    if (numerador < -1e-9) { t0 = t1 = 0f; return false; }
                    continue;
                }
                double t = -numerador / denominador;
                if (denominador > 0) inicio = Math.Max(inicio, t);
                else fin = Math.Min(fin, t);
                if (inicio > fin) { t0 = t1 = 0f; return false; }
            }
            t0 = (float)inicio;
            t1 = (float)fin;
            return true;
        }

        // ================================================================== partición y malla
        /// <summary>Las celdas en el suelo (solo la partición: rápido). La usan las cintas para saber sobre qué trozo queda cada vértice.</summary>
        internal static MapaCeldas Particion()
        {
            Grafo g = Lineas(out List<Rotura> roturas);
            return Partir(g, roturas);
        }

        private static MapaCeldas Partir(Grafo g, List<Rotura> roturas)
        {
            var semillas = new Vector2[NumCeldas];
            for (int i = 0; i < Semillas.Length; i++) semillas[i] = Semillas[i];
            foreach (Rotura r in roturas) semillas[PrimerBloque + r.K] = (r.Q + r.M + r.Q2 + r.Borde + r.Punta) / 5f;
            g.Izquierda = new int[g.Lados.Count];
            g.Derecha = new int[g.Lados.Count];
            for (int e = 0; e < g.Lados.Count; e++) g.Izquierda[e] = g.Derecha[e] = -1;

            var particion = new MapaCeldas();
            foreach (Rotura r in roturas) particion.Roturas[r.K] = r.Q;
            List<Cara> caras = TrazarCaras(g, Poligono16(RadioDominio * Mathf.Cos(Mathf.PI / 16f), 64), semillas, null);
            foreach (Cara cara in caras)
            {
                if (cara.Celda < 0) { particion.Avisos.Add("Una cara del suelo no tiene semilla."); continue; }
                if (particion.Poligonos[cara.Celda] != null) particion.Avisos.Add($"La celda {cara.Celda} sale partida en dos caras.");
                particion.Poligonos[cara.Celda] = cara.Cerrado.ToArray();
            }
            for (int c = 0; c < NumCeldas; c++) if (particion.Poligonos[c] == null) particion.Avisos.Add($"Falta la celda {c}.");
            ComprobarCruces(g, particion.Avisos);
            return particion;
        }

        /// <summary>Dos líneas solo pueden tocarse en un vértice compartido.</summary>
        private static void ComprobarCruces(Grafo g, List<string> avisos)
        {
            for (int i = 0; i < g.Lados.Count; i++)
            for (int j = i + 1; j < g.Lados.Count; j++)
            {
                Lado a = g.Lados[i], b = g.Lados[j];
                if (a.A == b.A || a.A == b.B || a.B == b.A || a.B == b.B) continue;
                if (SeCruzan(g.P[a.A], g.P[a.B], g.P[b.A], g.P[b.B])) avisos.Add($"Se cruzan las líneas {i} ({a.Grieta}) y {j} ({b.Grieta}).");
            }
        }

        private static bool SeCruzan(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            double o1 = Orientacion(a, b, c), o2 = Orientacion(a, b, d), o3 = Orientacion(c, d, a), o4 = Orientacion(c, d, b);
            return o1 * o2 < 0 && o3 * o4 < 0;
        }

        /// <summary>Una capa del cuerpo de la isla: su huella convexa, qué paredes lleva y qué tapa.</summary>
        private sealed class Capa
        {
            public Vector2[] Huella;
            public bool Muros, Hendiduras;
            public float Base, TopeMuros, TopeHendiduras;
            public bool Tapa;
            public float AlturaTapa;
            public bool TapaArriba = true;
            public int SubmallaTapa = 1;
            public bool SoloBloques, ConInteriores;
        }

        private static List<Capa> Capas()
        {
            var capas = new List<Capa>
            {
                // La losa: el polígono del suelo, a ras de y = -0,03. Solo su cara de arriba.
                new Capa { Huella = Poligono16(ApotemaLosa), Tapa = true, AlturaTapa = AlturaLosa, SubmallaTapa = 0, ConInteriores = true },
                // El muro de arriba (un pelo por dentro de la losa); sus hendiduras llegan hasta la losa.
                new Capa { Huella = Poligono16(ApotemaT), Muros = true, Hendiduras = true, Base = BaseT, TopeMuros = TopeMuro, TopeHendiduras = AlturaLosa },
                // La moldura que sobresale y el pie del muro.
                new Capa { Huella = Poligono16(ApotemaL), Muros = true, Hendiduras = true, Base = BaseL, TopeMuros = BaseT, TopeHendiduras = BaseT },
                new Capa { Huella = Poligono16(ApotemaB), Muros = true, Hendiduras = true, Base = BaseB, TopeMuros = BaseL, TopeHendiduras = BaseL, Tapa = true, AlturaTapa = BaseB, TapaArriba = false, SoloBloques = true },
            };
            for (int i = 0; i < 16; i++)
            {
                // La repisa de la moldura (se ve desde arriba) y su cara de abajo (solo en los bloques, que caen girando).
                capas.Add(new Capa { Huella = Trapecio(ApotemaT, ApotemaL, i), Tapa = true, AlturaTapa = BaseT });
                capas.Add(new Capa { Huella = Trapecio(ApotemaB, ApotemaL, i), Tapa = true, AlturaTapa = BaseL, TapaArriba = false, SoloBloques = true });
                // Los contrafuertes, uno bajo cada vértice del canto.
                capas.Add(new Capa { Huella = Contrafuerte(i), Muros = true, Hendiduras = true, Base = BaseContrafuerte, TopeMuros = TopeContrafuerte, TopeHendiduras = TopeContrafuerte, Tapa = true, AlturaTapa = TopeContrafuerte });
                capas.Add(new Capa { Huella = Contrafuerte(i), Tapa = true, AlturaTapa = BaseContrafuerte, TapaArriba = false });
            }
            return capas;
        }

        /// <summary>Polígono de 16 lados (vértices a 11,25° + 22,5°·i), antihorario, con esa apotema.</summary>
        private static Vector2[] Poligono16(float apotema, int lados = 16)
        {
            var puntos = new Vector2[lados];
            float radio = lados == 16 ? apotema / Mathf.Cos(Mathf.PI / 16f) : apotema / Mathf.Cos(Mathf.PI / lados);
            float inicio = lados == 16 ? 11.25f : 0f;
            for (int i = 0; i < lados; i++)
            {
                float a = (inicio + i * 360f / lados) * Mathf.Deg2Rad;
                puntos[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radio;
            }
            return puntos;
        }

        private static Vector2[] Trapecio(float apotemaDentro, float apotemaFuera, int i)
        {
            Vector2[] dentro = Poligono16(apotemaDentro), fuera = Poligono16(apotemaFuera);
            int j = (i + 1) % 16;
            return new[] { dentro[i], fuera[i], fuera[j], dentro[j] };
        }

        private static Vector2[] Contrafuerte(int i)
        {
            float a = (11.25f + i * 22.5f) * Mathf.Deg2Rad;
            var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var tangente = new Vector2(-radial.y, radial.x);
            Vector2 centro = radial * (ApotemaT + 0.02f);
            return new[]
            {
                centro - radial * 0.18f - tangente * 0.25f, centro + radial * 0.18f - tangente * 0.25f,
                centro + radial * 0.18f + tangente * 0.25f, centro - radial * 0.18f + tangente * 0.25f
            };
        }

        /// <summary>La isla partida: la malla (cerrada) y lo que IslaRota necesita para moverla.</summary>
        internal static Resultado Construir()
        {
            Grafo g = Lineas(out List<Rotura> roturas);
            MapaCeldas particion = Partir(g, roturas);
            var resultado = new Resultado { Celdas = particion };
            resultado.Avisos.AddRange(particion.Avisos);
            List<Vector2> interiores = Interiores(g);

            var emisor = new Emisor();
            var areaCelda = new float[NumCeldas];
            var centroCelda = new Vector2[NumCeldas];
            var esquinasCelda = new List<Vector2>[NumCeldas];
            for (int c = 0; c < NumCeldas; c++) esquinasCelda[c] = new List<Vector2>();

            foreach (Capa capa in Capas())
            {
                foreach (Cara cara in TrazarCaras(g, capa.Huella, null, particion))
                {
                    if (cara.Celda < 0) { resultado.Avisos.Add("Una cara de una capa no cae en ninguna celda."); continue; }
                    bool esBloque = cara.Celda >= PrimerBloque;
                    if (capa.Tapa && (!capa.SoloBloques || esBloque))
                    {
                        List<Vector2> dentro = capa.ConInteriores ? interiores.FindAll(p => Dentro(Abierto(cara), p)) : null;
                        List<int[]> triangulos = Tapa(cara, dentro, out List<Esquina> esquinas);
                        foreach (int[] t in triangulos)
                        {
                            emisor.Triangulo(esquinas[t[0]], esquinas[t[1]], esquinas[t[2]], capa.AlturaTapa, capa.TapaArriba, cara.Celda, capa.SubmallaTapa);
                            if (capa.SubmallaTapa != 0) continue;
                            float area = AreaTriangulo(esquinas[t[0]].P, esquinas[t[1]].P, esquinas[t[2]].P);
                            areaCelda[cara.Celda] += area;
                            centroCelda[cara.Celda] += (esquinas[t[0]].P + esquinas[t[1]].P + esquinas[t[2]].P) / 3f * area;
                        }
                        if (capa.SubmallaTapa == 0) foreach (Esquina e in cara.Esquinas) esquinasCelda[cara.Celda].Add(e.P);
                        Comprobar(cara, triangulos, esquinas, resultado.Avisos);
                    }
                    for (int i = 0; i < cara.Esquinas.Count; i++)
                    {
                        Esquina a = cara.Esquinas[i], b = cara.Esquinas[(i + 1) % cara.Esquinas.Count];
                        bool borde = cara.Tipos[i] == -2;
                        if (borde && capa.Muros) emisor.Pared(a, b, capa.Base, capa.TopeMuros, cara.Celda, 1);
                        else if (!borde && capa.Hendiduras) emisor.Pared(a, b, capa.Base, capa.TopeHendiduras, cara.Celda, PiedraPartida(cara, i) ? 1 : 2);
                    }
                }
            }

            resultado.Malla = emisor.Crear("IslaRota");
            for (int c = 0; c < NumCeldas; c++) resultado.AreaLosa += areaCelda[c];
            float esperada = AreaPoligono(Poligono16(ApotemaLosa));
            if (Mathf.Abs(resultado.AreaLosa - esperada) > 1e-3f) resultado.Avisos.Add($"La losa partida mide {resultado.AreaLosa:F4} y la entera {esperada:F4}.");

            // Los trozos que ceden giran sobre su punta más cercana al Juez, hacia fuera.
            resultado.Trozos = new IslaRota.Trozo[NombreTrozo.Length];
            for (int t = 0; t < NombreTrozo.Length; t++)
            {
                Vector2 centro = Vector2.zero;
                float area = 0f;
                var esquinas = new List<Vector2>();
                foreach (int c in CeldasTrozo[t])
                {
                    centro += centroCelda[c];
                    area += areaCelda[c];
                    esquinas.AddRange(esquinasCelda[c]);
                }
                Vector2 fuera = area > 0f ? (centro / area).normalized : Vector2.up;
                Vector2 pivote = esquinas.Count > 0 ? esquinas[0] : Vector2.zero;
                foreach (Vector2 p in esquinas) if (Vector2.Dot(p, fuera) < Vector2.Dot(pivote, fuera)) pivote = p;
                resultado.Trozos[t] = new IslaRota.Trozo
                {
                    nombre = NombreTrozo[t],
                    pivote = new Vector3(pivote.x, AlturaLosa, pivote.y),
                    eje = new Vector3(fuera.y, 0f, -fuera.x),
                    padre = PadreTrozo[t]
                };
            }

            // Los bloques: su centro y hacia fuera. Su celda anfitriona (la que los lleva hasta que caen) está por dentro de la rotura.
            resultado.Bloques = new IslaRota.Bloque[NumGrietas];
            resultado.CeldasIsla = new IslaRota.Celda[NumCeldas];
            for (int c = 0; c < PrimerBloque; c++) resultado.CeldasIsla[c] = new IslaRota.Celda { nombre = NombreCelda[c], trozo = TrozoDeCelda[c] };
            foreach (Rotura r in roturas)
            {
                int celda = PrimerBloque + r.K;
                Vector2 centro = areaCelda[celda] > 0f ? centroCelda[celda] / areaCelda[celda] : r.Q;
                resultado.Bloques[r.K] = new IslaRota.Bloque
                {
                    grieta = r.K,
                    centro = new Vector3(centro.x, AlturaCentroBloque, centro.y),
                    fuera = new Vector3(centro.normalized.x, 0f, centro.normalized.y)
                };
                int anfitriona = particion.CeldaEn(r.Q2 - r.Borde.normalized * 0.4f);
                int trozo = anfitriona >= 0 && anfitriona < PrimerBloque ? TrozoDeCelda[anfitriona] : -1;
                resultado.CeldasIsla[celda] = new IslaRota.Celda { nombre = "Bloque " + r.K, trozo = trozo, bloque = r.K };
            }
            return resultado;
        }

        /// <summary>
        /// Las paredes que quedan a la vista como piedra partida, con el material del muro: las de las roturas y la costura
        /// (al caer el bloque o hundirse el trozo de al lado) y, en el tramo de grieta junto a un bloque, la del lado que se
        /// queda (al caer el bloque es la otra cara de la muesca). Las demás son hendidura, con la luz desde abajo.
        /// </summary>
        private static bool PiedraPartida(Cara cara, int lado)
        {
            if (cara.Tipos[lado] < 0) return true;
            int vecina = lado < cara.Vecinas.Count ? cara.Vecinas[lado] : -1;
            return vecina >= PrimerBloque && cara.Celda < PrimerBloque;
        }

        /// <summary>
        /// Una tapa bien triangulada: tantos triángulos como pide su contorno, ninguno del revés en ningún estado de prueba
        /// (un triángulo del revés no se dibuja: sería un agujero) y, cerrada, el área de la cara.
        /// </summary>
        private static void Comprobar(Cara cara, List<int[]> triangulos, List<Esquina> esquinas, List<string> avisos)
        {
            int fallos = Fallos(cara, triangulos, esquinas);
            double suma = 0;
            foreach (int[] t in triangulos) suma += Orientacion(esquinas[t[0]].P, esquinas[t[1]].P, esquinas[t[2]].P) * 0.5;
            float area = Area(cara.Cerrado);
            if (fallos > 0 || Math.Abs(suma - area) > 1e-4)
            {
                Vector2 centro = Centroide(cara.Cerrado);
                avisos.Add($"Tapa de la celda {cara.Celda} en ({centro.x:F2}, {centro.y:F2}), {cara.Esquinas.Count} esquinas y {esquinas.Count - cara.Esquinas.Count} interiores: " +
                           $"{fallos} fallos, área {suma:F4} de {area:F4}.");
            }
        }

        private static List<Vector2> Abierto(Cara cara)
        {
            var abierto = new List<Vector2>(cara.Esquinas.Count);
            foreach (Esquina e in cara.Esquinas) abierto.Add(e.Abierta);
            return abierto;
        }

        /// <summary>
        /// Puntos fijos dentro de la losa, en una rejilla hexagonal con un poco de azar (fijo), lejos de toda línea: con
        /// ellos la losa se triangula sin triángulos finos junto a los labios, que se mueven al abrirse.
        /// </summary>
        private static List<Vector2> Interiores(Grafo g)
        {
            var azar = new System.Random(31);
            var puntos = new List<Vector2>();
            Vector2[] losa = Poligono16(ApotemaLosa);
            const float paso = 0.42f;
            float alto = paso * 0.8660254f;
            for (int fila = -16; fila <= 16; fila++)
            for (int col = -16; col <= 16; col++)
            {
                var p = new Vector2(col * paso + (fila & 1) * paso * 0.5f + ((float)azar.NextDouble() - 0.5f) * 0.12f, fila * alto + ((float)azar.NextDouble() - 0.5f) * 0.12f);
                if (!Dentro(losa, p) || DistanciaAlBorde(losa, p) < 0.3f) continue;
                bool lejos = true;
                foreach (Lado lado in g.Lados)
                {
                    float margen = 0.27f;
                    if (lado.Grieta >= 0)
                    {
                        Dato a = g.Datos[lado.A].Find(d => d.K == lado.Grieta), b = g.Datos[lado.B].Find(d => d.K == lado.Grieta);
                        margen += Mathf.Max(Mathf.Max(a.Anchos.x, a.Anchos.y), Mathf.Max(b.Anchos.x, b.Anchos.y));
                    }
                    if (DistanciaASegmento(p, g.P[lado.A], g.P[lado.B]) < margen) { lejos = false; break; }
                }
                if (lejos) puntos.Add(p);
            }
            return puntos;
        }

        // ================================================================== triangulación
        /// <summary>Aperturas (iguales para todas las grietas) en que se prueba a triangular una tapa, por orden.</summary>
        private static readonly float[] AperturasParaTriangular = { 0.5f, 1f, 0.25f, 0.75f, 0f };

        /// <summary>
        /// Los triángulos de la tapa de una cara (índices en <paramref name="esquinas"/>, antihorarios en el suelo), sin
        /// ninguno del revés en ningún estado de <see cref="EstadosDePrueba"/>: se triangula a medio abrir (donde la rendija
        /// de una grieta ciega ya es un hueco) y, si algún estado sale mal, con otras aperturas; se queda la que menos falla.
        /// </summary>
        private static List<int[]> Tapa(Cara cara, List<Vector2> interiores, out List<Esquina> esquinas)
        {
            List<int[]> mejor = null;
            esquinas = null;
            int menosFallos = int.MaxValue;
            foreach (float apertura in AperturasParaTriangular)
            {
                List<int[]> triangulos = Triangular(cara, interiores, apertura, out List<Esquina> e);
                int fallos = Fallos(cara, triangulos, e);
                if (fallos >= menosFallos) continue;
                menosFallos = fallos;
                mejor = triangulos;
                esquinas = e;
                if (fallos == 0) break;
            }
            return mejor;
        }

        /// <summary>Triángulos que faltan más triángulos del revés, sumados en todos los estados de prueba.</summary>
        private static int Fallos(Cara cara, List<int[]> triangulos, List<Esquina> esquinas)
        {
            int esperados = cara.Esquinas.Count - 2 + 2 * (esquinas.Count - cara.Esquinas.Count);
            int fallos = Math.Abs(esperados - triangulos.Count);
            var p = new Vector2[esquinas.Count];
            foreach (Func<int, float, float> estado in EstadosDePrueba())
            {
                for (int i = 0; i < p.Length; i++) p[i] = esquinas[i].En(estado);
                foreach (int[] t in triangulos) if (Orientacion(p[t[0]], p[t[1]], p[t[2]]) < -1e-7) fallos++;
            }
            return fallos;
        }

        /// <summary>Triangulación con todas las grietas abiertas <paramref name="apertura"/>: por orejas y, con puntos interiores, añadiéndolos y volteando aristas hasta Delaunay restringido.</summary>
        private static List<int[]> Triangular(Cara cara, List<Vector2> interiores, float apertura, out List<Esquina> esquinas)
        {
            esquinas = new List<Esquina>(cara.Esquinas);
            var p = new List<Vector2>();
            foreach (Esquina e in cara.Esquinas) p.Add(e.En((k, u) => apertura));
            int n = p.Count;
            List<int[]> triangulos = Orejas(p);

            var restringidas = new HashSet<long>();
            for (int i = 0; i < n; i++) restringidas.Add(Clave(Math.Min(i, (i + 1) % n), Math.Max(i, (i + 1) % n)));
            // Sin puntos interiores también se voltean aristas: en una cuña fina, tiras de lado a lado en vez de abanicos.
            foreach (Vector2 q in interiores ?? new List<Vector2>())
            {
                for (int t = 0; t < triangulos.Count; t++)
                {
                    int[] x = triangulos[t];
                    if (Orientacion(p[x[0]], p[x[1]], q) <= 1e-7 || Orientacion(p[x[1]], p[x[2]], q) <= 1e-7 || Orientacion(p[x[2]], p[x[0]], q) <= 1e-7) continue;
                    int s = p.Count;
                    p.Add(q);
                    esquinas.Add(new Esquina { P = q });
                    triangulos[t] = new[] { x[0], x[1], s };
                    triangulos.Add(new[] { x[1], x[2], s });
                    triangulos.Add(new[] { x[2], x[0], s });
                    break;
                }
            }
            Delaunay(p, triangulos, restringidas);
            return triangulos;
        }

        private static long Clave(int a, int b) => ((long)a << 32) | (uint)b;

        /// <summary>Triangulación por orejas de un polígono simple antihorario.</summary>
        private static List<int[]> Orejas(List<Vector2> p)
        {
            var triangulos = new List<int[]>();
            var quedan = new List<int>();
            for (int i = 0; i < p.Count; i++) quedan.Add(i);
            int guarda = p.Count * p.Count + 10;
            while (quedan.Count > 3 && guarda-- > 0)
            {
                int elegida = -1;
                double mejor = -1;
                for (int i = 0; i < quedan.Count; i++)
                {
                    int a = quedan[(i - 1 + quedan.Count) % quedan.Count], b = quedan[i], c = quedan[(i + 1) % quedan.Count];
                    double o = Orientacion(p[a], p[b], p[c]);
                    if (o <= 1e-9) continue;
                    bool limpia = true;
                    foreach (int j in quedan)
                    {
                        if (j == a || j == b || j == c) continue;
                        if ((p[j] - p[a]).sqrMagnitude < 1e-12f || (p[j] - p[b]).sqrMagnitude < 1e-12f || (p[j] - p[c]).sqrMagnitude < 1e-12f) continue;
                        if (Orientacion(p[a], p[b], p[j]) >= -1e-9 && Orientacion(p[b], p[c], p[j]) >= -1e-9 && Orientacion(p[c], p[a], p[j]) >= -1e-9) { limpia = false; break; }
                    }
                    if (!limpia) continue;
                    // De las orejas válidas, la de mejor ángulo mínimo: menos triángulos finos que voltear después.
                    double calidad = AnguloMinimo(p[a], p[b], p[c]);
                    if (calidad > mejor) { mejor = calidad; elegida = i; }
                }
                if (elegida < 0)
                {
                    // Sin oreja limpia (polígono casi degenerado): se corta la más convexa para no quedarse colgado.
                    for (int i = 0; i < quedan.Count; i++)
                    {
                        int a = quedan[(i - 1 + quedan.Count) % quedan.Count], b = quedan[i], c = quedan[(i + 1) % quedan.Count];
                        double o = Orientacion(p[a], p[b], p[c]);
                        if (o > mejor) { mejor = o; elegida = i; }
                    }
                }
                int ia = quedan[(elegida - 1 + quedan.Count) % quedan.Count], ib = quedan[elegida], ic = quedan[(elegida + 1) % quedan.Count];
                triangulos.Add(new[] { ia, ib, ic });
                quedan.RemoveAt(elegida);
            }
            if (quedan.Count == 3) triangulos.Add(new[] { quedan[0], quedan[1], quedan[2] });
            return triangulos;
        }

        private static double AnguloMinimo(Vector2 a, Vector2 b, Vector2 c)
        {
            double Angulo(Vector2 o, Vector2 x, Vector2 y)
            {
                Vector2 u = (x - o).normalized, v = (y - o).normalized;
                return Math.Acos(Math.Max(-1.0, Math.Min(1.0, Vector2.Dot(u, v))));
            }
            return Math.Min(Angulo(a, b, c), Math.Min(Angulo(b, c, a), Angulo(c, a, b)));
        }

        /// <summary>Voltea aristas no restringidas hasta que ningún vértice cae dentro del círculo de un triángulo vecino.</summary>
        private static void Delaunay(List<Vector2> p, List<int[]> triangulos, HashSet<long> restringidas)
        {
            var mapa = new Dictionary<long, int>();
            void Registrar(int t)
            {
                int[] x = triangulos[t];
                mapa[Clave(x[0], x[1])] = t;
                mapa[Clave(x[1], x[2])] = t;
                mapa[Clave(x[2], x[0])] = t;
            }
            void Borrar(int t)
            {
                int[] x = triangulos[t];
                mapa.Remove(Clave(x[0], x[1]));
                mapa.Remove(Clave(x[1], x[2]));
                mapa.Remove(Clave(x[2], x[0]));
            }
            for (int t = 0; t < triangulos.Count; t++) Registrar(t);

            for (int vuelta = 0; vuelta < 400; vuelta++)
            {
                bool cambio = false;
                for (int t = 0; t < triangulos.Count; t++)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        int[] x = triangulos[t];
                        int a = x[i], b = x[(i + 1) % 3], c = x[(i + 2) % 3];
                        if (restringidas.Contains(Clave(Math.Min(a, b), Math.Max(a, b)))) continue;
                        if (!mapa.TryGetValue(Clave(b, a), out int u)) continue;
                        int[] y = triangulos[u];
                        int d = y[0] != a && y[0] != b ? y[0] : y[1] != a && y[1] != b ? y[1] : y[2];
                        if (EnCirculo(p[a], p[b], p[c], p[d]) <= 1e-10) continue;
                        if (Orientacion(p[c], p[a], p[d]) <= 1e-9 || Orientacion(p[c], p[d], p[b]) <= 1e-9) continue;
                        Borrar(t);
                        Borrar(u);
                        triangulos[t] = new[] { c, a, d };
                        triangulos[u] = new[] { c, d, b };
                        Registrar(t);
                        Registrar(u);
                        cambio = true;
                    }
                }
                if (!cambio) break;
            }
        }

        private static double EnCirculo(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            double adx = a.x - d.x, ady = a.y - d.y, bdx = b.x - d.x, bdy = b.y - d.y, cdx = c.x - d.x, cdy = c.y - d.y;
            return (adx * adx + ady * ady) * (bdx * cdy - cdx * bdy) - (bdx * bdx + bdy * bdy) * (adx * cdy - cdx * ady) + (cdx * cdx + cdy * cdy) * (adx * bdy - bdx * ady);
        }

        // ================================================================== geometría plana
        internal static double Orientacion(Vector2 a, Vector2 b, Vector2 c) => ((double)b.x - a.x) * ((double)c.y - a.y) - ((double)b.y - a.y) * ((double)c.x - a.x);

        private static float AreaTriangulo(Vector2 a, Vector2 b, Vector2 c) => (float)(Orientacion(a, b, c) * 0.5);

        private static float Area(List<Vector2> p)
        {
            double area = 0;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                area += (double)a.x * b.y - (double)b.x * a.y;
            }
            return (float)(area * 0.5);
        }

        internal static float AreaPoligono(IList<Vector2> p) => Area(new List<Vector2>(p));

        private static Vector2 Centroide(List<Vector2> p)
        {
            double cx = 0, cy = 0, area = 0;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                double cruz = (double)a.x * b.y - (double)b.x * a.y;
                area += cruz;
                cx += (a.x + b.x) * cruz;
                cy += (a.y + b.y) * cruz;
            }
            if (Math.Abs(area) < 1e-12) return p.Count > 0 ? p[0] : Vector2.zero;
            return new Vector2((float)(cx / (3 * area)), (float)(cy / (3 * area)));
        }

        /// <summary>Punto dentro de un polígono (regla del cruce: los lados de ida y vuelta de una rendija se anulan).</summary>
        internal static bool Dentro(IList<Vector2> p, Vector2 q)
        {
            bool dentro = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
            {
                if ((p[i].y > q.y) != (p[j].y > q.y) && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) dentro = !dentro;
            }
            return dentro;
        }

        private static float DistanciaAlBorde(Vector2[] p, Vector2 q)
        {
            float d = float.MaxValue;
            for (int i = 0; i < p.Length; i++) d = Mathf.Min(d, DistanciaASegmento(q, p[i], p[(i + 1) % p.Length]));
            return d;
        }

        internal static float DistanciaASegmento(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return (a + ab * t - p).magnitude;
        }

        // ================================================================== emisión
        /// <summary>Acumula vértices (con su apertura, su celda y su profundidad) y triángulos en tres submallas.</summary>
        private sealed class Emisor
        {
            private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>(), _celda = new List<Vector2>();
            private readonly List<Vector4> _grieta = new List<Vector4>(), _desplazamiento = new List<Vector4>();
            private readonly List<int>[] _tri = { new List<int>(), new List<int>(), new List<int>() };

            private int Vertice(Esquina e, float y, Vector3 normal, int celda, float profundidad)
            {
                _v.Add(new Vector3(e.P.x, y, e.P.y));
                _n.Add(normal);
                _uv.Add(new Vector2(profundidad, 0f));
                _celda.Add(new Vector2(celda, 0f));
                _grieta.Add(new Vector4(e.K1, e.U1, e.K2, e.U2));
                _desplazamiento.Add(new Vector4(e.K1 >= 0 ? e.D1.x : 0f, e.K1 >= 0 ? e.D1.y : 0f, e.K2 >= 0 ? e.D2.x : 0f, e.K2 >= 0 ? e.D2.y : 0f));
                return _v.Count - 1;
            }

            /// <summary>Un triángulo horizontal (sus esquinas en orden antihorario en el suelo, abierto).</summary>
            public void Triangulo(Esquina a, Esquina b, Esquina c, float y, bool arriba, int celda, int submalla)
            {
                Vector3 normal = arriba ? Vector3.up : Vector3.down;
                int ia = Vertice(a, y, normal, celda, 0f), ib = Vertice(b, y, normal, celda, 0f), ic = Vertice(c, y, normal, celda, 0f);
                // En el suelo antihorario (x, z) es horario visto desde arriba en Unity: mirando arriba se invierte.
                if (arriba) _tri[submalla].AddRange(new[] { ia, ic, ib });
                else _tri[submalla].AddRange(new[] { ia, ib, ic });
            }

            /// <summary>Una pared vertical a lo largo del lado a→b de una cara, mirando fuera de ella (a la derecha del lado).</summary>
            public void Pared(Esquina a, Esquina b, float y0, float y1, int celda, int submalla)
            {
                Vector2 lado = b.P - a.P;
                if (lado.sqrMagnitude < 1e-12f) lado = b.Abierta - a.Abierta;
                if (lado.sqrMagnitude < 1e-12f) return;
                lado.Normalize();
                var normal = new Vector3(lado.y, 0f, -lado.x);
                bool hendidura = submalla == 2;
                int a1 = Vertice(a, y1, normal, celda, hendidura ? AlturaLosa - y1 : 0f), b1 = Vertice(b, y1, normal, celda, hendidura ? AlturaLosa - y1 : 0f);
                int b0 = Vertice(b, y0, normal, celda, hendidura ? AlturaLosa - y0 : 0f), a0 = Vertice(a, y0, normal, celda, hendidura ? AlturaLosa - y0 : 0f);
                // La cara mira a la derecha del lado: (a arriba, b arriba, b abajo) tiene esa normal en Unity.
                _tri[submalla].AddRange(new[] { a1, b1, b0, a1, b0, a0 });
            }

            public Mesh Crear(string nombre)
            {
                var malla = new Mesh { name = nombre };
                if (_v.Count > 65000) malla.indexFormat = IndexFormat.UInt32;
                malla.SetVertices(_v);
                malla.SetNormals(_n);
                var colores = new Color32[_v.Count];
                for (int i = 0; i < colores.Length; i++) colores[i] = new Color32(255, 255, 255, 255);
                malla.SetColors(colores);
                malla.SetUVs(0, _uv);
                malla.SetUVs(1, _grieta);
                malla.SetUVs(2, _desplazamiento);
                malla.SetUVs(3, _celda);
                malla.subMeshCount = 3;
                for (int s = 0; s < 3; s++) malla.SetTriangles(_tri[s], s);
                malla.RecalculateBounds();
                return malla;
            }
        }
    }
}
