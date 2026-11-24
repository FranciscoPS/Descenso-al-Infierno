# Cámara del combate: investigación y propuesta

> Estado: propuesta jugable, iteración 2 (24 de noviembre de 2026): ritmo más rápido, visita a las casillas especiales y Juez sobre la mesa completa. No tiene ticket en Jira.
> Código: `Scripts/Combat/CombatCameraDirector.cs` y compañía. Escena: `MesaAuto`, objeto `DirectorCamara`.

## Qué cambia

Hasta ahora la cámara tenía una sola pose fija (inclinación 55°, FOV 36°) y solo se movía con la sacudida de los impactos. Ahora un **director** elige un plano según lo que pasa en la mesa y lleva la cámara hasta él con una transición suave. **Todos los planos están colocados a mano en la escena o en `Carta.prefab`**: el director no calcula encuadres al jugar, solo viaja entre los que tú dejaste. Antes de READY la cámara está donde la pusiste en la escena, así que Play arranca igual que la Scene view.

## Lo que hacen los mejores juegos

Resumen de la investigación (fuentes al final). Las duraciones de transición no las publica ningún juego estudiado: se ajustan jugando.

- **Juegos de cartas con mucha información en la mesa** (Hearthstone, MTG Arena, Marvel Snap, Legends of Runeterra) dejan la cámara **fija**. El espectáculo sale de las cartas, las sacudidas y los destellos, y casi todos dejan apagar la sacudida: Hearthstone añadió "Enable Screen Shake" en el parche 18.0, y los jugadores de MTG Arena pidieron lo mismo.
- **Gwent** pasó de una vista plana a un tablero inclinado porque el arte de las cartas era "too small to shine". El encuadre es la primera palanca de legibilidad.
- **Inscryption** pone la mesa en primera persona y lo pagó en legibilidad: lo lejano se lee mal. Daniel Mullins lo resolvió con símbolos legibles a distancia y con objetos de la escena en vez de HUD.
- **Los tácticos en rejilla separan dos cámaras:**
  - La de **planificación** es estable y suele tener una vista **cenital** a mano. Ejemplos: la Tacticam de Mario + Rabbids, la cámara táctica de Baldur's Gate 3 (tecla O), el modo táctico de Marvel's Midnight Suns y el Command Mode de Valkyria Chronicles.
  - La de **acción** es cinemática y solo aparece mientras se resuelve algo. Ejemplos: la action cam de XCOM y los "Dynamic Camera Moments" de Gears Tactics.
  - Todos dejan desactivar la cámara automática. Gears Tactics ofrece Siempre / A veces / Nunca y Fire Emblem, "solo en mi turno".
- **Into the Breach** muestra siempre el tablero entero y nunca mueve la cámara. Justin Ma: "we would sacrifice cool ideas for the sake of clarity every time".

Principios con fuente que aplica esta propuesta:

1. **No mover la cámara mientras el jugador decide.** John Nesky, "50 Game Camera Mistakes" (GDC 2014), errores 6, 34 y 35. Además, seleccionar objetivos en movimiento es más lento y propenso a errores (Hasan, Grossman e Irani, CHI 2011).
2. **Moverla lo mínimo y con suavidad.** Mark Haigh-Hutchinson, *Real-Time Cameras*, pautas 4.5 y 4.6.
3. **No invertir nunca izquierda y derecha.** Es la regla de 180°. También Haigh-Hutchinson 7.1 y 4.11: no cambiar el marco de referencia del control de golpe.
4. **Mezclar en "espacio de órbita"**: punto de la mesa al que se mira, distancia y ángulos. Así el sujeto no se sale del cuadro a mitad de transición. Es la misma idea que los *blend hints* esféricos de Cinemachine.
5. **Conservar la velocidad cuando un plano interrumpe a otro**, para que no haya frenazos. Cinemachine encadena las mezclas en curso; Daniel Holden, "Spring-It-On".
6. **Con un FOV estrecho (36°), mover poco y girar menos**: un FOV estrecho magnifica el movimiento (Nesky, error 41).
7. **Accesibilidad.** Poder apagar el movimiento automático y la sacudida (Xbox Accessibility Guideline 117; Game Accessibility Guidelines: "avoid any sudden unexpected movement").

