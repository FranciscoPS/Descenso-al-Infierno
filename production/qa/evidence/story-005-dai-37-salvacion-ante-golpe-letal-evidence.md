# Evidencia: Story 005 — DAI-37, reacción al golpe del Juez

> **Historia**: `production/epics/dados-y-objetos/story-005-dai-37-salvacion-ante-golpe-letal.md`
> **Ticket**: DAI-37 — https://blackdoorstudios.atlassian.net/browse/DAI-37
> **Tipo**: Integration · **Fecha**: 2026-12-02

## Dónde están las imágenes

El repositorio no guarda imágenes de evidencia. Al cerrar la historia, el 2026-12-02, se subieron estas cuatro al comentario de cierre de DAI-37 (https://blackdoorstudios.atlassian.net/browse/DAI-37?focusedCommentId=10103) y se sacaron todas las imágenes de `production/qa/evidence/story-005-dai-37-salvacion-ante-golpe-letal/`, que ahora solo guarda `stamp.txt`.

| Imagen | Qué muestra |
|---|---|
| `antes_1_el_juez_apunta.png` | Antes: turno del Juez, «Resolviendo…», sin mano ni botón |
| `antes_2_golpe_en_el_aire.png` | Antes: el golpe llega a los héroes sin parar |
| `01_pausa_un_heroe_1600x900.png` | Después: la espada quieta en el aire, el aviso «OBJETO DISPONIBLE» («EL GOLEM · 120 de daño · CAE»), tres cartas encendidas, el Rebobinador gris y el botón ACEPTAR |
| `04_sin_mas_objetos_1600x900.png` | Después: usados Veneno y Un paso atrás, el aviso dice «SIN MÁS OBJETOS» y «EL GOLEM · 0 de daño · QUEDA CON 90 PV +100» |

Las dos «antes» son de 1920 × 1080. Las «después» se tomaron en Play a 1600 × 900 y a 3440 × 1440; a Jira se subieron las de 1600 × 900. Las demás capturas no se subieron y ya no están en el repositorio. Esto es lo que mostraban:

- `02_cursor_sobre_objeto`: con el cursor sobre Una pizca de veneno, la línea dice «120 → 70 · QUEDA CON 20 PV».
- `03_tras_usar_un_objeto`: usado el Veneno, solo sigue encendida Un paso atrás. El golpe ya no mata, así que el Fragmento de luz queda gris.
- `05_marca_de_proteccion`: la marca del Fragmento de luz en la placa de El Ahorcado, con el golpe aún en el aire.
- `06_dos_heroes` y `07_elegir_heroe`: Juicio Encadenado sobre El Mago y El Ahorcado, y la elección de quién recibe el Fragmento.
- `08_menu_de_pausa_encima`: el menú de pausa sobre la reacción.
- `09_espada_parada_al_80` y `09_espada_parada_al_90`: el mismo instante con la espada parada en dos puntos del vuelo, para comparar. La historia pide 80 %.

El sello (`stamp.txt`) lleva 26 archivos, todos `UNCHANGED` al cerrar, el 2026-12-02.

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

## Qué comprobó Francisco a mano

En batch no hay ratón ni teclado reales: los clics se simularon sobre la interfaz y Esc se llamó por código. Al cerrar, el 2026-12-02, Francisco lo probó en Play con ratón y teclado reales y respondió «Sí, pasa» a estas dos preguntas:

- **AC-2, la cámara lenta:** cuando el Juez golpea y un objeto ayuda, la espada frena, queda quieta en el aire y retoma al aceptar como él quería.
- **AC-5 y AC-6, ratón y teclado reales:** un clic en la carta que parpadea usa el objeto; con varios héroes golpeados se elige uno con un clic en el tablero; se cancela sin gastar con Esc, con clic derecho o con la misma carta; y solo ACEPTAR deja pasar el golpe: ni Enter, ni Espacio, ni un clic afuera, ni Esc lo aceptan.

Queda abierto, sin impedir el cierre, el punto donde se para la espada (80 % del camino, como pide la historia): al 90 % la espada tapa la placa del héroe, y con un héroe en la sección de abajo queda alta, detrás del banner. Se cambia en `reactionStopAt`, dentro de `CombatPacingProfile`, en el Inspector de `CombatController`.

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [x] Approved — Francisco | 2026-12-02 |
| Gameplay | [x] Approved — Francisco | 2026-12-02 |
| QA | [x] Approved — Francisco | 2026-12-02 |

*Una sola persona firma todos los roles.*
