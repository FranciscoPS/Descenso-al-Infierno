using System;
using System.Collections.Generic;
using System.IO;
using DescensoCartas3D.Combat;
using DescensoCartas3D.Entorno;
using DescensoCartas3D.Vfx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Banco de pruebas de los efectos con volumen. Abre MesaAuto en modo edición, pone a los tres héroes en el tablero
    /// (Mago y Ahorcado en la fila de delante de la sección de abajo, el Golem detrás del Ahorcado), lanza cada momento
    /// del combate tal como lo hace el juego (los prefabs del catálogo y de los perfiles de héroe, con los tiempos de
    /// CombatPacing) y lo graba cuadro a cuadro con la cámara del juego, con su tinta y su acabado. Por prueba guarda una
    /// hoja de contacto (Logs/VfxBanco/&lt;prueba&gt;.png, a 12 cuadros por segundo si la prueba no pide más, recortada
    /// alrededor de la acción) y un cuadro grande del momento clave (&lt;prueba&gt;_clave.png). No guarda la escena.
    /// Batch: <c>-executeMethod DescensoCartas3D.EditorTools.VfxBanco.Grabar</c> (regenera antes los efectos con volumen)
    /// o <c>.GrabarSinRegenerar</c>; con <c>-vfxPruebas a,b</c> graba sólo esas pruebas.
    /// </summary>
    public static class VfxBanco
    {
        private const string Salida = "Logs/VfxBanco";
        private const string RutaEscena = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private const string RutaCatalogo = "Assets/DescensoCartas3D/Resources/Vfx/CatalogoVfx.asset";
        private const float Fps = 12f;
        private const int Columnas = 6;
        private const int AnchoTesela = 480, AltoTesela = 270;
        private const int AnchoRender = 1920, AltoRender = 1080;
        private static readonly int TiempoEvidenciaId = Shader.PropertyToID("_TiempoEvidencia");
        // Tiempos del juego por defecto (CombatPacingProfile): anticipación, vuelo, lanzamiento, aplicación de una transferencia.
        private const float Anticipacion = 0.7f, Vuelo = 0.5f, Lanzamiento = 1.5f, Transferencia = 0.6f;

        private sealed class Vivo
        {
            public GameObject Go;
            public ParticleSystem[] Sistemas;
            public VfxProyectil Proyectil;
            public VfxGiro[] Giros;
            public VfxCadenas[] Cadenas;
            public bool Empezado;
        }

        // La isla que se parte (prueba isla_fase2): su escalada y sus brasas se avanzan a mano, cuadro a cuadro.
        private static EscaladaJuez _escalada;
        private static ParticleSystem[] _sistemasEscalada = new ParticleSystem[0];

        /// <summary>Un mazo del Juez sobre su casilla (pruebas martillo): se posa a mano en cada cuadro.</summary>
        private sealed class Mazo
        {
            public MartilloJuez Pieza;
            public BoardSlot Casilla;
            public float Tiempo;
            public bool Golpeo;
        }

        private static readonly List<Mazo> Mazos = new List<Mazo>();

        private sealed class Paso
        {
            public float En;
            public Action Accion;
            public bool Hecho;
        }

        /// <summary>Desde qué segundo la hoja encuadra a quién (el encuadre sigue la acción: atacante, vuelo, objetivo).</summary>
        private sealed class Foco
        {
            public float En;
            public Transform[] Protagonistas;
            public float AnchoMinimo;
            public Rect Rect;
        }

        private sealed class Prueba
        {
            public string Nombre;
            public float Duracion;
            public float Clave;
            public float Fps = VfxBanco.Fps;
            public readonly List<Paso> Pasos = new List<Paso>();
            public readonly List<Foco> Focos = new List<Foco>();

            public Prueba A(float en, Action accion)
            {
                Pasos.Add(new Paso { En = en, Accion = accion });
                return this;
            }

            public Prueba Mira(float en, float anchoMinimo, params Transform[] protagonistas)
            {
                Focos.Add(new Foco { En = en, Protagonistas = protagonistas, AnchoMinimo = anchoMinimo });
                return this;
            }
        }

        private static readonly List<Vivo> Vivos = new List<Vivo>();
        private static VfxCatalogo _catalogo;

        /// <summary>Regenera los efectos con volumen desde el código y graba todas las pruebas (batch).</summary>
        public static void Grabar()
        {
            try
            {
                VfxVolumenBuilder.RegenerarBatch();
                GrabarTodo();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Graba lo que el proyecto tiene ahora, sin regenerar nada (batch).</summary>
        public static void GrabarSinRegenerar()
        {
            try
            {
                GrabarTodo();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/Descenso al Infierno/VFX/Volumen: grabar el banco de pruebas (Logs/VfxBanco)")]
        public static void GrabarMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string activa = SceneManager.GetActiveScene().path;
            GrabarTodo();
            if (!string.IsNullOrEmpty(activa) && File.Exists(activa)) EditorSceneManager.OpenScene(activa, OpenSceneMode.Single);
            EditorUtility.RevealInFinder(Salida);
        }

        private static void GrabarTodo()
        {
            Directory.CreateDirectory(Salida);
            _catalogo = AssetDatabase.LoadAssetAtPath<VfxCatalogo>(RutaCatalogo);
            if (_catalogo == null) throw new InvalidOperationException("Falta el catálogo " + RutaCatalogo);
            EditorSceneManager.OpenScene(RutaEscena, OpenSceneMode.Single);
            Camera camara = Camera.main;
            if (camara == null) throw new InvalidOperationException("MesaAuto no tiene Main Camera");
            camara.depthTextureMode |= DepthTextureMode.Depth;

            Transform mago = Colocar("Carta_1", "Seccion_Abajo", new Vector2Int(0, 0));
            Transform ahorcado = Colocar("Carta_2", "Seccion_Abajo", new Vector2Int(1, 0));
            Transform golem = Colocar("Carta_3", "Seccion_Abajo", new Vector2Int(1, 1));
            Transform jefe = GameObject.Find("Jefe")?.transform;
            if (mago == null || ahorcado == null || golem == null || jefe == null) throw new InvalidOperationException("Faltan cartas o el Jefe en MesaAuto");

            HashSet<string> solo = null;
            string filtro = Argumento("-vfxPruebas");
            if (!string.IsNullOrEmpty(filtro)) solo = new HashSet<string>(filtro.Split(','), StringComparer.OrdinalIgnoreCase);
            try
            {
                if (solo == null || solo.Contains("laboratorio")) GrabarLaboratorio(camara, (Techo(jefe) + Techo(ahorcado)) * 0.5f + Vector3.up * 0.45f);
                foreach (Prueba prueba in Pruebas(mago, ahorcado, golem, jefe))
                    if (solo == null || solo.Contains(prueba.Nombre)) GrabarPrueba(prueba, camara);
            }
            finally
            {
                Shader.SetGlobalFloat(TiempoEvidenciaId, 0f);
            }
        }

        /// <summary>
        /// Los materiales de cerca: el laboratorio del constructor (roca en partícula, roca fija, esquirla, polvo, humo
        /// arcano, orbe) en el centro de la mesa, un solo cuadro a tamaño real.
        /// </summary>
        private static void GrabarLaboratorio(Camera camara, Vector3 punto)
        {
            GameObject laboratorio = VfxVolumenBuilder.Laboratorio();
            laboratorio.transform.SetPositionAndRotation(punto, VfxCel.RotacionMundo(Vector3.zero, camara.transform));
            Registrar(laboratorio);
            var rt = new RenderTexture(AnchoRender, AltoRender, 24);
            try
            {
                Avanzar(0.3f);
                Avanzar(0.3f);
                Shader.SetGlobalFloat(TiempoEvidenciaId, 0.6f);
                camara.targetTexture = rt;
                Vector3 centro = camara.WorldToScreenPoint(punto);
                camara.Render();
                camara.targetTexture = null;
                const int Ancho = 1400, Alto = 520;
                int x = Mathf.Clamp(Mathf.RoundToInt(centro.x) - Ancho / 2, 0, AnchoRender - Ancho);
                int y = Mathf.Clamp(Mathf.RoundToInt(centro.y) - Alto / 2, 0, AltoRender - Alto);
                var textura = new Texture2D(Ancho, Alto, TextureFormat.RGB24, false);
                RenderTexture.active = rt;
                textura.ReadPixels(new Rect(x, y, Ancho, Alto), 0, 0);
                textura.Apply();
                File.WriteAllBytes(Path.Combine(Salida, "laboratorio.png"), textura.EncodeToPNG());
                Object.DestroyImmediate(textura);
                Debug.Log("[VfxBanco] laboratorio");
            }
            finally
            {
                RenderTexture.active = null;
                camara.targetTexture = null;
                foreach (Vivo vivo in Vivos)
                    if (vivo.Go != null) Object.DestroyImmediate(vivo.Go);
                Vivos.Clear();
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static Transform Colocar(string carta, string seccion, Vector2Int casilla)
        {
            GameObject go = GameObject.Find(carta);
            if (go == null) return null;
            BoardSlot slot = Casilla(seccion, casilla);
            if (slot != null) go.transform.SetPositionAndRotation(slot.PlacePoint, slot.PlaceRotation);
            else Debug.LogWarning($"[VfxBanco] No hay casilla {casilla} en {seccion}: {carta} se queda donde está.");
            return go.transform;
        }

        private static BoardSlot Casilla(string seccion, Vector2Int casilla)
        {
            foreach (BoardSlot slot in Object.FindObjectsByType<BoardSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (slot.Section != null && slot.Section.name == seccion && slot.GridPosition == casilla) return slot;
            return null;
        }

        // ================================================================= pruebas
        private const float AnchoCerca = 720f;

        private static List<Prueba> Pruebas(Transform mago, Transform ahorcado, Transform golem, Transform jefe)
        {
            var lista = new List<Prueba>
            {
                AtaqueHeroe("golem_ataque", golem, jefe, "golem"),
                AtaqueHeroe("mago_ataque", mago, jefe, "mago"),
                AtaqueHeroe("ahorcado_ataque", ahorcado, jefe, "ahorcado"),
                AtaqueJuez("juez_ataque", jefe, golem),
            };
            VfxCatalogo.Habilidad pacto = _catalogo.PerfilDe("mago", null)?.habilidad;
            if (pacto != null)
            {
                var p = new Prueba { Nombre = "mago_pacto", Duracion = Lanzamiento + 1.7f + 1.6f, Clave = Lanzamiento + 0.6f }.Mira(0f, AnchoCerca, mago);
                p.A(0f, () => Lanzar(pacto.lanzamiento, mago, Vector3.zero));
                p.A(Lanzamiento, () => Lanzar(pacto.precio, mago, Vector3.zero));
                p.A(Lanzamiento + 1.7f, () => Lanzar(pacto.potenciado, mago, Vector3.zero));
                lista.Add(p);
            }
            VfxCatalogo.Habilidad ofrenda = _catalogo.PerfilDe("ahorcado", null)?.habilidad;
            if (ofrenda != null) lista.Add(HabilidadEnAliados("ahorcado_ofrenda", ofrenda, ahorcado, new[] { mago, golem }, _catalogo.curacion));
            VfxCatalogo.Habilidad muralla = _catalogo.PerfilDe("golem", null)?.habilidad;
            if (muralla != null) lista.Add(HabilidadEnAliados("golem_muralla", muralla, golem, new[] { ahorcado }, _catalogo.escudo));

            var reacciones = new Prueba { Nombre = "reacciones", Duracion = 2.4f, Clave = 0.35f }.Mira(0f, 0f, mago, ahorcado, golem);
            reacciones.A(0f, () =>
            {
                Lanzar(_catalogo.bloqueo, mago, Vector3.right);
                Lanzar(_catalogo.curacion, ahorcado, Vector3.zero);
                Lanzar(_catalogo.escudo, golem, Vector3.zero);
            });
            lista.Add(reacciones);
            var muerte = new Prueba { Nombre = "muerte", Duracion = 2.6f, Clave = 0.5f }.Mira(0f, AnchoCerca, ahorcado);
            muerte.A(0f, () => Lanzar(_catalogo.muerte, ahorcado, Vector3.zero));
            lista.Add(muerte);
            var carga = new Prueba { Nombre = "juez_carga", Duracion = 3.2f, Clave = 1.5f }.Mira(0f, 1000f, jefe);
            carga.A(0f, () => Lanzar(_catalogo.carga, jefe, Vector3.zero));
            carga.A(2.1f, () => Lanzar(_catalogo.estallidoCarga, jefe, Vector3.zero, Cuerpo(jefe)));
            carga.A(2.15f, DetenerBucles);
            lista.Add(carga);

            // Las cadenas del Juez sobre una carta: se atan, reposan, se tensan con la carga y se rompen con el golpe.
            var cadenas = new Prueba { Nombre = "cadenas", Duracion = 4f, Clave = 1.5f }.Mira(0f, AnchoCerca, ahorcado);
            cadenas.A(0f, () => Encadenar(ahorcado));
            cadenas.A(1.8f, () => CadaCadena(c => c.Tensar(1f)));
            cadenas.A(2.9f, () => CadaCadena(c => c.Romper(true)));
            lista.Add(cadenas);

            // La segunda fase del Juez: la isla se parte. Va la última: deja la isla rota (la escena no se guarda).
            Transform isla = GameObject.Find("Entorno_Abismo")?.transform.Find("Isla");
            EscaladaJuez escalada = isla != null ? isla.GetComponent<EscaladaJuez>() : null;
            if (escalada != null)
            {
                var fase = new Prueba { Nombre = "isla_fase2", Duracion = 3.6f, Clave = 3.2f }.Mira(0f, AnchoRender, jefe);
                fase.A(0.1f, () => Escalar(escalada, isla, 0));
                lista.Add(fase);
                // El 30 %: un mazo por casilla. Seis en la mesa, con dos vecinas de la misma fila y dos de la misma columna, y uno
                // solo de cerca a 30 cuadros por segundo, para juzgar el gesto.
                MartilloJuez.Ritmo ritmo = CombatPacing.GavelTiming;
                var seis = new List<BoardSlot>
                {
                    Casilla("Seccion_Izquierda", new Vector2Int(0, 0)), Casilla("Seccion_Izquierda", new Vector2Int(0, 1)),
                    Casilla("Seccion_Abajo", new Vector2Int(0, 1)), Casilla("Seccion_Abajo", new Vector2Int(2, 1)),
                    Casilla("Seccion_Derecha", new Vector2Int(0, 1)), Casilla("Seccion_Derecha", new Vector2Int(2, 1))
                };
                var martillo = new Prueba { Nombre = "martillo", Duracion = 5f * CombatPacing.GavelStagger + ritmo.Total + 0.8f, Clave = 1.25f }.Mira(0f, AnchoRender, jefe);
                martillo.A(0f, () => Martillear(seis, jefe, CombatPacing.GavelStagger));
                lista.Add(martillo);
                BoardSlot una = Casilla("Seccion_Derecha", new Vector2Int(1, 0));
                var cerca = new Prueba { Nombre = "martillo_cerca", Duracion = ritmo.Total + 0.5f, Clave = ritmo.Aparece + ritmo.Sube + 0.2f, Fps = 30f }.Mira(0f, AnchoCerca, una.transform);
                cerca.A(0f, () => Martillear(new List<BoardSlot> { una }, jefe, 0f));
                lista.Add(cerca);
                // El 25 % de vida: con la isla ya partida, se desmorona y brota el anillo de fuego.
                var vida = new Prueba { Nombre = "isla_vida25", Duracion = 4f, Clave = 3.6f }.Mira(0f, AnchoRender, jefe);
                vida.A(0.1f, () => Escalar(escalada, isla, 1));
                lista.Add(vida);
            }
            return lista;
        }

        /// <summary>Un mazo por casilla, como lo hace el juego: de fuera adentro y cada uno <paramref name="retraso"/> después del anterior.</summary>
        private static void Martillear(List<BoardSlot> casillas, Transform jefe, float retraso)
        {
            Vector3 derecha = Camera.main.transform.right;
            casillas.Sort((a, b) => MartilloJuez.DeFueraADentro(a.transform.position, b.transform.position, jefe.position, derecha));
            for (int i = 0; i < casillas.Count; i++)
            {
                Vector3 en = casillas[i].transform.position;
                MartilloJuez pieza = Object.Instantiate(_catalogo.martillo, en, _catalogo.martillo.Giro(en, jefe.position, derecha));
                pieza.Posar(en, 0f, CombatPacing.GavelTiming);
                Mazos.Add(new Mazo { Pieza = pieza, Casilla = casillas[i], Tiempo = -retraso * i });
            }
        }

        private static void AvanzarMazos(float dt)
        {
            MartilloJuez.Ritmo ritmo = CombatPacing.GavelTiming;
            foreach (Mazo mazo in Mazos)
            {
                mazo.Tiempo += dt;
                if (mazo.Tiempo < 0f) continue;
                mazo.Pieza.Posar(mazo.Casilla.transform.position, mazo.Tiempo, ritmo);
                if (mazo.Golpeo || mazo.Tiempo < ritmo.Golpe) continue;
                mazo.Golpeo = true;
                mazo.Casilla.Break();
                mazo.Casilla.ShowBroken();
                // En modo edición la casilla no ha pasado por Awake: no sabe apagar su losa entera.
                ((Renderer)new SerializedObject(mazo.Casilla).FindProperty("cuerpo").objectReferenceValue).enabled = false;
                VfxCel golpe = VfxCel.Lanzar(_catalogo.martillazo, mazo.Casilla.PlacePoint, Vector3.zero, _catalogo.Escala(_catalogo.martillazo));
                if (golpe != null) Registrar(golpe.gameObject);
            }
        }

        /// <summary>Entra en una etapa de la isla (las anteriores quedan aplicadas) y registra sus partículas para avanzarlas.</summary>
        private static void Escalar(EscaladaJuez escalada, Transform isla, int etapa)
        {
            _escalada = escalada;
            escalada.EntrarEtapa(etapa);
            var sistemas = new List<ParticleSystem>();
            foreach (string grupo in new[] { "Grietas", "Derrumbe" })
            {
                Transform t = isla.Find(grupo);
                if (t != null) sistemas.AddRange(t.GetComponentsInChildren<ParticleSystem>(true));
            }
            _sistemasEscalada = sistemas.ToArray();
        }

        /// <summary>Las cadenas del catálogo sobre una carta, atándose (en el juego lo hace el actor del candado).</summary>
        private static void Encadenar(Transform carta)
        {
            Lanzar(_catalogo.candado, carta, Vector3.zero);
            CadaCadena(c => c.Atar(false));
        }

        private static void CadaCadena(Action<VfxCadenas> accion)
        {
            foreach (Vivo vivo in Vivos)
                if (vivo.Cadenas != null)
                    foreach (VfxCadenas cadena in vivo.Cadenas)
                        if (cadena != null) accion(cadena);
        }

        private static Prueba AtaqueHeroe(string nombre, Transform heroe, Transform jefe, string id)
        {
            var p = new Prueba { Nombre = nombre, Duracion = Anticipacion + Vuelo + 2f, Clave = Anticipacion + Vuelo + 0.17f }
                .Mira(0f, AnchoCerca, heroe).Mira(Anticipacion, 0f, heroe, jefe).Mira(Anticipacion + Vuelo, 900f, jefe);
            VfxCatalogo.Ataque ataque = _catalogo.PerfilDe(id, null)?.ataque;
            if (ataque == null) return p;
            Vector3 dir = Direccion(heroe, jefe);
            p.A(0f, () => Lanzar(ataque.anticipacion, heroe, Vector3.zero));
            p.A(Anticipacion, () =>
            {
                Lanzar(ataque.disparo != null ? ataque.disparo : ataque.anticipacion, heroe, dir);
                Volar(ataque.proyectil, heroe, jefe, Vuelo);
            });
            p.A(Anticipacion + Vuelo, () =>
            {
                Lanzar(ataque.impacto, jefe, dir, Cuerpo(jefe));
                Lanzar(_catalogo.icorJuez, jefe, dir, Cuerpo(jefe));
            });
            return p;
        }

        private static Prueba AtaqueJuez(string nombre, Transform jefe, Transform heroe)
        {
            var p = new Prueba { Nombre = nombre, Duracion = Vuelo + 2f, Clave = Vuelo + 0.17f }.Mira(0f, 0f, jefe, heroe).Mira(Vuelo, AnchoCerca, heroe);
            VfxCatalogo.Ataque ataque = _catalogo.sangre;
            Vector3 dir = Direccion(jefe, heroe);
            p.A(0f, () =>
            {
                Lanzar(ataque.disparo != null ? ataque.disparo : ataque.anticipacion, jefe, dir);
                Volar(ataque.proyectil, jefe, heroe, Vuelo, 1.15f);
            });
            p.A(Vuelo, () =>
            {
                Lanzar(ataque.impacto, heroe, dir);
                Lanzar(_catalogo.sangreHeroe, heroe, dir);
            });
            return p;
        }

        /// <summary>Una habilidad que se lanza y llega a quien la usa y a sus aliados (curación, escudo).</summary>
        private static Prueba HabilidadEnAliados(string nombre, VfxCatalogo.Habilidad habilidad, Transform lanzador, Transform[] aliados, VfxCel general)
        {
            var todos = new List<Transform> { lanzador };
            todos.AddRange(aliados);
            var p = new Prueba { Nombre = nombre, Duracion = Lanzamiento + Transferencia + 2f, Clave = Lanzamiento + Transferencia + 0.3f }
                .Mira(0f, AnchoCerca, lanzador).Mira(Lanzamiento, 0f, todos.ToArray());
            p.A(0f, () => Lanzar(habilidad.lanzamiento, lanzador, Vector3.zero));
            p.A(Lanzamiento, () =>
            {
                foreach (Transform aliado in aliados)
                    if (habilidad.transferencia != null) Volar(habilidad.transferencia, lanzador, aliado, Transferencia - 0.1f, 0.7f);
            });
            p.A(Lanzamiento + Transferencia, () =>
            {
                VfxCel enObjetivo = habilidad.enObjetivo != null ? habilidad.enObjetivo : general;
                Lanzar(enObjetivo, lanzador, Vector3.zero);
                foreach (Transform aliado in aliados) Lanzar(enObjetivo, aliado, Direccion(lanzador, aliado));
            });
            return p;
        }

        /// <summary>Lo que crece un efecto con volumen sobre una carta grande (el Juez), como en el juego.</summary>
        private static float Cuerpo(Transform t) => Limites(t, out Bounds b) ? Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) / 0.36f, 1f, 1.7f) : 1f;

        /// <summary>Los efectos en bucle dejan de emitir (como cuando el juego termina el beat que los sostiene).</summary>
        private static void DetenerBucles()
        {
            foreach (Vivo vivo in Vivos)
            {
                if (vivo.Go == null) continue;
                VfxCel efecto = vivo.Go.GetComponent<VfxCel>();
                if (efecto == null || efecto.duracion >= 0f) continue;
                foreach (ParticleSystem sistema in vivo.Sistemas)
                {
                    if (sistema == null) continue;
                    bool perpetua = sistema.main.startLifetime.constantMax > 30f;
                    sistema.Stop(false, perpetua ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        // ============================================================== lanzamiento
        private static Vector3 Direccion(Transform desde, Transform hasta)
        {
            Vector3 d = Centro(hasta) - Centro(desde);
            d.y = 0f;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.right;
        }

        private static bool Limites(Transform t, out Bounds limites)
        {
            limites = default;
            bool hay = false;
            foreach (Renderer renderer in t.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (!hay) { limites = renderer.bounds; hay = true; }
                else limites.Encapsulate(renderer.bounds);
            }
            return hay;
        }

        private static Vector3 Centro(Transform t) => Limites(t, out Bounds b) ? b.center : t.position;

        private static Vector3 Techo(Transform t) => Limites(t, out Bounds b) ? new Vector3(b.center.x, b.max.y, b.center.z) : t.position;

        private static void Lanzar(VfxCel prefab, Transform en, Vector3 direccion, float factor = 1f)
        {
            if (prefab == null || en == null) return;
            bool volumen = prefab.orientacion == OrientacionVfx.Mundo;
            Vector3 punto = volumen ? Techo(en) : Centro(en);
            float escala = volumen ? _catalogo.escalaVolumen * factor : _catalogo.escalaGolpes * factor;
            VfxCel instancia = VfxCel.Lanzar(prefab, punto, direccion, escala);
            if (instancia != null) Registrar(instancia.gameObject);
        }

        private static void Volar(VfxProyectil prefab, Transform de, Transform a, float duracion, float peso = 1f)
        {
            if (prefab == null || de == null || a == null) return;
            Vector3 desde = prefab.arcoEnMundo ? Techo(de) : Centro(de);
            Vector3 hasta = prefab.arcoEnMundo ? Techo(a) : Centro(a);
            float escala = prefab.arcoEnMundo ? _catalogo.escalaVolumen : _catalogo.escalaProyectiles * peso;
            VfxProyectil instancia = VfxProyectil.Lanzar(prefab, desde, hasta, duracion, null, escala);
            if (instancia != null) Registrar(instancia.gameObject);
        }

        private static void Registrar(GameObject go)
        {
            Vivos.Add(new Vivo
            {
                Go = go,
                Sistemas = go.GetComponentsInChildren<ParticleSystem>(true),
                Proyectil = go.GetComponent<VfxProyectil>(),
                Giros = go.GetComponentsInChildren<VfxGiro>(true),
                Cadenas = go.GetComponentsInChildren<VfxCadenas>(true)
            });
        }

        private static void Avanzar(float dt)
        {
            AvanzarMazos(dt);
            if (_escalada != null)
            {
                _escalada.Avanzar(dt);
                foreach (ParticleSystem sistema in _sistemasEscalada)
                    if (sistema != null && sistema.gameObject.activeInHierarchy) sistema.Simulate(dt, false, false, false);
                // Los trozos que se desprenden del borde los lanza la escalada: se registran para simularlos.
                foreach (VfxCel efecto in Object.FindObjectsByType<VfxCel>(FindObjectsSortMode.None))
                    if (efecto.name.StartsWith("Vol_Isla_Desprendimiento") && !Vivos.Exists(v => v.Go == efecto.gameObject)) Registrar(efecto.gameObject);
            }
            foreach (Vivo vivo in Vivos)
            {
                if (vivo.Go == null) continue;
                if (vivo.Empezado && vivo.Proyectil != null) vivo.Proyectil.Avanzar(dt);
                float paso = vivo.Empezado ? dt : 0f;
                foreach (VfxGiro giro in vivo.Giros)
                    if (giro != null) giro.Avanzar(paso);
                foreach (VfxCadenas cadena in vivo.Cadenas)
                    if (cadena != null) cadena.Avanzar(paso);
                foreach (ParticleSystem sistema in vivo.Sistemas)
                    if (sistema != null && sistema.gameObject.activeInHierarchy) sistema.Simulate(vivo.Empezado ? dt : 0.0001f, false, !vivo.Empezado, false);
                vivo.Empezado = true;
            }
        }

        // ================================================================== grabar
        private static void GrabarPrueba(Prueba prueba, Camera camara)
        {
            int cuadros = Mathf.CeilToInt(prueba.Duracion * prueba.Fps);
            int filas = Mathf.CeilToInt(cuadros / (float)Columnas);
            var hoja = HojaNegra(filas);
            var rt = new RenderTexture(AnchoRender, AltoRender, 24);
            var tesela = new RenderTexture(AnchoTesela, AltoTesela, 0);
            float dt = 1f / prueba.Fps;
            int cuadroClave = Mathf.RoundToInt(prueba.Clave * prueba.Fps);
            foreach (Paso paso in prueba.Pasos) paso.Hecho = false;
            try
            {
                camara.targetTexture = rt;
                foreach (Foco foco in prueba.Focos)
                    foco.Rect = foco.Protagonistas.Length > 1 ? Recorte(foco.Protagonistas, camara, 1.15f, 160f, 640f) : Recorte(foco.Protagonistas, camara, 1f, 0f, foco.AnchoMinimo);
                camara.targetTexture = null;
                for (int f = 0; f < cuadros; f++)
                {
                    float t = f * dt;
                    foreach (Paso paso in prueba.Pasos)
                    {
                        if (paso.Hecho || paso.En > t + 1e-4f) continue;
                        paso.Hecho = true;
                        paso.Accion();
                    }
                    Avanzar(dt);
                    Shader.SetGlobalFloat(TiempoEvidenciaId, t);
                    camara.targetTexture = rt;
                    camara.Render();
                    camara.targetTexture = null;
                    if (f == cuadroClave) GuardarCuadro(rt, Path.Combine(Salida, prueba.Nombre + "_clave.png"));
                    Rect recorte = prueba.Focos.Count > 0 ? prueba.Focos[0].Rect : new Rect(0, 0, AnchoRender, AltoRender);
                    foreach (Foco foco in prueba.Focos)
                        if (foco.En <= t + 1e-4f) recorte = foco.Rect;
                    int columna = f % Columnas, fila = f / Columnas;
                    Pegar(rt, tesela, recorte, hoja, columna, filas - 1 - fila);
                }
                hoja.Apply();
                File.WriteAllBytes(Path.Combine(Salida, prueba.Nombre + ".png"), hoja.EncodeToPNG());
                Debug.Log($"[VfxBanco] {prueba.Nombre}: {cuadros} cuadros");
            }
            finally
            {
                RenderTexture.active = null;
                camara.targetTexture = null;
                foreach (Vivo vivo in Vivos)
                    if (vivo.Go != null) Object.DestroyImmediate(vivo.Go);
                Vivos.Clear();
                foreach (Mazo mazo in Mazos) Object.DestroyImmediate(mazo.Pieza.gameObject);
                Mazos.Clear();
                _escalada = null;
                _sistemasEscalada = new ParticleSystem[0];
                Object.DestroyImmediate(hoja);
                rt.Release();
                Object.DestroyImmediate(rt);
                tesela.Release();
                Object.DestroyImmediate(tesela);
            }
        }

        private static Texture2D HojaNegra(int filas)
        {
            var hoja = new Texture2D(AnchoTesela * Columnas, AltoTesela * filas, TextureFormat.RGB24, false);
            hoja.SetPixels32(new Color32[hoja.width * hoja.height]);
            return hoja;
        }

        /// <summary>Copia el recorte del cuadro a una tesela de la hoja.</summary>
        private static void Pegar(RenderTexture cuadro, RenderTexture tesela, Rect recorte, Texture2D hoja, int columna, int filaDesdeAbajo)
        {
            Graphics.Blit(cuadro, tesela, new Vector2(recorte.width / AnchoRender, recorte.height / AltoRender), new Vector2(recorte.x / AnchoRender, recorte.y / AltoRender));
            RenderTexture.active = tesela;
            hoja.ReadPixels(new Rect(0, 0, AnchoTesela, AltoTesela), columna * AnchoTesela, filaDesdeAbajo * AltoTesela);
        }

        /// <summary>
        /// Rectángulo 16:9 (en píxeles del render) que abarca a los protagonistas: su extensión por <paramref name="factor"/>
        /// más <paramref name="margen"/>, nunca más estrecho que <paramref name="anchoMinimo"/>. Sube un poco: los
        /// efectos crecen hacia arriba.
        /// </summary>
        private static Rect Recorte(Transform[] protagonistas, Camera camara, float factor, float margen, float anchoMinimo)
        {
            var minimo = new Vector2(float.MaxValue, float.MaxValue);
            var maximo = new Vector2(float.MinValue, float.MinValue);
            foreach (Transform t in protagonistas)
            {
                if (t == null) continue;
                Vector3 p = camara.WorldToScreenPoint(Centro(t));
                minimo = Vector2.Min(minimo, p);
                maximo = Vector2.Max(maximo, p);
            }
            Vector2 centro = (minimo + maximo) * 0.5f + new Vector2(0f, 50f);
            float ancho = Mathf.Max((maximo.x - minimo.x) * factor + margen, anchoMinimo);
            float alto = Mathf.Max((maximo.y - minimo.y) * factor + margen, ancho * 9f / 16f);
            ancho = Mathf.Min(Mathf.Max(ancho, alto * 16f / 9f), AnchoRender);
            alto = Mathf.Min(ancho * 9f / 16f, AltoRender);
            float x = Mathf.Clamp(centro.x - ancho * 0.5f, 0f, AnchoRender - ancho);
            float y = Mathf.Clamp(centro.y - alto * 0.5f, 0f, AltoRender - alto);
            return new Rect(x, y, ancho, alto);
        }

        private static void GuardarCuadro(RenderTexture rt, string ruta)
        {
            var textura = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            RenderTexture previo = RenderTexture.active;
            RenderTexture.active = rt;
            textura.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            textura.Apply();
            RenderTexture.active = previo;
            File.WriteAllBytes(ruta, textura.EncodeToPNG());
            Object.DestroyImmediate(textura);
        }

        private static string Argumento(string nombre)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == nombre) return args[i + 1];
            return null;
        }
    }
}
