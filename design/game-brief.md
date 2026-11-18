# Game Brief: Descenso al Infierno

<!-- Resumen de una página derivado del GDD de Confluence (espacio DAI, exportado el
2026-11-18) y del README. Confluence es la fuente de verdad del diseño; este brief es lo
que el framework exige a `rigor: minimal` antes de la primera historia. Los encabezados
van en inglés por la plantilla; el contenido en español. Marcas: *(inferred (strong))* lo
deducido del GDD o del código, *(guessed)* lo supuesto, *(provisional)* lo pendiente de
decidir. Aprobado por Francisco el 2026-11-18. -->

## In your words
Un juego de combate estratégico con cartas y dados, en el que el jugador desciende a través de los 9 círculos del infierno inspirados en "La Divina Comedia" de Dante Alighieri. Durante el recorrido, el jugador deberá obtener ítems, héroes y habilidades para fortalecer su estrategia para enfrentar a los poderosos jefes que custodian cada nivel del inframundo y llegar hasta el último nivel donde yace su combate final. (GDD, Confluence DAI, "High concept document")

**Pitch:** Descenso al Infierno es un videojuego deck builder, boss rush con combate por dados inspirado en el Infierno de Dante.

**Genre:** Deck builder, boss rush, roguelite (con sistemas de RPG táctico).

**Controls:** Ratón: clic izquierdo selecciona y confirma, arrastrar coloca cartas, Escape o clic derecho cancela. Teclado/ratón en PC, vista 16:9.

**Question:** ¿El posicionamiento en los grids y los ítems que corrigen la tirada hacen que un combate de jefe sea tenso y legible durante 15 minutos? *(inferred (strong))*

**Hooks:** Grids con casillas especiales que cambian cada ronda; tirada pausada estilo Baldur donde los ítems manipulan el dado; jefes con fases, pasivas por vida y mecánicas propias de su círculo.

## Look and references
- Look: isla flotante pintada con tinta y tonos planos sobre un abismo de niebla; 3D sombreado en bandas con contorno de tinta; VFX de partículas por capas dibujadas como animación cel (tres tonos y tinta, erosión en vez de fundido); gótico, colores muy saturados; cada círculo con paleta y ambientación propia.
- References: Castlevania: Belmont's Curse (entintado y VFX), Baldur's Gate 3 (la ventana de resolución de tirada), La Divina Comedia (tema, no adaptación fiel).
- View: 3D · Camera: fija, inclinada 55°, FOV 36°, encuadre 16:9 sobre el tablero; solo se sacude en impactos.

## First minute
El jugador escoge 3 héroes de la lista (cada uno con dado, velocidad y habilidad). Aparece el círculo 1, se revela al jefe y puede leer su habilidad y pasivas. Coloca las cartas en las casillas (poliominós aleatorios) sin límite de tiempo, pulsa READY y elige 3 ítems, uno de cada tres. El héroe más veloz ataca: persiana, dados físicos, ventana de resultado; usa un ítem para corregir una tirada mala, acepta, y el impacto drena la vida del jefe.

## Challenge
Desde el primer combate el jefe actúa n−1 veces por turno (mínimo 1), encadena a un héroe cada 3 turnos y le descarga un golpe garantizado; al 50 % de vida cambia de fase y endurece sus dados. Si mueren los tres héroes la partida se reinicia por completo. Cada círculo es más difícil que el anterior: pasivas más invasivas y casillas de doble filo; a cambio el jugador llega con más ítems y curación parcial.

## Core loop
- Colocar y mover héroes en los grids para aprovechar casillas especiales y sinergias → atacar o usar habilidad con dados → corregir la tirada con ítems.
- El jefe responde con sus acciones, cadenas y fases; cada 20 % de vida que pierde ofrece un ítem.
- Derrotarlo da 3+ ítems y curación parcial → siguiente círculo, más difícil, con un jefe de su pool.

## Goal & fail state
- Derrotar al jefe de cada uno de los 9 círculos hasta el combate final.
- Fallo: mueren los tres héroes → reinicio completo de la partida (roguelite). Una sesión se siente completa al caer un jefe.

## Features
- [x] Combate de jefe por turnos: dados físicos d6/d8/d10, iniciativa por velocidad, acciones n−1, fases, cadenas y golpe cargado (El Juez)
- [x] Tablero de tres secciones con poliominós 3×2 y casillas especiales que se consumen (Potencia, Restauración, Baluarte)
- [x] Tirada estilo Baldur con 8 objetos que manipulan el resultado y ofertas por umbral de vida
- [ ] Selección inicial de 3 héroes de un catálogo (meta: 8 héroes con dado y habilidad propios)
- [ ] Progresión por los 9 círculos: pool de jefes por círculo, recompensas y curación entre círculos, reinicio completo al perder
- [ ] Contenido: 3 jefes por círculo con habilidad, 3 pasivas por fase y escenario propio; 12 ítems; narrativa del torneo de Lucifer
- [ ] Casillas y grids por círculo: efectos nuevos cada ronda, doble filo, efectos de área por grid

## Your systems
- combate de jefe por turnos · in the slice
- tablero, grids y casillas especiales · in the slice
- dados e ítems · in the slice
- selección de héroes · later *(inferred (strong))*
- progresión por círculos · later *(inferred (strong))*
- jefes y contenido por círculo · later *(inferred (strong))*
- narrativa · later *(inferred (strong))*
- identidad visual por círculo · later *(inferred (strong))*

## Keep
- Cada evento del combate se presenta como un beat secuencial y legible (readHold 4 s); anticipación e impacto son etapas separadas, también al repetir con Rebobinador *(from README)*
- Todo lo visual es prefab, material o asset editable en el Inspector; el código solo enlaza datos *(from README)*

## Avoid
- No es una adaptación fiel de la Divina Comedia: personajes de fantasía medieval en niveles que sí toman conceptos del libro.
- Sin emoji ni círculos planos en los VFX; sin fundidos: erosión y tinta.
- Técnico: sin URP/HDRP, UI Toolkit, Input System nuevo, Addressables ni DOTS.

## Out of scope
- Multijugador, móvil/táctil, localización a otros idiomas *(inferred)*
- Guardado de partida a mitad de un combate *(provisional)*

## Build order
<!-- El backlog de Jira (proyecto DAI) manda sobre el orden fino; los pasos de abajo son el
orden de los Features pendientes. -->
0. Pulido del combate existente según el backlog DAI-4…DAI-18: entorno y VFX, legibilidad de UI, cámara y animación de cartas, carta del Juez, playtest.
1. Selección de héroes y reinicio de partida: cerrar el loop de una run de un círculo.
2. Progresión entre círculos: transición, recompensas, curación, pool de jefes.
3. Segundo y tercer jefe del círculo 1 con fases y pasivas.
4. Casillas por círculo y efectos de área por grid.
5. Contenido de los círculos 2-9.
6. Narrativa e identidad visual por círculo.

---
**Kill condition:** no aplica: el proyecto se entrega para la tesis.

**Who it's for / what they feel:** jugadores de roguelites tácticos y deck builders que quieren combates de jefe tensos de 15-20 minutos. *(guessed)*

**Games you love / don't:** *(pendiente)*
