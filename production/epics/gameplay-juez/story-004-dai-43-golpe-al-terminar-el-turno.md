# Story 004: DAI-43 — El golpe al suelo llega al terminar el turno del héroe que cambió la fase, y las cartas caen solo en casillas normales

> **Epic**: Gameplay: carta del Juez (DAI-22)
> **Jira**: DAI-43 — https://blackdoorstudios.atlassian.net/browse/DAI-43 (Tarea)
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md` (Features: «Combate de jefe por turnos… (El Juez)»). Origen: pedido de Francisco del 2026-12-01, a mitad de DAI-31. Cambia dos decisiones de DAI-27 (`story-002-dai-27-golpe-que-reacomoda-las-cartas.md`).
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW (solo C# de juego; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: la regla vive en el dominio (`CombatSession`, `BossQuakeRule`) y se prueba en EditMode; qué fase golpea y cuántas cartas pueden caer en especial siguen en el Inspector (`BossPhaseDefinition`)
- Forbidden: elegir destinos en la vista; gastar acciones del Juez o adelantar su turno; que una carta caiga en una casilla especial cuando la fase no lo permite
- Guardrail: `BossCycleTests`, `CombatSessionFlowTests`, `SpecialSlotTests` y `RewardMilestoneTests` siguen en verde; la presentación del golpe (`RunBossTurn`, `Quake`, `QuakeFlight`) no cambia

### Lo que pide Francisco (2026-12-01)

«Que la recolocación ya no la hagas al terminar el turno de todos: en cuanto entre a esta nueva fase, que al terminar el turno de la carta ejecute el golpe en el piso para reacomodar. Aparte de reacomodar, quiero que las cartas caigan siempre en posiciones no especiales. Ahora mismo siempre una cae en casilla especial, pero ya no.»

Decisiones del mismo día:
- **Registro**: ticket nuevo (DAI-43) en el épico del Juez, no dentro de DAI-31.
- **Orden**: se hace antes de seguir con DAI-31.

### Lo que pide Francisco después (2026-12-01): las placas

«Aprovecha para corregir ciertas cosas de la UI. Cuando se usa la carta que resta al dado del jefe, si el jefe tiene poca vida, ese mensaje de −4 o −5 o lo que sea hace que no se pueda ver. Otra cosa: en la imagen que puse, eso de los modificadores no se ve bien, están encimados.» (La imagen: la placa del Gólem con recarga, 300/260 y escudo 100, y una marca de «50%» medio tapada por la carta.)

Reproducido en el espejo (`CapturaPlacas`, solo del espejo):
- **Juez**: la fila de marcas (el «−4» del veneno) estaba dentro de la placa, sobre el extremo izquierdo de la barra. Con 40/1000 tapaba todo el relleno que queda; con 500/1000, la primera cifra del número.
- **Héroe**: el número de vida tiene *Best Fit*, pero con desborde horizontal no se encoge. Con las cifras ×10 («300/260») y los dos chips visibles, se metía debajo de ellos. Las marcas cuelgan bajo la placa, sobre la carta, y el marco de la carta las tapaba en parte.

Decisiones del mismo día: aplicar el arreglo tal como se probó, con la marca del Juez debajo de su placa (a la izquierda la tapaba el pie del brasero), y registrarlo dentro de DAI-43.

### Estado actual (DAI-27)

- `EvaluateBossPhase` deja el golpe pendiente al cruzar el umbral, casi siempre durante el ataque de un héroe.
- `PrepareNextBossAction` lo convierte en el primer paso libre del **siguiente turno del Juez**: cuando ya jugaron todos los héroes de la ronda.
- `BossQuakeRule.TryPlan` pone **exactamente** `cardsOnSpecial` cartas (1 en *Veredicto final*) en casillas con efecto. Si el reparto no sale, cae en cualquier casilla libre, especiales incluidas.

---

## Acceptance Criteria

*Del pedido de Francisco del 2026-12-01:*

- [x] **AC-1 Momento**: el golpe llega cuando termina el turno del héroe cuyo ataque metió al Juez en una fase que golpea:
  - después de que ese héroe se mueva, use objetos y elija la recompensa que haya abierto ese golpe;
  - antes del turno siguiente, sin cambiar la ronda ni el orden.

  Si ese héroe era el último de la ronda, el golpe va justo antes del turno del Juez, y ese turno se juega entero y sin otro golpe. Pasa una sola vez por fase, aunque un golpe cruce dos umbrales, y no pasa si el combate ya terminó.
- [x] **AC-2 Casillas normales**: todas las cartas de héroes vivos caen en casillas libres sin efecto disponible. Ninguna cae en una casilla especial. Si no hay casillas normales para todas (cada una distinta de la suya), no hay golpe y el turno siguiente empieza enseguida.
- [x] **AC-3 Sin coste**: el golpe sigue sin hacer daño ni tocar escudos o PV. No gasta acciones del Juez ni el movimiento de ningún héroe. No adelanta su ciclo de cadenas y Juicio Encadenado. Los encadenados vuelan y siguen encadenados, y los caídos no se mueven.
- [x] **AC-4 Lectura**: en la mesa se ve igual que en DAI-27: carga, golpe, vuelo y aterrizaje. El turno siguiente empieza cuando las cartas ya cayeron.
- [x] **AC-5 Datos**: `BossPhaseDefinition.cardsOnSpecial` queda en 0 por defecto, en *Veredicto final* (`DefaultCombatCatalog.asset`) y en el generador de valores por defecto (`CombatCatalog`). El campo sigue en el Inspector: con un valor mayor que 0, como mucho esa cantidad de cartas cae en especial.
- [x] **AC-6 Tests**: `BossQuakeTests` cubre en EditMode:
  - el golpe al terminar el turno del héroe, antes del turno siguiente;
  - el golpe del último héroe de la ronda, seguido del turno entero del Juez;
  - la recompensa antes del golpe;
  - nadie cae en especial;
  - sin casillas normales, no hay golpe;
  - una sola vez por fase, y nunca tras la victoria.
- [x] **AC-7 Placa del Juez**: la marca del veneno («−4», «−5»…) queda debajo de su placa, sobre el borde de su carta. No tapa la barra (con poca vida se ve el relleno que le queda) ni el número, y nada la tapa.
- [x] **AC-8 Placa del héroe**:
  - con los chips de recarga y escudo visibles y cifras ×10 («300/260», escudo 100), el número de vida y las cifras de los chips caben sin encimarse;
  - las marcas (Furia «+50%», Guardia «−50%», bonos, Fragmento de luz) se leen enteras, sin que la carta las tape.

  Todo son valores de los prefabs, editables en el Inspector.

---

## Implementation Notes

1. **Sesión.**
   - `FinishHeroTurn`: si hay un golpe pendiente y el combate sigue, lo planea (`TryPrepareQuake`, con las casillas ya después del movimiento del héroe). Si sale, abre el golpe intercalado (`BeginQuakeInterrupt`): fase `BossTurn`, sin héroe actual y sin tocar el presupuesto ni el ciclo del Juez.
   - `CombatController.RunBossTurn` lo presenta como cualquier paso del Juez.
   - El siguiente `PrepareNextBossAction` reanuda la ronda (`AdvanceToNextHero`). Si no quedan héroes, empieza el turno del Juez en esa misma llamada y prepara su primera acción. No hay `PhaseChanged`, porque la fase sigue en `BossTurn`.
   - `ResolvePendingBossAction` no cierra el turno del Juez mientras dura el golpe intercalado.
2. **Regla.** `BossQuakeRule.TryPlan` ya no tiene la salida de «cualquier casilla libre». Como mucho `cardsOnSpecial` cartas caen en especial. Si ni con 0 sale, no hay plan y el golpe se omite.
3. **Datos.** `cardsOnSpecial` = 0 en `CombatData.cs` (campo y constructor), `CombatCatalog.CreateRuntimeDefaults` y `DefaultCombatCatalog.asset`.
4. **Sin cambios en la vista del golpe**: el beat del golpe, el vuelo y las cadenas siguen como en DAI-27. Durante el golpe, la franja de fase dice «TURNO DEL JEFE», porque la fase es `BossTurn`.
5. **Placas** (solo valores de prefab):
   - `PlacaEstadoHeroe.prefab`: el texto `Health` pasa a ajuste de línea, así su *Best Fit* (30–43) lo encoge al hueco que dejan los chips. Los textos de `ShieldChip` y `CooldownChip` ganan *Best Fit* 28–46 con ajuste de línea. `Marcas` pasa a z −60.
   - `PlacaEstadoJefe.prefab`: `Marcas` sale de la barra y queda bajo la placa, como en los héroes (anclas abajo al centro, 420 × 72, y −6), en z −60.
   - `UIReadabilityInstaller` crea las filas nuevas con esos valores. Las existentes no las toca.

---

## Out of Scope

- DAI-31 (la isla rota) y DAI-28 (casillas incendiadas, que irá justo después del golpe).
- Cambiar la presentación del golpe, sus tiempos o su nombre.
- Un texto propio en la franja de fase durante el golpe.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/BossQuakeRule.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatData.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/Tests/EditMode/Editor/BossQuakeTests.cs
- Assets/DescensoCartas3D/Resources/UI/PlacaEstadoHeroe.prefab
- Assets/DescensoCartas3D/Resources/UI/PlacaEstadoJefe.prefab
- Assets/DescensoCartas3D/Editor/UIReadabilityInstaller.cs
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1/2/3** (EditMode, azar máximo, `BossQuakeTests`):
  - Setup: tres héroes; el más rápido cruza el umbral en su ataque.
  - Verify: al terminar su turno, el golpe; después, el turno del héroe siguiente en la misma ronda; nadie en especial.
  - Repetir con el último héroe de la ronda y con la recompensa del 80 % en el mismo golpe.
- **AC-4** (Play Mode, `MesaAuto`):
  - Setup: partida hasta el 50 %.
  - Verify: el golpe llega al terminar el turno del héroe que cruzó el umbral; las cartas caen en casillas sin efecto; el turno siguiente empieza después del aterrizaje.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- `BossQuakeTests` en verde, con el resto de la suite.
- La comprobación en Play de AC-4: el golpe tras el turno del héroe que cruzó el umbral y el turno siguiente después del aterrizaje.
- Placas (AC-7, AC-8), con la cámara de juego:
  - «antes»: la marca del Juez sobre su barra y la placa del Gólem encimada;
  - «después»: las mismas placas arregladas.
- Al comentario de cierre de DAI-43 suben como máximo 2 capturas «antes» y 2 «después». Las imágenes no se commitean (ver `Docs/guia-de-trabajo.md`, sección «Evidencia visual y Jira»).

**Status**: [x] Created

---

## Dependencies

- Depends on: DAI-27 (Complete)
- Unlocks: DAI-28 (va justo después del golpe, en el mismo paso intercalado o en el turno del Juez)

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 8/8 passing (AC-4 confirmed by Francisco in the editor)
**Deviations**: None. Out of scope for awareness: uncommitted files of DAI-46 (chains) and the suite fixes
**Test Evidence**: `BossQuakeTests` (EditMode 346/346); capturas de las placas (AC-7, AC-8) en el comentario de cierre de DAI-43 (https://blackdoorstudios.atlassian.net/browse/DAI-43?focusedCommentId=10098); sin sello: no se puede decir si son anteriores al código
**Reviewed by**: self, no independent review

## Calls beyond the design
- Vida del héroe con Best Fit 30–43 y ajuste de línea; textos de chips con Best Fit 28–46 (`PlacaEstadoHeroe.prefab`) · kept 2026-12-02
- Marca del Juez bajo su placa, 420 × 72, −6, z −60 (`PlacaEstadoJefe.prefab`) · kept 2026-12-02
