# Story 001: DAI-9 — La carta del Juez muestra su arte en grande en la mesa

> **Epic**: Gameplay: carta del Juez (DAI-22)
> **Jira**: DAI-9 — https://blackdoorstudios.atlassian.net/browse/DAI-9 (Tarea)
> **Status**: Complete
> **Layer**: Feature
> **Type**: Visual/Feel
> **Estimate**: S
> **Build step**: core
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-19

## Context

**GDD**: `design/game-brief.md` (Features: «Combate de jefe por turnos… (El Juez)»; Build order, paso 0: pulido del combate existente, «carta del Juez»)
**Requirement**: `Brief MVP feature 1` — pulido del paso 0 del Build order (ticket DAI-9)

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2 | **Risk**: HIGH (fila de 6.3 LTS en `docs/engine-reference/unity/VERSION.md`)
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

### Lo que pide Francisco (2026-11-19)

- DAI-9 «Agregar la carta del Juez al gameplay» significa solo **cambiar la cara de la carta del Juez por su arte y que se vea en grande en la mesa**.
- El arte es el PNG que pegó en la sesión del 2026-11-19 (1500 × 2100, proporción 5:7): el Juez como esqueleto encapuchado con una balanza en una mano, señalando con la otra, sobre un fondo rojo y ocre con salpicaduras. Si ya no está a mano, pedírselo de nuevo.
- Decisiones del mismo día: la carta **conserva su tamaño actual** (1,6 × 2,2, ya la más grande de la mesa) y el arte va **dentro del marco** que tiene hoy (teal con filete dorado, de la historia 003).
- El arte de las cartas queda fuera de la regla de tonos sólidos del escenario (historia 003, DAI-24).

### Estado actual

- `Carta_Jefe.prefab` (instancia `Jefe` en `MesaAuto`): raíz con escala 1, `Cuerpo` (caja de 1,6 × 0,12 × 2,2) y la `Placa` (`PlacaEstadoJefe`). En la escena, el material de `Cuerpo` es `M_Altar` (shader `Descenso/Entorno/Pintado`): fondo carmesí, filete dorado y marco teal, sin imagen.
- Las cartas de los héroes (`Carta.prefab`) llevan un hijo `Image` con `SpriteRenderer` tumbado sobre la cara; `Card3D.cardImage` le asigna el sprite (`Assets/UI/Images/Golem_Art.png`, `Mago_Art.png`, `Ahorcado_Art.png`: import Sprite, 100 px por unidad, 2048 de tamaño máximo).
- El destello de golpe lo hace `CombatantVisualFx`: tiñe con `_Color` (MaterialPropertyBlock) todos los `Renderer` hijos de la carta.

---

## Acceptance Criteria

*Del ticket DAI-9 y las decisiones de Francisco del 2026-11-19:*

- [ ] Desde la cámara de juego (16:9, pose horneada en `MesaAuto`), la carta del Juez del centro de la mesa muestra su arte en grande: el Juez encapuchado con la balanza llena la cara de la carta dentro de su marco teal con filete dorado, sin deformarse (proporción 5:7), y la carta conserva su tamaño actual.
- [ ] El arte se ve nítido desde la cámara de juego, sin bordes transparentes ni recortes, importado como el de los héroes (`Assets/UI/Images/Juez_Art.png`, sprite).
- [ ] La placa del Juez (nombre, vida, escudo) sigue en su sitio y legible, y el arte no tapa casillas, braseros ni otras cartas.
- [ ] Al golpear al Juez, su destello se sigue viendo sobre el arte; las cartas de los héroes y el resto del escenario no cambian.
- [ ] El arte es un sprite asignable en el Inspector (cambiarlo es cambiar ese campo), sin rutas ni nombres en código; `BossCycleTests` y `CombatSessionFlowTests` siguen en verde.

---

## Implementation Notes

- Copiar el PNG a `Assets/UI/Images/Juez_Art.png` con el mismo import que `Golem_Art.png` (Sprite, 100 px por unidad, transparencia por alfa), con un tamaño máximo que lo deje nítido (el PNG mide 1500 × 2100).
- Seguir el patrón de `Carta.prefab`: un hijo con `SpriteRenderer` tumbado sobre la cara de `Cuerpo` en `Carta_Jefe.prefab`, encima del material y escalado al hueco interior del marco de `M_Altar`, de modo que el marco teal y el filete dorado queden alrededor. El hueco sale de los anchos de marco y filete de `Pintado.shader`.
- Cambiar el prefab, no la escena a mano. Evitar el z-fighting con la cara y comprobar que el arte se dibuja encima.
- `CombatantVisualFx` recoge todos los `Renderer` hijos, también un `SpriteRenderer`: comprobar que el destello tiñe el arte.
- Resultado: con `Sprites/Default` el destello apenas aclaraba el arte (el material solo multiplica la textura por `_Color`, así que solo oscurece), por lo que el hijo `Arte` usa el shader `Descenso/Entorno/ArteCarta` (tinte ×2 con 0,5 como neutro, la convención de `Pintado`) y el material `M_Arte_Juez`. Francisco lo aprobó el 2026-11-19.

