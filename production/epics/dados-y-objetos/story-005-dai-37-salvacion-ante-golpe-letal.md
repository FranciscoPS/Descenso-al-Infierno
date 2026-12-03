# Story 005: DAI-37 — Reacción al golpe del Juez: cámara lenta y pausa cuando un objeto de la mano puede ayudar

> **Epic**: Dados, multiplicadores y objetos (DAI-32)
> **Jira**: DAI-37 — https://blackdoorstudios.atlassian.net/browse/DAI-37 (Tarea)
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-03

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Resolución de tiradas / Puerta de Baldur* (sección «Reacción al golpe del Juez») y *Cartas de Item*. Origen: feedback de Francisco del 2026-11-30, cambiado el 2026-12-02; ticket DAI-37.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: MEDIUM (un estado nuevo dentro del turno del Juez y una velocidad de presentación que mueve dos relojes; nada post-cutoff)
**Engine Notes**: `Time.timeScale` sobrevive a un cambio de escena, así que hay que restaurarlo a mano. Con `timeScale` en 0 no corre `FixedUpdate`: comprobar si elegir un héroe en el tablero necesita `Physics.SyncTransforms()`.

**Control Manifest Rules (this layer)**:
- Required: el daño que recibe cada héroe y qué objeto mejora el golpe se calculan en el dominio (`CombatSession` y `DamageResolver` en modo previsión), probados en EditMode; la vista solo muestra y devuelve la decisión. Tiempos, colores y textos del aviso se editan en el Inspector (prefab o `CombatPacingProfile`)
- Forbidden: volver a tirar los dados del Juez; aplicar el daño dos veces; gastar un objeto sin un clic del jugador; cambiar de fase durante la pausa (sigue siendo `BossTurn`); dejar `Time.timeScale` distinto de 1 al salir de la pausa
- Guardrail: `BossCycleTests`, `CombatSessionFlowTests`, `CombatItemTargetingTests` y `MenuEscapeKeyTests` siguen en verde, y `BossPresentationValidation` en PASS. `ExecuteNextBossAction` sigue resolviendo sin pausa: la pausa la abre solo el controlador

### Lo que pide Francisco

**2026-11-30** (idea original): «Hacer que el efecto especial de salvar aplique en consecuencia a cuando muere uno. Por ejemplo, las cartas que te salvan y te dejan con uno de vida: que si te pega el jefe y sabemos que va a morir el jugador, se abra la puerta de baldur indicando que puedes utilizar la carta esa que te salvaría. No aplica claramente para todas las cartas, solo para las disponibles, o por ejemplo también las cartas de reducir daño, curarte o algo así, solo en caso de que aplique, insisto. Porque si puedes reducir el daño del jefe cuando te atacó, puedes salvarte teóricamente.»

**2026-12-02** (cambio, es lo que manda): «quiero que en el momento en que de un ataque el jefe, todo se ponga en cámara lenta hasta pausar el juego y en ese momento salga un modal no muy invasivo que muestre algo como . "Item disponible" y las cartas disponibles de items que se puedan usar parpadeen indicando que pueden usarse. En caso de que no simplemente que el botón de Terminar turno se cambie para que diga aceptar y siga el flujo normal retomando desde camara lenta al golpe. Considera todo lo que implica ya que el juego permite usar varios items y demás cosas.»

Decisiones del 2026-12-02:
- **Cuándo se pausa**: solo si un objeto de la mano mejora ese golpe, sea letal o no. Sin objeto útil, el golpe llega como hoy.
- **Usar un objeto**: un clic en la carta que parpadea lo usa al momento, sin ventana de confirmación. *Cambiado el 2026-12-03, abajo.*
- El aviso y la mano sustituyen a la Puerta de Baldur de salvación.

Siguen vigentes del 2026-11-30: Un paso atrás cuenta, se pueden usar varios objetos y el Rebobinador no cuenta.

