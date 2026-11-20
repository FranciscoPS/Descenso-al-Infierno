# Epic: Gameplay: carta del Juez

> **Layer**: Feature
> **GDD**: design/game-brief.md
> **Architecture Module**: Combate (`CombatController`, el `Jefe` de la escena con `PlacaEstadoJefe`, `Carta.prefab`)
> **Status**: Ready
> **Jira**: DAI-22 — https://blackdoorstudios.atlassian.net/browse/DAI-22
> **Stories**: story-001 (DAI-9) — Complete

## Overview

Incorporar la carta del Juez al gameplay como carta visible del jefe en la mesa, con la
misma estructura raíz-con-escala-1 (`Cuerpo` + `Placa`) que las cartas de los pecadores
(README, "Carta y jefe"). Las reglas del Juez (acciones n−1, cadenas, golpe cargado,
fase Veredicto final) ya están implementadas y cubiertas por `BossCycleTests`; esta
épica es su presentación como carta.

## Scope

Del brief, paso 0 del Build order:

- DAI-9 — Agregar la carta del Juez al gameplay: cambiar la cara de la carta del Juez por su arte, en grande en la mesa (aclarado por Francisco el 2026-11-19) → `story-001-dai-9-arte-de-la-carta-del-juez.md` (Complete)

## Stories

| # | Story | Type | Status | ADR |
|---|-------|------|--------|-----|
| 001 | DAI-9 — La carta del Juez muestra su arte en grande en la mesa | Visual/Feel | Complete | N/A (minimal) |

## Definition of Done

- La historia implementada, revisada y cerrada con `/story-done`
- Captura retenida en `production/qa/evidence/` con la carta del Juez en la mesa
- `BossCycleTests` y `CombatSessionFlowTests` siguen en verde
- El ticket de Jira queda en *Listo* con el enlace al commit
