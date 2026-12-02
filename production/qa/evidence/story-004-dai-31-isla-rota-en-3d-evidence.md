# Evidencia: Story 004 — DAI-31, la isla rota en 3D

> **Historia**: `production/epics/entorno-vfx/story-004-dai-31-isla-rota-en-3d.md`
> **Ticket**: DAI-31 — https://blackdoorstudios.atlassian.net/browse/DAI-31
> **Tipo**: Visual/Feel · **Fecha**: 2026-12-02

## Dónde están las imágenes

El repositorio no guarda imágenes de evidencia. Se subieron el 2026-12-02 al comentario de cierre del ticket **DAI-31**:
https://blackdoorstudios.atlassian.net/browse/DAI-31?focusedCommentId=10101 (la historia se cerró ese día).
Son de la cámara de juego, 1920 × 1080, tomadas en batch con `VfxBanco` (`isla_fase2`, `isla_vida25`).

| Imagen | Qué muestra |
|---|---|
| `antes_fase2.png` | La isla entera en la fase 2, con las grietas solo pintadas |
| `antes_vida25.png` | La isla al 25 % de vida del Juez: grietas pintadas, borde intacto |
| `despues_fase2.png` | Fase 2: hendiduras con canto y fondo carmesí; ceden los dos trozos de detrás del Juez |
| `despues_vida25.png` | 25 %: también las ramas son hendiduras; las esquinas de delante y un trozo de atrás ceden, con muescas en el muro |

El sello llevaba 21 archivos, todos `UNCHANGED` el 2026-12-02, al cerrar.

## Qué se verificó

- Banco y partida automática en Play: 0 errores de ejecución, el Juez a 0,0 cm de la isla, flotación ±0,15.
- EditMode: 346 de 346, con `IslaRotaTests`.
- Francisco lo probó en el editor el 2026-12-02 y pidió cerrar: «Ya lo probé, entonces ya cerremos las cosas que trabajamos».
- AC-7: la suite `Tools/PerformanceValidation` pasa entera (`Run.ps1`, 2026-12-02, `ALL PASS`), tras ponerla al día. Con la malla final,
  el costo medio de los scripts por cuadro es 0,002 ms con la isla entera, 0,21 ms en la fase 2 y 0,27 ms al 25 %. El límite es 1 ms.

## Qué no se verificó

- El costo en la GPU: la suite solo mide los scripts.

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [x] Approved — Francisco | 2026-12-02 |
| Arte técnico | [x] Approved — Francisco | 2026-12-02 |
| QA | [x] Approved — Francisco | 2026-12-02 |

*Una sola persona firma todos los roles.*
