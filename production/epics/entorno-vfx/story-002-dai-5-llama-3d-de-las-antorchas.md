# Story 002: DAI-5 — Llama de las antorchas: una sola llama viva al modo de Belmont's Curse (cierra también DAI-4)

> **Epic**: Entorno y VFX de la mesa (DAI-19)
> **Jira**: DAI-5 — https://blackdoorstudios.atlassian.net/browse/DAI-5 (Tarea) · cierra también DAI-4 — https://blackdoorstudios.atlassian.net/browse/DAI-4 (Error: "una sola llama grande y no varias pequeñas")
> **Status**: In Progress
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Last Updated**: 2026-11-18

## Context

**GDD**: `design/game-brief.md` (Look and references: VFX cel por capas, erosión en vez de fundido; Keep: todo editable en el Inspector). Devlog de VFX en el GDD de Confluence, sección "Análisis y recreación de los VFX de Belmont's Curse", puntos 4 ("Una linterna: un estudio de llama verde") y 5 ("Los tubos 3D").
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A — rigor minimal, sin ADRs
**ADR Decision Summary**: n/a
**ADR Version**: n/a

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: MEDIUM
**Engine Notes**: shader CG escrito a mano (Built-in), siguiendo `.claude/rules/shader-code.md`, en un quad que mira a la cámara (`MirarCamara`). El quad con el pivote en la base (`Plano_Llama`) se genera en C# desde `EntornoBuilder`. Nada post-cutoff.

**Control Manifest Rules (this layer)**:
- Required: forma, movimiento, cortes de tono y colores en el material (Inspector); el quad como asset generado en `Models/Generated/` con su `.meta`; los builders crean lo que falte y conservan la composición manual
- Forbidden: partículas (la regla del README: "el fuego ya no son muchas lenguas pequeñas"); tres lenguas que nacen de la base (se leen como tres llamas: DAI-4); colores o escalas incrustados en código; regenerar `Brasero`/`Brasero_Juez` perdiendo sus `.meta`
- Guardrail: un quad y una llamada de dibujado por llama (seis braseros en la mesa); sin ramas dinámicas en el fragment (`step`/`lerp`); sin texturas

### Lo que piden los tickets (Francisco, 2026-11-17 y 2026-11-18)

- DAI-4: que el fuego se vea como **una sola llama grande**, no varias pequeñas.
- DAI-5: incorporar **un modelo 3D** al fuego de las antorchas e incorporar **el VFX hecho previamente**.
- Decisiones del 2026-11-18: una sola historia para los dos tickets; paletas **cian** (cuatro braseros, fuego de almas) y **carmesí** (los dos del Juez), como hoy.
- **Cambio de enfoque (Francisco, 2026-11-18).** Se probó primero la versión con volumen del devlog: un tubo y después una trenza de dos tubos torcidos, siete versiones capturadas. En Play se veía bien de lado, pero la cámara de juego mira desde arriba: "como el ángulo que tenemos no es lateral tal vez no funcione". Decidió volver a **un plano, puro shader, sin 3D**, con **una sola llama que se vea bien**, con Belmont's Curse como inspiración dura. Tras la primera llama plana pidió además que la llama **quede bien puesta en el cuenco**, que las **puntas se fundan en una y se vuelvan a separar** y que **varíen de altura**: que no se vea cuadrada ni estática. La trenza se borró. Dio primero como referencia un fuego de After Effects con CC Mercury (https://www.youtube.com/shorts/49mOySg4jow), que se probó como metabolas; después pidió formas en pico, más agresivas, y fijó como referencia el fuego 2D de @ducvu_fx (https://www.youtube.com/shorts/Z6gikDvLa44, "2D Game VFX Fire", Spine 2D), en concreto la llama con gancho y hoz de su segundo cuadro: "repliques del vídeo tal cual". Una primera versión con tres cuadros calcados y poses que saltaban cada 0,4 s la rechazó ("se ve tal cual como una imagen estática, pasa a otra"); grabó el vídeo en pantalla y se calcó su ciclo completo (15 dibujos a ~13 por segundo), reproducido a su ritmo; tampoco: "no está nada fluido". Pidió entonces una llama **un cuarto más baja** y que, con todo lo estudiado, **diseñara yo el VFX desde cero** con las bases y las formas aprendidas, ya no una copia. La llama final es ese diseño: la "llama viva".

### Estado actual y qué es "el VFX previo"