**2026-12-03** (cambio, es lo que manda): «falta confirmación a la hora de usar objeto para contrarestar al jefe, si hago click al item lo aplica directamente pero debería aparecer la misma vista de siempre en donde dice "Usar Objeto" que es basicamente la misma en otros momentos». Un clic en la carta abre la ventana de siempre. Si el objeto puede ir a dos o más héroes, elegirlo en el tablero es la confirmación, como en el turno de un héroe.

### Estado actual

- `PrepareNextBossAction` reserva el objetivo y la tirada (`PendingBossAction`). `CompletePhysicalBossRoll` guarda las caras sin aplicar daño y `ResolvePendingBossAction` lo aplica al llegar el proyectil. Entre los dos momentos el daño ya se conoce. La acción es idempotente.
- `CombatController.RunBossTurn` encadena dados → proyectil (`CombatFeedbackVfx.Travel`, 0,5 s; 0,7 s el golpe cargado) → impacto. En todo el turno `IsPresentationBusy` es true: la mano está escondida y `UseItem` no hace nada.
- Los objetos solo se usan en el turno de un héroe: `CanUseItem` pide `CurrentHero`, y `ApplyItem` usa su nombre. En el turno del Juez no hay héroe activo.
- Los que no van a un héroe piden confirmación (`CombatItemConfirmationUI`); Fragmento de luz se elige en el tablero (`ItemTargeting`).
- La presentación usa dos relojes. Siguen a `Time.timeScale` el proyectil, las partículas, las cadenas, la isla y los shaders con `_Time`. Van en tiempo real `CombatFeedbackVfx` (títulos y beats), `CombatantVisualFx`, la sacudida y el director de cámara, las placas y toda la interfaz. Nadie toca `timeScale` hoy.
- Cada tipo de objeto se consigue una vez por partida, así que hoy reaccionan como mucho tres: Veneno, Un paso atrás y Fragmento de luz.

---

## Acceptance Criteria

*Del ticket DAI-37 y las decisiones de Francisco del 2026-11-30 y el 2026-12-02:*

- [ ] **AC-1 Cuándo**: con los dados del Juez parados, la pausa entra solo si al menos un objeto de la mano ayuda en ese golpe. Un objeto ayuda si, solo o junto con los otros de la mano, hace que un héroe golpeado pierda menos PV o no caiga, con seguridad.
  - No pausan: Encadenar y el Golpe del Veredicto (sin dados), un golpe que el escudo absorbe entero, un héroe inmune y un golpe que mata aunque se usen todos los objetos.
  - Sin objeto que ayude, el turno sigue como hoy: sin cámara lenta, sin pausa y sin clic.
- [ ] **AC-2 Cámara lenta**: el vuelo se frena hasta quedar quieto en el aire, cerca del héroe, y con él todo lo de la escena: partículas, cadenas, isla, cartas y cámara. La interfaz (mano, aviso, botones, menú de pausa) sigue en tiempo real. Al aceptar, recupera la velocidad y llega el impacto. Los segundos de frenar y de retomar y el punto del vuelo donde se detiene se editan en el Inspector (de partida: 0,8 s, 0,35 s y 80 %).
- [ ] **AC-3 Aviso**: un panel pequeño, sin velo ni [X], que no recibe clics y no tapa a los héroes golpeados ni sus placas a 1600 × 900 ni a 3440 × 1440. Dice «OBJETO DISPONIBLE» y una línea por héroe golpeado: «EL MAGO · 120 de daño · CAE» o «EL MAGO · 120 de daño · QUEDA CON 100 PV». Con el cursor sobre una carta que parpadea, la línea muestra el resultado con ese objeto: «120 → 70 · QUEDA CON 150 PV».
- [ ] **AC-4 Mano**: aparece la mano y solo parpadean las cartas que ayudan, con un parpadeo propio que se edita en `CartaObjeto.prefab`. Las demás quedan grises y no responden. Cuentan:
  - Una pizca de veneno: −5 a esta tirada;
  - Un paso atrás: −10 a esta tirada y, después del impacto, cura al héroe (100 PV del catálogo) si sigue vivo;
  - Fragmento de luz: solo si el golpe haría caer a ese héroe;
  - los de DAI-35 que reaccionan, cuando existan.
