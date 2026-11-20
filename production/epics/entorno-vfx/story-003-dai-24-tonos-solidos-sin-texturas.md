# Story 003: DAI-24 — El escenario en tonos sólidos, sin texturas, como las rocas

> **Epic**: Entorno y VFX de la mesa (DAI-19)
> **Jira**: DAI-24 — https://blackdoorstudios.atlassian.net/browse/DAI-24 (Tarea)
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Last Updated**: 2026-11-19

## Context

**GDD**: `design/game-brief.md` (Look and references; Keep: todo editable en el Inspector). Precedente directo: la historia 001 (DAI-6), que dejó las rocas flotantes y la raíz de la isla en dos tonos planos, sin textura y sin tinta entre caras.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A — rigor minimal, sin ADRs
**ADR Decision Summary**: n/a
**ADR Version**: n/a

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: MEDIUM
**Engine Notes**: shaders CG escritos a mano (Built-in), siguiendo `.claude/rules/shader-code.md`. Quitar texturas no añade pases ni coste: los shaders dejan de muestrear. Nada post-cutoff.

**Control Manifest Rules (this layer)**:
- Required: colores, cortes de tono y variedad en los materiales (Inspector); los builders crean lo que falte y conservan los materiales editados a mano
- Forbidden: texturas o dibujos nuevos en el escenario; colores incrustados en scripts fuera de los builders; recomponer `MesaAuto` o `Entorno_Abismo` a mano
- Guardrail: el estado de las casillas (lo escribe `BoardSlot`) y los destellos de la carta del Juez se siguen viendo; nada cambia en el arte de las cartas, la UI ni los VFX

### Lo que pide Francisco (2026-11-19)

"No me gustan los dibujos y texturas y demás que pusiste; prefiero que de momento todo sea como las rocas que pusimos, con diferentes colores que son sólidos pero con variedad. Quiero que todo el juego ahora sea así, sin texturas."

Decisiones del mismo día:
- **Alcance**: suelo de la mesa, ruinas y muro de la isla, casillas y carta del Juez, cielo y cadenas. No se tocan el arte de las cartas, la UI ni los VFX (llamas, partículas).
- **Suelo**: primero se probaron zonas de color sólido (anillos y losas en tonos planos); al verlas, Francisco pidió que el suelo donde se juega sea **de un solo color sólido**, "sin esos círculos y todo eso", igual que lo demás.
- **Malla del suelo**: `Losa_Plano` pasa a ser el polígono de 16 lados (lo aprobó Francisco tras la revisión de motor: el contorno de tinta no veía el recorte que hacía el shader).
- **Braseros y cristales** (`M_Hierro`, `M_Oro`, `M_Cristal`): como las rocas, solo la silueta entintada.
- **Variedad**: cada pieza sale un poco distinta según su posición, dentro de la paleta de su material; no un color fijo por tipo de pieza.

### Estado actual: qué lleva textura o dibujo

| Pieza | Material | Shader | Textura | Qué dibuja hoy |
|---|---|---|---|---|
| Suelo de la mesa (`Isla`) | `M_Losa` | `Descenso/Entorno/Losa` | `T_Losa` (2048) y `T_Losa_Emision` | Losas pintadas, grietas, manchas, roseta, anillo de runas; la máscara de emisión hace latir el sello cian y el borde dorado |
| Torres, arcos, muros, columnata, puente | `M_Ruina` | `PiedraCel` | `T_Sillares` | Sillares con grietas, tinta y filetes en cada arista |
| Muro de la isla | `M_Isla_Muro` | `PiedraCel` | `T_Sillares` | Igual que las ruinas |
| Casillas del tablero | `M_Casilla_Pintada` | `Descenso/Entorno/Casilla` | `T_Casilla` | Esquineras y rombo; el alfa de la textura es la incrustación que se enciende con el estado de `BoardSlot` |
| Cara de la carta del Juez (`Carta_Jefe`, instancia `Jefe`) | `M_Altar` | `Descenso/Entorno/Pintado` | `T_Altar` | Balanza y rombo dorados; el alfa es la máscara del brillo |
| Cielo del abismo | `M_Cielo_Abismo` | `CieloAbismo` | `T_Ruido` | Bancos de niebla recortados por ruido |
| Cadenas (`Cadena`) | `M_Cadena` | `LineaPintada` | `T_Cadena` | Eslabones en mosaico a lo largo de la línea |
| `MapModel` (override en `MesaAuto`) | `Map_Mat` | `Cel` | `MapModel_lambert1_BaseMap` | Por comprobar si se ve desde la cámara de juego |

