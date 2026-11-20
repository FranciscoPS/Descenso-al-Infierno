# Evidencia: Story 001 — DAI-9, la carta del Juez muestra su arte en grande en la mesa

> **Historia**: `production/epics/gameplay-juez/story-001-dai-9-arte-de-la-carta-del-juez.md`
> **Ticket**: DAI-9 — https://blackdoorstudios.atlassian.net/browse/DAI-9
> **Tipo**: Visual/Feel · **Fecha**: 2026-11-19

## Dónde están las imágenes

Por decisión de Francisco (2026-11-18), el repositorio no guarda imágenes de evidencia:
las capturas viven como comentario del ticket **DAI-9** en Jira
(https://blackdoorstudios.atlassian.net/browse/DAI-9?focusedCommentId=10080).
Se tomaron en batch con `Editor/EvidenceCapture.cs` (cámara de juego de `MesaAuto`, 1600 × 900, con cielo,
tinta y acabado reales) y fueron las que se revisaron al cerrar la historia, mientras estaban en disco
(`production/qa/evidence/story-001-dai-9-arte-de-la-carta-del-juez/`, ya retirada).

| Imagen (en el comentario de Jira) | Qué muestra |
|---|---|
| `antes-camara-de-juego.png` | La mesa completa antes: la carta del Juez del centro es un rectángulo carmesí liso con filete dorado y marco teal |
| `antes-jefe.png` | Primer plano del Juez antes: la cara carmesí lisa, con su placa de nombre y vida encima |
| `despues-camara-de-juego.png` | La mesa completa después: el Juez encapuchado con la balanza llena la cara de la carta dentro del marco; el resto de la mesa no cambia |
| `despues-jefe.png` | Primer plano del Juez después: arte nítido dentro del marco teal con filete dorado, sin deformarse y con la placa legible |

El sello `stamp.txt` (hash de los 8 archivos revisados) sigue en esta carpeta: todos `UNCHANGED` al
cerrar, es decir, nada cambió después de capturar.

## Qué se verificó

- Carta del Juez: el arte llena la cara dentro del marco, sin deformarse (proporción 5:7), con el mismo tamaño de carta y la placa legible.
- Desde la cámara de juego no cambia ni un píxel fuera de la carta del Juez entre el antes y el después (casillas, braseros, cartas de los héroes y placa idénticos).
- Destello de golpe: una captura que simula el pico del golpe (`flash-simulado-pico-real`) muestra el arte aclarado y más cálido. Que se ve con un golpe real lo confirmó Francisco; no hay captura de eso: es movimiento.
- Las 43 pruebas EditMode pasan sobre lo commiteado (`BossCycleTests` y `CombatSessionFlowTests` incluidas).
- Sin cambios en scripts de juego, cartas de los héroes, UI ni VFX.

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [x] Approved — Francisco | 2026-11-19 |
| Arte técnico | [x] Approved — Francisco | 2026-11-19 |
| QA | [x] Approved — Francisco | 2026-11-19 |

*Una sola persona firma todos los roles.*
