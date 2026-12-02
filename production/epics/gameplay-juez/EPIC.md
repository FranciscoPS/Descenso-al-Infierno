# Epic: Gameplay: carta del Juez

> **Layer**: Feature
> **GDD**: design/game-brief.md
> **Architecture Module**: Combate (`CombatController`, el `Jefe` de la escena con `PlacaEstadoJefe`, `Carta.prefab`)
> **Status**: Ready
> **Jira**: DAI-22 — https://blackdoorstudios.atlassian.net/browse/DAI-22
> **Stories**: story-001 (DAI-9) — Complete; story-002 (DAI-27) — Complete; story-003 (DAI-40) — Ready; story-004 (DAI-43) — In Progress; story-005 (DAI-45) — In Progress; DAI-28 — sin historia todavía

## Overview

Primero, incorporar la carta del Juez al gameplay como carta visible del jefe en la mesa,
con la misma estructura raíz-con-escala-1 (`Cuerpo` + `Placa`) que las cartas de los
pecadores (README, "Carta y jefe").

Desde el feedback de playtest del 2026-11-28, la épica cubre también **mecánicas nuevas del
Juez en su segunda fase**: romper la posición que armó el jugador (DAI-27) e incendiar
casillas (DAI-28). Las reglas que ya existían (acciones n−1, cadenas, golpe cargado, fase
Veredicto final) están cubiertas por `BossCycleTests`. Lo nuevo entra en el turno del Juez
como pasos que no gastan acciones, igual que Encadenar.

## Scope

Del brief, paso 0 del Build order:

- DAI-9 — Agregar la carta del Juez al gameplay: cambiar la cara de la carta del Juez por su arte, en grande en la mesa (aclarado por Francisco el 2026-11-19) → `story-001-dai-9-arte-de-la-carta-del-juez.md` (Complete)

Del feedback de playtest del 2026-11-28, en este orden (las dos pasan en el primer turno del
Juez en la fase 2, antes de sus acciones):

- DAI-27 — Al cambiar de fase, el Juez golpea el suelo y reacomoda las cartas al azar → `story-002-dai-27-golpe-que-reacomoda-las-cartas.md` (Complete)
- DAI-28 — Fase 2: el Juez incendia una casilla libre de cada sección, justo después del golpe → sin historia todavía (depende de DAI-27)

Del feedback de Francisco del 2026-11-30 (el resto de ese feedback está en el épico *Dados, multiplicadores y objetos*, DAI-32):

- DAI-40 — El Juez reparte sus golpes: el último golpeado cuenta la mitad → `story-003-dai-40-el-juez-reparte-sus-golpes.md` (Ready)

Del pedido de Francisco del 2026-12-01 (cambia el momento y el reparto de DAI-27):

- DAI-43 — El golpe al suelo llega al terminar el turno del héroe que cambió la fase, y las cartas caen solo en casillas normales → `story-004-dai-43-golpe-al-terminar-el-turno.md` (In Progress)

Del pedido de Francisco del 2026-12-02 (reinicia el ciclo de cadenas al entrar en la fase 2):

- DAI-45 — Al entrar en la fase 2, el Juez encadena en el acto y su siguiente turno abre con el Juicio Encadenado → `story-005-dai-45-cadenas-al-entrar-en-la-fase-2.md` (In Progress)

## Stories

| # | Story | Type | Status | ADR |
|---|-------|------|--------|-----|
| 001 | DAI-9 — La carta del Juez muestra su arte en grande en la mesa | Visual/Feel | Complete | N/A (minimal) |
| 002 | DAI-27 — El golpe del Juez reacomoda las cartas al cambiar de fase | Integration | Complete | N/A (minimal) |
| 003 | DAI-40 — El Juez reparte sus golpes: el último golpeado cuenta la mitad | Logic | Ready | N/A (minimal) |
| 004 | DAI-43 — El golpe al suelo llega al terminar el turno del héroe que cambió la fase | Integration | In Progress | N/A (minimal) |
| 005 | DAI-45 — Al entrar en la fase 2, el Juez encadena en el acto y su siguiente turno abre con el Juicio Encadenado | Integration | In Progress | N/A (minimal) |

## Definition of Done

- Cada historia implementada, revisada y cerrada con `/story-done`
- Captura retenida en `production/qa/evidence/` de lo que cambió en la mesa
- `BossCycleTests` y `CombatSessionFlowTests` siguen en verde, y cada regla nueva tiene sus tests EditMode
- Los tickets de Jira quedan en *Listo* con el enlace al commit
