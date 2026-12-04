using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DescensoCartas3D.Combat;
using DescensoCartas3D.Menus;
using DescensoCartas3D.Vfx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Partida guiada para revisar los efectos con volumen en el juego de verdad (Play, con la cámara, el director de
    /// cámara, el ritmo y la UI del combate). Coloca a los tres héroes juntos en la sección de la derecha (o en otra si
    /// allí no caben), acepta las recompensas y juega dos rondas: en la primera los tres usan su habilidad; en la segunda
    /// atacan, y antes del primer ataque el Juez queda justo por encima de la mitad de su vida, así el golpe lo lleva a
    /// su segunda fase y la isla se parte. Captura cuadros de cada acción en Logs/BelmontCaptures/vj_*.png, además del
    /// latido de las casillas especiales (apagadas y encendidas), el detalle de un héroe encadenado (las cadenas en el
    /// botón Mover), el dibujo de las palabras clave orientado a su sección y la fase 2; mide cuánto flota la isla. Escribe
    /// Logs/BelmontCaptures/vfx_partida.txt con los errores de ejecución que hayan salido y la flotación medida. Batch:
    /// <c>-executeMethod DescensoCartas3D.EditorTools.VfxPartida.Grabar</c> (sale con 1 si hubo errores).
    /// <c>VfxPartida.GrabarMarcas</c> es más corta: pone todas las marcas y chips de las placas y captura el tooltip de cada
    /// una en mk_*.png (DAI-44). <c>VfxPartida.GrabarCasillasRotas</c> lleva al Juez a su segunda fase y luego al 30 % de su
    /// vida, y captura el golpe, los mazos, las casillas rotas y su tooltip en cr_*.png (DAI-28). <c>VfxPartida.GrabarReaccion</c>
    /// usa objetos contra el golpe del Juez con clics en la interfaz y captura su ventana de confirmación en rx_*.png (DAI-37).
    /// <c>VfxPartida.GrabarPantallas</c> captura lo que una partida guiada no muestra: el abismo de lejos y de lado, la pausa,
    /// Opciones, la victoria y la derrota, en pn_*.png. <c>VfxPartida.GrabarMenuInicial</c> prueba el menú principal
    /// encima de la mesa: la isla girando, Jugar y la bajada de la cámara, Menú principal desde la pausa y Reiniciar, en
    /// mi_*.png. Las demás partidas quitan el menú al empezar (<see cref="MainMenuIntro.EnterGameImmediately"/>).
    /// </summary>
    [InitializeOnLoad]
    public static class VfxPartida
    {
        private const string Bandera = "VfxPartida.Activa";
        private const string BanderaGuion = "VfxPartida.Guion";
        private const string Salida = "Logs/BelmontCaptures";
        private const string RutaEscena = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private static readonly Stack<IEnumerator> Rutinas = new Stack<IEnumerator>();
        private static readonly List<string> Errores = new List<string>();
        private static double _esperaHasta;
        // La flotación medida: altura del tablero (min, max) a lo largo de la partida.
        private static Transform _tableroMedido, _jefeMedido;
        private static float _jefeSobreIsla;
        private static float _alturaMin = float.MaxValue, _alturaMax = float.MinValue;
        private static string _fase = "sin provocar";
        private static string _marcas = "sin probar";
        private static string _rotas = "sin probar";
        private static string _reaccion = "sin probar";
        private static string _menuInicial = "sin probar";
        // Los mazos del Juez que se llegaron a ver a la vez.
        private static int _mazos;

        static VfxPartida()
        {
            EditorApplication.update -= Actualizar;
            EditorApplication.update += Actualizar;
            EditorApplication.playModeStateChanged -= AlCambiarPlay;
            EditorApplication.playModeStateChanged += AlCambiarPlay;
        }

        /// <summary>Entrada para -executeMethod: abre MesaAuto, entra en Play y juega.</summary>
        public static void Grabar() => Entrar(nameof(Partida));

        /// <summary>Entrada para -executeMethod: solo los tooltips de las marcas de las placas.</summary>
        public static void GrabarMarcas() => Entrar(nameof(Marcas));

        /// <summary>Entrada para -executeMethod: solo el evento del 30 % y las casillas que rompe.</summary>
        public static void GrabarCasillasRotas() => Entrar(nameof(CasillasRotas));

        /// <summary>Entrada para -executeMethod: solo la reacción al golpe del Juez y la ventana que confirma sus objetos.</summary>
        public static void GrabarReaccion() => Entrar(nameof(Reaccion));

        /// <summary>Entrada para -executeMethod: el abismo de lejos, la pausa, Opciones, la victoria y la derrota.</summary>
        public static void GrabarPantallas() => Entrar(nameof(Pantallas));

        /// <summary>Entrada para -executeMethod: el menú principal sobre la mesa, Jugar, volver al menú y Reiniciar.</summary>
        public static void GrabarMenuInicial() => Entrar(nameof(MenuInicial));

        private static void Entrar(string guion)
        {
            SessionState.SetString(BanderaGuion, guion);
            SessionState.SetBool(Bandera, true);
            EditorSceneManager.OpenScene(RutaEscena, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        private static void AlCambiarPlay(PlayModeStateChange estado)
        {
            if (estado != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Bandera, false)) return;
            SessionState.SetBool(Bandera, false);
            Errores.Clear();
            _tableroMedido = null;
            _jefeMedido = null;
            _alturaMin = float.MaxValue;
            _alturaMax = float.MinValue;
            _fase = "sin provocar";
            _marcas = "sin probar";
            _rotas = "sin probar";
            _reaccion = "sin probar";
            _menuInicial = "sin probar";
            _mazos = 0;
            Application.logMessageReceived -= AlRegistrar;
            Application.logMessageReceived += AlRegistrar;
            Rutinas.Clear();
            Rutinas.Push(Guion(SessionState.GetString(BanderaGuion, nameof(Partida))));
        }

        private static IEnumerator Guion(string nombre)
        {
            switch (nombre)
            {
                case nameof(Marcas): return Marcas();
                case nameof(CasillasRotas): return CasillasRotas();
                case nameof(Reaccion): return Reaccion();
                case nameof(Pantallas): return Pantallas();
                case nameof(MenuInicial): return MenuInicial();
                default: return Partida();
            }
        }

        private static void AlRegistrar(string mensaje, string pila, LogType tipo)
        {
            if (tipo == LogType.Error || tipo == LogType.Exception || tipo == LogType.Assert)
                Errores.Add(tipo + ": " + mensaje + "\n" + pila);
        }

        private static void Actualizar()
        {
            if (Rutinas.Count == 0) return;
            if (!EditorApplication.isPlaying) { Rutinas.Clear(); return; }
            if (_tableroMedido != null)
            {
                float y = _tableroMedido.position.y;
                _alturaMin = Mathf.Min(_alturaMin, y);
                _alturaMax = Mathf.Max(_alturaMax, y);
            }
            if (EditorApplication.timeSinceStartup < _esperaHasta) return;
            try
            {
                while (Rutinas.Count > 0)
                {
                    IEnumerator rutina = Rutinas.Peek();
                    if (!rutina.MoveNext()) { Rutinas.Pop(); continue; }
                    object actual = rutina.Current;
                    if (actual is IEnumerator anidada) { Rutinas.Push(anidada); continue; }
                    if (actual is float segundos) _esperaHasta = EditorApplication.timeSinceStartup + segundos;
                    return;
                }
                Terminar(true);
            }
            catch (Exception excepcion)
            {
                Debug.LogException(excepcion);
                Terminar(false);
            }
        }

        private static void Terminar(bool bien)
        {
            Rutinas.Clear();
            Application.logMessageReceived -= AlRegistrar;
            Directory.CreateDirectory(Salida);
            string flota = _alturaMax >= _alturaMin
                ? $"flotación del tablero: y entre {_alturaMin:F3} y {_alturaMax:F3} ({(_alturaMax - _alturaMin) * 100f:F1} cm de recorrido)"
                : "flotación del tablero: sin medir";
            // El Juez debe quedar donde empezó respecto de la isla (sus reacciones no pueden comerse el vaivén).
            string juez = _jefeMedido != null && _tableroMedido != null
                ? $"desfase final del Juez respecto de la isla: {((_jefeMedido.position.y - _tableroMedido.position.y) - _jefeSobreIsla) * 100f:F1} cm"
                : "desfase del Juez: sin medir";
            string informe = (bien ? "OK" : "FALLO") + $" · errores de ejecución: {Errores.Count}\n{flota}\n{juez}\nfase 2 del Juez: {_fase}\nmarcas de las placas: {_marcas}\ncasillas rotas: {_rotas}\nreacción: {_reaccion}\nmenú inicial: {_menuInicial}\n\n" + string.Join("\n\n", Errores);
            File.WriteAllText(Path.Combine(Salida, "vfx_partida.txt"), informe);
            Debug.Log("[VfxPartida] " + informe.Split('\n')[0]);
            EditorApplication.Exit(bien && Errores.Count == 0 ? 0 : 1);
        }

        // ================================================================= partida
        private static IEnumerator Partida()
        {
            yield return 1.5f;
            CombatController controlador = Object.FindAnyObjectByType<CombatController>();
            BoardManager3D tablero = Object.FindAnyObjectByType<BoardManager3D>();
            if (controlador == null || tablero == null) throw new InvalidOperationException("Sin CombatController o BoardManager3D en MesaAuto");
            GameObject tableroGo = GameObject.Find("Tablero");
            _tableroMedido = tableroGo != null ? tableroGo.transform : null;
            GameObject jefeGo = GameObject.Find("Jefe");
            _jefeMedido = jefeGo != null ? jefeGo.transform : null;
            if (_jefeMedido != null && _tableroMedido != null) _jefeSobreIsla = _jefeMedido.position.y - _tableroMedido.position.y;
            yield return Empezar(controlador, tablero);
            yield return CapturarLatido();

            // Ronda 1: los tres usan su habilidad (el Pacto se prueba aunque el Juez mate luego al Mago). Ronda 2: atacan.
            var vueltas = new Dictionary<string, int>();
            bool recargaCapturada = false, cadenasCapturadas = false, tooltipCapturado = false, faseProvocada = false;
            // Siete turnos: el séptimo es el primero de la ronda 3, cuando el Juez en su segunda fase ya encadenó a dos.
            for (int turno = 0; turno < 7; turno++)
            {
                yield return Esperar(controlador, 120f);
                if (controlador.Session.IsTerminal) break;
                HeroCombatantState heroe = controlador.Session.CurrentHero;
                if (heroe == null) { yield return 0.5f; continue; }
                string id = heroe.Definition != null ? heroe.Definition.Id : heroe.DisplayName;
                vueltas.TryGetValue(id, out int vuelta);
                vueltas[id] = vuelta + 1;
                if (!tooltipCapturado)
                {
                    // El dibujo de las palabras clave, orientado a la sección de la carta abierta.
                    yield return CapturarDetalle(controlador, heroe, $"vj_{turno + 1}_{id}_detalle", true);
                    tooltipCapturado = true;
                }
                if (!cadenasCapturadas && heroe.IsChained)
                {
                    // Encadenado: el botón Mover lleva las mismas cadenas que su carta en la mesa.
                    yield return CapturarDetalle(controlador, heroe, $"vj_{turno + 1}_{id}_detalle_cadenas");
                    cadenasCapturadas = true;
                }
                if (!recargaCapturada && heroe.AbilityCooldownRemaining > 0)
                {
                    // El botón Habilidad con su reloj de recarga y los turnos que faltan.
                    yield return CapturarDetalle(controlador, heroe, $"vj_{turno + 1}_{id}_detalle_recarga");
                    recargaCapturada = true;
                }
                bool ataque = vuelta > 0;
                bool provocar = ataque && !faseProvocada && controlador.Session.Boss != null && controlador.Session.Boss.PhaseIndex < 0;
                if (provocar)
                {
                    // El Juez queda justo por encima de la mitad: este golpe lo lleva a su segunda fase.
                    BossCombatantState juez = controlador.Session.Boss;
                    juez.SetHealth(Mathf.Min(juez.Health, juez.MaxHealth / 2 + 1));
                    faseProvocada = true;
                }
                yield return Accion(controlador, ataque, $"vj_{turno + 1}_{id}_{(ataque ? "ataque" : "habilidad")}",
                    ataque ? new[] { 0.35f, 0.85f, 1.25f, 1.7f, 2.4f } : new[] { 0.5f, 1.2f, 2f, 2.5f, 3.1f, 3.8f, 4.6f });
                if (provocar) yield return CapturarFase(controlador);
                yield return Esperar(controlador, 60f);
                controlador.EndTurn();
                yield return 0.2f;
                if (controlador.Session.Phase == CombatPhase.BossTurn) yield return TurnoDelJuez(controlador, turno + 1);
            }
            yield return Esperar(controlador, 120f);
            BelmontBatch.Capture("vj_fin");
        }

        private static IEnumerator Empezar(CombatController controlador, BoardManager3D tablero)
        {
            // MesaAuto abre con el menú principal encima: se quita, y el reparto de casillas especiales empieza ahora (sin
            // menú empezaba al cargar la escena), así que se le da el mismo margen de antes.
            if (SaltarMenu()) yield return 1.5f;
            Colocar(tablero);
            yield return 0.4f;
            ReadyController listo = Object.FindAnyObjectByType<ReadyController>();
            if (listo != null) listo.SendMessage("OnReadyPressed");
            yield return Esperar(controlador, 120f);
        }

        /// <summary>
        /// Todas las marcas y los chips de las placas a la vez, repartidos entre los tres héroes y el Juez: un cuadro sin
        /// puntero y otro con el tooltip de cada una, como si el puntero estuviera en su centro. Falla si alguna no se explica.
        /// </summary>
        private static IEnumerator Marcas()
        {
            yield return 1.5f;
            CombatController controlador = Object.FindAnyObjectByType<CombatController>();
            BoardManager3D tablero = Object.FindAnyObjectByType<BoardManager3D>();
            StatusMarkTooltipUI tooltip = Object.FindAnyObjectByType<StatusMarkTooltipUI>(FindObjectsInactive.Include);
            if (controlador == null || tablero == null || tooltip == null) throw new InvalidOperationException("Sin CombatController, BoardManager3D o StatusMarkTooltipUI en MesaAuto");
            yield return Empezar(controlador, tablero);

            CombatSession sesion = controlador.Session;
            HeroCombatantState primero = sesion.Heroes[0], segundo = sesion.Heroes[1], tercero = sesion.Heroes[2];
            primero.GrantDeathWard(10);
            primero.AddExtraAction();
            primero.SetNextAttackBonus(6);
            segundo.AddNextRollBonus(2);
            segundo.AddNextRollMultiplier(controlador.BaseMultiplier / 2);
            segundo.AddIncomingBossReduction(controlador.BaseMultiplier / 2);
            tercero.SetShield(40);
            tercero.StartAbilityCooldown();
            sesion.AddNextBossRollModifier(-5);
            controlador.RefreshPresentationState();
            yield return 1.5f;

            var marcas = new List<ShownStatusMark>();
            foreach (HeroCombatantState heroe in sesion.Heroes) controlador.GetStatusView(heroe).AddShownMarks(marcas);
            controlador.GetStatusView(sesion.Boss).AddShownMarks(marcas);
            // Si algo de la interfaz se queda con el puntero encima de una marca, su tooltip no llega a abrirse. Se mira
            // dentro de la captura: fuera de ella la interfaz no está a 1920×1080 y cae en otro sitio.
            var golpes = new List<RaycastResult>();
            string tapada = null;
            BelmontBatch.Capture("mk_00_sin_puntero", true, () =>
            {
                foreach (ShownStatusMark marca in marcas)
                {
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = CentroEnPantalla(marca.Rect) }, golpes);
                    if (golpes.Count > 0) tapada = $"{golpes[0].gameObject.name} se queda con el puntero sobre la marca {marca.Mark.Kind}";
                }
            });
            if (tapada != null) throw new InvalidOperationException(tapada);

            var explicadas = new HashSet<StatusMarkKind>();
            for (int i = 0; i < marcas.Count; i++)
            {
                RectTransform marca = marcas[i].Rect;
                StatusMarkKind tipo = marcas[i].Mark.Kind;
                bool abierto = false;
                BelmontBatch.Capture($"mk_{i + 1:00}_{tipo}", true, () => abierto = tooltip.ExplainAt(CentroEnPantalla(marca)));
                tooltip.Hide();
                if (!abierto) throw new InvalidOperationException("La marca " + tipo + " no abre su tooltip");
                explicadas.Add(tipo);
                yield return null;
            }
            foreach (StatusMarkKind tipo in Enum.GetValues(typeof(StatusMarkKind)))
                if (!explicadas.Contains(tipo)) throw new InvalidOperationException("Ninguna placa muestra " + tipo);
            _marcas = $"{marcas.Count} explicadas, de {explicadas.Count} clases; ningún elemento de la interfaz las tapa";
        }

        /// <summary>
        /// DAI-28: un turno lleva al Juez a la fase 2 y el siguiente al 30 %. Captura el tablero antes, un cuadro cada 0,4 s
        /// hasta que vuelve a jugar un héroe (más seguidos mientras hay mazos en la mesa), las casillas rotas y su tooltip. Antes
        /// y después del evento, un héroe se mueve a una casilla especial (<see cref="MoverAEspecial"/>). Falla si no se rompe
        /// ninguna casilla, si una rota tiene carta, si una sección con especiales no pierde justo una, si el mazo no aparece o si
        /// las tiradas del Juez no valen lo que dice el catálogo en cada tramo.
        /// </summary>
        private static IEnumerator CasillasRotas()
        {
            yield return 1.5f;
            CombatController controlador = Object.FindAnyObjectByType<CombatController>();
            BoardManager3D tablero = Object.FindAnyObjectByType<BoardManager3D>();
            SpecialSlotTooltipUI tooltip = Object.FindAnyObjectByType<SpecialSlotTooltipUI>(FindObjectsInactive.Include);
            if (controlador == null || tablero == null || tooltip == null) throw new InvalidOperationException("Sin CombatController, BoardManager3D o SpecialSlotTooltipUI en MesaAuto");
            yield return Empezar(controlador, tablero);
            BossCombatantState juez = controlador.Session.Boss;

            juez.SetHealth(juez.MaxHealth / 2 + 1);
            // El golpe del héroe y el anuncio de la fase, con sus etiquetas sobre el Juez.
            yield return Accion(controlador, true, "cr_fase", new[] { 1.5f, 2.2f, 2.9f, 3.6f, 4.3f, 5f });
            yield return TerminarTurno(controlador, null);
            yield return HastaUnHeroe(controlador, null);
            int enFase = juez.MultiplierPercent;
            yield return MoverAEspecial(controlador, tablero, "cr_80_mover_antes");

            List<BoardSlot> especiales = tablero.Slots.Where(s => controlador.TryGetSlotEffect(s, out _)).ToList();
            juez.SetHealth(juez.MaxHealth * 3 / 10 + 1);
            yield return Accion(controlador, true, "cr_golpe", Array.Empty<float>());
            yield return TerminarTurno(controlador, "cr_00_antes");
            yield return HastaUnHeroe(controlador, "cr_evento");
            yield return 1f;

            List<BoardSlot> rotas = tablero.Slots.Where(s => s != null && s.IsBroken).ToList();
            if (rotas.Count == 0) throw new InvalidOperationException("No se rompió ninguna casilla");
            if (rotas.Any(s => s.IsOccupied || !s.LooksBroken)) throw new InvalidOperationException("Una casilla rota tiene carta o no se ve rota");
            foreach (IGrouping<BoardSection, BoardSlot> seccion in tablero.Slots.Where(s => s != null && s.Section != null).GroupBy(s => s.Section))
            {
                int habia = seccion.Count(especiales.Contains), perdidas = seccion.Count(s => s.IsBroken && especiales.Contains(s));
                if (perdidas != Mathf.Min(1, habia)) throw new InvalidOperationException($"{seccion.Key.name}: se rompieron {perdidas} especiales de {habia}");
            }
            BelmontBatch.Capture("cr_90_rotas");
            bool abierto = false;
            BelmontBatch.Capture("cr_91_tooltip", true, () => abierto = tooltip.ExplainAt(Camera.main.WorldToScreenPoint(rotas[0].PlacePoint)));
            if (!abierto) throw new InvalidOperationException("La casilla rota no abre su tooltip");
            if (_mazos == 0) throw new InvalidOperationException("No se vio ningún mazo");
            int enElEvento = juez.Definition.LifeEvents[0].MultiplierPercent;
            if (enFase != juez.Definition.Phases[0].MultiplierPercent || juez.MultiplierPercent != enElEvento)
                throw new InvalidOperationException($"Las tiradas del Juez valen un {enFase} % y un {juez.MultiplierPercent} % más");
            _rotas = $"mazos {_mazos}, tiradas +{enFase} % y +{juez.MultiplierPercent} %; " + string.Join(", ", rotas.GroupBy(s => s.Section != null ? s.Section.name : "sin sección")
                .Select(g => $"{g.Key} {g.Count()} ({g.Count(especiales.Contains)} especial)"));
            for (int i = 1; i <= 3; i++) yield return MoverAEspecial(controlador, tablero, "cr_95_mover_despues_" + i);
        }

        /// <summary>
        /// DAI-37: los objetos contra el golpe del Juez pasan por la ventana «¿USAR ESTE OBJETO?» (03-12-2026). Con un ataque a un
        /// héroe: un clic en la carta la abre, Escape y CANCELAR la cierran y USAR OBJETO aplica el objeto. Con Juicio Encadenado
        /// sobre dos: la ventana lleva una línea por héroe y un clic afuera la cierra, y el objeto que puede ir a cualquiera se
        /// elige en el tablero, sin ventana. Vale con cualquier tirada del Juez. Falla si algo se gasta antes de tiempo, si Escape
        /// abre la pausa o acepta el golpe, si un texto no cabe o si el golpe no deja a los héroes como decía.
        /// </summary>
        private static IEnumerator Reaccion()
        {
            const CombatItemKind Veneno = CombatItemKind.Poison, Paso = CombatItemKind.StepBack;
            yield return 1.5f;
            CombatController controlador = Object.FindAnyObjectByType<CombatController>();
            BoardManager3D tablero = Object.FindAnyObjectByType<BoardManager3D>();
            CombatItemConfirmationView ventana = Object.FindAnyObjectByType<CombatItemConfirmationView>(FindObjectsInactive.Include);
            CombatItemHandView mano = Object.FindAnyObjectByType<CombatItemHandView>(FindObjectsInactive.Include);
            MenuEscapeKey escape = Object.FindAnyObjectByType<MenuEscapeKey>();
            if (controlador == null || tablero == null || ventana == null || mano == null || escape == null)
                throw new InvalidOperationException("Sin CombatController, BoardManager3D, la ventana, la mano o MenuEscapeKey en MesaAuto");
            yield return Empezar(controlador, tablero);
            CombatSession sesion = controlador.Session;
            RectTransform Carta(CombatItemKind objeto) => mano.cardsRoot.GetComponentsInChildren<CombatItemCardUI>().First(c => c.Kind == objeto).RectTransform;
            bool Abierta() => ventana.gameObject.activeInHierarchy;

            // Un ataque a un solo héroe.
            PonerEnLaMano(sesion, Veneno, Paso);
            foreach (HeroCombatantState heroe in sesion.Heroes) heroe.SetHealth(heroe.MaxHealth);
            yield return HastaElGolpe(controlador);
            BossReaction reaccion = sesion.Reaction;
            BossHitPreview antes = reaccion.Hits[0];
            BelmontBatch.Capture("rx_01_golpe_en_el_aire");
            Clic("rx_02_clic_en_la_carta", Carta(Veneno));
            yield return 0.5f;
            Exigir(Abierta() && reaccion.AwaitingConfirmationFor == Veneno, "El clic en la carta no abrió la ventana");
            Exigir(sesion.GetItemUses(Veneno) == 1 && reaccion.HitOn(antes.Hero).Damage == antes.Damage, "El clic en la carta ya usó el objeto");
            CapturarVentana("rx_03_ventana", ventana);
            string decia = ventana.actorText.text + " | " + ventana.impactText.text.Replace("\n", " / ");

            EscapeAction tecla = escape.Press();
            yield return 0.3f;
            Exigir(tecla == EscapeAction.None && !Abierta(), "Escape no cerró solo la ventana");
            Exigir(controlador.IsReactionPaused && !reaccion.ItemInUse.HasValue && sesion.GetItemUses(Veneno) == 1, "Escape gastó el objeto o aceptó el golpe");
            BelmontBatch.Capture("rx_04_tras_escape");

            Clic("rx_05_clic_en_la_carta", Carta(Veneno));
            yield return 0.5f;
            Clic("rx_06_cancelar", (RectTransform)ventana.cancelButton.transform);
            yield return 0.3f;
            Exigir(!Abierta() && controlador.IsReactionPaused && sesion.GetItemUses(Veneno) == 1, "CANCELAR no devolvió el objeto a la mano");

            Clic("rx_07_clic_en_la_carta", Carta(Veneno));
            yield return 0.5f;
            Clic("rx_08_usar_objeto", (RectTransform)ventana.confirmButton.transform);
            yield return 0.5f;
            BossHitPreview despues = reaccion.HitOn(antes.Hero);
            Exigir(!Abierta() && controlador.IsReactionPaused && sesion.GetItemUses(Veneno) == 0, "USAR OBJETO no usó el objeto");
            Exigir(despues.Damage < antes.Damage, "El veneno no bajó el golpe");
            BelmontBatch.Capture("rx_09_usado");
            yield return Aceptar(controlador, mano, "rx_10_aceptar");
            Exigir(antes.Hero.Health == despues.FinalHealth, $"El golpe dejó a {antes.Hero.DisplayName} con {antes.Hero.Health} PV y decía {despues.FinalHealth}");

            // Juicio Encadenado sobre dos. Hasta entonces, escudo: la segunda acción del Juez no hace daño.
            foreach (HeroCombatantState heroe in sesion.Heroes) heroe.SetShield(1000);
            yield return HastaUnHeroe(controlador, null);
            foreach (HeroCombatantState heroe in sesion.Heroes)
            {
                heroe.SetShield(0);
                heroe.SetHealth(heroe.MaxHealth);
            }
            sesion.Heroes[0].Chain();
            sesion.Heroes[1].Chain();
            sesion.Boss.ForceStrikeNextTurn();
            PonerEnLaMano(sesion, Veneno, Paso);
            yield return HastaElGolpe(controlador);
            reaccion = sesion.Reaction;
            Exigir(reaccion.Hits.Count == 2, $"Juicio Encadenado cae sobre {reaccion.Hits.Count}");
            Clic("rx_11_dos_heroes", Carta(Veneno));
            yield return 0.5f;
            Exigir(Abierta() && ventana.impactText.text.Split('\n').Length == 2, "La ventana no lleva una línea por héroe");
            CapturarVentana("rx_12_ventana_dos_heroes", ventana);
            decia += " || " + ventana.actorText.text + " | " + ventana.impactText.text.Replace("\n", " / ");
            Clic("rx_13_clic_afuera", (RectTransform)ventana.transform);
            yield return 0.3f;
            Exigir(!Abierta() && controlador.IsReactionPaused && sesion.GetItemUses(Veneno) == 1, "El clic afuera no devolvió el objeto a la mano");
            Clic("rx_14_objeto_para_uno_de_dos", Carta(Paso));
            yield return 0.5f;
            Exigir(!Abierta() && reaccion.AwaitingHeroFor == Paso && sesion.GetItemUses(Paso) == 1, "El objeto que puede ir a dos héroes no pide elegir en el tablero");
            BelmontBatch.Capture("rx_15_elegir_heroe");
            controlador.SelectReactionHero(sesion.Heroes[1].PartyIndex);
            yield return 0.5f;
            Exigir(!Abierta() && sesion.GetItemUses(Paso) == 0, "Elegir al héroe no usó el objeto");
            BelmontBatch.Capture("rx_16_elegido");
            BossHitPreview[] previstos = reaccion.Hits.ToArray();
            yield return Aceptar(controlador, mano, "rx_17_aceptar");
            foreach (BossHitPreview previsto in previstos)
                Exigir(previsto.Hero.Health == previsto.FinalHealth, $"El golpe dejó a {previsto.Hero.DisplayName} con {previsto.Hero.Health} PV y decía {previsto.FinalHealth}");
            _reaccion = "ventana abierta, cerrada (Escape, CANCELAR y clic afuera) y confirmada; decía: " + System.Text.RegularExpressions.Regex.Replace(decia, "<[^>]+>", string.Empty);
        }

        // ================================================================= pantallas
        /// <summary>
        /// Lo que una partida guiada no muestra (pn_*.png): el abismo de lejos y de lado, sin interfaz y con los encuadres de
        /// <c>BelmontBatch.QuickLook</c> (q_lejos, q_lateral); la pausa y Opciones, abiertas como con Escape; y la victoria y
        /// la derrota de verdad: el Juez con 1 PV recibe el ataque del primer héroe, y después, con la mesa recargada, el Juez
        /// golpea a los héroes con 1 PV hasta que caen todos. Falla si alguna pantalla no se abre.
        /// </summary>
        private static IEnumerator Pantallas()
        {
            yield return 1.5f;
            CombatController controlador = Object.FindAnyObjectByType<CombatController>();
            BoardManager3D tablero = Object.FindAnyObjectByType<BoardManager3D>();
            if (controlador == null || tablero == null) throw new InvalidOperationException("Sin CombatController o BoardManager3D en MesaAuto");
            yield return Empezar(controlador, tablero);
            yield return 2f;

            CapturarDesde("pn_lejos", new Vector3(0f, 21f, -27f), Quaternion.Euler(40f, 0f, 0f), 50f);
            CapturarDesde("pn_lateral", new Vector3(-14f, 4f, -9f), Quaternion.Euler(18f, 52f, 0f), 50f);

            MenuEscapeKey escape = Object.FindAnyObjectByType<MenuEscapeKey>();
            Exigir(escape != null, "MesaAuto no tiene MenuEscapeKey");
            Exigir(escape.Press() == EscapeAction.OpenPause, "Escape no abrió la pausa");
            yield return 1.5f;
            MenuScreen pausa = Object.FindObjectsByType<MenuScreen>(FindObjectsSortMode.None).FirstOrDefault(m => m.IsOpen);
            Exigir(pausa != null, "La pausa no quedó abierta");
            BelmontBatch.Capture("pn_pausa");
            pausa.OpenOptions();
            yield return 1.5f;
            OptionsPanel opciones = Object.FindAnyObjectByType<OptionsPanel>();
            Exigir(opciones != null && opciones.IsOpen, "Opciones no se abrió");
            BelmontBatch.Capture("pn_opciones");
            escape.Press();
            yield return 0.8f;
            escape.Press();
            yield return 0.8f;
            Exigir(!opciones.IsOpen && !pausa.IsOpen, "Escape no cerró Opciones y la pausa");

            // Victoria: el Juez con 1 PV recibe el ataque del primer héroe.
            yield return Esperar(controlador, 120f);
            Exigir(controlador.Session.CurrentHero != null, "Tras la preparación no juega ningún héroe");
            controlador.Session.Boss.SetHealth(1);
            yield return Accion(controlador, true, "pn_golpe_final", new[] { 0.35f, 0.85f, 1.25f, 1.7f });
            yield return HastaElFin(controlador, CombatPhase.Victory, "pn_victoria");

            // Derrota: la mesa se recarga y el Juez golpea a los héroes con 1 PV y sin escudo hasta que caen todos.
            UnityEngine.SceneManagement.SceneManager.LoadScene(Path.GetFileNameWithoutExtension(RutaEscena));
            yield return 2f;
            controlador = Object.FindAnyObjectByType<CombatController>();
            tablero = Object.FindAnyObjectByType<BoardManager3D>();
            if (controlador == null || tablero == null) throw new InvalidOperationException("Sin CombatController o BoardManager3D al recargar MesaAuto");
            yield return Empezar(controlador, tablero);
            float limite = Time.realtimeSinceStartup + 300f;
            while (!controlador.Session.IsTerminal)
            {
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("Los héroes no caen");
                foreach (HeroCombatantState heroe in controlador.Session.Heroes)
                {
                    if (!heroe.IsAlive) continue;
                    heroe.SetHealth(1);
                    heroe.SetShield(0);
                }
                if (controlador.Session.CurrentHero != null && controlador.Session.Phase != CombatPhase.BossTurn)
                    yield return TerminarTurno(controlador, null);
                else
                {
                    AceptarGolpe(controlador);
                    if (!controlador.IsPresentationBusy && controlador.Session.Phase == CombatPhase.ItemReward) controlador.AcceptItemReward(0);
                    yield return null;
                }
            }
            yield return HastaElFin(controlador, CombatPhase.Defeat, "pn_derrota");
        }

        // ================================================================= menú inicial
        /// <summary>
        /// El menú principal encima de la mesa (mi_*.png). Al abrir MesaAuto el menú está en pantalla, la isla gira detrás
        /// (dos cuadros separados por 5 s; el segundo también sin interfaz), Escape no hace nada y no hay casillas especiales.
        /// Jugar: cinco cuadros de la bajada de la cámara, la llegada y la mesa tras el reparto, que ya tiene casillas
        /// especiales. Después, Menú principal desde la pausa vuelve al menú sobre la mesa y Reiniciar entra directo, sin
        /// menú. Falla si algo de eso no pasa.
        /// </summary>
        private static IEnumerator MenuInicial()
        {
            yield return 1.2f;
            MainMenuIntro intro = Object.FindAnyObjectByType<MainMenuIntro>();
            CombatController controlador = Object.FindAnyObjectByType<CombatController>();
            MenuEscapeKey escape = Object.FindAnyObjectByType<MenuEscapeKey>();
            Exigir(intro != null && controlador != null && escape != null, "MesaAuto no tiene MainMenuIntro, CombatController o MenuEscapeKey");
            MenuScreen menu = PantallaAbierta();
            Exigir(intro.IsShowingMenu && menu != null, "MesaAuto no abrió con el menú principal");
            Exigir(!controlador.HasActiveSlotEffect, "Las casillas especiales se repartieron con el menú abierto");
            Exigir(escape.Press() == EscapeAction.None, "Escape hizo algo con el menú principal abierto");
            yield return 0.5f;
            Exigir(menu.IsOpen && PantallasAbiertas() == 1, "Escape cambió algo con el menú principal abierto");
            BelmontBatch.Capture("mi_menu_1");
            yield return 5f;
            BelmontBatch.Capture("mi_menu_2");
            BelmontBatch.Capture("mi_menu_2_sin_ui", false);

            // Jugar, como el botón: el menú se va, la cámara baja a la mesa y aparece el HUD.
            menu.Play();
            Exigir(intro.IsEntering, "Jugar no empezó la entrada a la mesa");
            float[] instantes = { 0.3f, 0.75f, 1.2f, 1.65f, 2.05f };
            float antes = 0f;
            for (int i = 0; i < instantes.Length; i++)
            {
                yield return instantes[i] - antes;
                antes = instantes[i];
                BelmontBatch.Capture($"mi_jugar_{i + 1}");
            }
            yield return 0.5f;
            Exigir(intro.HasEntered, "La cámara no llegó a la mesa");
            Exigir(!menu.isActiveAndEnabled, "El menú principal sigue en pantalla tras Jugar");
            BelmontBatch.Capture("mi_jugar_llegada");
            float limite = Time.realtimeSinceStartup + 40f;
            while (controlador.IsPresentationBusy)
            {
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("El reparto de casillas especiales no termina");
                yield return null;
            }
            yield return 1f;
            Exigir(controlador.HasActiveSlotEffect, "Tras Jugar no se repartieron las casillas especiales");
            BelmontBatch.Capture("mi_mesa");

            // Menú principal desde la pausa: la mesa se recarga con el menú encima.
            Exigir(escape.Press() == EscapeAction.OpenPause, "Escape no abrió la pausa en la preparación");
            yield return 1f;
            MenuScreen pausa = PantallaAbierta();
            Exigir(pausa != null, "La pausa no quedó abierta");
            pausa.GoToMenu();
            yield return 2.5f;
            intro = Object.FindAnyObjectByType<MainMenuIntro>();
            Exigir(intro != null && intro.IsShowingMenu && PantallaAbierta() != null, "Menú principal no volvió al menú sobre la mesa");
            BelmontBatch.Capture("mi_volver_al_menu");

            // Reiniciar desde la pausa: la mesa se recarga y se entra directo, sin menú.
            intro.EnterGameImmediately();
            yield return 1f;
            escape = Object.FindAnyObjectByType<MenuEscapeKey>();
            Exigir(escape != null && escape.Press() == EscapeAction.OpenPause, "Escape no abrió la pausa tras entrar");
            yield return 1f;
            pausa = PantallaAbierta();
            Exigir(pausa != null, "La pausa no quedó abierta");
            pausa.Restart();
            yield return 2.5f;
            intro = Object.FindAnyObjectByType<MainMenuIntro>();
            Exigir(intro != null && intro.HasEntered && PantallaAbierta() == null, "Reiniciar mostró el menú principal");
            BelmontBatch.Capture("mi_reiniciar");
            _menuInicial = "OK (menú sobre la mesa, Jugar, Menú principal y Reiniciar)";
        }

        private static MenuScreen PantallaAbierta()
            => Object.FindObjectsByType<MenuScreen>(FindObjectsSortMode.None).FirstOrDefault(m => m.IsOpen);

        private static int PantallasAbiertas()
            => Object.FindObjectsByType<MenuScreen>(FindObjectsSortMode.None).Count(m => m.IsOpen);

        /// <summary>Quita el menú principal sin transición si está en pantalla; true si lo quitó.</summary>
        private static bool SaltarMenu()
        {
            MainMenuIntro intro = Object.FindAnyObjectByType<MainMenuIntro>();
            if (intro == null || intro.HasEntered) return false;
            intro.EnterGameImmediately();
            return true;
        }

        /// <summary>Captura sin interfaz con la cámara del juego en otra pose, y la devuelve a la suya.</summary>
        private static void CapturarDesde(string captura, Vector3 posicion, Quaternion giro, float campo)
        {
            Camera camara = Camera.main;
            Exigir(camara != null, "MesaAuto no tiene Main Camera");
            Vector3 posicionAntes = camara.transform.position;
            Quaternion giroAntes = camara.transform.rotation;
            float campoAntes = camara.fieldOfView;
            try
            {
                camara.transform.SetPositionAndRotation(posicion, giro);
                camara.fieldOfView = campo;
                BelmontBatch.Capture(captura, false);
            }
            finally
            {
                camara.transform.SetPositionAndRotation(posicionAntes, giroAntes);
                camara.fieldOfView = campoAntes;
            }
        }

        /// <summary>
        /// Espera al desenlace <paramref name="fin"/>: captura el título mientras dura la presentación (uno cada 0,6 s, seis
        /// como mucho) y la pantalla de fin cuando ha terminado de entrar. Falla si la pantalla no se abre.
        /// </summary>
        private static IEnumerator HastaElFin(CombatController controlador, CombatPhase fin, string prefijo)
        {
            float limite = Time.realtimeSinceStartup + 120f;
            while (controlador.Session.Phase != fin)
            {
                AceptarGolpe(controlador);
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("El combate no llega a " + fin);
                yield return null;
            }
            float inicio = Time.realtimeSinceStartup;
            int cuadro = 0;
            while (controlador.IsPresentationBusy)
            {
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("La presentación de " + fin + " no termina");
                if (cuadro < 6 && Time.realtimeSinceStartup - inicio > cuadro * 0.6f) BelmontBatch.Capture($"{prefijo}_titulo_{++cuadro}");
                yield return null;
            }
            yield return 2.5f;
            MenuScreen pantalla = Object.FindObjectsByType<MenuScreen>(FindObjectsSortMode.None).FirstOrDefault(m => m.IsOpen);
            Exigir(pantalla != null, "La pantalla de " + fin + " no se abrió");
            BelmontBatch.Capture(prefijo);
        }

        private static void Exigir(bool condicion, string fallo)
        {
            if (!condicion) throw new InvalidOperationException(fallo);
        }

        /// <summary>La mano pasa a ser exactamente esa (un uso de cada objeto).</summary>
        private static void PonerEnLaMano(CombatSession sesion, params CombatItemKind[] objetos)
        {
            var inventario = (CombatInventory)typeof(CombatSession)
                .GetField("_inventory", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(sesion);
            inventario.Clear();
            foreach (CombatItemKind objeto in objetos) inventario.Add(objeto);
        }

        /// <summary>Termina los turnos de los héroes y espera a que el golpe del Juez quede quieto en el aire, con la mano abierta.</summary>
        private static IEnumerator HastaElGolpe(CombatController controlador)
        {
            while (controlador.Session.Phase != CombatPhase.BossTurn) yield return TerminarTurno(controlador, null);
            float limite = Time.realtimeSinceStartup + 60f;
            while (!controlador.IsReactionPaused)
            {
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("El golpe del Juez no se paró en el aire");
                yield return null;
            }
            yield return 0.6f;
        }

        /// <summary>Un clic en ACEPTAR, y espera a que el golpe caiga.</summary>
        private static IEnumerator Aceptar(CombatController controlador, CombatItemHandView mano, string captura)
        {
            PendingBossAction golpe = controlador.Session.PendingBossAction;
            Clic(captura, (RectTransform)mano.contextButton.transform);
            float limite = Time.realtimeSinceStartup + 30f;
            while (controlador.Session.PendingBossAction == golpe)
            {
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("El golpe aceptado no cae");
                yield return null;
            }
        }

        /// <summary>
        /// Un clic en un elemento de la interfaz por el camino del ratón (pulsar, soltar y clic): lo recibe lo primero que haya bajo
        /// el puntero, y falla si es otra cosa. Dentro de una captura, como en <see cref="Marcas"/>: fuera de ella la interfaz no
        /// está a 1920×1080. La interfaz se dibuja antes de mirar: si no, en la segunda captura de un mismo cuadro el puntero no
        /// encuentra nada.
        /// </summary>
        private static void Clic(string captura, RectTransform destino)
        {
            string fallo = null;
            BelmontBatch.Capture(captura, true, () =>
            {
                destino.GetComponentInParent<Canvas>().rootCanvas.worldCamera.Render();
                // Por arriba: las cartas de la mano asoman desde el borde de la pantalla.
                Rect rect = destino.rect;
                Vector3 punto = destino.TransformPoint(new Vector2(rect.center.x, Mathf.Lerp(rect.yMin, rect.yMax, 0.8f)));
                var datos = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(Camera.main, punto), button = PointerEventData.InputButton.Left };
                var golpes = new List<RaycastResult>();
                EventSystem.current.RaycastAll(datos, golpes);
                if (golpes.Count == 0 || !golpes[0].gameObject.transform.IsChildOf(destino))
                {
                    fallo = $"{captura}: el clic en {destino.name} lo recibe {(golpes.Count > 0 ? golpes[0].gameObject.name : "nadie")}";
                    return;
                }
                datos.pointerPressRaycast = datos.pointerCurrentRaycast = golpes[0];
                ExecuteEvents.ExecuteHierarchy(golpes[0].gameObject, datos, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.ExecuteHierarchy(golpes[0].gameObject, datos, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.ExecuteHierarchy(golpes[0].gameObject, datos, ExecuteEvents.pointerClickHandler);
            });
            Exigir(fallo == null, fallo);
        }

        /// <summary>Captura la ventana de confirmación y falla si su descripción o su efecto no caben en su sitio.</summary>
        private static void CapturarVentana(string captura, CombatItemConfirmationView ventana)
        {
            string fallo = null;
            BelmontBatch.Capture(captura, true, () =>
            {
                foreach (Text texto in new[] { ventana.actorText, ventana.descriptionText, ventana.impactText })
                    if (texto.preferredHeight > texto.rectTransform.rect.height + 0.5f) fallo = $"{captura}: «{texto.text}» no cabe en {texto.name}";
            });
            Exigir(fallo == null, fallo);
        }

        /// <summary>
        /// El héroe activo se mueve a una casilla especial por el mismo camino que el ratón (si no puede moverse, terminan
        /// turnos hasta uno que pueda). Compara la regla con lo que se ve en todas las casillas antes y durante un latido entero
        /// después, y falla si una que no es la pisada pierde su efecto o su color. Con la carta en el aire solo captura: ahí
        /// manda el resalte de destinos.
        /// </summary>
        private static IEnumerator MoverAEspecial(CombatController controlador, BoardManager3D tablero, string prefijo)
        {
            TableInteractionController mesa = Object.FindAnyObjectByType<TableInteractionController>();
            var soltar = typeof(TableInteractionController).GetMethod("Commit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (mesa == null || soltar == null) throw new InvalidOperationException("Sin TableInteractionController.Commit");
            yield return Esperar(controlador, 120f);
            for (int turno = 0; turno < 12 && !controlador.Session.CurrentHero.CanMoveThisTurn; turno++)
            {
                foreach (HeroCombatantState heroe in controlador.Session.Heroes) if (heroe.IsAlive) heroe.SetHealth(heroe.MaxHealth);
                yield return TerminarTurno(controlador, null);
                yield return HastaUnHeroe(controlador, null);
                yield return Esperar(controlador, 120f);
            }
            List<BoardSlot> especiales = tablero.Slots.Where(s => controlador.TryGetSlotEffect(s, out _)).ToList();
            BoardSlot destino = especiales.FirstOrDefault(s => !s.IsOccupied);
            if (destino == null) { Debug.Log($"[VfxPartida] {prefijo}: no queda ninguna casilla especial libre"); yield break; }
            CompararCasillas(controlador, tablero, especiales, prefijo + " antes");
            BelmontBatch.Capture(prefijo + "_0_antes");

            controlador.ChooseMove();
            yield return 1.6f;
            if (!mesa.IsHoldingCard) throw new InvalidOperationException(prefijo + ": la carta no se levantó");
            BelmontBatch.Capture(prefijo + "_1_en_el_aire");
            soltar.Invoke(mesa, new object[] { destino });
            especiales.Remove(destino);
            float inicio = Time.time;
            for (int cuadro = 0; Time.time - inicio < 6f || controlador.IsPresentationBusy;)
            {
                CompararCasillas(controlador, tablero, especiales, $"{prefijo} {Time.time - inicio:F1} s después");
                if (cuadro < 12 && Time.time - inicio > cuadro * 0.5f) BelmontBatch.Capture($"{prefijo}_2_{++cuadro:00}");
                yield return null;
            }
        }

        /// <summary>Falla si una casilla especial perdió su efecto o su color, o si otra se ve especial sin serlo.</summary>
        private static void CompararCasillas(CombatController controlador, BoardManager3D tablero, List<BoardSlot> especiales, string momento)
        {
            var bloque = new MaterialPropertyBlock();
            foreach (BoardSlot casilla in tablero.Slots)
            {
                bool efecto = controlador.TryGetSlotEffect(casilla, out SlotEffectDefinition definicion);
                string donde = $"{momento}: {(casilla.Section != null ? casilla.Section.name : "sin sección")} {casilla.GridPosition}";
                if (efecto != especiales.Contains(casilla) || efecto != casilla.HasSpecialEffect)
                    throw new InvalidOperationException($"{donde} · debía ser especial: {especiales.Contains(casilla)}, regla: {efecto}, se ve: {casilla.HasSpecialEffect}");
                if (!efecto) continue;
                ((Renderer)new SerializedObject(casilla).FindProperty("cuerpo").objectReferenceValue).GetPropertyBlock(bloque);
                if (bloque.GetColor("_Color") != definicion.Color) throw new InvalidOperationException($"{donde} · {definicion.DisplayName} no lleva su color");
            }
        }

        /// <summary>
        /// Termina el turno del héroe cuando la presentación y la recompensa de su golpe han acabado (antes, el juego lo
        /// rechaza). Con <paramref name="captura"/>, guarda el tablero justo antes.
        /// </summary>
        private static IEnumerator TerminarTurno(CombatController controlador, string captura)
        {
            HeroCombatantState heroe = controlador.Session.CurrentHero;
            float limite = Time.realtimeSinceStartup + 120f;
            yield return 1.5f;
            yield return Esperar(controlador, 120f);
            yield return 1.5f;
            if (captura != null) BelmontBatch.Capture(captura);
            while (controlador.Session.CurrentHero == heroe && controlador.Session.Phase != CombatPhase.BossTurn)
            {
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("El turno no termina");
                controlador.EndTurn();
                yield return null;
            }
        }

        /// <summary>
        /// Espera a que vuelva a jugar un héroe; con <paramref name="prefijo"/>, captura un cuadro cada 0,4 s y, mientras haya
        /// mazos del Juez en la mesa, uno cada 0,1 s.
        /// </summary>
        private static IEnumerator HastaUnHeroe(CombatController controlador, string prefijo)
        {
            float inicio = Time.time;
            float limite = Time.realtimeSinceStartup + 180f;
            int cuadro = 0, cuadroMazo = 0;
            float ultimoMazo = float.MinValue;
            yield return 0.1f;
            while (controlador.Session.Phase == CombatPhase.BossTurn || controlador.IsPresentationBusy)
            {
                AceptarGolpe(controlador);
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("El evento del Juez no termina");
                if (prefijo != null)
                {
                    int enLaMesa = Object.FindObjectsByType<MartilloJuez>(FindObjectsSortMode.None).Length;
                    _mazos = Mathf.Max(_mazos, enLaMesa);
                    if (enLaMesa > 0 && cuadroMazo < 60 && Time.time - ultimoMazo > 0.1f)
                    {
                        ultimoMazo = Time.time;
                        BelmontBatch.Capture($"{prefijo}_mazo_{++cuadroMazo:00}");
                    }
                    else if (cuadro < 40 && Time.time - inicio > cuadro * 0.4f) BelmontBatch.Capture($"{prefijo}_{++cuadro:00}");
                }
                yield return null;
            }
        }

        private static Vector2 CentroEnPantalla(RectTransform marca)
            => RectTransformUtility.WorldToScreenPoint(Camera.main, marca.TransformPoint(marca.rect.center));

        /// <summary>
        /// Los tres héroes juntos en una sección, dos en la fila de delante y uno detrás (para Ofrenda y Muralla). Primero
        /// la de la derecha: allí "detrás" queda a la derecha en pantalla y se ve el dibujo de las palabras clave girado.
        /// </summary>
        private static void Colocar(BoardManager3D tablero)
        {
            Card3D[] cartas = Object.FindObjectsByType<Card3D>(FindObjectsSortMode.None).OrderBy(c => c.CardKey).ToArray();
            List<BoardSlot> libres = tablero.Slots.Where(s => s != null && s.gameObject.activeInHierarchy).ToList();
            BoardSlot Buscar(string seccion, int x, int y) => libres.FirstOrDefault(s => s.Section != null && s.Section.name == seccion && s.GridPosition == new Vector2Int(x, y));
            BoardSlot[] elegidas = null;
            foreach (string seccion in new[] { "Seccion_Derecha", "Seccion_Abajo", "Seccion_Izquierda" })
            {
                for (int x = 0; x < 2 && elegidas == null; x++)
                {
                    BoardSlot a = Buscar(seccion, x, 0), b = Buscar(seccion, x + 1, 0), c = Buscar(seccion, x + 1, 1);
                    if (a != null && b != null && c != null) elegidas = new[] { a, b, c };
                }
                if (elegidas != null) break;
            }
            if (elegidas == null) elegidas = libres.Take(3).ToArray();
            for (int i = 0; i < 3 && i < cartas.Length && i < elegidas.Length; i++)
            {
                if (!tablero.TryPlace(cartas[i], elegidas[i])) Debug.LogWarning("[VfxPartida] No se pudo colocar " + cartas[i].name);
                cartas[i].SetTargetImmediate(elegidas[i].PlacePoint, elegidas[i].PlaceRotation);
            }
        }

        private static IEnumerator Accion(CombatController controlador, bool ataque, string prefijo, float[] tiempos)
        {
            if (ataque) controlador.ChooseBasicAttack();
            else controlador.ChooseAbility();
            PendingRoll pendiente = controlador.Session.PendingRoll;
            if (pendiente == null)
            {
                Debug.LogWarning($"[VfxPartida] {prefijo}: la acción no produjo tirada");
                yield break;
            }
            float limite = Time.realtimeSinceStartup + 60f;
            while (!pendiente.Roll.IsResolved || controlador.IsPresentationBusy)
            {
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("Dados de " + prefijo);
                yield return null;
            }
            yield return 0.6f;
            controlador.ConfirmRoll();
            float inicio = Time.time;
            for (int i = 0; i < tiempos.Length; i++)
            {
                while (Time.time - inicio < tiempos[i]) yield return null;
                BelmontBatch.Capture($"{prefijo}_{i + 1}");
            }
        }

        /// <summary>
        /// Abre la carta en grande del héroe (como un clic sobre ella), captura y la cierra. Con <paramref name="palabras"/>,
        /// muestra además el dibujo de cada palabra clave (detrás, adyacentes, frente) y lo captura.
        /// </summary>
        private static IEnumerator CapturarDetalle(CombatController controlador, HeroCombatantState heroe, string nombre, bool palabras = false)
        {
            CombatActionMenuUI menu = Object.FindAnyObjectByType<CombatActionMenuUI>();
            Card3D carta = Object.FindObjectsByType<Card3D>(FindObjectsSortMode.None)
                .FirstOrDefault(c => controlador.TryGetHero(c, out HeroCombatantState h) && h == heroe);
            if (menu == null || carta == null) yield break;
            var abrir = typeof(CombatActionMenuUI).GetMethod("OpenDetail", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var cerrar = typeof(CombatActionMenuUI).GetMethod("CloseDetail", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (abrir == null || cerrar == null) yield break;
            abrir.Invoke(menu, new object[] { carta });
            yield return 1.2f;
            BelmontBatch.Capture(nombre);
            if (palabras)
            {
                CombatCardDetailView vista = Object.FindAnyObjectByType<CombatCardDetailView>();
                Canvas lienzo = vista != null ? vista.GetComponentInParent<Canvas>() : null;
                var punto = new Vector2(Screen.width * 0.36f, Screen.height * 0.62f);
                foreach ((CombatKeyword palabra, string sufijo) in new[] { (CombatKeyword.Behind, "detras"), (CombatKeyword.Adjacent, "adyacentes"), (CombatKeyword.Front, "frente") })
                {
                    CombatKeywordTooltipUI.Show(palabra, punto, lienzo);
                    yield return 0.6f;
                    BelmontBatch.Capture($"{nombre}_palabra_{sufijo}");
                }
                CombatKeywordTooltipUI.Hide();
            }
            cerrar.Invoke(menu, null);
            yield return 0.5f;
        }

        /// <summary>
        /// Las casillas especiales laten todas con el mismo reloj (BoardSlot.LatidoEn): un cuadro al empezar el ciclo
        /// (apagadas) y otro a la mitad (encendidas).
        /// </summary>
        private static IEnumerator CapturarLatido()
        {
            const float Periodo = 4.5f;
            float hastaApagado = Periodo - Mathf.Repeat(Time.time, Periodo);
            yield return hastaApagado;
            BelmontBatch.Capture("vj_casillas_apagadas");
            yield return Periodo * 0.5f;
            BelmontBatch.Capture("vj_casillas_encendidas");
        }

        /// <summary>El anuncio de la segunda fase del Juez y la isla que se parte: un cuadro cada 0,4 s mientras dura.</summary>
        private static IEnumerator CapturarFase(CombatController controlador)
        {
            float inicio = Time.time;
            int cuadro = 0;
            while (cuadro < 18 && Time.time - inicio < 14f)
            {
                AceptarGolpe(controlador);
                BossCombatantState juez = controlador.Session.Boss;
                bool enFase = juez != null && juez.PhaseIndex >= 0;
                if (enFase && _fase == "sin provocar") _fase = "provocada";
                if (enFase && Time.time - inicio > cuadro * 0.4f)
                {
                    BelmontBatch.Capture($"vj_fase2_{++cuadro:00}");
                    if (_fase == "provocada") _fase = "provocada y grabada";
                }
                if (!controlador.IsPresentationBusy && cuadro > 0 && Time.time - inicio > 6f) break;
                yield return null;
            }
        }

        private static IEnumerator TurnoDelJuez(CombatController controlador, int turno)
        {
            float inicio = Time.time;
            int cuadro = 0;
            while (controlador.Session.Phase == CombatPhase.BossTurn || controlador.IsPresentationBusy)
            {
                AceptarGolpe(controlador);
                if (Time.time - inicio > 30f) break;
                if (Time.time - inicio > cuadro * 0.6f + 1.2f && cuadro < 14) BelmontBatch.Capture($"vj_{turno + 1}_juez_{++cuadro:00}");
                if (!controlador.IsPresentationBusy && controlador.Session.Phase == CombatPhase.ItemReward) controlador.AcceptItemReward(0);
                yield return null;
            }
        }

        /// <summary>
        /// DAI-37: si un objeto de la mano mejora el golpe del Juez, el juego se queda parado hasta que alguien lo acepta.
        /// Aquí nadie juega objetos: se acepta al momento. Con el juego parado <c>Time.time</c> no avanza, así que sin esto los
        /// límites de tiempo de estos bucles no saltarían nunca.
        /// </summary>
        private static void AceptarGolpe(CombatController controlador)
        {
            if (controlador.IsReactionPaused) controlador.AcceptReaction();
        }

        private static IEnumerator Esperar(CombatController controlador, float segundos)
        {
            float limite = Time.realtimeSinceStartup + segundos;
            while (controlador.IsPresentationBusy || controlador.Session.Phase == CombatPhase.ItemReward)
            {
                AceptarGolpe(controlador);
                if (!controlador.IsPresentationBusy && controlador.Session.Phase == CombatPhase.ItemReward) controlador.AcceptItemReward(0);
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("Presentación");
                yield return null;
            }
            yield return 0.3f;
        }
    }
}
