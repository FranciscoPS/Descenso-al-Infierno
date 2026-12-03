# Epic: Dados, multiplicadores y objetos

> **Layer**: Feature
> **GDD**: design/game-brief.md; en Confluence: *Resolución de tiradas / Puerta de Baldur*, *Ítems*, *Cartas de Item*, *Casillas especiales* y el resumen *Cambios de diseño · 2026-11-30* (https://blackdoorstudios.atlassian.net/wiki/spaces/DAI/pages/134381585)
> **Architecture Module**: Combate: tiradas y objetos (`DiceRoll`, `CombatSession`, `CombatItemBehaviors`, `CombatRewardSystem`, `BoardCombatAdapter`, `PhysicalDiceArena`), ventana de resultado (`CombatRollUI`, objeto de escena `CombatUI/CombatRollGate`) y presentación (`CombatFeedbackVfx`, `CombatPacingProfile`)
> **Status**: Ready
> **Jira**: DAI-32 — https://blackdoorstudios.atlassian.net/browse/DAI-32
> **Stories**: story-001 (DAI-33) a story-007 (DAI-39) — Ready

## Overview

Feedback de Francisco del 2026-11-30. El combate pasa a escala ×10. Cada tirada lleva un multiplicador que empieza en ×10 y siempre se ve en la Puerta de Baldur (la ventana de resultado). Objetos y casillas especiales suben o bajan ese multiplicador.

Además:

- se suman diez objetos, y en cada umbral de vida del Juez se eligen dos;
- el golpe del Juez entra en cámara lenta y se pausa si un objeto de la mano puede ayudar;
- las casillas con dado muestran un dado pequeño sobre la carta;
- se mide el azar de los dados físicos para que se sienta justo.

Fórmula decidida: **Total = (caras + bonos) × multiplicador**, con el multiplicador = (×10 + sumas) × factores, nunca por debajo de ×1. Los bonos de tirada (+4, +2, −5) no cambian de valor. Lo que no sale de una tirada (vida, daños y curaciones fijos) se multiplica ×10 en los datos.

## Scope

En el orden de trabajo sugerido:

1. DAI-33 — Escala ×10: multiplicador ×10 siempre visible en la Puerta de Baldur → `story-001-dai-33-escala-x10-y-multiplicador.md`. Es la base de las demás.
2. DAI-39 — Azar que se sienta justo: medir los dados y dados justos → `story-007-dai-39-azar-justo.md`. Es independiente: la medición puede ir en paralelo.
3. DAI-37 — Reacción al golpe del Juez: cámara lenta y pausa si un objeto de la mano puede ayudar → `story-005-dai-37-salvacion-ante-golpe-letal.md`. Va después de DAI-41 (legibilidad-ui), que define la regla de Esc.
4. DAI-35 — Diez cartas de objeto nuevas → `story-003-dai-35-diez-objetos-nuevos.md`. Cinco se enganchan a la reacción de DAI-37.
5. DAI-36 — En cada umbral se eligen dos objetos: uno de tres y otro de tres nuevos → `story-004-dai-36-dos-objetos-por-umbral.md`
6. DAI-34 — Casillas especiales que cambian el multiplicador (Furia y Amparo) → `story-002-dai-34-casillas-furia-y-amparo.md`
7. DAI-38 — Dado pequeño sobre la carta al activar una casilla con dado (máximo 1 s) → `story-006-dai-38-dado-pequeno-en-casillas.md`

Del mismo feedback, en otros épicos: DAI-40 (gameplay-juez), DAI-41 y DAI-42 (legibilidad-ui).

## Stories

| # | Story | Type | Status | ADR |
|---|-------|------|--------|-----|
| 001 | DAI-33 — Escala ×10 y multiplicador visible | Integration | Complete | N/A (minimal) |
| 002 | DAI-34 — Casillas Furia y Amparo | Integration | Complete | N/A (minimal) |
| 003 | DAI-35 — Diez objetos nuevos | Integration | Ready | N/A (minimal) |
| 004 | DAI-36 — Dos objetos por umbral | Integration | Ready | N/A (minimal) |
| 005 | DAI-37 — Reacción al golpe del Juez | Integration | Complete | N/A (minimal) |
| 006 | DAI-38 — Dado pequeño en las casillas | Visual/Feel | Ready | N/A (minimal) |
| 007 | DAI-39 — Azar que se sienta justo | Logic | Complete | N/A (minimal) |

## Definition of Done

- Cada historia implementada, revisada y cerrada con `/story-done`
- La suite EditMode en verde, con tests nuevos para cada regla nueva; `CombatRulesValidation`, `DiceValidation` y `BossPresentationValidation` siguen en PASS
- Capturas retenidas en `production/qa/evidence/` de lo que cambia en pantalla (ventana de resultado, cartas de objeto, casillas, dado pequeño)
- README (reglas, objetos, casillas, dados) y páginas de Confluence al día con lo implementado
- Los tickets de Jira quedan en *Listo* con el enlace al commit
