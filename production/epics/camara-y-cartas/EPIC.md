# Epic: Cámara y animación de cartas

> **Layer**: Presentation
> **GDD**: design/game-brief.md
> **Architecture Module**: Cámara y vistas de carta (`CombatCameraShake`, `CameraFramingTool`, `Card3D`, `CombatCardDetailView`, `CombatItemCardMotionUI`, `CombatPacingProfile`)
> **Status**: Ready
> **Jira**: DAI-21 — https://blackdoorstudios.atlassian.net/browse/DAI-21
> **Stories**: Not yet created — run `/create-stories camara-y-cartas`

## Overview

Movimiento de cámara y animaciones de las cartas: zoom out al posicionar una carta,
zoom y focus a la carta con turno activo, y la animación de la carta desde el tablero
hasta la vista de acciones. La pose de la cámara está horneada en `MesaAuto` y nada la
mueve en tiempo de ejecución salvo la sacudida de impactos (README, "Cámara"): cualquier
movimiento nuevo debe volver a esa pose y respetar los *beats* secuenciales del
combate (`readHold` 4 s).

## Scope

Del brief, paso 0 del Build order, en el orden del backlog de Jira:

- DAI-10 — Zoom out de cámara al posicionar una carta (Listo)
- DAI-16 — Animación de la carta desde el tablero hasta la vista de acciones (Listo)
- DAI-17 — Animación de zoom y focus más cercano a la carta con turno activo (Listo)

DAI-10, DAI-16 y DAI-17 están hechos en el código (cámara dirigida y vuelo de la carta, commits
`b1e04a9`, `90e6622`, `ad0f343` y `730f522`). Se trabajaron sin historia y quedaron en *Listo* en Jira
el 2026-12-02, tras revisar el código y la escena.

Del feedback de playtest del 2026-11-28:

- DAI-30 — Mano de objetos en fila horizontal, flotando; el hover agranda como hoy → sin historia todavía

## Definition of Done

- Cada historia implementada, revisada y cerrada con `/story-done`
- Cada historia Visual/Feel tiene su captura retenida en `production/qa/evidence/` y
  la aprobación de Francisco
- Los tiempos nuevos viven en `CombatPacingProfile`, editables en el Inspector
- Los tickets de Jira quedan en *Listo* con el enlace al commit
