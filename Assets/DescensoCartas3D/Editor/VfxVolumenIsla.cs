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
        /// <summary>Altura de las grietas: un pelo sobre la losa (que está en y = -0,03).</summary>
        private const float AlturaGrieta = -0.024f;
        /// <summary>
        /// Las ramas van por debajo de la grieta de la que nacen: donde se solapan, la principal las tapa siempre (a la
        /// misma altura, las dos se peleaban por el mismo píxel y parpadeaban).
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

        private readonly struct GrietaIsla
        {
            public readonly Vector2 Desde, Hasta;
            public readonly int Semilla;
            public readonly float Ancho;
            public GrietaIsla(Vector2 desde, Vector2 hasta, int semilla, float ancho) { Desde = desde; Hasta = hasta; Semilla = semilla; Ancho = ancho; }
        }

        // Desde las esquinas de la losa del Juez hacia el borde por el suelo libre: las dos diagonales de delante (entre la
        // sección de abajo y las de los lados), las dos de atrás y una detrás del Juez. En coordenadas de la isla (X, Z).
        private static readonly GrietaIsla[] GrietasIsla =
        {
            new GrietaIsla(new Vector2(-0.6f, -0.85f), new Vector2(-3.98f, -3.96f), 11, 0.27f),
            new GrietaIsla(new Vector2(0.6f, -0.85f), new Vector2(3.98f, -3.96f), 23, 0.27f),
            new GrietaIsla(new Vector2(-0.55f, 1.0f), new Vector2(-3.12f, 4.64f), 37, 0.24f),
            new GrietaIsla(new Vector2(0.55f, 1.0f), new Vector2(3.18f, 4.6f), 41, 0.24f),
            new GrietaIsla(new Vector2(0.05f, 1.05f), new Vector2(-0.3f, 5.58f), 53, 0.2f),
        };

        // El derrumbe del 25 %: grietas a otros puntos del borde, desde los lados de fuera de las secciones laterales, desde
        // media grieta de delante hacia los costados de delante, y una detrás.
        private static readonly GrietaIsla[] GrietasDerrumbe =
        {
            new GrietaIsla(new Vector2(-4.15f, 0.35f), new Vector2(-5.6f, -0.15f), 61, 0.22f),
            new GrietaIsla(new Vector2(4.15f, -0.35f), new Vector2(5.6f, 0.2f), 67, 0.22f),
            new GrietaIsla(new Vector2(-2.55f, -2.6f), new Vector2(-2.95f, -4.75f), 71, 0.2f),
            new GrietaIsla(new Vector2(2.55f, -2.6f), new Vector2(2.95f, -4.75f), 73, 0.2f),
            new GrietaIsla(new Vector2(-0.2f, 3.2f), new Vector2(1.9f, 5.26f), 79, 0.18f),
        };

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
            for (int i = 0; i < GrietasIsla.Length; i++)
            {
                GrietaIsla g = GrietasIsla[i];
                GuardarMalla("Vfx_Grieta_Isla_" + i, () => MallaGrieta(g));
            }
            for (int i = 0; i < GrietasDerrumbe.Length; i++)
            {
                GrietaIsla g = GrietasDerrumbe[i];
                GuardarMalla("Vfx_Grieta_Isla_" + (GrietasIsla.Length + i), () => MallaGrieta(g));
            }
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
        /// Una grieta: cinta en zigzag tumbada sobre la losa, estrecha junto al Juez y ancha donde rompe el borde, con dos
        /// ramas finas y puntiagudas. UV.x recorre la grieta (la rama sigue la cuenta desde donde nace, sin pasar de 1) y UV.y
        /// cruza de un borde a otro (-1..1). En coordenadas de la isla.
        /// </summary>
        private static Mesh MallaGrieta(GrietaIsla g)
        {
            var azar = new System.Random(g.Semilla);
            float R() => (float)azar.NextDouble() * 2f - 1f;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();

            Vector2 eje = g.Hasta - g.Desde;
            float largo = eje.magnitude;
            Vector2 dir = eje / largo;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            int tramos = Mathf.Max(6, Mathf.CeilToInt(largo / 0.32f));
            var puntos = new List<Vector2>();
            var anchos = new List<Vector2>();
            for (int i = 0; i <= tramos; i++)
            {
                float u = i / (float)tramos;
                // Zigzag: más fuerte en el medio, nulo en los extremos (empieza junto al Juez y acaba en el borde).
                float desvio = (i == 0 || i == tramos) ? 0f : R() * 0.17f * (1f - Mathf.Pow(2f * u - 1f, 2f));
                puntos.Add(g.Desde + eje * u + perp * desvio);
                // Estrecha junto al Juez, ancha donde rompe el borde, y desigual: cada lado se abre a su manera.
                float ancho = g.Ancho * GrosorGrietas * (0.3f + 0.7f * Mathf.SmoothStep(0f, 1f, u / 0.32f)) * (1f - 0.15f * u);
                anchos.Add(new Vector2(ancho * (0.5f + 0.75f * (float)azar.NextDouble()), ancho * (0.5f + 0.75f * (float)azar.NextDouble())));
            }
            Cinta(puntos, anchos, 0f, 1f, AlturaGrieta, v, n, uv, tri);

            // Dos ramas: nacen a media grieta, salen en ángulo y acaban en punta.
            float[] nacen = { 0.42f, 0.7f };
            for (int r = 0; r < nacen.Length; r++)
            {
                int i0 = Mathf.Clamp(Mathf.RoundToInt(nacen[r] * tramos), 1, tramos - 1);
                Vector2 origen = puntos[i0];
                float lado = (r % 2 == 0 ? 1f : -1f) * (g.Semilla % 2 == 0 ? 1f : -1f);
                float angulo = (32f + 14f * (float)azar.NextDouble()) * lado * Mathf.Deg2Rad;
                Vector2 rumbo = new Vector2(dir.x * Mathf.Cos(angulo) - dir.y * Mathf.Sin(angulo), dir.x * Mathf.Sin(angulo) + dir.y * Mathf.Cos(angulo));
                float largoRama = 0.55f + 0.4f * (float)azar.NextDouble();
                Vector2 perpRama = new Vector2(-rumbo.y, rumbo.x);
                var ramaPuntos = new List<Vector2>();
                var ramaAnchos = new List<Vector2>();
                const int tramosRama = 4;
                float anchoNace = Mathf.Min(anchos[i0].x, anchos[i0].y) * 0.55f;
                for (int i = 0; i <= tramosRama; i++)
                {
                    float u = i / (float)tramosRama;
                    float desvio = (i == 0) ? 0f : R() * 0.07f;
                    ramaPuntos.Add(origen + rumbo * (largoRama * u) + perpRama * desvio);
                    float ancho = anchoNace * (1f - u);
                    ramaAnchos.Add(new Vector2(ancho, ancho));
                }
                float u0 = i0 / (float)tramos;
                Cinta(ramaPuntos, ramaAnchos, u0, Mathf.Min(1f, u0 + largoRama / largo), AlturaGrieta - BajadaRama, v, n, uv, tri);
            }

            var mesh = new Mesh { name = "Grieta" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Cinta plana a lo largo de una polilínea en XZ, con medio ancho por lado (izquierdo, derecho) en cada punto.</summary>
        private static void Cinta(List<Vector2> puntos, List<Vector2> anchos, float u0, float u1, float altura, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri)
        {
            int base0 = v.Count;
            for (int i = 0; i < puntos.Count; i++)
            {
                Vector2 antes = puntos[Mathf.Max(0, i - 1)], despues = puntos[Mathf.Min(puntos.Count - 1, i + 1)];
                Vector2 t = (despues - antes).normalized;
                Vector2 normal = new Vector2(-t.y, t.x);
                float u = Mathf.Lerp(u0, u1, i / (puntos.Count - 1f));
                Vector2 izquierda = puntos[i] + normal * anchos[i].x;
                Vector2 derecha = puntos[i] - normal * anchos[i].y;
                float y = altura + i * SubidaPorTramo;
                v.Add(new Vector3(izquierda.x, y, izquierda.y));
                v.Add(new Vector3(derecha.x, y, derecha.y));
                n.Add(Vector3.up);
                n.Add(Vector3.up);
                uv.Add(new Vector2(u, 1f));
                uv.Add(new Vector2(u, -1f));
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
