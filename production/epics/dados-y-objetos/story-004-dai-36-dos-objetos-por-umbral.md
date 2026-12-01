# Story 004: DAI-36 — En cada umbral se eligen dos objetos: uno de tres y otro de tres nuevos

> **Epic**: Dados, multiplicadores y objetos (DAI-32)
> **Jira**: DAI-36 — https://blackdoorstudios.atlassian.net/browse/DAI-36 (Tarea)
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-30

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Ítems* (sección «Recompensas por umbral»). Origen: feedback de Francisco del 2026-11-30, ticket DAI-36.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW (sistema de recompensas existente; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: umbrales, elecciones por umbral y cartas por oferta en datos (Inspector); la regla en `CombatRewardSystem`, probada en EditMode con azar fijo
- Forbidden: dejar los umbrales en código; abrir ofertas tras un golpe letal
- Guardrail: `RewardMilestoneTests` y `CombatSessionFlowTests` siguen en verde

### Lo que pide Francisco (2026-11-30)

«Que en lugar de agregar una carta por threshold, que te dé a escoger dos items.» Y al preguntarle cómo: «Escoges una de tres y luego te salen otras 3 opciones nuevas y escoges una de esas 3.»

### Estado actual

- `BossRewardMilestoneTracker` (`CombatRewardSystem.cs`) tiene los umbrales fijos en código (`Thresholds = { 80, 60, 40, 20 }`). Por cada umbral cruzado se abre una oferta `ChooseOne` de 3 cartas (`ItemRewardOfferGenerator.Create`).
- Si un golpe cruza varios umbrales, las ofertas se encolan. Un golpe letal termina el combate sin abrirlas.
- El generador excluye los tipos ya adquiridos en la partida. Con 8 tipos, al último umbral casi no quedan candidatos.
- Las tres elecciones iniciales usan `CreateInitial(excluded, step, total)`, con título por paso. No cambian.
- Vista: `CombatItemOfferUI`, `Vistas/CombatItemOfferView`, `Resources/UI/OfertaObjetos.prefab`.

---

## Acceptance Criteria

*Del ticket DAI-36 y la respuesta de Francisco del 2026-11-30:*

- [ ] **AC-1 Dos ofertas**: cada umbral abre dos ofertas seguidas de 1 entre 3. La segunda no repite ninguna de las tres cartas de la primera (ni la elegida ni las descartadas) ni objetos ya adquiridos.
- [ ] **AC-2 Título**: cada oferta dice cuál es ("RECOMPENSA 80 % · 1 DE 2", "2 DE 2"), como las elecciones del inicio.
- [ ] **AC-3 Pocos candidatos**: si quedan menos de tres, se ofrecen los que haya. Si no queda ninguno, la oferta se salta sin bloquear el combate.
- [ ] **AC-4 Cola**: un golpe que cruza dos umbrales encola cuatro ofertas, en orden de umbral. Un golpe letal sigue sin abrirlas.
- [ ] **AC-5 Inspector**: los umbrales, las elecciones por umbral (2) y las cartas por oferta (3) se editan en el catálogo. DAI-42 lee los mismos umbrales.
- [ ] **AC-6 Tests**: tests EditMode de dos ofertas por umbral, sin repetir cartas ni objetos adquiridos, con pocos candidatos y con dos umbrales en un golpe. `RewardMilestoneTests` sigue en verde.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Datos.** El catálogo (o `BossDefinition`, si se prefiere por jefe) gana:
   - `rewardThresholds` (80, 60, 40, 20);
   - `rewardPicksPerThreshold` (2);
   - `rewardOptionsPerOffer` (3).

   `BossRewardMilestoneTracker` los recibe en lugar de la constante. Si DAI-42 se hace antes, ya habrá movido los umbrales: reutilizar ese campo.
2. **Generador.** Por cada umbral se crean `picks` ofertas. Cada una excluye los tipos adquiridos y las cartas mostradas en las ofertas anteriores del mismo umbral. Se pueden usar `sequenceStep` y `sequenceTotal`, que ya existen para las elecciones iniciales.
3. **Cola.** Encolar las dos ofertas de cada umbral en el mismo sitio donde hoy se encola una. Una oferta sin candidatos no se encola.
4. **Vista.** Solo cambia el título, que ya se arma con el paso de la secuencia (`ItemRewardOffer.Title`).
5. **README.** Párrafo de «Objetos y recompensas».

---

## Out of Scope

- Las tres elecciones del inicio de la partida: siguen igual.
- DAI-35: los objetos nuevos que hacen falta para que no se acaben las cartas.
- DAI-41: esconder la oferta con su [X].

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/CombatRewardSystem.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatData.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatController.cs
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/Tests/EditMode/Editor/RewardMilestoneTests.cs
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1/2** (EditMode, azar fijo): el Juez cruza el 80 %. Se encolan dos ofertas: la primera tiene 3 cartas, y la segunda 3 distintas de esas y de las adquiridas. Los títulos dicen "1 DE 2" y "2 DE 2".
- **AC-3** (EditMode): un conjunto de 4 objetos sin adquirir da una primera oferta de 3 y una segunda de 1. Con 3 objetos, la segunda se salta.
- **AC-4** (EditMode): un golpe del 81 % al 59 % encola cuatro ofertas (80 y 60). Un golpe letal no encola ninguna.
- **Play Mode**: al cruzar el 80 % aparecen dos ofertas seguidas y la mano gana dos cartas.

---

## Test Evidence

**Story Type**: Integration
**Required evidence**:
- Tests EditMode en verde, con el resto de la suite.
- Captura de la segunda oferta de un umbral ("2 DE 2"), subida al comentario de cierre de DAI-36.
- Sign-off en `production/qa/evidence/story-004-dai-36-dos-objetos-por-umbral-evidence.md` y sello en `production/qa/evidence/story-004-dai-36-dos-objetos-por-umbral/stamp.txt`. Las imágenes no se commitean.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/dados-y-objetos/story-003-dai-35-diez-objetos-nuevos.md` (sin los 18 objetos, las ofertas se quedan cortas)
- Unlocks: None
