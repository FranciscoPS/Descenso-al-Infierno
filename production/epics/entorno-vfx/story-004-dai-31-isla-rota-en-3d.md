# Story 004: DAI-31 — La isla se rompe de verdad en 3D, no solo con grietas dibujadas

> **Epic**: Entorno y VFX de la mesa (DAI-19)
> **Jira**: DAI-31 — https://blackdoorstudios.atlassian.net/browse/DAI-31 (Tarea)
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: XL
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md` (Look and references; Keep: todo editable en el Inspector). Origen: feedback de playtest del 2026-11-28, ticket DAI-31. Precedente directo: la etapa «se parte la isla» de `EscaladaJuez` (24-11-2026, README «El escenario sigue a las fases»).
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: MEDIUM-HIGH (mallas generadas que se parten por polilíneas, deformación de mallas en tiempo de ejecución y un shader nuevo; nada post-cutoff)
**Engine Notes**: shader CG escrito a mano (Built-in), siguiendo `.claude/rules/shader-code.md`. La deformación usa `Mesh.SetVertices`/`SetNormals` sobre copias de las mallas, solo mientras dura la rotura.

**Control Manifest Rules (this layer)**:
- Required: la rotura sigue las mismas líneas que las grietas (una sola fuente para las polilíneas de la cinta y de los trozos); los trozos con casillas y el del Juez no se mueven; todo lo que se mueve deforma su malla con el Transform quieto; etapas, trozos que ceden y tiempos en el Inspector (`EscaladaJuez`)
- Forbidden: mover casillas, cartas, Juez o mano; mover o girar piezas del escenario con su Transform en X/Z (cambia la semilla de tono de `PiedraCel` y la isla parpadea); recomponer `MesaAuto` o `Entorno_Abismo`; cambiar los disparadores de `EscaladaJuez`
- Guardrail: `EscaladaJuezTests` sigue en verde; antes de romperse, la isla se ve igual que hoy; `IslaFlotante` sin cambios; presupuesto de `PerformanceValidation` sin cambios

### Lo que pide Francisco (2026-11-28)

«Que el escenario se parta gusta; falta que se rompa el modelo.» Cuando la isla se parte (fase 2) y cuando se desmorona (25 %), que se rompa **el modelo 3D**: la losa y el muro se separan en trozos reales por las líneas de grieta, con hendiduras con profundidad (se ve el canto de la piedra y la luz carmesí desde abajo), trozos que se hunden o inclinan un poco y bloques del borde que caen al abismo.

Decisiones:
- **Cuándo** (2026-11-28): el modelo se rompe a la vez que aparecen los VFX de que se rompió. Los disparadores de `EscaladaJuez` no cambian (anuncio de la fase 2 y umbral del 25 %). El golpe al suelo de DAI-27 llega después y no vuelve a romper la isla.
- **Qué trozos se mueven** (2026-12-01): solo los libres. Los trozos con casillas y el del Juez quedan quietos y solo se separan por hendiduras. En la fase 2, los dos trozos de detrás del Juez se hunden e inclinan hacia el abismo. Al 25 % se desprenden las dos esquinas de delante y un trozo de atrás. En cada punto donde una grieta rompe el borde cae el bloque real del muro y queda la muesca.
- **Ramas finas** (2026-12-02, tras probarla): «hay unas grietas pequeñas que se siguen viendo ahí todas pintadas en lugar de ser grietas reales». Las ramas pasan a ser hendiduras de verdad, como las grietas.
- **Llamas del anillo** (2026-12-02): `Llama_2` y `Llama_5` se quedan corridas (ver «Cómo quedó»).

### Estado actual

- `EscaladaJuez` (raíz de `Prefabs/Entorno/Isla.prefab`) dibuja las grietas como cintas planas sobre la losa (`Grietas`, `Derrumbe`, material `MV_Grieta`, shader `Descenso/VFX/Grieta`) y suelta un bloque genérico por grieta (`Vol_Isla_Desprendimiento`, una roca `Vfx_Roca_Grande`).
- Las cintas las genera `VfxVolumenIsla` (`GrietasIsla`: 5 de la fase 2; `GrietasDerrumbe`: 5 del 25 %), con zigzag y ancho por lado de semilla fija.
- La losa es una sola malla (`Losa_Plano`, polígono de 16 lados, apotema 5,6, en y = −0,03, `M_Losa`) y el muro otra (`Isla_Cuerpo`, `M_Isla_Muro`). Las dos con `PiedraCel`, variedad por pieza 0,4 y «sin aristas de tinta».
- `PiedraCel` saca la semilla del tono de la posición X/Z del objeto. Mover una pieza de lado o girarla cambia su tono en cada cuadro (la trampa de la isla flotante).
- `IslaFlotante` mueve en vertical, juntos, la isla, el tablero, la mano, el Juez y `MapModel`. Las casillas y las cartas no cuelgan de la isla.

---

## Acceptance Criteria

*Del ticket DAI-31 y las decisiones de Francisco del 2026-11-28 y 2026-12-01:*

- [x] **AC-1 Trozos 3D**: desde la cámara de juego se ve que la isla está partida en trozos 3D separados por hendiduras con profundidad (el canto de la piedra y la luz carmesí desde abajo), no solo líneas dibujadas.
- [x] **AC-2 Sincronía**: el modelo se rompe en el mismo instante en que aparecen las grietas de cada etapa (anuncio de la fase 2 y 25 %), por las mismas líneas: cada hendidura se abre detrás de la punta de su grieta. La isla queda así el resto de la partida. Si un golpe salta las dos etapas, la primera queda rota al momento.
- [x] **AC-3 Trozos que ceden**: los trozos con casillas y el del Juez no se mueven. En la fase 2, los dos trozos de detrás del Juez se hunden e inclinan. Al 25 %, las dos esquinas de delante y un trozo de atrás se desprenden, se hunden y se inclinan más. Donde cada grieta rompe el borde cae el bloque real del muro y queda la muesca.
- [x] **AC-4 Tablero jugable**: casillas, cartas, Juez y mano siguen en su sitio y jugables; nada queda flotando sobre un trozo que cedió (las llamas del anillo de fuego bajan con su trozo).
- [x] **AC-5 Estilo**: el contorno de tinta dibuja los bordes de los trozos; todo sigue en tonos sólidos. Antes de romperse, la isla se ve igual que hoy, sin costuras. Nada parpadea y la isla sigue flotando entera.
- [x] **AC-6 Inspector**: las etapas, qué trozos ceden y cuánto (hundimiento, inclinación), los bloques y los tiempos se editan en `EscaladaJuez`; los colores de la hendidura, en su material.
- [x] **AC-7 Rendimiento**: la mesa no pierde fluidez (`PerformanceValidation` sin regresión).
- [x] **AC-8 Tests**: tests EditMode de la geometría y de la apertura:
  - los trozos cubren la losa sin huecos ni solapes;
  - ningún triángulo se da vuelta al abrirse;
  - la hendidura se abre detrás de la punta;
  - una etapa saltada deja los trozos en su estado final;
  - cada rama fina es una hendidura que se abre con su grieta, y ninguna cinta queda dibujada sobre la losa (2026-12-02).

  `EscaladaJuezTests` sigue en verde.

---

## Implementation Notes

Propuesta de partida:

1. **Una sola fuente de las grietas.** Las polilíneas (zigzag y ancho por lado) salen de una función compartida que usan la cinta (`VfxVolumenIsla`) y los trozos.
2. **Constructor `IslaRotaBuilder`** (editor). Parte la losa y el muro por las 10 líneas:
   - cada trozo se triangula abierto y se guarda cerrado: los vértices del borde de cada grieta llevan en UV2 la grieta y su avance (u), y en UV3 el desplazamiento hasta abierto;
   - las paredes de la hendidura, hasta el fondo del muro, van en un segundo submesh con su material;
   - un bloque del borde por grieta.

   Cerrada, la isla es la de hoy.
3. **`IslaRota`** (`Scripts/Entorno`). Copia las mallas de los trozos y hace tres cosas deformando vértices, con el Transform quieto:
   - abre cada hendidura según el avance de su grieta;
   - hunde e inclina los trozos libres;
   - deja caer los bloques.

   `EscaladaJuez` la llama al abrir cada grieta, al desprender un borde y al terminar una etapa. Cada etapa gana «trozos que ceden».
4. **Shader `Descenso/Entorno/Hendidura`** (Built-in, opaco). Piedra en dos tonos arriba, carmesí hacia abajo y un hilo de brasa al fondo. Queda fuera de la textura de profundidad, así la tinta dibuja los dos bordes.
5. **La cinta de cada grieta baja al fondo de su hendidura**: luz y brasas que suben. Las ramas finas siguen dibujadas sobre la losa.
6. **`Isla.prefab`.** `Losa` y `Cuerpo` quedan apagados y los trozos los reemplazan. Las llamas del anillo de fuego que caen sobre un trozo que cede siguen su altura.

### Cómo quedó (2026-12-01, en el espejo)

- **Geometría** en `Editor/IslaRotaGeometria.cs`. Parte la huella de la isla en celdas por las 10 polilíneas:
  - la celda quieta (casillas, Juez y lo demás);
  - los 5 trozos que pueden ceder;
  - un bloque del borde por grieta.

  `IslaRotaBuilder` la guarda en una sola malla, `IslaRota.asset`, con tres submallas (losa, muro y paredes de las hendiduras). Cada vértice lleva su celda, sus grietas con su avance y el desplazamiento hasta abierto. Las cintas (`VfxVolumenIsla.MallaGrieta`) usan la misma partición.
- **La cinta principal se corta donde se rompe el bloque.** El tramo de ahí al borde cae con el bloque. Si un lado se quedara, la cinta colgaría estirada en la muesca.
- **Las paredes en las líneas de rotura del bloque son piedra partida** (material del muro), no carmesí de hendidura. Lo mismo vale para el lado que se queda junto a un bloque. Si no, la muesca se veía a franjas.
- **`Vol_Isla_Desprendimiento`**: su bloque falso queda apagado (cae el bloque real) y conserva el polvo y los guijarros.
- **Desviación del alcance, confirmada por Francisco el 2026-12-02:** el constructor corre dos llamas del anillo de fuego para que no queden paradas sobre una hendidura abierta: `Llama_2` de 56,25° a 60° y `Llama_5` de 123,75° a 119°. Solo las mueve si siguen en su ángulo original, así que no pisa un ajuste a mano.
- **Roce aceptado:** del todo abiertas, las hendiduras de las grietas 0 y 1 rozan la esquina interior de las dos casillas de la fila de delante (±1,2; −2,4), por 0,054 y 0,079 unidades. Las casillas no se mueven y es la misma línea que ya dibujaba la cinta. `IslaRotaTests` lo admite hasta 0,1 (`RoceCasilla`).

### Las ramas, hendiduras reales (2026-12-02, en el proyecto)

- **Las ramas entran en la geometría.** `IslaRotaGeometria.Lineas` mete cada rama en el grafo como una grieta ciega más. Cada uno de sus lados lleva su madre (`Dato.Madre`), así que la rama se abre con la cuenta de su grieta. Su avance va de la base (el de la madre en ese vértice) a la punta: la rama crece mientras la madre avanza. Donde nace una rama, la esquina lleva dos veces a la madre y los dos desplazamientos se suman.
- **Cómo nace una rama** (`VfxVolumenBuilder.TrazarRama`):
  - nace en un vértice de su grieta, girada al menos 50° de los dos tramos de la madre que llegan a él;
  - sale recta hasta que su hendidura abierta queda a 0,06 de la de la madre abierta (`SalidaDeLaMadre`, midiendo el labio de la madre que da a la rama);
  - sigue con su zigzag hasta la punta, ciega y cada vez más fina.

  Su cinta va al fondo de la hendidura, 3 mm bajo la de la madre. Nada queda dibujado sobre la losa.
- **Dónde no entra una rama** (`RecortarRamas`). Cada rama se corta antes de rozar:
  - otra hendidura o una rama ya hecha (0,3 de su línea, o los dos medios anchos más 0,1);
  - una casilla (0,12);
  - un brasero (0,55);
  - los últimos 0,8 del borde, donde salen las roturas de los bloques que caen.

  Si roza ya en su base, prueba a nacer uno o dos vértices más allá. Una rama que apenas asomaría de la madre no se hace. **Quedan 14 de las 20.** Se pierden cuatro de las grietas cortas del 25 %, que nacen junto al borde (5.1, 6.1, 8.1, 9.1); una que no cabe entre la grieta 8 y un brasero (1.1), y otra que no cabe entre la grieta 0 y una rama ya hecha (7.0).
- **Comprobado fuera de Unity** con un banco de consola que compila la geometría del proyecto: 0 avisos (ningún triángulo se da vuelta en ningún estado de prueba), partición sin huecos, casillas y Juez sobre la celda quieta y cintas bien. Los dos tests nuevos de `IslaRotaTests`, pasados por el mismo banco, fallan con la geometría de antes (200 vértices de cinta sobre la losa y 80 puntos de rama sin hendidura) y pasan con la de ahora. Falta la corrida en Unity: constructor, tests EditMode y capturas.

---

## Out of Scope

- DAI-29 (cadenas 3D entre las piedras del fondo) y DAI-28 (casillas incendiadas).
- Romper la raíz de roca bajo la isla (`Isla_Raiz`) y cambiar la composición de `MesaAuto` o `Entorno_Abismo`.
- Cambiar los disparadores, los braseros o el anillo de fuego (más allá de que sus llamas sigan a su trozo). Las ramas finas entraron en el alcance el 2026-12-02.

---

## Files

- Assets/DescensoCartas3D/Scripts/Entorno/IslaRota.cs
- Assets/DescensoCartas3D/Scripts/Entorno/EscaladaJuez.cs
- Assets/DescensoCartas3D/Shaders/Entorno/Hendidura.shader
- Assets/DescensoCartas3D/Editor/IslaRotaBuilder.cs
- Assets/DescensoCartas3D/Editor/IslaRotaGeometria.cs
- Assets/DescensoCartas3D/Editor/VfxVolumenIsla.cs
- Assets/DescensoCartas3D/Materials/Entorno/M_Isla_Hendidura.mat
- Assets/DescensoCartas3D/Models/Generated/Entorno/IslaRota/
- Assets/DescensoCartas3D/Models/Generated/Vfx/Vfx_Grieta_Isla_0.asset a Vfx_Grieta_Isla_9.asset
- Assets/DescensoCartas3D/Prefabs/Entorno/Isla.prefab
- Assets/DescensoCartas3D/Prefabs/Vfx/Volumen/Vol_Isla_Desprendimiento.prefab
- Assets/Tests/EditMode/Editor/IslaRotaTests.cs
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1/2/3**: la isla se rompe
  - Setup: bancos `isla_fase2` e `isla_vida25` (`VfxBanco`) con la cámara de juego; partida en Play con `VfxPartida` (fase 2)
  - Verify: hendiduras con canto y carmesí que se abren detrás de la punta; trozos de atrás que ceden en la fase 2; esquinas de delante y trozo de atrás al 25 %; bloques del borde que caen y dejan muesca
  - Pass condition: se lee como piedra partida, no como líneas dibujadas
- **AC-4/5**: tablero y estilo
  - Setup: la misma partida; captura de la isla entera antes de la fase 2 comparada con la de hoy
  - Verify: casillas, cartas, Juez y mano en su sitio; tinta en los bordes de los trozos; sin costuras antes de romperse; sin parpadeo (30 cuadros seguidos comparados)

---

## Test Evidence

*Visual/Feel: la captura retenida no se exime en `qa.level: minimal`.*

**Story Type**: Visual/Feel
**Required evidence**:
- 2 capturas «antes» y 2 «después» con la cámara de juego (fase 2 y 25 %), subidas al comentario de cierre de DAI-31; sign-off en `production/qa/evidence/story-004-dai-31-isla-rota-en-3d-evidence.md`; tests en `Assets/Tests/EditMode/Editor/IslaRotaTests.cs`. Las imágenes no se commitean (ver `Docs/guia-de-trabajo.md`, sección «Evidencia visual y Jira»).

**Status**: [x] Created

### Verificado en el espejo (2026-12-01)

- **AC-8:** EditMode 301/301, con `IslaRotaTests` (12) y `EscaladaJuezTests` (8) en verde. Probé quitar el margen de `RoceCasilla` y el test de casillas falló justo en las dos esquinas previstas.
- **AC-1/2/3/5 en el banco** (`isla_fase2`, `isla_vida25`, cámara de juego):
  - las hendiduras tienen canto entintado y carmesí y se abren detrás de la punta;
  - en la fase 2 se hunden los dos trozos de detrás del Juez; al 25 %, las esquinas de delante y el trozo de atrás;
  - los bloques caen con polvo y dejan muesca de piedra.
  - Cerrada, la isla es la de antes: la captura difiere en 11 píxeles, que son una partícula.
- **AC-2/4 en Play** (`VfxPartida`): la fase 2 se provoca y se graba. La isla se parte con la partida en marcha. Casillas, cartas y Juez quedan en su sitio; el Juez sigue a la isla (0,0 cm de desfase) y la flotación no cambia (±0,15). El único error del registro es de la indexación de búsqueda del editor, el mismo de antes de DAI-31.
- **AC-5, sin parpadeo** (`ParpadeoIsla`, solo del espejo): en Play, con las dos etapas rotas y las partículas congeladas, grabé 29 cuadros seguidos a 60 fps fijos en el tramo más rápido de la flotación (~1,2 mm por cuadro). El control salió limpio: el mismo cuadro capturado dos veces da 0 píxeles distintos. Fuera de los bordes que se corren con la flotación cambian de 36 a 177 píxeles por par, y todo lo que se repite está dentro de las llamas de papel, que cambian de forma a propósito. En la losa, las hendiduras, las paredes y los bloques no cambia nada.
- **AC-7, costo por cuadro** (`MedirIslaRota`, solo del espejo, 300 cuadros a 60 fps por etapa):

  | | Sin isla rota (como antes) | Con isla rota |
  |---|---|---|
  | Media por cuadro, fase 2 | 0,009 ms | 0,14 ms |
  | Media por cuadro, 25 % | 0,009 ms | 0,19 ms |
  | Peor cuadro (se suelta un bloque) | ~0,5 ms | ~0,9 ms |
  | Pedidos de memoria por etapa | ~25 | 43 a 73 |

  - Los pedidos de memoria caen solo en los cuadros en que se suelta un bloque, 5 por etapa y una vez por partida. Los demás cuadros no piden memoria. El contador se comprobó con pedidos hechos a propósito.
  - La primera vez que se suelta un bloque en la sesión, ese cuadro tarda ~5 ms por la compilación JIT.
- **Copiado al proyecto real (2026-12-02):** los archivos de *Files* y el texto del README. Después, el espejo y el real solo difieren en `Editor/Espejo` (scripts propios del espejo) y en `Entorno_Abismo.prefab` (posiciones de un LineRenderer que recalculan las corridas en lote; no es parte de DAI-31). Al reabrirse, el editor compiló sin errores, importó la isla y pasó por Play sin excepciones.
- **AC-7, suite `Tools/PerformanceValidation`: pasa entera (2026-12-02, `ALL PASS`).** Antes no compilaba: desde el 24-11 no existe `LightBoots`, desde `2cbdd61` (28-11) faltaban `FillQuakeSlots` y `Relocate`, y desde el 30-11 `GrantDeathWard` pide la vida con la que se salva el héroe. Las dos primeras corridas fallaron ahí sin medir nada. Se puso al día con las reglas e interfaz actuales (`OverhealValidation.cs`, `PerformanceProbe.cs` y su `README.md`) y se le añadió la medición de la isla (`ValidateBrokenIsland`), con la malla final de 9946 vértices, 300 cuadros a paso fijo de 1/60 s y un límite de 1 ms de media, propuesto en la sesión y aprobado por Francisco:

  | Isla, malla final | Media por cuadro | Peor cuadro |
  |---|---|---|
  | Entera | 0,002 ms | 0,37 ms |
  | Fase 2 | 0,21 ms | 3,20 ms |
  | 25 % | 0,27 ms | 1,17 ms |

  - Es el costo de los scripts; no mide la GPU. Los límites de FPS de la suite solo comprueban que no se pase del tope: no detectan por sí solos una bajada.
  - La tabla de arriba (0,14 y 0,19 ms) es de la malla **anterior** a las ramas como hendiduras.
  - De camino encontró un fallo del juego ajeno a DAI-31, las cadenas a 30 FPS con «Ahorro en reposo»: va en DAI-46.

### Verificado en este proyecto (2026-12-02, ramas como hendiduras)

Tanda en batch sobre el proyecto real, con Unity cerrado:
- **Malla** (`IslaRotaBuilder.InstalarEnLote -rehacer`): 9946 vértices, 4252 triángulos, losa de 99,806 u², 0 avisos. Solo cambian la malla, las diez `Vfx_Grieta_Isla_*` y tres valores de geometría de `Isla.prefab`.
- **AC-8:** EditMode 309/309 en verde, con los dos tests nuevos de las ramas y los dos ajustados:
  - `MallaGrieta_EveryRibbonIncludingTheBranches_LiesAtTheBottomOfItsCrevice` (nuevo);
  - `Construir_EveryBranch_IsACreviceThatOpensWithItsCrack` (nuevo);
  - `Abrir_TipHalfway_OpensTheCreviceOnlyBehindTheTip` y el de las cintas de los bloques (ajustados).
- **Banco** (`VfxBanco.GrabarSinRegenerar`, `isla_fase2` con 44 cuadros e `isla_vida25` con 48): las ramas finas salen de su grieta como hendiduras de la malla, con el canto entintado y el carmesí al fondo donde son anchas. Ninguna queda pintada sobre la losa. Los «después» están junto a los «antes» en `production/qa/evidence/story-004-dai-31-isla-rota-en-3d/` (`despues_fase2.png`, `despues_vida25.png`).
- **Play** (`VfxPartida.Grabar`): 0 errores de ejecución, flotación ±0,15, el Juez a 0,0 cm de la isla, la fase 2 provocada y grabada.
- La corrida en Play volvió a guardar `Entorno_Abismo.prefab` (las posiciones del LineRenderer de `Cadena`). Quedó como en git.

---

## Dependencies

- Depends on: None (la etapa de grietas de `EscaladaJuez` ya existe; DAI-27 está Complete)
- Unlocks: None

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 8/8 passing (AC-1 a AC-5 confirmados por Francisco en el editor; AC-7 por la suite `ALL PASS`, solo mide scripts, no GPU)
**Deviations**: None. Out of scope for awareness: cambios sin commit de DAI-46 (cadenas) y de la suite
**Test Evidence**: `IslaRotaTests` + `EscaladaJuezTests` (EditMode 346/346); capturas en el comentario de cierre de DAI-31 (https://blackdoorstudios.atlassian.net/browse/DAI-31?focusedCommentId=10101); sello sin cambios al cerrar; sign-off en `story-004-dai-31-isla-rota-en-3d-evidence.md`
**Reviewed by**: self, no independent review

## Calls beyond the design
- Ramas: entran 14 de las 20; distancias mínimas 0,06 / 0,3 / 0,12 / 0,55 / 0,8 (`VfxVolumenBuilder`, `IslaRotaGeometria`) · kept 2026-12-02
- Roce aceptado de las hendiduras 0 y 1 con dos casillas de delante (0,054 y 0,079; tope 0,1 en `IslaRotaTests`) · kept 2026-12-02
