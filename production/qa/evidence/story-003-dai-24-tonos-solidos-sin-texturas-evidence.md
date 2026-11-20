# Evidencia: Story 003 — DAI-24, el escenario en tonos sólidos, sin texturas

> **Historia**: `production/epics/entorno-vfx/story-003-dai-24-tonos-solidos-sin-texturas.md`
> **Ticket**: DAI-24 — https://blackdoorstudios.atlassian.net/browse/DAI-24
> **Tipo**: Visual/Feel · **Fecha**: 2026-11-19

## Dónde están las imágenes

Por decisión de Francisco (2026-11-18), el repositorio no guarda imágenes de evidencia:
las capturas viven como comentario del ticket **DAI-24** en Jira
(https://blackdoorstudios.atlassian.net/browse/DAI-24?focusedCommentId=10079).
Se tomaron en batch con `Editor/EvidenceCapture.cs` (cámara de juego de `MesaAuto`, 1600 × 900, con cielo,
tinta y acabado reales) y fueron las que se revisaron al cerrar la historia, mientras estaban en disco
(`production/qa/evidence/story-003-dai-24-tonos-solidos-sin-texturas/`, ya retirada).

| Imagen (en el comentario de Jira) | Qué muestra |
|---|---|
| `antes-camara-de-juego.png` | La mesa completa antes: suelo con losas pintadas, anillos, runas y roseta; ruinas con sillares; cielo con nubes |
| `antes-cadena-izq.png` | El puente de ruinas y el borde del suelo antes: sillares con tinta en cada arista y el canto con puntos dorados |
| `despues-camara-de-juego.png` | La mesa completa después: suelo de un solo color, casillas sólidas con marco, carta del Juez carmesí sin balanza |
| `despues-cadena-izq.png` | El mismo puente y borde después: dos tonos planos, solo la silueta entintada |

El sello `stamp.txt` (hash de los 21 archivos revisados) sigue en esta carpeta: todos `UNCHANGED` al
cerrar, es decir, nada cambió después de capturar.

## Qué se verificó

- Suelo donde se juega: un solo verde, sin anillos, bandas, losas, líneas ni dibujos; se lee como una pieza con el muro de la isla.
- Ruinas, muro de la isla, braseros y cristales: dos tonos planos, solo la silueta entintada, con la niebla del abismo.
- Casillas: losa sólida con marco; carta del Juez: carmesí con filete dorado y sin balanza; cielo: tres zonas planas sin nubes; cadenas: banda lisa.
- Variedad entre piezas (`_VariacionPieza` en cada material), casillas que se encienden con su estado, destello de la carta del Juez y fluidez de la mesa: lo confirmó Francisco; no hay captura de eso (es movimiento y estado en Play).
- Sin cambios en scripts de juego, UI, cartas ni VFX respecto a `main`.

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [x] Approved — Francisco | 2026-11-19 |
| Arte técnico | [x] Approved — Francisco | 2026-11-19 |
| QA | [x] Approved — Francisco | 2026-11-19 |

*Una sola persona firma todos los roles.*