## La gramática de cámara de Descenso

Hay dos tipos de plano:

- **Planos de fase**: donde decides. Muestran las 18 casillas y no se mueven mientras tienes el control.
- **Planos de acción**: subrayan lo que está pasando y solo duran lo que dura su *beat*, cuando la entrada está bloqueada.

| Momento | Plano | Qué se ve | Por qué |
| --- | --- | --- | --- |
| Preparación, antes de READY | La Main Camera tal como está en la escena | Tablero y mano | Play empieza igual que la Scene view |
| Colocar una carta, antes de READY | `Plano_Tactico` (cenital) mientras se sostiene la carta | Todas las casillas y la mano | La misma vista que Mover para elegir dónde dejarla; al soltar vuelve a la de preparación (iteración 3) |
| Dar un objeto a un héroe | `Plano_Tactico` (cenital) | Todas las cartas, con los héroes válidos parpadeando | Se aleja para ver todos los objetivos y se elige con un clic (iteración 4); Tab vuelve a la mesa |
| Reparto de casillas especiales (al empezar y en la fase 2 del Juez) | Visita a cada casilla: el `PlanoFoco` de una carta puesto sobre esa casilla, al 75 % | La casilla que se vuelve especial y su runa de color | Saber dónde caen antes de colocar. Antes de READY no se colocan cartas durante esta presentación (~6 s) |
| Planear el turno: elegir acción o actuar después | `Plano_Mesa` | Las 18 casillas, algo más cerca que hoy (inclinación 50° en vez de 55°) | Vista estable para decidir: no se mueve mientras eliges. Quién juega lo dice el foco de su turno y el aura bajo su carta |
| "TURNO DE X" (1,5 s) | `PlanoFoco` de esa carta | La carta grande, sus vecinas y el Juez | El zoom a la carta. Dura lo que el anuncio y vuelve a la mesa antes de que puedas actuar |
| Mover | `Plano_Tactico` (cenital) | Todas las casillas, sin perspectiva | La adyacencia y el "detrás" se leen mejor en planta (Nesky, error 24). Tab vuelve a la mesa |
| Tu ataque: anticipación | Foco del héroe | El héroe que se ilumina y salta | Quién actúa |
| Proyectil e impacto en el Juez | `Plano_Mesa` | Todo el tablero | La cámara se abre con el proyectil y llega a la mesa con el impacto |
| Curación o escudo | Foco del objetivo, o del que lanza si afecta a varios | Los aliados de la misma sección | Las habilidades actúan dentro de una sección |
| Casilla especial, objeto, caída | Foco del héroe afectado | La carta y su cifra | Dónde ocurrió |
| Turno del Juez y cambio de fase | `Plano_Mesa` | Todo el tablero | Un plano centrado en el Juez deja la fila de atrás de la sección de abajo bajo el título (ver Iteración 2) |
| El Juez apunta, encadena o carga | `Plano_Mesa` | Todo el tablero, con la mira y la línea punteada sobre la víctima | La amenaza se lee sin mover la cámara |
| Proyectil del Juez e impacto | Foco de la víctima | La víctima y su vida | Llega con el impacto |
| Ataque a varios | Mesa | Todo el tablero | Nadie queda fuera de cuadro |
| Victoria o derrota | `Plano_Final` | La isla entera | Cierre |

Con `Boss Close Ups` activado en el director vuelven los planos cercanos del Juez: `Plano_Jefe` (ahora a 55°) en su turno, su fase y tus impactos, y el plano a dos Juez-víctima cuando apunta.

Reglas que valen siempre:

1. **Mientras tienes el control, la cámara está quieta y muestra todo el tablero.** Solo se mueve cuando cambia la fase: al elegir Mover, al pulsar Tab, al empezar un turno.
2. **Asentar antes del control.** Si el último beat termina y te devuelve el control, la cámara sale antes para estar quieta en ese momento.
3. **Nunca cambia de lado.** Todos los planos miran desde tu lado de la mesa, así que izquierda y derecha nunca se invierten.
4. **Transiciones en espacio de órbita**, con curva suave de entrada y salida. Si un plano interrumpe a otro, la cámara conserva su velocidad. Mientras el Juez juega, la cámara se queda en el último plano entre acción y acción, sin ir y volver.
5. **Todo se puede apagar.** Cada comportamiento tiene su casilla en el director. "Reducir movimiento" deja solo los cambios por fase y apaga la sacudida y el punch de FOV.