Ya son sólidos y sirven de modelo: `M_Roca`, `M_Isla_Roca`, `M_Cristal` (`PiedraCel` sin textura), `M_Hierro`, `M_Oro`. `M_Roca` es la referencia: luz cenital y sombra en dos tonos, `_SinAristasDeTinta` activo, canto cian a 0.

---

## Acceptance Criteria

*De la petición de Francisco y sus decisiones del 2026-11-19:*

- [ ] Desde la cámara de juego (16:9, pose horneada en `MesaAuto`), ninguna pieza del escenario muestra textura ni dibujo: suelo, ruinas, muro de la isla, casillas, carta del Juez, cielo y cadenas se ven en tonos sólidos planos, sin grietas, manchas, sillares, runas, roseta, balanza ni eslabones dibujados.
- [ ] Las ruinas y el muro de la isla se ven como las rocas: dos tonos planos según la luz, sin tinta entre caras, solo la silueta entintada; la niebla del abismo se conserva.
- [ ] El suelo donde se juega es **de un solo color sólido**, igual que lo demás: sin anillos, bandas, losas, líneas ni dibujos; el suelo y el muro de la isla se leen como una sola pieza.
- [ ] **Variedad**: cada pieza (cada torre, arco, muro y roca) sale un poco distinta según su posición, dentro de la paleta de su material; cuánto varía es una propiedad del material, y a 0 todas salen iguales.
- [ ] Las casillas son losas sólidas con un marco de otro tono y siguen encendiéndose con el estado que escribe `BoardSlot` (reposo, válida, encima, especial), distinguibles desde la cámara de juego. La carta del Juez queda en tonos sólidos sin la balanza, y los destellos de golpe que el juego escribe en su `_Color` se siguen viendo.
- [ ] Todo se edita en el Inspector (colores, cortes y variedad en los materiales); los builders no pisan los materiales editados a mano y ningún script incrusta colores fuera de los builders. El arte de las cartas, la UI y los VFX no cambian, y la mesa no pierde fluidez.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story` con el especialista de shaders):

1. **Ruinas y muro de la isla**: `M_Ruina` y `M_Isla_Muro` pasan a `PiedraCel` sin textura y con `_SinAristasDeTinta`, como `M_Roca`, cada uno con su par de tonos. Sin cambio de malla.
2. **Variedad por pieza**: una propiedad nueva en `PiedraCel` (p. ej. `_VariacionPieza`) que desplaza el tono de cada objeto con una semilla sacada de su posición (`unity_ObjectToWorld`), como ya hace `LlamaPlana`. A 0, sin variedad. Mismo material para todas las piezas de un tipo.
3. **Suelo**: un solo color sólido. `M_Losa` usa `PiedraCel` con los mismos tonos que el muro de la isla, así la plataforma se lee como una pieza. La malla `Losa_Plano` es el polígono de 16 lados, para que el contorno de tinta vea el suelo. La primera versión (anillos y losas de color plano dibujados por `Losa.shader` en coordenadas polares) la descartó Francisco al verla; `Losa.shader` se borró al cerrar la historia (sigue en el historial de git).
4. **Casillas**: `Casilla` dibuja el marco y el hueco como zonas sólidas por UV (`_Hueco` ya existe) en lugar del alfa de `T_Casilla`; el color de estado de `BoardSlot` enciende el marco.
5. **Carta del Juez**: `Pintado` sin textura, con zonas sólidas (fondo y marco); el tinte ×2 de `_Color` se conserva para los destellos.
6. **Cielo**: `CieloAbismo` sin `T_Ruido`: el degradado y, si quedan, bancos y rayos en tonos planos sin ruido.
7. **Cadenas**: `LineaPintada` en tono sólido para `M_Cadena`, sin eslabones; `M_Cel_Linea_Apuntado` (VFX) no cambia.
8. **`MapModel`**: comprobar si se ve; si se ve, tonos sólidos.
9. Las texturas que queden sin uso (`T_Losa`, `T_Losa_Emision`, `T_Sillares`, `T_Casilla`, `T_Altar`, `T_Ruido`, `T_Cadena`) no se borran en esta historia: borrarlas se pregunta aparte.

---

## Out of Scope

- El arte de las cartas (`M_Carta_*`, retratos), la UI y los VFX (llamas de los braseros, partículas `CelParticula`, `M_Cel_Linea_Apuntado`).
- Cambiar mallas (salvo `Losa_Plano`, que pasa a ser el polígono del suelo con el visto bueno de Francisco) o la composición de `MesaAuto` y `Entorno_Abismo`.
- Borrar las texturas que queden sin uso.

---

## Files

- Assets/DescensoCartas3D/Shaders/Entorno/PiedraCel.shader
- Assets/DescensoCartas3D/Shaders/Entorno/Losa.shader
- Assets/DescensoCartas3D/Shaders/Entorno/Casilla.shader
- Assets/DescensoCartas3D/Shaders/Entorno/Pintado.shader
- Assets/DescensoCartas3D/Shaders/Entorno/CieloAbismo.shader
- Assets/DescensoCartas3D/Shaders/Entorno/CadenaSolida.shader
- Assets/DescensoCartas3D/Shaders/Entorno/CadenaSolida.shader.meta
- Assets/DescensoCartas3D/Editor/EntornoBuilder.cs
- Assets/DescensoCartas3D/Editor/MallaCel.cs
- Assets/DescensoCartas3D/Models/Generated/Entorno/Losa_Plano.asset
- Assets/DescensoCartas3D/Materials/Entorno/M_Ruina.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Isla_Muro.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Roca.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Losa.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Altar.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Casilla_Pintada.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Cadena.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Cielo_Abismo.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Hierro.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Oro.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Cristal.mat
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1/2/3**: escenario sin texturas
  - Setup: `MesaAuto`, Game View 16:9, Play Mode, sin mover la cámara
  - Verify: suelo de un solo color, ruinas y muro en dos tonos, cielo sin ruido, cadenas sólidas
  - Pass condition: no se ve ninguna grieta, sillar, runa, roseta ni dibujo en el escenario
- **AC-4**: variedad
  - Setup: mirar las torres y los arcos repetidos
  - Verify: piezas del mismo tipo salen en tonos un poco distintos; con la variación del material a 0 salen iguales
- **AC-5**: casillas y carta del Juez
  - Setup: Play Mode, arrastrar una carta sobre el tablero; golpear al Juez
  - Verify: las casillas se encienden con su estado (válida, encima, especial) y la carta del Juez destella
  - Pass condition: el tablero se lee igual que antes

---

## Test Evidence

*Visual/Feel: la captura retenida no se exime en `qa.level: minimal`.*

**Story Type**: Visual/Feel
**Required evidence**:
- 2 capturas "antes" y 2 "después" con la misma cámara (cámara de juego y un primer plano de ruinas y suelo), subidas al comentario de cierre de DAI-24; sign-off en `production/qa/evidence/story-003-dai-24-tonos-solidos-sin-texturas-evidence.md`; sello `production/qa/evidence/story-003-dai-24-tonos-solidos-sin-texturas/stamp.txt`. Las imágenes no se commitean (ver `Docs/guia-de-trabajo.md`, sección 9).

**Status**: [x] Retained and signed off 2026-11-19 (imágenes en Jira DAI-24)

---

## Dependencies

- Depends on: None (story-001 y story-002 están Complete)
- Unlocks: None

## Completion Notes
**Completed**: 2026-11-19
**Criteria**: 6/6 passing (Francisco confirmó AC-4, AC-5 y la fluidez de AC-6)
**Deviations**: ADVISORY: la historia pasó por una versión del suelo en zonas de color (anillos y losas) que Francisco descartó por un solo color sólido; la revisión de motor obligó a que la malla `Losa_Plano` sea el polígono del suelo (el contorno de tinta no veía el recorte por shader), cambio de malla que la historia dejaba fuera y que aprobó Francisco. Quedan seis texturas sin uso (`T_Losa`, `T_Losa_Emision`, `T_Sillares`, `T_Casilla`, `T_Altar`, `T_Ruido`): no se borraron porque el generador de arte (`Editor/Arte/`, menú Arte > Repintar todas) las vuelve a pintar y quitarlas pide tocar el catálogo de arte (historia aparte). `T_Cadena` sigue en uso por `M_Cel_Cadena` (VFX). `Losa.shader` se borró al cerrar (sigue en el historial de git). Cuatro constantes de ajuste fijas en los shaders (`BRILLO_MAS` y `BRILLO_MENOS` en `PiedraCel`, `BRILLO_CASILLA` y `GANANCIA_ENERGIA` en `Casilla`) no son propiedades del material. `BoardSlot` activa `_EMISSION` en el material compartido y ensucia `M_Casilla_Pintada.mat` en cada Play (anterior a esta historia). El README (seis filas del escenario) se actualizó al cerrar. OUT OF SCOPE: ninguno.
**Test Evidence**: capturas en el comentario de cierre de DAI-24 (https://blackdoorstudios.atlassian.net/browse/DAI-24?focusedCommentId=10079), no en el repo; sign-off en `production/qa/evidence/story-003-dai-24-tonos-solidos-sin-texturas-evidence.md`; sello `production/qa/evidence/story-003-dai-24-tonos-solidos-sin-texturas/stamp.txt` (21 archivos, todos UNCHANGED)
**Reviewed by**: self, no independent review (la revisión de motor de `unity-shader-specialist` encontró un fallo serio en el suelo y varios menores, todos corregidos; no midió coste)

## Calls beyond the design
- Suelo en el verde del muro de la isla (luz `6E9F7C`, sombra `3F6B57`, niebla 0.55, variedad 0.4; `EntornoBuilder.MaterialesSolidos`); se pierden el latido del sello cian y el borde dorado de la losa · kept 2026-11-19
- Variedad por pieza con semilla de la posición x,z: brillo de -35 % a +25 % y empuje hacia musgo, límites fijos en `PiedraCel.shader` y fuerza en `_VariacionPieza` (ruinas 0.6, muro 0.4, rocas 0.5, casillas 0.5) · kept 2026-11-19
- Ruinas en luz `4A8F86` y sombra `22595A` (`EntornoBuilder`) y «sin aristas de tinta» activo por defecto en `PiedraCel` · kept 2026-11-19
- Casillas con marco teal, hueco oscuro e incrustación fina que se enciende (`Casilla.shader`); carta del Juez con fondo carmesí, filete dorado y marco teal (`Pintado.shader`) · kept 2026-11-19
- Cielo en tres zonas planas (cortes 0.28 y 0.72) y rayos de borde duro, sin bancos de niebla ni deriva (`CieloAbismo.shader`) · kept 2026-11-19
- Cadenas con el shader nuevo `CadenaSolida` (tono plano con una franja de sombra del 40 %), para no tocar `LineaPintada`; salen finas y poco visibles · kept 2026-11-19
- Menú y método batch «Restablecer el escenario a tonos sólidos» (sobrescribe, con confirmación) en `EntornoBuilder.cs` · kept 2026-11-19
