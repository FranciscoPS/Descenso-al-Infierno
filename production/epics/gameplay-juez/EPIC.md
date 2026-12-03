# Epic: Gameplay: carta del Juez

> **Layer**: Feature
> **GDD**: design/game-brief.md
> **Architecture Module**: Combate (`CombatController`, el `Jefe` de la escena con `PlacaEstadoJefe`, `Carta.prefab`)
> **Status**: Ready
> **Jira**: DAI-22 — https://blackdoorstudios.atlassian.net/browse/DAI-22
> **Stories**: story-001 (DAI-9) — Complete; story-002 (DAI-27) — Complete; story-003 (DAI-40) — Ready; story-004 (DAI-43) — Complete; story-005 (DAI-45) — Complete; story-006 (DAI-28) — In Progress

## Overview

Primero, incorporar la carta del Juez al gameplay como carta visible del jefe en la mesa,
con la misma estructura raíz-con-escala-1 (`Cuerpo` + `Placa`) que las cartas de los
pecadores (README, "Carta y jefe").

Desde el feedback de playtest del 2026-11-28, la épica cubre también **mecánicas nuevas del
Juez en su segunda fase**: romper la posición que armó el jugador (DAI-27) y, al 30 % de
vida, repetir el golpe y romper casillas con sus mazos (DAI-28). Con cada una, sus tiradas
valen más: +20 % en la segunda fase y +25 % desde el 30 %. Las reglas que ya existían (acciones n−1, cadenas, golpe cargado, fase
Veredicto final) están cubiertas por `BossCycleTests`. Lo nuevo entra en el turno del Juez
como pasos que no gastan acciones, igual que Encadenar.

## Scope

Del brief, paso 0 del Build order:

- DAI-9 — Agregar la carta del Juez al gameplay: cambiar la cara de la carta del Juez por su arte, en grande en la mesa (aclarado por Francisco el 2026-11-19) → `story-001-dai-9-arte-de-la-carta-del-juez.md` (Complete)

Del feedback de playtest del 2026-11-28 (DAI-28, rediseñada por Francisco el 2026-12-02):

- DAI-27 — Al cambiar de fase, el Juez golpea el suelo y reacomoda las cartas al azar → `story-002-dai-27-golpe-que-reacomoda-las-cartas.md` (Complete)
- DAI-28 — Al 30 % de vida, el Juez reacomoda las cartas otra vez y rompe dos casillas de cada sección → `story-006-dai-28-casillas-rotas-al-30.md` (In Progress)

Del feedback de Francisco del 2026-11-30 (el resto de ese feedback está en el épico *Dados, multiplicadores y objetos*, DAI-32):

- DAI-40 — El Juez reparte sus golpes: el último golpeado cuenta la mitad → `story-003-dai-40-el-juez-reparte-sus-golpes.md` (Ready)

Del pedido de Francisco del 2026-12-01 (cambia el momento y el reparto de DAI-27):

- DAI-43 — El golpe al suelo llega al terminar el turno del héroe que cambió la fase, y las cartas caen solo en casillas normales → `story-004-dai-43-golpe-al-terminar-el-turno.md` (Complete)

Del pedido de Francisco del 2026-12-02 (reinicia el ciclo de cadenas al entrar en la fase 2):

- DAI-45 — Al entrar en la fase 2, el Juez encadena en el acto y su siguiente turno abre con el Juicio Encadenado → `story-005-dai-45-cadenas-al-entrar-en-la-fase-2.md` (Complete)

## Stories

| # | Story | Type | Status | ADR |
|---|-------|------|--------|-----|
| 001 | DAI-9 — La carta del Juez muestra su arte en grande en la mesa | Visual/Feel | Complete | N/A (minimal) |
| 002 | DAI-27 — El golpe del Juez reacomoda las cartas al cambiar de fase | Integration | Complete | N/A (minimal) |
| 003 | DAI-40 — El Juez reparte sus golpes: el último golpeado cuenta la mitad | Logic | Ready | N/A (minimal) |
| 004 | DAI-43 — El golpe al suelo llega al terminar el turno del héroe que cambió la fase | Integration | Complete | N/A (minimal) |
| 005 | DAI-45 — Al entrar en la fase 2, el Juez encadena en el acto y su siguiente turno abre con el Juicio Encadenado | Integration | Complete | N/A (minimal) |
| 006 | DAI-28 — Al 30 % de vida, el Juez reacomoda las cartas otra vez y rompe dos casillas de cada sección | Integration | In Progress | N/A (minimal) |

## Definition of Done

- Cada historia implementada, revisada y cerrada con `/story-done`
- Captura retenida en `production/qa/evidence/` de lo que cambió en la mesa
- `BossCycleTests` y `CombatSessionFlowTests` siguen en verde, y cada regla nueva tiene sus tests EditMode
- Los tickets de Jira quedan en *Listo* con el enlace al commit
