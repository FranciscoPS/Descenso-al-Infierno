using System;
using System.Collections.Generic;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    public static class BossPresentationValidation
    {
        [MenuItem("Tools/Descenso al Infierno/Validar secuencia del jefe")]
        public static void Run()
        {
            CombatCatalog catalog = CombatCatalog.CreateRuntimeDefaults();
            try
            {
                ValidateDeferredImpact(catalog);
                ValidateArmedArea(catalog);
                ValidateImmediateAreaAndDefeat(catalog);
                ValidateSeededCompatibility(catalog);
                ValidateDamageFeedback(catalog);
                Debug.Log("[BossPresentationValidation] PASS: objetivos reservados, daño solo al impacto, "
                    + "caras inválidas/obsoletas/duplicadas, fase, veneno, cooldown, área armada/inmediata, "
                    + "derrota, escudo/inmunidad y compatibilidad de ejecución con semilla.");
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        private static void ValidateDeferredImpact(CombatCatalog catalog)
        {
            var boss = new BossDefinition("test", "Jefe de prueba", 1000, new DiceSpec(2, 8), "Área",
                BossAbilityKind.ArmNextAreaAttack, 4, new BossPhaseDefinition("Fase", 1f, 3, 4));
            CombatSession session = CreateSession(catalog, boss, true, poison: true);
            AdvancePlayers(session);
            int[] health = HealthSnapshot(session);
            int countdown = session.Boss.AbilityCountdown;
            Require(session.PrepareNextBossAction().Succeeded, "No preparó el ataque.");
            PendingBossAction pending = session.PendingBossAction;
            Require(pending != null && !pending.IsAbility && !pending.IsAreaAttack
                && pending.Targets.Count == 1 && pending.ActionNumber == 1, "Preparación de ataque simple incorrecta.");
            Require(pending.Roll.Spec.Count == 2 && pending.Roll.Spec.Sides == 8
                && !pending.Roll.IsResolved, "El jefe no usa su 2d8 físico.");
            Require(session.PrepareNextBossAction().Succeeded && session.PendingBossAction == pending,
                "Preparar nuevamente cambió la acción o su objetivo.");
            Require(!session.ExecuteNextBossAction().Succeeded && session.PendingBossAction == pending,
                "La ejecución inmediata saltó la espera de dados físicos.");
            AssertUnchanged(session, health, countdown, 0);
            int revision = pending.Roll.Revision;
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 0, 8 }), "Aceptó una cara cero.");
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 1, 9 }), "Aceptó una cara mayor que d8.");
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 1 }), "Aceptó dados faltantes.");
            Require(!session.CompletePhysicalBossRoll(pending, revision + 1, new[] { 4, 4 }), "Aceptó otra revisión.");
            Require(!session.ResolvePendingBossAction(pending).Succeeded, "Aplicó daño antes de detener los dados.");
            Require(session.CompletePhysicalBossRoll(pending, revision, new[] { 4, 4 }), "Rechazó las caras físicas.");
            Require(pending.Roll.Total == 6, "No conservó 8 + 3 de fase - 5 de veneno.");
            AssertUnchanged(session, health, countdown, 0);
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 8, 8 }), "Aplicó dos veces las caras.");
            bool duplicateAccepted = false;
            session.EventRaised += combatEvent =>
            {
                if (combatEvent.Type == CombatEventType.Damage)
                    duplicateAccepted |= session.ResolvePendingBossAction(pending).Succeeded;
            };
            Require(session.ResolvePendingBossAction(pending).Succeeded, "No resolvió el impacto.");
            Require(!duplicateAccepted && session.BossActionsExecuted == 1
                && session.Boss.AbilityCountdown == countdown - 1, "El impacto duplicó acciones o cooldown.");
            for (int i = 0; i < session.Heroes.Count; i++)
                Require(session.Heroes[i].Health == health[i] - (session.Heroes[i] == pending.Targets[0] ? 6 : 0),
                    "El daño no llegó al objetivo reservado.");
            Require(!session.ResolvePendingBossAction(pending).Succeeded, "Aceptó un impacto ya consumido.");
            Require(session.PrepareNextBossAction().Succeeded, "No preparó la segunda acción.");
            PendingBossAction next = session.PendingBossAction;
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 4, 4 }), "Aceptó un callback de la acción anterior.");
            Require(!session.ResolvePendingBossAction(pending).Succeeded, "La acción anterior reemplazó la actual.");
            Require(session.CompletePhysicalBossRoll(next, next.Roll.Revision, new[] { 4, 4 })
                && next.Roll.Total == 11, "El veneno se consumió más de una vez.");
            Require(session.ResolvePendingBossAction(next).Succeeded && session.Phase == CombatPhase.PlayerAction
                && session.Round == 2, "No terminó el presupuesto de dos acciones.");
            Require(!session.CompletePhysicalBossRoll(next, next.Roll.Revision, new[] { 1, 1 }),
                "Aceptó un callback fuera del turno del jefe.");
        }

        private static void ValidateArmedArea(CombatCatalog catalog)
        {
            var boss = new BossDefinition("area", "Área armada", 1000, new DiceSpec(2, 8), "Armar área", 1);
            CombatSession session = CreateSession(catalog, boss, true, poison: true);
            AdvancePlayers(session);
            int[] health = HealthSnapshot(session);
            Require(session.PrepareNextBossAction().Succeeded, "No preparó la habilidad de armado.");
            PendingBossAction armed = session.PendingBossAction;
            Require(armed.IsAbility && armed.Roll == null && armed.Targets.Count == 0 && !session.Boss.AreaAttackArmed,
                "Armar área lanzó dados o cambió el estado antes del efecto.");
            Require(!session.CompletePhysicalBossRoll(armed, 1, new[] { 8, 8 }), "Aceptó dados para una habilidad sin tirada.");
            AssertUnchanged(session, health, 0, 0);
            Require(session.ResolvePendingBossAction(armed).Succeeded && session.Boss.AreaAttackArmed,
                "La habilidad no armó el siguiente ataque.");
            Require(session.PrepareNextBossAction().Succeeded, "No preparó el ataque de área.");
            PendingBossAction area = session.PendingBossAction;
            Require(!area.IsAbility && area.IsAreaAttack && area.Targets.Count == 3 && session.Boss.AreaAttackArmed,
                "Preparar el ataque consumió el área o seleccionó mal sus objetivos.");
            Require(session.CompletePhysicalBossRoll(area, area.Roll.Revision, new[] { 4, 4 }) && area.Roll.Total == 3,
                "El veneno se perdió en el armado de área.");
            AssertUnchanged(session, health, 0, 1);
            Require(session.ResolvePendingBossAction(area).Succeeded && !session.Boss.AreaAttackArmed,
                "El ataque no consumió el área armada.");
            for (int i = 0; i < session.Heroes.Count; i++)
                Require(session.Heroes[i].Health == health[i] - 3, "La misma tirada no golpeó a todos los objetivos.");
        }

        private static void ValidateImmediateAreaAndDefeat(CombatCatalog catalog)
        {
            var boss = new BossDefinition("immediate", "Área inmediata", 1000, new DiceSpec(2, 8), "Explosión",
                BossAbilityKind.ImmediateAreaAttack, 1);
            CombatSession session = CreateSession(catalog, boss, true, heroHealth: 2);
            AdvancePlayers(session);
            Require(session.PrepareNextBossAction().Succeeded, "No preparó la habilidad inmediata.");
            PendingBossAction pending = session.PendingBossAction;
            Require(pending.IsAbility && pending.IsAreaAttack && pending.Targets.Count == 3 && pending.Roll != null,
                "La habilidad inmediata no reservó todos los objetivos y sus dados.");
            Require(session.CompletePhysicalBossRoll(pending, pending.Roll.Revision, new[] { 1, 1 })
                && !session.IsTerminal, "La habilidad aplicó daño antes del impacto.");
            Require(session.ResolvePendingBossAction(pending).Succeeded && session.Phase == CombatPhase.Defeat
                && session.PendingBossAction == null, "La derrota no limpió la acción pendiente.");
            Require(!session.PrepareNextBossAction().Succeeded && !session.ResolvePendingBossAction(pending).Succeeded,
                "Continuó atacando después de la derrota.");
        }

        private static void ValidateSeededCompatibility(CombatCatalog catalog)
        {
            var boss = new BossDefinition("seeded", "Jefe con semilla", 1000, new DiceSpec(2, 8), "Armar área", 3);
            CombatSession seeded = CreateSession(catalog, boss, false);
            CombatSession physical = CreateSession(catalog, boss, true);
            for (int round = 0; round < 3; round++)
            {
                AdvancePlayers(seeded);
                AdvancePlayers(physical);
                while (seeded.Phase == CombatPhase.BossTurn)
                {
                    Require(physical.PrepareNextBossAction().Succeeded, "No preparó la acción equivalente.");
                    PendingBossAction pending = physical.PendingBossAction;
                    if (pending.Roll != null)
                        Require(physical.CompletePhysicalBossRoll(pending, pending.Roll.Revision, new[] { 1, 1 }),
                            "No aceptó las mismas caras del generador determinista.");
                    Require(seeded.ExecuteNextBossAction().Succeeded && physical.ResolvePendingBossAction(pending).Succeeded,
                        "Falló la ejecución compatible.");
                    Require(seeded.Phase == physical.Phase && seeded.Round == physical.Round
                        && seeded.Boss.AbilityCountdown == physical.Boss.AbilityCountdown
                        && seeded.Boss.AreaAttackArmed == physical.Boss.AreaAttackArmed
                        && seeded.BossActionsExecuted == physical.BossActionsExecuted,
                        "La presentación física cambió las reglas del turno del jefe.");
                    for (int i = 0; i < seeded.Heroes.Count; i++)
                        Require(seeded.Heroes[i].Health == physical.Heroes[i].Health, "Cambió el daño frente al modo con semilla.");
                }
            }
        }

        private static void ValidateDamageFeedback(CombatCatalog catalog)
        {
            var ability = new AbilityDefinition("Prueba de protecciones", 0, new DiceSpec(1, 6), CombatTargetPattern.Self,
                new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.Fixed, 4),
                new CombatEffectDefinition(CombatEffectKind.Damage, EffectAmountMode.Fixed, 6),
                new CombatEffectDefinition(CombatEffectKind.Damage, EffectAmountMode.Fixed, 6));
            CombatSession session = CreateSession(catalog, catalog.Boss, false, heroHealth: 2, fragment: true, ability: ability);
            Require(session.Execute(new UseItemCommand(CombatItemKind.LightFragment)).Succeeded
                && session.ConfirmItemUse().Succeeded && session.SelectItemTarget(0).Succeeded,
                "No preparó Fragmento de luz para comprobar la inmunidad.");
            var damageEvents = new List<CombatEvent>();
            session.EventRaised += combatEvent =>
            {
                if (combatEvent.Type == CombatEventType.Damage) damageEvents.Add(combatEvent);
            };
            Require(session.Execute(new AbilityCommand()).Succeeded && session.ConfirmPendingRoll().Succeeded,
                "No resolvió la habilidad de prueba.");
            Require(damageEvents.Count == 2 && damageEvents[0].Amount == 1 && damageEvents[0].AbsorbedAmount == 4
                && !damageEvents[0].PreventedByImmunity, "El evento no separó PV perdidos y escudo absorbido.");
            Require(damageEvents[1].Amount == 0 && damageEvents[1].AbsorbedAmount == 0
                && damageEvents[1].PreventedByImmunity && session.Heroes[0].Health == 1,
                "El evento confundió inmunidad con daño cero o bloqueo por escudo.");
        }

        private static CombatSession CreateSession(CombatCatalog catalog, BossDefinition boss, bool physical,
            bool poison = false, int heroHealth = 100, bool fragment = false, AbilityDefinition ability = null)
        {
            var session = new CombatSession(catalog, new EmptyBoard(), new FirstRandom(),
                rewardRandom: fragment ? (IRandomSource)new LastRandom() : new FirstRandom(), physicalBossRolls: physical);
            var heroes = new List<HeroCombatantState>();
            for (int i = 0; i < 3; i++)
                heroes.Add(new HeroCombatantState(new HeroDefinition("test" + i, "test" + i, "Pecador " + i,
                    "prueba", heroHealth, 3 - i, new DiceSpec(1, 6), ability), i));
            Require(session.Start(heroes, new BossCombatantState(boss)).Succeeded, "No inició la sesión.");
            while (session.Phase == CombatPhase.ItemReward)
            {
                int choice = 0;
                for (int i = 0; i < session.ActiveRewardOffer.Options.Count; i++)
                    if (session.ActiveRewardOffer.Options[i].Kind == (fragment ? CombatItemKind.LightFragment : CombatItemKind.Poison))
                        choice = i;
                Require(session.AcceptItemReward(choice).Succeeded, "No aceptó los objetos iniciales.");
            }
            if (poison)
                Require(session.Execute(new UseItemCommand(CombatItemKind.Poison)).Succeeded
                    && session.ConfirmItemUse().Succeeded, "No preparó el veneno con su comando real.");
            return session;
        }

        private static void AdvancePlayers(CombatSession session)
        {
            for (int i = 0; i < 3 && session.Phase == CombatPhase.PlayerAction; i++)
                Require(session.Execute(new BasicAttackCommand()).Succeeded && session.ConfirmPendingRoll().Succeeded
                    && session.Execute(new EndTurnCommand()).Succeeded, "No completó el turno de los héroes.");
            Require(session.Phase == CombatPhase.BossTurn, "No llegó al turno del jefe.");
        }

        private static int[] HealthSnapshot(CombatSession session)
        {
            var values = new int[session.Heroes.Count];
            for (int i = 0; i < values.Length; i++) values[i] = session.Heroes[i].Health;
            return values;
        }

        private static void AssertUnchanged(CombatSession session, int[] health, int countdown, int actions)
        {
            for (int i = 0; i < health.Length; i++)
                Require(health[i] == session.Heroes[i].Health, "La preparación o los dados aplicaron daño anticipado.");
            Require(session.Boss.AbilityCountdown == countdown && session.BossActionsExecuted == actions,
                "La preparación o los dados consumieron cooldown/presupuesto.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[BossPresentationValidation] " + message);
        }

        private sealed class FirstRandom : IRandomSource
        {
            public int NextInclusive(int minimum, int maximum) => minimum;
        }

        private sealed class LastRandom : IRandomSource
        {
            public int NextInclusive(int minimum, int maximum) => maximum;
        }

        private sealed class EmptyBoard : ICombatSpatialService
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
    }
}