- [ ] **AC-5 Usar** (cambiado el 2026-12-03; antes un clic lo usaba al momento): un clic en la carta abre la ventana «¿USAR ESTE OBJETO?» con una línea por héroe golpeado. USAR OBJETO lo gasta una vez; CANCELAR, la [X], un clic afuera o Esc lo devuelven a la mano sin gastarlo y el golpe sigue esperando. El aviso y la placa recalculan. Se pueden usar varios; los que ya no ayudan dejan de parpadear. La pausa no termina sola. Si el objeto va a un héroe y hay uno solo golpeado, va a él; con varios, parpadean en el tablero los que pueden recibirlo y se elige con un clic. Clic derecho, Esc o la misma carta cancelan sin gastar.
- [ ] **AC-6 Aceptar**: el botón TERMINAR TURNO dice ACEPTAR durante la pausa y es lo único que deja pasar el golpe. Parpadea cuando ya no queda objeto que ayude. El daño se aplica una sola vez, con el total corregido. Un clic afuera no hace nada. Esc cancela la elección de héroe o abre el menú de pausa; nunca acepta el golpe.
- [ ] **AC-7 Varios héroes y varias acciones**: en Juicio Encadenado sobre dos héroes hay una sola pausa y una línea por héroe; los objetos que bajan la tirada los ayudan a todos. Cada acción del Juez se evalúa por separado.
- [ ] **AC-8 Sin restos**: al aceptar, desactivar el controlador, reiniciar, ir al menú principal o salir de Play, la velocidad vuelve a ser normal. Si el controlador se desactiva con la pausa abierta, la acción pendiente y los objetos ya usados se conservan. Al reactivarlo se presenta de nuevo el golpe, sin volver a tirar ni aplicar daño dos veces.
- [ ] **AC-9 Partidas guiadas**: `BelmontBatch` y `VfxPartida` aceptan el golpe cuando se abre la pausa y terminan como antes.
- [ ] **AC-10 Tests**: tests EditMode de:
  - pausa o no según mano, daño, escudo, Guardia, protección e inmunidad;
  - cada objeto, solo y combinado con otro;
  - dos héroes golpeados;
  - la previsión no cambia el estado;
  - el objeto se gasta una vez y el daño se aplica una vez;
  - `ExecuteNextBossAction` no pausa.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`). Orden sugerido: reglas con tests, pausa en seco con la mano y ACEPTAR, cámara lenta, aviso y parpadeo, herramientas.

1. **Previsión.** `CombatSession` calcula, por objetivo de la acción pendiente, el daño (con la Guardia del héroe, sin consumirla), el escudo, la protección y la inmunidad, y con cuántos PV queda. No toca el estado.
2. **Estado.** La reacción es un estado dentro de `BossTurn`, no una `CombatPhase` nueva ni `ItemTargeting`: al volver a entrar en `BossTurn`, el controlador reinicia `RunBossTurn` y repite el anuncio del Juez. Quien usa el objeto es el héroe golpeado, porque `CurrentHero` es null.
3. **Objetos.** Cada comportamiento que reacciona dice si ayuda frente a un golpe y qué le hace. Veneno y Un paso atrás modifican la tirada pendiente y no tocan `_nextBossRollModifier`. DAI-35 engancha los suyos aquí.
4. **Velocidad de presentación.** Un solo valor fija `Time.timeScale` y multiplica el reloj de `CombatFeedbackVfx`, `CombatantVisualFx`, `CombatCameraShake` y `CombatCameraDirector`. La interfaz se queda en tiempo real. Si solo se cambia `timeScale`, el beat del vuelo termina y el golpe cae con el proyectil parado en el aire.
5. **Pausa.** `Travel` se detiene en el punto configurado si el controlador lo pide. Durante la pausa `IsPresentationBusy` sigue en true para todo menos la mano.
6. **Títulos.** Durante la pausa el uso de un objeto no encola un beat: el de 1,5 s se metería entre el proyectil y el impacto. Se ve en el aviso, en la placa y en el registro.
7. **Interfaz.** `CombatItemHandUI` (visibilidad, ACEPTAR, héroes que parpadean), `CombatItemCardUI` (parpadeo), `CombatPhaseBannerUI` («Usa un objeto o acepta el golpe.») y `MenuEscapeKey`. El aviso es `Resources/UI/AvisoObjeto.prefab`, creado por un instalador idempotente como `ModalDismissInstaller` y editable después.
8. **Partidas guiadas.** `VfxPartida.TurnoDelJuez` mide su límite con `Time.time`, que no avanza con `timeScale` en 0: sin aceptar el golpe se quedaría en bucle.
9. **README.** Secciones «Objetos y recompensas», «Flujo de fases» y «Ataques del jefe y feedback del tablero».

---

## Out of Scope

- DAI-35: los cinco objetos nuevos que reaccionan (Grillete del Juez, Velo de ceniza, Sangre bendita, Escudo de huesos y Chivo expiatorio). Se enganchan cuando existan.
- El Rebobinador sobre la tirada del Juez: no garantiza mejora.
- Pausar en todos los ataques o cuando ningún objeto ayuda.
- Reequilibrar Un paso atrás: en reacción anula un golpe medio (90) y además cura 100. Se mira en el playtest; sus valores son datos del catálogo.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/BossReaction.cs (nuevo)
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDomain.cs
- Assets/DescensoCartas3D/Scripts/Combat/PendingBossAction.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemBehaviors.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatController.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatPacing.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatFeedbackVfx.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCameraDirector.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCameraShake.cs
- Assets/DescensoCartas3D/Scripts/CombatantVisualFx.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemHandUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemCardUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatPhaseBannerUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemConfirmationUI.cs (2026-12-03)
- Assets/DescensoCartas3D/Scripts/Combat/Vistas/CombatItemConfirmationView.cs (2026-12-03)
- Assets/DescensoCartas3D/Scripts/Combat/CombatReactionNoticeUI.cs (nuevo)
- Assets/DescensoCartas3D/Scripts/Combat/Vistas/CombatReactionNoticeView.cs (nuevo)
- Assets/DescensoCartas3D/Scripts/Menus/MenuEscapeKey.cs
- Assets/DescensoCartas3D/Resources/UI/AvisoObjeto.prefab (nuevo)
- Assets/DescensoCartas3D/Resources/UI/CartaObjeto.prefab
- Assets/DescensoCartas3D/Editor/BelmontBatch.cs
- Assets/DescensoCartas3D/Editor/VfxPartida.cs
- Assets/Tests/EditMode/Editor/CombatTestKit.cs
- Assets/Tests/EditMode/Editor/BossReactionTests.cs (nuevo)
- Assets/Tests/EditMode/Editor/ReactionSlowMotionTests.cs (nuevo)
- Assets/Tests/EditMode/Editor/ReactionNoticeTests.cs (nuevo)
- Assets/Tests/EditMode/Editor/MenuEscapeKeyTests.cs
- README.md

Con cada archivo nuevo va su `.meta`.

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1** (EditMode), golpe de 12 (×10 = 120) sobre el Mago:
  - 90 PV y Fragmento de luz en la mano: pausa.
  - 220 PV y solo Fragmento de luz: no pausa, el golpe no mata.
  - 220 PV y Veneno: pausa.
  - 120 de escudo y Veneno: no pausa, no pierde PV.
  - Mano vacía, o solo Rebobinador: no pausa.
- **AC-4/5** (EditMode), el mismo golpe con 90 PV:
  - Veneno: 120 → 70, queda con 20.
  - Un paso atrás: 120 → 20, queda con 70 y después cura 100.
  - Fragmento de luz: queda con 10 e inmune el resto del turno.
- **AC-1/5** combinados (EditMode), golpe de 23 (230) con 90 PV: Veneno y Un paso atrás juntos lo dejan en 80 y queda con 10; parpadean los dos. Con 24 (240) y 80 PV, ni con los dos se salva: no pausa.
- **AC-7** (EditMode): Juicio Encadenado sobre dos héroes. Veneno baja el golpe de ambos y Fragmento de luz pide elegir.
- **AC-8** (EditMode y Play): desactivar el controlador con la pausa abierta; reiniciar y volver al menú desde la pausa.
- **Play Mode** (cámara de juego): pausa, parpadeo, dos objetos en el mismo golpe, ACEPTAR y el daño final, a 1600 × 900 y a 3440 × 1440.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- Tests EditMode nuevos (`BossReactionTests`) en verde, con el resto de la suite. `BossPresentationValidation` en PASS.
- 2 capturas "antes" (el golpe de hoy, sin pausa) y 2 "después" (la pausa con el aviso y las cartas que parpadean, y el golpe ya corregido). Se suben al comentario de cierre de DAI-37.
- Sign-off en `production/qa/evidence/story-005-dai-37-salvacion-ante-golpe-letal-evidence.md` y sello en `production/qa/evidence/story-005-dai-37-salvacion-ante-golpe-letal/stamp.txt`. Las imágenes no se commitean.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/dados-y-objetos/story-001-dai-33-escala-x10-y-multiplicador.md`, `production/epics/legibilidad-ui/story-001-dai-41-cerrar-ventanas-con-x.md` (la regla de Esc de `MenuEscapeKey`)
- Unlocks: `production/epics/dados-y-objetos/story-003-dai-35-diez-objetos-nuevos.md` (engancha cinco objetos a la reacción)

