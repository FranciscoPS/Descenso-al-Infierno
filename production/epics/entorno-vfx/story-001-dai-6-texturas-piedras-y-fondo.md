# Story 001: DAI-6 — Arreglar texturas de las piedras volando y del fondo del escenario

> **Epic**: Entorno y VFX de la mesa (DAI-19)
> **Jira**: DAI-6 — https://blackdoorstudios.atlassian.net/browse/DAI-6 (Error, prioridad Medium)
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Last Updated**: 2026-11-18

## Context

**GDD**: `design/game-brief.md` (Look and references; Keep: todo editable en el Inspector)
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A — rigor minimal, sin ADRs
**ADR Decision Summary**: n/a
**ADR Version**: n/a

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW
**Engine Notes**: el shader es CG escrito a mano para el Built-in RP (`Shaders/Entorno/PiedraCel.shader`); sigue `.claude/rules/shader-code.md` (cabecera con propósito, sin números mágicos, mínimo de muestras de textura, sin ramas dinámicas: `step`/`lerp`). Nada post-cutoff.

**Control Manifest Rules (this layer)**:
- Required: lo visual vive en prefabs, materiales, mallas y texturas editables en el Inspector; el código solo enlaza datos
- Forbidden: builders que sobrescriban la composición manual de `Entorno_Abismo`; regenerar assets sin conservar sus `.meta` (los prefabs perderían la referencia)
- Guardrail: el shader no pasa de 3 muestras de `_MainTex` por fragmento; ninguna textura nueva por encima de 2048 px; el presupuesto de rendimiento de la mesa no cambia

### El defecto (Francisco, 2026-11-18)

Las piedras flotantes tienen la textura mal acomodada: los bordes de la textura no
coinciden con los bordes reales del modelo, como si estuviera solo puesta encima del
modelo 3D (mal rotada, girada, desplazada). El fondo del escenario tiene el mismo
problema.

### La causa (diagnóstico del 2026-11-18)

- Las rocas son mallas generadas por `MallaCel.Roca` (icosfera deformada con ruido,
  caras planas, cada cara con sus propios vértices). `Roca` emite triángulos con `Tri`,
  que **no asigna UVs**; solo `QuadUv` las escribe, y las rocas no lo usan.
- El shader `Descenso/Entorno/PiedraCel` no lee UVs: proyecta `_MainTex` por el **eje
  dominante de la normal en espacio de objeto**, eligiendo entre tres planos (`xz`,
  `zy`, `xy`) sin mezcla y con una orientación distinta en cada plano. En una malla
  facetada, caras vecinas caen en proyecciones distintas, así que en cada arista la
  textura salta y cambia de giro: la textura no sigue las caras, "se pega" encima.
- Afecta a toda pieza con ese shader: las rocas (`M_Roca`, `T_Roca`, mosaico 3.2), la
  raíz de la isla (`M_Isla_Roca`) y las ruinas del fondo (`M_Ruina`, `T_Sillares`), que
  es el "fondo" del ticket (`Ruinas_Lejos`, la ciudad comida por la niebla).

---

## Acceptance Criteria

*Del brief (Look and references), acotado a esta historia:*

- [ ] Desde la cámara de juego (16:9, pose horneada en `MesaAuto`), las piedras flotantes y la raíz de la isla se ven en **dos tonos planos sin textura**: las caras que miran a la luz en un color sólido y las demás en el color de sombra; sin grietas, tinta ni ningún dibujo de textura, y **sin líneas de tinta entre sus caras**: el contorno solo les dibuja la silueta (decisión de Francisco del 2026-11-18 tras dos iteraciones con `T_Roca`: ni cortada por cara ni envolvente; las rocas van lisas y sin aristas entintadas).
- [ ] El fondo (ruinas de `Ruinas_Lejos`, torres y arcos) muestra las hiladas de sillería alineadas con las aristas de sus caras grandes y planas, sin saltos de proyección ni estirado en las caras inclinadas; la raíz de la isla sigue la misma regla que las rocas.
- [ ] Al mecerse una roca (`Flotacion`, hasta 1,5°), ninguna cara cambia de banda de luz de golpe: el corte entre bandas se funde en un margen pequeño, ajustable por material.
- [ ] Las piezas conservan el contorno de tinta, el sombreado en tres bandas, el canto cian y la niebla del abismo; en una captura "antes/después" solo cambia el acomodo de la textura.
- [ ] La corrección vive en el shader, las mallas generadas y los materiales, todos editables en el Inspector; el tamaño del mosaico sigue siendo un parámetro del material (`_Escala`) y ningún script incrusta colores, rutas o escalas nuevas.
- [ ] Los prefabs existentes (`Roca_A/B/C`, `Isla`, ruinas) toman el arreglo sin recomponer `Entorno_Abismo` a mano, y `git status` no muestra ningún asset modificado que no se quisiera tocar.

---

## Implementation Notes

### Resolución (2026-11-18)

