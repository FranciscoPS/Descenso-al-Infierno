# Story 003: DAI-40 — El Juez reparte sus golpes: el último golpeado cuenta la mitad

> **Epic**: Gameplay: carta del Juez (DAI-22)
> **Jira**: DAI-40 — https://blackdoorstudios.atlassian.net/browse/DAI-40 (Tarea)
> **Status**: Ready
> **Layer**: Feature
> **Type**: Logic
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-30

## Context

**GDD**: `design/game-brief.md`; en Confluence, *Turno del Jefe* (sección «Elección de objetivo del ataque básico»). Origen: feedback de Francisco del 2026-11-30, ticket DAI-40.
**Requirement**: n/a — rigor minimal, sin registro de requisitos

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.5f2, Built-in Render Pipeline | **Risk**: LOW (una regla de dominio; nada post-cutoff)
**Engine Notes**: none

**Control Manifest Rules (this layer)**:
- Required: el peso vive en `BossDefinition` (Inspector); la elección usa `IRandomSource` y se prueba en EditMode con azar fijo
- Forbidden: cambiar la elección de Encadenar, del Juicio Encadenado o del golpe al suelo; elegir en la vista
- Guardrail: `BossCycleTests`, `BossQuakeTests` y `CombatSessionFlowTests` siguen en verde

### Lo que pide Francisco (2026-11-30)

«Reducir la posibilidad de que el jefe le pegue dos veces al mismo; o sea, si ya le pegó a uno, que la probabilidad de que le vuelva a pegar al mismo aún exista y pueda pasar, pero dos de cada 6 veces, por ejemplo.»

Decisión del mismo día: **el último golpeado cuenta la mitad** que cada uno de los demás. Con 3 vivos repite 1 de cada 5 veces y con 2 vivos, 2 de cada 6. Hoy, con 3 vivos, ya repite 2 de cada 6: por eso se baja más.

### Estado actual

- `CombatSession.SelectRandomLivingHero` elige con la misma probabilidad entre los vivos (`_random.NextInclusive(0, living.Length - 1)`). Con 3 vivos repite 1/3 y con 2 vivos, 1/2.
- Encadenar usa `SelectRandomLivingHeroes(count)`, el Juicio Encadenado golpea a los encadenados y el golpe al suelo (`BossQuakeRule`) reparte casillas. Ninguno de los tres cambia.
- `BossDefinition` (`CombatData.cs`) tiene los valores del Juez editables en el Inspector.
- DAI-35 añade Chivo expiatorio, que fija el objetivo del próximo ataque normal y manda sobre esta regla.

---

## Acceptance Criteria

*Del ticket DAI-40 y la decisión de Francisco del 2026-11-30:*

- [ ] **AC-1 Peso**: en el ataque normal del Juez, el último golpeado pesa la mitad:
  - con 3 vivos, repite 1 de cada 5 veces;
  - con 2 vivos, 2 de cada 6;
  - con 1 vivo, siempre ese.
- [ ] **AC-2 Memoria**: "último golpeado" es el último héroe que recibió un ataque normal del Juez, aunque haya sido en un turno anterior. Si murió, todos pesan igual. Encadenar y el Juicio Encadenado no cambian la memoria.
- [ ] **AC-3 Sin cambios**: Encadenar, el Juicio Encadenado y el golpe al suelo eligen como hoy.
- [ ] **AC-4 Inspector**: el peso (0,5) se edita en `BossDefinition`. Con 1 se comporta como hoy.
- [ ] **AC-5 Tests**: tests EditMode con azar fijo para 3, 2 y 1 vivos, la memoria entre turnos, el último golpeado muerto y el peso 1.

---

## Implementation Notes

Propuesta de partida (la decide `/dev-story`):

1. **Dato.** `BossDefinition.repeatTargetWeight` (float, rango 0–1, 0,5), también en `DefaultCombatCatalog.asset` y en los valores por defecto.
2. **Memoria.** `CombatSession` guarda el último objetivo de un ataque normal al resolverlo (`ResolvePendingBossAction` con `BossActionKind.Attack`). Se olvida si ese héroe muere.
3. **Elección.** Pesos enteros, para seguir usando `IRandomSource.NextInclusive`: cada héroe pesa 100 y el último, `round(100 × peso)`. Se saca un número entre 0 y la suma − 1 y se busca a quién le toca. Con 0,5 y 3 vivos: 50/100/100, o sea 1 de cada 5.
4. **Orden.** Si hay un objetivo forzado (Chivo expiatorio, DAI-35), manda sobre el peso.
5. **README.** La línea «El ataque normal elige aleatoriamente un héroe vivo», en «El Juez».

---

## Out of Scope

- DAI-35: Chivo expiatorio (solo se deja el orden de prioridad).
- Que el Juez elija por amenaza, vida o posición: sigue siendo azar.

---

## Files

- Assets/DescensoCartas3D/Scripts/Combat/CombatSession.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatData.cs
- Assets/DescensoCartas3D/Scripts/Combat/CombatCatalog.cs
- Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset
- Assets/Tests/EditMode/Editor/CombatTestKit.cs
- Assets/Tests/EditMode/Editor/BossCycleTests.cs
- README.md

---

## QA Test Cases

N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above.

- **AC-1** (EditMode, azar guionizado): 3 vivos, el último golpeado es el Mago y los pesos son 50/100/100.
  - El número 0 o 49 elige al Mago; el 50 elige al primero de los otros; el 249, al último.
  - Con 2 vivos, de 0 a 49 es el Mago (50 de 150, o sea 2 de cada 6).
- **AC-2** (EditMode): el Juez golpea al Mago en el turno 1 y el Mago pesa la mitad en el turno 2. Si el Mago muere, todos pesan igual.
- **AC-4** (EditMode): con peso 1, la elección es la de hoy, con el mismo azar.

---

## Test Evidence

**Story Type**: Logic
**Required evidence**:
- Tests EditMode nuevos en verde, con `BossCycleTests` y el resto de la suite.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None
- Unlocks: None