## Cómo se ajusta: todo está en la escena

- **`DirectorCamara`** (raíz de `MesaAuto`), componente `CombatCameraDirector`:
  - Qué sigue la cámara: foco al anunciar el turno, cenital al mover, acciones de los héroes, turno del Juez.
  - "Reducir movimiento".
  - Cuánto se inclina la mesa hacia la carta activa (`Active Card Lean`). Viene en 0: `Plano_Mesa` está encuadrado justo entre las bandas del HUD, y con 0,2 la placa del Juez ya entra bajo el banner cuando juega un héroe de la sección de abajo. Es la idea de la cámara dinámica de BG3, para probarla con valores bajos.
  - Visita a las casillas especiales (`Focus Slot Spawns`) y cuánto se acerca a cada una (`Slot Focus Balance`, 0,75).
  - Planos cercanos del Juez (`Boss Close Ups`, apagado) y equilibrio del plano a dos (`Two Shot Balance`, 0,4).
  - Intensidad de la sacudida.
  - Teclas.
- **Planos** (`DirectorCamara/Plano_Mesa`, `Plano_Tactico`, `Plano_Jefe`, `Plano_Final`):
  - Se mueven y giran a mano. Cada uno tiene su FOV y su `Blend In`, los segundos que tarda la cámara en llegar.
  - Su Inspector muestra una **vista previa 16:9 por la Main Camera**, con las bandas del HUD oscurecidas, y se actualiza mientras lo mueves.
  - Botones "Mirar por este plano" y "Copiar pose de la Scene view".
- **`Carta.prefab/PlanoFoco`**: el zoom de cada carta, relativo a ella. Más lejos de la carta, zoom más suave. Al cambiarlo en el prefab cambia para las tres cartas.
- **Menú Tools → Descenso al Infierno → Cámara**:
  - "Crear director y planos de cámara": solo crea lo que falte.
  - "Recalcular encuadre de los planos": sobrescribe las poses, con Undo.
  - "Capturar planos (PNG)": todas las vistas con las cartas en las esquinas difíciles, en `production/qa/evidence/camara`.
- **En Play**:
  - **Tab** alterna la vista cenital mientras planeas o mueves.
  - **C** alterna entre cámara dirigida y fija, para comparar con la de antes.
  - Abajo a la izquierda se ve el plano activo (solo en el editor y en builds de desarrollo).

## Iteración 2: ritmo, casillas y el fuego del Juez

Tras la primera partida (24 de noviembre de 2026), Francisco pidió tres cosas:
- un ritmo más rápido en general, sobre todo al mover, con anuncios de 1,5 s;
- que la cámara visite las casillas especiales cuando se asignan;
- corregir un fuego que aparecía con el Juez bajo y se montaba sobre lo demás.

**Ritmo.** Perfil `pacing` del `CombatController` en `MesaAuto`:

| Valor | Antes | Ahora |
| --- | --- | --- |
| `readHold` (lectura mínima), `turn`, `caption`, `announcement`, `cast`, `telegraph`, `impactHold` | 2–3 s | 1,5 s |
| `floatingValue` (cifras) | 3,6 s | 2 s |
| `windUp` (anticipación) | 1,3 s | 0,7 s |
| `travel` (proyectil) | 0,75 s | 0,5 s |
| `hitStop` | 0,12 s | 0,08 s |
| `slotSpawn` | 1,6 s | 1 s |
| `bossActionDelay` | 1 s | 0,4 s |
| `outcome` | 4 s | 2,5 s |
| `diceGlow` / `diceOpening` / `diceClosing` | 2,2 / 0,6 / 0,4 s | 1,2 / 0,35 / 0,25 s |
| `diceSpeed` (nuevo) | — | 1,4× |

`diceSpeed` hace rodar los dados más deprisa, con la misma física y el mismo resultado.

