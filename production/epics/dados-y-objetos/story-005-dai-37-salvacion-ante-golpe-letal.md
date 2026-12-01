# Story 005: DAI-37 — Salvación: la Puerta de Baldur se abre ante un golpe letal si un objeto salvaría al héroe

> **Epic**: Dados, multiplicadores y objetos (DAI-32)
> **Jira**: DAI-37 — https://blackdoorstudios.atlassian.net/browse/DAI-37 (Tarea)
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-30

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Resolución de tiradas / Puerta de Baldur* (sección «Salvación ante un golpe letal»). Origen: feedback de Francisco del 2026-11-30, ticket DAI-37.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: MEDIUM (un paso nuevo en el turno del Juez, entre los dados y el impacto; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: la amenaza y qué objeto salva se calculan en el dominio (`CombatSession` y `DamageResolver` en modo previsión), probados en EditMode; la vista solo muestra y devuelve la decisión
- Forbidden: volver a tirar los dados del Juez; aplicar el daño dos veces; gastar un objeto si la ventana se cierra sin usarlo
- Guardrail: `BossCycleTests`, `CombatSessionFlowTests` y `BossPresentationValidation` siguen en verde y en PASS (la acción pendiente sigue siendo idempotente)

### Lo que pide Francisco (2026-11-30)

«Hacer que el efecto especial de salvar aplique en consecuencia a cuando muere uno. Por ejemplo, las cartas que te salvan y te dejan con uno de vida: que si te pega el jefe y sabemos que va a morir el jugador, se abra la puerta de baldur indicando que puedes utilizar la carta esa que te salvaría. No aplica claramente para todas las cartas, solo para las disponibles, o por ejemplo también las cartas de reducir daño, curarte o algo así, solo en caso de que aplique, insisto. Porque si puedes reducir el daño del jefe cuando te atacó, puedes salvarte teóricamente.»

Decisiones del mismo día:
- **Un paso atrás** cuenta como salvación: resta 10 a la tirada del Juez y cura al héroe en peligro.
- **Varios objetos** se pueden usar en la misma ventana.
- **El Rebobinador** no cuenta: no garantiza salvar.
- **Cerrar** la ventana ([X], clic afuera, Esc o "RECIBIR EL GOLPE") deja pasar el golpe sin gastar nada (DAI-41).

### Estado actual

- `PrepareNextBossAction` reserva el objetivo y la tirada (`PendingBossAction`).
- `CompletePhysicalBossRoll` guarda las caras sin aplicar daño, y `ResolvePendingBossAction` aplica el daño al llegar el proyectil. Entre los dos momentos el daño ya se conoce. La acción es idempotente.
- `CombatController.RunBossTurn` encadena dados → proyectil → impacto. `BossDiceStage` no tiene panel de objetos: el Juez no abre la Puerta de Baldur.
- `DamageResolver` aplica escudo, daño verdadero, Fragmento de luz (sobrevive con 1 PV, 10 desde DAI-33) e inmunidad.
- Objetos de hoy que podrían salvar: Fragmento de luz, Una pizca de veneno (−5 a la próxima tirada del Juez) y Un paso atrás (−10 a la tirada y curación diferida). Con DAI-35 se suman Grillete del Juez, Velo de ceniza, Sangre bendita, Escudo de huesos y Chivo expiatorio.

---

## Acceptance Criteria

*Del ticket DAI-37 y las decisiones de Francisco del 2026-11-30:*

- [ ] **AC-1 Cuándo**: después de que los dados del Juez se detienen y antes del proyectil, la ventana se abre solo si se cumplen las dos condiciones:
  1. el golpe dejaría a algún héroe en 0 PV o menos, después de su escudo, inmunidad y protección;
  2. hay en la mano al menos un objeto que, usado ahora, lo deja con vida con seguridad.

  Si no hay amenaza o ningún objeto salva, el turno sigue como hoy, sin pausa.
- [ ] **AC-2 Qué muestra**:
  - el desglose de la tirada del Juez (dados, bonos y ×10);
  - cada héroe que cae y por cuánto ("EL MAGO CAE · 120 de daño contra 90 PV");
  - solo los objetos que salvan; los demás no aparecen.
- [ ] **AC-3 Objetos que cuentan**, siempre que salven:
  - Fragmento de luz;
  - Una pizca de veneno, aplicada a esta tirada;
  - Un paso atrás: −10 a la tirada del Juez y la curación para el héroe en peligro;
  - de DAI-35, si ya existen: Grillete del Juez, Velo de ceniza, Sangre bendita, Escudo de huesos y Chivo expiatorio (este solo si hay otro héroe vivo; la ventana avisa si el elegido caería).

  El Rebobinador no aparece.
- [ ] **AC-4 Recalcular**: al usar un objeto, la ventana recalcula y dice "SOBREVIVE CON N PV". Se pueden usar varios. ACEPTAR sigue con el proyectil y el impacto, que aplica el daño una sola vez.
- [ ] **AC-5 Cerrar**: "RECIBIR EL GOLPE", la [X], un clic afuera o Esc siguen con el golpe sin gastar ningún objeto.
- [ ] **AC-6 Varios objetivos**: en un golpe a dos héroes (Juicio Encadenado), la ventana lista a todos los que caerían. Un objeto que va a un héroe pide elegir a cuál, entre los que están en peligro.
- [ ] **AC-7 Ya salvado**: un héroe con Fragmento de luz activo o inmunidad no cuenta como amenaza.
- [ ] **AC-8 Tests**: tests EditMode de:
  - abre o no abre según daño, escudo, protección y mano;
  - cada objeto que salva deja al héroe vivo;
  - cerrar no gasta nada;
  - el daño se aplica una sola vez.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Amenaza.** Tras `CompletePhysicalBossRoll`, `CombatSession` expone una consulta de amenaza: por objetivo, el daño previsto con `DamageResolver` en modo previsión, sin tocar el estado. Devuelve quién caería y por cuánto.
2. **Rescate.** Cada comportamiento de objeto defensivo responde si salva a un héroe frente a una amenaza dada (el `PreviewRescue` que prepara DAI-35). Los que modifican la tirada del Juez (veneno, Grillete, Un paso atrás) se aplican a la tirada pendiente, no a la siguiente.
3. **Paso nuevo.** `CombatController.RunBossTurn` espera la decisión entre los dados y el proyectil, como hoy espera a los dados. La ventana es la misma Puerta de Baldur (`CombatRollUI`, `CombatUI/CombatRollGate`) en modo salvación:
   - el título y el desglose son los del Juez;
   - abajo, los héroes en peligro;
   - objetos filtrados;
   - botones ACEPTAR y RECIBIR EL GOLPE.
4. **Chivo expiatorio.** Cambia el objetivo de la acción pendiente (solo en ataques normales). La amenaza se recalcula con el nuevo objetivo.
5. **Desactivar y reactivar.** Si el controlador se desactiva con la ventana abierta, la acción pendiente se conserva, igual que con los dados.
6. **README.** Sección «Ataques del jefe y feedback del tablero».

---

## Out of Scope

- DAI-41: el componente de cierre ([X], clic afuera, Esc). Aquí solo se usa.
- Objetos que podrían salvar sin garantía (el Rebobinador sobre la tirada del Juez).
- Ofrecer objetos antes de golpes no letales.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDomain.cs
- Assets/DescensoCartas3D/Scripts/Combat/PendingBossAction.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemBehaviors.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatController.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatRollUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/Vistas/CombatRollView.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatPacing.cs
- Assets/DescensoCartas3D/Editor/BossPresentationValidation.cs
- Assets/Tests/EditMode/Editor/CombatTestKit.cs
- Assets/Tests/EditMode/Editor/BossRescueTests.cs (nuevo)
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1** (EditMode): el Mago tiene 90 PV, el Juez saca 12 (×10 = 120) y la mano tiene Fragmento de luz: hay amenaza y rescate.
  - Con la mano vacía: no hay ventana.
  - Con 40 de escudo: no hay amenaza.
- **AC-3/4** (EditMode):
  - Veneno: 12 − 5 = 7 → 70, sobrevive con 20.
  - Un paso atrás: 2 → 20 y luego cura 100.
  - Sangre bendita: 150 PV contra 120.
  - En cada caso, ACEPTAR aplica el daño una vez y el objeto se gasta una vez.
- **AC-5** (EditMode): cerrar sin usar deja la mano igual y el héroe cae.
- **AC-6** (EditMode): Juicio Encadenado sobre dos héroes que caerían; Velo de ceniza pide elegir y solo salva a uno.
- **Play Mode** (cámara de juego): el golpe letal sobre el Mago con Fragmento de luz en la mano abre la ventana. Se usa el objeto, se acepta y el Mago queda con 10 PV.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- Tests EditMode nuevos (`BossRescueTests`) en verde, con el resto de la suite. `BossPresentationValidation` en PASS.
- 2 capturas "antes" (el golpe letal de hoy, sin ventana) y 2 "después" (la ventana de salvación y el héroe que sobrevive). Se suben al comentario de cierre de DAI-37.
- Sign-off en `production/qa/evidence/story-005-dai-37-salvacion-ante-golpe-letal-evidence.md` y sello en `production/qa/evidence/story-005-dai-37-salvacion-ante-golpe-letal/stamp.txt`. Las imágenes no se commitean.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/dados-y-objetos/story-001-dai-33-escala-x10-y-multiplicador.md`, `production/epics/legibilidad-ui/story-001-dai-41-cerrar-ventanas-con-x.md`; conviene después de `production/epics/dados-y-objetos/story-003-dai-35-diez-objetos-nuevos.md` (más objetos que salvan)
- Unlocks: None
