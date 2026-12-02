# Epic: Entorno y VFX de la mesa

> **Layer**: Presentation
> **GDD**: design/game-brief.md
> **Architecture Module**: Entorno (`Prefabs/Entorno/Entorno_Abismo`, materiales y VFX de `Prefabs/Vfx`)
> **Status**: Ready
> **Jira**: DAI-19 — https://blackdoorstudios.atlassian.net/browse/DAI-19
> **Stories**: story-001 (DAI-6) — Complete; story-002 (DAI-5, cierra también DAI-4) — Complete; story-003 (DAI-24) — Complete; story-004 (DAI-31) — In Progress

## Overview

Pulido visual de la mesa del círculo 1 en el estilo Belmont's Curse (tinta y tonos
planos, VFX cel): antorchas, fuego, piedras flotantes y fondo del abismo. Todo se
edita en el Inspector; el código solo enlaza datos y los builders nunca sobrescriben
una composición manual (README, "Identidad visual").

## Scope

Del brief, paso 0 del Build order (pulido del combate existente), en el orden del
backlog de Jira:

- DAI-5 + DAI-4 — Llama de las antorchas: una sola llama viva, plana, al modo de Belmont's Curse → `story-002-dai-5-llama-3d-de-las-antorchas.md` (Complete)
- DAI-6 — Arreglar texturas de las piedras volando y del fondo del escenario → `story-001-dai-6-texturas-piedras-y-fondo.md` (Complete)
- DAI-24 — El escenario en tonos sólidos, sin texturas, como las rocas → `story-003-dai-24-tonos-solidos-sin-texturas.md` (Complete)

Del feedback de playtest del 2026-11-28:

- DAI-29 — Cadenas 3D que encadenan las piedras del fondo, sobre la composición actual de la escena → sin historia todavía
- DAI-31 — La isla se rompe de verdad en 3D, a la vez que aparecen las grietas de `EscaladaJuez` → `story-004-dai-31-isla-rota-en-3d.md` (In Progress). Decidido el 2026-12-01: solo ceden los trozos sin casillas ni Juez

## Definition of Done

- Cada historia implementada, revisada y cerrada con `/story-done`
- Cada historia Visual/Feel tiene su captura retenida en `production/qa/evidence/` y
  la aprobación de Francisco
- Los tickets de Jira quedan en *Listo* con el enlace al commit
