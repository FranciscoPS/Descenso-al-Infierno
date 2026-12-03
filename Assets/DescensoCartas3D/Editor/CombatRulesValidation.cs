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
        /// <summary>Health of the validation's heroes, at the x10 scale of DAI-33.</summary>
        private const int HeroHealth = 1000;

        [MenuItem("Tools/Descenso al Infierno/Validar objetos y casillas especiales")]
        public static void Run()
        {
            CombatCatalog catalog = CombatCatalog.CreateRuntimeDefaults();
            try
            {
                ValidateGlassCannonModifiers(catalog);
                ValidateExtraTurn(catalog);
                ValidateSpecialSlotsDoNotRegenerate(catalog);
                Debug.Log("[CombatRulesValidation] PASS: Cañón de cristal admite modificadores, separa resultado y daño, "
                    + "valida umbrales/retroceso/previsualización/repetición y conserva los ataques normales; las casillas "
                    + "especiales no se regeneran al cambiar de ronda. El turno extra suma una acción y un movimiento, antes o después de actuar.");
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        /// <summary>
        /// Exercises item use through the public session API, in both physical and seeded modes.
        /// Modified totals decide whether the cannon hits; its base roll decides the damage tier.
        /// </summary>
        private static void ValidateGlassCannonModifiers(CombatCatalog catalog)
        {
            // Base totals (the sum of the 10d10) and the damage each one deals at the x10 scale of DAI-33: the modified total is the
            // base times the multiplier (x10, or x20 with the Sello), so the line between miss and hit is 500.
            int scale = catalog.BaseMultiplier;
            int[] totals = { 25, 26, 30, 50, 51, 53, 60, 61, 70, 71, 80, 81, 90, 91, 100 };
            int[] doubledDamage = { 0, 150, 150, 150, 150, 150, 150, 250, 250, 350, 350, 500, 500, 700, 700 };
            int[] rawDamage = { 0, 0, 0, 0, 150, 150, 150, 250, 250, 350, 350, 500, 500, 700, 700 };
            foreach (bool physical in new[] { false, true })
            for (int i = 0; i < totals.Length; i++)
            {
                CombatSession session = CreateCannonSession(catalog, totals[i], physical);
                RequireCannonOutcome(session, rawDamage[i]);

                session = CreateCannonSession(catalog, totals[i], physical);
                PendingRoll pending = session.PendingRoll;
                string projected = ItemImpact(session, CombatItemKind.DarkSeal);
                Require(projected.Contains($"{totals[i] * scale} → {totals[i] * scale * 2}"), "La vista previa no duplica el resultado.");
                Require(projected.Contains(doubledDamage[i] == 0 ? "retroceso" : $"{doubledDamage[i]} de daño al jefe"),
                    "La vista previa del objeto confunde el resultado modificado con el daño del cañón.");
                Require(pending.Roll.Total == totals[i] * scale, "Consultar la vista previa modificó la tirada.");
                Require(session.Execute(new UseItemCommand(CombatItemKind.DarkSeal)).Succeeded
                    && session.CancelItemUse().Succeeded && session.GetItemUses(CombatItemKind.DarkSeal) == 1,
                    "Cancelar el sello consumió el objeto.");
                UseItem(session, CombatItemKind.DarkSeal);
                Require(pending.Roll.BaseTotal == totals[i] && pending.Roll.Total == totals[i] * scale * 2,
                    "El sello debe duplicar el resultado sin cambiar la tirada base.");
                Require(session.GetItemUses(CombatItemKind.DarkSeal) == 0, "El sello no consumió exactamente un uso.");
                RequireCannonOutcome(session, doubledDamage[i]);
            }

            CombatSession loaded = CreateCannonSession(catalog, 48, true);
            UseItem(loaded, CombatItemKind.LoadedDie);
            Require(loaded.PendingRoll.Roll.Total == (48 + 4) * scale, "Dado trucado no convirtió el fallo en acierto.");
            RequireCannonOutcome(loaded, 150);

            CombatSession reroll = CreateCannonSession(catalog, 53, true);
            UseItem(reroll, CombatItemKind.DarkSeal);
            PendingRoll repeated = reroll.PendingRoll;
            int oldRevision = repeated.Roll.Revision;
            UseItem(reroll, CombatItemKind.Rewinder);
            Require(!repeated.Roll.IsResolved && !reroll.CanUseItem(CombatItemKind.LoadedDie, out _),
                "Rebobinador debe esperar los nuevos dados.");
            Require(!reroll.CompletePhysicalRoll(repeated, oldRevision, FacesForTotal(53)), "Se aceptó la tirada obsoleta.");
            Require(reroll.CompletePhysicalRoll(repeated, repeated.Roll.Revision, FacesForTotal(71))
                && repeated.Roll.Total == 71 * scale * 2, "Rebobinador perdió el multiplicador.");
            RequireCannonOutcome(reroll, 350);

            CombatSession stepBack = CreateCannonSession(catalog, 60, true);
            GrantItem(stepBack, CombatItemKind.StepBack);
            UseItem(stepBack, CombatItemKind.StepBack);
            Require(stepBack.PendingRoll.Roll.Total == (60 - 10) * scale, "Un paso atrás no modificó la tirada del cañón.");
            RequireCannonOutcome(stepBack, 0, healsActor: true);

            // Ordinary attacks still use the full modified result as damage.
            CombatSession attack = CreateItemSession(catalog);
            Require(attack.Execute(new BasicAttackCommand()).Succeeded, "No se pudo iniciar un ataque básico.");
            int beforeMultiply = attack.PendingRoll.Roll.Total;
            UseItem(attack, CombatItemKind.DarkSeal);
            int health = attack.Boss.Health;
            Require(attack.ConfirmPendingRoll().Succeeded && attack.Boss.Health == health - beforeMultiply * 2,
                "El sello dejó de duplicar el daño de una tirada de ataque normal.");
        }

        /// <summary>
        /// Turno extra: one more main action and one more move for the active hero this turn, whether it has acted or
        /// moved yet or not (used before acting, the hero acts twice). The turn order is kept. Not while a roll waits;
        /// cancelling keeps it.
        /// </summary>
        private static void ValidateExtraTurn(CombatCatalog catalog)
        {
            foreach (bool afterAction in new[] { false, true })
            foreach (bool alreadyMoved in new[] { false, true })
            {
                CombatSession session = CreateItemSession(catalog);
                HeroCombatantState hero = session.CurrentHero;
                GrantItem(session, CombatItemKind.ExtraTurn);
                if (alreadyMoved)
                    Require(session.Execute(new MoveCommand()).Succeeded && session.CompleteMovement().Succeeded, "Movimiento inicial.");
                if (afterAction)
                {
                    Require(session.Execute(new BasicAttackCommand()).Succeeded, "Ataque antes del turno extra.");
                    Require(!session.CanUseItem(CombatItemKind.ExtraTurn, out _), "El turno extra no interrumpe una tirada.");
                    Require(session.ConfirmPendingRoll().Succeeded, "Resolver el ataque antes del turno extra.");
                }
                int uses = session.GetItemUses(CombatItemKind.ExtraTurn);
                Require(session.Execute(new UseItemCommand(CombatItemKind.ExtraTurn)).Succeeded
                        && session.CancelItemUse().Succeeded && session.GetItemUses(CombatItemKind.ExtraTurn) == uses,
                    "Cancelar la confirmación no debe gastar el turno extra.");
                UseItem(session, CombatItemKind.ExtraTurn);
                Require(session.CurrentHero == hero && session.Phase == CombatPhase.PlayerAction
                        && session.GetItemUses(CombatItemKind.ExtraTurn) == uses - 1,
                    "El turno extra es del mismo héroe y deja elegir acción.");
                Require(session.CanBeginBasicAttack(out _) && session.CanCurrentHeroMove,
                    "El turno extra deja actuar y moverse.");
                int actions = afterAction ? 1 : 2;
                for (int a = 0; a < actions; a++)
                {
                    Require(session.CurrentHero == hero && session.Phase == CombatPhase.PlayerAction && session.CanBeginBasicAttack(out _),
                        $"El turno extra deja {actions} acciones; falta la {a + 1}.");
                    Require(session.Execute(new BasicAttackCommand()).Succeeded && session.ConfirmPendingRoll().Succeeded,
                        "Atacar con una acción del turno extra.");
                    AcceptRewards(session);
                }
                Require(session.CurrentHero == hero && session.Phase == CombatPhase.PostAction,
                    "Gastadas las acciones, el turno sigue para moverse o terminar.");
                int moves = alreadyMoved ? 1 : 2;
                for (int m = 0; m < moves; m++)
                    Require(session.CanCurrentHeroMove && session.Execute(new MoveCommand()).Succeeded && session.CompleteMovement().Succeeded,
                        $"El turno extra deja {moves} movimientos; falta el {m + 1}.");
                Require(!session.CanCurrentHeroMove, "El turno extra da un solo movimiento más.");
                Require(session.Execute(new EndTurnCommand()).Succeeded && session.CurrentHero == session.Heroes[1],
                    "Tras el turno extra juega el siguiente héroe del orden.");
            }
        }

        private static CombatSession CreateCannonSession(CombatCatalog catalog, int total, bool physical)
        {
            var session = CreateItemSession(catalog, physical, new FixedRollRandom(FacesForTotal(total)));
            GrantItem(session, CombatItemKind.GlassCannon);
            UseItem(session, CombatItemKind.GlassCannon);
            if (physical)
            {
                Require(!session.CanUseItem(CombatItemKind.DarkSeal, out _) && !session.ConfirmPendingRoll().Succeeded,
                    "La tirada debe seguir bloqueada mientras los dados se mueven.");
                PendingRoll pending = session.PendingRoll;
                Require(session.CompletePhysicalRoll(pending, pending.Roll.Revision, FacesForTotal(total)),
                    "No se pudo completar la tirada física del cañón.");
            }
            Require(session.PendingRoll.Roll.Total == total * session.PendingRoll.Roll.BaseMultiplier, "El escenario no produjo el total esperado.");
            return session;
        }

        private static void RequireCannonOutcome(CombatSession session, int damage, bool healsActor = false)
        {
            int bossHealth = session.Boss.Health;
            HeroCombatantState actor = session.CurrentHero;
            // The backlash is a 1d6 whose face is at its minimum (1), times the multiplier; Un paso atrás gives back its catalog amount.
            int backlash = session.PendingRoll.Roll.BaseMultiplier;
            int healing = session.GetItemDefinition(CombatItemKind.StepBack).Healing;
            string preview = (string)typeof(PendingRoll).GetMethod("BuildPreview", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(session.PendingRoll, new object[] { session, null });
            Require(preview.Contains(damage == 0 ? "retroceso" : $"{damage} de daño al jefe"), "Vista previa incorrecta.");
            Require(session.ConfirmPendingRoll().Succeeded && session.Boss.Health == bossHealth - damage,
                "El daño real no coincide con el efecto del cañón.");
            foreach (HeroCombatantState hero in session.Heroes)
                Require(hero.Health == HeroHealth - (damage == 0 ? backlash : 0) + (healsActor && hero == actor ? healing : 0),
                    "El retroceso compartido o la curación posterior del cañón es incorrecto.");
            Require(!session.ConfirmPendingRoll().Succeeded && session.Boss.Health == bossHealth - damage,
                "Se aplicó el daño del cañón dos veces.");
            // Higher natural tiers can cross a boss reward milestone before returning to the hero.
            AcceptRewards(session);
            Require(session.Phase == CombatPhase.PlayerAction, "El cañón consumió la acción principal.");
        }

        private static string ItemImpact(CombatSession session, CombatItemKind item)
            => (string)typeof(CombatItemConfirmationUI).GetMethod("BuildImpactText", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { session, item });

        private static void UseItem(CombatSession session, CombatItemKind item)
        {
            Require(session.CanUseItem(item, out _) && session.Execute(new UseItemCommand(item)).Succeeded
                && session.ConfirmItemUse().Succeeded, "No se pudo usar " + item);
        }

        private static int[] FacesForTotal(int total)
        {
            var faces = new int[10];
            int remaining = total - 10;
            for (int i = 0; i < faces.Length; i++)
            {
                int extra = Math.Min(9, remaining);
                faces[i] = 1 + extra;
                remaining -= extra;
            }
            return faces;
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
                    "prueba", 300, 3 - i, new DiceSpec(1, 6), null, Color.white), i));
            Require(session.Start(heroes, new BossCombatantState(boss)).Succeeded, "No inició la sesión.");
            AcceptRewards(session);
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

        private static CombatSession CreateItemSession(CombatCatalog catalog, bool physical = false, IRandomSource diceRandom = null)
        {
            var session = new CombatSession(catalog, new EmptySpatialStub(), diceRandom ?? new FirstRandom(),
                physicalPlayerRolls: physical, rewardRandom: new FirstRandom());
            var heroes = new List<HeroCombatantState>();
            for (int i = 0; i < 3; i++)
                heroes.Add(new HeroCombatantState(new HeroDefinition("item" + i, "item" + i, "Pecador " + i,
                    "prueba", HeroHealth, 3 - i, new DiceSpec(1, 6), null, Color.white), i));
            Require(session.Start(heroes, new BossCombatantState(catalog.Boss)).Succeeded, "No inició la sesión.");
            AcceptRewards(session);
            return session;
        }

        private sealed class FixedRollRandom : IRandomSource
        {
            private readonly int[] _faces;
            private int _index;
            public FixedRollRandom(int[] faces) => _faces = faces;
            public int NextInclusive(int minimum, int maximum)
                => maximum == 10 && _index < _faces.Length ? _faces[_index++] : minimum;
        }

        private static void AcceptRewards(CombatSession session)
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
            public void FillQuakeSlots(List<QuakeSlot> results) => results.Clear();
            public bool Relocate(IReadOnlyList<HeroRelocation> moves) => false;
            public int BreakSlots(IReadOnlyList<int> slotIds) => 0;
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
            public void FillQuakeSlots(List<QuakeSlot> results) => results.Clear();
            public bool Relocate(IReadOnlyList<HeroRelocation> moves) => false;
            public int BreakSlots(IReadOnlyList<int> slotIds) => 0;
            public void Place(HeroCombatantState hero, SlotEffectDefinition effect) => _active[hero] = effect;
        }
    }
}
