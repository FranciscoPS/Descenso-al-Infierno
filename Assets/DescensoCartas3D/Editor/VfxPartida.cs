using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Partida guiada para revisar los efectos con volumen en el juego de verdad (Play, con la cámara, el director de
    /// cámara, el ritmo y la UI del combate). Coloca a los tres héroes juntos en la sección de abajo, acepta las
    /// recompensas y juega dos rondas: en la primera el Mago ataca, el Ahorcado usa Ofrenda y el Golem Muralla de
    /// Piedra; en la segunda el Mago usa Pacto Arcano y los otros dos atacan; el Juez actúa entre medias. Captura
    /// cuadros de cada acción en Logs/BelmontCaptures/vj_*.png y escribe Logs/BelmontCaptures/vfx_partida.txt con los
    /// errores de ejecución que hayan salido. Batch:
    /// <c>-executeMethod DescensoCartas3D.EditorTools.VfxPartida.Grabar</c> (sale con 1 si hubo errores).
    /// </summary>
    [InitializeOnLoad]
    public static class VfxPartida
    {
        private const string Bandera = "VfxPartida.Activa";
        private const string Salida = "Logs/BelmontCaptures";
        private const string RutaEscena = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
        private static readonly Stack<IEnumerator> Rutinas = new Stack<IEnumerator>();
        private static readonly List<string> Errores = new List<string>();
        private static double _esperaHasta;

        static VfxPartida()
        {
            EditorApplication.update -= Actualizar;
            EditorApplication.update += Actualizar;
            EditorApplication.playModeStateChanged -= AlCambiarPlay;
            EditorApplication.playModeStateChanged += AlCambiarPlay;
        }

        /// <summary>Entrada para -executeMethod: abre MesaAuto, entra en Play y juega.</summary>
        public static void Grabar()
        {
            SessionState.SetBool(Bandera, true);
            EditorSceneManager.OpenScene(RutaEscena, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        private static void AlCambiarPlay(PlayModeStateChange estado)
        {
            if (estado != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Bandera, false)) return;
            SessionState.SetBool(Bandera, false);
            Errores.Clear();
            Application.logMessageReceived -= AlRegistrar;
            Application.logMessageReceived += AlRegistrar;
            Rutinas.Clear();
            Rutinas.Push(Partida());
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
            string informe = (bien ? "OK" : "FALLO") + $" · errores de ejecución: {Errores.Count}\n\n" + string.Join("\n\n", Errores);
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
            Colocar(tablero);
            yield return 0.4f;
            ReadyController listo = Object.FindAnyObjectByType<ReadyController>();
            if (listo != null) listo.SendMessage("OnReadyPressed");
            yield return Esperar(controlador, 120f);

            // Ronda 1: los tres usan su habilidad (el Pacto se prueba aunque el Juez mate luego al Mago). Ronda 2: atacan.
            var vueltas = new Dictionary<string, int>();
            bool recargaCapturada = false;
            for (int turno = 0; turno < 6; turno++)
            {
                yield return Esperar(controlador, 120f);
                if (controlador.Session.IsTerminal) break;
                HeroCombatantState heroe = controlador.Session.CurrentHero;
                if (heroe == null) { yield return 0.5f; continue; }
                string id = heroe.Definition != null ? heroe.Definition.Id : heroe.DisplayName;
                vueltas.TryGetValue(id, out int vuelta);
                vueltas[id] = vuelta + 1;
                if (!recargaCapturada && heroe.AbilityCooldownRemaining > 0)
                {
                    // El botón Habilidad con su reloj de recarga y los turnos que faltan.
                    yield return CapturarDetalle(controlador, heroe, $"vj_{turno + 1}_{id}_detalle_recarga");
                    recargaCapturada = true;
                }
                bool ataque = vuelta > 0;
                yield return Accion(controlador, ataque, $"vj_{turno + 1}_{id}_{(ataque ? "ataque" : "habilidad")}",
                    ataque ? new[] { 0.35f, 0.85f, 1.25f, 1.7f, 2.4f } : new[] { 0.5f, 1.2f, 2f, 2.5f, 3.1f, 3.8f, 4.6f });
                yield return Esperar(controlador, 60f);
                controlador.EndTurn();
                yield return 0.2f;
                if (controlador.Session.Phase == CombatPhase.BossTurn) yield return TurnoDelJuez(controlador, turno + 1);
            }
            yield return Esperar(controlador, 120f);
            BelmontBatch.Capture("vj_fin");
        }

        /// <summary>Los tres héroes juntos en la sección de abajo: dos en la fila de delante y uno detrás (para Ofrenda y Muralla).</summary>
        private static void Colocar(BoardManager3D tablero)
        {
            Card3D[] cartas = Object.FindObjectsByType<Card3D>(FindObjectsSortMode.None).OrderBy(c => c.CardKey).ToArray();
            List<BoardSlot> libres = tablero.Slots.Where(s => s != null && s.gameObject.activeInHierarchy).ToList();
            BoardSlot Buscar(string seccion, int x, int y) => libres.FirstOrDefault(s => s.Section != null && s.Section.name == seccion && s.GridPosition == new Vector2Int(x, y));
            BoardSlot[] elegidas = null;
            foreach (string seccion in new[] { "Seccion_Abajo", "Seccion_Izquierda", "Seccion_Derecha" })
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

        /// <summary>Abre la carta en grande del héroe (como un clic sobre ella), captura y la cierra.</summary>
        private static IEnumerator CapturarDetalle(CombatController controlador, HeroCombatantState heroe, string nombre)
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
            cerrar.Invoke(menu, null);
            yield return 0.5f;
        }

        private static IEnumerator TurnoDelJuez(CombatController controlador, int turno)
        {
            float inicio = Time.time;
            int cuadro = 0;
            while (controlador.Session.Phase == CombatPhase.BossTurn || controlador.IsPresentationBusy)
            {
                if (Time.time - inicio > 30f) break;
                if (Time.time - inicio > cuadro * 0.6f + 1.2f && cuadro < 14) BelmontBatch.Capture($"vj_{turno + 1}_juez_{++cuadro:00}");
                if (!controlador.IsPresentationBusy && controlador.Session.Phase == CombatPhase.ItemReward) controlador.AcceptItemReward(0);
                yield return null;
            }
        }

        private static IEnumerator Esperar(CombatController controlador, float segundos)
        {
            float limite = Time.realtimeSinceStartup + segundos;
            while (controlador.IsPresentationBusy || controlador.Session.Phase == CombatPhase.ItemReward)
            {
                if (!controlador.IsPresentationBusy && controlador.Session.Phase == CombatPhase.ItemReward) controlador.AcceptItemReward(0);
                if (Time.realtimeSinceStartup > limite) throw new TimeoutException("Presentación");
                yield return null;
            }
            yield return 0.3f;
        }
    }
}
