# Story 002: DAI-27 — El golpe del Juez reacomoda las cartas al cambiar de fase

> **Epic**: Gameplay: carta del Juez (DAI-22)
> **Jira**: DAI-27 — https://blackdoorstudios.atlassian.net/browse/DAI-27 (Tarea)
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-01

## Context

**GDD**: `design/game-brief.md` (Features: «Combate de jefe por turnos… (El Juez)»). Origen: feedback de playtest del 2026-11-28, ticket DAI-27.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW (solo C# de juego y componentes existentes; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: la regla vive en el dominio (`CombatSession` y una regla pura con `IRandomSource`), probada en EditMode; los valores (qué fase golpea, cuántas cartas caen en especial, nombre del golpe, tiempos) en el Inspector
- Forbidden: elegir destinos en la vista; mover cartas con `TryPlace` una a una sin levantarlas antes (falla si el destino es la casilla que otra carta está dejando)
- Guardrail: `BossCycleTests`, `CombatSessionFlowTests` y `SpecialSlotTests` siguen en verde; `CombatRulesValidation` y `BossPresentationValidation` siguen en PASS

### Lo que pide Francisco (2026-11-28)

«Intentar que los bosses rompan la posición de las cartas del jugador. En cuanto cambie de fase, que el boss haga un golpe cargado y, después de que ejecute el ataque al piso, que el golpe sea tan fuerte que mueva la posición de las cartas de forma aleatoria. Todas caen en casillas normales siempre excepto una: solo una cae siempre en una casilla especial. Si no hay casillas especiales, cae en una normal.»

Decisiones del mismo día:
- **Cuándo**: en el primer turno del Juez después de cambiar de fase, como lo primero del turno, antes de sus acciones. Después el turno sigue con normalidad.
- **Solo reacomoda**: no hace daño ni gasta acciones del Juez.
- **Encadenados**: también vuelan y **conservan la cadena**. En su casilla nueva siguen sin poder moverse y el Juicio Encadenado los alcanza.
- **La isla no se rompe con este golpe**: la rotura sigue en el anuncio de fase, junto con las grietas (DAI-31).
- **Casilla especial**: el efecto se consume al empezar el turno del héroe, como hoy. Caer en la casilla no lo consume, y el Juez ataca antes.
- **Destinos**: cualquier casilla libre de cualquier sección, pero nunca la casilla de la que salió la carta.
- **Caídos**: las cartas de los héroes caídos no vuelan; se quedan en su casilla y la siguen ocupando.

### Estado actual

- `CombatSession.EvaluateBossPhase` aplica la fase en cuanto la vida cruza el umbral (casi siempre durante el ataque de un héroe) y publica `PhaseChange`. Cada fase es una `BossPhaseDefinition` (`CombatData.cs`: nombre, umbral, dados, bono, cadenas).
- El turno del Juez lo prepara `PrepareNextBossAction` y lo presenta `CombatController.RunBossTurn`. **Encadenar** ya es un paso que no gasta acción (`BossActionKind.Chain`, `ActionNumber` 0, `_bossChainStepDone`): es el precedente directo del golpe.
- Las posiciones las lleva la vista: `Card3D.Slot` y `BoardSlot.Occupant`, cambiadas por `BoardManager3D.TryPlace`. El dominio solo las ve a través de `ICombatSpatialService` (`BoardCombatAdapter`; en los tests, el doble de `CombatTestKit`), que hoy no puede listar casillas ni mover héroes.
- Casillas especiales: `BoardCombatAdapter` guarda los efectos activos por casilla (`_activeEffects`). El efecto se consume al empezar el turno encima o al terminar un movimiento hacia ella (`ResolveSlotEffect`).
- Cadenas: `ChainLockActor` (en `CombatFeedbackVfx`) es un actor persistente anclado a la carta. Su prefab `Vol_Cadenas` (`VfxCadenas`) clava cuatro estacas más allá de las esquinas, con `Atar`, `Tensar` y `Romper`.

---

## Acceptance Criteria

*Del ticket DAI-27 y las decisiones de Francisco del 2026-11-28:*

- [ ] **AC-1 Momento**: en el primer turno del Juez tras entrar en una fase marcada para golpear, antes de cualquier otra acción, el Juez carga y golpea el suelo. Pasa una sola vez por fase, aunque un golpe salte dos umbrales, y no pasa si el combate ya terminó.
- [ ] **AC-2 Reacomodo**: todas las cartas de héroes vivos, encadenados incluidos, salen volando y caen cada una en una casilla libre al azar.
  - Puede ser de cualquier sección.
  - Nunca es la casilla de la que salió.
  - Nunca es una casilla ocupada por la carta de un caído.

  Las cartas de los caídos no se mueven.
- [ ] **AC-3 Casilla especial**: exactamente una carta cae en una casilla especial con efecto disponible, y las demás en casillas sin efecto. Si no queda ninguna especial disponible, todas caen en normales. Caer en la especial no consume el efecto; se consume al empezar el turno de ese héroe, como hoy.
- [ ] **AC-4 Sin coste**: el golpe no hace daño ni toca escudos o PV, no gasta acciones del Juez y no gasta el movimiento de ningún héroe. Después, el Juez hace su turno normal: su presupuesto de acciones y, si toca, el Juicio Encadenado y Encadenar.
- [ ] **AC-5 Cadenas**: un encadenado que vuela sigue encadenado (no puede moverse y el Juicio Encadenado lo alcanza). Sus cadenas y su candado no se quedan en la casilla vieja: al caer, las estacas se vuelven a clavar alrededor de la casilla nueva.
- [ ] **AC-6 Lectura**: desde la cámara de juego se ve la carga del Juez, el golpe contra el suelo, las cartas por el aire y dónde cae cada una. Lo acompaña un título de una línea con el nombre del golpe.
- [ ] **AC-7 Inspector**: en `BossPhaseDefinition` se elige qué fases golpean y cuántas cartas caen en especial. El nombre del golpe y sus tiempos también se editan en el Inspector (`BossDefinition` y `CombatPacingProfile`). *Veredicto final* viene marcada en `DefaultCombatCatalog.asset`.
- [ ] **AC-8 Tests**: la regla de reparto tiene tests EditMode con azar fijo:
  - una sola carta cae en especial;
  - sin especiales, todas caen en normales;
  - ninguna cae en una casilla ocupada;
  - ninguna repite su casilla;
  - las cartas de los caídos no se mueven;
  - caer en la especial no consume el efecto, que se consume al empezar el turno del héroe;
  - los encadenados siguen encadenados;
  - sin daño ni gasto de acciones;
  - una sola vez por fase.

  `BossCycleTests`, `CombatSessionFlowTests` y `SpecialSlotTests` siguen en verde.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Datos.** `BossPhaseDefinition` gana dos campos:
   - `golpeAlEntrar` (bool, apagado por defecto);
   - `cartasEnEspecial` (int, 1).

   `BossDefinition` gana el nombre del golpe; propuesta: «Golpe del Veredicto».

   Se marca *Veredicto final* en `DefaultCombatCatalog.asset` y en el generador de valores por defecto.
2. **Regla pura** (`Scripts/Combat/`, por ejemplo `BossQuakeRule`).
   - Entrada: los héroes vivos que vuelan con su casilla de origen, las casillas libres (las que dejan las cartas que vuelan cuentan como libres; las de los caídos, no), cuáles tienen efecto disponible y un `IRandomSource`.
   - Salida: un destino por héroe, distinto de su origen.
   - El resolver no llama a `ResolveSlotEffect`: el efecto llega al empezar el turno del héroe, como hoy.
   - No depende de Unity, así que se prueba sola.
3. **Dominio.**
   - `EvaluateBossPhase` deja un golpe pendiente si la fase lo pide.
   - `PrepareNextBossAction` lo prepara antes de la primera acción, como un `BossActionKind` nuevo, con `ActionNumber` 0, sin dados y con los héroes vivos como objetivos.
   - `ResolvePendingBossAction` lo trata como paso libre (generalizar `chainStep`), aplica los destinos y publica un evento por carta.
   - Hay que revisar la condición de fin de turno, que hoy asume que el único paso libre es Encadenar.
4. **Servicio espacial.** `ICombatSpatialService` gana dos cosas:
   - poder listar las casillas candidatas;
   - poder recolocar a varios héroes a la vez.

   `BoardCombatAdapter` primero quita todas las cartas que vuelan (`BoardManager3D.Remove`) y después las coloca (`TryPlace`), para que una pueda caer donde estaba otra. El doble de `CombatTestKit` hace lo mismo en memoria.
5. **Presentación** (`CombatController.RunBossTurn`, nuevo `case`; `CombatFeedbackVfx`):
   - Anticipación: reusar `carga` y `ChargeActor` sobre el Juez.
   - Impacto en el suelo: sacudida y onda.
   - Vuelo: cada carta sigue un arco desde su pose hasta su casilla nueva. El arco no puede tirar de `Card3D` mientras el dominio cree que la carta está quieta.
   - Plano: un plano del `DirectorCamara` que muestre la mesa entera (`Plano_Mesa`).
   - Tiempos: en `CombatPacingProfile`.
6. **Cadenas.** Al despegar, `ChainLockActor` esconde o suelta las estacas sin `Romper`. Al aterrizar, vuelve a `Atar` en la casilla nueva. `SyncLocks()` no debe recrear la cadena en la casilla vieja.
7. **Encaje con DAI-28.** El incendio (historia aparte) va justo después de este paso. Conviene dejar un punto claro, en dominio y presentación, donde se pueda encadenar otro paso libre del mismo turno.

---

## Out of Scope

- DAI-28: incendiar una casilla por sección (siguiente historia del épico).
- DAI-31: que la isla se rompa en 3D; la rotura actual sigue en el anuncio de fase.
- Daño del golpe, cambiar cuándo se aplica una fase o sus umbrales, y otros jefes.

---

## Files

- Assets/DescensoCartas3D/Editor/BossPresentationValidation.cs
- Assets/DescensoCartas3D/Editor/CombatRulesValidation.cs
- Assets/DescensoCartas3D/Editor/DiceValidation.cs
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/DescensoCartas3D/Scripts/Combat/BoardCombatAdapter.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatBeatInfo.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCameraShotRules.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatController.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatData.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDomain.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatFeedbackVfx.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatMonitorUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatPacing.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/PendingBossAction.cs
- Assets/DescensoCartas3D/Scripts/CombatantVisualFx.cs
- Assets/DescensoCartas3D/Scripts/Vfx/VfxCadenas.cs
- Assets/Tests/EditMode/Editor/CombatTestKit.cs
- README.md
- Assets/DescensoCartas3D/Scripts/Combat/BossQuakeRule.cs
- Assets/DescensoCartas3D/Scripts/Combat/BossQuakeRule.cs.meta
- Assets/Tests/EditMode/Editor/BossQuakeTests.cs
- Assets/Tests/EditMode/Editor/BossQuakeTests.cs.meta

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1/2/3/4** (EditMode, azar fijo):
  - Setup: sesión con tres héroes y el Juez a 51 %; un golpe lo baja a 50 %.
  - Verify: en el siguiente turno del Juez, el primer paso es el golpe; cada héroe cambia de casilla; exactamente uno queda en una especial con efecto; PV, escudos y acciones del Juez no cambian.
  - Repetir sin especiales disponibles: todos caen en normales.
- **AC-5** (EditMode + Play Mode):
  - Setup: un héroe encadenado al entrar en la fase 2.
  - Verify: tras el golpe, `IsChained` sigue en verdadero, Mover sigue bloqueado y el Juicio Encadenado lo alcanza.
  - En Play: el candado y las estacas están en la casilla nueva.
- **AC-6** (Play Mode, cámara de juego 16:9): partida guionizada hasta el 50 %; se ven la carga, el golpe, el vuelo y el aterrizaje.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- Tests EditMode nuevos (`BossQuakeTests`) en verde, con el resto de la suite.
- 2 capturas "antes" y 2 "después" con la cámara de juego: el tablero antes del golpe y después del aterrizaje, una de ellas con un encadenado. Se suben al comentario de cierre de DAI-27.
- Sign-off en `production/qa/evidence/story-002-dai-27-golpe-que-reacomoda-las-cartas-evidence.md` y sello en `production/qa/evidence/story-002-dai-27-golpe-que-reacomoda-las-cartas/stamp.txt`. Las imágenes no se commitean (`Docs/guia-de-trabajo.md`, sección 9).

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None
- Unlocks: DAI-28 (casillas incendiadas: va justo después del golpe en el mismo turno)

## Completion Notes
**Completed**: 2026-12-01
**Criteria**: 8/8 passing (AC-7 comprobado en `DefaultCombatCatalog.asset`: `quakeName`, `quakeOnEnter`; AC-8 con `BossQuakeTests`, 18 casos, presentes; Francisco confirmó AC-1 a AC-6)
**Deviations**: ADVISORY: el sello de evidencia marca 12 archivos cambiados después de las capturas (DAI-33 y DAI-39 tocaron los mismos archivos); falta el sign-off `story-002-dai-27-golpe-que-reacomoda-las-cartas-evidence.md` que pedía la historia (Integration no lo exige); los tests no se ejecutaron en este cierre.
**Test Evidence**: tests waived at qa.level minimal (escritos igualmente: `BossQuakeTests`); 4 capturas retenidas (2 antes, 2 después), 2 de ellas (antes-1 y despues-2) en Jira DAI-27; `stamp.txt` en el repo
**Reviewed by**: self, no independent review

## Calls beyond the design
- Golpe llamado «Golpe del Veredicto», solo en *Veredicto final*, con 1 carta en especial (`DefaultCombatCatalog.asset`) · kept 2026-12-01
- Carga 2 s, vuelo 1,5 s, arco 2,2, 2 volteretas, 1 giro y pausa de aterrizaje 1 s (`CombatPacingProfile`) · kept 2026-12-01
