# Evidencia: Story 003 — DAI-44, tooltips de las marcas y chips de las placas

> **Historia**: `production/epics/legibilidad-ui/story-003-dai-44-tooltips-de-las-marcas.md`
> **Ticket**: DAI-44 — https://blackdoorstudios.atlassian.net/browse/DAI-44
> **Tipo**: UI · **Fecha**: 2026-12-02

## Dónde están las imágenes

El repositorio no guarda imágenes de evidencia. Se subieron el 2026-12-02 al comentario de cierre del ticket **DAI-44**:
https://blackdoorstudios.atlassian.net/browse/DAI-44?focusedCommentId=10100 (la historia se cerró ese día).
Son de la cámara de juego, 1920 × 1080, tomadas en Play con `VfxPartida.GrabarMarcas`.

| Imagen | Qué muestra |
|---|---|
| `antes_marcas_sin_tooltip.png` | Las marcas sin puntero encima. Sale de la versión nueva: la anterior no mostraba nada al pasar por ellas |
| `despues_guardia.png` | El tooltip de Guardia, con «AL MULTIPLICADOR» en mayúsculas |
| `despues_veneno_del_juez.png` | El tooltip del veneno en la placa del Juez |

El sello llevaba 12 archivos, todos `UNCHANGED` el 2026-12-02, al cerrar.

## Qué se verificó

- `VfxPartida.GrabarMarcas`: las nueve clases de marca se explican y nada de la interfaz las tapa; 0 errores de ejecución.
- EditMode: 346 de 346, con los 36 casos de `StatusMarkTooltipTests`.
- En batch no hay ratón: el hover lo probó Francisco en el editor el 2026-12-02. De su prueba salió el ajuste del texto
  de Guardia, y después pidió cerrar: «Ya lo probé, entonces ya cerremos las cosas que trabajamos».

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [x] Approved — Francisco | 2026-12-02 |
| UI | [x] Approved — Francisco | 2026-12-02 |
| QA | [x] Approved — Francisco | 2026-12-02 |

*Una sola persona firma todos los roles.*
