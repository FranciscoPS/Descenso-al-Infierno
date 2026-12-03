using System;
using System.Collections.Generic;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Utilidades compartidas por los tests de combate. Construyen una <see cref="CombatSession"/>
    /// sin escena: un tablero vacío, fuentes de azar fijas (siempre el mínimo o siempre el máximo)
    /// y héroes de prueba. Los tests viven en una carpeta <c>Editor</c> porque el juego no usa
    /// .asmdef: solo el ensamblado Assembly-CSharp-Editor puede referenciar Assembly-CSharp.
    /// </summary>
    internal static class CombatTestKit
    {
        /// <summary>×10 como la vida del juego (DAI-33): los héroes de prueba aguantan lo mismo que antes frente a tiradas ×10.</summary>
        public const int DefaultHeroHealth = 1000;

        /// <summary>Un héroe de prueba sin habilidad: 1d6 de ataque salvo que se indique otro dado.</summary>
        public static HeroDefinition Hero(string id, int speed, int health = DefaultHeroHealth, DiceSpec? attack = null, AbilityDefinition ability = null)
            => new HeroDefinition(id, id, id, "prueba", health, speed, attack ?? new DiceSpec(1, 6), ability, Color.white);

        /// <summary>El índice de grupo de cada héroe es su posición en la lista.</summary>
        public static List<HeroCombatantState> Party(params HeroDefinition[] definitions)
        {
            var heroes = new List<HeroCombatantState>(definitions.Length);
            for (int i = 0; i < definitions.Length; i++)
                heroes.Add(new HeroCombatantState(definitions[i], i));
            return heroes;
        }

        /// <summary>Tres héroes de prueba con velocidades 3, 2 y 1 (actúan en el orden de la lista).</summary>
        public static List<HeroCombatantState> DefaultParty(int health = DefaultHeroHealth)
            => Party(Hero("h0", 3, health), Hero("h1", 2, health), Hero("h2", 1, health));

        /// <summary>Un jefe sin fases cuyo golpe cargado queda fuera del alcance del test (intervalo 1000).</summary>
        public static BossDefinition PassiveBoss(int health = 10000, int chargedStrikeInterval = 1000, int chainTargets = 1, params BossPhaseDefinition[] phases)
            => new BossDefinition("jefe_prueba", "Jefe de prueba", health, new DiceSpec(2, 8), "Golpe", chargedStrikeInterval, chainTargets, phases);

        /// <summary>
        /// Un jefe sin fases como <see cref="PassiveBoss"/> pero con 3d8 de ataque: con las caras fijadas a mano
        /// (<see cref="ThrowJudge"/>) el golpe puede valer de 3 a 24 (×10 = de 30 a 240).
        /// </summary>
        public static BossDefinition HittingBoss(int chargedStrikeInterval = 1000, int chainTargets = 1, int health = 10000)
            => new BossDefinition("jefe_prueba", "Jefe de prueba", health, new DiceSpec(3, 8), "Golpe", chargedStrikeInterval, chainTargets);

        /// <summary>
        /// Deja en la mano exactamente estos objetos (uno de cada, sin repetir). Toma el inventario privado de la sesión
        /// por reflexión, igual que <see cref="KeepStartingItems"/> toma el catálogo, y no toca el catálogo: los números de
        /// los objetos (Fragmento de luz, Un paso atrás) se siguen leyendo de él.
        /// </summary>
        public static void SetHand(CombatSession session, params CombatItemKind[] kinds)
        {
            System.Reflection.FieldInfo field = typeof(CombatSession).GetField("_inventory",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var inventory = (CombatInventory)field.GetValue(session);
            inventory.Clear();
            for (int i = 0; i < kinds.Length; i++) inventory.Add(kinds[i]);
        }

        /// <summary>
        /// Prepara la siguiente acción del Juez y fija las caras de su tirada física, sin resolverla. Exige una sesión
        /// creada con dados físicos del jefe. Devuelve la acción pendiente.
        /// </summary>
        public static PendingBossAction ThrowJudge(CombatSession session, params int[] faces)
        {
            Succeeds(session.PrepareNextBossAction(), "Preparar la acción del jefe");
            PendingBossAction pending = session.PendingBossAction;
            Assert.That(pending, Is.Not.Null, "No hay una acción pendiente del jefe.");
            Assert.That(pending.Roll, Is.Not.Null, "La acción del jefe no tiene tirada.");
            Assert.That(session.CompletePhysicalBossRoll(pending, pending.Roll.Revision, faces), Is.True,
                "No se pudieron fijar las caras de la tirada del jefe.");
            return pending;
        }

        /// <summary>
        /// Usa un objeto de la mano sobre el golpe pendiente del Juez como lo hace el jugador: un clic en la carta y USAR OBJETO
        /// en la ventana. Para los objetos que no piden elegir héroe.
        /// </summary>
        public static void UseOnHit(CombatSession session, CombatItemKind kind)
        {
            Succeeds(session.UseReactionItem(kind), $"Usar {kind}");
            Succeeds(session.ConfirmReactionItem(), $"Confirmar {kind}");
        }

        /// <summary>Deja caer el golpe pendiente del Juez: acepta la reacción si está abierta y resuelve la acción.</summary>
        public static void LandHit(CombatSession session)
        {
            if (session.IsBossReactionOpen) Succeeds(session.AcceptBossReaction(), "Aceptar el golpe");
            Succeeds(session.ResolvePendingBossAction(session.PendingBossAction), "Resolver el golpe del jefe");
        }

        /// <summary>
        /// Inicia la sesión y acepta las tres ofertas iniciales (opción 0), de modo que la sesión
        /// devuelta está en <see cref="CombatPhase.PlayerAction"/> con el héroe más veloz activo.
        /// </summary>
        public static CombatSession Start(
            CombatCatalog catalog,
            IReadOnlyList<HeroCombatantState> heroes,
            BossDefinition boss,
            IRandomSource random = null,
            ICombatSpatialService spatial = null,
            IRandomSource rewardRandom = null,
            bool physicalBossRolls = false)
        {
            var session = new CombatSession(
                catalog,
                spatial ?? new EmptyBoard(),
                random ?? new MinRandom(),
                rewardRandom: rewardRandom ?? new MinRandom(),
                physicalBossRolls: physicalBossRolls);
            CombatCommandResult started = session.Start(heroes, new BossCombatantState(boss));
            Assert.That(started.Succeeded, Is.True, "La sesión no inició: " + started.Error);
            AcceptRewards(session);
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction));
            return session;
        }

        /// <summary>
        /// Deja en el catálogo solo esos objetos para las ofertas. Con exactamente tres, las tres ofertas iniciales
        /// los entregan todos, sea cual sea el orden.
        /// </summary>
        public static void KeepStartingItems(CombatCatalog catalog, params CombatItemKind[] kinds)
        {
            CombatItemDefinition[] kept = System.Linq.Enumerable.ToArray(
                System.Linq.Enumerable.Where(catalog.StartingItems, item => System.Array.IndexOf(kinds, item.Kind) >= 0));
            Assert.That(kept.Length, Is.EqualTo(kinds.Length), "El catálogo por defecto no tiene todos esos objetos.");
            System.Reflection.FieldInfo field = typeof(CombatCatalog).GetField("startingItems",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field.SetValue(catalog, kept);
        }

        public static void AcceptRewards(CombatSession session)
        {
            int guard = 0;
            while (session.Phase == CombatPhase.ItemReward)
            {
                Assert.That(session.AcceptItemReward(0).Succeeded, Is.True, "No se pudo aceptar una oferta de objeto.");
                Assert.That(++guard, Is.LessThan(20), "Ofertas de objeto sin fin.");
            }
        }

        public static void Succeeds(CombatCommandResult result, string context)
            => Assert.That(result.Succeeded, Is.True, context + ": " + result.Error);

        /// <summary>Ataque básico, aceptar la tirada, aceptar las recompensas que abra y terminar el turno.</summary>
        public static void AttackAndEndTurn(CombatSession session)
        {
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.PlayerAction), "No es el turno de un héroe.");
            Succeeds(session.Execute(new BasicAttackCommand()), "Ataque básico");
            Succeeds(session.ConfirmPendingRoll(), "Aceptar tirada");
            if (session.IsTerminal) return;
            AcceptRewards(session);
            Succeeds(session.Execute(new EndTurnCommand()), "Terminar turno");
        }

        /// <summary>Juega los turnos de todos los héroes vivos hasta llegar al turno del jefe (o a un final).</summary>
        public static void PlayHeroTurns(CombatSession session)
        {
            int guard = 0;
            while (session.Phase == CombatPhase.PlayerAction)
            {
                AttackAndEndTurn(session);
                Assert.That(++guard, Is.LessThan(10), "Los turnos de los héroes no terminan.");
            }
        }

        /// <summary>Ejecuta el turno completo del jefe con tiradas automáticas (sin dados físicos).</summary>
        public static void RunBossTurn(CombatSession session)
        {
            Assert.That(session.Phase, Is.EqualTo(CombatPhase.BossTurn), "No es el turno del jefe.");
            int guard = 0;
            while (session.Phase == CombatPhase.BossTurn)
            {
                Succeeds(session.ExecuteNextBossAction(), "Acción del jefe");
                Assert.That(++guard, Is.LessThan(20), "El turno del jefe no termina.");
            }
        }

        public static void PlayRound(CombatSession session)
        {
            PlayHeroTurns(session);
            if (session.IsTerminal) return;
            RunBossTurn(session);
        }

        public static int CountChained(CombatSession session)
        {
            int count = 0;
            for (int i = 0; i < session.Heroes.Count; i++)
                if (session.Heroes[i].IsChained) count++;
            return count;
        }

        /// <summary>Siempre el valor mínimo: todos los dados caen en 1 y toda elección al azar es la primera.</summary>
        public sealed class MinRandom : IRandomSource
        {
            public int NextInclusive(int minimum, int maximum) => minimum;
        }

        /// <summary>Siempre el valor máximo: todos los dados caen en su cara más alta.</summary>
        public sealed class MaxRandom : IRandomSource
        {
            public int NextInclusive(int minimum, int maximum) => maximum;
        }

        /// <summary>Devuelve una secuencia fija de caras y, agotada, el mínimo.</summary>
        public sealed class SequenceRandom : IRandomSource
        {
            private readonly int[] _values;
            private int _index;

            public SequenceRandom(params int[] values) => _values = values;

            public int NextInclusive(int minimum, int maximum)
                => _index < _values.Length ? Mathf.Clamp(_values[_index++], minimum, maximum) : minimum;
        }

        /// <summary>Un tablero sin casillas especiales ni vecinos.</summary>
        public class EmptyBoard : ICombatSpatialService
        {
            public virtual bool HasActiveSlotEffect => false;
            public void FillAdjacentAllies(HeroCombatantState hero, ICollection<HeroCombatantState> results) => results.Clear();
            public HeroCombatantState GetBehind(HeroCombatantState hero) => null;
            public virtual IReadOnlyList<SlotEffectSpawn> SpawnRoundEffects(IReadOnlyList<SlotEffectDefinition> effects, IRandomSource random)
                => Array.Empty<SlotEffectSpawn>();
            public virtual SlotEffectDefinition ConsumeEffect(HeroCombatantState hero) => null;
            public string GetLocation(HeroCombatantState hero) => "prueba";
            public virtual void ClearEffects() { }
            public virtual void FillQuakeSlots(List<QuakeSlot> results) => results.Clear();
            public virtual bool Relocate(IReadOnlyList<HeroRelocation> moves) => false;
            public virtual int BreakSlots(IReadOnlyList<int> slotIds) => 0;
        }

        /// <summary>
        /// Un tablero que guarda un efecto por héroe y cuenta cuántas veces la sesión pidió repartir
        /// casillas especiales. Basta para probar consumo y no regeneración sin objetos de escena.
        /// </summary>
        public sealed class SlotBoard : EmptyBoard
        {
            private readonly Dictionary<HeroCombatantState, SlotEffectDefinition> _active = new Dictionary<HeroCombatantState, SlotEffectDefinition>();

            public int SpawnCallCount { get; private set; }
            public override bool HasActiveSlotEffect => _active.Count > 0;

            public override IReadOnlyList<SlotEffectSpawn> SpawnRoundEffects(IReadOnlyList<SlotEffectDefinition> effects, IRandomSource random)
            {
                SpawnCallCount++;
                return Array.Empty<SlotEffectSpawn>();
            }

            public override SlotEffectDefinition ConsumeEffect(HeroCombatantState hero)
            {
                if (hero != null && _active.TryGetValue(hero, out SlotEffectDefinition effect))
                {
                    _active.Remove(hero);
                    return effect;
                }

                return null;
            }

            public override void ClearEffects() => _active.Clear();

            public void Place(HeroCombatantState hero, SlotEffectDefinition effect) => _active[hero] = effect;
        }

        /// <summary>
        /// Un tablero de N casillas numeradas en memoria para el golpe al suelo del Juez (DAI-27): guarda dónde está
        /// cada héroe, qué casillas tienen efecto y cuáles están bloqueadas, y recoloca a todos a la vez. También guarda las
        /// que rompen los mazos (DAI-28); con <c>slotsPerSection</c> las reparte en secciones seguidas de ese tamaño.
        /// </summary>
        public sealed class QuakeBoard : EmptyBoard
        {
            private readonly int _slotCount;
            private readonly Dictionary<HeroCombatantState, int> _position = new Dictionary<HeroCombatantState, int>();
            private readonly Dictionary<int, SlotEffectDefinition> _effects = new Dictionary<int, SlotEffectDefinition>();

            /// <summary>Veces que la sesión consumió el efecto de la casilla de un héroe.</summary>
            public int ConsumedCount { get; private set; }
            public override bool HasActiveSlotEffect => _effects.Count > 0;

            private readonly int _slotsPerSection;
            private readonly HashSet<int> _broken = new HashSet<int>();

            public QuakeBoard(int slotCount, int slotsPerSection = 0)
            {
                _slotCount = slotCount;
                _slotsPerSection = slotsPerSection;
            }

            /// <summary>Las casillas rotas, en el orden en que se rompieron.</summary>
            public IReadOnlyCollection<int> Broken => _broken;
            public int SectionOf(int slot) => _slotsPerSection > 0 ? slot / _slotsPerSection : 0;

            public void Put(HeroCombatantState hero, int slot) => _position[hero] = slot;
            public void AddEffect(int slot, SlotEffectDefinition effect) => _effects[slot] = effect;
            public int SlotOf(HeroCombatantState hero) => _position[hero];
            public bool HasEffectAt(int slot) => _effects.ContainsKey(slot);

            public override SlotEffectDefinition ConsumeEffect(HeroCombatantState hero)
            {
                if (hero == null || !_position.TryGetValue(hero, out int slot) || !_effects.TryGetValue(slot, out SlotEffectDefinition effect))
                    return null;
                _effects.Remove(slot);
                ConsumedCount++;
                return effect;
            }

            public override void ClearEffects() => _effects.Clear();

            public override void FillQuakeSlots(List<QuakeSlot> results)
            {
                results.Clear();
                for (int id = 0; id < _slotCount; id++)
                {
                    HeroCombatantState occupant = null;
                    foreach (KeyValuePair<HeroCombatantState, int> entry in _position)
                        if (entry.Value == id) occupant = entry.Key;
                    results.Add(new QuakeSlot(id, occupant, _broken.Contains(id), _effects.ContainsKey(id), SectionOf(id)));
                }
            }

            public override int BreakSlots(IReadOnlyList<int> slotIds)
            {
                int broken = 0;
                for (int i = 0; i < slotIds.Count; i++)
                {
                    if (!_broken.Add(slotIds[i])) continue;
                    _effects.Remove(slotIds[i]);
                    broken++;
                }
                return broken;
            }

            public override bool Relocate(IReadOnlyList<HeroRelocation> moves)
            {
                var landing = new HashSet<int>();
                for (int i = 0; i < moves.Count; i++)
                    if (moves[i].SlotId < 0 || moves[i].SlotId >= _slotCount || !landing.Add(moves[i].SlotId)) return false;
                for (int i = 0; i < moves.Count; i++) _position[moves[i].Hero] = moves[i].SlotId;
                return true;
            }
        }
    }
}
