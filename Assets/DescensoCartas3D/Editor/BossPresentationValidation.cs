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
                ValidateChainCycle(catalog);
                ValidateChainedHeroFalls(catalog);
                ValidateSecondPhase(catalog);
                ValidateSeededCompatibility(catalog);
                ValidateDamageFeedback(catalog);
                foreach (bool physical in new[] { false, true })
                    foreach (bool ally in new[] { false, true })
                    {
                        ValidateDeathWard(catalog, physical, ally, false);
                        ValidateDeathWard(catalog, physical, ally, true);
                    }
                Debug.Log("[BossPresentationValidation] PASS: objetivos reservados, daño solo al impacto, "
                    + "caras inválidas/obsoletas/duplicadas, fase, veneno, ciclo de cadenas y golpe cargado, "
                    + "movimiento bloqueado, encadenado caído, fase 2 (3d8 y 2 cadenas), escudo/inmunidad "
                    + "y compatibilidad de ejecución con semilla; Fragmento de luz entre turnos/rondas, "
                    + "aliados, golpe letal/cargado, impactos consecutivos y expiración de inmunidad.");
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        private static void ValidateDeferredImpact(CombatCatalog catalog)
        {
            // Interval 10 keeps chains out of the first boss turn; the phase at 100% adds +3 after the first hit.
            var boss = new BossDefinition("test", "Jefe de prueba", 1000, new DiceSpec(2, 8), "Golpe",
                10, 1, new BossPhaseDefinition("Fase", 1f, new DiceSpec(2, 8), 1, 3));
            CombatSession session = CreateSession(catalog, boss, true, poison: true);
            AdvancePlayers(session);
            int[] health = HealthSnapshot(session);
            Require(session.Boss.TurnsTaken == 1, "No contó el primer turno del jefe.");
            Require(session.PrepareNextBossAction().Succeeded, "No preparó el ataque.");
            PendingBossAction pending = session.PendingBossAction;
            Require(pending != null && pending.Kind == BossActionKind.Attack
                && pending.Targets.Count == 1 && pending.ActionNumber == 1, "Preparación de ataque simple incorrecta.");
            Require(pending.Roll.Spec.Count == 2 && pending.Roll.Spec.Sides == 8
                && !pending.Roll.IsResolved, "El jefe no usa su 2d8 físico.");
            Require(session.PrepareNextBossAction().Succeeded && session.PendingBossAction == pending,
                "Preparar nuevamente cambió la acción o su objetivo.");
            Require(!session.ExecuteNextBossAction().Succeeded && session.PendingBossAction == pending,
                "La ejecución inmediata saltó la espera de dados físicos.");
            AssertUnchanged(session, health, 0);
            int revision = pending.Roll.Revision;
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 0, 8 }), "Aceptó una cara cero.");
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 1, 9 }), "Aceptó una cara mayor que d8.");
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 1 }), "Aceptó dados faltantes.");
            Require(!session.CompletePhysicalBossRoll(pending, revision + 1, new[] { 4, 4 }), "Aceptó otra revisión.");
            Require(!session.ResolvePendingBossAction(pending).Succeeded, "Aplicó daño antes de detener los dados.");
            Require(session.CompletePhysicalBossRoll(pending, revision, new[] { 4, 4 }), "Rechazó las caras físicas.");
            Require(pending.Roll.Total == 60, "No conservó (8 + 3 de fase - 5 de veneno) x 10.");
            AssertUnchanged(session, health, 0);
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 8, 8 }), "Aplicó dos veces las caras.");
            bool duplicateAccepted = false;
            session.EventRaised += combatEvent =>
            {
                if (combatEvent.Type == CombatEventType.Damage)
                    duplicateAccepted |= session.ResolvePendingBossAction(pending).Succeeded;
            };
            Require(session.ResolvePendingBossAction(pending).Succeeded, "No resolvió el impacto.");
            Require(!duplicateAccepted && session.BossActionsExecuted == 1, "El impacto duplicó acciones.");
            for (int i = 0; i < session.Heroes.Count; i++)
                Require(session.Heroes[i].Health == health[i] - (session.Heroes[i] == pending.Targets[0] ? 60 : 0),
                    "El daño no llegó al objetivo reservado.");
            Require(!session.ResolvePendingBossAction(pending).Succeeded, "Aceptó un impacto ya consumido.");
            Require(session.PrepareNextBossAction().Succeeded, "No preparó la segunda acción.");
            PendingBossAction next = session.PendingBossAction;
            Require(!session.CompletePhysicalBossRoll(pending, revision, new[] { 4, 4 }), "Aceptó un callback de la acción anterior.");
            Require(!session.ResolvePendingBossAction(pending).Succeeded, "La acción anterior reemplazó la actual.");
            Require(session.CompletePhysicalBossRoll(next, next.Roll.Revision, new[] { 4, 4 })
                && next.Roll.Total == 110, "El veneno se consumió más de una vez.");
            Require(session.ResolvePendingBossAction(next).Succeeded && session.Phase == CombatPhase.PlayerAction
                && session.Round == 2, "No terminó el presupuesto de dos acciones.");
            Require(!session.CompletePhysicalBossRoll(next, next.Roll.Revision, new[] { 1, 1 }),
                "Aceptó un callback fuera del turno del jefe.");
        }

        /// <summary>
        /// Interval 3: turn 2 closes, after both attacks, with a free chain step on one sinner; the sinner
        /// cannot move on its turn; turn 3 opens with the guaranteed strike on it (one action) and the
        /// chains break; then a plain attack.
        /// </summary>
        private static void ValidateChainCycle(CombatCatalog catalog)
        {
            var boss = new BossDefinition("chain", "Encadenador", 1000, new DiceSpec(2, 8), "Juicio", 3, 1);
            CombatSession session = CreateSession(catalog, boss, true);
            var chainEvents = new List<CombatEvent>();
            session.EventRaised += combatEvent =>
            {
                if (combatEvent.Type == CombatEventType.Chain) chainEvents.Add(combatEvent);
            };

            // Turn 1: two plain attacks.
            AdvancePlayers(session);
            Require(session.Boss.TurnsTaken == 1 && !session.Boss.IsChainTurn && !session.Boss.IsStrikeTurn
                && session.Boss.TurnsUntilStrike == 2, "El ciclo no arranca en el turno 1.");
            RunBossTurn(session, BossActionKind.Attack, BossActionKind.Attack);
            Require(CountChained(session) == 0 && chainEvents.Count == 0, "Encadenó fuera del turno de cadenas.");

            // Turn 2: an attack, then the chain as the last action (no dice, one target, no damage).
            AdvancePlayers(session);
            Require(session.Boss.TurnsTaken == 2 && session.Boss.IsChainTurn && session.Boss.TurnsUntilStrike == 1,
                "El turno 2 no es turno de cadenas.");
            int[] health = HealthSnapshot(session);
            RunBossAttack(session, 1);
            RunBossAttack(session, 2);
            Require(session.Phase == CombatPhase.BossTurn && session.BossActionsExecuted == 2,
                "El turno terminó antes del paso de cadenas.");
            Require(session.PrepareNextBossAction().Succeeded, "No preparó el paso de encadenar.");
            PendingBossAction chain = session.PendingBossAction;
            Require(chain.Kind == BossActionKind.Chain && chain.Roll == null && chain.Targets.Count == 1
                && chain.ActionNumber == 0 && !chain.Targets[0].IsChained,
                "Encadenar tiró dados, contó como acción o cambió el estado antes de resolverse.");
            Require(!session.CompletePhysicalBossRoll(chain, 1, new[] { 8, 8 }), "Aceptó dados para encadenar.");
            HeroCombatantState victim = chain.Targets[0];
            int victimHealth = victim.Health;
            Require(session.ResolvePendingBossAction(chain).Succeeded && victim.IsChained && CountChained(session) == 1
                && victim.Health == victimHealth && session.BossActionsExecuted == 2, "Encadenar no marcó al pecador, le hizo daño o consumió una acción.");
            Require(chainEvents.Count == 1 && chainEvents[0].Target == victim, "No publicó el evento de cadena.");
            Require(session.Phase == CombatPhase.PlayerAction && session.Round == 3, "El turno del jefe no terminó tras encadenar.");

            // Heroes' round: only the chained sinner is refused a move; everyone else moves as usual.
            bool chainedTurnSeen = false;
            while (session.Phase == CombatPhase.PlayerAction)
            {
                HeroCombatantState hero = session.CurrentHero;
                CombatCommandResult move = session.Execute(new MoveCommand());
                if (hero.IsChained)
                {
                    chainedTurnSeen = true;
                    Require(!move.Succeeded && !session.CanCurrentHeroMove && session.Phase == CombatPhase.PlayerAction
                        && move.Error == CombatSession.ChainedMovementReason(hero), "El encadenado pudo moverse.");
                }
                else
                {
                    Require(move.Succeeded && session.Phase == CombatPhase.Movement, "Un pecador libre no pudo moverse.");
                    Require(session.CancelMovement().Succeeded, "No canceló el movimiento de prueba.");
                }
                Require(session.Execute(new BasicAttackCommand()).Succeeded && session.ConfirmPendingRoll().Succeeded
                    && session.Execute(new EndTurnCommand()).Succeeded, "No completó el turno del héroe.");
            }
            Require(chainedTurnSeen && victim.IsChained, "El encadenado no actuó o perdió las cadenas antes del golpe.");

            // Turn 3: the strike opens the turn, hits only the chained sinner and breaks the chains.
            Require(session.Phase == CombatPhase.BossTurn && session.Boss.IsStrikeTurn && session.Boss.TurnsUntilStrike == 0,
                "El turno 3 no es turno de golpe cargado.");
            health = HealthSnapshot(session);
            Require(session.PrepareNextBossAction().Succeeded, "No preparó el golpe cargado.");
            PendingBossAction strike = session.PendingBossAction;
            Require(strike.Kind == BossActionKind.ChargedStrike && strike.Roll != null && strike.Targets.Count == 1
                && strike.Targets[0] == victim && strike.ActionNumber == 1, "El golpe cargado no apunta al encadenado.");
            Require(session.CompletePhysicalBossRoll(strike, strike.Roll.Revision, new[] { 5, 3 }) && strike.Roll.Total == 80,
                "No aceptó las caras del golpe cargado.");
            Require(victim.IsChained, "Los dados rompieron las cadenas antes del impacto.");
            Require(session.ResolvePendingBossAction(strike).Succeeded && !victim.IsChained && CountChained(session) == 0,
                "El golpe cargado no rompió las cadenas.");
            for (int i = 0; i < session.Heroes.Count; i++)
                Require(session.Heroes[i].Health == health[i] - (session.Heroes[i] == victim ? 80 : 0),
                    "El golpe cargado no dañó solo al encadenado.");
            Require(session.PrepareNextBossAction().Succeeded && session.PendingBossAction.Kind == BossActionKind.Attack
                && session.PendingBossAction.ActionNumber == 2, "Tras el golpe cargado no siguió un ataque normal.");
            PendingBossAction plain = session.PendingBossAction;
            Require(session.CompletePhysicalBossRoll(plain, plain.Roll.Revision, new[] { 1, 1 })
                && session.ResolvePendingBossAction(plain).Succeeded && session.Round == 4, "No cerró el turno 3.");

            // Turns 4-6 repeat the cycle: plain, chain, strike.
            AdvancePlayers(session);
            RunBossTurn(session, BossActionKind.Attack, BossActionKind.Attack);
            AdvancePlayers(session);
            RunBossTurn(session, BossActionKind.Attack, BossActionKind.Attack, BossActionKind.Chain);
            Require(CountChained(session) == 1, "El segundo ciclo no encadenó.");
            AdvancePlayers(session);
            RunBossTurn(session, BossActionKind.ChargedStrike, BossActionKind.Attack);
            Require(CountChained(session) == 0, "El segundo golpe cargado no liberó las cadenas.");
        }

        /// <summary>A chained sinner that falls before the strike frees the boss to attack normally.</summary>
        private static void ValidateChainedHeroFalls(CombatCatalog catalog)
        {
            var suicide = new AbilityDefinition("Sacrificio", 0, new DiceSpec(1, 6), CombatTargetPattern.Self,
                new CombatEffectDefinition(CombatEffectKind.TrueDamage, EffectAmountMode.Fixed, 5000));
            var boss = new BossDefinition("chain2", "Encadenador", 1000, new DiceSpec(2, 8), "Juicio", 2, 1);
            CombatSession session = CreateSession(catalog, boss, true, ability: suicide);
            // Interval 2: turn 1 already chains (its last action).
            AdvancePlayers(session);
            RunBossTurn(session, BossActionKind.Attack, BossActionKind.Attack, BossActionKind.Chain);
            HeroCombatantState victim = null;
            for (int i = 0; i < session.Heroes.Count; i++) if (session.Heroes[i].IsChained) victim = session.Heroes[i];
            Require(victim != null, "No encadenó en el turno 1 con intervalo 2.");
            while (session.Phase == CombatPhase.PlayerAction)
            {
                bool chained = session.CurrentHero == victim;
                Require(session.Execute(chained ? (ICombatCommand)new AbilityCommand() : new BasicAttackCommand()).Succeeded
                    && session.ConfirmPendingRoll().Succeeded, "No resolvió la acción del héroe.");
                if (session.Phase == CombatPhase.PostAction)
                    Require(session.Execute(new EndTurnCommand()).Succeeded, "No terminó el turno del héroe.");
            }
            Require(!victim.IsAlive && !victim.IsChained && CountChained(session) == 0, "El caído conservó las cadenas.");
            Require(session.Phase == CombatPhase.BossTurn && session.Boss.IsStrikeTurn, "No llegó al turno de golpe.");
            Require(session.PrepareNextBossAction().Succeeded && session.PendingBossAction.Kind == BossActionKind.Attack
                && session.PendingBossAction.Targets[0].IsAlive, "Golpeó a un encadenado muerto en vez de atacar normalmente.");
        }

        /// <summary>Below 50% the boss rolls 3d8 and chains two sinners; the strike hits both with one roll.</summary>
        private static void ValidateSecondPhase(CombatCatalog catalog)
        {
            var nuke = new AbilityDefinition("Golpe", 0, new DiceSpec(1, 6), CombatTargetPattern.Boss,
                new CombatEffectDefinition(CombatEffectKind.Damage, EffectAmountMode.Fixed, 600));
            var boss = new BossDefinition("phase", "Juez de prueba", 1000, new DiceSpec(2, 8), "Juicio", 3, 1,
                new BossPhaseDefinition("Veredicto", 0.5f, new DiceSpec(3, 8), 2));
            CombatSession session = CreateSession(catalog, boss, true, ability: nuke);
            int phaseChanges = 0;
            session.EventRaised += combatEvent =>
            {
                if (combatEvent.Type == CombatEventType.PhaseChange) phaseChanges++;
            };
            Require(session.Boss.AttackDice.Count == 2 && session.Boss.ChainTargets == 1, "La fase base no usa 2d8 y 1 cadena.");
            CombatCommandResult abilityResult = session.Execute(new AbilityCommand());
            Require(abilityResult.Succeeded, "No inició la habilidad: " + abilityResult.Error + " fase " + session.Phase);
            CombatCommandResult confirmResult = session.ConfirmPendingRoll();
            Require(confirmResult.Succeeded, "No confirmó la habilidad: " + confirmResult.Error + " fase " + session.Phase);
            AcceptRewards(session); // 1000 → 400 PV crosses the 80%, 60% and 40% item offers
            Require(session.Execute(new EndTurnCommand()).Succeeded, "No terminó el turno tras la habilidad.");
            Require(phaseChanges == 1 && session.Boss.PhaseIndex == 0 && session.Boss.AttackDice.Count == 3
                && session.Boss.AttackDice.Sides == 8 && session.Boss.ChainTargets == 2, "No entró en la fase 2 al 40%.");
            AdvancePlayers(session);
            RunBossTurn(session, BossActionKind.Attack, BossActionKind.Attack);
            Require(session.PendingBossAction == null, "Quedó una acción pendiente.");
            AdvancePlayers(session);
            RunBossAttack(session, 1);
            RunBossAttack(session, 2);
            Require(session.PrepareNextBossAction().Succeeded, "No preparó las cadenas de fase 2.");
            PendingBossAction chain = session.PendingBossAction;
            Require(chain.Kind == BossActionKind.Chain && chain.Targets.Count == 2 && chain.Targets[0] != chain.Targets[1],
                "La fase 2 no encadena a dos pecadores distintos.");
            Require(session.ResolvePendingBossAction(chain).Succeeded && CountChained(session) == 2, "No encadenó a los dos.");
            AdvancePlayers(session);
            int[] health = HealthSnapshot(session);
            Require(session.PrepareNextBossAction().Succeeded, "No preparó el golpe cargado de fase 2.");
            PendingBossAction strike = session.PendingBossAction;
            Require(strike.Kind == BossActionKind.ChargedStrike && strike.Targets.Count == 2 && strike.Roll.Spec.Count == 3,
                "El golpe cargado de fase 2 no usa 3d8 sobre los dos encadenados.");
            Require(!session.CompletePhysicalBossRoll(strike, strike.Roll.Revision, new[] { 4, 4 }), "Aceptó dos caras para 3d8.");
            Require(session.CompletePhysicalBossRoll(strike, strike.Roll.Revision, new[] { 2, 3, 4 }) && strike.Roll.Total == 90,
                "No aceptó las tres caras.");
            Require(session.ResolvePendingBossAction(strike).Succeeded && CountChained(session) == 0, "No rompió las dos cadenas.");
            for (int i = 0; i < session.Heroes.Count; i++)
            {
                bool hit = session.Heroes[i] == strike.Targets[0] || session.Heroes[i] == strike.Targets[1];
                Require(session.Heroes[i].Health == health[i] - (hit ? 90 : 0), "La misma tirada no golpeó a los dos encadenados.");
            }
            Require(session.PrepareNextBossAction().Succeeded && session.PendingBossAction.Kind == BossActionKind.Attack
                && session.PendingBossAction.Roll.Spec.Count == 3, "El ataque normal de fase 2 no usa 3d8.");
        }

        private static void ValidateSeededCompatibility(CombatCatalog catalog)
        {
            var boss = new BossDefinition("seeded", "Jefe con semilla", 1000, new DiceSpec(2, 8), "Juicio", 2, 2,
                new BossPhaseDefinition("Fase", 1f, new DiceSpec(3, 8), 2));
            CombatSession seeded = CreateSession(catalog, boss, false);
            CombatSession physical = CreateSession(catalog, boss, true);
            for (int round = 0; round < 5; round++)
            {
                AdvancePlayers(seeded);
                AdvancePlayers(physical);
                while (seeded.Phase == CombatPhase.BossTurn)
                {
                    Require(physical.PrepareNextBossAction().Succeeded, "No preparó la acción equivalente.");
                    PendingBossAction pending = physical.PendingBossAction;
                    if (pending.Roll != null)
                    {
                        var faces = new int[pending.Roll.Spec.Count];
                        for (int i = 0; i < faces.Length; i++) faces[i] = 1;
                        Require(physical.CompletePhysicalBossRoll(pending, pending.Roll.Revision, faces),
                            "No aceptó las mismas caras del generador determinista.");
                    }
                    Require(seeded.ExecuteNextBossAction().Succeeded && physical.ResolvePendingBossAction(pending).Succeeded,
                        "Falló la ejecución compatible.");
                    Require(seeded.Phase == physical.Phase && seeded.Round == physical.Round
                        && seeded.Boss.TurnsTaken == physical.Boss.TurnsTaken
                        && seeded.BossActionsExecuted == physical.BossActionsExecuted,
                        "La presentación física cambió las reglas del turno del jefe.");
                    for (int i = 0; i < seeded.Heroes.Count; i++)
                        Require(seeded.Heroes[i].Health == physical.Heroes[i].Health
                            && seeded.Heroes[i].IsChained == physical.Heroes[i].IsChained, "Cambió el daño o las cadenas frente al modo con semilla.");
                }
            }
        }

        private static void ValidateDamageFeedback(CombatCatalog catalog)
        {
            // Health 20, shield 40 and two blows of 60 (the 2 / 4 / 6 of before, x10); the ward leaves the item's health.
            int savedHealth = new CombatItemDefinition(CombatItemKind.LightFragment).SavedHealth;
            var ability = new AbilityDefinition("Prueba de protecciones", 0, new DiceSpec(1, 6), CombatTargetPattern.Self,
                new CombatEffectDefinition(CombatEffectKind.Shield, EffectAmountMode.Fixed, 40),
                new CombatEffectDefinition(CombatEffectKind.Damage, EffectAmountMode.Fixed, 60),
                new CombatEffectDefinition(CombatEffectKind.Damage, EffectAmountMode.Fixed, 60));
            CombatSession session = CreateSession(catalog, catalog.Boss, false, heroHealth: 20, fragment: true, ability: ability);
            // A hero's item goes straight to choosing the hero (picking is the confirmation): there is no ConfirmItemUse step.
            Require(session.Execute(new UseItemCommand(CombatItemKind.LightFragment)).Succeeded
                && session.SelectItemTarget(0).Succeeded,
                "No preparó Fragmento de luz para comprobar la inmunidad.");
            var damageEvents = new List<CombatEvent>();
            session.EventRaised += combatEvent =>
            {
                if (combatEvent.Type == CombatEventType.Damage) damageEvents.Add(combatEvent);
            };
            Require(session.Execute(new AbilityCommand()).Succeeded && session.ConfirmPendingRoll().Succeeded,
                "No resolvió la habilidad de prueba.");
            Require(damageEvents.Count == 2 && damageEvents[0].Amount == 20 - savedHealth && damageEvents[0].AbsorbedAmount == 40
                && !damageEvents[0].PreventedByImmunity, "El evento no separó PV perdidos y escudo absorbido.");
            Require(damageEvents[1].Amount == 0 && damageEvents[1].AbsorbedAmount == 0
                && damageEvents[1].PreventedByImmunity && session.Heroes[0].Health == savedHealth,
                "El evento confundió inmunidad con daño cero o bloqueo por escudo.");
            Require(session.Execute(new EndTurnCommand()).Succeeded
                && !session.Heroes[0].IsDamageImmune && !session.Heroes[0].HasDeathWard,
                "La inmunidad activada en un turno de héroe pasó al siguiente turno.");
        }

        private static void ValidateDeathWard(CombatCatalog catalog, bool physical, bool ally, bool chargedStrike)
        {
            // A boss hit with faces of 1 is 2 x the base multiplier (20). With one hit of health the first boss hit is lethal.
            // With three hits of health, two nonlethal hits leave one hit; the ward must survive the next round and stop the
            // charged strike instead. Fragmento de luz leaves the health its item says (10), not 1.
            int hit = 2 * catalog.BaseMultiplier;
            int savedHealth = new CombatItemDefinition(CombatItemKind.LightFragment).SavedHealth;
            var boss = new BossDefinition("ward", "Jefe de prueba", 1000, new DiceSpec(2, 8), "Juicio",
                chargedStrike ? 2 : 10, 1);
            CombatSession session = CreateSession(catalog, boss, physical,
                heroHealth: chargedStrike ? 3 * hit : hit, fragment: true);
            HeroCombatantState protectedHero = session.Heroes[0];
            if (ally)
                Require(session.Execute(new BasicAttackCommand()).Succeeded && session.ConfirmPendingRoll().Succeeded
                    && session.Execute(new EndTurnCommand()).Succeeded, "No avanzó al aliado que concede la protección.");
            Require(session.CurrentHero == session.Heroes[ally ? 1 : 0], "Otorgante incorrecto en la prueba de protección.");
            Require(session.Execute(new UseItemCommand(CombatItemKind.LightFragment)).Succeeded
                && session.SelectItemTarget(0).Succeeded
                && protectedHero.HasDeathWard && !protectedHero.IsDamageImmune,
                "Fragmento de luz no dejó una protección pendiente sobre el objetivo.");
            int deaths = 0;
            int saves = 0;
            var damage = new List<CombatEvent>();
            session.EventRaised += combatEvent =>
            {
                if (combatEvent.Target != protectedHero) return;
                if (combatEvent.Type == CombatEventType.Death) deaths++;
                if (combatEvent.Type == CombatEventType.Item) saves++;
                if (combatEvent.Type == CombatEventType.Damage) damage.Add(combatEvent);
            };

            AdvancePlayers(session);
            Require(protectedHero.HasDeathWard && !protectedHero.IsDamageImmune,
                "La protección desapareció al terminar un turno de héroe, antes del ataque del jefe.");
            if (chargedStrike)
            {
                ResolveWardBossStep(session, physical, BossActionKind.Attack);
                ResolveWardBossStep(session, physical, BossActionKind.Attack);
                ResolveWardBossStep(session, physical, BossActionKind.Chain);
                Require(session.Round == 2 && protectedHero.Health == hit && protectedHero.IsChained
                    && protectedHero.HasDeathWard && !protectedHero.IsDamageImmune && saves == 0,
                    "El daño no letal o el cambio de ronda consumió la protección.");
                AdvancePlayers(session);
                damage.Clear();
            }

            ResolveWardBossStep(session, physical, chargedStrike ? BossActionKind.ChargedStrike : BossActionKind.Attack);
            Require(protectedHero.IsAlive && protectedHero.Health == savedHealth && !protectedHero.HasDeathWard
                && protectedHero.IsDamageImmune && !protectedHero.IsChained && deaths == 0 && saves == 1,
                "El golpe letal no salvó al héroe con los PV del objeto e inmunidad, o publicó una muerte falsa.");
            ResolveWardBossStep(session, physical, BossActionKind.Attack);
            Require(damage.Count == 2 && damage[0].Amount == hit - savedHealth && damage[1].Amount == 0
                && damage[1].PreventedByImmunity && protectedHero.Health == savedHealth && deaths == 0 && saves == 1,
                "Un segundo impacto del mismo turno mató al protegido o activó de nuevo el objeto.");
            Require(session.Phase == CombatPhase.PlayerAction && !protectedHero.IsDamageImmune
                && !protectedHero.HasDeathWard, "La inmunidad del jefe no expiró al terminar su turno.");

            AdvancePlayers(session);
            ResolveWardBossStep(session, physical, BossActionKind.Attack);
            Require(!protectedHero.IsAlive && protectedHero.Health == 0 && deaths == 1 && saves == 1,
                "La protección se reutilizó o la inmunidad persistió hasta el siguiente turno del jefe.");
        }

        private static void ResolveWardBossStep(CombatSession session, bool physical, BossActionKind kind)
        {
            Require(session.PrepareNextBossAction().Succeeded && session.PendingBossAction.Kind == kind,
                "El paso del jefe no coincide con la prueba de Fragmento de luz.");
            PendingBossAction pending = session.PendingBossAction;
            if (physical)
            {
                if (pending.Roll != null)
                {
                    var faces = new int[pending.Roll.Spec.Count];
                    for (int i = 0; i < faces.Length; i++) faces[i] = 1;
                    Require(session.CompletePhysicalBossRoll(pending, pending.Roll.Revision, faces), "No aceptó las caras físicas.");
                }
                Require(session.ResolvePendingBossAction(pending).Succeeded, "No resolvió el impacto físico.");
            }
            else Require(session.ExecuteNextBossAction().Succeeded, "No resolvió el paso con semilla.");
        }

        private static CombatSession CreateSession(CombatCatalog catalog, BossDefinition boss, bool physical,
            bool poison = false, int heroHealth = 1000, bool fragment = false, AbilityDefinition ability = null)
        {
            var session = new CombatSession(catalog, new EmptyBoard(), new FirstRandom(),
                rewardRandom: fragment ? (IRandomSource)new LastRandom() : new FirstRandom(), physicalBossRolls: physical);
            var heroes = new List<HeroCombatantState>();
            for (int i = 0; i < 3; i++)
                heroes.Add(new HeroCombatantState(new HeroDefinition("test" + i, "test" + i, "Pecador " + i,
                    "prueba", heroHealth, 3 - i, new DiceSpec(1, 6), ability, Color.white), i));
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

        private static void AssertUnchanged(CombatSession session, int[] health, int actions)
        {
            for (int i = 0; i < health.Length; i++)
                Require(health[i] == session.Heroes[i].Health, "La preparación o los dados aplicaron daño anticipado.");
            Require(session.BossActionsExecuted == actions, "La preparación o los dados consumieron presupuesto.");
        }

        /// <summary>Play a full boss turn with physical faces of 1, checking the kind of every step in order (attacks count, the chain step does not).</summary>
        private static void RunBossTurn(CombatSession session, params BossActionKind[] kinds)
        {
            Require(session.Phase == CombatPhase.BossTurn, "No es el turno del jefe.");
            int actions = 0;
            for (int i = 0; i < kinds.Length; i++)
            {
                Require(session.PrepareNextBossAction().Succeeded && session.PendingBossAction != null, "No preparó el paso " + (i + 1) + ".");
                PendingBossAction pending = session.PendingBossAction;
                int expectedNumber = kinds[i] == BossActionKind.Chain ? 0 : ++actions; // chaining is free
                Require(pending.Kind == kinds[i] && pending.ActionNumber == expectedNumber,
                    $"Paso {i + 1}: se esperaba {kinds[i]} y fue {pending.Kind} (número {pending.ActionNumber}).");
                if (pending.Roll != null)
                {
                    var faces = new int[pending.Roll.Spec.Count];
                    for (int f = 0; f < faces.Length; f++) faces[f] = 1;
                    Require(session.CompletePhysicalBossRoll(pending, pending.Roll.Revision, faces), "No aceptó las caras.");
                }
                Require(session.ResolvePendingBossAction(pending).Succeeded, "No resolvió la acción " + (i + 1) + ".");
            }
            Require(session.Phase != CombatPhase.BossTurn, "El turno del jefe no terminó con " + kinds.Length + " acciones.");
        }

        private static void RunBossAttack(CombatSession session, int actionNumber)
        {
            Require(session.PrepareNextBossAction().Succeeded, "No preparó el ataque " + actionNumber + ".");
            PendingBossAction pending = session.PendingBossAction;
            Require(pending.Kind == BossActionKind.Attack && pending.ActionNumber == actionNumber, "No era un ataque normal.");
            var faces = new int[pending.Roll.Spec.Count];
            for (int f = 0; f < faces.Length; f++) faces[f] = 1;
            Require(session.CompletePhysicalBossRoll(pending, pending.Roll.Revision, faces)
                && session.ResolvePendingBossAction(pending).Succeeded, "No resolvió el ataque " + actionNumber + ".");
        }

        private static void AcceptRewards(CombatSession session)
        {
            while (session.Phase == CombatPhase.ItemReward)
                Require(session.AcceptItemReward(0).Succeeded, "No aceptó la oferta de objeto.");
        }

        private static int CountChained(CombatSession session)
        {
            int count = 0;
            for (int i = 0; i < session.Heroes.Count; i++) if (session.Heroes[i].IsChained) count++;
            return count;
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
            public void FillQuakeSlots(List<QuakeSlot> results) => results.Clear();
            public bool Relocate(IReadOnlyList<HeroRelocation> moves) => false;
            public int BreakSlots(IReadOnlyList<int> slotIds) => 0;
        }
    }
}
