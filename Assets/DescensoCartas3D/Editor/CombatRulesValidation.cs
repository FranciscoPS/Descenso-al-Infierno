using System;
using System.Collections.Generic;
using System.Reflection;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Domain checks for rules that live outside the boss (items, special slots) and that do not
    /// need Play Mode. Run from the same editor menu as the boss and dice validations.
    /// </summary>
    public static class CombatRulesValidation
    {
        [MenuItem("Tools/Descenso al Infierno/Validar objetos y casillas especiales")]
        public static void Run()
        {
            CombatCatalog catalog = CombatCatalog.CreateRuntimeDefaults();
            try
            {
                ValidateGlassCannonRejectsModifierItems(catalog);
                ValidateSpecialSlotsDoNotRegenerate(catalog);
                Debug.Log("[CombatRulesValidation] PASS: Cañón de cristal rechaza los objetos que modifican una "
                    + "tirada (y esos mismos objetos siguen funcionando en una tirada normal), y las casillas "
                    + "especiales no vuelven a generarse después de la primera ronda.");
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        /// <summary>
        /// Reproduces the report: 10d10 lands at 53 (bucket 51-60, 15 damage), Sello del oscuro doubles the
        /// total to 106 and the same bucket table now reads 70. The fix marks Cañón de cristal's roll as
        /// independent so Rebobinador/Sello del oscuro/Dado trucado/Un paso atrás all refuse it, while the
        /// same items must still work normally on a real action roll.
        /// </summary>
        private static void ValidateGlassCannonRejectsModifierItems(CombatCatalog catalog)
        {
            // The initial three reward picks (option 0 each, with a non-shuffling random source)
            // deterministically grant Rewinder, Sello del oscuro and Dado trucado in that order —
            // see CreateItemSession — so only Cañón de cristal needs a direct grant here.
            CombatSession session = CreateItemSession(catalog);
            GrantItem(session, CombatItemKind.GlassCannon);
            Require(session.GetItemUses(CombatItemKind.DarkSeal) == 1,
                "La configuración de la prueba cambió: Sello del oscuro ya no llega con exactamente 1 uso.");

            Require(session.Execute(new UseItemCommand(CombatItemKind.GlassCannon)).Succeeded
                && session.ConfirmItemUse().Succeeded, "No se pudo lanzar Cañón de cristal.");
            Require(session.Phase == CombatPhase.RollDecision && session.PendingRoll != null
                && session.PendingRoll.Purpose == "Cañón de cristal" && !session.PendingRoll.AcceptsModifierItems,
                "La tirada de Cañón de cristal no quedó marcada como independiente.");
            int rawTotal = session.PendingRoll.Roll.Total;

            Require(!session.CanUseItem(CombatItemKind.DarkSeal, out string reason),
                "Sello del oscuro debería rechazarse sobre la tirada independiente de Cañón de cristal.");
            Require(!string.IsNullOrEmpty(reason), "El rechazo de Sello del oscuro no explica el motivo.");
            Require(!session.Execute(new UseItemCommand(CombatItemKind.DarkSeal)).Succeeded,
                "Sello del oscuro se aplicó sobre la tirada de Cañón de cristal.");
            Require(session.PendingRoll.Roll.Total == rawTotal,
                "El total de Cañón de cristal cambió pese a rechazar el objeto: es exactamente el exploit reportado.");
            Require(session.GetItemUses(CombatItemKind.DarkSeal) == 1,
                "Sello del oscuro se consumió aunque su aplicación fue rechazada.");

            Require(session.ConfirmPendingRoll().Succeeded, "No se pudo aceptar la tirada de Cañón de cristal.");
            Require(session.Phase == CombatPhase.PlayerAction,
                "Cañón de cristal debía dejar libre la acción principal del héroe.");

            // The same item must still work on a real action roll: the block targets independent
            // rolls specifically, not every roll in the game.
            Require(session.Execute(new BasicAttackCommand()).Succeeded, "No se pudo iniciar un ataque básico.");
            Require(session.PendingRoll != null && session.PendingRoll.AcceptsModifierItems,
                "La tirada de un ataque básico no debería marcarse como independiente.");
            Require(session.CanUseItem(CombatItemKind.DarkSeal, out _),
                "Sello del oscuro dejó de funcionar sobre una tirada normal.");
            int beforeMultiply = session.PendingRoll.Roll.Total;
            Require(session.Execute(new UseItemCommand(CombatItemKind.DarkSeal)).Succeeded
                && session.ConfirmItemUse().Succeeded, "Sello del oscuro no se pudo aplicar a un ataque básico.");
            Require(session.PendingRoll.Roll.Total == beforeMultiply * 2,
                "Sello del oscuro no duplicó el total de una tirada normal.");
        }

        /// <summary>
        /// Reproduces the report: a Potencia tile grants +2 once, but the board kept handing out +2 no
        /// matter which tile (special or plain) the hero visited next. The cause was the round-based
        /// respawn documented in the README; the fix makes <see cref="CombatSession"/> spawn special-slot
        /// effects once, before round 1, and never touch them again. This proves both halves: the specific
        /// tile is consumed exactly once, and no later round ever calls the spawner again.
        /// </summary>
        private static void ValidateSpecialSlotsDoNotRegenerate(CombatCatalog catalog)
        {
            var stub = new SlotEffectStub();
            var boss = new BossDefinition("frozen_slots", "Jefe de prueba", 10000, new DiceSpec(2, 8), "Golpe", 1000, 1);
            var session = new CombatSession(catalog, stub, new FirstRandom(), rewardRandom: new FirstRandom());
            var heroes = new List<HeroCombatantState>();
            for (int i = 0; i < 3; i++)
                heroes.Add(new HeroCombatantState(new HeroDefinition("slot" + i, "slot" + i, "Pecador " + i,
                    "prueba", 300, 3 - i, new DiceSpec(1, 6), null), i));
            Require(session.Start(heroes, new BossCombatantState(boss)).Succeeded, "No inició la sesión.");
            AcceptInitialRewards(session);
            Require(stub.SpawnCallCount == 1,
                "La ronda 1 no generó las casillas especiales exactamente una vez.");

            var potencia = new SlotEffectDefinition("potencia_test", "Potencia", Color.magenta, new DiceSpec(1, 2),
                new CombatEffectDefinition(CombatEffectKind.NextRollBonus, EffectAmountMode.Fixed, 2));
            HeroCombatantState first = session.CurrentHero;
            stub.Place(first, potencia);

            Require(session.Execute(new MoveCommand()).Succeeded, "No se pudo iniciar el movimiento de prueba.");
            Require(session.CompleteMovement().Succeeded, "No se pudo completar el movimiento de prueba.");
            Require(first.NextRollBonus == 2, "Mover a la casilla especial no concedió el bono de +2.");

            Require(session.Execute(new BasicAttackCommand()).Succeeded, "No se pudo atacar tras pisar la casilla.");
            Require(session.PendingRoll.Roll.Modifiers.Count == 1 && session.PendingRoll.Roll.Modifiers[0].Value == 2,
                "El ataque no incorporó el +2 de la casilla especial.");
            Require(session.ConfirmPendingRoll().Succeeded && session.Execute(new EndTurnCommand()).Succeeded,
                "No se pudo terminar el turno del primer héroe.");

            // Finish this round and play three more full rounds without ever placing another effect on
            // the stub: no hero should start a turn with a bonus it never stood on, and the spawner must
            // never be invoked again for the rest of the fight.
            for (int round = 0; round < 3; round++)
            {
                while (session.Phase == CombatPhase.PlayerAction)
                {
                    HeroCombatantState acting = session.CurrentHero;
                    Require(acting.NextRollBonus == 0,
                        "Un héroe empezó su turno con un bono de casilla sin haber pisado una casilla especial nueva "
                        + "(el efecto de +2 se repitió, exactamente el reporte).");
                    Require(session.Execute(new BasicAttackCommand()).Succeeded && session.ConfirmPendingRoll().Succeeded
                        && session.Execute(new EndTurnCommand()).Succeeded, "No se pudo completar un turno de héroe.");
                }
                RunBossPhase(session);
            }

            Require(stub.SpawnCallCount == 1,
                "Una ronda posterior a la primera volvió a generar casillas especiales: deberían quedar fijas toda la partida.");
        }

        private static CombatSession CreateItemSession(CombatCatalog catalog)
        {
            var session = new CombatSession(catalog, new EmptySpatialStub(), new FirstRandom(), rewardRandom: new FirstRandom());
            var heroes = new List<HeroCombatantState>();
            for (int i = 0; i < 3; i++)
                heroes.Add(new HeroCombatantState(new HeroDefinition("item" + i, "item" + i, "Pecador " + i,
                    "prueba", 100, 3 - i, new DiceSpec(1, 6), null), i));
            Require(session.Start(heroes, new BossCombatantState(catalog.Boss)).Succeeded, "No inició la sesión.");
            AcceptInitialRewards(session);
            return session;
        }

        private static void AcceptInitialRewards(CombatSession session)
        {
            while (session.Phase == CombatPhase.ItemReward)
                Require(session.AcceptItemReward(0).Succeeded, "No aceptó una recompensa inicial.");
        }

        private static void RunBossPhase(CombatSession session)
        {
            while (session.Phase == CombatPhase.BossTurn)
                Require(session.ExecuteNextBossAction().Succeeded, "No se pudo ejecutar una acción del jefe.");
        }

        /// <summary>
        /// Reaches into the private inventory to hand a test a specific item deterministically, instead of
        /// depending on the reward offer's random draw order.
        /// </summary>
        private static void GrantItem(CombatSession session, CombatItemKind kind, int uses = 1)
        {
            FieldInfo field = typeof(CombatSession).GetField("_inventory", BindingFlags.NonPublic | BindingFlags.Instance);
            var inventory = (CombatInventory)field.GetValue(session);
            inventory.Add(kind, uses);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[CombatRulesValidation] " + message);
        }

        private sealed class FirstRandom : IRandomSource
        {
            public int NextInclusive(int minimum, int maximum) => minimum;
        }

        private sealed class EmptySpatialStub : ICombatSpatialService
        {
            public bool HasActiveSlotEffect => false;
            public void FillAdjacentAllies(HeroCombatantState hero, ICollection<HeroCombatantState> results) => results.Clear();
            public HeroCombatantState GetBehind(HeroCombatantState hero) => null;
            public IReadOnlyList<SlotEffectSpawn> SpawnRoundEffects(IReadOnlyList<SlotEffectDefinition> effects, IRandomSource random)
                => Array.Empty<SlotEffectSpawn>();
            public SlotEffectDefinition ConsumeEffect(HeroCombatantState hero) => null;
            public string GetLocation(HeroCombatantState hero) => "prueba";
            public void ClearEffects() { }
        }

        /// <summary>
        /// Tracks one effect per hero directly, standing in for a real board: precise enough to prove
        /// consumption and non-regeneration without needing real BoardSlot/BoardManager3D objects, which
        /// require a live scene.
        /// </summary>
        private sealed class SlotEffectStub : ICombatSpatialService
        {
            public int SpawnCallCount { get; private set; }
            private readonly Dictionary<HeroCombatantState, SlotEffectDefinition> _active = new Dictionary<HeroCombatantState, SlotEffectDefinition>();

            public bool HasActiveSlotEffect => _active.Count > 0;
            public void FillAdjacentAllies(HeroCombatantState hero, ICollection<HeroCombatantState> results) => results.Clear();
            public HeroCombatantState GetBehind(HeroCombatantState hero) => null;

            public IReadOnlyList<SlotEffectSpawn> SpawnRoundEffects(IReadOnlyList<SlotEffectDefinition> effects, IRandomSource random)
            {
                SpawnCallCount++;
                return Array.Empty<SlotEffectSpawn>();
            }

            public SlotEffectDefinition ConsumeEffect(HeroCombatantState hero)
            {
                if (hero != null && _active.TryGetValue(hero, out SlotEffectDefinition effect))
                {
                    _active.Remove(hero);
                    return effect;
                }
                return null;
            }

            public string GetLocation(HeroCombatantState hero) => "prueba";
            public void ClearEffects() => _active.Clear();
            public void Place(HeroCombatantState hero, SlotEffectDefinition effect) => _active[hero] = effect;
        }
    }
}
