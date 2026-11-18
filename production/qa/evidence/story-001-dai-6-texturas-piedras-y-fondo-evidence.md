# Evidencia: Story 001 — DAI-6, texturas de las piedras flotantes y del fondo

> **Historia**: `production/epics/entorno-vfx/story-001-dai-6-texturas-piedras-y-fondo.md`
> **Ticket**: DAI-6 — https://blackdoorstudios.atlassian.net/browse/DAI-6
> **Tipo**: Visual/Feel · **Fecha**: 2026-11-18

## Dónde están las imágenes

Por decisión de Francisco (2026-11-18), el repositorio no guarda imágenes de evidencia:
las capturas viven como comentario del ticket **DAI-6** en Jira. Se tomaron en batch con
`Editor/EvidenceCapture.cs` (cámara de juego de `MesaAuto`, 1600 × 900, con cielo, tinta y
acabado reales) y fueron las que se revisaron al cerrar la historia, mientras estaban en
disco (`production/qa/evidence/story-001-dai-6-texturas-piedras-y-fondo/`, ya retirada).

| Imagen (en el comentario de Jira) | Qué muestra |
|---|---|
| `antes-camara-de-juego.png` | La mesa completa antes: rocas con textura de grietas y líneas de tinta entre sus caras |
| `antes-roca-der-media.png` | Primer plano antes: textura que salta y se corta entre caras |
| `despues4-camara-de-juego.png` | La mesa completa después: rocas en dos tonos planos, solo silueta entintada |
| `despues4-roca-der-media.png` | Primer plano después: dos tonos, sin grietas ni líneas entre caras |

El sello `stamp.txt` (hash de los 8 archivos de código y materiales revisados) sigue en esta
carpeta: todos `UNCHANGED` al cerrar, es decir, nada cambió después de capturar.

## Qué se verificó

- Rocas flotantes y raíz de la isla: dos tonos planos, sin textura, sin líneas entre caras (solo silueta).
- Ruinas (torres, arcos, muros): sillería alineada con sus caras y todas sus aristas entintadas.
- Resto de la mesa sin cambios; el fondo de nubes y la niebla se conservan.
- Mecido de las rocas (`Flotacion`, hasta 1,5°): ninguna cara salta de banda de luz; lo comprobó Francisco en Play (no hay captura: es movimiento).

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [x] Approved — Francisco | 2026-11-18 |
| Arte técnico | [x] Approved — Francisco | 2026-11-18 |
| QA | [x] Approved — Francisco | 2026-11-18 |

*Una sola persona firma todos los roles.*