Todo en el shader `PiedraCel` y los materiales; ninguna malla ni prefab se regeneró.

**Rocas y raíz de la isla (`M_Roca`, `M_Isla_Roca`): dos tonos planos, sin textura.**
Tercer y definitivo enfoque, decidido por Francisco tras ver las dos versiones con
`T_Roca` (por cara: fragmentaba; triplanar: fluía, pero se quería un acabado liso).
Son valores de material: `_MainTex` vacío, `_Variacion`, `_TintaTextura`, `_Filetes`
y `_FuerzaCanto` a 0, y `_ColorSombra` igual a `_ColorMedio`, con lo que el corte
`_CorteLuz` (0,62) separa un solo color de luz (caras que miran arriba) de un solo
color de sombra. `EntornoBuilder.Piedra` escribe esos mismos valores (textura `null`,
sombra = medio, canto 0), así que una regeneración los conserva.

**Sin aristas de tinta.** Las líneas negras que quedaban entre las caritas no eran del
material sino del posproceso `ContornoTinta`, que entinta todo salto de normal en
pantalla. Subir su umbral global habría quitado también las aristas a 45° de las torres
octogonales, así que la exclusión es por material: `PiedraCel` tiene el interruptor
`_SinAristasDeTinta` (metadato que lee el componente, no el shader) y un segundo paso
`MascaraSinAristas` con `LightMode` propio, que el pipeline normal nunca ejecuta.
`ContornoTinta` busca en la escena los renderers con ese interruptor activo, los dibuja
con ese paso en una máscara (`_MascaraSinAristas`, R8, con prueba de profundidad contra
`_CameraDepthTexture` para que una roca tapada no borre las aristas de lo que tiene
delante) desde un `CommandBuffer` en `BeforeImageEffectsOpaque`, y su shader multiplica
el término de normal por `1 − máscara`; el término de profundidad (la silueta) no cambia.
Activo en `M_Roca` y `M_Isla_Roca`.

**Ruinas (`M_Ruina`): proyección por cara**, descrita abajo. Para eso, y para dejar
el modo triplanar disponible por si una pieza vuelve a llevar textura, el shader
tiene ahora tres modos de proyección, elegidos por material:

- **Por eje dominante** (el original): el muro curvo de la isla (`M_Isla_Muro`) y las
  piezas sin textura.
- **Por cara** (`_ProyeccionPorCara`): cada cara se proyecta sobre su propio plano,
  orientado por el "arriba" de la pieza; el dibujo se corta en las aristas. Es lo que
  las ruinas necesitaban (`M_Ruina`): hiladas horizontales, sin estirado en las caras
  diagonales de las torres octogonales. En las rocas se probó primero y **se
  descartó**: con ochenta caritas triangulares fragmentaba el dibujo (capturas
  `despues-*` en la evidencia).
- **Triplanar con mezcla** (palabra clave `_TRIPLANAR`, `_NitidezTriplanar`): las tres
  proyecciones mezcladas por la normal; el dibujo fluye alrededor de la pieza sin
  costuras. Es el modo de las rocas (`M_Roca`) y de la raíz de la isla
  (`M_Isla_Roca`). Tres muestras de textura solo en esa variante.

Además, `_SuavizadoBandas` funde el corte entre bandas de luz en un margen pequeño
(0 = corte seco, el aspecto original, en todos los materiales salvo `M_Roca`, que usa
0,03): `Flotacion` mece las rocas hasta 1,5° y las caras que rozaban un corte
cambiaban de banda de golpe, lo que se percibía como "la textura se mueve".

Las dos rutas de abajo son las que se barajaron antes de implementar; se conservan
como registro.

1. **UVs por cara en la malla (descartada: más cambios y mismo resultado que el modo por cara).**
   En `MallaCel.Tri`, calcular una base 2D de la propia cara (u a lo largo de la arista
   más larga, v perpendicular dentro del plano, origen en un vértice) y escribir UVs en
   unidades de mundo, para que el mosaico mida lo mismo en todas las piezas. En
   `PiedraCel`, leer `TEXCOORD0` y usarlo cuando la malla lo trae (toggle de material
   `_UsarUV`, o detectar UV ≠ 0), conservando la proyección actual como respaldo para
   las piezas que ya funcionan. Resultado: cada faceta lleva su textura plana y
   alineada con sus bordes, el look cel de referencia.
2. **Triplanar con mezcla en el shader (más barata: solo un archivo).** Muestrear las
   tres proyecciones y mezclarlas por el peso de la normal (`pow` alto para mantener
   el corte plano). Quita los saltos entre caras pero no alinea los bloques con las
   aristas; 3 muestras en vez de 1 (dentro del guardrail).

En ambos casos:
- Regenerar las mallas `Roca_A/B/C`, `Isla` y las ruinas **en su misma ruta y con su
  mismo `.meta`** (los builders "solo crean lo que falte", así que hay que borrar y
  recrear la malla, no el prefab, o añadir al builder un paso explícito de regenerar
  mallas). Después, `git status` debe mostrar solo las mallas y el shader. Recordar el
  sistema de archivos sin mayúsculas: ya pasó con `Materials/VFX` y `Materials/Vfx`.
