# Evidencia: Story 002 — DAI-5, llama de las antorchas (cierra también DAI-4)

> **Historia**: `production/epics/entorno-vfx/story-002-dai-5-llama-3d-de-las-antorchas.md`
> **Tickets**: DAI-5 — https://blackdoorstudios.atlassian.net/browse/DAI-5 · DAI-4 — https://blackdoorstudios.atlassian.net/browse/DAI-4
> **Tipo**: Visual/Feel · **Fecha**: 2026-11-19

## Dónde están las imágenes

Por decisión de Francisco (2026-11-18), el repositorio no guarda imágenes de evidencia:
las capturas viven como comentario del ticket **DAI-5** en Jira
(https://blackdoorstudios.atlassian.net/browse/DAI-5?focusedCommentId=10077), que DAI-4 enlaza.
Se tomaron en batch con `Editor/EvidenceCapture.cs` (cámara de juego de `MesaAuto`, 1600 × 900, con cielo,
tinta y acabado reales) y fueron las que se revisaron al cerrar la historia, mientras estaban en disco
(`production/qa/evidence/story-002-dai-5-llama-3d-de-las-antorchas/`, ya retirada).

| Imagen (en el comentario de Jira) | Qué muestra |
|---|---|
| `antes-camara-de-juego.png` | La mesa completa antes: cada brasero con tres lenguas altas |
| `antes-brasero-0.png` | Primer plano de `Brasero_0` antes: tres lenguas que nacen de la base |
| `despues-camara-de-juego.png` | La mesa completa después: una sola llama por brasero (cuatro cian y dos carmesí), cada una distinta |
| `despues-brasero-0.png` | Primer plano de `Brasero_0` después: gota con la punta en gancho, capa de atrás rasgada, núcleo casi blanco, pavesas y resplandor, dentro del aro |

El sello `stamp.txt` (hash de los 16 archivos revisados) sigue en esta carpeta: todos `UNCHANGED` al
cerrar, es decir, nada cambió después de capturar.

## Qué se verificó

- Seis braseros (`Brasero_0…3` cian, `Brasero_Juez_Izq/Der` carmesí): una sola llama cada uno, sin tres lenguas ni lenguas sueltas, y cada uno distinto.
- Llama plana en shader: bordes de papel recortado, llama clara con el corazón casi blanco y calor desde la base, capa de atrás rasgada, pavesas en rombo y resplandor; la base sale del cuenco, dentro del aro, sin tapar el frente. Mide ¾ de la anterior (quad de 1.35 contra 1.8).
- Movimiento: 24 cuadros seguidos del motor a 24 por segundo, de un brasero cian y uno carmesí, sin saltos (la punta se mece y se curva en gancho, el borde se rasga, la base queda quieta). Que arde de forma continua y fluida y que la mesa no pierde fluidez lo confirmó Francisco; no hay captura de eso: es movimiento.
- Prefabs `Brasero` y `Brasero_Juez`: `Llama` con `Plano_Llama` y el material cian o sangre, `Halo` encendido; sus `.meta` y `MesaAuto.unity` no cambian.
- Regenerar la llama (los materiales y el menú *Rehacer la llama de los braseros*) en un proyecto espejo da los mismos materiales, malla y `.meta` byte a byte, y prefabs iguales por contenido.

## Sign-off

| Rol | Aprobación | Fecha |
|---|---|---|
| Dirección creativa | [x] Approved — Francisco | 2026-11-19 |
| Arte técnico | [x] Approved — Francisco | 2026-11-19 |
| QA | [x] Approved — Francisco | 2026-11-19 |

*Una sola persona firma todos los roles.*
