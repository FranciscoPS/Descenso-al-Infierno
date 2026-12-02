# Story 003: DAI-44 — Tooltip al pasar el puntero por las marcas y chips de las placas

> **Epic**: Legibilidad de la UI de combate (DAI-20)
> **Jira**: DAI-44 — https://blackdoorstudios.atlassian.net/browse/DAI-44 (Tarea)
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`; en Confluence, las páginas de casillas especiales, objetos y habilidades (de ahí sale cada marca). Origen: feedback de Francisco del 2026-12-02.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline, uGUI | **Risk**: LOW (placas existentes en canvas de mundo; el tooltip sigue el patrón de `SpecialSlotTooltipUI`; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: los textos de cada marca (nombre, qué hace, cuándo se gasta) se editan en el prefab del tooltip; el valor es el que muestra la placa en ese momento; el panel es una vista de `Resources/UI`, como `TooltipCasilla`
- Forbidden: textos para el jugador en el código; trabajo por cuadro con el puntero quieto; tapar o bloquear el clic en cartas, casillas o botones
- Guardrail: el tooltip de casillas sigue igual; `PerformanceValidation` sin regresión

### Lo que pide Francisco (2026-12-02)

«Cuando hagamos hover a los buffos o cosas acumuladas como el +6 o el −50 % y eso, que al hacer hover en esos te explique o dé descripción de justo qué son esos modificadores cada uno.»

Alcance decidido el mismo día: **todas** las marcas de las placas, más los chips de escudo y de recarga.

### Estado actual

Bajo cada placa (`CombatStatusPlate`, prefabs `PlacaEstadoHeroe` y `PlacaEstadoJefe`, canvas de mundo), `CombatCardStatusUI.RefreshEffectMarks` pinta una fila de marcas con pictograma y valor:

| Marca | Pictograma | Valor | De dónde sale | Qué hace (dominio) | Se gasta |
|---|---|---|---|---|---|
| Protección | estrella | — | objeto Fragmento de luz | un golpe que lo dejaría en 0 lo deja con vida e inmune el resto del turno | al salvarlo |
| Acción extra | rayo | +N | objeto Turno extra | N acciones principales más este turno | al usarlas; las que sobran, al acabar su turno |
| Pacto | espada | +N | habilidad Pacto Arcano de El Mago | +N a la tirada de su próximo ataque básico | en ese ataque |
| Bono de tirada | dado | ±N | casilla Potencia | ±N a su próxima tirada, de ataque o de habilidad | en esa tirada |
| Furia | llama | +X % | casilla Furia | suma al multiplicador de su próxima tirada | en esa tirada |
| Guardia | escudo | −X % | casilla Guardia | resta al multiplicador del próximo golpe del Juez contra él | cuando ese golpe le llega (si es inmune, la guarda) |
| Veneno (Juez) | dado | −N | objeto Una pizca de veneno | −N a la próxima tirada del Juez | en su siguiente acción con tirada |

A los lados de la vida van dos chips:
- **escudo**: la cantidad, que absorbe daño antes que la vida;
- **recarga**: los turnos que faltan para la habilidad (baja uno al empezar cada turno del héroe).

Ninguno tiene tooltip. Las casillas especiales sí: `SpecialSlotTooltipUI` con `Resources/UI/TooltipCasilla.prefab` (`SpecialSlotTooltipView`).

---

## Acceptance Criteria

*De la decisión de Francisco del 2026-12-02:*

- [x] **AC-1 Hover**: al pasar el puntero por cualquier marca de una placa (héroe o Juez), o por el chip de escudo o el de recarga, aparece junto al puntero un panel con el estilo de `TooltipCasilla`: nombre, valor actual, qué hace y cuándo se gasta. Al salir, desaparece.
- [x] **AC-2 Las nueve**: protección, acción extra, Pacto, bono de tirada, Furia, Guardia, veneno, escudo y recarga tienen cada una su texto. Las de porcentaje se leen como en la marca («+50 %»).
- [x] **AC-3 Valor vivo**: el valor del panel es el que muestra la marca, también con la placa retenida durante un beat. Si cambia con el panel abierto, el panel cambia.
- [x] **AC-4 Inspector**: el nombre, el «qué hace» y el «cuándo se gasta» de cada marca se editan en el prefab del tooltip, con un hueco para el valor. El código no lleva textos para el jugador.
- [x] **AC-5 Sin estorbo**:
  - el panel no tapa la marca y no sale de la pantalla;
  - no bloquea clics en cartas, casillas ni botones;
  - sobre una marca no aparece el tooltip de casilla.
- [x] **AC-6 Tests EditMode**: cada tipo de marca da su texto con su valor; el tipo de cada marca coincide con lo que pinta la placa.
- [x] **AC-7 Evidencia**: capturas retenidas, antes y después.

---

## Implementation Notes

Hecho el 2026-12-02:

1. **Qué marcas hay** (`StatusMarks`, nuevo). `StatusMarkKind` nombra las nueve. `Collect` da la lista de un combatiente con el valor de cada marca, y `Icon`, su pictograma. La placa pinta esa lista en vez de armarla ella.
2. **Valor vivo.** `CombatCardStatusUI.AddShownMarks` entrega al tooltip lo que la placa tiene pintado y dónde. Mientras la placa retiene un golpe, el panel dice el valor retenido. `MarksVersion` sube con cada cambio en pantalla y el panel abierto se vuelve a escribir.
3. **`StatusMarkTooltipUI`** (nuevo). Busca la marca bajo el puntero en las placas visibles y pone el panel junto al puntero, bajo la marca o encima si no cabe. Solo trabaja si se mueve el puntero, cambia el combate o cambia la placa que explica. Con el botón pulsado o sobre la interfaz no sale.
4. **Vista** `StatusMarkTooltipView` en `Resources/UI/TooltipMarca.prefab`, hecha desde `TooltipCasilla`:
   - lista `Marcas`: nombre, qué hace, cuándo se gasta y color de cada una, con `{valor}` donde va el número;
   - margen del texto mayor que en `TooltipCasilla`, donde los adornos de las esquinas pisan el título;
   - canvas propio con orden 115: sobre los valores flotantes (110) y bajo el detalle de carta (120). Sin raycasts.
5. **Un solo tooltip a la vez.** `CombatController.IsExplainingMark`: mientras se explica una marca callan el tooltip de la casilla y el panel de la carta. La carta sigue señalada y un clic la abre.
6. **Instalación** en `CombatController.Awake`, junto a `SpecialSlotTooltipUI`. `MesaAuto` no cambia. No hay entrada en `UIPrefabBuilder`: pondría textos para el jugador en el código.
7. **Captura.** `VfxPartida.GrabarMarcas` pone todas las marcas y chips a la vez y captura el tooltip de cada una; falla si alguna no se explica o si la interfaz la tapa.
8. **Guardia al «−100%»** (prueba de Francisco, 2026-12-02). Con dos Guardias entendió que no recibiría daño, y el golpe le quitó vida: el descuento es al multiplicador, con el mínimo ×1 de DAI-34, así que pega lo que marquen los dados. Decidió dejar la regla como estaba. Su texto dice «AL MULTIPLICADOR» en mayúsculas y la marca no pasa de «−100%» (`StatusMarks.Collect`).

---

## Out of Scope

- Tooltips en cartas, en la mano de objetos o en la intención del Juez.
- Cambiar pictogramas, colores u orden de las marcas.
- Táctil o mando.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/StatusMarks.cs (nuevo)
- Assets/DescensoCartas3D/Scripts/Combat/StatusMarkTooltipUI.cs (nuevo)
- Assets/DescensoCartas3D/Scripts/Combat/Vistas/StatusMarkTooltipView.cs (nuevo)
- Assets/DescensoCartas3D/Resources/UI/TooltipMarca.prefab (nuevo)
- Assets/DescensoCartas3D/Scripts/Combat/CombatCardStatusUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatController.cs
- Assets/DescensoCartas3D/Scripts/Combat/SpecialSlotTooltipUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatActionMenuUI.cs
- Assets/DescensoCartas3D/Scripts/GamePerformanceDiagnostics.cs (contador del tooltip)
- Assets/DescensoCartas3D/Editor/VfxPartida.cs
- Assets/DescensoCartas3D/Editor/BelmontBatch.cs
- Assets/Tests/EditMode/Editor/StatusMarkTooltipTests.cs (nuevo)
- Assets/Tests/EditMode/Editor/SpecialSlotTests.cs (un caso más)
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1/2/3** (Play, cámara de juego): un héroe con Furia y Guardia, otro con Pacto y un Fragmento de luz, el Juez con veneno, alguien con escudo y una habilidad en recarga. Hover en cada marca y chip: panel con su nombre, su valor y sus textos; al salir, nada.
- **AC-3**: con el panel abierto sobre el escudo, el Juez golpea: el valor del panel baja cuando baja el chip.
- **AC-5**: con el panel abierto se puede clicar la carta de debajo; en las placas de los bordes el panel no sale de la pantalla.
- **AC-6** (EditMode, `StatusMarkTooltipTests`, 36 casos):
  - `Collect_*`: qué marcas tiene cada combatiente, en qué orden y con qué valor; los caídos, ninguna.
  - `ShownMarks_OnTheRealPlate_MatchWhatThePlatePaints`: con la placa de verdad, tipo, valor y pictograma coinciden con lo pintado.
  - `ShownMarks_WhileABlowIsNotShownYet_KeepTheValueOnScreen` y `MarksVersion_WhenThePlateShowsTheBlow_…` (AC-3).
  - `Prefab_*` y `Compose_*`: un texto completo por tipo, con su valor puesto y sin huecos; el panel no recibe el puntero (AC-4, AC-5).
  - `PlacePanel_*`: en el centro, los bordes y las esquinas, el panel ni tapa la marca ni sale de la pantalla (AC-5).

---

## Test Evidence

**Story Type**: UI
**Required evidence**:
- 1 captura «antes» (las marcas, sin tooltip) y 2 «después» (el tooltip de una marca de héroe y el del veneno del Juez), con la cámara de juego. Se suben al comentario de cierre del ticket.
- Sign-off en `production/qa/evidence/story-003-dai-44-tooltips-de-las-marcas-evidence.md` y sello en `production/qa/evidence/story-003-dai-44-tooltips-de-las-marcas/stamp.txt`. Las imágenes no se commitean.

**Status** (2026-12-02, tanda en batch sobre este proyecto con Unity cerrado):
- EditMode, tras el ajuste de Guardia: 346 de 346 en verde (3 casos más del tope «−100%» y 1 en `SpecialSlotTests`: dos Guardias dejan el golpe en ×1).
- EditMode, antes de ese ajuste: 342 de 342 en verde, con los 33 nuevos. Con cuatro errores metidos a propósito (valor mal pintado, escudo leído antes de tiempo, panel encima de la marca, una marca sin texto) fallaron 8 de los 33; el código quedó restaurado byte a byte.
- Play: `VfxPartida.GrabarMarcas` explica las nueve clases y nada de la interfaz las tapa; `VfxPartida.Grabar` (partida guiada), 0 errores de ejecución.
- Sin probar con un ratón de verdad: en batch no hay puntero, así que el tooltip se abre llamando al mismo código con el centro de cada marca. El hover, el clic sobre la carta con el panel abierto y el cambio de valor con el panel abierto los prueba Francisco.
- `PerformanceValidation` (`Run.ps1`, 2026-12-02): la corrida normal y `-PlayerRulesOnly` pasan (`ALL PASS`); sin regresión.
- Capturas en `production/qa/evidence/story-003-dai-44-tooltips-de-las-marcas/`: `antes_marcas_sin_tooltip.png`, `despues_guardia.png` y `despues_veneno_del_juez.png`. El «antes» sale de la build nueva, sin puntero: la anterior no mostraba nada al pasar por las marcas.

---

## Dependencies

- Depends on: None
- Unlocks: None

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 7/7 passing (AC-1, AC-3 y AC-5 confirmados por Francisco en el editor)
**Deviations**: None. Out of scope for awareness: cambios sin commit de DAI-46 (cadenas), la suite y DAI-31
**Test Evidence**: `StatusMarkTooltipTests` (EditMode 346/346); capturas en el comentario de cierre de DAI-44 (https://blackdoorstudios.atlassian.net/browse/DAI-44?focusedCommentId=10100); sello sin cambios al cerrar; sign-off en `story-003-dai-44-tooltips-de-las-marcas-evidence.md`
**Reviewed by**: self, no independent review

## Calls beyond the design
- Textos de las nueve marcas en `Resources/UI/TooltipMarca.prefab` · kept 2026-12-02
- Panel junto al puntero (bajo la marca o encima si no cabe), canvas con orden 115 y mayor margen de texto que `TooltipCasilla` · kept 2026-12-02
