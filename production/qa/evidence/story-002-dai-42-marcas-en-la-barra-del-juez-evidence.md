# Evidencia: Story 002 — DAI-42, marcas de umbral en la barra de vida del Juez

> **Historia**: `production/epics/legibilidad-ui/story-002-dai-42-marcas-en-la-barra-del-juez.md`
> **Ticket**: DAI-42 — https://blackdoorstudios.atlassian.net/browse/DAI-42
> **Tipo**: UI · **Fecha**: 2026-12-02

## Dónde están las imágenes

En disco, en `production/qa/evidence/story-002-dai-42-marcas-en-la-barra-del-juez/`, hasta que se cierre la historia (`.gitignore` las excluye). Al cerrar, las cuatro marcadas con «sí» van al comentario de DAI-42 y todas las imágenes salen del repositorio.

| Imagen | Qué muestra | Al ticket |
|---|---|---|
| `antes_1_barra_1920x1080.png` | La barra del Juez antes de la historia, desde la cámara de juego | sí |
| `antes_2_primer_plano.png` | La misma placa, de cerca | sí |
| `despues_1_marcas_al_empezar_1920x1080.png` | Las cinco marcas al empezar el combate, desde la cámara de juego | sí |
| `despues_2_primer_plano.png` | 780/1000: la marca del 80 % ya gris, las otras cuatro encendidas | sí |
| `despues_1_primer_plano.png` | Las cinco marcas al empezar, de cerca | no |
| `despues_1_marcas_al_empezar_1280x720.png` | Las cinco marcas a 1280 × 720 | no |
| `despues_2_una_apagada_1920x1080.png` | 780/1000 desde la cámara de juego | no |
| `despues_3_destello_primer_plano.png` | El destello de la marca del 60 %, con la barra pasando por 597/1000 | no |
| `despues_4_primer_plano.png` | 580/1000 con un escudo de 40 y el −5 de Una pizca de veneno | no |
| `despues_5_coinciden_75_50_25.png` | Recompensas en 75/50/25 % y la fase en el 50 %: la flecha roja sobre la dorada | no |
| `despues_5_coinciden_80_60_50_40_20.png` | Una quinta recompensa en el 50 %, que coincide con la fase | no |
| `comparacion_flechas_20_32.png` | La placa desde la cámara de juego con la flecha actual (20) y con una de 32 | no |

Las «después» son de la versión sin iconos, tomadas en Play el 2026-12-02 (Unity 6000.3.5f2, en batch). El sello `stamp.txt` lleva 11 archivos.

## Qué se verificó

- **EditMode**: 455 de 455. Entre ellos, los 7 de `ThresholdMarkTests`, los 7 de `RewardMilestoneTests` (5 nuevos) y los 8 de `EscaladaJuezTests`.
- **Una partida en Play**: 107 comprobaciones bien, 0 mal, 0 errores en consola.
  - AC-1: cinco marcas, doradas en 80, 60, 40 y 20 % y roja en 50 %, sin icono. Cada raya cae donde termina el relleno de la barra a ese porcentaje.
  - AC-2: con la placa retenida y el Juez ya en 780, la marca del 80 % sigue dorada. En un ataque de verdad (820 → 780) cambia en el cuadro en que la barra pasa de 80,72 % a 79,74 %, 1,47 s después de que baja la vida en las reglas, y se abre la oferta del 80 %. El destello dura 0,8 s y acaba en gris.
  - AC-3: con los umbrales del catálogo en 75/50/25, la placa pone tres marcas doradas en esos puntos; con la lista vacía, solo la de fase. Que las ofertas se abren en 75, 50 y 25 lo comprueba un test.
  - AC-4: si una recompensa y la fase coinciden, la flecha de la fase queda encima de la otra y su raya se dibuja después.
  - AC-5: ninguna raya atraviesa una cifra, ninguna flecha pisa el número ni el nombre, y el número y los chips se dibujan después de las marcas.
- **Validaciones del editor**: `BossPresentationValidation`, `CombatRulesValidation` y `DiceValidation`, las tres en PASS.

## Para decidir al cerrar

- **AC-5, lectura desde la cámara de juego.** A 1920 × 1080 la flecha mide unos 7 px: las doradas se distinguen y la roja, pegada a una barra también roja, cuesta más. Con una flecha de 32 miden unos 11 px. Esa versión pasó las mismas 107 comprobaciones, pero no es la que quedó en el prefab.
- **Chip de escudo.** Si el Juez tuviera escudo, su chip taparía casi toda la marca del 80 %. Hoy solo los héroes ganan escudo.

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [ ] Pendiente | |
| UI | [ ] Pendiente | |
| QA | [ ] Pendiente | |

*Una sola persona puede firmar todos los roles.*
