# Story 006: DAI-28 — Al 30 % de vida, el Juez reacomoda las cartas otra vez y rompe dos casillas de cada sección

> **Epic**: Gameplay: carta del Juez (DAI-22)
> **Jira**: DAI-28 — https://blackdoorstudios.atlassian.net/browse/DAI-28 (Tarea)
> **Status**: In Progress
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-03

## Context

**GDD**: `design/game-brief.md` (Features: «Combate de jefe por turnos… (El Juez)»). Origen: ticket DAI-28 (feedback de playtest del 2026-11-28), rediseñado por Francisco el 2026-12-02. El texto del ticket en Jira todavía describe el diseño viejo (al 50 %, una casilla por sección): manda esta historia.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW (solo C# de juego, prefabs y mallas; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: la regla vive en el dominio (`CombatSession` y una regla pura con `IRandomSource`) y se prueba en EditMode; los valores y todo lo visual se editan en el Inspector (catálogo, prefabs, materiales)
- Forbidden: elegir casillas en la vista; textos para el jugador en código; desvanecer un efecto por transparencia; texturas o grietas dibujadas en la casilla; mover una casilla en X o Z (el shader toma el tono de su posición en el mundo)
- Guardrail: `BossCycleTests`, `BossQuakeTests`, `CombatSessionFlowTests`, `SpecialSlotTests` y `RewardMilestoneTests` siguen en verde; un jefe sin eventos por vida juega como antes

### Lo que pide Francisco (2026-12-02)

«Como quiero que sea es que cuando el jefe entre a menos o igual del 30% de vida, independientemente de si es su turno del jefe o no, algo parecido a cuando entra a su segunda fase que se espera al turno actual del player y luego entra ahi, quiero que haga otro golpe de reacomodo, es decir que las cartas salgan volando de nuevo y luego incendie 2 casillas en cada grid, si tiene disponible casilla especial que queme máximo dicha casilla especial osea maximo una casilla especial inhabilitada.

Lo que quiero que pase es reacomodo, se incendian las casillas (no incendies casillas donde ya este el jugador), luego de dos segundos del vfx del fuego ahi en la casilla se deshaga el fuego ya hora la casilla aparezca rota y ya no parpadee ni nada, os4ea como si fuera parte del escenario, que aparezca agrietada o rota.»

Sus respuestas del mismo día:
1. **Duración**: la casilla queda bloqueada hasta el final del combate.
2. **Especial que arde**: pierde su efecto para siempre.
3. **El 30 % no es una fase**: solo golpe y fuego. Sin anuncio de fase, con los mismos dados y cadenas, y sin rellenar casillas especiales.
4. **Reparto**: las 2 casillas de cada sección salen al azar entre las libres, con 1 especial como máximo (puede no arder ninguna). **Corregido por Francisco tras jugarlo, el mismo día**: «siempre debe quemar una casilla especial en cada grid»; solo no aplica cuando la sección ya no tiene casillas especiales.
5. **Tooltip**: sí, como el de las casillas especiales, editable en el prefab.

Francisco aprobó el borrador y pidió empezar el desarrollo el mismo día. La marca roja del 30 % en la barra del Juez quedó fuera.

### Cambios de Francisco el mismo día, tras jugarlo con fuego

1. **Un mazo de juez en lugar del fuego.** «Quiero intentar algo nuevo, en lugar de que sea con fuego, que salga un martillo de juez pegando a las casillas y rompiendolaz, es más accurate a quee s un juez. Recuerda que en el momento de hacer el impacto hacer un screenshake y que la idea es que sea un martillo de juez como los jueces reales que golpean su martillo.»
   - La animación: «aparece el mazo en el centro, se inclina hacia arriba y luego espera medio segundo y cae de golpe y más rapido a la casilla, un mazo por cada casilla es decir van a aparecer varios mazos porque cada uno rompe una casilla».
   - Título: «EL JUEZ DICTA SENTENCIA». Casilla rota: versión B (centro hundido); las otras dos se borraron.
   - Los textos de arriba que hablan de fuego son el pedido original. Las reglas de qué casillas se rompen no cambian.
2. **El multiplicador del Juez.** «Quiero que ahora cuando entre a segunda fase el jefe, su multiplicador pase a ser 20% siempre y para la ultima fase sea del 25%». Confirmó que es **+20 %** desde la fase 2 (×12) y **+25 %** desde este evento (×12,5), en todas sus tiradas.
3. **El mazo es definitivo (2026-12-03).** «el mazo queda definitivo». El código todavía decía `Burn…`, de cuando era fuego. Francisco aprobó renombrarlo a `Gavel…` antes de cerrar, también en los campos del catálogo que se ven en el Inspector. No cambia nada al jugar.

### Estado actual

- Al entrar en *Veredicto final* (50 %), el golpe al suelo y las cadenas llegan al terminar el turno del héroe que cruzó el umbral, en un paso intercalado (DAI-27, DAI-43, DAI-45). `CombatSession.TryPreparePhaseEntryStep` los prepara en orden.
- Nada puede inutilizar una casilla. `BoardSlot.CanAccept` es el punto único por el que pasan los destinos (resaltado, soltar una carta, `TryPlace`).
- `BoardCombatAdapter` reparte los efectos por sección (`FillGridEffects`), describe el tablero al dominio (`FillQuakeSlots`) y guarda los efectos activos (`_activeEffects`).
- Reiniciar el combate recarga la escena, así que el estado de las casillas vuelve al inicial.

---

## Acceptance Criteria

*Del pedido de Francisco del 2026-12-02 y sus respuestas:*

- [ ] **AC-1 Momento**: cuando el Juez queda en 30 % de vida o menos, el evento llega al terminar el turno del héroe que lo provocó (movimiento, objetos y recompensa incluidos) y antes del turno siguiente.
  - Si ese héroe era el último de la ronda, va antes del turno del Juez.
  - Si el Juez bajara del 30 % en su propio turno, va antes de su siguiente acción.
  - Pasa una vez por combate y nunca tras la victoria o la derrota.
  - No gasta acciones, no tira dados y no hace daño.
- [ ] **AC-2 Reacomodo**: el mismo golpe al suelo de la fase 2, con las reglas de DAI-27 y DAI-43. Todas las cartas de héroes vivos caen al azar en otra casilla normal.
- [ ] **AC-3 Qué se rompe**: justo después se rompen 2 casillas al azar de cada sección.
  - Nunca una con carta, sea de un héroe vivo o caído.
  - Siempre 1 especial por sección, ni más ni menos; la otra es normal. Si la sección no tiene especiales libres, las 2 son normales.
  - Si una sección tiene menos de 2 candidatas, se rompen las que haya.
  - Siempre quedan libres al menos tantas casillas como héroes vivos.
- [ ] **AC-4 Bloqueo hasta el final**: una casilla rota no se ofrece como destino, rechaza la carta que se suelte, no recibe cartas del golpe y no vuelve a tener efecto. La especial que se rompe pierde su efecto sin que nadie lo reciba. Al reiniciar, el tablero vuelve entero.
- [ ] **AC-5 Mazos**: un mazo de tribunal por casilla, como los de los jueces reales.
  - Aparece en el centro de la casilla, se inclina hacia arriba, espera medio segundo y cae de golpe, más rápido de lo que subió.
  - La casilla se rompe y la cámara se sacude en el instante de cada impacto.
- [ ] **AC-6 Casilla rota**: con el golpe queda agrietada y hundida por el centro en 3D, con tono sólido del escenario y quieta: sin parpadeo, halo ni resalte. Se distingue de una sana desde la cámara de juego a 1920×1080.
- [ ] **AC-7 Lectura**: golpe, vuelo, título y mazos, una cosa cada vez y con la mesa entera en cuadro. Los mazos llevan su línea de título («EL JUEZ DICTA SENTENCIA»), que se va antes del primero. El cartel de ronda se desvanece mientras hay mazos: tapaba los de la fila de atrás.
- [ ] **AC-8 Tooltip**: al pasar el puntero, «Casilla rota» / «Nadie puede colocarse ni moverse aquí». Los dos textos se editan en `TooltipCasilla.prefab`.
- [ ] **AC-9 Inspector**: se editan el umbral, si hay golpe, las casillas por sección, cuántas especiales, lo que dicta el Juez y el porcentaje de sus tiradas (catálogo); los tiempos (`CombatPacingProfile`); el mazo, su golpe y la casilla rota (prefabs).
- [ ] **AC-10 Tests**: EditMode con azar fijo para AC-1 a AC-5, AC-9 y AC-12. Los tests del *Guardrail* siguen en verde.
- [ ] **AC-11 Evidencia**: 2 capturas de antes y 2 de después con la cámara de juego, para el comentario de cierre de DAI-28.
- [ ] **AC-12 Multiplicador del Juez**: todas sus tiradas valen un 20 % más desde que entra en la fase 2 (×12) y un 25 % más desde este evento (×12,5, que sustituye al 20 %).
  - Nunca baja, no toca las tiradas de los héroes y Guardia sigue quitando la mitad del golpe.
  - Se lee en la bandeja de dados («×12 = 96»), en el borde inferior de la carta del Juez («+20%», «+25%») y en el registro.

---

## Implementation Notes

1. **Datos.** `BossDefinition` gana una lista de eventos por vida (`BossLifeEventDefinition`), aparte de las fases: umbral, golpe al suelo, cartas en especial, casillas que se rompen por sección, cuántas especiales, lo que dicta el Juez y el porcentaje de sus tiradas. La fase (`BossPhaseDefinition`) gana también el suyo. El Juez lleva uno al 30 % en `DefaultCombatCatalog.asset` y en `CombatCatalog.CreateDefaultBoss`.
2. **Regla pura** (`BossGavelRule`). Recibe las casillas con su sección, los máximos, cuántas deben quedar libres y un `IRandomSource`; devuelve las que se rompen. `QuakeSlot` gana la sección.
3. **Sesión.** Cada evento se marca como pendiente donde hoy se evalúa la fase.
   - Orden en `TryPreparePhaseEntryStep`: golpe, mazos, cadenas. Si un turno cruza el 50 % y el 30 %, hay un solo golpe.
   - Los mazos se planean al prepararlos, con las cartas ya en su casilla nueva, en un paso libre (`BossActionKind.Gavel`, `ActionNumber` 0).
   - Si el golpe no tiene dónde caer, los mazos llegan igual.
   - El porcentaje va en el estado del Juez y `CreateBossAttackRoll` se lo pone a cada tirada; se aplica al final (`DiceRoll.MultiplierPercent`).
4. **Tablero.** `ICombatSpatialService` gana el método que rompe casillas. `BoardSlot` guarda el estado y `CanAccept` lo rechaza. `FillQuakeSlots` las da por bloqueadas y `FillGridEffects` las salta.
5. **Presentación.** Un beat nuevo con su título, plano de mesa entera y un mazo por casilla (`MartilloJuez`, que no tiene reloj propio: el beat le pide su postura). En el impacto, la casilla cambia a la pieza rota y la cámara se sacude. La regla ya se aplicó; la vista solo lo muestra.
6. **Arte.** La pieza rota es un hijo apagado de `Casilla.prefab`, con malla propia de grietas reales. La raíz tiene escala (3,7; 0,21875; 4,3), que la malla o el hijo deben compensar. Francisco eligió la versión B (centro hundido) entre tres, en capturas de la escena real.

---

## Out of Scope

- La marca roja del 30 % en la barra del Juez.
- El derrumbe de la isla: sigue al 25 % (`vida` en `Isla.prefab`).
- Cambiar el golpe, las cadenas o la fase del 50 %.
- El texto del ticket DAI-28 en Jira.

---

## Files

Los tocados de verdad (cada archivo nuevo de `Assets/` va con su `.meta`).

- Assets/DescensoCartas3D/Scripts/Combat/BossGavelRule.cs (nuevo; hasta el 2026-12-03, `BossBurnRule.cs`)
- Assets/DescensoCartas3D/Scripts/Vfx/MartilloJuez.cs (nuevo)
- Assets/DescensoCartas3D/Editor/CasillaRotaBuilder.cs (nuevo)
- Assets/DescensoCartas3D/Editor/VfxVolumenMartillo.cs (nuevo)
- Assets/DescensoCartas3D/Models/Generated/Entorno/Casilla_Rota.asset (nuevo)
- Assets/DescensoCartas3D/Materials/Entorno/M_Casilla_Rota.mat (nuevo)
- Assets/DescensoCartas3D/Models/Generated/Vfx/Vfx_Martillo_Madera.asset, Vfx_Martillo_Oro.asset y Vfx_Martillo_Sombra.asset (nuevos)
- Assets/DescensoCartas3D/Materials/EfectosVolumen/MV_Martillo_Madera.mat, MV_Martillo_Oro.mat y MV_Martillo_Sombra.mat (nuevos)
- Assets/DescensoCartas3D/Prefabs/Vfx/Volumen/Vol_Juez_Martillo.prefab y Vol_Juez_Martillazo.prefab (nuevos)
- Assets/Tests/EditMode/Editor/BossGavelTests.cs (nuevo; hasta el 2026-12-03, `BossBurnTests.cs`)
- Assets/Tests/EditMode/Editor/BossMultiplierTests.cs (nuevo)
- Assets/Tests/EditMode/Editor/MartilloJuezTests.cs (nuevo)
- Assets/DescensoCartas3D/Scripts/BoardSlot.cs
- Assets/DescensoCartas3D/Scripts/Combat/BoardCombatAdapter.cs
- Assets/DescensoCartas3D/Scripts/Combat/BossQuakeRule.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatBeatInfo.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCameraShotRules.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatController.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatData.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDiceStageUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDomain.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatFeedbackVfx.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatMonitorUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatPacing.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/PendingBossAction.cs
- Assets/DescensoCartas3D/Scripts/Combat/SpecialSlotTooltipUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/Vistas/SpecialSlotTooltipView.cs
- Assets/DescensoCartas3D/Scripts/Vfx/VfxCatalogo.cs
- Assets/DescensoCartas3D/Resources/Vfx/CatalogoVfx.asset
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/DescensoCartas3D/Resources/UI/TooltipCasilla.prefab
- Assets/DescensoCartas3D/Prefabs/Casilla.prefab
- Assets/DescensoCartas3D/Editor/BossPresentationValidation.cs
- Assets/DescensoCartas3D/Editor/CombatRulesValidation.cs
- Assets/DescensoCartas3D/Editor/DiceValidation.cs
- Assets/DescensoCartas3D/Editor/VfxBanco.cs
- Assets/DescensoCartas3D/Editor/VfxPartida.cs
- Assets/DescensoCartas3D/Editor/VfxVolumenEfectos.cs
- Assets/Tests/EditMode/Editor/CombatCameraShotRulesTests.cs
- Assets/Tests/EditMode/Editor/CombatTestKit.cs
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1 a AC-4** (EditMode, `BossGavelTests`, azar fijo y tablero en memoria):
  - Setup: el Juez por encima del 30 %; un golpe lo deja en el 30 % exacto o menos.
  - Verify: al terminar el turno llegan el golpe y los mazos, en ese orden, y la ronda sigue con el héroe que venía. 2 casillas rotas por sección, ninguna con carta, 1 de ellas especial si la sección tiene alguna libre. PV, escudos y acciones del Juez no cambian.
  - Repetir: último héroe de la ronda; un turno que cruza el 50 % y el 30 %; golpe sin dónde caer; sección con una sola candidata; golpe que mata al Juez (no hay evento); segundo golpe bajo el 30 % (no se repite).
- **AC-5** (EditMode, `MartilloJuezTests`, con el prefab y los tiempos del juego): medio segundo arriba, cae más rápido de lo que sube, llega plano justo en el impacto, nada se mete en la losa, hacia dónde va el mango y en qué orden caen.
- **AC-12** (EditMode, `BossMultiplierTests`): cuánto vale la tirada en cada tramo de vida, los dos umbrales en un golpe, Guardia, la reacción, la bandeja, el registro y el catálogo.
- **AC-5 a AC-8** (Play, `MesaAuto`, 16:9):
  - Setup: partida hasta dejar al Juez en 30 % o menos.
  - Verify: golpe, vuelo, título, un mazo por casilla con su sacudida y casilla rota quieta; el tooltip sale sobre ella; mover un héroe no la ofrece.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- `BossGavelTests`, `MartilloJuezTests` y `BossMultiplierTests` en verde, con el resto de la suite EditMode.
- 2 capturas "antes" y 2 "después" con la cámara de juego. Se suben al comentario de cierre de DAI-28; las imágenes no se commitean (`Docs/guia-de-trabajo.md`, sección 9).
- Sign-off en `production/qa/evidence/story-006-dai-28-casillas-rotas-al-30-evidence.md` y sello en `production/qa/evidence/story-006-dai-28-casillas-rotas-al-30/stamp.txt`.

**Status**: [x] Created 2026-12-03 (530 de 530 tests; falta el visto bueno de Francisco)

---

## Dependencies

- Depends on: DAI-27, DAI-43 y DAI-45 (Complete)
- Unlocks: None
