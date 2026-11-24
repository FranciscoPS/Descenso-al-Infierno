# Cámara del combate: investigación y propuesta

> Estado: propuesta jugable para iterar (24 de noviembre de 2026). No tiene ticket en Jira.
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
| Planear el turno: elegir acción o actuar después | `Plano_Mesa` | Las 18 casillas, algo más cerca que hoy (inclinación 50° en vez de 55°) | Vista estable para decidir: no se mueve mientras eliges. Quién juega lo dice el foco de su turno y el aura bajo su carta |
| "TURNO DE X" (2 s) | `PlanoFoco` de esa carta | La carta grande, sus vecinas y el Juez | El zoom a la carta. Dura lo que el anuncio y vuelve a la mesa antes de que puedas actuar |
| Mover | `Plano_Tactico` (cenital) | Todas las casillas, sin perspectiva | La adyacencia y el "detrás" se leen mejor en planta (Nesky, error 24). Tab vuelve a la mesa |
| Tu ataque: anticipación | Foco del héroe | El héroe que se ilumina y salta | Quién actúa |
| Proyectil e impacto en el Juez | `Plano_Jefe` | El Juez y las filas de alrededor | La cámara viaja con el proyectil y llega con el impacto |
| Curación o escudo | Foco del objetivo, o del que lanza si afecta a varios | Los aliados de la misma sección | Las habilidades actúan dentro de una sección |
| Casilla especial, objeto, caída | Foco del héroe afectado | La carta y su cifra | Dónde ocurrió |
| Turno del Juez y cambio de fase | `Plano_Jefe` | El Juez de cerca | Quién manda ahora |
| El Juez apunta, encadena o carga contra uno | Plano a dos, a medio camino entre `Plano_Jefe` y el foco de la víctima | El Juez y su víctima | Amenaza y objetivo juntos |
| Proyectil del Juez e impacto | Foco de la víctima | La víctima y su vida | Llega con el impacto |
| Ataque a varios | Mesa | Todo el tablero | Nadie queda fuera de cuadro |
| Victoria o derrota | `Plano_Final` | La isla entera | Cierre |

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
  - Equilibrio del plano a dos (`Two Shot Balance`).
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

## Qué mirar al jugar

1. ¿Sabes siempre dónde está cada carta? ¿Algún plano de acción te hace perder la posición?
2. Al elegir Mover, ¿la cenital ayuda a decidir la casilla, o prefieres quedarte en la mesa? Prueba Tab, o desactiva "Tactical On Move".
3. ¿El foco del turno es demasiado, o se queda corto? Se ajusta en `Carta.prefab/PlanoFoco`.
4. ¿Alguna transición marea o se siente lenta? Ajusta el `Blend In` de cada plano.
5. Prueba `Active Card Lean` en 0,1 o 0,2: ¿ayuda saber quién juega, o molesta que la mesa se mueva y roce el HUD?
6. ¿La cámara se mueve alguna vez cuando ibas a hacer clic?

## Cómo se comprobó

- **Tests EditMode** en `Assets/Tests/EditMode/Editor/`:
  - `CameraOrbitPoseTests`: la pose ida y vuelta, la cenital, el giro corto, la mezcla desde parado, la interrupción sin frenazo ni sobrepaso y el corte.
  - `CombatCameraShotRulesTests`: qué plano pide cada fase y cada beat, y que "Reducir movimiento" ignore los de acción.
- **Capturas de cada plano**, con Cámara → Capturar planos.
- **Una partida guiada en Play Mode, en una copia temporal del proyecto**: colocar, READY, objetos, mover, tres ataques, el turno del Juez y la segunda ronda. Se registró cada cambio de plano con su motivo. La cámara llegó a la vista de mesa justo cuando volvía el control al jugador.

## Límites conocidos y siguientes pasos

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