- Hoy cada brasero lleva un hijo `Llama`: un plano `Plano_Halo` que mira a la cámara (`MirarCamara`) con el shader `Descenso/VFX/LlamaCel` (**tres lenguas unidas**, `Materials/EfectosCel/M_Cel_Llama_Cian_Mundo` y `_Sangre_Mundo`). Lo crea `EntornoBuilder.LlamaDeBrasero`; `CambiarLlamasDeLosBraseros` solo sustituye llamas de partículas, así que hay que extenderlo para sustituir también esta.
- El VFX previo es la estación 3 de `Scenes/VFX_Sample.unity` (`VFX_3_LlamaVerde/Llama`): **una lengua única, alta y ondulante**, mallas `3D Models/Lengua_1` y `Lengua_2` (605 vértices, planas) con `Materials/VFX/M_VFX_LlamaVerde` (`SG_LlamaVerde`: `_ColorCore/_ColorBody/_ColorRim`, `_Erode*`, `_Kink*`, `_Noise*`, `_Sway*`, `_Brightness`, `_Opacity`). Referencia visual: `Docs/VFX/unity_Cam_3_LlamaVerde.png`.
- Los tubos 3D del devlog son `3D Models/Tubos_Humo` (34 320 vértices, `M_VFX_Tubos`), generados por `Tools/VfxGraphGen/tubos_mesh.py` e importados por `Editor/SabanaHumoMeshImporter.cs`; "sacrifican parte de la precisión del contorno a cambio de un volumen visible".

---

## Acceptance Criteria

*Del brief (Look and references), de los dos tickets y del cambio de enfoque del 2026-11-18:*

- [ ] Desde la cámara de juego (16:9, pose horneada en `MesaAuto`), cada uno de los seis braseros muestra **una sola llama**: un cuerpo del que salen las puntas, nunca tres lenguas que nacen de la base ni lenguas pequeñas sueltas (DAI-4).
- [ ] La llama es **un plano que mira a la cámara, con todo el dibujo en shader**, de diseño propio con el lenguaje de la referencia (curvas largas que acaban en picos, gancho con garra en la punta, mordiscos, trozos que se desprenden) en el estilo cel del juego: tonos planos (filo de sombra, cuerpo, claro, núcleo) sin tinta negra. Mide un cuarto menos que la de plano anterior. Su base sale del cuenco, dentro del aro, sin tapar el frente del brasero (DAI-5, con el enfoque del 2026-11-18).
- [ ] La llama está **viva**: todo es continuo en el tiempo, sin dibujos ni ciclo: la base queda quieta y todo lo que modula la forma sube hacia la punta (ondas de la espina, bultos de los costados, mordiscos), las lenguas se desprenden de la punta, suben, se encogen y desaparecen, la inclinación cambia despacio por ruido y nada se repite; cada brasero tiene su semilla y la mitad va en espejo. Se anima a 12 dibujos por segundo, cada brasero arde distinto y no hay parpadeos ni saltos.
- [ ] Paletas como materiales editables en el Inspector: `M_Cel_LlamaPlana_Cian_Mundo` en `Brasero_0…3` y `M_Cel_LlamaPlana_Sangre_Mundo` en `Brasero_Juez_Izq/Der`; el `Halo` de cada brasero sigue encendido detrás.
- [ ] Presupuesto: un quad y una llamada de dibujado por llama, sin texturas ni ramas en el fragment; la mesa completa no pierde fluidez respecto a hoy.
- [ ] Los prefabs `Brasero` y `Brasero_Juez` se actualizan en su sitio (mismos `.meta`), la escena `MesaAuto` no se recompone a mano, y una regeneración del constructor produce la misma llama.

---

## Implementation Notes

Lo construido (el enfoque del 2026-11-18):

1. **Shader** `Descenso/VFX/LlamaPlana` (`Shaders/VFX/LlamaPlana.shader`, Built-in, una pasada transparente
   premultiplicada, target 3.0, sin texturas). No toca `LlamaCel`, que siguen usando el impacto del mago y la carga
   del Juez. Diseño propio, procedimental y continuo, todo por distancia con signo:
   - **Espina**: una curva de la base a la punta que se inclina despacio (ruido lento) y se curva en gancho arriba,
     con ondas que suben por ella (nulas en la base, grandes en la punta).
   - **Cuerpo**: un tubo alrededor de la espina, de fondo redondo y punta afilada, cuyo medio ancho ondula con ruido
     que sube, distinto en cada costado.
   - **Mordiscos**: círculos que nacen abajo, suben con el flujo y crecen; se restan con intersección dura, así donde
     cortan el cuerpo quedan los picos y las hoces de la referencia; al pasar por la punta la parten.
   - **Garra y lenguas**: una media luna anclada en la punta, girada hacia donde se inclina; cada tanto una lengua se
     desprende de donde estaba la punta, sube, se encoge y desaparece.
   - **Interior cel**: bandas por distancia (filo, cuerpo, claro, núcleo), el núcleo parpadea más rápido que el
     contorno, espinas de cuerpo entran al núcleo desde los costados.
   La semilla sale de la posición del objeto (cada brasero distinto, la mitad en espejo). Prototipo del mismo cálculo
   en `Tools/LlamaCalco/proto_viva.py`, con los mismos parámetros y valores por defecto.
2. **Materiales** `Materials/EfectosCel/M_Cel_LlamaPlana_Cian_Mundo` y `_Sangre_Mundo`, creados por `VfxBuilder`
   con las paletas de mundo de `LlamaCel`. Menú *VFX > Restablecer los materiales de la llama de los braseros* para
   llevar a los materiales los valores por defecto del shader tras ajustarlo.
