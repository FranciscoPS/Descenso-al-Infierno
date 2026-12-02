# Story 001: DAI-41 — Cerrar ventanas con clic afuera y con un botón [X]

> **Epic**: Legibilidad de la UI de combate (DAI-20)
> **Jira**: DAI-41 — https://blackdoorstudios.atlassian.net/browse/DAI-41 (Tarea)
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Resolución de tiradas / Puerta de Baldur* (sección «Cerrar la ventana»). Origen: feedback de Francisco del 2026-11-30, ticket DAI-41.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline, uGUI | **Risk**: LOW (componentes uGUI y prefabs existentes; nada post-cutoff)
**Engine Notes**: uGUI (no UI Toolkit) e Input Manager clásico (no Input System), según `CLAUDE.md`.

**Control Manifest Rules (this layer)**:
- Required: un solo componente reutilizable para el cierre ([X], clic afuera, Esc) que cada ventana configura con su acción; la [X] editable en los prefabs de `Resources/UI` y en la escena
- Forbidden: que un clic afuera atraviese al tablero (seleccionar carta o casilla); cerrar una ventana obligatoria (recompensa) con un clic afuera
- Guardrail: `MenuEscapeKeyTests` sigue en verde; el bloqueo de interacción durante la presentación (`IsPresentationBusy`) no cambia

### Lo que pide Francisco (2026-11-30)

«En los modales o puertas de baldur y demás, descripciones y todas las vistas en general, haz que hacer click afuera cierre la opción también y aparte agrega un botón de [x] en la esquina superior derecha que también sirva para eso.»

Decisiones del mismo día:
- **Puerta de Baldur**: cerrarla acepta el resultado tal como está. En la de salvación (DAI-37), el héroe recibe el golpe sin usar objetos.
- **Oferta de recompensa**: no se cierra con clic afuera, para no perder el objeto. Su [X] la esconde para mirar la mesa, y un botón "VER RECOMPENSA" la vuelve a abrir. El combate no sigue hasta elegir.

### Estado actual

- Se cierran con Esc o clic derecho:
  - el menú de acciones (`CombatActionMenuUI`: Esc → `BeginClose`);
  - la mano de objetos y la elección de héroe en el tablero (`CombatItemHandUI`, `TableInteractionController.Canceled`);
  - la pausa y Opciones (`MenuEscapeKey`, `MenuScreen`, `OptionsPanel`).
- Ninguna ventana tiene [X], ni se cierra con clic afuera.
- Ventanas y prefabs:
  - Puerta de Baldur (`CombatRollUI`, objeto de escena `CombatUI/CombatRollGate`, `VentanaTirada.prefab`);
  - confirmación de objeto (`CombatItemConfirmationUI`, `ConfirmacionObjeto.prefab`);
  - detalle de carta (`DetalleCarta.prefab`, `Vistas/CombatCardDetailView`);
  - oferta (`CombatItemOfferUI`, `OfertaObjetos.prefab`);
  - tooltips (`TooltipCarta`, `TooltipCasilla`, `TooltipPalabraClave`, que se abren al pasar el cursor).
- Los botones tienen estilo Belmont (`CombatButtonFx`, `MenuButtonFx`).

---

## Acceptance Criteria

*Del ticket DAI-41 y las decisiones de Francisco del 2026-11-30:*

- [ ] **AC-1 Qué ventanas**: tienen [X] arriba a la derecha y se cierran con clic afuera:
  - la Puerta de Baldur;
  - la confirmación de objeto;
  - el detalle de carta y las descripciones que se abren con clic;
  - el menú de acciones;
  - la pausa;
  - Opciones, tanto en la partida como en el menú principal.
- [ ] **AC-2 Qué hace cerrar**:
  - Puerta de Baldur: acepta el resultado tal como está, igual que ACEPTAR.
  - Puerta de Baldur de salvación (DAI-37): el héroe recibe el golpe sin usar objetos.
  - Confirmación de objeto: cancela, y el objeto no se gasta.
  - Detalle de carta y descripciones: se cierran.
  - Pausa: la partida continúa.
  - Opciones: vuelve atrás, conservando lo guardado.
- [ ] **AC-3 Esc**: hace lo mismo que la [X] en cada ventana.
- [ ] **AC-4 Clic afuera**: solo cuenta si empieza y termina afuera, y no atraviesa al tablero: no selecciona una carta ni una casilla.
- [ ] **AC-5 Recompensa**: un clic afuera no la cierra. Su [X] la esconde y muestra "VER RECOMPENSA", que la vuelve a abrir. El combate espera la elección.
- [ ] **AC-6 Sin cierre**: la bandeja mientras los dados ruedan y las pantallas de victoria y derrota no tienen [X] ni se cierran con clic afuera.
- [ ] **AC-7 Estilo**: la [X] tiene el estilo de los botones de acción (gris si no se puede usar, animación al pasar el cursor y al pulsar) y un tamaño cómodo para el ratón a 1600 × 900 y en ultrawide.
- [ ] **AC-8 Evidencia**: una captura de cada ventana con su [X].

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Componente.** `ModalDismiss` (uGUI):
   - un bloqueador a pantalla completa detrás del panel, que recibe el clic y lo consume;
   - una referencia a la [X];
   - Esc;
   - un `UnityEvent` o `Action` por ventana con su acción (aceptar, cancelar, cerrar, esconder).

   La parte que decide si un clic cuenta (empieza y termina afuera, ventana obligatoria) va pura, para probarla en EditMode, como `MenuEscapeKey`.
