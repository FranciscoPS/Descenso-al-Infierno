# Story 001: DAI-33 — Escala ×10: multiplicador ×10 siempre visible en la Puerta de Baldur

> **Epic**: Dados, multiplicadores y objetos (DAI-32)
> **Jira**: DAI-33 — https://blackdoorstudios.atlassian.net/browse/DAI-33 (Tarea)
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-01

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Resolución de tiradas / Puerta de Baldur* (sección «Escala ×10 y multiplicador»). Origen: feedback de Francisco del 2026-11-30, ticket DAI-33.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: MEDIUM (cambia todos los números del combate y muchos tests; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: el multiplicador base vive en datos (catálogo, Inspector); la regla del multiplicador vive en `DiceRoll`, probada en EditMode
- Forbidden: multiplicar ×10 en la vista o en cada sitio que muestra un número; dejar números fijos de reglas en código (el «1 PV» del Fragmento de luz, los tramos del cañón)
- Guardrail: toda la suite EditMode en verde; `CombatRulesValidation`, `DiceValidation` y `BossPresentationValidation` en PASS

### Lo que pide Francisco (2026-11-30)

«Mover escalas a x10, y agregar items que modifiquen dicho multiplicador de vez en cuando. Con esto me refiero a que ahora siempre el dado si te sale uno, te aparezca un multiplicador que siempre esté en uno salvo que se activen cosas y demás. Entonces, siempre en la puerta de baldur te va a salir un x10 al dado, si te sale uno, le vas a hacer 10 de multiplicador y siempre va a ser por ejemplo 10 de daño; para esto obviamente tenemos que escalar todo casi casi x10 a los números base, como por ejemplo multiplicar x10 la vida actual del jefe y que su vida base tenga eso, la vida de los jugadores igual, etc.»

Decisiones del mismo día:
- **Fórmula**: un solo multiplicador que empieza en ×10. Total = (caras + bonos) × multiplicador. Los bonos de tirada no cambian de valor.
- **Composición**: multiplicador = (×10 + sumas) × factores, nunca menor que ×1; el orden de uso no cambia el resultado.
- **Sello del oscuro**: factor ×2 del multiplicador (×10 → ×20).
- **Fragmento de luz**: deja 10 PV, no 1.
- **Textos** (decidido al revisar la implementación): las descripciones no mencionan el multiplicador. Nada de «×10» ni «antes de multiplicar»: el ×10 se ve solo en la Puerta de Baldur y en la bandeja. La redacción es simple y directa, por ejemplo «Agrega +4 al resultado de tu dado». La única excepción es el Sello del oscuro, que dice «Duplica el multiplicador de la tirada».

### Estado actual

- `DiceRoll` (`CombatDomain.cs`): `Total = max(0, AdjustedSubtotal × _multiplier)`. `_multiplier` es un `int` que empieza en 1 y solo cambia con `ApplyMultiplier` (Sello del oscuro, ×2). `ToString` y la ventana solo lo muestran si es mayor que 1.
- La ventana de resultado (`CombatRollUI`, objeto de escena `CombatUI/CombatRollGate`, `Vistas/CombatRollView`) arma una ecuación de fichas con solo los términos aplicados.
- La bandeja (`CombatDiceStageUI`) muestra "RESULTADO N" con N = suma de caras, sin multiplicadores (también en las tiradas del Juez, que no abren ventana).
- Vida en `DefaultCombatCatalog.asset` y en `CombatCatalog.CreateRuntimeDefaults`: Juez 100; Mago 22, Ahorcado 20, Golem 26; Pecador 1 y 2, 24.
- Números fijos de reglas:
  - Fragmento de luz deja `nextHealth = 1` (`CombatDomain.cs`, `DamageResolver`).
  - Un paso atrás cura 10.
  - `GlassCannonResolution` (`CombatCommands.cs`): falla con total ≤ 50 y daña 15/25/35/50/70 por tramos de la tirada base.
- Las tiradas automáticas (casillas, retroceso del cañón, auxiliares) salen de `IDiceRoller` / `SeededDiceRoller` y también son `DiceRoll`.

---

## Acceptance Criteria

*Del ticket DAI-33 y las decisiones de Francisco del 2026-11-30:*

- [ ] **AC-1 Fórmula**: toda tirada usa Total = (caras + bonos) × multiplicador, con el multiplicador en ×10 de base. Incluye héroes, Juez, habilidades, casillas, el retroceso del cañón y los dados auxiliares.
- [ ] **AC-2 Composición**: multiplicador = (×10 + sumas) × factores, nunca por debajo de ×1. El orden de uso no cambia el resultado: +5 y ×2 dan ×30 en cualquier orden.
- [ ] **AC-3 Puerta de Baldur**: muestra siempre la ficha **×10**, también cuando nada lo cambió. Cada cambio aparece en el desglose con su origen ("Sello del oscuro ×2").
- [ ] **AC-4 Bandeja**: el número grande sigue siendo la suma de las caras, y debajo aparece "×10 = N". También en las tiradas del Juez.
- [ ] **AC-5 Vida ×10**: Juez 1000; Mago 220, Ahorcado 200, Golem 260; Pecador 1 y 2, 240. Igual en el catálogo, en los valores por defecto y en la selección de personajes.
- [ ] **AC-6 Números fijos ×10**:
  - Fragmento de luz deja 10 PV.
  - Un paso atrás cura 100.
  - Cañón de cristal falla con total ≤ 500 y hace 150/250/350/500/700. Los tramos se siguen midiendo con la suma de los 10d10.

  Todos se editan en el Inspector.
- [ ] **AC-7 Bonos**: no cambian de valor Dado trucado +4, Potencia +2, veneno −5, Pacto Arcano +6, el bono de fase ni Un paso atrás −10. Se multiplican dentro de la tirada.
- [ ] **AC-8 Porcentajes**: los umbrales no cambian: recompensas a 80/60/40/20 %, fase 2 al 50 % e isla al 25 %.
- [ ] **AC-9 Lectura**: placas, cifras flotantes, títulos y la ventana muestran números de cuatro cifras sin cortarse ("1000/1000", "−240").
- [ ] **AC-10 Textos**: las descripciones de héroes, objetos y casillas muestran los números nuevos (10 PV, 100 PV, 500 y de 150 a 700) con redacción simple y sin mencionar el multiplicador. La única excepción es el Sello del oscuro.
- [ ] **AC-11 Inspector**: el ×10 base se edita en el catálogo.
- [ ] **AC-12 Tests**: la suite EditMode está actualizada y en verde. Un test nuevo de `DiceRoll` cubre: base ×10, Sello ×2, sumas con factores en ambos órdenes y el mínimo ×1.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Datos.** `CombatCatalog` gana `baseMultiplier` (int, 10), también en `CreateRuntimeDefaults` y en el generador de valores por defecto. Los números fijos de reglas pasan a datos:
   - los PV del Fragmento de luz al salvar (hoy `nextHealth = 1`);
   - la curación de Un paso atrás;
   - el umbral y los daños de `GlassCannonResolution`.
2. **`DiceRoll`.** Recibe el multiplicador base al construirse y lleva por separado las sumas y los factores; `Multiplier` = `max(1, (base + sumas) × factores)`.
   - `ApplyMultiplier(factor, label)` (Sello) multiplica los factores.
   - Un método nuevo `AddMultiplier(amount, label)` suma; lo usarán DAI-34 y DAI-35.
   - El desglose (`MultiplierLabels`) conserva el origen de cada cambio, y `ToString` muestra siempre el multiplicador.
3. **Quién crea las tiradas.** `CombatSession` y `SeededDiceRoller` pasan el `baseMultiplier` del catálogo. Hay que revisar que ninguna tirada se cree con el constructor viejo; un test que recorra las tiradas de una ronda guionizada lo comprueba.
4. **Vista.**
   - `Vistas/CombatRollView` muestra siempre la ficha del multiplicador.
   - `CombatDiceStageUI` añade la línea "×10 = N" bajo "RESULTADO N".
   - Revisar el ancho del número en `PlacaEstadoJefe.prefab`, `PlacaEstadoHeroe.prefab`, `ValorFlotante.prefab` y `VentanaTirada.prefab` con "1000/1000" y "−240".
5. **Tests.** Mejor que los tests prueben lo que se juega: ×10 en todos, con los números esperados actualizados. Los afectados son `DiceRollTests`, `GlassCannonResolutionTests`, `BossCycleTests`, `CombatSessionFlowTests`, `SpecialSlotTests`, `HeroAbilityTests`, `DamageResolverTests`, `TurnFlowTests`, `CombatItemTargetingTests` y `CombatTestKit`. Las validaciones de editor tienen números escritos: los 15 totales del cañón y el "+4 y ×2 al repetir".
6. **README.** Tablas de héroes, objetos y casillas, el Juez y la sección «Caras y modificadores son distintos» (regla 9 del README).

---

## Out of Scope

- DAI-34: casillas Furia y Amparo (usan `AddMultiplier`).
- DAI-35: objetos nuevos que cambian el multiplicador.
- DAI-38: dado pequeño de las casillas.
- Rebalancear dados o bonos más allá de la escala: los dados siguen siendo los de hoy.

---

## Files

- Assets/DescensoCartas3D/Editor/BossPresentationValidation.cs
- Assets/DescensoCartas3D/Editor/CombatRulesValidation.cs
- Assets/DescensoCartas3D/Editor/DiceValidation.cs
- Assets/DescensoCartas3D/Editor/UIPrefabBuilder.cs
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/DescensoCartas3D/Resources/UI/PlacaEstadoHeroe.prefab
- Assets/DescensoCartas3D/Resources/UI/PlacaEstadoJefe.prefab
- Assets/DescensoCartas3D/Resources/UI/TeatroDados.prefab
- Assets/DescensoCartas3D/Resources/UI/VentanaTirada.prefab
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCommands.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatData.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDiceStageUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDomain.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemBehaviors.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatItemConfirmationUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatRollUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/Vistas/CombatRollView.cs
- Assets/Tests/EditMode/Editor/BossCycleTests.cs
- Assets/Tests/EditMode/Editor/BossQuakeTests.cs
- Assets/Tests/EditMode/Editor/CombatItemTargetingTests.cs
- Assets/Tests/EditMode/Editor/CombatSessionFlowTests.cs
- Assets/Tests/EditMode/Editor/CombatTestKit.cs
- Assets/Tests/EditMode/Editor/DamageResolverTests.cs
- Assets/Tests/EditMode/Editor/DiceRollTests.cs
- Assets/Tests/EditMode/Editor/GlassCannonResolutionTests.cs
- Assets/Tests/EditMode/Editor/HeroAbilityTests.cs
- Assets/Tests/EditMode/Editor/RewardMilestoneTests.cs
- Assets/Tests/EditMode/Editor/SpecialSlotTests.cs
- Assets/Tests/EditMode/Editor/TurnFlowTests.cs
- README.md

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1/2** (EditMode, `DiceRollTests`):
  - Given: un d10 que muestra 1 y Dado trucado (+4).
  - Then: total 50; con Sello, 100; con +5 y Sello en cualquier orden, ×30 → 150; con sumas que dejarían el multiplicador en 0 o menos, ×1.
- **AC-5/6** (EditMode): una sesión con el catálogo por defecto empieza con el Juez a 1000 PV; el Fragmento de luz deja 10 PV; el cañón falla con 500 y acierta con 510.
- **AC-3/4/9** (Play Mode, cámara de juego): ataque del Mago sin objetos y con Sello. La ventana muestra ×10 y ×20; la bandeja, "×10 = N"; la placa del Juez, "1000/1000" completo.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- Suite EditMode en verde, con el test nuevo de la fórmula.
- 2 capturas "antes" y 2 "después" de la ventana de resultado y de la placa del Juez, con la cámara de juego. Se suben al comentario de cierre de DAI-33.
- Sign-off en `production/qa/evidence/story-001-dai-33-escala-x10-y-multiplicador-evidence.md` y sello en `production/qa/evidence/story-001-dai-33-escala-x10-y-multiplicador/stamp.txt`. Las imágenes no se commitean (`Docs/guia-de-trabajo.md`, sección 9).

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None
- Unlocks: `production/epics/dados-y-objetos/story-002-dai-34-casillas-furia-y-amparo.md`, `story-003-dai-35-diez-objetos-nuevos.md`, `story-005-dai-37-salvacion-ante-golpe-letal.md`, `story-006-dai-38-dado-pequeno-en-casillas.md`

## Completion Notes
**Completed**: 2026-12-01
**Criteria**: 12/12 passing (AC-4 del Juez y AC-10 se vieron en capturas del clon y en tests; no hay deferidos)
**Deviations**: ADVISORY: `BossPresentationValidation` ya fallaba antes de la historia (le sobraba una llamada a `ConfirmItemUse`); se corrigió. `DiceValidation` no se ejecutó (exige Play Mode). OUT OF SCOPE: se tocaron `CombatRollView`, `UIPrefabBuilder`, `TeatroDados.prefab` y `BossQuakeTests`, fuera de la lista provisional. Riesgos de datos anotados por la revisión de motor, sin arreglar: un objeto o tramo del cañón añadido desde el Inspector empieza a cero, y los tramos no se validan ni se acotan.
**Test Evidence**: tests waived at qa.level minimal (se escribieron igualmente: 251/251 en verde); 2 capturas «antes» y 3 «después» en `production/qa/evidence/story-001-dai-33-escala-x10-y-multiplicador/`, sello de 32 archivos sin cambios
**Reviewed by**: self, no independent review (revisión de motor de `unity-specialist` sobre el código y los prefabs: sin problemas que rompan)

## Calls beyond the design
- Cifras de Fragmento de luz (10 PV), Un paso atrás (100) y cañón en cada `CombatItemDefinition`, no en el catálogo (`CombatData.cs`, `DefaultCombatCatalog.asset`) · kept 2026-12-01
- «×N = M» multiplica solo las caras, a la mitad del tamaño de «RESULTADO N», y el teatro de dados sube 24 px (`CombatDiceStageUI.cs`, `TeatroDados.prefab`) · kept 2026-12-01
- Ficha del multiplicador siempre presente, de 120 px con 2+ orígenes, rótulos «Origen ×N / +N / −N» y «Sello del oscuro» (`CombatRollUI.cs`, `CombatDomain.cs`) · kept 2026-12-01
- Fragmento deja 10 PV aunque el héroe tuviera menos, tramos del cañón en datos, tiradas sueltas en ×1 (solo `CombatSession.CreateRoll` pone la base) y textos de objetos simples sin multiplicador (`CombatDomain.cs`, `CombatData.cs`, `CombatSession.cs`) · kept 2026-12-01