Algunas coreografías tenían tiempos fijos en el código y ahora se ajustan al perfil:
- **Casilla especial bajo un héroe:** aplicaba su efecto a los 1,3 s y bloqueaba 4,3 s; ahora lo aplica a los 0,6 s y bloquea 2,1 s.
- **Movimiento:** su beat pasa de 0,6 a 0,3 s.
- **Cadenas:** vuelan en 0,45 s, y el beat espera al cierre del candado para no cortarlo.
- **Carga del Juez:** dura el telegrafiado más 0,6 s.

La cámara también es más ágil:
- espera 0,1 s (antes 0,25) antes de cambiar de plano por la fase;
- transiciones: mesa 0,45 s, cenital 0,35 s, foco 0,35 s y final 1 s.

En la partida guionizada:
- una ronda bajó de 70 a 48 s;
- el turno del Juez, de 25 a 15 s;
- la entrada a la cenital al elegir Mover, de 0,85 a 0,2 s.

**El fuego.** No había nada ligado al 25 % de vida: eran los braseros del Juez (`Brasero_Juez_Izq/Der`) vistos en los planos cercanos del Juez. A 48° sus llamas tapaban su placa y el banner superior las cortaba. Además, las cifras sobre el Juez se metían bajo el banner. Las correcciones:
- **Turno del Juez sobre la mesa completa.** Cualquier plano centrado en el Juez deja la fila de atrás de la sección de abajo bajo el título inferior, así que se quitan. Los planos cercanos quedan como opción (`Boss Close Ups`) y `Plano_Jefe` se reencuadró a 55°, donde las llamas quedan a los lados de su placa.
- **Cifras que esquivan.** Ahora evitan el banner de fase y todas las placas, no solo el título y otras cifras. Si sobre su placa no hay sitio, se ponen al lado.
- **Cifras que siguen a su carta.** Antes guardaban su posición de pantalla al nacer, algo que solo valía con la cámara fija. Ahora guardan su sitio respecto a la carta.
- **Braseros fuera del encuadre.** No se incluyen en los encuadres: sus llamas son lo más alto de la mesa, y meterlas enteras alejaba un 20 % la mesa y la cenital.

## Iteración 3: la cenital también al colocar

- **Al colocar las cartas antes de READY**, mientras la carta está en la mano del jugador (arrastrándola o seleccionada), el director pide `Plano_Tactico`. La regla está en `CombatCameraShotRules.PreparationShot`. El director lee `TableInteractionController.IsHoldingCard`, una referencia del inspector que se busca sola si está vacía. Al soltar o colocar la carta vuelve al plano de preparación.
- Respeta las mismas opciones que Mover: sin `Tactical On Move` o con movimiento reducido no cambia de plano. La visita a las casillas especiales que se reparten sigue teniendo prioridad.
- Pruebas nuevas en `CombatCameraShotRulesTests`: sostener una carta sin sesión y en preparación (cenital), soltarla (preparación), y sin vista táctica o con movimiento reducido (preparación).
- **Etiquetas de las casillas que se reparten.** Nacen al empezar la visita, cuando la cámara aún no ha llegado. Antes guardaban para siempre el desvío de ese primer cuadro, así que una casilla todavía fuera de pantalla dejaba su etiqueta pegada al borde, encima de READY y del contador. Ahora `CombatFeedbackVfx` decide cada cuadro: la etiqueta va junto a su casilla si hay sitio y se desliza a un lado si no lo hay.

## Qué mirar al jugar

1. ¿Sabes siempre dónde está cada carta? ¿Algún plano de acción te hace perder la posición?
2. ¿El ritmo nuevo se siente bien? ¿Alcanza 1,5 s para leer los títulos? Todo se ajusta en el perfil `pacing` del `CombatController`.
3. La visita de casillas al empezar dura ~6 s: ¿se entiende dónde cae cada una, o es larga? `slotSpawn` y `Slot Focus Balance` la ajustan.
4. Al elegir Mover, ¿la cenital ayuda a decidir la casilla, o prefieres quedarte en la mesa? Prueba Tab, o desactiva "Tactical On Move".
5. ¿El foco del turno es demasiado, o se queda corto? Se ajusta en `Carta.prefab/PlanoFoco`.
6. ¿Echas de menos el zoom al Juez? Activa `Boss Close Ups` para compararlo.
7. ¿La cámara se mueve alguna vez cuando ibas a hacer clic?

