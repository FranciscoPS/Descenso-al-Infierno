# Evidencia: Story 001 — DAI-41, cerrar ventanas con clic afuera y con un botón [X]

> **Historia**: `production/epics/legibilidad-ui/story-001-dai-41-cerrar-ventanas-con-x.md`
> **Ticket**: DAI-41 — https://blackdoorstudios.atlassian.net/browse/DAI-41
> **Tipo**: UI · **Fecha**: 2026-12-02

## Dónde están las imágenes

El repositorio no guarda imágenes de evidencia. Se subieron el 2026-12-02 al comentario de cierre del ticket **DAI-41**:
https://blackdoorstudios.atlassian.net/browse/DAI-41?focusedCommentId=10102 (la historia se cerró ese día).
Son de 1920 × 1080, tomadas en Play con la [X] ya instalada.

| Imagen | Qué muestra |
|---|---|
| `antes_05b_ventana_tirada.png` | La Puerta de Baldur sin [X] |
| `antes_03_recompensa.png` | La oferta de recompensa sin [X] |
| `despues_01_puerta_de_baldur.png` | La Puerta de Baldur con su [X] |
| `despues_07a_recompensa.png` | La oferta de recompensa con su [X] |

En disco se hicieron además capturas de la confirmación de objeto, el detalle de carta, la pausa, Opciones, la recompensa escondida con «VER RECOMPENSA» y Opciones del menú principal, a 1600 × 900 y a 3440 × 1440. Solo las cuatro de arriba están en el ticket.
El sello llevaba 16 archivos, todos `UNCHANGED` el 2026-12-02, al cerrar.

## Qué se verificó

- EditMode: 351 de 351, con los 5 de `ModalDismissTests` y los de `MenuEscapeKeyTests`.
- Una partida en Play con clics simulados sobre la interfaz: 43 comprobaciones, 0 errores de ejecución. Cierre con [X], clic afuera y Esc en cada ventana; ningún punto de dentro de un panel cuenta como afuera; la confirmación cancela sin gastar el objeto; la recompensa se esconde y vuelve con «VER RECOMPENSA».
- En batch no hay ratón ni teclado reales: Francisco confirmó AC-3 (Esc, incluido el detalle de carta), AC-4 (el clic afuera no atraviesa al tablero) y AC-7 (estilo de la [X]) al cerrar con `/story-done`.

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [x] Approved — Francisco | 2026-12-02 |
| UI | [x] Approved — Francisco | 2026-12-02 |
| QA | [x] Approved — Francisco | 2026-12-02 |

*Una sola persona firma todos los roles.*