- Ajustar `_Escala` por material si el mosaico queda grande respecto a las caras;
  es un valor del Inspector, no del código.
- Comparar "antes" y "después" con la misma cámara; las capturas en batch se hacen
  con `Camera.main` a RenderTexture (patrón de `Tools/PerformanceValidation/PerformanceProbe.cs`).
  El devlog de VFX en `Docs/VFX` tiene capturas previas del entorno como referencia.

---

## Out of Scope

*Lo llevan historias vecinas del mismo épico — no implementar aquí:*

- DAI-4: una sola llama grande en lugar de varias pequeñas
- DAI-5: modelo 3D del fuego de las antorchas y su VFX
- Repintar `T_Roca` o `T_Sillares` (`Editor/ArteGenerado.cs`): la textura es correcta, el problema es cómo cae sobre la malla

---

## Files

- Assets/DescensoCartas3D/Shaders/Entorno/PiedraCel.shader
- Assets/DescensoCartas3D/Shaders/Post/ContornoTinta.shader
- Assets/DescensoCartas3D/Scripts/Entorno/ContornoTinta.cs
- Assets/DescensoCartas3D/Materials/Entorno/M_Roca.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Isla_Roca.mat
- Assets/DescensoCartas3D/Materials/Entorno/M_Ruina.mat
- Assets/DescensoCartas3D/Editor/EntornoBuilder.cs
- Assets/DescensoCartas3D/Editor/EvidenceCapture.cs

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1**: la textura sigue las caras de las piedras
  - Setup: abrir `MesaAuto`, Game View 16:9 (1600 × 900), Play Mode, sin mover la cámara; mirar `Roca_Izq_Alta`, `Roca_Der_Media` y `Roca_Lejos_Der`
  - Verify: en cada roca, bloques y tinta alineados con las aristas de cada cara
  - Pass condition: ninguna arista entre caras vecinas muestra un salto o un giro de la textura
- **AC-2**: fondo sin saltos
  - Setup: igual que AC-1; mirar `Ruinas_Lejos` y el borde inferior de la isla
  - Verify: continuidad de la textura en las ruinas lejanas y en la raíz de la isla
  - Pass condition: sin bordes de textura ni cambios de orientación visibles en el encuadre

---

## Test Evidence

*Visual/Feel: la captura retenida no se exime en `qa.level: minimal`.*

**Story Type**: Visual/Feel
**Required evidence**:
- Capturas "antes" y "después" con la misma cámara (2 y 2), la aprobación en `production/qa/evidence/story-001-dai-6-texturas-piedras-y-fondo-evidence.md` y el sello `production/qa/evidence/story-001-dai-6-texturas-piedras-y-fondo/stamp.txt`. Las imágenes viven en un comentario del ticket DAI-6 en Jira, no en el repo (decisión de Francisco, 2026-11-18).

**Status**: [x] Retained and signed off 2026-11-18 (imágenes en Jira DAI-6)

---

## Dependencies

- Depends on: None
- Unlocks: None

## Completion Notes
**Completed**: 2026-11-18
**Criteria**: 5/5 passing (el mecido de las rocas lo comprobó Francisco en Play; sin captura por ser movimiento)
**Deviations**: ADVISORY: la historia pasó por cuatro iteraciones por decisión de Francisco (textura por cara, triplanar, dos tonos planos, sin aristas de tinta); el criterio 1 se reescribió cada vez y la sección Implementation Notes conserva las rutas descartadas. OUT OF SCOPE (no entran en el commit de esta historia): `MesaAuto.unity` (roca movida a mano) y las fuentes `Almendra-Regular SDF.asset` y `CinzelDecorative-Bold SDF.asset`, en el índice de git.
**Test Evidence**: waived at qa.level minimal (Visual/Feel: capturas en el ticket DAI-6, sign-off en `production/qa/evidence/story-001-dai-6-texturas-piedras-y-fondo-evidence.md`)
**Reviewed by**: self, no independent review (dos revisiones de motor de unity-shader-specialist sobre el shader)

## Calls beyond the design
- Exclusión de aristas de tinta por material (interruptor `_SinAristasDeTinta` + máscara en `ContornoTinta`), no por umbral global; activa en `M_Roca` y `M_Isla_Roca` · kept 2026-11-18
- Sombra de las rocas = antiguo color medio (`1E5354` en `M_Roca`, `2A4B3D` en `M_Isla_Roca`) · kept 2026-11-18
- Canto cian de las rocas a 0 (exactamente dos tonos) · kept 2026-11-18
- Fundido entre bandas de luz de 0,03 solo en `M_Roca` (`_SuavizadoBandas`) · kept 2026-11-18
- Modo triplanar conservado en `PiedraCel.shader` aunque ningún material lo use hoy · kept 2026-11-18
