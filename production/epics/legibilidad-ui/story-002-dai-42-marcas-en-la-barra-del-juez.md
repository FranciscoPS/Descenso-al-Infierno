# Story 002: DAI-42 — Marcas de umbral en la barra de vida del Juez

> **Epic**: Legibilidad de la UI de combate (DAI-20)
> **Jira**: DAI-42 — https://blackdoorstudios.atlassian.net/browse/DAI-42 (Tarea)
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Ítems* (umbrales de recompensa) y *Turno del Jefe* (fases). Origen: feedback de Francisco del 2026-11-30, ticket DAI-42.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline, uGUI | **Risk**: LOW (placa existente; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: las marcas leen los umbrales de los datos (recompensas en el catálogo, fases en `BossPhaseDefinition`); colores editables en `PlacaEstadoJefe.prefab`
- Forbidden: copiar los porcentajes en la vista; apagar una marca antes de que la barra drene (la placa retiene la presentación)
- Guardrail: `RewardMilestoneTests` y `EscaladaJuezTests` siguen en verde

### Lo que pide Francisco (2026-11-30)

«Poner unas marcas o algo en la barra de vida del jefe para indicar que, si llegan a eso, ahí es donde le vamos a dar item, y su fase o demás; debería bastar con una barra o una flecha arriba o algo por el estilo.»

### Cambio de Francisco (2026-12-02, al ver la primera versión)

«No necesito que tenga iconos, deja las flechas y barras de color osea quita los íconos y lo demás esta bien»

Las marcas quedan sin icono: el color dice qué es cada una. AC-1, la línea *Required* y las notas 2 y 5 ya lo recogen. El ticket de Jira conserva el texto original.

### Estado actual

- La placa del Juez (`PlacaEstadoJefe.prefab`, componente `CombatStatusPlate`) tiene nombre, barra (`healthFill`) con el número encima, franja fantasma (`ghostFill`), chips y la fila de marcas.
- La placa retiene sus valores (`HoldPresentation`) hasta que el beat muestra el impacto, y entonces drena la barra.
- Umbrales de recompensa: 80/60/40/20 %, fijos en código (`BossRewardMilestoneTracker.Thresholds`). DAI-36 también los pasa a datos.
- Fases: `BossPhaseDefinition.threshold` (Veredicto final al 50 %).
- Pictogramas (`CombatVfxIcons`): el frasco identifica a los objetos y el triángulo de aviso, a las fases del Juez.

---

## Acceptance Criteria

*Del ticket DAI-42 y la decisión de Francisco del 2026-11-30:*

- [ ] **AC-1 Marcas**: sobre la barra del Juez hay una raya con una flecha encima en cada umbral, en su porcentaje exacto, sin icono (cambio del 2026-12-02):
  - recompensas: dorada;
  - fases: roja.
- [ ] **AC-2 Cruce**: cuando la barra drena por debajo de una marca, la marca se apaga a gris con un destello, a la vez que drena, no antes.
- [ ] **AC-3 Datos**: los umbrales de recompensa pasan del código al catálogo (editables en el Inspector; si DAI-36 ya lo hizo, se usa ese campo), y los de fase salen de `BossPhaseDefinition`. Cambiar un umbral mueve su marca.
- [ ] **AC-4 Coinciden**: si un umbral de recompensa coincide con uno de fase, las dos marcas van juntas y la de fase queda encima.
- [ ] **AC-5 Lectura**: las marcas se distinguen desde la cámara de juego y no tapan el número de vida ni los chips.
- [ ] **AC-6 Evidencia**: capturas retenidas, antes y después.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Datos.** Si DAI-36 no se hizo antes, el catálogo gana `rewardThresholds` y `BossRewardMilestoneTracker` lo lee. Así las dos historias comparten el mismo campo.
2. **Placa.** `CombatStatusPlate` gana un contenedor `thresholdMarks` sobre la barra y una plantilla de marca: raya y flecha (sin icono desde el 2026-12-02). Al enlazar con el Juez, crea una marca por umbral, en la x que corresponde a su porcentaje.
3. **Estado.** Cada marca se apaga cuando la vida *presentada* (no la del dominio) baja de su umbral, con el mismo drenaje que ya anima la barra.
4. **Prefab.** Editar `PlacaEstadoJefe.prefab` con el contenedor y la plantilla, colores en el Inspector.
5. **Icono.** Descartado por Francisco el 2026-12-02: las marcas no llevan icono. (El ticket dice «icono de carta» y aquí se proponía el frasco de los objetos.)
6. **README.** La línea de placas de nombre y vida.

---

## Out of Scope

- DAI-36: cuántos objetos se eligen por umbral.
- Marcar las etapas visuales de la isla (`EscaladaJuez`, 25 %): no dan recompensa ni cambian reglas.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/ThresholdMarks.cs (nuevo)
- Assets/DescensoCartas3D/Scripts/Combat/CombatStatusPlate.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCardStatusUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatRewardSystem.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatController.cs
- Assets/DescensoCartas3D/Resources/UI/PlacaEstadoJefe.prefab
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/Tests/EditMode/Editor/RewardMilestoneTests.cs
- Assets/Tests/EditMode/Editor/ThresholdMarkTests.cs (nuevo)
- README.md

Con cada archivo nuevo va su `.meta`.

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1/5** (Play Mode, cámara de juego): al empezar, la barra del Juez muestra 4 marcas doradas (80, 60, 40, 20 %) y 1 roja (50 %), y no tapan "1000/1000".
- **AC-2** (Play Mode): un golpe del 82 % al 78 %. La marca del 80 % se apaga cuando la barra pasa por ella, no cuando sale el número.
- **AC-3** (EditMode): con los umbrales del catálogo cambiados a 75/50/25, el tracker abre recompensas en esos tres y la placa crea tres marcas.

---

## Test Evidence

**Story Type**: UI
**Required evidence**:
- 2 capturas "antes" (la barra de hoy) y 2 "después" (las marcas al empezar y con una ya apagada), con la cámara de juego y un primer plano de la placa. Se suben al comentario de cierre de DAI-42.
- Sign-off en `production/qa/evidence/story-002-dai-42-marcas-en-la-barra-del-juez-evidence.md` y sello en `production/qa/evidence/story-002-dai-42-marcas-en-la-barra-del-juez/stamp.txt`. Las imágenes no se commitean.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None (comparte con `production/epics/dados-y-objetos/story-004-dai-36-dos-objetos-por-umbral.md` el paso de los umbrales a datos: lo hace la primera de las dos)
- Unlocks: None

---

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 6/6 passing (AC-5 confirmado por Francisco con la flecha de 20; AC-1 a AC-4 y AC-6 con tests EditMode, una partida en Play y capturas)
**Deviations**: `Prefabs/Entorno/Entorno_Abismo.prefab` está fuera de `## Files`: son 136 valores que Unity reescribe al correr la escena; quedó dentro del commit `d609cb5` y no es de esta historia. `CombatSession.cs`, `CombatController.cs`, `ThresholdMarks.cs` y `ThresholdMarkTests.cs` no estaban en la lista original; los autorizó Francisco el 2026-12-02 y ya están en `## Files`. El primer criterio del ticket de Jira decía «icono de carta» e «icono de aviso»: se corrigió el 2026-12-02 tras el cambio de Francisco (sin iconos). El código está en `d609cb5` («marks in life»), que no nombra DAI-42.
**Test Evidence**: capturas en el comentario de cierre de DAI-42 (ver `production/qa/evidence/story-002-dai-42-marcas-en-la-barra-del-juez-evidence.md`); 455 de 455 tests EditMode, con 12 nuevos (7 de `ThresholdMarkTests` y 5 de `RewardMilestoneTests`)
**Reviewed by**: self, no independent review (`unity-specialist` y `unity-ui-specialist` revisaron el uso de la API de Unity y de uGUI sobre la versión con iconos; no es la revisión de código del framework)

## Calls beyond the design
- Los umbrales de recompensa van de 1 a 99, sin repetidos y de mayor a menor; una lista vacía no da recompensas; se leen al crear el combate (`Scripts/Combat/CombatCatalog.cs`, `Scripts/Combat/CombatRewardSystem.cs`) · kept 2026-12-02
- Las marcas ya se ven en la preparación, antes de empezar el combate (`Scripts/Combat/CombatCardStatusUI.cs`) · kept 2026-12-02
- Si una recompensa y una fase coinciden, la flecha de la fase sube 14 unidades sobre la dorada y su raya se dibuja encima (`Resources/UI/PlacaEstadoJefe.prefab`, `separacionUmbrales`; `Scripts/Combat/ThresholdMarks.cs`) · kept 2026-12-02
- Una marca apagada sigue gris aunque el Juez se cure; solo un enlace nuevo de la placa la enciende, y si la barra empieza por debajo de un umbral sale gris sin destello (`Scripts/Combat/CombatCardStatusUI.cs`) · kept 2026-12-02
- El destello dura 0,8 s: de casi blanco a gris, con la flecha a 1,6 veces su tamaño (`Resources/UI/PlacaEstadoJefe.prefab`, sección «Marcas de umbral en la barra del Juez») · kept 2026-12-02
- Colores: dorado para recompensas, rojo para fases, gris para la marca cruzada y casi blanco para el destello (`Resources/UI/PlacaEstadoJefe.prefab`) · kept 2026-12-02
- La raya es corta: 5 de ancho, en el 26 % de arriba de la barra y con borde oscuro (`Resources/UI/PlacaEstadoJefe.prefab`, `UmbralPlantilla/Linea`) · kept 2026-12-02
- La flecha sale de `Belmont/Flecha.png`; apagada queda de un gris algo oliva (`Resources/UI/PlacaEstadoJefe.prefab`, `UmbralPlantilla/Flecha`) · kept 2026-12-02
- Las marcas no tienen tooltip al pasar el cursor (`Resources/UI/PlacaEstadoJefe.prefab`) · kept 2026-12-02
- Distribución de la placa del Juez: barra más baja (borde de arriba al 42 %, antes al 50 %), nombre más arriba (y 8, antes −1,5), número 4 unidades más abajo y chip de escudo más bajo; ese sitio se abrió para los iconos y se conservó (`Resources/UI/PlacaEstadoJefe.prefab`) · kept 2026-12-02
- La flecha mide 20×20 (unos 7 px a 1080p), tras comparar con una de 32 (`Resources/UI/PlacaEstadoJefe.prefab`, `UmbralPlantilla/Flecha`) · kept 2026-12-02
