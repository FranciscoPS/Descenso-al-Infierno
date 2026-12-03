# Epic: Legibilidad de la UI de combate

> **Layer**: Presentation
> **GDD**: design/game-brief.md
> **Architecture Module**: UI de combate (`Scripts/Combat/*UI.cs`, `Scripts/Combat/Vistas/`, prefabs en `Resources/UI`, `CombatUITheme`)
> **Status**: Ready
> **Jira**: DAI-20 — https://blackdoorstudios.atlassian.net/browse/DAI-20
> **Stories**: story-001 (DAI-41) — Complete; story-002 (DAI-42) — Complete; story-003 (DAI-44) — Complete; el resto del alcance, sin historia todavía

## Overview

Que el estado del combate se lea de un vistazo: tipografía legible en los efectos de
las cartas, la vida como un solo número con brillo, botones habilitados y
deshabilitados inconfundibles, nombres de efectos acordes a los personajes actuales,
cartas de ítems que no se encimen y sin etiquetas de rol ("DPS") en los personajes.
Todo en prefabs de `Resources/UI` editables en el Inspector (uGUI, Built-in RP).

## Scope

Del brief, paso 0 del Build order, en el orden del backlog de Jira:

- DAI-18 — Estilo visual para los *disabled*
- DAI-7 — Tipografía más legible para los efectos de las cartas
- DAI-11 — Nombres de los efectos acordes a los personajes actuales
- DAI-12 — Botones *disabled* y disponibles mucho más entendibles
- DAI-13 — La vida como solo un número con brillo, más legible
- DAI-14 — Las cartas de ítems se enciman sobre la carta
- DAI-15 — Quitar "DPS" y el tipo de carta en los personajes
- DAI-25 — Que funcione en cualquier resolución, sobre todo ultrawide

DAI-7, DAI-11, DAI-12 y DAI-18 están hechos en el código (iteraciones de legibilidad,
commits `ad0f343` y `ebbc0b6`), pero se trabajaron sin historia y siguen abiertos en Jira.
DAI-14 y DAI-15 están por confirmar con Francisco.

Del feedback de playtest del 2026-11-28:

- DAI-26 — El juego no muestra que el héroe puede moverse y además actuar → sin historia todavía

Del feedback de Francisco del 2026-11-30 (el resto de ese feedback está en el épico *Dados, multiplicadores y objetos*, DAI-32):

- DAI-41 — Cerrar ventanas con clic afuera y con un botón [X] → `story-001-dai-41-cerrar-ventanas-con-x.md` (Complete). Va antes de DAI-37, que usa su regla de Esc.
- DAI-42 — Marcas de umbral en la barra de vida del Juez → `story-002-dai-42-marcas-en-la-barra-del-juez.md` (Complete)

Del feedback de Francisco del 2026-12-02:

- DAI-44 — Tooltip al pasar el puntero por las marcas y chips de las placas → `story-003-dai-44-tooltips-de-las-marcas.md` (Complete)

## Stories

| # | Story | Type | Status | ADR |
|---|-------|------|--------|-----|
| 001 | DAI-41 — Cerrar ventanas con clic afuera y con un botón [X] | UI | Complete | N/A (minimal) |
| 002 | DAI-42 — Marcas de umbral en la barra de vida del Juez | UI | Complete | N/A (minimal) |
| 003 | DAI-44 — Tooltip al pasar el puntero por las marcas y chips de las placas | UI | Complete | N/A (minimal) |

## Definition of Done

- Cada historia implementada, revisada y cerrada con `/story-done`
- Cada historia UI tiene la captura retenida de cada pantalla tocada en
  `production/qa/evidence/`
- Los tickets de Jira quedan en *Listo* con el enlace al commit