---

## Out of Scope

- Las reglas del Juez (acciones n−1, cadenas, golpe cargado, fase Veredicto final): ya implementadas y cubiertas por `BossCycleTests`.
- Animar la carta del Juez, cambiar su placa o su tamaño.
- Las cartas de los héroes y el arte de otros jefes.

---

## Files

- Assets/UI/Images/Juez_Art.png
- Assets/UI/Images/Juez_Art.png.meta
- Assets/DescensoCartas3D/Prefabs/Carta_Jefe.prefab
- Assets/DescensoCartas3D/Shaders/Entorno/ArteCarta.shader
- Assets/DescensoCartas3D/Shaders/Entorno/ArteCarta.shader.meta
- Assets/DescensoCartas3D/Materials/Entorno/M_Arte_Juez.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Arte_Juez.mat.meta
- README.md

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Visual/Feel: la captura retenida no se exime en `qa.level: minimal`.*

**Story Type**: Visual/Feel
**Required evidence**:
- 2 capturas "antes" y 2 "después" con la misma cámara (cámara de juego y primer plano del `Jefe`), subidas al comentario de cierre de DAI-9; sign-off en `production/qa/evidence/story-001-dai-9-arte-de-la-carta-del-juez-evidence.md`; sello `production/qa/evidence/story-001-dai-9-arte-de-la-carta-del-juez/stamp.txt`. Las imágenes no se commitean (ver `Docs/guia-de-trabajo.md`, sección 9).

**Status**: [x] Retained and signed off 2026-11-19 (imágenes en Jira DAI-9)

---

## Dependencies

- Depends on: `production/epics/entorno-vfx/story-003-dai-24-tonos-solidos-sin-texturas.md` (Complete: dejó el marco de `M_Altar`)
- Unlocks: None

## Completion Notes
**Completed**: 2026-11-19
**Criteria**: 5/5 passing (Francisco confirmó AC-4; el destello se comprobó además con una captura que simula el pico del golpe)
**Deviations**: ADVISORY: el shader `ArteCarta` y el material `M_Arte_Juez` no estaban en la historia original: el material estándar de sprites no aclara con el destello y Francisco aprobó añadirlos. El arte del Juez no tiene mipmaps, igual que el de los héroes (puede titilar cuando lleguen los zooms de cámara de DAI-10 y DAI-17). El arte de los héroes sigue con `Sprites/Default` y con un golpe se oscurece un poco en vez de aclararse (anterior a esta historia; `ArteCarta` lo arreglaría, historia aparte). Unity añadió `cooldownText: {fileID: 0}` al prefab (valor por defecto, sin efecto). En el primer plano del Juez los bordes se desplazan un píxel entre el antes y el después (ajuste de encuadre de esa captura; desde la cámara de juego no cambia ningún píxel fuera de la carta). El README (línea de «Carta y jefe») se actualizó al cerrar. OUT OF SCOPE: ninguno.
**Test Evidence**: capturas en el comentario de cierre de DAI-9 (https://blackdoorstudios.atlassian.net/browse/DAI-9?focusedCommentId=10080), no en el repo; sign-off en `production/qa/evidence/story-001-dai-9-arte-de-la-carta-del-juez-evidence.md`; sello `production/qa/evidence/story-001-dai-9-arte-de-la-carta-del-juez/stamp.txt` (8 archivos, todos UNCHANGED); pruebas EditMode 43/43 sobre lo commiteado (espejo, 22:27)
**Reviewed by**: self, no independent review (revisión de motor de `unity-specialist` sobre prefab e importación y de `unity-shader-specialist` sobre `ArteCarta`: sin bloqueos tras añadir el shader; notas menores sin arreglar: línea de autor en la cabecera del shader, `[Gamma]` si se pasa a Linear y `m_MotionVectors`)

## Calls beyond the design
- Escala del arte 0,0832, ajustada al ancho del hueco: pisa unos 1,6 cm del filete dorado arriba y abajo (`Carta_Jefe.prefab`, hijo `Arte`) · kept 2026-11-19
- Arte 3 mm sobre la cara, rotado 90° en X, último hijo de la carta, orden de dibujo Default/0 (`Carta_Jefe.prefab`) · kept 2026-11-19
- Importación con tamaño máximo 4096 (los héroes usan 2048) para conservar 1500 × 2100, y sin mipmaps como los héroes (`Juez_Art.png.meta`) · kept 2026-11-19
- Shader `ArteCarta` (tinte ×2, 0,5 neutro, cola transparente, respaldo `Sprites/Default`) y material `M_Arte_Juez`; las cartas de los héroes siguen con el material estándar (`ArteCarta.shader`, `M_Arte_Juez.mat`) · kept 2026-11-19