3. **Braseros**: `EntornoBuilder.LlamaDeBrasero` monta el quad `Plano_Llama` (1.35 de alto por 2.25 de ancho), con el pivote en el centro de su base,
   con `MirarCamara`. La base se apoya sobre el disco oscuro del hueco del cuenco (y = 1.09, dentro del aro): al girar
   hacia la cámara la base se queda allí. Con el quad centrado de antes la base se adelantaba y tapaba el frente del
   brasero. El menú *Entorno > Rehacer la llama de los braseros* (`CambiarLlamasDeLosBraseros` en batch) rehace solo el
   hijo `Llama` de los dos prefabs.
4. **Evidencia**: `EvidenceCapture` orienta hacia la cámara los objetos con `MirarCamara` antes de renderizar, porque en
   batch no corre su `LateUpdate`. El movimiento se comprueba con un prototipo del mismo cálculo en numpy, que genera
   una tira de cuadros, y en Play. Las formas se iteraron primero en el prototipo (lenguas fijas, lenguas vivas y,
   con la primera referencia metabolas, con la definitiva tres poses calcadas y luego el ciclo completo del vídeo,
   `Tools/LlamaCalco/calcar_video.py` y `proto_calco.py`, que sirvieron para medir ritmo, proporciones y formas; el
   diseño final se iteró en `proto_viva.py`).

---

## Out of Scope

*Lo llevan otras historias o no entra aquí:*

- El humo rojo, la niebla verde y las estelas del estudio (`VFX_Sample`): otra historia.
- El impacto del mago y la carga del Juez siguen usando `LlamaCel`: solo cambian los braseros.
- Una llama con volumen 3D: se probó (tubo y trenza de dos tubos) y Francisco la descartó el 2026-11-18 por el ángulo de la cámara de juego.
- El `Halo` y el cuerpo del brasero (`Brasero_Cuerpo`, `Brasero_Aro`) no cambian.

---

## Files

- Assets/DescensoCartas3D/Shaders/VFX/LlamaPlana.shader
- Assets/DescensoCartas3D/Editor/VfxBuilder.cs
- Assets/DescensoCartas3D/Editor/EntornoBuilder.cs
- Assets/DescensoCartas3D/Editor/EvidenceCapture.cs
- Assets/DescensoCartas3D/Models/Generated/Entorno/Plano_Llama.asset
- Assets/DescensoCartas3D/Materials/EfectosCel/M_Cel_LlamaPlana_Cian_Mundo.mat
- Assets/DescensoCartas3D/Materials/EfectosCel/M_Cel_LlamaPlana_Sangre_Mundo.mat
- Assets/DescensoCartas3D/Prefabs/Entorno/Brasero.prefab
- Assets/DescensoCartas3D/Prefabs/Entorno/Brasero_Juez.prefab
- Tools/LlamaCalco/proto_viva.py (prototipo del shader), calcar_video.py, poses_llama.txt, proto_calco.py, README.md (estudio de la referencia)

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1**: una sola llama por brasero
  - Setup: `MesaAuto`, Game View 16:9, Play Mode, sin mover la cámara; mirar los cuatro braseros cian y los dos carmesíes
  - Verify: en cada brasero un cuerpo del que salen las puntas
  - Pass condition: ninguna llama se lee como tres lenguas que nacen de la base ni como varias pequeñas
- **AC-2**: llama plana al modo de Belmont, bien puesta
  - Setup: Play Mode, cámara de juego; acercar la Scene view a `Brasero_0` y a `Brasero_Juez_Izq`
  - Verify: el lenguaje de la referencia (picos, gancho con garra, mordiscos, trozos sueltos) en cel, tonos planos sin tinta; la base sale del cuenco, dentro del aro; un cuarto más baja que la de plano anterior
  - Pass condition: la llama no flota por encima del brasero ni tapa su frente
- **AC-3**: llama viva
  - Setup: Play Mode, 20 s mirando un brasero
  - Verify: arde de forma continua y fluida, sin saltos de imagen fija; todo sube; las lenguas se desprenden y desaparecen; los seis braseros no van al compás
  - Pass condition: la llama arde de forma continua, sin parpadeos ni saltos, y no se ve cuadrada ni estática

---

## Test Evidence

*Visual/Feel: la captura retenida no se exime en `qa.level: minimal`.*

**Story Type**: Visual/Feel
**Required evidence**:
- 2 capturas "antes" y 2 "después" con la misma cámara (cámara de juego y primer plano de `Brasero_0`), subidas al comentario de cierre de DAI-5 y referenciadas desde DAI-4; sign-off en `production/qa/evidence/story-002-dai-5-llama-3d-de-las-antorchas-evidence.md`; sello `production/qa/evidence/story-002-dai-5-llama-3d-de-las-antorchas/stamp.txt`. Las imágenes no se commitean (ver `Docs/guia-de-trabajo.md`, sección 9).

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None (DAI-6, `story-001`, está Complete y no se solapa: tocó `PiedraCel`, no las llamas)
- Unlocks: None
