using System;
using System.Collections.Generic;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DescensoCartas3D.EditorTools
{
    public static class BossFeatureValidation
    {
        [MenuItem("Tools/Descenso al Infierno/Validar lógica del jefe")]
        public static void RunFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Run();
            Debug.Log("[Descenso] Validación del jefe completada.");
        }

        public static void Run()
        {
            ValidateConfiguredCatalog();
            ValidateIntentSequence();
            ValidateSingleHeroBudget();
            ValidateDicePresentationAssets();
        }

        private static void ValidateDicePresentationAssets()
        {
            const string cubePath = "Assets/DescensoCartas3D/Prefabs/VFX/DiceCubeVfx.prefab";
            const string physicsMaterialPath = "Assets/DescensoCartas3D/Materials/VFX/PM_DiceBounce.asset";
            const string scenePath = "Assets/DescensoCartas3D/Scenes/MesaAuto.unity";
            GameObject cube = AssetDatabase.LoadAssetAtPath<GameObject>(cubePath);
            PhysicsMaterial physicsMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(physicsMaterialPath);
            Require(cube != null, "No se encontró el prefab cúbico de dado.");
            Require(physicsMaterial != null, "No se encontró el material físico de los dados.");
            Require(cube.GetComponent<MeshFilter>() != null, "El prefab de dado no contiene una malla cúbica.");
            Require(cube.GetComponent<MeshRenderer>() != null, "El prefab de dado no contiene renderer.");
            Require(cube.transform.localScale.x >= 1.15f, "El prefab de dado continúa demasiado pequeño.");
            Require(cube.transform.Find("Pip_Front") != null, "El prefab cúbico no contiene marcas de dado.");
            Collider[] prefabColliders = cube.GetComponentsInChildren<Collider>(true);
            Require(prefabColliders.Length == 1 && prefabColliders[0].transform == cube.transform, "El dado debe tener un único collider en su raíz.");
            Require(prefabColliders[0].sharedMaterial == physicsMaterial, "El collider del dado no usa el material físico configurado.");
            Rigidbody prefabBody = cube.GetComponent<Rigidbody>();
            Require(prefabBody != null, "El prefab de dado no contiene Rigidbody.");
            Require(prefabBody.isKinematic && !prefabBody.useGravity, "El Rigidbody del pool no está configurado en reposo.");
            Require(physicsMaterial.bounciness >= 0.3f, "El material físico no permite un rebote visible.");

            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                CombatController controller = FindSceneComponent<CombatController>(scene);
                CombatDiceVfx diceVfx = FindSceneComponent<CombatDiceVfx>(scene);
                Camera camera = FindSceneComponent<Camera>(scene);
                Transform runtimeRoot = null;
                try
                {
                    Require(controller != null, "MesaAuto no contiene CombatController.");
                    Require(diceVfx != null, "MesaAuto no contiene CombatDiceVfx.");
                    Require(camera != null, "MesaAuto no contiene cámara.");

                    var serialized = new SerializedObject(diceVfx);
                    SerializedProperty cubeReference = serialized.FindProperty("cubePrefab");
                    SerializedProperty spawnReference = serialized.FindProperty("spawnPoint");
                    SerializedProperty physicsReference = serialized.FindProperty("physicsMaterial");
                    Require(cubeReference != null && cubeReference.objectReferenceValue == cube, "MesaAuto no referencia el prefab cúbico de dado.");
                    Require(spawnReference != null && spawnReference.objectReferenceValue != null, "MesaAuto no tiene punto de aparición para dados.");
                    Require(physicsReference != null && physicsReference.objectReferenceValue == physicsMaterial, "MesaAuto no referencia el material físico de los dados.");
                    Require(diceVfx.MaximumAnimationDuration >= 3.5f, "La tirada física configurada es demasiado breve.");
                    Require(Mathf.Approximately(camera.fieldOfView, 48f), "El encuadre legible de MesaAuto no está configurado.");

                    float duration = diceVfx.PlayPlayerRoll(new DiceSpec(2, 8));
                    runtimeRoot = controller.transform.Find("CombatDiceVfxRoot");
                    Require(duration > 3.5f, "La presentación de dados no devolvió un tiempo físico válido.");
                    Require(diceVfx.IsAnimating && diceVfx.ActiveDiceCount == 2, "Una tirada 2d8 no creó dos dados visibles.");
                    Require(runtimeRoot != null, "No se creó la raíz visual de los dados.");
                    Transform arena = runtimeRoot.Find("DicePhysicsArena");
                    Require(arena != null && arena.gameObject.activeSelf, "La tirada no activó su arena física.");
                    Require(arena.GetComponents<BoxCollider>().Length == 5, "La arena física no contiene piso y cuatro paredes.");
                    int activeCubeCount = 0;
                    for (int i = 0; i < runtimeRoot.childCount; i++)
                    {
                        Transform child = runtimeRoot.GetChild(i);
                        if (!child.name.StartsWith("DiceCube") || !child.gameObject.activeSelf) continue;
                        activeCubeCount++;
                        Rigidbody body = child.GetComponent<Rigidbody>();
                        Collider collider = child.GetComponent<Collider>();
                        Require(body != null && !body.isKinematic && body.useGravity, "Un dado visible no activó su física.");
                        Require(body.linearVelocity.sqrMagnitude > 1f && body.angularVelocity.sqrMagnitude > 1f, "Un dado visible no recibió lanzamiento ni giro.");
                        Require(collider != null && collider.enabled, "Un dado visible no activó su collider.");
                    }
                    Require(activeCubeCount == 2, "La tirada 2d8 no activó dos cubos físicos.");

                    diceVfx.Stop();
                    diceVfx.PlayBossRoll(new DiceSpec(1, 8));
                    diceVfx.PlayBossRoll(new DiceSpec(2, 8));
                    Require(diceVfx.IsBossRollActive && diceVfx.ActiveDiceCount == 1, "La tirada física del jefe no se activó.");
                    Require(diceVfx.PendingBossRollCount == 1, "Las tiradas consecutivas del jefe no se conservaron en cola.");
                    Renderer bossDieRenderer = FindActiveDieRenderer(runtimeRoot);
                    Require(bossDieRenderer != null, "No se encontró el dado visible del jefe.");
                    var properties = new MaterialPropertyBlock();
                    bossDieRenderer.GetPropertyBlock(properties);
                    int colorId = bossDieRenderer.sharedMaterial.HasProperty("_BaseColor")
                        ? Shader.PropertyToID("_BaseColor")
                        : Shader.PropertyToID("_Color");
                    Color bossColor = properties.GetColor(colorId);
                    Require(bossColor.r > 0.9f && bossColor.g < 0.1f && bossColor.b < 0.1f, "El dado del jefe no es rojo.");
                }
                finally
                {
                    if (diceVfx != null) diceVfx.Stop();
                    if (runtimeRoot != null) UnityEngine.Object.DestroyImmediate(runtimeRoot.gameObject);
                }
            }
            finally
            {
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        private static Renderer FindActiveDieRenderer(Transform runtimeRoot)
        {
            if (runtimeRoot == null) return null;
            for (int i = 0; i < runtimeRoot.childCount; i++)
            {
                Transform child = runtimeRoot.GetChild(i);
                if (child.gameObject.activeSelf && child.name.StartsWith("DiceCube"))
                    return child.GetComponent<Renderer>();
            }

            return null;
        }

        private static void ValidateConfiguredCatalog()
        {
            CombatCatalog catalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(
                "Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset");
            Require(catalog != null && catalog.Boss != null, "No se encontró el catálogo de combate configurado.");
            Require(
                catalog.Boss.BasicAttackDice.IsConfigured
                && catalog.Boss.BasicAttackDice.Count == 1
                && catalog.Boss.BasicAttackDice.Sides == 8,
                "El ataque básico configurado no usa 1d8.");
            Require(
                catalog.Boss.ChargedAttackDice.IsConfigured
                && catalog.Boss.ChargedAttackDice.Count == 2
                && catalog.Boss.ChargedAttackDice.Sides == 8,
                "El ataque cargado configurado no usa 2d8 explícito.");
            Require(catalog.Boss.TimedAbilityKind == BossAbilityKind.ChainTargets, "El catálogo no usa la habilidad de cadenas.");
            Require(catalog.Boss.AbilityInterval == 2, "El intervalo configurado de cadenas no es dos.");
            Require(catalog.Boss.Phases.Count == 1, "El catálogo debe tener un único cambio de fase al 50%.");
            BossPhaseDefinition phase = catalog.Boss.Phases[0];
            Require(Mathf.Approximately(phase.HealthThreshold, 0.5f), "El cambio de fase no está configurado al 50%.");
            Require(phase.ChainedTargetCount == 2, "La segunda fase no está configurada para dos cadenas.");
        }

        private static void ValidateIntentSequence()
        {
            CombatCatalog catalog = CombatCatalog.CreateRuntimeDefaults();
            try
            {
                BossDefinition bossDefinition = new BossDefinition(
                    "validation_boss",
                    "Jefe de validación",
                    320,
                    new DiceSpec(1, 8),
                    new DiceSpec(2, 8),
                    "Condena encadenada",
                    BossAbilityKind.ChainTargets,
                    2,
                    new BossPhaseDefinition("Cadenas gemelas", 0.5f, 0, 2, 2));
                CombatSession session = CreateSession(catalog, bossDefinition, 100, new DiceSpec(1, 2, 19));
                AcceptPendingRewards(session);

                CompleteHeroTurns(session, null);
                Require(session.Phase == CombatPhase.BossTurn, "La primera ronda no llegó al turno del jefe.");
                Require(session.BossActionBudget == 2, "Tres héroes vivos deben producir dos acciones.");
                Require(session.BossIntent.Kind == BossIntentKind.BasicAttack, "El primer turno debe anunciar ataque básico.");
                ExecuteBossTurn(session);

                CompleteHeroTurns(session, null);
                Require(session.BossIntent.Kind == BossIntentKind.Chain, "El segundo turno debe anunciar encadenamiento.");
                Require(session.Boss.MaxChainedTargets == 1, "La primera fase solo puede encadenar a un héroe.");
                Require(session.ExecuteNextBossAction().Succeeded, "El encadenamiento de fase uno falló.");
                HeroCombatantState firstLocked = FindLocked(session.Heroes);
                Require(firstLocked != null, "La habilidad no dejó un héroe encadenado.");
                HeroCombatantState normalTarget = null;
                Action<CombatEvent> captureNormalTarget = combatEvent =>
                {
                    if (combatEvent.Type == CombatEventType.Damage && combatEvent.Source == session.Boss)
                        normalTarget = combatEvent.Target as HeroCombatantState;
                };
                session.EventRaised += captureNormalTarget;
                Require(session.ExecuteNextBossAction().Succeeded, "El ataque normal posterior al encadenamiento falló.");
                session.EventRaised -= captureNormalTarget;
                Require(normalTarget != null && normalTarget != firstLocked, "El ataque normal golpeó al objetivo recién encadenado.");
                Require(session.BossIntent.Kind == BossIntentKind.ChargedAttack, "El tercer turno debe anunciar ataque cargado.");

                bool blockedMoveObserved = false;
                CompleteHeroTurns(session, hero =>
                {
                    if (hero != firstLocked) return;
                    blockedMoveObserved = !session.CanCurrentHeroMove;
                    CombatCommandResult move = session.Execute(new MoveCommand());
                    Require(!move.Succeeded, "Un héroe encadenado pudo iniciar movimiento.");
                });
                Require(blockedMoveObserved, "No se observó el bloqueo de movimiento durante el turno del objetivo.");
                Require(session.Boss.MaxChainedTargets == 2, "El umbral del 50% no activó las cadenas gemelas.");
                Require(session.BossIntent.Kind == BossIntentKind.ChargedAttack, "El ataque cargado pendiente se perdió al cambiar de fase.");

                HeroCombatantState chargedTarget = null;
                Action<CombatEvent> captureChargedTarget = combatEvent =>
                {
                    if (combatEvent.Type == CombatEventType.Damage && combatEvent.Source == session.Boss)
                        chargedTarget = combatEvent.Target as HeroCombatantState;
                };
                session.EventRaised += captureChargedTarget;
                Require(session.ExecuteNextBossAction().Succeeded, "El ataque cargado falló.");
                session.EventRaised -= captureChargedTarget;
                Require(chargedTarget == firstLocked, "El ataque cargado no golpeó al objetivo encadenado.");
                Require(!firstLocked.IsMovementLocked, "Las cadenas no se liberaron después del impacto.");
                normalTarget = null;
                session.EventRaised += captureNormalTarget;
                Require(session.ExecuteNextBossAction().Succeeded, "El ataque adicional del tercer turno falló.");
                session.EventRaised -= captureNormalTarget;
                Require(normalTarget != null && normalTarget != firstLocked, "El ataque adicional repitió el objetivo cargado.");
                Require(session.BossIntent.Kind == BossIntentKind.Chain && session.BossIntent.TargetCount == 2, "La intención de fase dos no anuncia dos cadenas.");

                CompleteHeroTurns(session, null);
                Require(session.ExecuteNextBossAction().Succeeded, "El encadenamiento de fase dos falló.");
                Require(CountLocked(session.Heroes) == 2, "La fase dos no encadenó exactamente dos héroes.");
                var doubleLocked = new List<HeroCombatantState>(2);
                for (int i = 0; i < session.Heroes.Count; i++)
                    if (session.Heroes[i].IsMovementLocked) doubleLocked.Add(session.Heroes[i]);
                normalTarget = null;
                session.EventRaised += captureNormalTarget;
                Require(session.ExecuteNextBossAction().Succeeded, "El ataque restante de fase dos falló.");
                session.EventRaised -= captureNormalTarget;
                Require(normalTarget != null && !normalTarget.IsMovementLocked, "El ataque restante golpeó a uno de los dos objetivos encadenados.");

                CompleteHeroTurns(session, null);
                Require(session.BossIntent.Kind == BossIntentKind.ChargedAttack && session.BossIntent.TargetCount == 2, "El turno posterior no anunció el ataque cargado doble.");
                var chargedHits = new List<HeroCombatantState>(2);
                bool chargedDamageMismatch = false;
                Action<CombatEvent> captureDoubleCharged = combatEvent =>
                {
                    if (combatEvent.Type != CombatEventType.Damage || combatEvent.Source != session.Boss) return;
                    chargedHits.Add(combatEvent.Target as HeroCombatantState);
                    if (combatEvent.Amount != 2) chargedDamageMismatch = true;
                };
                session.EventRaised += captureDoubleCharged;
                Require(session.ExecuteNextBossAction().Succeeded, "El ataque cargado doble falló.");
                session.EventRaised -= captureDoubleCharged;
                Require(chargedHits.Count == 2 && !chargedDamageMismatch, "El ataque cargado doble no resolvió dos impactos de 2d8.");
                Require(chargedHits.Contains(doubleLocked[0]) && chargedHits.Contains(doubleLocked[1]), "El ataque cargado doble no golpeó a ambos objetivos encadenados.");
                Require(!doubleLocked[0].IsMovementLocked && !doubleLocked[1].IsMovementLocked, "El ataque cargado doble no liberó ambas cadenas.");
                normalTarget = null;
                session.EventRaised += captureNormalTarget;
                Require(session.ExecuteNextBossAction().Succeeded, "El ataque adicional posterior a las cadenas gemelas falló.");
                session.EventRaised -= captureNormalTarget;
                Require(normalTarget != null && !chargedHits.Contains(normalTarget), "El ataque adicional repitió un objetivo del ataque cargado doble.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        private static void ValidateSingleHeroBudget()
        {
            CombatCatalog catalog = CombatCatalog.CreateRuntimeDefaults();
            try
            {
                BossDefinition bossDefinition = new BossDefinition(
                    "budget_boss",
                    "Jefe de presupuesto",
                    1000,
                    new DiceSpec(1, 2, 150),
                    new DiceSpec(2, 2, 150),
                    "Condena encadenada",
                    BossAbilityKind.ChainTargets,
                    2);
                CombatSession session = CreateSession(catalog, bossDefinition, 100, new DiceSpec(1, 2));
                AcceptPendingRewards(session);
                CompleteHeroTurns(session, null);
                ExecuteBossTurn(session);
                Require(CountLiving(session.Heroes) == 1, "El escenario de presupuesto no dejó un único héroe vivo.");
                CompleteHeroTurns(session, null);
                Require(session.Phase == CombatPhase.BossTurn, "El escenario de un héroe no llegó al turno del jefe.");
                Require(session.BossActionBudget == 1, "Un único héroe vivo debe producir una acción del jefe.");
                Require(session.BossIntent.Kind == BossIntentKind.Chain, "El turno de una acción no anunció el encadenamiento.");
                ExecuteBossTurn(session);
                Require(CountLocked(session.Heroes) == 1, "El único héroe vivo no quedó encadenado.");
                CompleteHeroTurns(session, null);
                Require(session.BossActionBudget == 1, "El ataque cargado con un héroe vivo debe conservar una sola acción.");
                Require(session.BossIntent.Kind == BossIntentKind.ChargedAttack, "El turno posterior no anunció el ataque cargado.");
                ExecuteBossTurn(session);
                Require(session.Phase == CombatPhase.Defeat, "El ataque cargado no resolvió la derrota esperada.");
                Require(CountLocked(session.Heroes) == 0, "La derrota no liberó el bloqueo de movimiento.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        private static CombatSession CreateSession(
            CombatCatalog catalog,
            BossDefinition bossDefinition,
            int heroHealth,
            DiceSpec heroAttack)
        {
            var random = new MinimumRandomSource();
            var session = new CombatSession(catalog, new EmptySpatialService(), random, new MinimumDiceRoller(random), random, false, random);
            var heroes = new List<HeroCombatantState>(3);
            for (int i = 0; i < 3; i++)
            {
                var definition = new HeroDefinition(
                    $"validation_card_{i}",
                    $"validation_hero_{i}",
                    $"Héroe {i + 1}",
                    "Validación",
                    heroHealth,
                    3 - i,
                    heroAttack,
                    null);
                heroes.Add(new HeroCombatantState(definition, i));
            }

            CombatCommandResult result = session.Start(heroes, new BossCombatantState(bossDefinition));
            Require(result.Succeeded, result.Error);
            return session;
        }

        private static void AcceptPendingRewards(CombatSession session)
        {
            int guard = 0;
            while (session.Phase == CombatPhase.ItemReward && guard++ < 10)
            {
                CombatCommandResult result = session.AcceptItemReward(0);
                Require(result.Succeeded, result.Error);
            }
            Require(guard < 10, "La selección de recompensas no terminó.");
        }

        private static void CompleteHeroTurns(CombatSession session, Action<HeroCombatantState> beforeAction)
        {
            int guard = 0;
            while (session.Phase != CombatPhase.BossTurn && !session.IsTerminal && guard++ < 40)
            {
                if (session.Phase == CombatPhase.ItemReward)
                {
                    AcceptPendingRewards(session);
                    continue;
                }

                if (session.Phase == CombatPhase.PlayerAction)
                {
                    beforeAction?.Invoke(session.CurrentHero);
                    CombatCommandResult attack = session.Execute(new BasicAttackCommand());
                    Require(attack.Succeeded, attack.Error);
                    CombatCommandResult confirm = session.ConfirmPendingRoll();
                    Require(confirm.Succeeded, confirm.Error);
                    continue;
                }

                if (session.Phase == CombatPhase.PostAction)
                {
                    CombatCommandResult end = session.Execute(new EndTurnCommand());
                    Require(end.Succeeded, end.Error);
                    continue;
                }

                throw new InvalidOperationException($"Fase inesperada durante validación: {session.Phase}.");
            }
            Require(guard < 40, "Los turnos de héroe no terminaron.");
        }

        private static void ExecuteBossTurn(CombatSession session)
        {
            int guard = 0;
            while (session.Phase == CombatPhase.BossTurn && guard++ < 10)
            {
                CombatCommandResult result = session.ExecuteNextBossAction();
                Require(result.Succeeded, result.Error);
            }
            Require(guard < 10, "El turno del jefe no terminó.");
        }

        private static HeroCombatantState FindLocked(IReadOnlyList<HeroCombatantState> heroes)
        {
            for (int i = 0; i < heroes.Count; i++)
                if (heroes[i].IsMovementLocked) return heroes[i];
            return null;
        }

        private static int CountLocked(IReadOnlyList<HeroCombatantState> heroes)
        {
            int count = 0;
            for (int i = 0; i < heroes.Count; i++)
                if (heroes[i].IsMovementLocked) count++;
            return count;
        }

        private static int CountLiving(IReadOnlyList<HeroCombatantState> heroes)
        {
            int count = 0;
            for (int i = 0; i < heroes.Count; i++)
                if (heroes[i].IsAlive) count++;
            return count;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static T FindSceneComponent<T>(Scene scene) where T : Component
        {
            T[] components = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < components.Length; i++)
                if (components[i].gameObject.scene == scene) return components[i];
            return null;
        }

        private sealed class MinimumRandomSource : IRandomSource
        {
            public int NextInclusive(int minimum, int maximum) => minimum;
        }

        private sealed class MinimumDiceRoller : IDiceRoller
        {
            private readonly IRandomSource _random;

            public MinimumDiceRoller(IRandomSource random)
            {
                _random = random;
            }

            public DiceRoll Roll(DiceSpec dice)
            {
                var roll = new DiceRoll(dice);
                roll.Roll(_random);
                return roll;
            }

            public void Reroll(DiceRoll roll)
            {
                roll.Roll(_random);
            }
        }

        private sealed class EmptySpatialService : ICombatSpatialService
        {
            public bool HasActiveSlotEffect => false;

            public void FillAdjacentAllies(HeroCombatantState hero, ICollection<HeroCombatantState> results)
            {
                results.Clear();
            }

            public HeroCombatantState GetBehind(HeroCombatantState hero) => null;

            public IReadOnlyList<SlotEffectSpawn> SpawnRoundEffects(
                IReadOnlyList<SlotEffectDefinition> effects,
                IRandomSource random)
            {
                return Array.Empty<SlotEffectSpawn>();
            }

            public SlotEffectDefinition ConsumeEffect(HeroCombatantState hero) => null;

            public string GetLocation(HeroCombatantState hero) => "validación";

            public void ClearEffects()
            {
            }
        }
    }
}
