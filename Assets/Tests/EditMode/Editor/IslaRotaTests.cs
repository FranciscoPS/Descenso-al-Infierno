using System;
using System.Collections.Generic;
using DescensoCartas3D.EditorTools;
using DescensoCartas3D.Entorno;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// La isla partida en 3D (DAI-31): la malla generada cubre la losa sin huecos ni triángulos del revés en ningún estado,
    /// cada rama fina es una hendidura de verdad que se abre con su grieta, todas las cintas van en el fondo de su
    /// hendidura, cada hendidura se abre solo detrás de la punta de su grieta, una etapa que se salta queda aplicada al
    /// momento, solo ceden los trozos libres y las casillas y el Juez siguen sobre suelo firme y quieto con la isla rota del
    /// todo.
    /// </summary>
    public class IslaRotaTests
    {
        // Las casillas del tablero de MesaAuto (Tablero/Seccion_Abajo, _Izquierda y _Derecha, 3 × 2 cada una): centro en
        // el suelo de la isla y medio tamaño, el de sus Renderers.
        private const float PasoCasillas = 1.2f;
        private const float PrimeraFila = 2.4f;
        private static readonly Vector2 MedioTamanoCasilla = new Vector2(0.407f, 0.473f);
        /// <summary>Lo que se acepta que una hendidura roce el borde de una casilla (la placa no se mueve y la tapa).</summary>
        private const float RoceCasilla = 0.1f;
        /// <summary>Por dentro de las esquinas del Juez, que es donde nacen las grietas.</summary>
        private const float DentroDelJuez = 0.05f;
        /// <summary>Muestras por lado de cada rectángulo.</summary>
        private const int Muestras = 9;
        private const float Eps = 1e-4f;
        /// <summary>Lo menos que va una cinta por debajo de la losa: en el fondo de su hendidura, no dibujada encima.</summary>
        private const float HondoMinimo = 0.5f;
        /// <summary>Un trozo que cedió del todo bajó al menos esto de su hundimiento (un labio que se abre junto al pivote
        /// sube unos milímetros al inclinarse).</summary>
        private const float CasiTodo = 0.9f;
        /// <summary>Basta para que ambas etapas terminen y los bloques caigan del todo.</summary>
        private const float HastaElFinal = 10f;

        private static IslaRotaGeometria.Resultado _geometria;
        private static Vector3[] _base;
        private static Vector4[] _grietaVertice, _desplazamiento;
        private static int[] _celdaVertice, _losa;

        private readonly List<GameObject> _creados = new List<GameObject>();
        private readonly List<IslaRota> _islas = new List<IslaRota>();

        [OneTimeSetUp]
        public void ConstruirUnaVez()
        {
            // Construirla cuesta (triangula cada tapa en varios estados): una vez para todos los tests, que no la cambian.
            _geometria = IslaRotaGeometria.Construir();
            Mesh malla = _geometria.Malla;
            _base = malla.vertices;
            var cuatro = new List<Vector4>();
            malla.GetUVs(1, cuatro);
            _grietaVertice = cuatro.ToArray();
            cuatro.Clear();
            malla.GetUVs(2, cuatro);
            _desplazamiento = cuatro.ToArray();
            var dos = new List<Vector2>();
            malla.GetUVs(3, dos);
            _celdaVertice = new int[dos.Count];
            for (int i = 0; i < dos.Count; i++) _celdaVertice[i] = Mathf.RoundToInt(dos[i].x);
            _losa = malla.GetTriangles(0);
        }

        [OneTimeTearDown]
        public void SoltarLaMalla()
        {
            if (_geometria != null && _geometria.Malla != null) Object.DestroyImmediate(_geometria.Malla);
            _geometria = null;
        }

        [TearDown]
        public void Limpiar()
        {
            // Restablecer suelta las copias de la malla que hizo la isla al romperse.
            foreach (IslaRota isla in _islas) if (isla != null) isla.Restablecer();
            foreach (GameObject go in _creados) if (go != null) Object.DestroyImmediate(go);
            _islas.Clear();
            _creados.Clear();
        }

        // ================================================================== la malla

        [Test]
        public void Construir_EveryTestState_LeavesNoGapsOverlapsOrFlippedTriangles()
        {
            // Act: la construcción (en OneTimeSetUp). Avisa de celdas que faltan o salen partidas, líneas que se cruzan y
            // tapas con triángulos que faltan o se dan la vuelta en cualquiera de sus estados de prueba (cerrada, abierta,
            // a medias, la fase 2 y cada avance de las dos etapas).

            // Assert
            Assert.That(_geometria.Avisos, Is.Empty);
        }

        [Test]
        public void Construir_ClosedSlab_IsTheWholeFlatSlab()
        {
            // Arrange
            float entera = 16f * Arte.Losa.Radio * Arte.Losa.Radio * Mathf.Tan(Mathf.PI / 16f);
            Vector3[] normales = _geometria.Malla.normals;
            int fueraDeLaLosa = 0;

            // Act
            foreach (int i in _losa)
                if (Mathf.Abs(_base[i].y - IslaRota.AlturaLosa) > Eps || Vector3.Dot(normales[i], Vector3.up) < 1f - Eps) fueraDeLaLosa++;

            // Assert
            Assert.That(_geometria.AreaLosa, Is.EqualTo(entera).Within(1e-3f));
            Assert.That(fueraDeLaLosa, Is.Zero, "Vértices de la losa fuera de su altura o sin mirar arriba.");
        }

        [Test]
        public void Particion_EveryPointOfTheSlab_FallsInExactlyOneCell()
        {
            // Arrange
            Vector2[][] celdas = _geometria.Celdas.Poligonos;
            float radio = Arte.Losa.Radio;
            var malos = new List<Vector2>();

            // Act
            for (float x = -radio; x <= radio; x += 0.1f)
            for (float z = -radio; z <= radio; z += 0.1f)
            {
                var p = new Vector2(x, z);
                if (!DentroDeLaLosa(p)) continue;
                int en = 0;
                foreach (Vector2[] celda in celdas) if (celda != null && IslaRotaGeometria.Dentro(celda, p)) en++;
                // Justo sobre una línea puede contar en dos o en ninguna: eso no es un hueco.
                if (en != 1 && DistanciaALasCeldas(celdas, p) > 1e-3f) malos.Add(p);
            }

            // Assert
            Assert.That(malos, Is.Empty, "Puntos de la losa sin celda o en dos.");
        }

        [Test]
        public void Particion_SlotsAndJudge_RestOnTheStillCell()
        {
            // Arrange
            var fuera = new List<string>();

            // Act
            foreach (Rect casilla in Casillas())
                foreach (Vector2 p in Puntos(casilla))
                    if (_geometria.Celdas.CeldaEn(p) != IslaRotaGeometria.Quieta) fuera.Add("casilla " + casilla.center);
            foreach (Vector2 p in Puntos(PieDelJuez()))
                if (_geometria.Celdas.CeldaEn(p) != IslaRotaGeometria.Quieta) fuera.Add("Juez " + p);

            // Assert
            Assert.That(fuera, Is.Empty, "Casillas o Juez sobre un trozo que se mueve.");
        }

        [Test]
        public void CesionesPorDefecto_EachStage_MovesOnlyItsFreePieces()
        {
            // Arrange
            var trozos = new HashSet<string>();
            foreach (IslaRota.Trozo trozo in _geometria.Trozos) trozos.Add(trozo.nombre);

            // Act
            string[] fase2 = Nombres(IslaRotaBuilder.CesionesPorDefecto(new EscaladaJuez.Etapa { disparo = DisparoEtapa.FaseDelJuez }));
            string[] vida25 = Nombres(IslaRotaBuilder.CesionesPorDefecto(new EscaladaJuez.Etapa { disparo = DisparoEtapa.VidaDelJuez }));

            // Assert
            Assert.That(fase2, Is.EquivalentTo(new[] { IslaRotaGeometria.TrozoDetrasIzquierda, IslaRotaGeometria.TrozoDetrasDerecha }));
            Assert.That(vida25, Is.EquivalentTo(new[] { IslaRotaGeometria.TrozoEsquinaIzquierda, IslaRotaGeometria.TrozoEsquinaDerecha, IslaRotaGeometria.TrozoAtras }));
            Assert.That(trozos, Is.SupersetOf(fase2), "La fase 2 nombra un trozo que no existe.");
            Assert.That(trozos, Is.SupersetOf(vida25), "El 25 % nombra un trozo que no existe.");
            Assert.That(_geometria.CeldasIsla[IslaRotaGeometria.Quieta].trozo, Is.EqualTo(-1), "La celda quieta no puede ceder.");
        }

        [Test]
        public void MallaGrieta_FromTheBlockBreakToTheRim_TheWholeRibbonGoesWithTheBlock()
        {
            // Arrange
            var malas = new List<string>();

            foreach (VfxVolumenBuilder.LineaGrieta linea in VfxVolumenBuilder.LineasIsla())
            {
                // Act
                Mesh cinta = VfxVolumenBuilder.MallaGrieta(linea, _geometria.Celdas);
                try
                {
                    Vector3[] v = cinta.vertices;
                    var uv = new List<Vector2>();
                    var celdas = new List<Vector2>();
                    cinta.GetUVs(0, uv);
                    cinta.GetUVs(1, celdas);
                    int bloque = IslaRotaGeometria.PrimerBloque + linea.Indice;
                    Vector2 rotura = _geometria.Celdas.Roturas[linea.Indice];

                    // Cada cinta va por pares (un vértice por lado). Las de las ramas van enteras con su trozo: aquí no cuentan.
                    float desde = float.MaxValue;
                    bool pasaPorLaRotura = false;
                    for (int i = 0; i + 1 < v.Length; i += 2)
                    {
                        if (EsRama(celdas[i])) continue;
                        bool a = Mathf.RoundToInt(celdas[i].x) == bloque, b = Mathf.RoundToInt(celdas[i + 1].x) == bloque;
                        if (a != b) malas.Add($"grieta {linea.Indice}: un lado con el bloque y el otro no en u = {uv[i].x:F3}");
                        if (!a || uv[i].x > desde) continue;
                        desde = uv[i].x;
                        pasaPorLaRotura = IslaRotaGeometria.DistanciaASegmento(rotura, new Vector2(v[i].x, v[i].z), new Vector2(v[i + 1].x, v[i + 1].z)) < Eps;
                    }
                    if (desde == float.MaxValue) { malas.Add($"grieta {linea.Indice}: ningún tramo va con su bloque"); continue; }
                    if (!pasaPorLaRotura) malas.Add($"grieta {linea.Indice}: el tramo del bloque no empieza en la rotura");
                    for (int i = 0; i + 1 < v.Length; i += 2)
                    {
                        if (EsRama(celdas[i])) continue;
                        bool conElBloque = Mathf.RoundToInt(celdas[i].x) == bloque;
                        if (uv[i].x > desde + 1e-5f && !conElBloque) malas.Add($"grieta {linea.Indice}: en u = {uv[i].x:F3}, pasada la rotura, no va con el bloque");
                        if (uv[i].x < desde - 1e-5f && conElBloque) malas.Add($"grieta {linea.Indice}: en u = {uv[i].x:F3}, antes de la rotura, va con el bloque");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(cinta);
                }
            }

            // Assert: al caer el bloque no queda cinta colgando en la muesca, ni estirada hasta él.
            Assert.That(malas, Is.Empty);
        }

        [Test]
        public void MallaGrieta_EveryRibbonIncludingTheBranches_LiesAtTheBottomOfItsCrevice()
        {
            // Arrange
            int verticesDeRamas = 0, arriba = 0;
            string ejemplo = null;

            foreach (VfxVolumenBuilder.LineaGrieta linea in VfxVolumenBuilder.LineasIsla())
            {
                // Act
                Mesh cinta = VfxVolumenBuilder.MallaGrieta(linea, _geometria.Celdas);
                try
                {
                    Vector3[] v = cinta.vertices;
                    var celdas = new List<Vector2>();
                    cinta.GetUVs(1, celdas);
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (EsRama(celdas[i])) verticesDeRamas++;
                        if (v[i].y <= IslaRota.AlturaLosa - HondoMinimo) continue;
                        arriba++;
                        ejemplo ??= $"grieta {linea.Indice}{(EsRama(celdas[i]) ? " (rama)" : "")} en {v[i]}";
                    }
                }
                finally
                {
                    Object.DestroyImmediate(cinta);
                }
            }

            // Assert: nada queda dibujado sobre la losa; cada cinta se ve por la abertura de su hendidura.
            Assert.That(verticesDeRamas, Is.GreaterThan(0), "Las cintas no traen ninguna rama.");
            Assert.That(arriba, Is.Zero, $"Vértices de cinta sobre la losa, en vez de en el fondo de su hendidura (el primero: {ejemplo}).");
        }

        [Test]
        public void Construir_EveryBranch_IsACreviceThatOpensWithItsCrack()
        {
            // Arrange
            var sinHendidura = new List<string>();
            int ramas = 0;

            // Act: en cada punto de cada rama, menos la punta (que no se abre), la losa tiene sus dos labios: vértices que se
            // apartan al abrirse la grieta de la que nace.
            foreach (VfxVolumenBuilder.LineaGrieta linea in VfxVolumenBuilder.LineasIsla())
            for (int r = 0; r < linea.Ramas.Count; r++)
            {
                ramas++;
                List<Vector2> puntos = linea.Ramas[r].Puntos;
                for (int p = 0; p < puntos.Count - 1; p++)
                    if (LabiosEn(puntos[p], linea.Indice) < 2) sinHendidura.Add($"rama {linea.Indice}.{r}, punto {p} en {puntos[p]}");
            }

            // Assert
            Assert.That(ramas, Is.GreaterThan(0), "La isla no tiene ramas.");
            Assert.That(sinHendidura, Is.Empty, "Puntos de rama sin hendidura en la losa: la rama va dibujada, no partida.");
        }

        // ================================================================== la isla al romperse

        [Test]
        public void Abrir_TipHalfway_OpensTheCreviceOnlyBehindTheTip()
        {
            // Arrange
            IslaRota isla = CrearIsla(out Renderer[] grietas);
            const int k = 2;
            const float punta = 0.5f;
            const float cabeza = 0.035f;  // el borde blando de la punta, el del shader de la grieta
            int delante = 0, detras = 0, malos = 0;

            // Act
            isla.Abrir(grietas[k], punta, 1f);
            isla.Avanzar(0f);
            Vector3[] ahora = isla.VerticesActuales;

            // Assert
            for (int i = 0; i < _base.Length; i++)
            {
                Vector4 g = _grietaVertice[i], d = _desplazamiento[i];
                Vector3 movido = ahora[i] - _base[i];
                // Cada lado de la grieta k en el vértice se abre del todo detrás de la punta y nada delante. Donde nace una
                // rama, los dos lados son de k (la rama se abre con su madre): se suman.
                var esperado = Vector2.zero;
                int lados = 0, abiertos = 0;
                bool enLaCabeza = false;
                for (int lado = 0; lado < 2; lado++)
                {
                    if (Mathf.RoundToInt(lado == 0 ? g.x : g.z) != k) continue;
                    lados++;
                    float u = lado == 0 ? g.y : g.w;
                    if (u >= punta) continue;
                    if (u > punta - cabeza) { enLaCabeza = true; continue; }
                    abiertos++;
                    esperado += lado == 0 ? new Vector2(d.x, d.y) : new Vector2(d.z, d.w);
                }
                if (enLaCabeza) continue;
                if (abiertos == 0)
                {
                    if (lados > 0) delante++;
                    if (movido.sqrMagnitude > Eps * Eps) malos++;
                    continue;
                }
                detras++;
                if ((new Vector2(movido.x, movido.z) - esperado).magnitude > Eps || Mathf.Abs(movido.y) > Eps) malos++;
            }
            Assert.That(delante, Is.GreaterThan(0), "La grieta no tiene vértices por delante de la punta.");
            Assert.That(detras, Is.GreaterThan(0), "La grieta no tiene vértices por detrás de la punta.");
            Assert.That(malos, Is.Zero, "Vértices que se movieron por delante de la punta, o que no se abrieron del todo por detrás.");
        }

        [Test]
        public void Restablecer_AfterOpening_RendersTheSharedClosedMeshAgain()
        {
            // Arrange
            IslaRota isla = CrearIsla(out Renderer[] grietas);
            MeshFilter filtro = isla.GetComponent<MeshFilter>();
            isla.Abrir(grietas[0], 1.06f, 1f);
            isla.Ceder(IslaRotaGeometria.TrozoDetrasIzquierda, 0.12f, 6f);
            isla.Avanzar(0f);
            Assume.That(filtro.sharedMesh, Is.Not.SameAs(_geometria.Malla));

            // Act
            isla.Restablecer();

            // Assert: cerrada se dibuja la malla de siempre, no una copia.
            Assert.That(filtro.sharedMesh, Is.SameAs(_geometria.Malla));
        }

        [Test]
        public void Ceder_PieceUnderAFlame_LowersTheFlameWithTheFloorAndOnlyInHeight()
        {
            // Arrange
            IslaRota isla = CrearIsla(out _);
            int vertice = VerticeMasLejosDelPivote(IslaRotaGeometria.DetrasIzquierda, isla.trozos[0].pivote);
            var llama = new GameObject("Llama").transform;
            llama.SetParent(isla.transform, false);
            const float alturaLlama = 0.2f;
            Vector3 inicio = new Vector3(_base[vertice].x, alturaLlama, _base[vertice].z);
            llama.localPosition = inicio;
            isla.llamas = new[] { llama };
            isla.celdaDeLlama = new[] { IslaRotaGeometria.DetrasIzquierda };

            // Act
            isla.Ceder(IslaRotaGeometria.TrozoDetrasIzquierda, 0.12f, 6f);
            isla.Avanzar(0f);
            float bajaElSuelo = isla.VerticesActuales[vertice].y - IslaRota.AlturaLosa;

            // Assert
            Assert.That(bajaElSuelo, Is.LessThan(-0.12f + Eps));
            Assert.That(llama.localPosition.y - alturaLlama, Is.EqualTo(bajaElSuelo).Within(Eps));
            Assert.That(llama.localPosition.x, Is.EqualTo(inicio.x));
            Assert.That(llama.localPosition.z, Is.EqualTo(inicio.z));
        }

        [Test]
        public void EntrarEtapa_QuarterHealthBeforePhaseTwo_LeavesPhaseTwoBrokenAtOnce()
        {
            // Arrange
            IslaRota isla = CrearIsla(out Renderer[] grietas);
            EscaladaJuez escalada = CrearEscalada(isla, grietas);

            // Act: un golpe que deja al Juez al 25 % sin haber visto la segunda fase.
            escalada.EntrarEtapa(1);
            Vector3[] ahora = isla.VerticesActuales;

            // Assert: la fase 2 está como al final, al momento; la etapa del 25 % empieza cerrada.
            for (int k = 0; k < 5; k++)
            {
                Assert.That(isla.AperturaEn(k, 1f), Is.EqualTo(1f), $"La grieta {k} no quedó abierta.");
                Assert.That(Extension(ahora, IslaRotaGeometria.PrimerBloque + k), Is.LessThan(Eps), $"El bloque de la grieta {k} sigue en el borde.");
            }
            foreach (EscaladaJuez.Cesion cesion in escalada.etapas[0].ceden)
                Assert.That(LoMasAltoDelTrozo(ahora, cesion.trozo), Is.LessThan(IslaRota.AlturaLosa - CasiTodo * cesion.hundimiento), $"{cesion.trozo} no cedió del todo.");
            for (int k = 5; k < IslaRotaGeometria.NumGrietas; k++)
                Assert.That(isla.AperturaEn(k, 0f), Is.Zero, $"La grieta {k} del 25 % no empezó cerrada.");
        }

        [Test]
        public void Avanzar_BothStagesPlayedOut_EveryRimBlockFallsAndNothingKeepsMoving()
        {
            // Arrange
            IslaRota isla = CrearIsla(out Renderer[] grietas);
            EscaladaJuez escalada = CrearEscalada(isla, grietas);

            // Act
            RomperDelTodo(escalada);
            Vector3[] ahora = isla.VerticesActuales;

            // Assert
            for (int k = 0; k < IslaRotaGeometria.NumGrietas; k++)
            {
                Assert.That(isla.AperturaEn(k, 1f), Is.EqualTo(1f), $"La grieta {k} no quedó abierta.");
                Assert.That(Extension(ahora, IslaRotaGeometria.PrimerBloque + k), Is.LessThan(Eps), $"El bloque de la grieta {k} no cayó.");
            }
            foreach (EscaladaJuez.Etapa etapa in escalada.etapas)
            foreach (EscaladaJuez.Cesion cesion in etapa.ceden)
                Assert.That(LoMasAltoDelTrozo(ahora, cesion.trozo), Is.LessThan(IslaRota.AlturaLosa - CasiTodo * cesion.hundimiento), $"{cesion.trozo} no cedió del todo.");
            Assert.That(isla.Animando, Is.False);
        }

        [Test]
        public void Avanzar_BothStagesPlayedOut_SlotsAndJudgeKeepSolidStillGround()
        {
            // Arrange
            IslaRota isla = CrearIsla(out Renderer[] grietas);
            EscaladaJuez escalada = CrearEscalada(isla, grietas);
            var huecos = new List<string>();

            // Act
            RomperDelTodo(escalada);
            List<Vector3[]> suelo = SueloQuieto(isla.VerticesActuales);
            foreach (Rect casilla in Casillas())
            {
                // La hendidura puede rozar el borde de una casilla (la placa no se mueve y la tapa), no meterse bajo la carta.
                Rect carta = Rect.MinMaxRect(casilla.xMin + RoceCasilla, casilla.yMin + RoceCasilla, casilla.xMax - RoceCasilla, casilla.yMax - RoceCasilla);
                foreach (Vector2 p in Puntos(carta)) if (!Sobre(suelo, p)) huecos.Add("casilla " + casilla.center + " en " + p);
            }
            foreach (Vector2 p in Puntos(PieDelJuez())) if (!Sobre(suelo, p)) huecos.Add("Juez en " + p);

            // Assert
            Assert.That(huecos, Is.Empty, "Puntos bajo una casilla o el Juez sin suelo quieto debajo.");
        }

        // ================================================================== ayudas

        /// <summary>Un vértice de la cinta de una rama: MallaGrieta les pone UV2.y = 1.</summary>
        private static bool EsRama(Vector2 celda) => celda.y > 0.5f;

        /// <summary>Cuántos vértices de arriba de la losa hay en <paramref name="p"/> que se apartan al abrirse la grieta <paramref name="k"/>.</summary>
        private static int LabiosEn(Vector2 p, int k)
        {
            int labios = 0;
            for (int i = 0; i < _base.Length; i++)
            {
                if (Mathf.Abs(_base[i].y - IslaRota.AlturaLosa) > Eps) continue;
                if ((new Vector2(_base[i].x, _base[i].z) - p).sqrMagnitude > Eps * Eps) continue;
                Vector4 g = _grietaVertice[i], d = _desplazamiento[i];
                bool primero = Mathf.RoundToInt(g.x) == k && new Vector2(d.x, d.y).sqrMagnitude > Eps * Eps;
                bool segundo = Mathf.RoundToInt(g.z) == k && new Vector2(d.z, d.w).sqrMagnitude > Eps * Eps;
                if (primero || segundo) labios++;
            }
            return labios;
        }

        private IslaRota CrearIsla(out Renderer[] grietas)
        {
            var go = new GameObject("IslaRota (test)");
            _creados.Add(go);
            go.AddComponent<MeshFilter>().sharedMesh = _geometria.Malla;
            go.AddComponent<MeshRenderer>();
            var isla = go.AddComponent<IslaRota>();
            _islas.Add(isla);
            grietas = new Renderer[IslaRotaGeometria.NumGrietas];
            for (int k = 0; k < grietas.Length; k++)
            {
                var cinta = new GameObject("Grieta_" + k);
                cinta.transform.SetParent(go.transform, false);
                grietas[k] = cinta.AddComponent<MeshRenderer>();
            }
            isla.grietas = grietas;
            isla.trozos = _geometria.Trozos;
            isla.bloques = _geometria.Bloques;
            isla.celdas = _geometria.CeldasIsla;
            return isla;
        }

        /// <summary>Las dos etapas del Juez, con las cesiones que pone el instalador: 0–4 en la fase 2 y 5–9 al 25 %.</summary>
        private EscaladaJuez CrearEscalada(IslaRota isla, Renderer[] grietas)
        {
            var go = new GameObject("EscaladaJuez (test)");
            _creados.Add(go);
            var escalada = go.AddComponent<EscaladaJuez>();
            escalada.isla = isla;
            escalada.etapas = new[] { Etapa(DisparoEtapa.FaseDelJuez, grietas, 0), Etapa(DisparoEtapa.VidaDelJuez, grietas, 5) };
            return escalada;
        }

        private static EscaladaJuez.Etapa Etapa(DisparoEtapa disparo, Renderer[] grietas, int primera)
        {
            var etapa = new EscaladaJuez.Etapa { disparo = disparo, grietas = new Renderer[5] };
            Array.Copy(grietas, primera, etapa.grietas, 0, 5);
            etapa.ceden = IslaRotaBuilder.CesionesPorDefecto(etapa);
            return etapa;
        }

        private static void RomperDelTodo(EscaladaJuez escalada)
        {
            escalada.EntrarEtapa(0);
            escalada.Avanzar(HastaElFinal);
            escalada.EntrarEtapa(1);
            escalada.Avanzar(HastaElFinal);
        }

        private static IEnumerable<Rect> Casillas()
        {
            // Abajo (delante del Juez): tres columnas y dos filas hacia el jugador. Izquierda y derecha: dos columnas hacia
            // fuera y tres filas.
            for (int col = -1; col <= 1; col++)
            for (int fila = 0; fila < 2; fila++)
                yield return Casilla(col * PasoCasillas, -(PrimeraFila + fila * PasoCasillas));
            for (int lado = -1; lado <= 1; lado += 2)
            for (int col = 0; col < 2; col++)
            for (int fila = -1; fila <= 1; fila++)
                yield return Casilla(lado * (PrimeraFila + col * PasoCasillas), fila * PasoCasillas);
        }

        private static Rect Casilla(float x, float z) =>
            new Rect(x - MedioTamanoCasilla.x, z - MedioTamanoCasilla.y, 2f * MedioTamanoCasilla.x, 2f * MedioTamanoCasilla.y);

        /// <summary>El pie del Juez: las grietas 0–3 nacen en sus cuatro esquinas.</summary>
        private static Rect PieDelJuez()
        {
            List<VfxVolumenBuilder.LineaGrieta> lineas = VfxVolumenBuilder.LineasIsla();
            Vector2 min = lineas[0].Puntos[0], max = min;
            for (int k = 1; k < 4; k++)
            {
                min = Vector2.Min(min, lineas[k].Puntos[0]);
                max = Vector2.Max(max, lineas[k].Puntos[0]);
            }
            return Rect.MinMaxRect(min.x + DentroDelJuez, min.y + DentroDelJuez, max.x - DentroDelJuez, max.y - DentroDelJuez);
        }

        private static IEnumerable<Vector2> Puntos(Rect r)
        {
            for (int i = 0; i < Muestras; i++)
            for (int j = 0; j < Muestras; j++)
                yield return new Vector2(Mathf.Lerp(r.xMin, r.xMax, i / (Muestras - 1f)), Mathf.Lerp(r.yMin, r.yMax, j / (Muestras - 1f)));
        }

        private static bool DentroDeLaLosa(Vector2 p)
        {
            // El polígono de 16 lados de la losa: la normal de cada lado mira a 22,5° · i.
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                if (p.x * Mathf.Cos(a) + p.y * Mathf.Sin(a) > Arte.Losa.Radio - 0.01f) return false;
            }
            return true;
        }

        private static float DistanciaALasCeldas(Vector2[][] celdas, Vector2 p)
        {
            float d = float.MaxValue;
            foreach (Vector2[] celda in celdas)
            {
                if (celda == null) continue;
                for (int i = 0, j = celda.Length - 1; i < celda.Length; j = i++)
                    d = Mathf.Min(d, IslaRotaGeometria.DistanciaASegmento(p, celda[j], celda[i]));
            }
            return d;
        }

        /// <summary>Los triángulos de la losa de la celda quieta, como están ahora.</summary>
        private static List<Vector3[]> SueloQuieto(Vector3[] ahora)
        {
            var suelo = new List<Vector3[]>();
            for (int t = 0; t < _losa.Length; t += 3)
            {
                int a = _losa[t], b = _losa[t + 1], c = _losa[t + 2];
                if (_celdaVertice[a] != IslaRotaGeometria.Quieta || _celdaVertice[b] != IslaRotaGeometria.Quieta || _celdaVertice[c] != IslaRotaGeometria.Quieta) continue;
                suelo.Add(new[] { ahora[a], ahora[b], ahora[c] });
            }
            return suelo;
        }

        /// <summary>Hay suelo quieto bajo el punto, a la altura de la losa.</summary>
        private static bool Sobre(List<Vector3[]> suelo, Vector2 p)
        {
            foreach (Vector3[] t in suelo)
            {
                Vector2 a = new Vector2(t[0].x, t[0].z), b = new Vector2(t[1].x, t[1].z), c = new Vector2(t[2].x, t[2].z);
                double s1 = IslaRotaGeometria.Orientacion(a, b, p), s2 = IslaRotaGeometria.Orientacion(b, c, p), s3 = IslaRotaGeometria.Orientacion(c, a, p);
                bool dentro = (s1 >= -1e-9 && s2 >= -1e-9 && s3 >= -1e-9) || (s1 <= 1e-9 && s2 <= 1e-9 && s3 <= 1e-9);
                if (!dentro) continue;
                if (Mathf.Abs(t[0].y - IslaRota.AlturaLosa) < Eps && Mathf.Abs(t[1].y - IslaRota.AlturaLosa) < Eps && Mathf.Abs(t[2].y - IslaRota.AlturaLosa) < Eps) return true;
            }
            return false;
        }

        /// <summary>Lo más alto que queda la losa de las celdas que mueve ese trozo (por sí o con el que lo lleva).</summary>
        private float LoMasAltoDelTrozo(Vector3[] ahora, string nombre)
        {
            int trozo = Array.FindIndex(_geometria.Trozos, t => t.nombre == nombre);
            Assume.That(trozo, Is.GreaterThanOrEqualTo(0), "No hay trozo " + nombre);
            float alto = float.MinValue;
            foreach (int i in _losa)
            {
                int celda = _celdaVertice[i];
                if (celda >= IslaRotaGeometria.PrimerBloque || !LoMueve(trozo, _geometria.CeldasIsla[celda].trozo)) continue;
                alto = Mathf.Max(alto, ahora[i].y);
            }
            Assume.That(alto, Is.GreaterThan(float.MinValue), "El trozo " + nombre + " no tiene losa.");
            return alto;
        }

        private static bool LoMueve(int trozo, int deLaCelda)
        {
            for (int t = deLaCelda, vueltas = 0; t >= 0 && vueltas < 8; t = _geometria.Trozos[t].padre, vueltas++)
                if (t == trozo) return true;
            return false;
        }

        /// <summary>Tamaño de la caja que ocupan ahora los vértices de una celda: cero si se encogió hasta desaparecer.</summary>
        private static float Extension(Vector3[] ahora, int celda)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            int n = 0;
            for (int i = 0; i < ahora.Length; i++)
            {
                if (_celdaVertice[i] != celda) continue;
                min = Vector3.Min(min, ahora[i]);
                max = Vector3.Max(max, ahora[i]);
                n++;
            }
            Assume.That(n, Is.GreaterThan(0), "La celda " + celda + " no tiene vértices.");
            return (max - min).magnitude;
        }

        private static int VerticeMasLejosDelPivote(int celda, Vector3 pivote)
        {
            int mejor = -1;
            float lejos = -1f;
            foreach (int i in _losa)
            {
                if (_celdaVertice[i] != celda) continue;
                float d = (new Vector2(_base[i].x, _base[i].z) - new Vector2(pivote.x, pivote.z)).sqrMagnitude;
                if (d > lejos) { lejos = d; mejor = i; }
            }
            Assume.That(mejor, Is.GreaterThanOrEqualTo(0), "La celda " + celda + " no tiene losa.");
            return mejor;
        }

        private static string[] Nombres(EscaladaJuez.Cesion[] cesiones) => Array.ConvertAll(cesiones, c => c.trozo);
    }
}
