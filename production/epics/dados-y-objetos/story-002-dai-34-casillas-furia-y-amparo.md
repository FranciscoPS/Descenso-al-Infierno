# Story 002: DAI-34 — Casillas especiales que cambian el multiplicador (Furia y Amparo)

> **Epic**: Dados, multiplicadores y objetos (DAI-32)
> **Jira**: DAI-34 — https://blackdoorstudios.atlassian.net/browse/DAI-34 (Tarea)
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-01

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Casillas especiales* (sección «Casillas del juego»). Origen: feedback de Francisco del 2026-11-30, ticket DAI-34.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW (datos y reglas de dominio que ya existen; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: las casillas son `SlotEffectDefinition` del catálogo; sus valores (+5 y −5) en el Inspector; la regla en el dominio, probada en EditMode
- Forbidden: aplicar el efecto en la vista; consumir el efecto al caer por el golpe del Juez (se consume como las demás: al empezar el turno encima o al llegar moviéndose)
- Guardrail: `SpecialSlotTests`, `CombatSessionFlowTests` y `BossCycleTests` siguen en verde

### Lo que pide Francisco (2026-11-30)

«También agrega casillas especiales y cartas de items que afecten estos multiplicadores.»

Decisiones del mismo día:
- **Furia**: +5 al multiplicador de la próxima tirada de ataque o habilidad del héroe (×15).
- **Amparo**: −5 al multiplicador del próximo golpe del Juez contra ese héroe (×5). Dura hasta que el Juez le pegue, aunque pasen rondas.
- **Acumulación**: dos Furias pendientes suman +10; lo mismo con Amparo, siempre con el mínimo ×1 de DAI-33.

### Estado actual

- Tres efectos en el catálogo (`SlotEffectDefinition`: id, nombre, color, `DiceSpec`, `CombatEffectDefinition`):
  - Potencia (`NextRollBonus`, +2 fijo);
  - Restauración (`Heal`, 1d6);
  - Escudo (`Shield`, 1d6; id `baluarte`).
- `BoardCombatAdapter.SpawnRoundEffects` reparte dos efectos por sección una sola vez, antes de READY. Saca los efectos de una bolsa (`_gridEffects`) que se rellena al vaciarse.
- El efecto se consume al empezar el turno encima o al terminar un movimiento hacia la casilla (`ResolveSlotEffect`).
- `CombatEffectKind` solo conoce `Damage`, `TrueDamage`, `Heal`, `Shield`, `NextAttackBonus` y `NextRollBonus`.
- Lo que espera a un héroe se ve en la fila `Marcas` de su placa (`CombatStatusPlate`).

---

## Acceptance Criteria

*Del ticket DAI-34 y las decisiones de Francisco del 2026-11-30:*

- [ ] **AC-1 Reparto**: Furia y Amparo entran en el reparto de casillas con Potencia, Restauración y Escudo, y se consumen igual que ellas.
- [ ] **AC-2 Furia**: la próxima tirada de ataque o habilidad del héroe lleva +5 al multiplicador. En la Puerta de Baldur se ve "×15" con el origen "Furia +5", y el efecto se gasta con esa tirada.
- [ ] **AC-3 Amparo**: el próximo golpe del Juez que reciba el héroe usa −5 al multiplicador (×5), y el desglose lo dice. Dura hasta ese golpe, aunque pasen rondas. En un golpe a dos héroes, solo cambia la parte del héroe con Amparo.
- [ ] **AC-4 Acumulación**: dos Furias pendientes suman +10 y dos Amparos −10, con el mínimo ×1.
- [ ] **AC-5 Placa**: lo que espera a un héroe se ve en su fila de marcas, como el +N de Potencia.
- [ ] **AC-6 Casilla**: cada una tiene su color, nombre y descripción en el tooltip de casilla especial, y su anuncio al activarse ("CASILLA FURIA · EL MAGO +5 AL MULTIPLICADOR").
- [ ] **AC-7 Inspector**: los valores (+5 y −5) se editan en el catálogo.
- [ ] **AC-8 Tests**: tests EditMode con azar fijo para el reparto, el consumo, el efecto sobre la tirada y sobre el golpe, y la acumulación. `SpecialSlotTests` sigue en verde.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Efectos.** `CombatEffectKind` gana dos tipos, añadidos al final del enum para no mover valores serializados:
   - `NextRollMultiplier`: suma al multiplicador de la próxima tirada de ataque o habilidad;
   - `IncomingBossMultiplier`: suma al multiplicador del próximo golpe del Juez contra ese héroe.

   Los dos usan `EffectAmountMode.Fixed`.
2. **Estado del héroe.** `HeroCombatantState` guarda las dos sumas pendientes. La tirada de ataque o habilidad consume la primera con `DiceRoll.AddMultiplier` (DAI-33). El golpe del Juez consume la segunda por objetivo: en un golpe a dos, cada uno aplica la suya a su parte del daño.
3. **Catálogo.** Dos `SlotEffectDefinition` nuevas (`furia` y `amparo`) con color, nombre y descripción, en `DefaultCombatCatalog.asset` y en los valores por defecto.
4. **Presentación.**
   - Color de la casilla en `BoardSlot`.
   - Tooltip (`SpecialSlotTooltipView`, `TooltipCasilla.prefab`).
   - Beat de activación en `CombatFeedbackVfx`, con la cifra "+5" y la marca de la placa (`CombatStatusPlate`, `CombatVfxIcons`).
5. **README.** Tabla de casillas.

---

## Out of Scope

- DAI-38: el dado pequeño (Furia y Amparo no tiran dado).
- DAI-35: objetos que cambian el multiplicador.
- Casillas negativas o que cambian el multiplicador de otros héroes.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/CombatData.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDomain.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCommands.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatController.cs
- Assets/DescensoCartas3D/Scripts/Combat/SpecialSlotTooltipUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatFeedbackVfx.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCardStatusUI.cs
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/Tests/EditMode/Editor/SpecialSlotTests.cs
- Assets/Tests/EditMode/Editor/CombatSessionFlowTests.cs
- Assets/Tests/EditMode/Editor/DiceRollTests.cs
- README.md

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-2** (EditMode): un héroe empieza su turno sobre Furia y ataca con un d10 que muestra 4. El total es 4 × 15 = 60, y la tirada siguiente vuelve a ×10.
- **AC-3** (EditMode): un héroe con Amparo recibe un 2d8 que suma 9. Recibe 45 en vez de 90. En el golpe siguiente vuelve a ×10, y el Amparo sobrevive a un cambio de ronda sin golpe.
- **AC-4** (EditMode): dos Furias dan ×20. Tres Amparos dejan el golpe en ×1, nunca en ×0.
- **AC-6** (Play Mode): con una Furia en el tablero, el tooltip y el anuncio se leen desde la cámara de juego.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- Tests EditMode nuevos en verde, con el resto de la suite.
- 2 capturas "antes" y 2 "después": el tablero con las casillas nuevas y la Puerta de Baldur con "Furia +5". Se suben al comentario de cierre de DAI-34.
- Sign-off en `production/qa/evidence/story-002-dai-34-casillas-furia-y-amparo-evidence.md` y sello en `production/qa/evidence/story-002-dai-34-casillas-furia-y-amparo/stamp.txt`. Las imágenes no se commitean.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/dados-y-objetos/story-001-dai-33-escala-x10-y-multiplicador.md` (multiplicador con sumas)
- Unlocks: None

## Completion Notes
**Completed**: 2026-12-01
**Criteria**: 8/8 passing (AC-6: los anuncios cambiaron por decisión de Francisco; ya no dicen «+5 AL MULTIPLICADOR»)
**Deviations**: fuera de la lista provisional: CombatController.cs, SpecialSlotTooltipUI.cs, CombatCommands.cs, CombatCardStatusUI.cs, CombatSessionFlowTests.cs, DiceRollTests.cs. El commit 95748ba incluyó también 4 atlas TMP `* SDF.asset` ajenos a la historia. El nombre del archivo, el ticket DAI-34 y Confluence siguen diciendo «Amparo».
**Test Evidence**: waived at qa.level minimal; 285/285 EditMode en el clon; capturas en production/qa/evidence/story-002-dai-34-casillas-furia-y-amparo/
**Reviewed by**: self, no independent review

## Calls beyond the design
- Furia roja y Guardia dorada (`CombatCatalog.CreateDefaultSlotEffects` y el asset) · kept 2026-12-01
- Cifra, marca de la placa y anuncios en porcentaje del multiplicador base, calculado con `CombatCatalog.MultiplierPercent`; anuncio de Guardia «PRÓXIMO GOLPE ENEMIGO» (`CombatFeedbackVfx`, `CombatCardStatusUI`) · kept 2026-12-01
- «GUARDIA EVITA N» sobre la carta y en el título (`CombatFeedbackVfx`) · kept 2026-12-01
- La Furia no se gasta con el Cañón de cristal ni con objetos (`CombatSession`) · kept 2026-12-01
- Un héroe inmune no gasta su Guardia (`CombatSession.ApplyPreparedBossDamage`) · kept 2026-12-01
- La Puerta de Baldur se queda en puntos, «×15 · FURIA +5» (`CombatRollUI`) · kept 2026-12-01
