# Epic: Playtest

> **Layer**: Presentation
> **GDD**: design/game-brief.md
> **Architecture Module**: Registro de combate (`CombatMonitorUI`, `SpanishCombatLogFormatter`) e Inspector de `CombatController`
> **Status**: Ready
> **Jira**: DAI-23 — https://blackdoorstudios.atlassian.net/browse/DAI-23
> **Stories**: Not yet created — run `/create-stories playtest`

## Overview

Preparar la build para playtest: el cuadro de log de combate deja de verse durante la
partida y pasa a ser una opción activable desde el Inspector de `CombatController`,
sin perder el registro para depuración.

## Scope

Del brief, paso 0 del Build order:

- DAI-8 — Quitar el cuadro de log para el playtest y ponerlo en una variable en Inspector (Listo)

Francisco lo cerró el 2026-12-02. El cuadro no se ve, porque `RegistroCombate` está desactivado en
`MesaAuto` desde el commit `e11a0b0`; para verlo se activa ese objeto en la escena. La variable en el
Inspector de `CombatController` no se hizo.

## Definition of Done

- La historia implementada, revisada y cerrada con `/story-done`
- Captura retenida en `production/qa/evidence/` de la mesa sin el cuadro de log
- La opción es un campo serializado visible en el Inspector, no una constante en código
- El ticket de Jira queda en *Listo* con el enlace al commit
