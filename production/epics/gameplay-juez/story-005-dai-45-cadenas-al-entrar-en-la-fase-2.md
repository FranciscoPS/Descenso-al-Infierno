# Story 005: DAI-45 — Al entrar en la fase 2, el Juez encadena en el acto y su siguiente turno abre con el Juicio Encadenado

> **Epic**: Gameplay: carta del Juez (DAI-22)
> **Jira**: DAI-45 — https://blackdoorstudios.atlassian.net/browse/DAI-45 (Tarea)
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md` (Features: «Combate de jefe por turnos… (El Juez)»). Origen: pedido de Francisco del 2026-12-02. Matiza AC-3 de DAI-43 (`story-004-dai-43-golpe-al-terminar-el-turno.md`): el golpe al suelo sigue sin tocar el ciclo, pero ahora le siguen unas cadenas que sí lo reinician.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW (solo C# de juego; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: la regla vive en el dominio (`CombatSession`, `BossCombatantState`) y se prueba en EditMode; qué fase encadena al entrar se elige en el Inspector (`BossPhaseDefinition.chainOnEnter`)
- Forbidden: gastar acciones del Juez en estas cadenas; soltar a un encadenado para atar a otro; cambiar la presentación de Encadenar
- Guardrail: `BossCycleTests`, `BossQuakeTests`, `CombatSessionFlowTests`, `SpecialSlotTests` y `RewardMilestoneTests` siguen en verde; una fase sin `chainOnEnter` juega como antes

### Lo que pide Francisco (2026-12-02)

«Quiero que cuando el jefe entre a su segunda fase, justo después de que hace que las cartas se muevan a posiciones aleatorias, inmediatamente resetees lo de su encadenamiento. Con esto quiero decir que ahora, justo después de mover las cartas a las posiciones aleatorias, encadenes a los que toque encadenar y el siguiente sea el ataque fuerte. Es decir, básicamente forzamos a que comience su segunda fase siempre con esto de encadenamiento y demás.»

Sus respuestas del mismo día:
1. **Ya encadenados**: quien ya está encadenado se queda y se suma otro, hasta las dos cadenas de la fase.
2. **Último héroe de la ronda**: si él provoca la fase, el Juicio cae en ese mismo turno del Juez.
3. **Sin golpe al suelo** (no hay casillas donde caer): el Juez encadena igual.

Registro: ticket nuevo (DAI-45) en el épico del Juez.

### Estado anterior

- El ciclo contaba los turnos del Juez desde el inicio del combate (`TurnsTaken`, intervalo 3). Encadenaba al cerrar los turnos 2, 5, 8… y descargaba el Juicio Encadenado al abrir los turnos 3, 6, 9…
- Al entrar en *Veredicto final*, el golpe al suelo (DAI-43) llegaba al terminar el turno del héroe que cruzó el 50 % y no tocaba ese ciclo. La fase podía empezar sin nadie encadenado y con el Juicio a uno o dos turnos.

---

## Acceptance Criteria

*Del pedido de Francisco del 2026-12-02 y sus tres respuestas:*

- [x] **AC-1 En el acto**: al entrar en una fase con `chainOnEnter`, el Juez encadena justo después de su golpe al suelo, en el mismo paso intercalado entre dos turnos (`BossTurn` sin héroe actual). Después la ronda sigue con el héroe que venía. No gasta acciones ni tira dados.
- [x] **AC-2 Ya encadenados**: los que ya estaban encadenados siguen así. Se suman otros, al azar entre los vivos libres, hasta las cadenas de la fase (2 en *Veredicto final*). Si ya están todas, no hay paso de cadenas.
- [x] **AC-3 El Juicio, lo siguiente**: el siguiente turno del Juez abre con el Juicio Encadenado sobre todos los encadenados. Si el héroe que cruzó el umbral era el último de la ronda, ese turno empieza enseguida, tras las cadenas.
- [x] **AC-4 Sin golpe al suelo**: si el golpe no tiene dónde caer, o la fase no golpea, el Juez encadena igual al terminar el turno de ese héroe.
- [x] **AC-5 El ciclo sigue**: tras ese Juicio, el ciclo cuenta desde él: un turno normal, el turno de cadenas y el del golpe, como al empezar el combate.
- [x] **AC-6 Datos**: `BossPhaseDefinition.chainOnEnter` es un campo del Inspector, activo en *Veredicto final* (`DefaultCombatCatalog.asset` y `CombatCatalog.CreateDefaultBoss`). Una fase sin él no cambia el ciclo.
- [x] **AC-7 Tests**: EditMode cubre AC-1 a AC-6, y `BossCycleTests` queda ajustado a la regla nueva.
- [x] **AC-8 En la mesa**: en Play se ven el golpe, el vuelo de las cartas, las cadenas y, en el siguiente turno del Juez, el Juicio, con la presentación de siempre.

---

## Implementation Notes

1. **Datos.** `BossPhaseDefinition.chainOnEnter`, con tooltip y como parámetro opcional del constructor. Vale `true` en *Veredicto final*, en el asset y en el generador de valores por defecto.
2. **Ciclo.**
   - `BossCombatantState` cuenta el ciclo desde `_cycleStart` (`CycleTurns = TurnsTaken − _cycleStart`).
   - `ForceStrikeNextTurn()` lo pone en `TurnsTaken + 1 − intervalo`, así el turno que viene es de golpe y el ciclo sigue desde ahí.
   - `TurnsTaken` no cambia de significado.
3. **Sesión.**
   - `EvaluateBossPhase` deja pendientes las cadenas (`_phaseChainPending`) junto al golpe.
   - `TryPreparePhaseEntryStep` prepara primero el golpe al suelo y después las cadenas. Lo usan `FinishHeroTurn`, que abre el paso intercalado, y `PrepareNextBossAction`, dentro de ese paso y en el turno del Juez si una fase entrara ahí.
   - `TryPrepareEntryChain` fuerza el golpe del turno siguiente y prepara un paso `Chain` libre con los vivos que falten (`SelectRandomUnchainedHeroes`). Si no hay a quién sumar, no hay paso.
4. **Vista sin cambios.** `RunBossTurn` presenta este paso como el Encadenar de siempre (`CombatFeedbackVfx.Chain`).

---

## Out of Scope

- DAI-28 (casillas incendiadas): su paso libre irá en el mismo paso intercalado. El orden entre incendio y cadenas se decide en esa historia.
- Cambiar la presentación de Encadenar o del Juicio, sus tiempos o sus textos.
- Una franja propia para el paso intercalado.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/CombatData.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDomain.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/Tests/EditMode/Editor/BossQuakeTests.cs
- Assets/Tests/EditMode/Editor/BossCycleTests.cs
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1 a AC-6** (EditMode, `BossQuakeTests`, azar máximo y tablero en memoria):
  - `PhaseThatChainsOnEnter_ChainsRightAfterTheQuakeAndTheJudgesNextTurnOpensWithTheChargedStrike`
  - `PhaseThatChainsOnEnter_KeepsWhoeverIsAlreadyChainedAndAddsOthersUpToThePhaseChains`
  - `PhaseThatChainsOnEnter_EnteredByTheLastHeroOfTheRound_OpensTheJudgesTurnRightAfterWithTheChargedStrike`
  - `PhaseThatChainsOnEnter_WithNowhereForTheQuakeToLand_StillChainsWhenTheTurnEnds`
  - `PhaseThatChainsOnEnter_AfterItsChargedStrike_TheCycleRunsOnFromThatStrike`
  - `DefaultCatalog_TheJudgesSecondPhase_ChainsOnEnterInCodeAndAsset`
  - con el Juez del catálogo: `BossCycleTests.SecondPhase_AtHalfHealthRollsThreeD8ChainsTwoAtOnceAndStrikesOnTheJudgesNextTurn`
  - una fase sin `chainOnEnter` juega como antes: los tests de DAI-27 y DAI-43 de `BossQuakeTests` siguen en verde (por ejemplo, `QuakeAfterTheLastHeroOfTheRound_ComesBeforeTheJudgesTurnWhichThenRunsWhole`).
- **AC-8** (Play, `MesaAuto`):
  - Setup: partida hasta que un héroe deja al Juez bajo el 50 %.
  - Verify: al terminar su turno, el golpe y el vuelo de las cartas, «El Juez encadena a…» y el turno del héroe siguiente. En el siguiente turno del Juez, el Juicio Encadenado como acción 1.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- Tests EditMode en verde, con el resto de la suite.
- La comprobación en Play de AC-8.

**Status** (2026-12-02, tanda en batch sobre este proyecto con Unity cerrado):
- EditMode: 309 de 309 en verde, con los 6 tests nuevos y el ajustado.
- Play (`VfxPartida.Grabar`, 0 errores de ejecución):
  - el ataque del Mago mete al Juez en la fase 2;
  - al terminar su turno, «El Juez descarga Golpe del Veredicto», las cartas vuelan y «El Juez encadena a El Ahorcado y El Golem»;
  - sigue el turno del Ahorcado, encadenado;
  - el siguiente turno del Juez abre con «Juicio Encadenado → El Ahorcado y El Golem» (acción 1/2, 3d8): −150 a cada uno.
- Capturas en `production/qa/evidence/story-005-dai-45-cadenas-al-entrar-en-la-fase-2/`: `despues_encadena_tras_el_golpe.png` y `despues_juicio_en_su_turno.png`. Al comentario de cierre de DAI-45 suben esas dos; no hay «antes». Las imágenes no se commitean (ver `Docs/guia-de-trabajo.md`, sección «Evidencia visual y Jira»).

---

## Dependencies

- Depends on: DAI-43 (In Progress): el paso intercalado tras el turno del héroe
- Unlocks: None (DAI-28 comparte el paso intercalado)

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 8/8 passing
**Deviations**: None
**Test Evidence**: `BossQuakeTests` + `BossCycleTests` (EditMode 346/346); capturas en el comentario de cierre de DAI-45 (https://blackdoorstudios.atlassian.net/browse/DAI-45?focusedCommentId=10099); sello sin cambios al cerrar
**Reviewed by**: self, no independent review

## Calls beyond the design
- none beyond the design
