using System.Collections.Generic;
using DescensoCartas3D.Vfx;
using UnityEditor;
using UnityEngine;
using Celda = DescensoCartas3D.Arte.Vfx;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Las cadenas del Juez con volumen (<c>Vol_Cadenas</c>): eslabones, candado y estacas de hierro de caras planas,
    /// con la tinta hinchada desde el eje de cada tubo para que rodee también el hueco de los eslabones. Las coloca y
    /// las anima <see cref="VfxCadenas"/>; el mismo prefab encadena la carta en la mesa y el botón Mover del detalle.
    /// </summary>
    public static partial class VfxVolumenBuilder
    {
        // Eslabón: 0,2 de largo y 0,12 de ancho, con un tubo de radio 0,022. El paso de la cadena es su hueco (0,112).
        private const float EslabonRecto = 0.04f, EslabonCurva = 0.038f, EslabonTubo = 0.022f;
        private const float PasoCadena = 2f * (EslabonRecto + EslabonCurva - EslabonTubo);
        // Candado: cuelga de su origen (lo alto del arco); el cuerpo baja hacia -Y y la cara mira a -Z.
        private const float CandadoAncho = 0.17f, CandadoAlto = 0.15f, CandadoFondo = 0.07f, CandadoTecho = -0.08f;
        private const float ArcoRadio = 0.05f, ArcoTubo = 0.016f;
        /// <summary>Escala del candado en el prefab respecto de sus medidas.</summary>
        private const float TamCandado = 1.3f;

        /// <summary>
        /// Rehace sólo lo de las cadenas y la isla que se parte (mallas, materiales, Vol_Cadenas, Vol_Isla_Desprendimiento
        /// y las grietas de Isla.prefab), conservando sus GUID. El resto de los efectos con volumen no se toca.
        /// </summary>
        public static void RehacerCadenasEIsla()
        {
            _forzar = true;
            try
            {
                Materiales.Clear();
                Mallas.Clear();
                CrearMallasCadenas();
                CrearMallasIsla();
                CrearMaterialesCadenas();
                CrearMaterialesIsla();
                AssetDatabase.SaveAssets();
                CrearCadenas();
                CrearDesprendimiento();
                AssetDatabase.SaveAssets();
            }
            finally
            {
                _forzar = false;
            }
            InstalarEscaladaEnIsla(true);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Entrada para -executeMethod de <see cref="RehacerCadenasEIsla"/>.</summary>
        public static void RehacerCadenasEIslaBatch() => RehacerCadenasEIsla();

        private static void CrearMallasCadenas()
        {
            GuardarMalla("Vfx_Eslabon", () =>
            {
                var pieza = new PiezaTinta();
                pieza.Tubo(Estadio(EslabonRecto, EslabonCurva, 6), Vector3.up, true, EslabonTubo, 6);
                return pieza.Crear("Eslabon");
            });
            GuardarMalla("Vfx_Candado_Cuerpo", CandadoCuerpo);
            GuardarMalla("Vfx_Candado_Arco", CandadoArco);
            GuardarMalla("Vfx_Cerradura", Cerradura);
            GuardarMalla("Vfx_Estaca", Estaca);
        }

        private static void CrearMaterialesCadenas()
        {
            // Hierro oscuro y frío con canto turquesa (la luz del abismo) y tinta casi negra; la cerradura arde en carmesí.
            Solido("MV_Hierro_Cadena", "8E97A7", "4C5364", "21242D", Hdr("9FFFF0", 1f), 0.32f, Color.black, 0.007f, "040509", true);
            Solido("MV_Cerradura", "FF4A3C", "C40E26", "560410", Hdr("FF8A70", 1f), 0.25f, Hdr("FF1418", 1.5f), 0.003f, "1A0004", true);
        }

        /// <summary>
        /// Vol_Cadenas: el eslabón de muestra (oculto), el candado (cuerpo, arco y cerradura), las cuatro estacas y dos
        /// ráfagas de chispas que dispara el componente (al cerrar el candado y al romperse).
        /// </summary>
        private static void CrearCadenas()
        {
            Efecto("Vol_Cadenas", r =>
            {
                var cadenas = r.gameObject.AddComponent<VfxCadenas>();
                cadenas.paso = PasoCadena;
                cadenas.largoCandado = -(CandadoTecho - CandadoAlto) + 0.01f;
                cadenas.grosorCandado = CandadoFondo;

                GameObject muestra = Pieza(r, "Eslabon_Muestra", Malla("Vfx_Eslabon"), M("MV_Hierro_Cadena"), 1f);
                muestra.SetActive(false);
                cadenas.eslabon = muestra.transform;

                Transform candado = Hijo(r, "Candado", new Vector3(0f, 0.2f, 0f));
                // Más grande que los eslabones: es lo que se lee primero.
                candado.localScale = Vector3.one * TamCandado;
                Pieza(candado, "Cuerpo", Malla("Vfx_Candado_Cuerpo"), M("MV_Hierro_Cadena"), 1f);
                GameObject arco = Pieza(candado, "Arco", Malla("Vfx_Candado_Arco"), M("MV_Hierro_Cadena"), 1f);
                GameObject cerradura = Pieza(candado, "Cerradura", Malla("Vfx_Cerradura"), M("MV_Cerradura"), 1f);
                cadenas.candado = candado;
                cadenas.arco = arco.transform;
                cadenas.brillos = new[] { cerradura.GetComponent<Renderer>() };

                var estacas = new Transform[4];
                for (int i = 0; i < estacas.Length; i++) estacas[i] = Pieza(r, "Estaca_" + i, Malla("Vfx_Estaca"), M("MV_Hierro_Cadena"), 1f).transform;
                cadenas.estacas = estacas;

                var cierre = new CapaV(r, "Chispas_Cierre", M("MV_Cel_Chispas"), 40, Flujo.Cel).Tiempo(0.4f).Rafaga(16).Vida(0.16f, 0.32f).Tam(0.07f, 0.13f)
                    .Esfera(0.05f).En(0f, 0.14f, 0f).Rapidez(1.4f, 3.2f).Celdas(Celda.Chispa).Estirado(2.4f).Tinte(CremaRoja, RojoClaro).Freno(3f).Gravedad(0.4f).Erosion(0.3f);
                var rotura = new CapaV(r, "Chispas_Rotura", M("MV_Cel_Chispas"), 40, Flujo.Cel).Tiempo(0.5f).Rafaga(26).Vida(0.2f, 0.42f).Tam(0.08f, 0.15f)
                    .Esfera(0.35f).En(0f, 0.08f, 0f).Rapidez(1.8f, 4f).Celdas(Celda.Chispa).Estirado(2.6f).Tinte(Crema, RojoClaro).Freno(2.5f).Gravedad(0.5f).Erosion(0.3f);
                foreach (CapaV capa in new[] { cierre, rotura })
                {
                    ParticleSystem.MainModule main = capa.Ps.main;
                    main.playOnAwake = false;
                }
                cadenas.chispasCierre = cierre.Ps;
                cadenas.chispasRotura = rotura.Ps;
            }, false, -1f, 0f);
        }

        // ================================================================== mallas
        /// <summary>Eje de un eslabón: dos medias vueltas unidas por dos rectas, tumbado en XZ y largo en X.</summary>
        private static List<Vector3> Estadio(float recto, float curva, int segmentos)
        {
            var puntos = new List<Vector3>();
            for (int lado = 0; lado < 2; lado++)
            {
                float cx = lado == 0 ? recto : -recto;
                float desde = lado == 0 ? -90f : 90f;
                for (int i = 0; i <= segmentos; i++)
                {
                    float a = (desde + 180f * i / segmentos) * Mathf.Deg2Rad;
                    puntos.Add(new Vector3(cx + Mathf.Cos(a) * curva, 0f, Mathf.Sin(a) * curva));
                }
            }
            return puntos;
        }

        /// <summary>El cuerpo del candado: un bloque de esquinas achaflanadas con bisel por delante y por detrás.</summary>
        private static Mesh CandadoCuerpo()
        {
            float w = CandadoAncho * 0.5f, h = CandadoAlto * 0.5f, c = 0.03f;
            Vector2[] cara =
            {
                new Vector2(-w + c, -h), new Vector2(w - c, -h), new Vector2(w, -h + c), new Vector2(w, h - c),
                new Vector2(w - c, h), new Vector2(-w + c, h), new Vector2(-w, h - c), new Vector2(-w, -h + c)
            };
            var centro = new Vector3(0f, CandadoTecho - h, 0f);
            var m = new MallaCel();
            // El polígono se extruye en Y y se gira: su Z pasa a ser el alto (Y) y la extrusión el fondo (-Z = la cara).
            m.Matriz = Matrix4x4.Translate(centro) * Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f));
            float f = CandadoFondo * 0.5f;
            m.Tronco(cara, Vector3.zero, -f, -f * 0.55f, 0.88f, 1f, true, false);
            m.Tronco(cara, Vector3.zero, -f * 0.55f, f * 0.55f, 1f, 1f, false, false);
            m.Tronco(cara, Vector3.zero, f * 0.55f, f, 1f, 0.88f, false, true);
            var pieza = new PiezaTinta();
            pieza.Anadir(m.Crear("Cuerpo"), centro);
            return pieza.Crear("Candado_Cuerpo");
        }

        /// <summary>El arco del candado: media vuelta sobre el cuerpo con las dos patas metidas en él (sin tapas).</summary>
        private static Mesh CandadoArco()
        {
            float centroY = -(ArcoRadio + ArcoTubo);
            var eje = new List<Vector3> { new Vector3(-ArcoRadio, CandadoTecho - 0.02f, 0f) };
            const int segmentos = 8;
            for (int i = 0; i <= segmentos; i++)
            {
                float a = Mathf.PI * (1f - i / (float)segmentos);
                eje.Add(new Vector3(Mathf.Cos(a) * ArcoRadio, centroY + Mathf.Sin(a) * ArcoRadio, 0f));
            }
            eje.Add(new Vector3(ArcoRadio, CandadoTecho - 0.02f, 0f));
            var pieza = new PiezaTinta();
            pieza.Tubo(eje, Vector3.forward, false, ArcoTubo, 6);
            return pieza.Crear("Candado_Arco");
        }

        /// <summary>La cerradura: un círculo y una ranura que asoman de la cara del candado.</summary>
        private static Mesh Cerradura()
        {
            float caraZ = -CandadoFondo * 0.5f * 0.88f;
            var centro = new Vector3(0f, CandadoTecho - CandadoAlto * 0.42f, caraZ - 0.004f);
            var m = new MallaCel();
            m.Matriz = Matrix4x4.Translate(centro) * Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f));
            m.Tronco(MallaCel.Poligono(8, 0.019f, 22.5f), Vector3.zero, -0.004f, 0.004f, 1f, 1f, true, true);
            Vector2[] ranura = { new Vector2(-0.007f, 0f), new Vector2(0.007f, 0f), new Vector2(0.012f, -0.05f), new Vector2(-0.012f, -0.05f) };
            m.Tronco(ranura, Vector3.zero, -0.004f, 0.004f, 1f, 1f, true, true);
            var pieza = new PiezaTinta();
            pieza.Anadir(m.Crear("Cerradura"), centro + new Vector3(0f, -0.02f, 0.02f));
            return pieza.Crear("Cerradura");
        }

        /// <summary>La estaca: una placa octogonal clavada en la mesa con una argolla de pie (la cadena pasa a lo largo de +Z).</summary>
        private static Mesh Estaca()
        {
            var m = new MallaCel();
            m.Tronco(MallaCel.Poligono(8, 0.06f, 22.5f), Vector3.zero, -0.012f, 0.0f, 1f, 1f, true, false);
            m.Tronco(MallaCel.Poligono(8, 0.06f, 22.5f), Vector3.zero, 0.0f, 0.014f, 1f, 0.75f, false, true);
            var pieza = new PiezaTinta();
            pieza.Anadir(m.Crear("Placa"), Vector3.zero);
            var argolla = new List<Vector3>();
            const int segmentos = 12;
            const float radio = 0.032f;
            for (int i = 0; i < segmentos; i++)
            {
                float a = i * Mathf.PI * 2f / segmentos;
                argolla.Add(new Vector3(0f, 0.044f + Mathf.Sin(a) * radio, Mathf.Cos(a) * radio));
            }
            pieza.Tubo(argolla, Vector3.right, true, 0.011f, 6);
            return pieza.Crear("Estaca");
        }

        /// <summary>
        /// Malla de caras planas para SolidoCel con la tinta hinchada desde un punto por vértice (UV1, el "centro" que en
        /// las partículas es el de la pieza). En un tubo ese punto está sobre la misma línea radial que el vértice, cuatro
        /// radios hacia dentro: la tinta sale perpendicular al tubo y rodea también el hueco de un aro, y el tope relativo
        /// de la tinta (una fracción de esa distancia) no la estrangula. Las piezas convexas usan su centro.
        /// </summary>
        private sealed class PiezaTinta
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<Vector3> _c = new List<Vector3>();
            private readonly List<Color32> _col = new List<Color32>();
            private readonly List<int> _t = new List<int>();
            private static readonly Color32 Blanco = new Color32(255, 255, 255, 255);
            /// <summary>Distancia (en radios del tubo) del punto desde el que se hincha la tinta, hacia dentro del tubo.</summary>
            private const float HinchadoDesde = 4f;

            private void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 ca, Vector3 cb, Vector3 cc, Vector3 fuera)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-14f) return;
                if (Vector3.Dot(normal, fuera) < 0f)
                {
                    (b, c) = (c, b);
                    (cb, cc) = (cc, cb);
                    normal = -normal;
                }
                normal.Normalize();
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c);
                _n.Add(normal); _n.Add(normal); _n.Add(normal);
                _c.Add(ca); _c.Add(cb); _c.Add(cc);
                _col.Add(Blanco); _col.Add(Blanco); _col.Add(Blanco);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            }

            /// <summary>Tubo de <paramref name="lados"/> caras a lo largo de un eje (cerrado o abierto, sin tapas).</summary>
            public void Tubo(IList<Vector3> eje, Vector3 binormal, bool cerrado, float radio, int lados)
            {
                int n = eje.Count;
                var dirs = new Vector3[n, lados];
                for (int i = 0; i < n; i++)
                {
                    Vector3 antes = eje[cerrado ? (i - 1 + n) % n : Mathf.Max(0, i - 1)];
                    Vector3 despues = eje[cerrado ? (i + 1) % n : Mathf.Min(n - 1, i + 1)];
                    Vector3 tangente = (despues - antes).normalized;
                    Vector3 normal = Vector3.Cross(tangente, binormal).normalized;
                    Vector3 arriba = Vector3.Cross(normal, tangente).normalized;
                    for (int k = 0; k < lados; k++)
                    {
                        // Media cara de desfase: una cara queda plana arriba y la silueta no parpadea al girar.
                        float a = (k + 0.5f) * Mathf.PI * 2f / lados;
                        dirs[i, k] = Mathf.Cos(a) * normal + Mathf.Sin(a) * arriba;
                    }
                }
                int tramos = cerrado ? n : n - 1;
                float hacia = radio * HinchadoDesde;
                for (int i = 0; i < tramos; i++)
                {
                    int j = (i + 1) % n;
                    for (int k = 0; k < lados; k++)
                    {
                        int k2 = (k + 1) % lados;
                        Vector3 a = eje[i] + dirs[i, k] * radio, b = eje[j] + dirs[j, k] * radio;
                        Vector3 c = eje[j] + dirs[j, k2] * radio, d = eje[i] + dirs[i, k2] * radio;
                        Vector3 ca = eje[i] - dirs[i, k] * hacia, cb = eje[j] - dirs[j, k] * hacia;
                        Vector3 cc = eje[j] - dirs[j, k2] * hacia, cd = eje[i] - dirs[i, k2] * hacia;
                        Vector3 fuera = dirs[i, k] + dirs[j, k] + dirs[j, k2] + dirs[i, k2];
                        Tri(a, b, c, ca, cb, cc, fuera);
                        Tri(a, c, d, ca, cc, cd, fuera);
                    }
                }
            }

            /// <summary>Añade una malla de caras planas (de MallaCel) con la tinta hinchada desde <paramref name="centroTinta"/>.</summary>
            public void Anadir(Mesh malla, Vector3 centroTinta)
            {
                Vector3[] v = malla.vertices;
                Vector3[] n = malla.normals;
                int[] t = malla.triangles;
                int base0 = _v.Count;
                for (int i = 0; i < v.Length; i++)
                {
                    _v.Add(v[i]);
                    _n.Add(i < n.Length ? n[i] : Vector3.up);
                    _c.Add(centroTinta);
                    _col.Add(Blanco);
                }
                foreach (int i in t) _t.Add(base0 + i);
                Object.DestroyImmediate(malla);
            }

            public Mesh Crear(string nombre)
            {
                var mesh = new Mesh { name = nombre };
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetUVs(1, _c);
                mesh.SetColors(_col);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