---

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 10/10 passing (AC-2, AC-5 y AC-6 confirmados por Francisco jugando, con ratón y teclado reales; el resto con tests EditMode, una partida en Play y capturas)
**Deviations**: `Prefabs/Entorno/Entorno_Abismo.prefab` está fuera de `## Files`: son 136 valores `m_Positions` que Unity reescribe al correr la escena; quedó dentro del commit `037b860` y no es de esta historia. −5 y −10 siguen como constantes del código (ya eran literales). Los textos «SOLO EN TU TURNO» y «NO MEJORA ESTE GOLPE» (`CombatItemHandUI.cs`) y los dos del banner (`CombatPhaseBannerUI.cs`) están en el código porque el proyecto no tiene localización. El código está en el commit `037b860` («feat: pending cards»), que no cita DAI-37. No se hizo `ReaccionInstaller.cs`: los prefabs se editaron a mano.
**Test Evidence**: capturas en el comentario de cierre de DAI-37 (ver `production/qa/evidence/story-005-dai-37-salvacion-ante-golpe-letal-evidence.md`); 443 de 443 tests EditMode, con 92 nuevos (`BossReactionTests`, `ReactionSlowMotionTests`, `ReactionNoticeTests` y 5 de `MenuEscapeKeyTests`)
**Reviewed by**: self, no independent review (el especialista de motor revisó el uso de la API de Unity: 0 roturas y 1 riesgo, corregido; no es la revisión de código del framework)
**Cambio del 2026-12-03 (la ventana de confirmación)**: código, tests y documentación en el commit `3f7fa24`. 530 de 530 tests EditMode, con 11 nuevos y 2 renombrados; los 13 se vieron fallar con la regla anterior o con una regla rota a propósito. En Play, `VfxPartida.GrabarReaccion` con clics en la interfaz y 0 errores de ejecución: con un héroe golpeado, el clic en la carta abre la ventana, Escape y CANCELAR la cierran sin gastar nada y USAR OBJETO baja el golpe de 70 a 20, y al caer el héroe queda con los PV que decía; con dos golpeados, la ventana lleva dos líneas, un clic afuera la cierra y «Un paso atrás» se elige en el tablero, sin ventana. Las capturas del comentario de cierre de DAI-37 son de antes de este cambio.

