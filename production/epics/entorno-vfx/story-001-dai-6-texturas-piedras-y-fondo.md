# Story 001: DAI-6 — Arreglar texturas de las piedras volando y del fondo del escenario

> **Epic**: Entorno y VFX de la mesa (DAI-19)
> **Jira**: DAI-6 — https://blackdoorstudios.atlassian.net/browse/DAI-6 (Error, prioridad Medium)
> **Status**: Ready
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

- [ ] Desde la cámara de juego (16:9, pose horneada en `MesaAuto`), en cada piedra flotante la textura sigue las caras del modelo: los bloques y la tinta de `T_Roca` quedan alineados con las aristas de cada cara y no hay saltos ni giros de la textura entre caras vecinas.
- [ ] El fondo (ruinas de `Ruinas_Lejos` y la raíz de la isla) deja de mostrar el mismo salto de proyección: sin bordes de textura ni cambios de orientación visibles en el encuadre de juego.
- [ ] Las piezas conservan el contorno de tinta, el sombreado en tres bandas, el canto cian y la niebla del abismo; en una captura "antes/después" solo cambia el acomodo de la textura.
- [ ] La corrección vive en el shader, las mallas generadas y los materiales, todos editables en el Inspector; el tamaño del mosaico sigue siendo un parámetro del material (`_Escala`) y ningún script incrusta colores, rutas o escalas nuevas.
- [ ] Los prefabs existentes (`Roca_A/B/C`, `Isla`, ruinas) toman el arreglo sin recomponer `Entorno_Abismo` a mano, y `git status` no muestra ningún asset modificado que no se quisiera tocar.

---

## Implementation Notes

Dos rutas; decidir al empezar `/dev-story` con una captura A/B de la misma cámara:

1. **UVs por cara en la malla (recomendada: hace literalmente lo que pide el ticket).**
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

*Candidatos; `/dev-story` reemplaza la lista con lo que realmente cambie:*

- Assets/DescensoCartas3D/Shaders/Entorno/PiedraCel.shader
- Assets/DescensoCartas3D/Editor/MallaCel.cs
- Assets/DescensoCartas3D/Editor/EntornoBuilder.cs (solo si hace falta un paso de regenerar mallas)
- Las mallas generadas `Roca_A`, `Roca_B`, `Roca_C`, `Isla` y las de las ruinas (misma ruta, mismo `.meta`)
- Assets/DescensoCartas3D/Materials/Entorno/ (`M_Roca`, `M_Isla_Roca`, `M_Ruina`: solo `_Escala` o el toggle nuevo)

---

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
- Capturas retenidas "antes" y "después" con la misma cámara en `production/qa/evidence/dai-6-texturas-piedras-y-fondo-antes.png` y `...-despues.png`, y la aprobación en `production/qa/evidence/dai-6-texturas-piedras-y-fondo-evidence.md`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None
- Unlocks: None