2. **[X].** Un prefab `BotonCerrar` en `Resources/UI/Belmont` con `CombatButtonFx`.
3. **Instalador.** Una herramienta idempotente (como `UIReadabilityInstaller`), *Tools → Descenso al Infierno → UI → Añadir cierre [X]*, que añade el bloqueador y la [X] a los prefabs y a los objetos de escena, y deja todo editable en el Inspector.
4. **Recompensa.** `CombatItemOfferUI` gana el modo escondido (CanvasGroup sin raycasts) y el botón "VER RECOMPENSA".
5. **Tablero.** `TableInteractionController` ignora el clic mientras haya una ventana abierta (el bloqueador ya lo consume en uGUI; comprobar el raycast 3D de las cartas).
6. **README.** La sección de interacción y la de menús.

---

## Out of Scope

- DAI-37: el contenido de la Puerta de Baldur de salvación (aquí solo su cierre).
- Tooltips que se abren al pasar el cursor: ya se cierran al salir.
- Rediseñar las ventanas.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/ModalDismiss.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatRollUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemConfirmationUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemOfferUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatActionMenuUI.cs
- Assets/DescensoCartas3D/Scripts/Menus/MenuScreen.cs
- Assets/DescensoCartas3D/Scripts/Menus/MenuEscapeKey.cs
- Assets/DescensoCartas3D/Editor/ModalDismissInstaller.cs
- Assets/DescensoCartas3D/Resources/UI/Belmont/BotonCerrar.prefab
- Assets/DescensoCartas3D/Resources/UI/VentanaTirada.prefab
- Assets/DescensoCartas3D/Resources/UI/ConfirmacionObjeto.prefab
- Assets/DescensoCartas3D/Resources/UI/DetalleCarta.prefab
- Assets/DescensoCartas3D/Resources/UI/OfertaObjetos.prefab
- Assets/DescensoCartas3D/Prefabs/UI/Menus/MenuPausa.prefab
- Assets/DescensoCartas3D/Prefabs/UI/Menus/Opciones.prefab
- Assets/Tests/EditMode/Editor/ModalDismissTests.cs
- README.md

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-4/5** (EditMode, regla pura):
  - Un clic que empieza dentro y termina afuera no cierra.
  - Uno que empieza y termina afuera, sí.
  - En una ventana obligatoria, el clic afuera nunca cierra.
- **AC-1/2/3** (Play Mode, cámara de juego):
  - Abrir cada ventana y cerrarla de las tres maneras.
  - La Puerta de Baldur acepta con el mismo total.
  - La confirmación no gasta el objeto.
  - Esc en la pausa continúa.
- **AC-5** (Play Mode): la [X] de la recompensa la esconde, "VER RECOMPENSA" la devuelve y la elección sigue pendiente.
- **AC-7** (Play Mode): la [X] se ve y se pulsa bien a 1600 × 900 y a 3440 × 1440.

---

## Test Evidence

**Story Type**: UI
**Required evidence**:
- Una captura de cada ventana tocada con su [X] (Puerta de Baldur, confirmación, detalle, menú de acciones, pausa, Opciones y recompensa con "VER RECOMPENSA"). Se suben al comentario de cierre de DAI-41; como máximo 2 "antes" y 2 "después" van al comentario y el resto queda en disco hasta cerrar.
- Sign-off en `production/qa/evidence/story-001-dai-41-cerrar-ventanas-con-x-evidence.md` y sello en `production/qa/evidence/story-001-dai-41-cerrar-ventanas-con-x/stamp.txt`. Las imágenes no se commitean.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None
- Unlocks: `production/epics/dados-y-objetos/story-005-dai-37-salvacion-ante-golpe-letal.md`

---

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 8/8 passing (AC-3, AC-4 y AC-7 por confirmación de Francisco con el ratón en Play; AC-1, 2, 5, 6 y 8 medidos en una partida en Play con clics simulados y con capturas)
**Deviations**: Tres archivos fuera de la lista original, autorizados por Francisco el 2026-12-02 y ya en `## Files`: `Prefabs/UI/Menus/MenuPausa.prefab`, `Prefabs/UI/Menus/Opciones.prefab` y `Scripts/Menus/MenuEscapeKey.cs`. `BotonCerrar.prefab` es el prefab que proponía la historia. `TableInteractionController`, `CombatCardDetailView` y `OptionsPanel` no hicieron falta.
**Test Evidence**: capturas en el comentario de cierre de DAI-41 (ver `production/qa/evidence/story-001-dai-41-cerrar-ventanas-con-x-evidence.md`); 351 de 351 tests EditMode, con los 5 de `ModalDismissTests`
**Reviewed by**: self, no independent review (`unity-ui-specialist` revisó el uso de la API de Unity; no es la revisión de código del framework)

## Calls beyond the design
- La [X] mide 60×60 y va centrada sobre la esquina del panel; en la recompensa, a 16 de la esquina de la pantalla (`Editor/ModalDismissInstaller.cs`) · kept 2026-12-02
- Placa oscura teñida de carmesí con una X en Cinzel 34; pausa y Opciones usan el mismo botón que el combate (`Resources/UI/Belmont/BotonCerrar.prefab`) · kept 2026-12-02
- VER RECOMPENSA abajo al centro, a 70 de alto (`Resources/UI/OfertaObjetos.prefab`) · kept 2026-12-02
- Con la recompensa escondida, Esc abre la pausa (`Scripts/Combat/ModalDismiss.cs`, `CombatItemOfferUI.cs`) · kept 2026-12-02
- Con la Puerta de Baldur abierta, Esc acepta la tirada y no abre la pausa (`Scripts/Menus/MenuEscapeKey.cs`) · kept 2026-12-02
- La [X] queda gris con una confirmación encima de la tirada y mientras la carta vuela en el detalle (`CombatRollUI.cs`, `CombatActionMenuUI.cs`) · kept 2026-12-02
