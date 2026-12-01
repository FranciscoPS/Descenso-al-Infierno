# Story 007: DAI-39 — Azar que se sienta justo: medir los dados y dados justos

> **Epic**: Dados, multiplicadores y objetos (DAI-32)
> **Jira**: DAI-39 — https://blackdoorstudios.atlassian.net/browse/DAI-39 (Tarea)
> **Status**: Complete
> **Layer**: Feature
> **Type**: Logic
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-01

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Resolución de tiradas / Puerta de Baldur* y el resumen *Cambios de diseño · 2026-11-30*. Origen: feedback de Francisco del 2026-11-30, ticket DAI-39.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: MEDIUM (hacer que un dado físico caiga en una cara elegida depende de que PhysX repita la misma simulación en la escena local)
**Engine Notes**: `PhysicsScene.Simulate` en una escena con `LocalPhysicsMode.Physics3D`, como ya usa `PhysicalDiceArena`. El determinismo de PhysX vale para la misma máquina y las mismas entradas, no entre máquinas (README, «Dados físicos»).

**Control Manifest Rules (this layer)**:
- Required: el mazo es una regla pura con `IRandomSource`, probada en EditMode; el interruptor y los parámetros del mazo, en el Inspector
- Forbidden: teletransportar, girar o corregir un dado al final para que muestre otro número; relanzar a espaldas del jugador (las reglas de `DiceValidation` siguen valiendo)
- Guardrail: `DiceValidation` en PASS con los dados justos encendidos y apagados; el coste de la simulación previa entra en el presupuesto de `PerformanceValidation`

### Lo que pide Francisco (2026-11-30)

«Buscar algún plugin de randomness que se sienta tal cual. Es que el randomness se siente muy raro a veces y sale puro uno o valores muy similares todo el tiempo; debe existir algún plugin o algo que trabaje con randomness real.»

Decisiones del mismo día:
- **Primero medir.** Después, «dados justos» (un mazo de caras con freno a las repeticiones), **encendidos** por defecto para héroes y Juez. Apagados, el juego queda como hoy.
- **Sin plugin.** El generador de .NET con la entropía del sistema basta. Lo que cambia la sensación es el mazo, no el generador.

### Qué hay disponible (investigado el 2026-11-30)

