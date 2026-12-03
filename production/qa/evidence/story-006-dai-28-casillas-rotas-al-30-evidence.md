# Evidencia: Story 006 — DAI-28, casillas rotas al 30 %

> **Historia**: `production/epics/gameplay-juez/story-006-dai-28-casillas-rotas-al-30.md`
> **Ticket**: DAI-28 — https://blackdoorstudios.atlassian.net/browse/DAI-28
> **Tipo**: Integration · **Fecha**: 2026-12-03

## Dónde están las imágenes

El repositorio no guarda imágenes de evidencia. Hasta cerrar la historia están en `production/qa/evidence/story-006-dai-28-casillas-rotas-al-30/`. Al cerrar se suben estas cuatro al comentario de DAI-28 y la carpeta se queda solo con `stamp.txt`.

| Imagen | Qué muestra |
|---|---|
| `antes_1_mesa_fase_2.png` | Antes: el Juez en su fase 2, con 321 de 1000 PV y el tablero entero. Bajar del 30 % no hacía nada más |
| `antes_2_tirada_del_juez_x10.png` | Antes: una tirada del Juez en la fase 2, «RESULTADO 15» y «×10 = 150» |
| `despues_1_mazos_rompen_casillas.png` | Después: el Juez con 231 de 1000 PV. Cuatro casillas ya están rotas, un mazo rompe la quinta y otro sigue en alto, con su sombra en la sexta |
| `despues_2_tirada_del_juez_x12.png` | Después: una tirada del Juez en la fase 2, «RESULTADO 9» y «×12 = 108» |

Otras dos se quedan en la carpeta hasta cerrar, pero no se suben a Jira:

- `despues_3_titulo_y_25.png`: el título «EL JUEZ DICTA SENTENCIA», con la mesa entera en cuadro y ningún mazo todavía, y el «+25%» en el borde inferior de la carta del Juez.
- `despues_4_tooltip_casilla_rota.png`: las seis casillas rotas, ya quietas, y el tooltip «Casilla rota» / «Nadie puede colocarse ni moverse aquí».

Todas son de 1920 × 1080, con la cámara de juego, y las grabó `VfxPartida` en Play. Las «antes» son del 2026-12-02 a las 19:59. El primer commit de DAI-28 es de las 22:39, así que son del juego sin este cambio (y sin las marcas de la barra del Juez, de DAI-42). Las «después» son del 2026-12-03, a las 01:26 y las 01:29, con el código final.

El sello (`stamp.txt`) lleva los archivos de la sección *Files* de la historia.

## Qué se verificó

- **EditMode:** 530 de 530 el 2026-12-03 a las 01:24, con el código final. De esta historia son 62: 20 de `BossGavelTests`, 18 de `MartilloJuezTests` y 24 de `BossMultiplierTests`. Los del *Guardrail* siguen en verde.
- **El evento en Play** (`VfxPartida.GrabarCasillasRotas`, 0 errores de ejecución):
  - En cada una de las tres secciones se rompieron 2 casillas, 1 de ellas especial. Ninguna tenía carta y las seis se ven rotas.
  - Las tiradas del Juez valían un 20 % más en la fase 2 y un 25 % más tras el evento.
  - La casilla rota abre su tooltip.
  - Tras el evento, tres movimientos a casillas especiales sanas. Las demás especiales conservan su efecto y su color en cada cuadro.
- **Una partida en Play** (`VfxPartida.Grabar`, 0 errores de ejecución): en la fase 2 el Juez sacó 2, 3 y 4, la bandeja dijo «×12 = 108» y los dos encadenados perdieron 108 PV cada uno.
- **El renombrado de `Burn…` a `Gavel…`** no cambia reglas ni valores. El test que compara el catálogo en código con el del Inspector pasa, así que Unity lee los campos con sus nombres nuevos.

## Qué comprobó Francisco a mano

Jugó la versión con fuego y pidió los cambios que recoge la historia. Con el mazo dijo «Vamos bien» y, el 2026-12-03, «el mazo queda definitivo». Las capturas y el resto se confirman al cerrar.

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [ ] Pendiente — Francisco | |
| Gameplay | [ ] Pendiente — Francisco | |
| QA | [ ] Pendiente — Francisco | |

*Una sola persona firma todos los roles.*
