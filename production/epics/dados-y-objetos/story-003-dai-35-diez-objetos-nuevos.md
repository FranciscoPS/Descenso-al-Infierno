# Story 003: DAI-35 — Diez cartas de objeto nuevas

> **Epic**: Dados, multiplicadores y objetos (DAI-32)
> **Jira**: DAI-35 — https://blackdoorstudios.atlassian.net/browse/DAI-35 (Tarea)
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Cartas de Item* (tabla «Catálogo de objetos en escala ×10») e *Ítems*. Origen: feedback de Francisco del 2026-11-30, ticket DAI-35.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: MEDIUM (diez reglas nuevas que tocan tirada, Juez, objetivo y estado del héroe; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: cada objeto es un `CombatItemDefinition` del catálogo con su comportamiento en `CombatItemBehaviors`; sus valores en el Inspector; tests EditMode por objeto
- Forbidden: reordenar `CombatItemKind` (es un valor serializado: los nuevos van al final); cambiar las caras físicas de un dado para Giro del destino (cambia el valor leído y la ficha de la ventana, no la física)
- Guardrail: `CombatItemTargetingTests`, `DiceRollTests` y `CombatSessionFlowTests` siguen en verde; `CombatRulesValidation` en PASS

### Lo que pide Francisco (2026-11-30)

«Agregar items que modifiquen dicho multiplicador de vez en cuando. […] También noté que el juego se queda sin items, por lo que quiero que agregues 10 nuevas cartas de items.»

Decisiones del mismo día: la lista, los nombres y los valores de la tabla. Por ahora las cartas llevan el marco y un pictograma; el arte ilustrado, si se quiere, va en otro ticket.

| Objeto | Dónde se usa | Qué hace |
|---|---|---|
| Cáliz de ira | Puerta de Baldur, tirada propia | +5 al multiplicador de la tirada (×10 → ×15) |
| Corona de espinas | Puerta de Baldur, tirada propia | Factor ×3 del multiplicador. El héroe que tira pierde 30 PV (daño verdadero) al aceptar. No se puede usar con 30 PV o menos |
| Grillete del Juez | Mano, o reacción (DAI-37) | −5 al multiplicador de la próxima tirada del Juez (×10 → ×5) |
| Moneda de Caronte | Puerta de Baldur, tirada propia | La tirada no baja de la mitad de su máximo (1d10: mínimo 5 antes del multiplicador) |
| Giro del destino | Puerta de Baldur, tirada propia | El dado más bajo muestra su cara opuesta (lados + 1 − cara: en un d10, el 1 pasa a 10) |
| Velo de ceniza | Mano, o reacción | El héroe elegido no recibe daño del próximo golpe del Juez |
| Sangre bendita | Mano, o reacción | Cura 60 PV al héroe elegido; puede pasar del máximo |
| Escudo de huesos | Mano, o reacción | 40 de escudo a todos los héroes vivos |
| Chivo expiatorio | Mano, o reacción | El próximo ataque normal del Juez cae sobre el héroe que elijas |
| Reloj de arena | Mano | La habilidad del héroe activo queda lista al instante |

### Estado actual

- 8 objetos (`CombatItemKind`: `Rewinder`, `DarkSeal`, `LoadedDie`, `Poison`, `StepBack`, `LightFragment`, `ExtraTurn`, `GlassCannon`). Cada uno tiene su comportamiento en `CombatItemBehaviors` y su `CombatItemDefinition` (tipo, nombre, usos) en el catálogo. `StartingItems` es el conjunto de ofertas.
- La Puerta de Baldur muestra solo los objetos que modifican una tirada pendiente (hoy 4).
- Los objetos sin héroe objetivo piden confirmación (`CombatItemConfirmationUI`) con el resultado proyectado. Los que van a un héroe (Fragmento de luz) se eligen en el tablero (`CombatItemHandUI`, `CombatItemTargetingTests`).
- `DiceRoll` ya tiene modificadores planos, multiplicador (factores y, desde DAI-33, sumas), mínimo (`SetMinimum`) y repetición.
- Una pizca de veneno ya deja un −5 pendiente en la próxima tirada del Juez: es el precedente de Grillete del Juez.

---

## Acceptance Criteria

*Del ticket DAI-35 y las decisiones de Francisco del 2026-11-30:*

- [ ] **AC-1 Catálogo**: los diez existen en el catálogo y en `StartingItems`, entran en las ofertas y se usan donde dice la tabla.
- [ ] **AC-2 Puerta de Baldur**: además de las cuatro de hoy, ofrece Cáliz de ira, Corona de espinas, Moneda de Caronte y Giro del destino sobre la tirada propia. El desglose muestra cada cambio con su origen.
- [ ] **AC-3 Juez**: Grillete del Juez deja un −5 pendiente en el multiplicador de la próxima tirada del Juez, como el veneno con su −5, y se ve en la placa del Juez.
- [ ] **AC-4 A un héroe**: Velo de ceniza, Sangre bendita y Chivo expiatorio se eligen en el tablero, como Fragmento de luz. Escudo de huesos y Reloj de arena piden confirmación.
- [ ] **AC-5 Reglas**:
  - Corona de espinas no se puede usar con 30 PV o menos, y el daño propio llega al aceptar la tirada.
  - Giro del destino cambia el valor de la cara más baja (lados + 1 − cara) y la ficha de la ventana lo muestra.
  - Velo de ceniza anula el próximo golpe del Juez contra ese héroe, aunque pasen rondas.
  - Chivo expiatorio fija el objetivo del próximo ataque normal (no de Encadenar ni del Juicio Encadenado). Si ese héroe muere antes, se pierde.
  - Reloj de arena deja la habilidad del héroe activo con recarga 0.
- [ ] **AC-6 Lectura**: cada objeto tiene nombre, descripción corta y carta con el mismo marco que las demás, con su pictograma. Lo que deja pendiente (Velo, Chivo, Grillete) se ve en la placa del héroe o del Juez.
- [ ] **AC-7 Inspector**: los valores (+5, ×3, 30 PV, −5, 60, 40) se editan en el catálogo.
- [ ] **AC-8 Tests**: cada objeto tiene tests EditMode de su regla, y los existentes siguen en verde.
- [ ] **AC-9 Reacción**: Grillete del Juez, Velo de ceniza, Sangre bendita, Escudo de huesos y Chivo expiatorio se usan también en la reacción de DAI-37, cuando ayudan. Chivo expiatorio cambia el objetivo del golpe pendiente (solo en ataques normales y si hay otro héroe vivo), y el aviso dice si el elegido caería.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Tipos.** Diez valores nuevos al final de `CombatItemKind`, cada uno con su `CombatItemDefinition` en `DefaultCombatCatalog.asset` y en los valores por defecto, y su comportamiento en `CombatItemBehaviors` (mismo patrón que los ocho actuales).
2. **Sobre la tirada.**
   - Cáliz: `DiceRoll.AddMultiplier(+5)`.
   - Corona: `ApplyMultiplier(3)` y daño verdadero diferido al aceptar, como la curación diferida de Un paso atrás.
   - Moneda: `SetMinimum(ceil(máximo / 2))`.
   - Giro: un método nuevo de `DiceRoll` que cambia el valor de la cara más baja y queda en el desglose ("Giro del destino: 1 → 10").
3. **Sobre el Juez y los héroes.**
   - Grillete: una suma pendiente del Juez (junto al veneno).
   - Velo: una marca del héroe que el `DamageResolver` consume en el siguiente golpe del Juez.
   - Chivo: un objetivo forzado en `CombatSession`, que manda sobre la elección al azar (y sobre el peso de DAI-40).
   - Sangre y Escudo de huesos: efectos `Heal` y `Shield` fijos.
   - Reloj: pone la recarga del héroe activo a 0.
4. **Vista.** Carta (`CartaObjeto.prefab`, `CombatItemCardUI`) con pictograma por tipo (`CombatVfxIcons`; si falta alguno, se pinta igual que los demás), marcas de placa y anuncios en `CombatFeedbackVfx`.
5. **Reacción.** Los cinco objetos de AC-9 se enganchan a la de DAI-37: cada comportamiento dice si ayuda frente a un golpe y qué le hace. El parpadeo, el aviso y ACEPTAR ya existen.
6. **README.** Tabla de objetos.

---

## Out of Scope

- DAI-36: elegir dos objetos por umbral.
- DAI-37: la reacción en sí (cámara lenta, aviso y mano). Aquí solo se enganchan cinco objetos.
- Arte ilustrado de las cartas nuevas.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/CombatData.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemBehaviors.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDomain.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatInventory.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemCardUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemHandUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatRollUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatStatusPlate.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatFeedbackVfx.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatVfxIcons.cs
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/Tests/EditMode/Editor/CombatTestKit.cs
- Assets/Tests/EditMode/Editor/ItemRulesTests.cs (nuevo)
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-2** (EditMode): sobre un d10 que muestra 1:
  - Cáliz da 15.
  - Corona da 30 y quita 30 PV al aceptar; con 30 PV no se puede usar.
  - Moneda da 50.
  - Giro da 100.
- **AC-3/5** (EditMode):
  - Grillete deja el siguiente 2d8 del Juez en ×5.
  - Velo deja 0 de daño una vez.
  - Chivo manda el ataque al héroe elegido aunque el azar diga otro.
  - Reloj deja la recarga en 0.
- **AC-4** (Play Mode): Sangre bendita se da desde el tablero y la placa suma 60. Escudo de huesos pide confirmación y da 40 de escudo a los tres.
- **AC-9** (EditMode): cada uno de los cinco ayuda o no frente a un golpe dado. Chivo expiatorio manda el golpe pendiente a otro héroe y el daño se aplica una vez.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- Tests EditMode nuevos en verde, con el resto de la suite.
- Capturas de la mano con cartas nuevas y de la Puerta de Baldur con Cáliz y Giro aplicados. Se suben al comentario de cierre de DAI-35.
- Sign-off en `production/qa/evidence/story-003-dai-35-diez-objetos-nuevos-evidence.md` y sello en `production/qa/evidence/story-003-dai-35-diez-objetos-nuevos/stamp.txt`. Las imágenes no se commitean.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/dados-y-objetos/story-001-dai-33-escala-x10-y-multiplicador.md`, `production/epics/dados-y-objetos/story-005-dai-37-salvacion-ante-golpe-letal.md` (la reacción donde se enganchan cinco objetos)
- Unlocks: `production/epics/dados-y-objetos/story-004-dai-36-dos-objetos-por-umbral.md`