## Calls beyond the design
- «Ayuda» = el objeto deja con más PV a un héroe al que el golpe le quita vida, solo o junto con otros de la mano; quien no pierde PV no cuenta (`Scripts/Combat/BossReaction.cs`) · kept 2026-12-02
- Un segundo Fragmento de luz pisa la protección del primero, y uno que al final no hace falta se queda como protección del héroe (`Scripts/Combat/CombatSession.cs`) · kept 2026-12-02
- Con una elección de héroe abierta no se puede usar otro objeto (`Scripts/Combat/CombatSession.cs`) · kept 2026-12-02
- Un paso atrás cura al único golpeado, o al que se elija si son varios, después de todo el golpe (`Scripts/Combat/CombatItemBehaviors.cs`) · kept 2026-12-02
- −5 (Veneno) y −10 (Un paso atrás) siguen fijos en el código; el catálogo no tiene esos campos (`Scripts/Combat/CombatItemBehaviors.cs`) · kept 2026-12-02
- El 80 % se mide sobre el recorrido del proyectil; frena y retoma con curva suave (`Scripts/Combat/CombatPacing.cs`, `Scripts/Combat/CombatFeedbackVfx.cs`) · kept 2026-12-02
- El impacto llega con la velocidad aún subiendo, unos 0,2 s después de ACEPTAR (`Scripts/Combat/CombatFeedbackVfx.cs`) · kept 2026-12-02
- Las placas y la viñeta roja siguen en tiempo real; límites del Inspector: parada 0,3–0,95, frenar ≥ 0,1 s, retomar ≥ 0,05 s (`Scripts/Combat/CombatPacing.cs`) · kept 2026-12-02
- Si el vuelo no se pudo parar, la pausa espera igual al jugador (`Scripts/Combat/CombatController.cs`) · kept 2026-12-02
- Parpadeo turquesa a 1,8 por segundo; con el cursor encima la carta queda fija (`Resources/UI/CartaObjeto.prefab`) · kept 2026-12-02
- Pies de carta «SOLO EN TU TURNO» y «NO MEJORA ESTE GOLPE» (`Scripts/Combat/CombatItemHandUI.cs`) · kept 2026-12-02
- El botón dice CANCELAR mientras se elige héroe; el banner dice «Usa un objeto o acepta el golpe.» y «Haz clic en un héroe que parpadea.» (`Scripts/Combat/CombatItemHandUI.cs`, `Scripts/Combat/CombatPhaseBannerUI.cs`) · kept 2026-12-02
- Enter y Espacio no aceptan el golpe: el botón se deselecciona durante la pausa (`Scripts/Combat/CombatItemHandUI.cs`) · kept 2026-12-02
- El aviso va fijo encima del botón, de 440 de ancho, sobre una carta levantada y bajo las ventanas (`Resources/UI/AvisoObjeto.prefab`) · kept 2026-12-02
- Textos del aviso: «SIN MÁS OBJETOS» cuando nada ayuda, « +100» de la cura, «SI LO ELIGES: 10 PV» con varios candidatos y solo «CAE» para quien cae igual; la flecha solo si el daño cambia (`Scripts/Combat/Vistas/CombatReactionNoticeView.cs`) · kept 2026-12-02
- Si falta un texto en el prefab del aviso, el aviso se apaga en lugar de mostrarse a medias (`Scripts/Combat/CombatReactionNoticeUI.cs`) · kept 2026-12-02
- No hay instalador: los prefabs se editaron a mano, y `BelmontBatch` y `VfxPartida` aceptan el golpe al momento sin usar objetos (`Editor/BelmontBatch.cs`, `Editor/VfxPartida.cs`) · kept 2026-12-02
