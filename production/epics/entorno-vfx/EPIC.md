# Epic: Entorno y VFX de la mesa

> **Layer**: Presentation
> **GDD**: design/game-brief.md
> **Architecture Module**: Entorno (`Prefabs/Entorno/Entorno_Abismo`, materiales y VFX de `Prefabs/Vfx`)
> **Status**: Ready
> **Jira**: DAI-19 — https://blackdoorstudios.atlassian.net/browse/DAI-19
> **Stories**: story-001 (DAI-6) — Complete; DAI-4 y DAI-5 pendientes de convertir en historia

## Overview

Pulido visual de la mesa del círculo 1 en el estilo Belmont's Curse (tinta y tonos
planos, VFX cel): antorchas, fuego, piedras flotantes y fondo del abismo. Todo se
edita en el Inspector; el código solo enlaza datos y los builders nunca sobrescriben
una composición manual (README, "Identidad visual").

## Scope

Del brief, paso 0 del Build order (pulido del combate existente), en el orden del
backlog de Jira:

- DAI-5 — Modelo 3D para el fuego de las antorchas e incorporar el VFX hecho previamente
- DAI-4 — Que el fuego sea una sola llama grande, no varias pequeñas
- DAI-6 — Arreglar texturas de las piedras volando y del fondo del escenario → `story-001-dai-6-texturas-piedras-y-fondo.md`

## Definition of Done

- Cada historia implementada, revisada y cerrada con `/story-done`
- Cada historia Visual/Feel tiene su captura retenida en `production/qa/evidence/` y
  la aprobación de Francisco
- Los tickets de Jira quedan en *Listo* con el enlace al commit
