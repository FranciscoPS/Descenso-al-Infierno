# Story 001: DAI-6 — Arreglar texturas de las piedras volando y del fondo del escenario

> **Epic**: Entorno y VFX de la mesa (DAI-19)
> **Jira**: DAI-6 — https://blackdoorstudios.atlassian.net/browse/DAI-6 (Error, prioridad Medium)
> **Status**: Ready
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: S
> **Last Updated**: 2026-11-18

## Context

**GDD**: `design/game-brief.md` (Look and references; Keep: todo editable en el Inspector)
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A — rigor minimal, sin ADRs
**ADR Decision Summary**: n/a
**ADR Version**: n/a

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW
**Engine Notes**: materiales y texturas del Built-in RP; Shader Graph con target Built-In. Nada post-cutoff.

**Control Manifest Rules (this layer)**:
- Required: lo visual vive en prefabs, materiales y texturas editables en el Inspector; el código solo enlaza datos
- Forbidden: valores de look incrustados en código; builders que sobrescriban la composición manual de `Entorno_Abismo`
- Guardrail: sin texturas nuevas por encima de 2048 px ni materiales adicionales por piedra; el presupuesto de rendimiento de la mesa no cambia

Nota: el ticket de Jira no describe el defecto. Antes de tocar nada, confirmar con
Francisco qué se ve mal en las piedras flotantes y en el fondo (estiramiento, pixelado,
costuras, falta de entintado, material por defecto) y tomar la captura "antes".

---

## Acceptance Criteria

*Del brief (Look and references), acotado a esta historia:*

- [ ] Desde la cámara de juego (16:9, pose horneada en `MesaAuto`), las piedras flotantes de `Entorno_Abismo` muestran su textura pintada en tinta y tonos planos, sin estiramientos, costuras visibles ni material por defecto.
- [ ] El fondo del escenario (abismo y niebla) se ve continuo detrás de la isla, sin bordes de textura ni repetición evidente en el encuadre de juego.
- [ ] Las piedras y el fondo conservan el contorno de tinta y el sombreado en bandas del resto de la mesa: en una captura, no se distinguen como elementos de otro estilo.
- [ ] La corrección vive en assets (texturas, materiales, prefab) editables en el Inspector; ningún script contiene rutas, colores o escalas nuevas incrustadas.

---

## Implementation Notes

- Partir de `Prefabs/Entorno/Entorno_Abismo` y de los materiales/texturas que referencia; README, sección "Identidad visual (Castlevania: Belmont's Curse)" explica cómo está hecho el entorno y qué herramienta de menú crea lo que falte.
- Si la textura se genera con las herramientas de `Editor/Arte`, regenerar en una carpeta propia: el sistema de archivos no distingue mayúsculas y un builder ya sobrescribió `Materials/VFX/M_VFX_Ojos.mat` por `Materials/Vfx/M_Vfx_Ojos.mat`. Tras cualquier builder, `git status` no debe mostrar ningún asset modificado que no se quisiera tocar.
- Comparar "antes" y "después" con la misma cámara; las capturas en batch se hacen con `Camera.main` a RenderTexture (patrón de `Tools/PerformanceValidation/PerformanceProbe.cs`).

---

## Out of Scope

*Lo llevan historias vecinas del mismo épico — no implementar aquí:*

- DAI-4: una sola llama grande en lugar de varias pequeñas
- DAI-5: modelo 3D del fuego de las antorchas y su VFX

---

## Files

*Candidatos; `/dev-story` reemplaza la lista con lo que realmente cambie:*

- Assets/DescensoCartas3D/Prefabs/Entorno/Entorno_Abismo.prefab
- Assets/DescensoCartas3D/Materials/ (materiales de piedras y fondo)
- Assets/DescensoCartas3D/Textures/ (texturas de piedras y fondo)

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1**: piedras con textura correcta
  - Setup: abrir `MesaAuto`, Game View 16:9 (1600 × 900), Play Mode, sin mover la cámara
  - Verify: cada piedra flotante visible muestra tinta y tonos planos sin estiramiento ni costuras
  - Pass condition: ninguna piedra se ve con material por defecto, textura estirada o costura visible
- **AC-2**: fondo continuo
  - Setup: igual que AC-1
  - Verify: el abismo y la niebla detrás de la isla
  - Pass condition: sin bordes de textura ni patrón repetido visible en el encuadre

---

## Test Evidence

*Visual/Feel: la captura retenida no se exime en `qa.level: minimal`.*

**Story Type**: Visual/Feel
**Required evidence**:
- Captura retenida en `production/qa/evidence/dai-6-texturas-piedras-y-fondo.png` (después) junto a la captura "antes", y la aprobación en `production/qa/evidence/dai-6-texturas-piedras-y-fondo-evidence.md`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None
- Unlocks: None