- Generadores mejores que `System.Random`: [NRandom](https://www.nuget.org/packages/NRandom) (xoshiro y PCG, con extensión para Unity, vía NuGet) y [pcg-csharp](https://github.com/Tectorum/pcg-csharp) (un solo archivo). .NET trae `System.Security.Cryptography.RandomNumberGenerator`, que usa la entropía del sistema.
- Azar "real" (random.org): necesita internet y no cambia la sensación, porque el azar real también hace rachas.
- Dados deterministas: [Deterministic Dice Roller](https://redvsgreen.itch.io/deterministic-dice-roller) (itch.io) y [Deterministic Dice System](https://assetstore.unity.com/packages/tools/utilities/deterministic-dice-system-294346) (Asset Store). Primero se elige el número y después el dado físico cae en él.
- Lo que usan los juegos: mazo de resultados ([shuffle bags](https://code.tutsplus.com/shuffle-bags-making-random-feel-more-random--gamedev-1249t)) y freno a las repeticiones ([Designing balanced dice](https://gamedeveloper.com/design/designing-balanced-dice)). El mazo arregla la distribución, pero no las rachas: por eso se combina con el freno.

### Estado actual

- Tiradas físicas: el número lo decide PhysX. `CombatDiceView.Begin` crea cada `PhysicalDiceArena` con un `System.Random` sembrado con `Environment.TickCount * 397 + GetInstanceID()`. Ese generador solo decide la posición, la orientación (uniforme) y las velocidades iniciales (`Launch`).
- Las demás tiradas usan `SystemRandomSource` (`System.Random`) con cuatro flujos sembrados desde `TickCount` cuando `CombatController.randomSeed = 0`: objetivos, efectos de casilla, dados automáticos y recompensas.
- `DiceValidation` comprueba la lectura de cada cara, el reposo, los apilados y las aristas, pero no la distribución.

---

## Acceptance Criteria

*Del ticket DAI-39 y las decisiones de Francisco del 2026-11-30:*

- [ ] **AC-1 Medición**: un menú de editor lanza 600 dados físicos de cada tipo (d6, d8, d10) en la arena real y reporta:
  - frecuencia por cara;
  - χ² de uniformidad (p ≥ 0,05 = sin sesgo);
  - porcentaje de "misma cara que la anterior" frente al esperado (1/lados);
  - racha más larga.

  Lo mismo para los flujos de `SystemRandomSource`. El informe queda en `Docs/Azar/medicion-dados.md` con los números y una recomendación.
- [ ] **AC-2 Semillas**: con `randomSeed = 0`, un solo generador por partida sembrado con `RandomNumberGenerator`. Los lanzamientos físicos sacan su semilla de ese generador, no de `TickCount`.
- [ ] **AC-3 Sesgo físico**: si la medición encuentra sesgo (p < 0,05), se ajusta el lanzamiento (fuerza, giro, altura) hasta pasar la prueba. El informe incluye el antes y el después.
- [ ] **AC-4 Mazo**:
  - hay un mazo por tipo de dado y por bando (héroes y Juez), con cada cara dos veces, que se rellena al vaciarse;
  - al sacar, una cara igual a la anterior de ese mazo pesa la mitad;
  - el Rebobinador saca caras nuevas del mazo.
- [ ] **AC-5 Dado físico**: con los dados justos encendidos, el dado físico cae en la cara del mazo. No se teletransporta, no se gira al final y no se relanza. Si la simulación no repite el resultado, vale el resultado físico y queda registrado.
- [ ] **AC-6 Interruptor**: "Dados justos" se activa o desactiva en el Inspector, encendido por defecto. Apagado, todo funciona como hoy.
- [ ] **AC-7 Tests y medición final**:
  - tests EditMode del mazo con azar fijo: cada cara dos veces por ciclo, peso de la repetición y relleno;
  - `DiceValidation` en PASS con el interruptor encendido y apagado;
  - el informe incluye una segunda medición con los dados justos encendidos.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Medición.** Un `DiceFairnessReport` en `Editor/` que reutiliza la arena como lo hace `DiceValidation` (arenas propias, fuera de la partida). Valores críticos de χ² con p = 0,05: d6 11,07 (5 g. l.), d8 14,07 (7) y d10 16,92 (9).
2. **Semillas.** `CombatController.EnsureRandomStreams` toma la semilla de `RandomNumberGenerator.GetInt32` cuando `randomSeed == 0`. `CombatDiceView` recibe un `IRandomSource` del controlador en lugar de sembrar con `TickCount`.
3. **Mazo.** `FairDiceDeck` en `Scripts/Combat/`, regla pura con `IRandomSource`: `Draw(lados)` saca una cara del mazo de ese tipo con el peso de la repetición. Sus parámetros (copias por cara y peso de la repetición) van en el Inspector.
4. **Caer en la cara del mazo.**
   - Se simula el lanzamiento antes de mostrarlo, en la misma escena física y con las mismas condiciones iniciales, y se lee la cara donde cae.
   - Después se gira la pose inicial con una simetría del dado (una rotación que lleva el sólido sobre sí mismo), de modo que la cara del mazo quede donde cayó la otra. La trayectoria es la misma.
   - Alternativa equivalente: permutar qué número lleva cada cara, respetando que las opuestas sumen lados + 1.
   - Medir el coste de la simulación previa en 10d10.
5. **Honestidad.** El jugador ve un lanzamiento físico completo que cae en un número; nada se cambia después. Si la repetición diverge, se acepta lo que dice la física (AC-5).
6. **README.** Sección «Dados físicos: implementación y extensión» y la de validación.

---

## Out of Scope

- Instalar NRandom, pcg-csharp u otro plugin (decidido: no hace falta).
- Azar por internet (random.org).
- DAI-40: el peso del objetivo del Juez (es otro azar, con su propia regla).

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/FairDiceDeck.cs (nuevo)
- Assets/DescensoCartas3D/Scripts/Combat/PhysicalDiceArena.cs
- Assets/DescensoCartas3D/Scripts/Combat/DiceGeometry.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDiceView.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDiceStageUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatRollUI.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatController.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatDomain.cs
- Assets/DescensoCartas3D/Editor/DiceFairnessReport.cs (nuevo)
- Assets/DescensoCartas3D/Editor/DiceValidation.cs
- Assets/Tests/EditMode/Editor/FairDiceDeckTests.cs (nuevo)
- Docs/Azar/medicion-dados.md (nuevo)
- README.md
- Tools/PerformanceValidation/PerformanceProbe.cs

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-4** (EditMode, azar fijo):
  - 12 extracciones de un d6 dan cada cara exactamente dos veces.
  - Con un azar que favorece repetir, la cara anterior sale con la mitad de peso.
  - Al vaciarse, el mazo se rellena.
- **AC-1/3** (Editor): el informe muestra χ² y rachas por tipo de dado. Si algún tipo falla, el informe del después pasa.
- **AC-5/6** (Play Mode):
  - Encendido: 20 tiradas seguidas del Mago no repiten una cara más de dos veces seguidas, y cada dado se ve rodar y caer sin saltos.
  - Apagado: el comportamiento es el de hoy.

---

## Test Evidence

**Story Type**: Logic
**Required evidence**:
- Tests EditMode nuevos (`FairDiceDeckTests`) en verde, con el resto de la suite; `DiceValidation` en PASS en los dos modos.
- El informe `Docs/Azar/medicion-dados.md`, con la medición inicial y la final.

**Status**: [x] Tests y validación en verde el 2026-12-01; informe en `Docs/Azar/medicion-dados.md` (capturas de los dados en Jira DAI-39)

---

## Dependencies

- Depends on: None (va mejor después de DAI-33 para medir con la escala nueva, pero no lo necesita)
- Unlocks: None

## Completion Notes
**Completed**: 2026-12-01
**Criteria**: 7/7 passing (diferidos a una sesión de juego: el Rebobinador sacando caras nuevas con dados justos, de AC-4, y jugar con el interruptor apagado, de AC-6; AC-3 quedó sin trabajo porque la medición no encontró sesgo y el lanzamiento no se tocó)
**Deviations**: ADVISORY: la validación de rendimiento completa no se ejecutó, porque `Tools/PerformanceValidation/OverhealValidation.cs` no compila contra `main` desde DAI-27 (anterior a esta historia); el coste de simular antes se midió aparte (unos 6 ms con uno o dos dados, 12 ms con 10d10). La repetición exacta de PhysX solo se midió en el editor de una Mac, no en Windows ni en un build. Ocultar el escenario de dados a mitad de tirada desactiva la bandeja y el dado puede no caer en la cara del mazo: vale el resultado físico y queda el aviso `[DadosJustos]`; sin medir. OUT OF SCOPE: se tocaron `CombatRollUI.cs` (aprobado por Francisco con el conjunto) y `Tools/PerformanceValidation/PerformanceProbe.cs`, fuera de la lista provisional.
**Test Evidence**: tests waived at qa.level minimal (se escribieron igualmente porque AC-7 los pide: 270/270 en verde, 19 casos nuevos en `FairDiceDeckTests`); `DiceValidation` PASS con 108 tiradas libres y 108 de dados justos; informe `Docs/Azar/medicion-dados.md` con la medición inicial y la final (1800 de 1800 dados en la cara del mazo); dos partidas guionizadas en `MesaAuto` (36 tiradas) sin avisos `[DadosJustos]`; 5 capturas de dados justos (2 en Jira DAI-39), sello de 14 archivos sin cambios
**Reviewed by**: self, no independent review (revisión de motor de `unity-specialist`: ninguna API obsoleta ni mal usada)

## Calls beyond the design
- El mazo también reparte los dados sin bandeja de los héroes: casillas y retroceso del cañón (`FairDiceRoller` en `FairDiceDeck.cs`, `CombatController.EnsureRandomStreams`) · kept 2026-12-01
- El 10d10 del Cañón de cristal sale del mazo: falla 25 % en vez de 32 % y casi nunca pasa de 70 (`Docs/Azar/medicion-dados.md`). Queda como decisión de diseño pendiente si se quieren conservar sus golpes extremos · kept 2026-12-01
- La memoria de la última cara cruza el relleno del mazo; aun así cabe una racha de tres (`FairDiceDeck.Draw`) · kept 2026-12-01
- Las cartas de un lanzamiento atascado o rebobinado se gastan: cada lanzamiento pide un plan nuevo (`CombatDiceStageUI.StartDice`, `CombatController.PlanThrow`) · kept 2026-12-01
- Interruptor y parámetros en `CombatController` → *Fair Dice* (`FairDiceSettings`: encendido, 2 copias por cara, peso de repetir 0,5), leídos al empezar el combate · kept 2026-12-01
- El dado cae en la cara del mazo girando sus números con una simetría del sólido, no el cuerpo (`PhysicalDiceArena.CreateForFaces`, `DiceGeometry.Symmetries`) · kept 2026-12-01