## Cómo se comprobó

- **Tests EditMode** en `Assets/Tests/EditMode/Editor/`:
  - `CameraOrbitPoseTests`: la pose ida y vuelta, la cenital, el giro corto, la mezcla desde parado, la interrupción sin frenazo ni sobrepaso y el corte.
  - `CombatCameraShotRulesTests`: qué plano pide cada fase y cada beat, que "Reducir movimiento" ignore los de acción, la visita de casillas antes de READY y el Juez sin planos cercanos.
- **Capturas de cada plano**, con Cámara → Capturar planos.
- **Partidas guiadas en Play Mode, en una copia temporal del proyecto**:
  - Colocar, READY, objetos, mover, tres ataques, el turno del Juez y la segunda ronda. Se registró cada cambio de plano con su motivo.
  - Otra con capturas de la interfaz incluida, llevando al Juez al cambio de fase y por debajo del 25 % para encontrar el fuego.

## Límites conocidos y siguientes pasos

- **Mientras se presentan las casillas especiales, antes de READY, no se pueden colocar cartas.** Así la cámara no se mueve mientras arrastras.
- **La cenital sale un 25 % más pequeña que la mesa.** En planta la profundidad no se comprime y la mano de objetos sigue visible al mover, así que esa banda queda libre.
- **Las opciones son del Inspector, no del jugador.** Cuando exista un menú de opciones, conviene exponer "Cámara dinámica: Siempre / Solo mi turno / Nunca", "Intensidad de sacudida" y "Reducir movimiento".
- **No hay pruebas de Play Mode en el repo.** La lógica tiene tests EditMode: matemática de la mezcla y reglas de elección de plano. La partida completa se comprobó con un guion en una copia temporal del proyecto.

## Referencias

- Nesky, "50 Game Camera Mistakes", GDC 2014: https://gdcvault.com/play/1020460/50-Camera
- Haigh-Hutchinson, "Fundamentals of Real-Time Camera Design", GDC 2005, y *Real-Time Cameras* (2009): https://shop.elsevier.com/books/real-time-cameras/haigh-hutchinson/978-0-12-311634-5
- Keren, "Scroll Back" (2015): https://www.gamedeveloper.com/design/scroll-back-the-theory-and-practice-of-cameras-in-side-scrollers
- Eiserloh, "Juicing Your Cameras With Math", GDC 2016: https://gdcvault.com/play/1023146/Math-for-Game-Programmers-Juicing
- Holden, "Spring-It-On" (2021): https://theorangeduck.com/page/spring-roll-call
- Cinemachine 3.1, mezclas: https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineBlending.html
- Mullins, "Sacrifices Were Made: The Inscryption Post-Mortem", GDC 2022: https://gdcvault.com/play/1027609/Independent-Games-Summit-Sacrifices-Were
- Into the Breach (Justin Ma): https://www.gamedeveloper.com/design/-i-into-the-breach-i-dev-on-ui-design-sacrifice-cool-ideas-for-the-sake-of-clarity-every-time-
- Gwent Homecoming (Marcin Iwiński): https://www.gog.com/forum/general/gwent_homecoming_an_open_letter_from_marcin_iwinski_33899
- Hearthstone, opciones: https://hearthstone.wiki.gg/wiki/Options
- Baldur's Gate 3, opciones: https://bg3.wiki/wiki/Options
- Gears Tactics, accesibilidad: https://www.gearsofwar.com/en-gb/games/gears-tactics/accessibility/
- Mario + Rabbids, Tacticam: https://twinfinite.net/guides/mario-rabbids-kingdom-battle-how-to-use-the-tacticam/
- Hasan, Grossman e Irani, "Comet and Target Ghost", CHI 2011: https://hci.cs.umanitoba.ca/publications/details/comet-and-target-ghost-techniques-for-selecting-moving-targets
- Xbox Accessibility Guideline 117: https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/117
- Game Accessibility Guidelines: https://gameaccessibilityguidelines.com/full-list/
