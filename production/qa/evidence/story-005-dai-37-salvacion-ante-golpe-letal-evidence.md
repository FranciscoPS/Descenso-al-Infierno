# Evidencia: Story 005 — DAI-37, reacción al golpe del Juez

> **Historia**: `production/epics/dados-y-objetos/story-005-dai-37-salvacion-ante-golpe-letal.md`
> **Ticket**: DAI-37 — https://blackdoorstudios.atlassian.net/browse/DAI-37
> **Tipo**: Integration · **Fecha**: 2026-12-02

## Dónde están las imágenes

El repositorio no guarda imágenes de evidencia. Hasta que la historia se cierre están solo en disco, en `production/qa/evidence/story-005-dai-37-salvacion-ante-golpe-letal/` (git las ignora). Al cerrar se suben estas cuatro a un comentario de DAI-37 y se sacan todas del repositorio.

| Imagen | Qué muestra |
|---|---|
| `antes_1_el_juez_apunta.png` | Antes: turno del Juez, «Resolviendo…», sin mano ni botón |
| `antes_2_golpe_en_el_aire.png` | Antes: el golpe llega a los héroes sin parar |
| `01_pausa_un_heroe_1600x900.png` | Después: la espada quieta en el aire, el aviso «OBJETO DISPONIBLE» («EL GOLEM · 120 de daño · CAE»), tres cartas encendidas, el Rebobinador gris y el botón ACEPTAR |
| `04_sin_mas_objetos_1600x900.png` | Después: usados Veneno y Un paso atrás, el aviso dice «SIN MÁS OBJETOS» y «EL GOLEM · 0 de daño · QUEDA CON 90 PV +100» |

Las dos «antes» son de 1920 × 1080. Las «después» se tomaron en Play a 1600 × 900 y a 3440 × 1440. En disco están además:

- `02_cursor_sobre_objeto`: con el cursor sobre Una pizca de veneno, la línea dice «120 → 70 · QUEDA CON 20 PV».
- `03_tras_usar_un_objeto`: usado el Veneno, solo sigue encendida Un paso atrás. El golpe ya no mata, así que el Fragmento de luz queda gris.
- `05_marca_de_proteccion`: la marca del Fragmento de luz en la placa de El Ahorcado, con el golpe aún en el aire.
- `06_dos_heroes` y `07_elegir_heroe`: Juicio Encadenado sobre El Mago y El Ahorcado, y la elección de quién recibe el Fragmento.
- `08_menu_de_pausa_encima`: el menú de pausa sobre la reacción.
- `09_espada_parada_al_80` y `09_espada_parada_al_90`: el mismo instante con la espada parada en dos puntos del vuelo, para comparar. La historia pide 80 %.

El sello lleva 26 archivos, todos `UNCHANGED` el 2026-12-02.

## Qué se verificó

- **EditMode:** 443 de 443. Son nuevos 92: 45 de `BossReactionTests`, 30 de `ReactionSlowMotionTests`, 12 de `ReactionNoticeTests` y 5 de `MenuEscapeKeyTests`.
- **Una partida en Play:** 190 comprobaciones, 0 fallos y 0 errores en consola.
  - El vuelo frena en 0,80 s y el proyectil queda al 80,0 % de su recorrido. En la pausa, el proyectil, la isla y la cámara se mueven 0,000 mm.
  - El aviso no tapa a los héroes golpeados ni a sus placas en las posiciones jugadas, a las dos resoluciones, y no recibe el puntero.
  - Dos objetos en el mismo golpe, el Fragmento con uno y con dos golpeados, cancelar la elección con la misma carta y con CANCELAR, y un clic completo en ACEPTAR. Con la elección abierta, Esc no abre el menú ni acepta. El daño llega una vez y coincide con lo que decía el aviso.
  - Desactivar el controlador en la pausa, mientras frena y entre ACEPTAR y el impacto: no se vuelve a tirar ni se repite el daño.
  - Reiniciar, volver al menú principal y salir de Play con la pausa abierta: la velocidad vuelve a 1.
  - `BossPresentationValidation`, `CombatRulesValidation` y `DiceValidation`: PASS.
- **Partidas guiadas (AC-9):** `BelmontBatch.Capture` termina con `OK errors=0` y `VfxPartida.Grabar` con `OK · errores de ejecución: 0`. Se repitieron con un registro de cada pausa: se abrió una vez en la primera y cuatro en la segunda, siempre con la velocidad en 0 y el aviso a la vista, y la herramienta la aceptó al momento. En la primera se puso a mano una mano de objetos que reaccionan; en la segunda la mano salió al azar.

## Qué falta comprobar a mano

En batch no hay ratón ni teclado reales: los clics se simularon sobre la interfaz y Esc se llamó por código. Queda para Francisco, en Play:

- cómo se siente la cámara lenta (frenar, quedarse quieta y retomar);
- el ratón y el teclado de verdad: elegir al héroe en el tablero con el juego parado, y cancelar esa elección con Esc y con clic derecho;
- el punto donde se para la espada, con héroes a los lados y en la sección de abajo.

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [ ] Pendiente | |
| Gameplay | [ ] Pendiente | |
| QA | [ ] Pendiente | |

*Una sola persona firma todos los roles.*
