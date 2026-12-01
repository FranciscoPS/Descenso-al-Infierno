# Story 006: DAI-38 — Dado pequeño sobre la carta al activar una casilla con dado (máximo 1 s)

> **Epic**: Dados, multiplicadores y objetos (DAI-32)
> **Jira**: DAI-38 — https://blackdoorstudios.atlassian.net/browse/DAI-38 (Tarea)
> **Status**: Ready
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-30

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Casillas especiales* (sección «Casillas del juego»). Origen: feedback de Francisco del 2026-11-30, ticket DAI-38.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW (presentación con mallas y materiales de dados que ya existen; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: el número del dado sale del dominio (el evento de la casilla lleva caras y multiplicador); tiempos en `CombatPacingProfile`
- Forbidden: inventar el número en la vista; abrir la bandeja o la persiana; pasar de 1 s
- Guardrail: `SpecialSlotTests` sigue en verde; presupuesto de `PerformanceValidation` sin cambios

### Lo que pide Francisco (2026-11-30)

«Animación pequeña del dado para casillas especiales. Con esto quiero que aparezca, no tal cual una animación gigante enfrente de todo, sino un dado súper chiquito arriba de nosotros que marque el resultado del dado de la casilla, recordando que si ahora todo es x10 salga el resultado x10 y eso te cure, pero debe durar máximo un segundo todo esto.»

Decisiones del mismo día:
- El dado es el d6 de la bandeja en miniatura, con una animación hecha a mano, sin física.
- El título de la casilla dura lo mismo que el dado.

### Estado actual

- Restauración (`Heal`, 1d6) y Escudo (`Shield`, 1d6) se resuelven al instante con `IDiceRoller` / `SeededDiceRoller`, sin bandeja.
- El beat de la casilla (`CombatFeedbackVfx`) junta la activación y su efecto ("CASILLA RESTAURACIÓN · …") con su cifra. Dura al menos `readHold` (1,5 s).
- La placa retiene sus valores hasta que el beat muestra el impacto (`HoldPresentation` / `ReleasePresentation`).
- Las mallas y los materiales de los dados están en `DiceGeometry` y `Resources/Dice`, y `DiceGeometry` conoce la orientación de cada cara.

---

## Acceptance Criteria

*Del ticket DAI-38 y las decisiones de Francisco del 2026-11-30:*

- [ ] **AC-1 Secuencia**: al activarse una casilla con dado:
  1. un d6 pequeño aparece sobre la placa del héroe;
  2. rueda y se detiene en la cara que salió;
  3. aparece el total (cara × multiplicador, "+40") con el color del efecto: verde la curación, azul el escudo;
  4. la placa se actualiza en ese momento.
- [ ] **AC-2 Duración**: la secuencia completa, de que aparece el dado a que desaparece, dura ≤ 1 s, título incluido. Los tiempos se editan en `CombatPacingProfile`.
- [ ] **AC-3 Honesto**: el dado se detiene en la cara que salió del dominio, no en un número propio.
- [ ] **AC-4 Sitio**: el dado no tapa la placa ni las cartas vecinas, y se lee desde la cámara de juego.
- [ ] **AC-5 Sin dado**: Potencia, Furia y Amparo no muestran dado.
- [ ] **AC-6 Evidencia**: captura retenida del dado y del total.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Dominio.** El evento de la casilla (`CombatEventType.SlotEffect` y su efecto) lleva las caras de la tirada y el multiplicador, además del total.
2. **Actor.** Un `MiniDiceActor` en `CombatFeedbackVfx`, parecido a `CardFlightActor`:
   - instancia la malla del d6 de `DiceGeometry` con su material de `Resources/Dice`, a escala pequeña, sobre la placa (`ViewRoot`);
   - gira con una curva que frena;
   - termina en la orientación en la que la cara que salió queda hacia la cámara.

   Lo dibuja la cámara de juego, sin RenderTexture.
3. **Beat.** Un tipo de beat con duración propia (≤ 1 s) que no usa el mínimo de `readHold`. El título se acorta a esa duración, y la placa se libera al mostrar el total.
4. **Pacing.** Un grupo *Dado de casilla* en `CombatPacingProfile`: aparición, giro, total y salida, que sumen ≤ 1 s.
5. **README.** La línea de casillas y la de presentación.

---

## Out of Scope

- Dados auxiliares de otras tiradas (retroceso del cañón, habilidades): siguen como hoy.
- DAI-34: las casillas Furia y Amparo (no tiran dado).

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/CombatFeedbackVfx.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatPacing.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatBeatInfo.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/BoardCombatAdapter.cs
- Assets/DescensoCartas3D/Scripts/Combat/DiceGeometry.cs
- Assets/Tests/EditMode/Editor/SpecialSlotTests.cs
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1/3** (EditMode): el evento de una Restauración con azar fijo (cara 4) lleva caras [4], multiplicador 10 y total 40.
- **AC-1/2/4** (Play Mode, cámara de juego 16:9):
  - Setup: un héroe empieza su turno sobre Restauración.
  - Verify: el dado pequeño aparece sobre su placa, cae en 4 y salta "+40" en verde. La placa sube 40, y el dado y el título desaparecen antes de 1 s (medido con el reloj de la presentación).
  - Pass condition: la secuencia se lee sin tapar placas vecinas y dura ≤ 1 s.

---

## Test Evidence

**Story Type**: Visual/Feel
**Required evidence**:
- 2 capturas "antes" (la casilla de hoy) y 2 "después" (el dado pequeño y el total), con la cámara de juego. Se suben al comentario de cierre de DAI-38.
- Sign-off de Francisco en `production/qa/evidence/story-006-dai-38-dado-pequeno-en-casillas-evidence.md` y sello en `production/qa/evidence/story-006-dai-38-dado-pequeno-en-casillas/stamp.txt`. Las imágenes no se commitean.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/dados-y-objetos/story-001-dai-33-escala-x10-y-multiplicador.md`
- Unlocks: None
