# Epic: Legibilidad de la UI de combate

> **Layer**: Presentation
> **GDD**: design/game-brief.md
> **Architecture Module**: UI de combate (`Scripts/Combat/*UI.cs`, `Scripts/Combat/Vistas/`, prefabs en `Resources/UI`, `CombatUITheme`)
> **Status**: Ready
> **Jira**: DAI-20 — https://blackdoorstudios.atlassian.net/browse/DAI-20
> **Stories**: Not yet created — run `/create-stories legibilidad-ui`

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

## Definition of Done

- Cada historia implementada, revisada y cerrada con `/story-done`
- Cada historia UI tiene la captura retenida de cada pantalla tocada en
  `production/qa/evidence/`
- Los tickets de Jira quedan en *Listo* con el enlace al commit
