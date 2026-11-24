# Descenso al Infierno

Proyecto de tesis de la carrera de Diseño de Videojuegos de SAE Institute (*Thesis Project for the Digital Game Design Program at SAE Institute*).

Prototipo de combate táctico por turnos sobre una mesa 3D: se colocan **tres héroes** en un tablero de casillas y se combate contra **El Juez** utilizando ataques, habilidades, dados y objetos consumibles. El catálogo define cinco héroes y el generador permite elegir tres entre ellos; **la escena `MesaAuto` actual solo coloca a El Mago, El Ahorcado y El Golem en la mano**. La posición determina qué aliados reciben ciertas habilidades; las tiradas y las casillas especiales introducen variación entre partidas.

Este README documenta el código y los assets existentes, sus decisiones de arquitectura y cómo continuar trabajando. La temática inferible de los nombres es una confrontación de pecadores con un juez infernal. El repositorio todavía no contiene un documento narrativo completo ni una campaña que permita afirmar más sobre la historia.

## Contexto rápido para retomar el proyecto

- **Unity:** `6000.3.5f2`, según `ProjectSettings/ProjectVersion.txt`.
- **Escena de trabajo y de build:** `Assets/DescensoCartas3D/Scenes/MesaAuto.unity`.
- **Build de Mac desde Windows:** al compilar una `.app`, se genera automáticamente un ZIP con permisos Unix junto a ella. Enviar ese ZIP. [Configuración, empaquetado y firma](Docs/Builds/MacDesdeWindows.md).
- **Render:** Built-in Render Pipeline. No hay URP/HDRP instalado o asignado. Desde octubre de 2026 está instalado **Shader Graph 17.3** (`com.unity.shadergraph`) usando su target **Built-In**; los grafos se pueden pasar al target Universal si algún día se migra a URP.
- **Identidad visual (Castlevania: Belmont's Curse sobre la arena teal del primer nivel), rehecha en noviembre de 2026:** la mesa es una **isla flotante pintada con tinta y tonos planos** sobre un abismo de niebla, con ruinas, rocas, cristales y cadenas en 3D sombreadas en bandas y con contorno de tinta; los efectos de combate son **prefabs de partículas por capas** que se dibujan como animación cel (tres tonos y tinta, erosión en vez de fundido). **Todo se edita en el Inspector**: la UI en prefabs de `Resources/UI`, los efectos en `Prefabs/Vfx` y su catálogo `Resources/Vfx/CatalogoVfx`, el entorno en `Prefabs/Entorno/Entorno_Abismo`, las paletas en materiales y el acabado en los componentes de la Main Camera. Las herramientas del menú sólo crean lo que falte; ver [Identidad visual](#identidad-visual-castlevania-belmonts-curse).
- **VFX de referencia (estilo Castlevania: Belmont's Curse):** la escena `Assets/DescensoCartas3D/Scenes/VFX_Sample.unity` tiene tres estaciones, cada una con su cámara a pantalla completa (Game View → Display 1, 2 o 3). El humo rojo se comporta como un **pañuelo de seda larguísimo flotando muy despacio**, construido en el vertex shader (`SG_VeloHumo`) sobre una tira plana (`3D Models/CintaHumo.obj`). La sábana sube desde detrás de la ciudad y se dobla a la derecha. Se va dando vuelta sobre sí misma con una torsión que recorre la tela, y una onda lenta la ondula hacia la cámara y de lado mientras la ahueca y la aplana. Mide el doble de lo que se ve: una segunda curva la saca de cuadro, así nunca se ve dónde termina. Por dentro, las hebras suben a lo largo de la tela como trazos de tono plano con líneas claras, destello salmón, cara trasera, canto claro y borde rasgado. Las proporciones y las velocidades se midieron sobre la grabación (`Docs/VFX/analisis_humo_rojo.jpg`); el comportamiento de tela sale de un short del juego (`Docs/VFX/referencia_short_sabana.jpg`). Las estelas salmón usan `SG_EstelaCinta` sobre la misma tira. La niebla verde y la llama siguen en `SG_NieblaVerde` y `SG_LlamaVerde`. Materiales en `Assets/DescensoCartas3D/Materials/VFX`, texturas en `Assets/DescensoCartas3D/Textures/VFX`. Todo se genera con `Tools/VfxGraphGen`; `Assets/DescensoCartas3D/Editor/VfxSampleCapture.cs` captura las cámaras a `Docs/VFX`.
- **Cámara:** la pose de la Main Camera está **horneada en la escena** (en (0, 10.60, −9.37), inclinación 55°, FOV vertical 36°) y es la de **preparación**: al entrar en Play se ve lo mismo que en la Scene view. **Tools → Descenso al Infierno → Encuadrar cámara sobre el tablero** recalcula esa pose para una vista 16:9 a partir de la rejilla completa de cada `BoardSection` más el jefe, reservando 112 px arriba (banner y registro) y 220 px abajo (mano de objetos y tarjeta de título), y la escribe en la escena con Undo. **Durante el combate la dirige `DirectorCamara`** (`CombatCameraDirector`): elige un plano según la fase y el beat de la presentación y la lleva hasta él con una transición suave. Los planos son **objetos colocados a mano**: `Plano_Mesa` (planificación, todo el tablero), `Plano_Tactico` (cenital al mover), `Plano_Jefe`, `Plano_Final` y `PlanoFoco` dentro de `Carta.prefab` (el zoom de cada carta). El director no calcula encuadres al jugar: solo viaja entre ellos. Al repartirse las casillas especiales (al empezar y en la fase 2 del Juez) la cámara visita cada una; antes de READY no se pueden colocar cartas mientras dura esa presentación (~6 s). En el turno del Juez la cámara se queda en la mesa completa y solo hace zoom sobre quien recibe el golpe (los planos cercanos del Juez existen como opción `bossCloseUps`, apagada porque centrarse en él deja la fila de atrás de la sección de abajo bajo el título). **Antes de READY, mientras sostienes una carta** (arrastrándola o seleccionada), la cámara pasa a la misma cenital de Mover para colocarla; al soltarla vuelve a la vista de preparación (respeta `Tactical On Move` y el movimiento reducido; la visita a las casillas especiales tiene prioridad). En Play, **Tab** alterna la vista cenital y **C** la cámara fija de antes. Gramática de planos, investigación y cómo ajustarla: [propuesta de cámara](Docs/Camara/propuesta-camara.md).
- **Casillas en escena, no generadas:** cada sección (`Seccion_Izquierda`, `Seccion_Derecha`, `Seccion_Abajo`) tiene como hijos sus **6 casillas** (`Casilla_x_y`, rejilla 3 × 2, paso 1,2, casillas de 0,8, fila frontal a 2,4 del jefe), instancias de `Casilla.prefab` con `section` y `gridPosition` serializados. Al jugar, `BoardSection` solo elige el poliominó y **muestra u oculta** esas casillas; no se instancia nada. Puedes moverlas, borrarlas o reasignarlas a mano; **Tools → Descenso al Infierno → Generar casillas de las secciones (3 × 2) en escena** las reconstruye. Si una escena no tiene casillas asignadas, la sección vuelve a instanciar `slotPrefab` como antes. Las casillas especiales no son objetos aparte: son estas mismas casillas con un efecto asignado por ronda. Las cartas miden 0,72 y la mano de héroes está en z = −4,7, justo delante de la sección inferior.
- **Carta y jefe:** `Carta.prefab` es una raíz con escala 1 (`Card3D`, `BoxCollider` de 0,72 × 0,06 × 0,72 y `CombatCardStatusUI`) con dos hijos: `Cuerpo` (el cubo escalado) y `Placa` (instancia anidada de `PlacaEstadoHeroe`, colocada a mano sobre la carta e inclinada 55° como la cámara). El `Jefe` de la escena tiene la misma estructura con `PlacaEstadoJefe`, y además un hijo `Arte` (`SpriteRenderer` con el sprite `Assets/UI/Images/Juez_Art.png` y el material `M_Arte_Juez`, shader `Descenso/Entorno/ArteCarta`) tumbado sobre su cara, dentro del marco de `M_Altar`; `ArteCarta` usa un tinte ×2 (0,5 = neutro) para que el destello de golpe aclare el arte, porque `Sprites/Default` solo puede oscurecer. La raíz con escala uniforme es lo que permite que la placa sea hija sin deformarse.
- **Interfaz:** uGUI (`com.unity.ugui` 2.0.0), `UnityEngine.UI.Text`, fuente integrada `LegacyRuntime.ttf` y `StandaloneInputModule`.
- **Entrada:** Input Manager clásico (`activeInputHandler: 0`); ratón, Escape y clic derecho.
- **Balance editable:** `Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset`.
- **Disponibilidad actual:** cinco definiciones en el catálogo, tres cartas en `MesaAuto` (`Carta_1`, `Carta_2`, `Carta_3`). El generador sigue creando las cinco; no confundir sus valores por defecto con la escena editada.
- **Reglas:** `CombatSession`; **integración con Unity:** `CombatController`; **ocupación del tablero:** `BoardManager3D`.
- **Dados visibles:** d6, d8 y d10 físicos, generados en runtime, para ataques/habilidades de héroes, Cañón de cristal y ataques del jefe. La cara superior determina el resultado; los bonos se aplican después.
- **Orden del jugador:** cuadro con apertura tipo persiana → dados y rebotes → brillo con el total en grande → cierre → ventana de resultado estilo Baldur con objetos y aceptación → **anticipación del héroe (aura, salto y el total con icono de dado sobre la carta, sin frase) → proyectil → impacto con congelación breve, sacudida de cámara, destello de la carta, cifra con icono pegada al borde superior de la carta, drenado de la barra de vida y un título de una línea bajo el tablero ("FILIPPO GOLPEA AL JUEZ · −7 PV")**. Mantener ambas etapas separadas, también al repetir con Rebobinador.
- **Orden del jefe:** título mayor "TURNO DEL JUEZ · 2 ACCIONES" con viñeta roja → "EL JUEZ APUNTA A FILIPPO · ACCIÓN 1/2" con retículo, corchetes y flechas sobre la víctima durante 1,5 s → persiana y dados → brillo y cierre → proyectil → impacto, cifra y título del resultado. Sus ataques avanzan automáticamente. **Ciclo de cadenas (cada 3 turnos del jefe):** en el turno anterior al golpe, después de gastar sus acciones y sin costar ninguna, ejecuta "EL JUEZ ENCADENA A FILIPPO" (cadenas que vuelan desde el jefe, envuelven la carta en dos diagonales y cierran un candado que se queda brillando; sin tirada); el pecador encadenado no puede moverse en su turno; en el turno siguiente la primera acción es "EL JUEZ CARGA JUICIO ENCADENADO CONTRA FILIPPO" (4 s de carga: motas y anillos absorbidos por el jefe, temblor y sacudida crecientes, cadenas que se tensan, destello y golpe de zoom al final) → dados → proyectil cargado (cometa gigante con halo y estela de eslabones) → impacto con doble estallido, congelación larga, doble destello, cadenas que estallan y "JUICIO ENCADENADO · FILIPPO −14 PV".
- **Ritmo de la presentación:** todos los tiempos (telegrafiado, vuelo, anticipación, impacto, cifras, títulos, brillo de dados, pausa entre acciones del jefe, hit-stop) viven en `CombatPacingProfile`, editable en el Inspector de `CombatController`, y se leen desde `CombatPacing`. Los eventos del combate se presentan **uno tras otro** como *beats* secuenciales; la entrada se bloquea hasta que termina la secuencia. La regla rectora es `readHold` (**1,5 s** desde el 24 de noviembre de 2026, antes 3–4 s): ningún beat que muestre un título o una cifra termina antes de ese tiempo, y `CombatPacing.Readable(x)` devuelve `max(x, readHold)`. Los títulos son de una línea, así que se leen en ese tiempo. Solo la anticipación del héroe (0,7 s) y el vuelo del proyectil (0,5 s) son más cortos porque no llevan texto; las cifras flotantes duran 2 s y los dados físicos se reproducen a 1,4× (`diceSpeed`: misma física y mismo resultado). Las coreografías con tiempos propios (activación de casilla especial, cadenas, carga del Juez) se ajustan a esos valores y nunca cortan un paso. Para ir aún más rápido o más lento basta con cambiar el perfil en el Inspector.
- **Detalle esencial:** la física global está en `SimulationMode.Script`. Los dados simulan una escena física local propia; añadir un `Rigidbody` cualquiera a la mesa no hará que caiga automáticamente.
- El estado de combate vive en memoria. No hay guardado de partidas, reinicio integrado, campaña, construcción de mazos ni multijugador implementado. La dependencia `com.unity.multiplayer.center` no constituye un sistema de red.

## Abrir y jugar

1. Agregar la carpeta del repositorio en Unity Hub y abrirla con Unity **6000.3.5f2**. Permitir la importación de assets y paquetes.
2. Abrir `Assets/DescensoCartas3D/Scenes/MesaAuto.unity` y entrar en Play Mode. Una Game View **16:9** (referencia 1600 × 900) es la base del encuadre y de las interfaces: una casilla mide ~90 px, una carta ~82 px y una placa de nombre ~137 px.
3. Colocar las tres cartas disponibles en casillas libres, arrastrándolas o seleccionando una carta y después una casilla. Durante preparación se pueden devolver cartas a la mano.
4. Pulsar **READY** cuando el contador (sobre el botón, en la esquina inferior derecha) indique `3/3`.
5. Elegir un objeto entre tres opciones, tres veces, para completar la mano inicial.
6. Inspeccionar las cartas con el cursor. Hacer clic en la carta del héroe activo para abrir ataque, habilidad o movimiento.
7. Al atacar o usar una habilidad, un cuadro carmesí y dorado **se abre como una persiana sobre el tablero oscurecido**. Los dados rebotan en una zona amplia y muestran el resultado con un brillo de 1,2 s mientras el **total aparece en grande**; tras el cierre aparece la **ventana de resultado estilo Baldur**, donde se pueden usar objetos compatibles y **ACEPTAR RESULTADO**. Al aceptar, el héroe se ilumina con un aura, salta, lanza un proyectil hacia el jefe y el impacto se muestra con congelación breve, sacudida de cámara, una cifra roja "−N" con icono de corazón pegada al borde superior de la carta, drenado de la barra (con una franja fantasma que baja después) y el título "FILIPPO GOLPEA AL JUEZ · −N PV" bajo el tablero durante 4 s. El Rebobinador repite ambas etapas en ese orden.
8. Después de la acción principal aún se pueden usar objetos y realizar el movimiento disponible. Pulsar **TERMINAR TURNO** para continuar. Cada cambio de turno se anuncia con un título mayor ("TURNO DE FILIPPO", "RONDA 2 · TURNO DE …") con icono de dado y un aura giratoria bajo la carta activa. Al comenzar el turno sobre una casilla especial, o al moverse a ella, la activación y su efecto forman un solo título ("CASILLA RESTAURACIÓN · CLEOPATRA +4 PV", "CASILLA POTENCIA · +2 A LA PRÓXIMA TIRADA") con la cifra correspondiente sobre la carta.
9. Tras los héroes actúa el jefe: la pantalla se enrojece en los bordes, el título "EL JUEZ APUNTA A FILIPPO · ACCIÓN 1/2" y un retículo con corchetes y flechas señalan durante 1,5 s a quién atacará, lanza sus dados y, al regresar al tablero, un proyectil llega al objetivo. Entonces se aplica el daño y aparecen sobre la carta las cifras con icono (corazón rojo = PV perdidos, escudo azul agrietado = escudo consumido) y el título del resultado ("EL JUEZ GOLPEA A FILIPPO · −9 PV", "NICOLÁS BLOQUEA EL GOLPE · ESCUDO −6", "FILIPPO ES INMUNE · SIN DAÑO"). Después comienza otra ronda. El combate termina al morir el jefe o los tres héroes.

**Controles:** clic izquierdo para seleccionar/confirmar; arrastre para colocar; Escape o clic derecho para cancelar el movimiento sin gastarlo. Escape también cierra el detalle de carta. Durante combate solo se mueve la carta autorizada por la sesión.

## Reglas que realmente están implementadas

### Preparación, tablero y posición

`MesaAuto` contiene tres secciones alrededor del jefe: izquierda, derecha y abajo. Cada `BoardSection` genera al iniciar un **poliminó conectado de 4–6 casillas** dentro de una rejilla de **3 × 2**. El algoritmo parte de una celda de la fila frontal y crece eligiendo vecinos de una frontera. `seed = 0` cambia el patrón; un valor fijo permite repetir la generación de esa sección.

Las coordenadas son locales a cada sección. Los vecinos de habilidades son **ortogonales y de la misma sección**; una carta próxima en el espacio pero en otra sección no cuenta como adyacente. “Detrás” significa aumentar la profundidad local (`GridPosition.y + 1`), alejándose del jefe.

La velocidad define la iniciativa, **no una distancia de movimiento**. La política actual permite mover al héroe activo a cualquier otra casilla libre, incluso en otra sección. No hay búsqueda de caminos ni coste por casilla. Cada héroe tiene un movimiento normal por turno, independiente de su acción principal; Turno extra le suma otro movimiento y otra acción.

### Héroes del catálogo actual

La tabla describe las cinco definiciones. `Pecador 1` y `Pecador 2` no tienen cartas instanciadas en la `MesaAuto` actual.

| Clave de carta | Héroe / rol | PV | Velocidad | Ataque | Habilidad — cooldown 2 |
| --- | --- | ---: | ---: | --- | --- |
| `Carta_1` | El Mago / Atacante | 22 | 3 | 1d10 | **Pacto Arcano:** se inflige 1d6 de daño verdadero y obtiene +6 para su próximo ataque básico. |
| `Carta_2` | El Ahorcado / Curador | 20 | 2 | 1d8 | **Ofrenda:** cura el resultado de 1d8 a sí mismo y a los aliados vivos ortogonalmente adyacentes, incluso por encima de sus PV máximos. Siempre se puede usar: si no tiene a nadie al lado, se cura él. |
| `Carta_3` | El Golem / Tanque | 26 | 1 | 1d6 | **Muralla de Piedra:** concede el resultado de 1d6 como escudo a sí mismo y al aliado detrás, si existe. |
| `Carta_4` | Pecador 1 / Atacante | 24 | 4 | 1d8 | **Golpe Condenado:** inflige 2d6 de daño normal al jefe. |
| `Carta_5` | Pecador 2 / Soporte | 24 | 1 | 1d6 | **Pacto de Hierro:** concede el resultado de 1d6 como escudo a los aliados ortogonalmente adyacentes. |

Los vivos actúan por velocidad descendente. En empate se usa `PartyIndex`; el controlador asigna ese índice después de ordenar las cartas seleccionadas por `CardKey`. La habilidad inicia su cooldown **al aceptar** su tirada y lo reduce al comenzar cada turno propio: cooldown 2 implica que el siguiente turno propio sigue bloqueado y el posterior vuelve a estar disponible.

El arte de cada carta decide quién es quién (24-11-2026): `Carta_2` es El Ahorcado (curador) y `Carta_3` El Golem (tanque). Los ids del catálogo son `mago`, `ahorcado` y `golem`. El sabor de los efectos visuales sale del rol: el tanque golpea con hierro, el curador con luz y el atacante con fuego. La pantalla de selección (`Flujo de Pantallas`) lee del catálogo la vida, los dados y la habilidad de cada carta a través de `HeroCardData`; el arte de cada rol y esos enlaces los coloca **Tools → Descenso al Infierno → Héroes → Actualizar la selección de personajes** (`HeroSelectionInstaller`, idempotente).

Una habilidad dirigida solo a adyacentes (`AdjacentAllies`) se bloquea si no hay aliados válidos; Ofrenda usa `SelfAndAdjacentAllies` y nunca se bloquea. Sus objetivos se capturan al iniciar la tirada. Si El Mago muere por el primer efecto de su propia habilidad, se detienen los efectos restantes, incluido el bono de ataque.

**Turno del héroe.** Una acción principal (Atacar o Habilidad) y un movimiento, en cualquier orden; los objetos no gastan la acción. **El turno se puede terminar en cualquier momento, también sin actuar** (TERMINAR TURNO está disponible desde el principio). Lo que espera a un combatiente se ve como marcas en su placa: la protección de Fragmento de luz, la acción que le queda de un Turno extra (un rayo con +1), el +N al próximo ataque o tirada y, en la placa del Juez, el −5 del veneno (`CombatStatusPlate`, fila `Marcas`).

### El Juez

- **100 PV** en `DefaultCombatCatalog.asset` (el generador de defaults usa el mismo valor), ataque base **2d8**.
- Actúa `max(1, héroes vivos - 1)` veces por fase del jefe: dos acciones con tres héroes vivos y una con uno o dos.
- El ataque normal elige aleatoriamente un héroe vivo.
- **Ciclo de cadenas y golpe cargado (`chargedStrikeInterval = 3` turnos del jefe):**
  - En el turno **anterior** al golpe (turnos 2, 5, 8…), **después de gastar todas sus acciones** ejecuta un paso extra, **Encadenar**: elige al azar `chainTargets` pecadores vivos distintos, los marca como encadenados y no tira dados. **No consume acción** (`PendingBossAction.ActionNumber` es 0 y `BossActionsExecuted` no cambia); ocurre una vez por turno.
  - Un pecador encadenado **no puede moverse** en su turno (`HeroCombatantState.IsChained`; `BeginMovement` y el botón Mover lo rechazan, también en un Turno extra). Sí puede atacar, usar su habilidad y objetos: escudarlo, curarlo, envenenar al jefe o darle Fragmento de luz es la respuesta esperada.
  - En el turno del golpe (turnos 3, 6, 9…), su **primera acción** es **Juicio Encadenado**: una sola tirada de sus dados de ataque contra **todos** los encadenados vivos (golpe garantizado: el objetivo está fijado y no pudo alejarse). Cuesta una acción, aunque golpee a dos; después hace su ataque normal si le queda presupuesto. Al impactar, todas las cadenas se rompen.
  - Si el encadenado cae antes del golpe (por ejemplo por su propia habilidad), su cadena se libera; si no queda ningún encadenado vivo, ese turno el jefe ataca normalmente y el ciclo continúa.
  - `BossCombatantState.TurnsTaken` cuenta los turnos del jefe; `IsChainTurn`, `IsStrikeTurn` y `TurnsUntilStrike` derivan del intervalo.
- El objetivo queda reservado antes de la animación. Los dados del jefe no aplican daño al detenerse: el impacto posterior confirma la acción una sola vez y actualiza el presupuesto de acciones.
- **Fase 1 (base, de 100% a 50%):** 2d8 y una cadena.
- **Fase 2, *Veredicto final* (50% o menos):** los dados de **todos** sus ataques pasan a **3d8** y encadena a **dos** pecadores (el golpe cargado los alcanza a ambos con la misma tirada). Cada `BossPhaseDefinition` define umbral, dados, bono plano y número de cadenas, así que se pueden añadir más fases desde el Inspector.

Las fases de dificultad del jefe y sus umbrales de recompensa son sistemas distintos.

### Daño, curación y casillas especiales

El daño normal consume primero el escudo; el verdadero lo ignora. **Toda curación permite sobrecuración (overheal)**: los PV actuales pueden superar el máximo base, sin cambiar ese máximo. Por ejemplo, curar 18 PV a alguien con 12/12 lo deja en **30/12**. La barra verde y su rastro de animación permanecen llenos al 100 %; el número muestra los PV reales. La vida sobrante se acumula, persiste entre turnos y rondas, y se consume al recibir daño. La curación no revive. Esto se aplica a habilidades, casillas Restauración y la curación diferida de Un paso atrás. El escudo se acumula y no expira automáticamente al cambiar de ronda.

**Fragmento de luz** deja una protección sobre el héroe elegido hasta su próximo golpe letal; no expira por cambiar de héroe, turno o ronda ni se gasta con daño no letal. Al detener ese golpe (normal o verdadero), se consume la protección y el héroe queda con **1 PV e inmunidad al daño durante el resto del turno en que se activó**. Si lo activa el jefe, cubre todos sus impactos restantes, incluido un ataque posterior al golpe cargado. Solo la inmunidad expira al finalizar ese turno; una protección que aún no se ha activado sigue pendiente. El objeto no revive a un héroe que ya estaba muerto.

Las casillas especiales no se generan: son casillas normales de la rejilla a las que `BoardCombatAdapter` asigna un efecto. Distribuye **dos efectos por sección** una sola vez, antes de READY, reutilizando esa distribución en la ronda 1. También considera casillas sin sección como un grupo. **La distribución no se repite después:** `CombatSession.BeginRound()` solo llama a `SpawnRoundEffects` en la ronda 1; a partir de la ronda 2 nunca vuelve a tocar los efectos activos, así que una casilla consumida (o una que nunca tuvo efecto) se queda así el resto de la partida. Antes de este cambio se volvía a repartir al empezar cada ronda, lo que hacía parecer que el bono se repetía sin fin al moverse por el tablero, porque en la práctica casi cualquier casilla podía recibir un efecto nuevo en la siguiente ronda.

| Casilla | Efecto |
| --- | --- |
| Potencia | +2 a la próxima tirada de ataque/habilidad del héroe. Es un valor fijo: su `DiceSpec(1,2)` no se tira. |
| Restauración | Cura 1d6 PV. |
| Escudo | Concede 1d6 de escudo. (Antes se llamaba *Baluarte*; el id del catálogo sigue siendo `baluarte`.) |

Un efecto se consume al **comenzar el turno sobre esa casilla** o al **completar un movimiento hacia ella**. Colocar una carta durante preparación no lo consume inmediatamente.

### Objetos y recompensas

| Objeto | Comportamiento actual |
| --- | --- |
| Rebobinador temporal | Vuelve a lanzar todos los dados de la tirada pendiente, conservando bonos, mínimo, multiplicadores y curación diferida. |
| Sello del oscuro | Multiplica por 2 el total pendiente. |
| Dado trucado | Añade +4 al total pendiente; no cambia el número grabado en una cara. |
| Una pizca de veneno | Aplica -5 a la siguiente tirada de ataque del jefe. |
| Un paso atrás | Aplica -10 a la tirada, con mínimo 0, y cura 10 PV al usuario después de resolverla si sigue vivo. Permite superar los PV máximos. |
| Fragmento de luz | Protege a un héroe vivo hasta su próximo golpe letal, aunque pasen turnos o rondas. Sobrevive con 1 PV y queda inmune al daño el resto del turno en que se activa. |
| Turno extra | El héroe activo gana una acción y un movimiento más en su turno, y la recarga de su habilidad avanza uno. Sirve antes o después de actuar: usado después, vuelve a elegir acción al momento; usado antes, tras su primera acción vuelve a elegir en vez de pasar a moverse o terminar (`HeroCombatantState.ExtraActions`, marca del rayo en la placa mientras espera). Lo que no gaste se pierde al terminar el turno y el orden no cambia. No pide elegir héroe; no se puede usar con una tirada pendiente. (Sustituye a Botas ligeras, que solo daba un movimiento.) |
| Cañón de cristal | Inicia una tirada de 10d10 sin gastar la acción principal ni interrumpir otra tirada. Admite Rebobinador, Sello del oscuro, Dado trucado y Un paso atrás cuando los dados se detienen. El resultado modificado determina el acierto; la tirada base determina el daño. |

Para Cañón de cristal: el **total modificado ≤50** causa un retroceso compartido de **1d6** de daño normal a todos los héroes. Si supera 50, el daño depende de la **tirada base, antes de los objetos**: **≤60 / 61–70 / 71–80 / 81–90 / ≥91** infligen respectivamente **15 / 25 / 35 / 50 / 70** al jefe. Así, **53 ×2 = 106** conserva **15 de daño**, y **30 ×2 = 60** convierte un fallo en un acierto de **15 de daño**. Rebobinador cambia las caras base y conserva los modificadores, por lo que una nueva tirada sí puede cambiar el tramo de daño. La confirmación del objeto muestra el resultado proyectado y su efecto; la previsualización y la resolución usan la misma regla de `GlassCannonResolution`.

Los objetos sin héroe objetivo piden confirmación antes de consumirse (la ventana muestra lo que harán). **Los que se dan a un héroe (Fragmento de luz) se eligen en el tablero (24-11-2026):** al pulsar la carta, esta se vuelve dorada con un halo que late, la cámara pasa a la cenital y los héroes que pueden recibirla parpadean en dorado. El que está bajo el cursor queda fijo, y un clic sobre él aplica el objeto; elegirlo es la confirmación. Se cancela con clic derecho, Esc, el botón CANCELAR o pulsando otra vez la carta. Ya no hay botones con los héroes. Colores, ritmo del parpadeo y subida de la carta elegida se editan en la vista de `ManoObjetos`; el halo y el velo dorados de la carta, en `CartaObjeto`. La ventana de resultado muestra solo los cuatro objetos que modifican una tirada pendiente. La mano normal se oculta durante el lanzamiento, la ventana de resultado y las recompensas.

`StartingItems` es el **conjunto de objetos para ofertas**, no una lista que se otorgue completa al empezar. Se realizan tres elecciones iniciales de uno entre tres. Después se ofrece otro objeto al cruzar **80%, 60%, 40% y 20%** de PV del jefe: con sus 100 PV, una recompensa por cada 20 PV perdidos mientras siga vivo. Si un golpe cruza varios umbrales, las ofertas se encolan; un golpe letal termina el combate sin abrirlas. Cada tipo adquirido queda excluido de ofertas posteriores durante esa sesión, incluso si ya se consumió.

## Arquitectura y patrones de diseño

El proyecto separa reglas, datos y presentación, con inyección manual de dependencias. `CombatSession` no es un `MonoBehaviour` y no busca objetos de escena. Aun así, el dominio usa tipos y utilidades de `UnityEngine`; no es una biblioteca C# totalmente independiente del motor.

```mermaid
flowchart TD
    UI[Interfaces uGUI] --> Controller[CombatController]
    Controller --> Commands[ICombatCommand]
    Commands --> Session[CombatSession]
    Catalog[CombatCatalog: datos serializados] --> Session
    Session --> Spatial[ICombatSpatialService]
    Spatial --> Adapter[BoardCombatAdapter]
    Adapter --> Board[BoardManager3D y BoardSlot]
    Session --> Events[CombatEvent y PhaseChanged]
    Events --> Controller
    Controller --> Refresh[ViewStateChanged]
    Refresh --> UI
    UI --> Dice[CombatDiceView y PhysicalDiceArena]
    Controller --> Feedback[CombatFeedbackVfx: objetivo, vuelo e impacto]
    Dice --> Faces[Caras superiores verificadas]
    Faces --> Session
```

| Patrón / práctica | Implementación concreta | Para qué sirve y qué límites tiene |
| --- | --- | --- |
| **Command** | `ICombatCommand`, `BasicAttackCommand`, `AbilityCommand`, `MoveCommand`, `UseItemCommand`, `EndTurnCommand` | Encapsula las solicitudes de acción y devuelve `CombatCommandResult`. No implementa deshacer ni historial reproducible. |
| **State** | `ICombatState`, `CombatStateBase` y estados por fase en `CombatSession.cs` | Formaliza fases, entrada/salida y mensajes. Las validaciones/transiciones siguen concentradas en la sesión; cada estado no contiene toda su lógica. |
| **Strategy** | `ICardInteractionPolicy`, `ICombatItemBehavior`, `IRollResolution`, `IDiceRoller`, `IRandomSource` | Sustituye reglas de interacción, objetos, resolución y azar sin reescribir las interfaces. El plan del jefe (ataque, encadenar, golpe cargado) vive en `CombatSession.PrepareNextBossAction` y se describe con `BossActionKind`. |
| **Adapter** | `BoardCombatAdapter : ICombatSpatialService` | Traduce cartas/casillas de Unity a héroes, vecinos, posiciones y efectos del dominio. |
| **Observer** | Eventos de sesión, controlador, tablero, cartas e inventario | Refresca presentación ante cambios. Mantener simetría entre suscripciones y desuscripciones es esencial. |
| **Factory** | `CombatItemBehaviorFactory`, `CombatUIFactory`, builders del editor | Centraliza la creación de comportamientos y objetos visuales. Son fábricas simples, no una arquitectura Abstract Factory completa. |
| **Datos con ScriptableObject** | `CombatCatalog` y definiciones `[Serializable]` | Permite ajustar balance en Inspector. Cada héroe/habilidad es una definición anidada, no un asset separado. |
| **Inyección por constructor / Configure** | Constructor de `CombatSession`; métodos `Configure` de componentes | Permite sustituir azar y espacio para pruebas. El controlador sigue usando búsquedas de escena como fallback. |
| **Reutilización y caché** | Listas de cartas UI, buffers de raycast, índices de casillas, textos comparados antes de actualizar | Evita recreación continua y consultas repetidas. La reutilización de UI es un pool sencillo, no un servicio de pooling general. |
| **Instancia compartida sin estado** | `LockedCardInteractionPolicy.Instance` | Reutiliza la política de bloqueo. No hay un gran `GameManager` singleton que posea todas las reglas. |

### Flujo de fases

```mermaid
flowchart LR
    P[Preparation] --> I[ItemReward: tres elecciones iniciales]
    I --> A[PlayerAction]
    A --> R[RollDecision]
    R --> O[PostAction]
    A --> M[Movement]
    O --> M
    M --> A
    M --> O
    O --> N[Siguiente héroe]
    N --> A
    N --> B[BossTurn]
    B --> A
    R --> Q[ItemReward: umbrales del jefe]
    Q --> O
```

Es un esquema del ciclo habitual. `ItemTargeting` vuelve a la fase desde la que se usó el objeto; Cañón de cristal también conserva su fase de retorno. `Victory` y `Defeat` interrumpen el flujo, limpian las tiradas pendientes y los efectos del tablero. `PendingItemConfirmation` es una condición interna, no un valor adicional de `CombatPhase`.

### Responsabilidades que conviene preservar

- **`CombatSession` decide qué ocurre:** validación, iniciativa, consumo, daño, objetivos, fases y recompensas. Un botón desactivado no reemplaza una validación del dominio.
- **`CombatController` conecta la escena:** crea la sesión, registra cartas, escucha READY, cambia la política de interacción y coordina objetivo → dados → vuelo → impacto del jefe. Al caer un pecador, su carta se queda en su casilla en lugar de liberarla: deja de ser interactiva (colisionador desactivado, nunca vuelve a ser carta de turno) pero sigue bloqueando ese espacio a los demás, con el nombre y la vida atenuados en la placa. `BoardSlot.Occupant` sigue apuntando a la carta caída, así que `CanAccept` rechaza a cualquier otra carta para esa casilla; el resto de reglas (adyacencia, "detrás", presupuesto de acciones del jefe) ya filtraban por `IsAlive`, así que no dependen de si la casilla sigue ocupada.
- **`BoardManager3D` conserva la ocupación:** `TryPlace` / `Remove` actualizan los dos extremos de la relación `Card3D.Slot` ↔ `BoardSlot.Occupant`. No editar solo uno desde una nueva UI.
- **`Card3D` presenta movimiento:** interpolación, pose de origen, colisiones y notificaciones. No contiene PV ni reglas de daño.
- **Las UI leen estado y envían acciones:** no deben asignar PV, gastar objetos o inventar resultados de dados.

## Dados físicos: implementación y extensión

### Del lanzamiento del jugador al resultado

1. `CombatController` crea `CombatSession` con `physicalPlayerRolls: true` y `physicalBossRolls: true`.
2. Un ataque, habilidad o Cañón de cristal crea un `DiceRoll` pendiente con el `DiceSpec` real de esa acción. Todavía no hay caras resueltas.
3. `CombatRollUI` identifica la tirada por referencia y por `Revision`; inicia una sola presentación para cada intento en `CombatDiceStageUI`, independiente del panel de resultado. La persiana carmesí y dorada abre durante **`CombatPacing.DiceOpening` (0.6 s)** sobre el tablero oscurecido; la física comienza después de la apertura para que se vea el lanzamiento completo. Un cambio de bono no vuelve a lanzar los dados.
4. `CombatDiceView` crea una `PhysicalDiceArena`: bandeja de cubos, cuerpos rígidos y mallas convexas en una escena con `LocalPhysicsMode.Physics3D`.
5. La arena recibe orientaciones, velocidades y giro aleatorios. Aplica gravedad y avanza PhysX a pasos fijos de **1/60 s**, independientemente de la física global.
6. Para aceptar una cara exige baja velocidad lineal/angular, una normal alineada con `Vector3.up` con producto escalar **≥0.985**, contacto con el suelo y **0.35 s** de estabilidad. No acepta dados apilados, sobre un canto o fuera de la bandeja.
7. Cada dado que mantiene un reposo válido durante **0,35 s continuos** conserva su posición, orientación y valor mediante un cuerpo cinemático, aunque los demás dados sigan rodando o lo golpeen. **No hay relanzamientos automáticos** por duración ni por reposo sobre una arista: una tirada larga puede terminar por sí sola. A los **20 s de simulación** sin resultado válido para todos los dados se ofrece **VOLVER A LANZAR** y se espera la acción del jugador, sin aplicar daño ni sustituir caras por números aleatorios ocultos. Puede transcurrir más tiempo real si la aplicación se pausa o sufre una caída fuerte de rendimiento.
   Las paredes y los contactos entre dados son lisos, mientras que el suelo conserva fricción. Si un dado sigue quieto sin un apoyo válido durante **0,75 s**, se elimina temporalmente su fricción con el suelo para que la gravedad lo deslice hasta una cara; no se le aplica un impulso ni se cambia su posición u orientación por código. Al recuperar un apoyo válido, vuelve la fricción normal. Los materiales usan las reglas de combinación de [Unity](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/PhysicsMaterialCombine.html).
8. `CompletePhysicalRoll` verifica identidad, revisión, cantidad y rango de caras. Rechaza respuestas obsoletas o duplicadas. El combate aún espera la aceptación del jugador.
9. Los cuerpos conservan su orientación final; la cámara acerca el resultado. El color de la carta ilumina el dado y un halo, con **tres pulsos durante `CombatPacing.DiceGlow` (1.6 s)**, todavía en la pantalla de dados. En ese momento el texto de estado muestra **"RESULTADO N" en grande con una entrada con rebote**, donde N es solo la suma de los dados. Bonos, multiplicadores y mínimos no aparecen aquí: el cálculo completo se ve únicamente en la ventana de resultado que se abre después (también en las tiradas del Juez, que no tienen ventana).
10. Después del brillo, la persiana cierra y se desvanece durante **`CombatPacing.DiceClosing` (0.25 s)**. Solo al completar esa salida se abre `CombatRollGate`, con el resumen numérico de las caras, total, desglose, objetos y aceptación. **Conservar este orden: persiana → dados → brillo → cierre → ventana de resultado.** El Rebobinador vuelve a la apertura; cambiar bonos o cancelar un objeto conserva la etapa y las caras actuales.

**Modelos:** d6 = cubo; d8 = octaedro; d10 = trapezoedro pentagonal con diez caras de cometa. La misma tabla de caras define geometría, números y lectura. Las caras opuestas suman `lados + 1`. El d10 usa **1–10**, y el punto en `6.` / `9.` ayuda a distinguir la orientación de esos números.

Los materiales de dados, etiquetas, sombra de contacto y halo usan shaders propios incluidos bajo `Resources/Dice`, disponibles también en build. El brillo funciona sin bloom ni VFX Graph. La vista utiliza una cámara a `RenderTexture` con transparencia fuera de la bandeja; la ventana de resultado conserva su resumen estático. Los dados no empujan las cartas y la pantalla bloquea la interacción con el tablero. La cámara deja de renderizar al pasar al resultado. Al cerrar la tirada se liberan escena, malla, materiales y textura; desactivar temporalmente la UI conserva el intento y pausa también la apertura, el cierre y la física.

### Caras y modificadores son distintos

```text
FaceTotal        = suma de las caras superiores
BaseTotal        = FaceTotal + DiceSpec.Bonus
Subtotal         = BaseTotal + suma de RollModifier
AdjustedSubtotal = max(Minimum, Subtotal)
Total            = max(0, AdjustedSubtotal × Multiplier)
```

Por ejemplo, un d6 que muestra **3**, con Dado trucado **+4** y Sello **×2**, aplica **14**. El dado sigue mostrando 3: la UI explica el desglose. Rebobinador invalida las caras anteriores y lanza de nuevo conservando los modificadores.

**Alcance actual:** las tiradas de héroes, el 10d10 y los ataques del jefe son físicos y visibles. Restauración/Escudo y el retroceso del cañón conservan su resolución inmediata mediante `IDiceRoller` / `SeededDiceRoller`; sus efectos de curación, escudo y daño sí muestran feedback sobre las cartas, pero esos dados auxiliares todavía no abren una bandeja.

`physicalPlayerRolls` y `physicalBossRolls` son opcionales al construir una sesión: sus valores por defecto conservan las simulaciones de reglas con semilla. `CombatController.randomSeed` separa cuatro flujos para objetivos, efectos espaciales, dados automáticos y recompensas. **No determina los lanzamientos físicos visibles**, que tienen su propia inicialización. No asumir reproducción idéntica entre máquinas de una simulación PhysX.

`DiceSpec` admite otros números de lados, pero los modelos físicos implementados son **6, 8 y 10**, con un límite de **20 cuerpos por bandeja**. Para añadir otro dado se debe extender `DiceGeometry`, garantizar caras de lectura válidas en reposo y ampliar la validación. No basta con cambiar `Sides` en el catálogo.

### Ataques del jefe y feedback del tablero

`PrepareNextBossAction()` reserva un `PendingBossAction` con jefe, `BossActionKind` (`Attack`, `Chain` o `ChargedStrike`), objetivos, tirada y modificadores. Es idempotente: invocarlo otra vez conserva la misma acción pendiente sin elegir otra víctima, consumir veneno ni descontar PV; devuelve un `CombatCommandResult`. `CompletePhysicalBossRoll()` valida y guarda las caras superiores; todavía no aplica daño. `ResolvePendingBossAction()` confirma esa acción al llegar el proyectil, rechaza confirmaciones duplicadas y entonces aplica las reglas y avanza el turno. `ExecuteNextBossAction()` conserva la ejecución inmediata para sesiones con dados de semilla.

**Encadenar** no tiene tirada: `CombatController.RunBossTurn` reproduce `CombatFeedbackVfx.Chain` (cadenas que vuelan desde el jefe, envuelven la carta y cierran el candado) y después resuelve la acción, que publica un evento `Chain` por objetivo. El candado (`ChainLockActor`) es un actor **persistente** del overlay: sigue a la carta durante los turnos de los héroes, se tensa durante la carga y estalla en el impacto del golpe cargado o al caer el héroe; al empezar cada beat de turno o ronda `SyncLocks()` lo reconcilia con `IsChained`, así que sobrevive a un `Clear()`. Todo lo que dibuja cabe dentro de la huella en pantalla de la propia carta: no toca a las vecinas ni a la placa. Se dibuja en un segundo canvas del overlay (`CombatFeedbackUnderlay`, orden 10, con su propio `VfxQuadBuffer`), por debajo del menú de acciones (20) y de la mano (15): al abrir el detalle de una carta encadenada, el panel tapa el candado en vez de quedar debajo de él. **Juicio Encadenado** reproduce `Charge` (4 s de anticipación bloqueante con `ChargeActor`), la persiana de dados, `Travel(..., charged: true)` (cometa cargado) y el beat de daño en modo cargado (`ChargedDamageTitle`, impacto doble, congelación ×2,4, sacudida y destellos mayores, cadenas rotas). Con dos objetivos, ambos eventos de daño llegan en el mismo fotograma y se fusionan en un solo beat.

`CombatFeedbackVfx` consume eventos estructurados y los convierte en **beats secuenciales**: cada evento (o grupo de eventos simultáneos del mismo origen, como un ataque de área o una curación a varios aliados) se reproduce uno detrás de otro con pasos programados (anticipación → proyectil → impacto → cifra → siguiente). Los beats se construyen al empezar, por lo que los objetivos que llegan en el mismo fotograma se fusionan en una sola secuencia. Dibuja una capa uGUI proyectada sobre las cartas con `CombatVfxGraphic` (quads con texturas suaves generadas en runtime: punto difuso, anillo y chispa, en capas aditiva y normal), imágenes con shaders propios de `Resources/Vfx` (sunburst, viñeta radial, estallido de impacto, onda de choque y cúpula hexagonal de escudo) y un sistema de partículas ligero por efecto. No necesita sprites, plugins ni postprocesado.

Referencias de diseño usadas: el aura sunburst, la viñeta radial y los shaders de impacto/onda del proyecto *manners.exe* (adaptados de URP a shaders uGUI del Built-in RP) y las convenciones de juegos de cartas digitales: anticipación → énfasis → resultado y golpe con lunge tipo Hearthstone, cifras que "se clavan" a la carta como sus salpicaduras de daño, un solo título grande por momento tipo Legends of Runeterra, resolución secuencial de un evento a la vez tipo Marvel Snap, telegrafiado de objetivo y flechas de ataque tipo MTG Arena, iconos en lugar de palabras para intenciones y estados tipo Slay the Spire y Pokémon TCG Live, y la iconografía consistente de palabras clave de MTG Arena (el mismo pictograma significa siempre lo mismo). Las duraciones siguen la pauta de lectura de subtítulos/toasts (3 s de base más ~0,5 s por palabra): ningún título permanece menos de 4 s.

**Lenguaje de lectura.** Un solo canal de texto: una **tarjeta de título** de una línea (sin subtítulo) con un pictograma y un color, situada **bajo el tablero**, en la franja que ocupa la mano de objetos mientras el jugador actúa. La mano se oculta durante cada beat, así que la tarjeta nunca tapa al jefe, las secciones ni los paneles de vida que flotan sobre las cartas, y se lee como un subtítulo junto a la acción. Los colores repiten el significado: **rojo** = los héroes reciben daño o el jefe amenaza, **dorado** = los héroes actúan o el jefe recibe daño, **verde** = curación, **azul** = escudo, **púrpura** = objetos y casillas especiales. Los pictogramas (`CombatVfxIcons`, pintados en runtime como campos de distancia) son: espada (ataque, bono de ataque), corazón agrietado (PV perdidos), cruz (curación), escudo (escudo, inmunidad), escudo agrietado (escudo consumido, bloqueo), dado (tirada, bono de tirada, turno de héroe), mira (objetivo señalado), calavera (caída, derrota), estrella (casilla especial, habilidad, victoria), frasco (objeto), chevrones (movimiento), llama (turno del jefe), triángulo de aviso (fase del jefe, carga del golpe), cadena (pecador encadenado, golpe cargado) y candado (cadenas cerradas). Las cadenas y el candado del tablero se dibujan con dos texturas más del overlay (`VfxTexture.Link`, un eslabón ovalado, y `VfxTexture.Lock`), en una capa aditiva de brillo bajo una capa opaca de hierro oscuro. Sobre las cartas solo aparecen **cifras con icono** ("−7" con corazón, "+4" con escudo, "+2" con dado), pegadas al borde superior de la carta y con un fondo oscuro difuso; nunca frases.

- **Reacciones físicas:** `CombatantVisualFx` (en cartas y jefe) aplica destellos de color con `MaterialPropertyBlock`, tinte persistente para caídos, sacudidas, saltos y lunges sobre la pose de reposo, y la restaura exactamente al terminar. Si la carta empieza un movimiento real, la reacción se aborta. `CardTurnIndicator.Suppressed` pausa el pulso de turno mientras hay un destello.
- **Cámara:** `CombatCameraShake` añade sacudida por *trauma* y *punch* de campo de visión en impactos, telegrafiado, fases y desenlace. Con `DirectorCamara` en la escena la sacudida queda *conducida*: no toca la cámara y el director suma sus desplazamientos al plano que esté recorriendo; sin director, captura y restaura la pose base como antes.
- **Placas de nombre y vida:** viven **como hijo `Placa` de cada carta y del jefe**, instancias anidadas de `Resources/UI/PlacaEstadoHeroe.prefab` (1,2 × 0,5 unidades) y `PlacaEstadoJefe.prefab` (1,6 × 0,64). Posición, rotación, tamaño, fuentes y colores se editan en el prefab de la placa o en la carta; el componente `CombatStatusPlate` de la raíz guarda las referencias (nombre, texto de vida, relleno y franja fantasma de la barra, chip de escudo con icono y texto, destello) y la opción `faceCamera` (apagada: la placa conserva la rotación con la que la dejaste). `CombatCardStatusUI` adopta la placa hija y solo escribe valores y anima el impacto; si una carta no tiene placa hija, instancia el prefab desde Resources y la mantiene sobre la carta por código, y si tampoco existe la construye por código, orientada a la cámara y escalada con la distancia como la carta. Al no salir de esa huella no puede pisar otra carta, al jefe ni otra placa; ya no hay carriles alternos ni compensación de perspectiva. Contiene el nombre, la barra con el número encima ("22/22"), solo si hay escudo un chip azul a la derecha con el pictograma de escudo y la cantidad, y solo mientras la habilidad está en cooldown un chip púrpura a la izquierda con un reloj de arena y los turnos que faltan (`CooldownChip` en el prefab; el número de vida cede espacio a los chips visibles). Las cifras flotantes se apilan justo encima de la placa (`ViewRoot`). La placa retiene sus valores (`HoldPresentation`) desde que se encola el evento hasta que el feedback muestra el impacto (`ReleasePresentation`), y entonces drena la barra con una franja fantasma retardada, cuenta el número, destella (rojo, verde o azul) y da un pequeño *punch*. Un tiempo límite de 12 s libera la retención si se cancela la presentación (los beats duran ahora al menos 4 s y pueden encolarse varios antes del impacto).
- **Daño:** cifra roja "−N" con corazón agrietado por los PV realmente perdidos; el escudo consumido se muestra aparte ("−N" azul con escudo agrietado, apilado encima), el bloqueo total como "−N" azul con cúpula agrietada y el título "X BLOQUEA EL GOLPE · ESCUDO −N", la inmunidad como "INMUNE" con escudo y el cero como "SIN DAÑO". `CombatEvent.AbsorbedAmount` y `PreventedByImmunity` distinguen los casos sin analizar el texto del registro. Los golpes con daño aplican hit-stop, sacudida y punch de cámara proporcionales, destello de pantalla y, si un héroe pierde PV, un pulso de viñeta roja. El estallido de impacto mide unas 6–8 veces el radio de la carta; el anillo se expande hasta 9 radios. Las cifras flotantes se colocan sobre la placa de su carta y nunca encima de otra cifra, del título, del banner de fase ni de otra placa: si arriba no hay sitio (un plano cercano), se ponen al lado de la placa. Guardan su sitio respecto a la carta, no a la pantalla, así que la siguen cuando la cámara se mueve.
- **Curación y escudo:** onda verde con motas ascendentes y cruces, o cúpula hexagonal azul; si el origen es otro héroe, primero viajan motas desde el origen a cada objetivo.
- **Títulos:** `CombatAnnouncementUI` es un único canal centrado con tres pesos: *Event* (quién hace qué a quién: "CLEOPATRA CURA A FILIPPO · +5 PV"), *Major* (turno, ronda, fase, caída, con sunburst) y *Outcome* (victoria/derrota, a pantalla completa en el centro). Los anuncios de turno y ronda duran `turn` (1,5 s, solo dicen quién actúa); el resto de títulos respeta `readHold` (1,5 s). Cada beat registra su título con `Title(beat, at, …)` y este permanece hasta que el beat termina; un título nuevo sustituye al anterior con un intercambio corto, y una línea temporizadora muestra cuánto queda. El texto se ajusta a una sola línea reduciendo el tamaño de fuente hasta un mínimo; no hay subtítulos. `TryGetOccupiedRect` expone la tarjeta para que las cifras la esquiven. Un turno que llega en el mismo fotograma que una ronda se fusiona en "RONDA N · TURNO DE X".
- **Otros eventos:** habilidades (aura + onda + "FILIPPO USA RABIA TEMERARIA"), bonos ("FILIPPO · +6 A SU PRÓXIMO ATAQUE" con "+6" y espada sobre la carta), fases del jefe ("EL JUEZ ENTRA EN SENTENCIA CRECIENTE" con "+2" y espada sobre el jefe), casillas especiales y objetos reciben título y efecto sobre la carta. Fusiones para no repetir texto: la activación de una casilla y su efecto del mismo fotograma forman un beat ("CASILLA BALUARTE · NICOLÁS +4 ESCUDO"); el uso de un objeto y sus efectos del mismo fotograma forman un beat (el uso es el título, los efectos con cantidad son cifras: "−5" con dado sobre el jefe para Una pizca de veneno); un movimiento del jugador es silencioso (solo un anillo de foco), y el aviso de movimiento adicional que lo acompaña también. Los objetos usados en la ventana de tirada muestran su título la mitad de tiempo para no frenar la modificación de la tirada.
- **Amenaza:** durante la fase del jefe una viñeta roja persistente oscurece los bordes (`SetThreat`).
- **Interacción:** `CombatController.IsPresentationBusy` bloquea acciones durante la secuencia y oculta temporalmente mano y recompensas para que el impacto sea visible. El banner de fase muestra "Resolviendo la acción…" mientras tanto. Todo usa tiempo no escalado; el hit-stop congela solo el reloj de la presentación.

El jefe tiene su propia instancia `BossDiceStage` y no abre el panel de modificación del jugador. Desactivar/reactivar el controlador conserva la acción pendiente y la tirada; reanuda la presentación sin aplicar un segundo impacto. Una simulación que falle espera el botón **VOLVER A LANZAR**, manteniendo los objetivos y modificadores de esa acción.

## Mapa del repositorio

```text
Assets/DescensoCartas3D/
  Scenes/         MesaAuto.unity; MesaCartas3D.unity
  Prefabs/        Carta.prefab; Casilla.prefab
  Materials/      mesa, jefe, casillas y colores de cartas
  Shaders/        FlatColor.shader para superficies del tablero
  Resources/
    CombatData/   DefaultCombatCatalog.asset
    Dice/         DiceSurface.shader; DiceLabel.shader; DiceHalo.shader; DiceContact.shader
    Vfx/          UIAdditive, UIBlend, UISunburst, UIRadialVignette, UIImpactBurst, UIShockwave, UIShieldDome (shaders uGUI)
  Scripts/        tablero, cartas, interacción y rendimiento
    Combat/       dominio, sesión, objetos, recompensas, dados y UI
  Editor/         generación de assets/escena/UI y validación de dados
Packages/         manifest.json y packages-lock.json
ProjectSettings/  versión, render, física, entrada y escena incluida en build
```

### Tablero y servicios

| Archivo en `Scripts/` | Responsabilidad |
| --- | --- |
| `BoardSection.cs` | Elige el poliominó conectado de la sección y muestra u oculta sus casillas de escena; generación por prefab solo como respaldo. |
| `BoardManager3D.cs` | Registro, ocupación, índice por sección/coordenada, vecinos, destinos y resaltado. |
| `BoardSlot.cs` | Estado de casilla, punto de colocación, color de efecto y `MaterialPropertyBlock`; `section` y `gridPosition` serializados desde la escena. |
| `Card3D.cs` | Identidad `CardKey`, reposo, interpolación, habilitación de colliders y `PoseChanged`. |
| `CardPlacementChange.cs` | Valor que describe carta, origen, destino y si fue un movimiento. |
| `CardInteractionPolicy.cs` | Políticas de preparación, bloqueo y movimiento autorizado. |
| `TableInteractionController.cs` | Máquina de interacción `Idle / MaybeDrag / Dragging / Selected / Busy`; umbral de arrastre y cancelación. |
| `BoardPointerHitService.cs` | Raycasts sin asignación de arrays, con caché por fotograma/cámara/puntero y filtrado de cartas/casillas. |
| `ReadyController.cs` | Contador, condición de selección exacta y evento de comienzo. |
| `CardTurnIndicator.cs` | Brillo de una carta de héroe: pulso del héroe activo y parpadeo dorado cuando un objeto pide héroe (`SetTarget`/`ClearTarget`, tiñe la carta en vez de aclararla), con restauración de colores y `Suppressed` para ceder el color a un destello. |
| `CombatantVisualFx.cs` | Reacciones de carta/jefe: destello, tinte, sacudida, salto y lunge sobre la pose de reposo. |
| `GamePerformanceBootstrap.cs` | Límite de fotogramas, `FramePacingGovernor`, `PerformanceFrameBudget` y `PhysicsQuerySync`. |
| `GamePerformanceDiagnostics.cs` | Contadores y muestras `[DESCENSO_PERF]` usando `ProfilerRecorder`. |

### Combate y presentación

| Archivo en `Scripts/Combat/` | Responsabilidad |
| --- | --- |
| `CombatData.cs` | Enumeraciones, `DiceSpec`, definiciones serializables, descripciones y paleta de efectos. |
| `CombatCatalog.cs` | Asset de configuración y valores de fallback; resolución de héroes por clave. |
| `CombatDomain.cs` | Eventos, azar, tiradas/modificadores, estados de combatientes, daño y contrato espacial. |
| `CombatCommands.cs` | Comandos, resultados de comando, estrategias de resolución y aplicación de efectos. |
| `CombatSession.cs` | `PendingRoll`, reglas de sesión y estados de combate. Es el archivo central y de mayor tamaño. |
| `CombatController.cs` | Orquestación de MonoBehaviours y adaptación de la sesión a la escena. |
| `BoardCombatAdapter.cs` | Relación héroe-carta, adyacencia, posiciones y generación/consumo de efectos. |
| `BossAbilityBehaviors.cs` | Estrategias de habilidad del jefe y su fábrica. |
| `PendingBossAction.cs` | Objetivos y tirada reservados para una acción del jefe pendiente de impacto. |
| `CombatItemBehaviors.cs` | Validaciones y efectos de cada objeto, con su fábrica. |
| `CombatInventory.cs` | Tipos de objetos disponibles, usos y consumo. |
| `CombatRewardSystem.cs` | Ofertas, elección sin tipos repetidos y detección de umbrales de PV. |
| `DiceGeometry.cs` | Mallas numeradas y lectura de caras superiores. |
| `PhysicalDiceArena.cs` | Simulación física, bandeja, reposo y recuperación de dados inválidos. |
| `CombatDiceView.cs` | Render de la bandeja, etiquetas, cámara y brillo del resultado. |
| `CombatDiceStageUI.cs` | Teatro compartido por héroes/jefe: persiana, apertura, lanzamiento, brillo, cierre y reintento. Solo dice "RESULTADO N" con la suma de los dados (`ResultLabel`, probado en EditMode). |
| `CombatRollUI.cs` | Coordina dados → resultado. La ventana de resultado (`CombatUI/CombatRollGate`, autorizada en escena) se lee de arriba abajo: acción con pictograma y quién la hace; caras de los dados y **una sola ecuación de fichas** (dado · +bono · ×multiplicador · = TOTAL destacado) con solo los términos que se aplicaron; efecto al aceptar con icono; objetos que modifican la tirada; botón ACEPTAR con el total. El código solo crea caras, fichas y cartas. |
| `CombatPacing.cs` | `CombatPacingProfile` (serializado en el controlador) y `CombatPacing` (valores estáticos) con todas las duraciones de la presentación. |
| `CombatFeedbackVfx.cs` | Beats secuenciales de al menos `readHold` (1,5 s): telegrafiado, anticipación, proyectiles, impactos, curas, escudos, caídas, fases, turnos, rondas, títulos, cifras con icono y retención de barras. Sus actores no dibujan: lanzan los prefabs de `Resources/Vfx/CatalogoVfx`, los siguen y los paran. |
| `CombatVfxGraphic.cs` | `VfxQuadBuffer` y capas uGUI de quads: ya no lo usa la presentación del combate (queda como utilidad). |
| `CombatVfxLibrary.cs` | Pool de imágenes con shader de `Resources/Vfx`; hoy sólo sirve la viñeta de amenaza y de golpe. |
| `CombatAnnouncementUI.cs` | Tarjeta de título de una línea con icono, tres pesos (evento, mayor, desenlace) y línea temporizadora. |
| `CombatVfxIcons.cs` | Pictogramas pintados en runtime como campos de distancia (espada, corazón, cruz, escudo, dado, mira, calavera…). |
| `CombatCameraShake.cs` | Sacudida de cámara por trauma y punch de FOV; `Driven` cuando la mueve el director, `Intensity` para reducirla o apagarla. |
| `CombatCameraDirector.cs` | Director de cámara del combate: lee la fase y el beat, elige plano y mezcla la cámara hasta él; teclas Tab (cenital) y C (fija). |
| `CombatCameraShot.cs` | Plano de cámara colocado a mano (pose, FOV, segundos de transición) con gizmo de encuadre 16:9. |
| `CombatCameraShotRules.cs` | Gramática de la cámara como función pura: qué plano pide cada fase y cada beat (probada en EditMode). |
| `CameraOrbitPose.cs` | Pose como órbita alrededor del punto de la mesa al que se mira y mezcla con curva Hermite que conserva la velocidad (probada en EditMode). |
| `CombatBeatInfo.cs` | Lo que muestra el beat en curso de `CombatFeedbackVfx` (tipo, quién actúa, sobre quién), tal como lo lee la cámara. |
| `CombatActionMenuUI.cs` | Tooltip de inspección y detalle de carta con acciones. Requiere la UI creada en escena. El detalle es un modal: `DetalleCarta` lleva su propio canvas (orden 120), por encima del HUD, la mano de objetos y los valores flotantes. Vida y escudo van como números sobre sus gemas. Al hacer clic, la carta vuela de la mesa a la carta grande del detalle girando sobre su eje y el panel aparece sobre ella; con Regresar o Esc vuelve a su sitio (grupo *Vuelo de la carta al detalle* del componente en `MesaAuto`: activarlo, duración de ida y vuelta, vueltas, arco, fundido y rectángulo de llegada). También contiene `CombatUIFactory`. |
| `CombatCardFlight.cs` | La copia que vuela: duplica solo el aspecto de la carta (modelo e ilustración, con su brillo) y oculta la del tablero y su placa mientras tanto. Va en línea recta en pantalla y crece de forma pareja; al frente queda de cara a la cámara y cabe en el rectángulo de llegada (`Content/CardColumn` por defecto), así que moverlo en el prefab mueve dónde aterriza. |
| `CombatKeywords.cs` | Palabras clave de posición (`adyacentes`/`ortogonal`, `detrás`, `frente`): las encuentra en una descripción y las colorea o enlaza (lógica pura, probada en EditMode). |
| `CombatKeywordText.cs` / `CombatKeywordTextPro.cs` | Hacen parpadear en rojo las palabras clave de un texto uGUI o TextMeshPro y, con el cursor encima, muestran su dibujo. La versión TMP puede leer la habilidad de una carta del catálogo (`abilityOfCard`), como en la selección de personajes. |
| `CombatKeywordTooltipUI.cs` | El dibujo de una palabra clave (prefab `TooltipPalabraClave`, canvas propio con orden 130): sección 3 × 2 con el Juez arriba, la carta del héroe y las casillas afectadas parpadeando. Sin texto. |
| `CombatButtonFx.cs` | Aspecto y animación de todos los botones de combate: crece y se ilumina con el cursor, se hunde al pulsar, rebota al soltar y se vuelve gris cuando no se puede usar. Sustituye la transición de color de uGUI. |
| `CombatPanelPop.cs` | Aparición de un panel (fundido y crecimiento de 0,16 s); lo llevan el panel del detalle y la confirmación de objeto. |
| `CombatLabelObstacle.cs` | Marca un elemento del HUD que los valores flotantes no pueden tapar (READY, contador, pausa, registro, botón de objeto, placas de estado). Se añade a mano a cualquier otro. |
| `CombatCardStatusUI.cs` | Instancia el prefab de placa de su carta o del jefe, lo orienta a la cámara y escribe nombre, vida y escudo; drenado animado, franja fantasma, destello y retención hasta el impacto. |
| `CombatStatusPlate.cs` | Raíz de los prefabs de placa: referencias a sus textos, barra, chip de escudo y destello, más la elevación sobre la carta. |
| `Vistas/*.cs` | Un componente *vista* por prefab de UI (referencias a sus textos, imágenes y botones, y números de maquetación); `CombatUIViews` los resuelve desde la escena o desde `Resources/UI`. |
| `CombatPhaseBannerUI.cs` | Fase actual, instrucción y animación de aviso. |
| `CombatMonitorUI.cs` | Registro compacto y `SpanishCombatLogFormatter`. |
| `SpecialSlotTooltipUI.cs` | Tooltip de la casilla especial bajo el cursor. |
| `CombatItemCardUI.cs` | Carta de objeto reutilizable y componente interno `CombatItemCardMotionUI`. |
| `CombatItemHandUI.cs` | Mano en abanico, la carta en uso en dorado, el héroe de un objeto elegido en el tablero (parpadeo, cursor y clic) y botón de contexto (confirmar tirada, terminar turno, cancelar). Se aparta (fundido de `coverFadeSeconds` en `ManoObjetos`) mientras una carta de héroe vuela al detalle o lo tiene abierto. |
| `CombatItemOfferUI.cs` | Presentación/selección de las ofertas de recompensa. |
| `CombatItemConfirmationUI.cs` | Confirmación de consumo y explicación de su impacto. |

### Escenas, prefabs y herramientas del editor

`MesaAuto` es la escena completa del prototipo: cámara, luz, mesa, jefe, mano actual de **tres cartas** (`Carta_1`, `Carta_2`, `Carta_3`), tres secciones con sus 6 casillas ya colocadas, selección, READY, detalle de acciones y el marco de la ventana de tirada (`CombatUI/CombatRollGate`, inactivo hasta que hay una tirada). Es la única habilitada en `EditorBuildSettings.asset`. Pecador 1 y Pecador 2 existen en el catálogo, pero sus cartas no están colocadas en esta versión de la escena. El generador vuelve a crear una mano de cinco.

`MesaCartas3D` conserva una escena anterior de tablero y preparación con las cinco cartas. No tiene la misma configuración de combate ni la UI de acciones de `MesaAuto`; no usarla como referencia equivalente para validar el ciclo completo. Los prefabs `Carta` y `Casilla` son cubos con `Card3D` y `BoardSlot`, respectivamente. Los dados son independientes de esos prefabs.

| Menú `Tools/Descenso al Infierno/…` | Efecto |
| --- | --- |
| **Generar todo (escena + prefabs)** | `SceneAutoBuilder.Build`: genera/reconfigura materiales, prefabs y guarda una nueva `MesaAuto`. **Puede reemplazar ajustes manuales de esos assets.** |
| **Crear catálogo de combate por defecto** | `CombatCatalogAssetBuilder`: crea el asset si falta; conserva uno existente. |
| **Build → Empaquetar app macOS para enviar** | `MacBuildPackaging`: empaqueta una `.app` existente con permisos Unix para enviarla desde Windows; también se ejecuta automáticamente al terminar un build de macOS en Windows. |
| **Crear UI de carta y acciones** | `CombatCardActionSceneBuilder`: crea/conecta el detalle y tooltip de acciones en la escena activa y la guarda. |
| **Validar dados físicos** | `DiceValidation.Run`, en Play Mode: comprueba geometría, física y conexión con las reglas. |
| **Validar secuencia del jefe** | `BossPresentationValidation.Run`: comprueba objetivos, resolución diferida, modificadores, el ciclo de cadenas y golpe cargado, el bloqueo de movimiento, la fase 2 y los eventos de daño sin alterar la partida. |
| **Validar objetos y casillas especiales** | `CombatRulesValidation.Run`: sin Play Mode. Comprueba los modificadores de Cañón de cristal, la separación entre resultado y daño, umbrales, retroceso, previsualizaciones, repetición y ataques normales; también que las casillas especiales no se regeneren al cambiar de ronda. |
| **Encuadrar cámara sobre el tablero** | `CameraFramingTool.Frame`: calcula la pose de cámara que encuadra la rejilla completa de las secciones y el jefe para 16:9 y la escribe en la escena abierta (con Undo). |
| **Cámara → Crear director y planos de cámara** | `CameraShotBuilder`: crea `DirectorCamara` con `Plano_Mesa`, `Plano_Tactico`, `Plano_Jefe` y `Plano_Final`, y `PlanoFoco` en `Carta.prefab`, encuadrados desde las casillas, placas y jefe reales. Solo crea lo que falte (con Undo). |
| **Cámara → Recalcular encuadre de los planos** | Igual, pero sobrescribe las poses de los planos que ya existen (Undo en la escena; el prefab se guarda). |
| **Cámara → Capturar planos (PNG)** | `CameraShotCapture`: renderiza cada plano por la Main Camera, con las cartas en casillas difíciles y las bandas del HUD sombreadas, en `production/qa/evidence/camara`. |
| **Generar casillas de las secciones (3 × 2) en escena** | `BoardGridBuilder.Build`: coloca bajo cada sección sus 6 instancias de `Casilla.prefab` con sección y coordenada asignadas, y alinea `bossClearance`, `cellSize` y `spacing` de la sección. |

El generador de escena asigna inicialmente el mismo material de carta a las cinco cartas; los colores personalizados guardados en escena pueden diferir. El color de los dados del jugador se toma del material de la carta activa; los del jefe usan carmesí.

Los paneles de combate son prefabs de `Resources/UI`: cada clase de UI resuelve su vista (la instancia de la escena bajo `CombatUI` o, si no está, el prefab) y sólo le escribe datos; ninguno se construye ni se reestiliza por código. La excepción relevante es `CombatActionMenuUI`: si falta su jerarquía de escena, registra un error y se desactiva. El bootstrap del controlador puede crear un `CombatSystem` si encuentra tablero y no hay controlador, pero no sustituye esa preparación de UI.

## Identidad visual (Castlevania: Belmont's Curse)

El primer nivel copia la composición y la paleta de la arena teal de referencia (plataforma flotante sobre un abismo de niebla, ruinas, rocas, cadenas, luz cian, rojo sólo como acento) y la dibuja con el lenguaje de *Belmont's Curse*: tinta, tonos planos y efectos de animación cel por capas. El estudio de ese lenguaje está en [`Docs/VFX/belmont/Estudio_VFX_Belmont.md`](Docs/VFX/belmont/Estudio_VFX_Belmont.md).

**Regla de trabajo: todo se edita en el Inspector.** El aspecto vive en prefabs, materiales, texturas y un catálogo, no en el código. El código sólo enlaza datos (qué texto va en qué etiqueta, qué prefab nace en qué carta). Los menús de **Tools → Descenso al Infierno** crean lo que falte y nunca sobrescriben lo que ya existe; para rehacer algo desde el código hay entradas "Regenerar" aparte, con aviso.

| Qué quieres cambiar | Dónde se edita |
| --- | --- |
| Un panel de la UI de combate (tamaño de un texto, colores, posiciones) | Su prefab en `Resources/UI/` (`CartaObjeto`, `ManoObjetos`, `OfertaObjetos`, `ConfirmacionObjeto`, `BannerFase`, `RegistroCombate`, `TooltipCasilla`, `TooltipCarta`, `TooltipPalabraClave`, `DetalleCarta`, `VentanaTirada`, `TeatroDados`, `Anuncios`, `ValorFlotante`, `PlacaEstadoHeroe`, `PlacaEstadoJefe`). Cada raíz lleva un componente *vista* (`Scripts/Combat/Vistas/`) con las referencias y los números de maquetación. Los paneles fijos tienen además una instancia bajo el canvas `CombatUI` de `MesaAuto` para colocarlos a mano. |
| Un efecto (forma, tamaño, colores, tiempos, número de partículas) | Su prefab en `Prefabs/Vfx/`: una raíz con `VfxCel` y un hijo por capa (`ParticleSystem`). Se previsualiza en la escena con los controles de partículas. |
| La paleta de una familia de efectos | El material `Materials/EfectosCel/M_Cel_<Paleta>` (núcleo, cuerpo, sombra, tinta, grosor de la tinta, hervor del contorno). |
| Qué efecto se usa en cada momento, y su tamaño general | `Resources/Vfx/CatalogoVfx.asset` (`VfxCatalogo`): ataques por sabor (fuego arcano, hierro, luz, sangre), lo que recibe quien es golpeado, señales de turno, golpe cargado del Juez, casillas y objetos. |
| El entorno (mover una torre, quitar una roca, cambiar una cadena) | El prefab `Prefabs/Entorno/Entorno_Abismo` (instanciado en `MesaAuto`) y las piezas que anida (`Isla`, `Torre`, `Arco`, `Muro`, `Columnata`, `Puente`, `Roca_A/B/C`, `Cristales`, `Brasero`, `Brasero_Juez`, `Cadena`). |
| Niebla y luz de las piedras | Componente `AmbienteAbismo` en la raíz de `Entorno_Abismo`. |
| Colores de piedra, roca, hierro, oro, cristal | Materiales `Materials/Entorno/M_*` (shader `Descenso/Entorno/PiedraCel`). |
| El cielo del pozo (degradado en tres zonas planas y rayos de borde duro) | `Materials/Entorno/M_Cielo_Abismo`, asignado al componente `Skybox` de la Main Camera. |
| Contorno de tinta, resplandor, saturación, viñeta | Componentes `ContornoTinta` y `PostBelmont` de la Main Camera. Un material de `PiedraCel` con **Sin aristas de tinta** activo (todos los del escenario: rocas, raíz y muro de la isla, suelo, ruinas, braseros y cristales) recibe línea solo en su silueta, no entre sus caras. |
| Piedra del escenario (rocas, ruinas, suelo, muro de la isla, braseros y cristales) | `Shaders/Entorno/PiedraCel.shader`. Todo el escenario va en **dos tonos planos sin textura** (sombra = medio, canto 0), con solo la silueta entintada; `_VariacionPieza` hace que cada pieza salga un poco distinta según su posición (0 = todas iguales). `_SuavizadoBandas` funde el corte entre bandas de luz (0,03 en `M_Roca`, para las rocas que se mecen). |
| Las casillas (colores de estado, halo, brillo) | `Prefabs/Casilla.prefab` (`BoardSlot`: colores, `cuerpo`, `halo`) y `Materials/Entorno/M_Casilla_Pintada`. |
| Los colores de lectura del combate (daño, héroe, curación, escudo, objetos, muerte) | `Resources/Vfx/CatalogoVfx.asset`, sección "Colores de lectura". |
| Los pictogramas de cifras y títulos (espada, corazón, dado, calavera…) | Los PNG de `Resources/UI/Iconos/`. |
| Una textura pintada (la cadena y el atlas de efectos; el escenario ya no usa texturas) | Los PNG de `Art/Generado/`. Se pueden retocar a mano; el código que los pinta está en `Editor/Arte/` y sólo los reescribe con **Arte → Repintar todas**. |

### Cómo está hecho

| Pieza | Dónde | Qué hace |
| --- | --- | --- |
| Texturas pintadas | `Editor/Arte/*.cs` (C# puro, sin UnityEngine) → `Art/Generado/` | Un pintor por distancias con signo: línea de tinta de grosor irregular, tonos planos en escalones, filetes de luz y sombra. `Losa` (plataforma con sello, anillos de losas, runas, conductos cian, canto almenado con oro), `Mobiliario` (casilla y altar del Juez con la espada-balanza), `Piedra` (sillería, roca de cómic, cadena, guion, ruido) y `Vfx` (atlas de formas). `ArteGenerado` las escribe en el proyecto y configura su importación. Las de la losa, la casilla, el altar, la sillería y el ruido ya no las usa ningún material del escenario (DAI-24): siguen generándose. |
| Atlas de efectos | `Art/Generado/Vfx/T_Vfx_Atlas.png` (8 × 8 celdas) | Cada celda es un **campo**, no un dibujo terminado: R = tono, G = orden de erosión, B = hebras, A = distancia a la silueta. Formas: lenguas de fuego, volutas, cometas, nubes, hebras de humo, tajos, garra, estocada, brochazos, estrellas de puntas desiguales, chispas, líneas de velocidad, destellos, manchas, gotas y rociados de sangre, grietas, esquirlas, cascotes, plumas, cruces, escudo, candado, espada, cantoneras, runas, ojos, cristales. Los índices están en `Arte.Vfx`. |
| Shader de partícula cel | `Shaders/VFX/CelParticula.shader` | Corta el campo en tinta + tres tonos planos con la paleta del material. El **alfa del color de la partícula es vida, no opacidad**: al bajar, la forma se erosiona en el orden pintado, siempre con borde nítido. `_Entrada` hace que los trazos (tajos, brochazos, grietas) se dibujen de un extremo a otro. El contorno hierve a 12 dibujos por segundo. |
| Otros shaders de efectos | `Shaders/VFX/Resplandor`, `CelEstela`, `LineaPintada` | Resplandor aditivo (el único degradado permitido, siempre debajo), cinta de estela en tres tonos con la cola rota, y línea en mosaico (cadena, línea de apuntado). |
| Efectos | `Prefabs/Vfx/Vfx_*.prefab`, `Scripts/Vfx/` | `VfxCel` orienta el efecto (plano de la pantalla, o tumbado en la mesa), lo tiñe si tiene capas teñibles, lo congela un instante en los golpes y lo destruye al acabar. `VfxProyectil` lo lleva por un arco con su cabeza apuntando al vuelo y deja el rastro en el mundo. `VfxLinea` tiende cadenas y líneas. Cada golpe tiene de cinco a ocho capas: resplandor, humo, forma principal, estrella blanca de dos cuadros, materia con gravedad, chispas y pavesas. No hay anillos ni círculos como efecto. |
| Presentación del combate | `Scripts/Combat/CombatFeedbackVfx.cs` | Mantiene los *beats*, los títulos y las cifras; sus actores sólo deciden cuándo y dónde nace cada prefab del catálogo, lo siguen y lo paran. El sabor del ataque sale de quién ataca (`VfxFlavor`). |
| Entorno | `Prefabs/Entorno/`, `Models/Generated/Entorno/`, `Scripts/Entorno/` | Mallas de caras planas generadas por `MallaCel` (cajas, prismas, tornos, arcos apuntados, rocas). `PiedraCel` las sombrea en bandas planas con una luz fija (sin textura), varía el tono de cada pieza según su posición y las funde con la niebla por distancia y profundidad. `Flotacion` mece las rocas y `CadenaColgante` tiende las cadenas. La niebla viva, las motas y los ojos rojos son prefabs de partículas con el mismo atlas. |
| Cámara | `ContornoTinta`, `PostBelmont` (`Scripts/Entorno/`, `Shaders/Post/`) | Contorno de tinta en espacio de pantalla sobre todo lo sólido (silueta y aristas, antes de los transparentes) y acabado: resplandor de lo más claro, saturación, contraste, tinte y viñeta. La UI (canvas en overlay) no pasa por ellos. |
| Cartas | `Shaders/Cel.shader` en `CardMaterial` | Sombreado plano de dos bandas con contorno; conserva `_Color` y `_EmissionColor` para `CardTurnIndicator` y `CombatantVisualFx`. |
| Menú | `Fondo_Belmont` en `Flujo de Pantallas` | El menú es frontal y conserva su fondo propio (cielo, ciudad, sábana de humo, catedral, llamas). |

Herramientas (**Tools → Descenso al Infierno**):

- **Estilo Belmont → Aplicar a MesaAuto**: crea lo que falte (prefabs de UI, efectos, entorno) y lo coloca en la escena. No sobrescribe nada.
- **UI → Crear prefabs de UI que falten** / **Colocar la UI en la escena activa**.
- **UI → Aplicar tipografía legible, botones y palabras clave**: `UIReadabilityInstaller`. Cambia Almendra por Alegreya Sans en los prefabs de `Resources/UI`, `MesaAuto` y `Flujo de Pantallas` (uGUI y TextMeshPro, creando antes los SDF de TMP), y añade `CombatButtonFx`, `CombatPanelPop`, las palabras clave, los obstáculos de los valores flotantes y los canvas del modal y del tooltip. Solo toca lo que aún tiene los valores viejos, así que repetirlo no cambia nada. Batch: `-executeMethod DescensoCartas3D.EditorTools.UIReadabilityInstaller.ApplyBatch`.
- **VFX → Crear los efectos que falten** / **Regenerar todos los efectos (sobrescribe)**.
- **Entorno → Crear lo que falte y colocarlo en MesaAuto** / **Regenerar todo el entorno (sobrescribe)**.
- **Arte → Pintar las texturas que falten** / **Repintar todas las texturas (sobrescribe)**.
- **Estilo Belmont → Capturar partida guiada (Play)**: juega una partida de prueba y guarda capturas en `Logs/BelmontCaptures`.

Para revisar sin abrir el editor (`Editor/BelmontBatch.cs`, con `Unity.exe -batchmode -projectPath . -executeMethod DescensoCartas3D.EditorTools.BelmontBatch.<Método> -logFile x.log`, sin `-nographics`): `QuickLookKeep` renderiza la mesa en modo edición desde tres cámaras; `VfxSheets` simula cada efecto cuadro a cuadro a 12 dibujos por segundo y guarda hojas de contacto (`vfx_sheet_N.png`); `Capture` juega la partida guiada; `FullLookKeep` hace las tres cosas. Las variantes sin `Keep` (`QuickLook`, `FullLook`) **regeneran** antes efectos y entorno desde el código.

Capturas del resultado (partida guiada del 16 de noviembre de 2026) en `Docs/VFX/belmont/`: la mesa en el turno de un héroe, la ventana de tirada, un proyectil en vuelo, impactos, el Juez apuntando con su aura, la marca y la línea de apuntado, la sangre tras su golpe, una vista lateral del entorno y una hoja de contacto de los impactos (`vfx_sheet_0.png`).

Reglas para un efecto nuevo: formas del atlas en tres tonos con su tinta, nunca degradados salvo un resplandor debajo; mínimo cinco capas de naturaleza distinta para un golpe; nace grande y muere por erosión, no por fundido; cada forma significa algo del mundo (el fuego quema, el hierro astilla y chispea, la luz destella, la sangre salpica en la dirección del golpe); nada de anillos ni círculos como efecto principal.

**Fuego y señal de turno (quinta ronda).** El fuego ya no son muchas lenguas pequeñas: cada fuego es **una llama grande** dibujada entera por un shader: el impacto del mago, el golpe y la carga del Juez usan `Descenso/VFX/LlamaCel` (tres lenguas unidas, cuatro tonos planos cuyas fronteras también arden, tinta en el borde; se mece, el ruido que sube la rasga en picos y, al acabarse su vida, se deshace en jirones). Sus paletas son los materiales `Materials/EfectosCel/M_Cel_Llama_*` (forma, vaivén, velocidad y colores se editan ahí). Vista previa de la forma en `Docs/VFX/belmont/llama_cel.png`. Los **braseros** (hijo `Llama` de `Prefabs/Entorno/Brasero` y `Brasero_Juez`, el quad `Plano_Llama` con el pivote en la base, que mira a la cámara) llevan otra llama, de **papel recortado**, `Descenso/VFX/LlamaPlana`: una gota doblada por un flujo que sube y erosionada con un ruido facetado, con bordes de tramos rectos y movimiento continuo; tiene tres capas, calor desde la base, núcleo casi blanco, vetas, pavesas y resplandor. Sus paletas son los materiales `Materials/EfectosCel/M_Cel_LlamaPlana_Cian_Mundo` y `_Sangre_Mundo`; el estudio está en `Docs/VFX/belmont/Estudio_VFX_Belmont.md`, sección 10. El turno ya no se marca con fuego: `Vfx_Aura_Heroe` y `Vfx_Aura_Juez` son un **marco de luz tumbado en la mesa** alrededor de la carta (cuatro cantoneras que laten, un resplandor que respira y destellos en el borde). La regla: un efecto sólo lleva fuego si algo arde.

**Tipografía y legibilidad (iteración 3, 24-11-2026).** Hay dos familias (OFL, en `Resources/Fonts`). **Cinzel Decorative** va en títulos, nombres y números. **Alegreya Sans** (Regular, Bold e Italic, con sus SDF de TMP en `Resources/Fonts/TMP`) va en todo lo que se lee de corrido: descripciones, tooltips, instrucciones e impacto de la tirada. Sustituye a Almendra, que no se leía a esos tamaños. Los textos de reglas son cortos y en una frase ("Al entrar o empezar tu turno aquí: …", "Repite la tirada."); las descripciones de las cartas de objeto usan Best Fit (14–32) para crecer en la mano y en la tirada. Las palabras de posición parpadean en rojo y, al pasar el cursor, muestran su dibujo (`TooltipPalabraClave`). Los tres botones de acción (Atacar, Habilidad, Mover) comparten placa y comportamiento: gris y sin reacción cuando no se pueden usar. Los valores flotantes se recolocan cada cuadro junto a su carta o casilla y nunca tapan lo marcado con `CombatLabelObstacle`.

**Carta en grande.** `Resources/UI/DetalleCarta.prefab` muestra el marco de la carta (`Sprites/CartaFondo`), la ilustración del personaje en su ventana (`Content/CardColumn/Ventana/Ilustracion`, recibe el sprite `Card Image` del `Card3D` elegido a través de `CombatCardDetailView`) y una caja para la habilidad. Todo se recoloca en el prefab. La carta del tablero llega volando hasta `Content/CardColumn`, dando una vuelta sobre su eje (0,55 s), y el panel se funde sobre ella en 0,15 s; al regresar hace el camino inverso (0,4 s). Si el `CardColumn` se mueve o cambia de tamaño en el prefab, la carta aterriza en el sitio nuevo.

**Qué sigue decidiéndose en código** (un cambio en el Inspector no lo alcanza): los dados (malla, materiales, números y bandeja se construyen en `CombatDiceView` / `PhysicalDiceArena`); las viñetas y el destello de pantalla, las sacudidas de cámara y los tiempos de cada momento del combate (`CombatFeedbackVfx`, `CombatCameraShake`, `CombatantVisualFx`); la animación de entrada de títulos, cifras flotantes y teatro de dados (el código mueve escala, posición y color de sus prefabs en cada cuadro); la paleta de efectos `CombatColorPalette` y el color de cada objeto (`CombatData`); el ajuste del canvas `CombatUI` (`CombatUIFactory.ConfigureCanvas`); y el color de las casillas, que manda `BoardSlot` (sus campos) y no el material.

## Rendimiento y decisiones técnicas

- `GamePerformanceBootstrap` limita explícitamente el Editor a **60 FPS en actividad, 30 en reposo y 15 sin foco/pausado**, con `vSyncCount=0`. La política anterior retiraba el límite por software al seleccionar VSync; los registros demostraron más de 900 actualizaciones/s en Game View.
- `FramePacingGovernor` reduce el ritmo completo de actualización/render, manteniendo `OnDemandRendering.renderFrameInterval=1`. En Player usa VSync cuando un divisor válido produce la frecuencia objetivo; una comprobación de frecuencia efectiva activa el respaldo por software si el controlador lo ignora. Las animaciones solicitan temporalmente la frecuencia completa.
- El ejecutable arranca en **pantalla completa sin bordes**, con render fijo a **1920 × 1080**. Unity amplía esa imagen al monitor y añade bandas cuando la proporción difiere de 16:9, sin deformar el tablero. **F11** alterna pantalla completa/ventana; conserva el límite de FPS. `-screen-fullscreen 0` permite arrancar en ventana para pruebas y `-descenso-native-resolution` permite comparar con resolución nativa.
- En el Editor, **Tools → Descenso al Infierno → Pantalla → Game a 1080p maximizado (F11)** configura y maximiza la vista Game existente; F11 vuelve al layout normal. El zoom se ajusta al espacio disponible al redimensionar, ampliando también por encima de 1×, mientras el render conserva 1080p. **Preparar Game a 1080p al jugar** configura Full HD y Play Maximized para los siguientes Play. Esto maximiza el panel dentro de Unity; la pantalla completa sin bordes corresponde al ejecutable. No abre otra Game View. Elegir solo `16:9 Aspect` permite que cambie el número de píxeles; elegir una resolución fija conserva 1080p.
- `Card3D` y la animación de objetos desactivan su `Update` al terminar. Los pulsos de casillas/cartas se actualizan a una frecuencia limitada.
- Las UI comparan valores antes de reescribir textos y reutilizan cartas en listas. Menú y tooltip comparten el servicio de consulta del puntero.
- La física del tablero se usa principalmente para consultas. `PhysicsQuerySync` sincroniza transformaciones solo cuando su revisión cambia, antes del raycast.
- Los dados tienen física local y cámara propia. La vista usa tiempo no escalado y limita la recuperación de pasos tras una pausa larga. Aumentar mucho el número de dados también aumenta cuerpos, etiquetas y renderers.
- El feedback proyecta efectos desde las posiciones del tablero. Las cadenas persistentes pulsan a 30 FPS y solo requieren 60 al envolver, tensar o romperse. Los quads se agrupan por textura/blend antes de dibujarse y las capas vacías dejan de reconstruirse. Los tintes estables no reescriben materiales por frame. Limpiar una presentación no revierte las reglas ya resueltas; las imágenes con shader se reutilizan desde un pool.
- Para acelerar o ralentizar toda la presentación basta con ajustar el perfil `pacing` del `CombatController` en el Inspector (por ejemplo, reducir `impactHold` y `caption` para partidas de prueba).
- El diagnóstico está **apagado por defecto**. Activarlo para el próximo Play en **Tools → Descenso al Infierno → Rendimiento → Registrar diagnóstico al iniciar Play**; en Player usar `-descenso-perf` o `DESCENSO_PERF=1`. Emite muestras cada cinco segundos. `updateHz` mide actualizaciones; `renderEligibleHz` es una estimación de frames elegibles, no presentaciones físicas. `NA` significa marcador no disponible. Desactivar la instrumentación tras medir.

La investigación, fuentes, evidencia, límites de validación y pasos para la Mac están en [el informe de rendimiento](Docs/Performance/Investigacion-rendimiento.md). Hay pruebas de política en **Tools → Descenso al Infierno → Rendimiento → Validar límites de FPS y resolución** y una [suite de juego reproducible](Tools/PerformanceValidation/README.md) que trabaja sobre una copia temporal.

## Cómo continuar sin romper el contexto

1. Leer este README y revisar `git status` antes de editar. Conservar escenas y assets modificados que formen parte del trabajo en curso.
2. Para balance, modificar el **asset del catálogo**. Si también cambia el comportamiento por defecto al crear proyectos/fixtures, actualizar `CombatCatalog.ConfigureDefaults`: el asset existente no se sincroniza automáticamente con ese método.
3. Conservar las claves `Carta_1`…`Carta_5` o actualizar juntos catálogo e identidad de las cartas. El nombre del GameObject solo actúa como fallback cuando `cardKey` está vacío.
4. Introducir reglas en sesión/estrategias y presentación en UI. Mantener los contratos espaciales y los comandos al añadir nuevas acciones.
5. Para un objeto nuevo: añadir su `CombatItemKind`, descripción/datos, estrategia y registro en la fábrica; decidir objetivos, fases válidas, influencia en tiradas y participación en las ofertas.
6. Para otro efecto de habilidad: extender `CombatEffectKind` / `CombatEffectResolver` y la descripción correspondiente. Para otro patrón de objetivo: extender la resolución y, si hace falta, `ICombatSpatialService`.
7. Para cambiar escenas generadas, revisar también los builders. Ejecutarlos indiscriminadamente puede deshacer una composición manual válida.
8. Mantener los `.meta` de Unity junto a scripts, shaders, carpetas, prefabs y escenas. No versionar `Library`, `Temp`, `Logs`, builds o resultados temporales.
9. Actualizar este README cuando cambien reglas, balance, escena de entrada, extensiones físicas o dependencias.

### Deuda técnica y discrepancias observadas

- `CombatSession` concentra turnos, inventario, recompensas, movimiento, daño y transiciones. Si crece, conviene extraer servicios conservando primero pruebas de comportamiento.
- Parte del registro interpreta prefijos/texto de mensajes para resumir eventos. Sería más robusto publicar datos estructurados específicos para las tiradas y no depender de la redacción en español.
- Las definiciones duplicadas entre asset y fallback pueden divergir. El catálogo también almacena descripciones de habilidad en caché; al desarrollar edición en vivo deberá considerarse su invalidación.
- La interfaz mezcla jerarquías guardadas en escena con paneles construidos desde código, tamaños fijos y búsquedas por nombre. No hay una capa general de localización o adaptación a móviles.
- Las habilidades espaciales no atraviesan secciones, mientras el movimiento sí puede hacerlo. Es la regla actual, no una restricción de alcance basada en velocidad.
- No hay ensamblados `.asmdef` ni CI. Desde noviembre de 2026 hay tests EditMode (NUnit) en `Assets/Tests/EditMode/Editor/` (la subcarpeta `Editor` es necesaria porque, sin `.asmdef`, solo `Assembly-CSharp-Editor` puede referenciar el código del juego; `Scripts/AssemblyInfo.cs` expone los `internal` a ese ensamblado) con `com.unity.test-framework` 1.4.6 explícito en el manifiesto. Se corren con Unity cerrado mediante `bash Tools/unity-editor.sh -batchmode -runTests -projectPath . -testPlatform EditMode -testResults test-results/editmode.xml`, o desde Window > General > Test Runner. La validación de dados sigue siendo un menú de editor.
- Los modelos, arte, audio y progresión siguen siendo de prototipo. `Pecador 1` y `Pecador 2` continúan como nombres provisionales.

## Validación de dados y presentación del combate

En Unity, entrar en Play Mode y ejecutar **Tools → Descenso al Infierno → Validar dados físicos**. El validador utiliza arenas y una sesión separadas de la partida visible; puede pausar brevemente el editor mientras ejecuta todas las simulaciones. Buscar `[DiceValidation] PASS` en Console.

Comprueba todas las orientaciones de cara conocidas, numeración y caras opuestas; **108 tiradas físicas** con d6/d8/d10 y cantidades 1/2/10; coincidencia de resultados con orientaciones; apoyo en el suelo; fijación individual ante choques tardíos y esperas superiores a cinco segundos; ausencia de relanzamientos o resultados inventados en aristas, dados apilados y fuera de bandeja; conservación de la configuración física global; rechazo de caras/cantidades inválidas y callbacks duplicados/obsoletos; bloqueo de aceptación y objetos antes del reposo; conservación de +4 y ×2 al repetir; y aplicación del daño resultante.

Ejecutar también **Tools → Descenso al Infierno → Validar objetos y casillas especiales** (no requiere Play Mode) y buscar `[CombatRulesValidation] PASS`; cubre 15 totales del cañón, con y sin duplicación, tanto en modo físico como con semilla; +4, −10 y repetición; cancelación, consumo, daño único y previsualizaciones; y la distribución fija de casillas especiales. Usa sesiones de dominio propias (`SlotEffectStub`/`EmptySpatialStub`, sin `BoardManager3D` real), sin tocar el catálogo compartido con las demás validaciones.

Ejecutar también **Tools → Descenso al Infierno → Validar secuencia del jefe** y buscar `[BossPresentationValidation] PASS`. Esta comprobación del dominio cubre la reserva estable de objetivos, ausencia de daño antes de confirmar el impacto, caras inválidas/obsoletas/duplicadas, modificadores de fase y veneno, el ciclo de cadenas (encadenar como paso gratuito tras las acciones, movimiento rechazado solo al encadenado, golpe cargado como primera acción sobre los encadenados, cadenas rotas, repetición del ciclo), el encadenado que cae antes del golpe, la fase 2 (3d8, dos cadenas, una tirada para ambos), escudo, inmunidad y compatibilidad con la ejecución de semilla. Como el dominio es C# puro, esas mismas funciones se pueden ejecutar fuera del editor cargando `Assembly-CSharp` y `Assembly-CSharp-Editor` por reflexión y creando el catálogo con `FormatterServices.GetUninitializedObject` + `ConfigureDefaults()`; así se validó esta iteración con el Roslyn de Unity 6000.3.5f2 y .NET 9.

Fragmento de luz añade ocho escenarios a esa validación: sobre uno mismo u otro aliado, con tiradas físicas o con semilla, y frente al primer golpe letal o a un golpe cargado en una ronda posterior. Comprueba que los golpes no letales no consuman la protección, que el golpe letal deje 1 PV sin publicar una muerte, que el segundo impacto del mismo turno no dañe y que el turno siguiente vuelva a permitir daño. También comprueba la expiración cuando la inmunidad se activa durante el turno de un héroe. La regresión falló antes de la corrección al terminar el turno del otorgante y pasó después en Unity 6000.3.5f2; `Tools/PerformanceValidation/Run.ps1 -PlayerRulesOnly` ejecuta estas pruebas junto con las de dados, sobrecuración y Turno extra.

Además, durante el desarrollo de este cambio se compiló y ejecutó una copia temporal del proyecto en Unity 6000.3.5f2. Se ejercitó READY → ofertas → ataques de Filippo/Cleopatra/Nicolás → aceptación → siguiente turno, la repetición con modificadores desde la UI y su desactivación/reactivación durante una tirada. En otra composición temporal se comprobaron las habilidades de Pecador 1, Filippo y Pecador 2, incluyendo sus dados y cooldown. Se inspeccionaron capturas de la ventana completa, d6, d8, d10, 2d6, 10d10 y el brillo. Esto verifica el prototipo en editor; no sustituye una revisión del ejecutable final ni constituye una certificación estadística de equidad de los dados.

La presentación completa se verificó también en Play Mode en esa copia temporal: apertura de persiana → lanzamiento → segundo de brillo → cierre → `CombatRollGate`, ataques y habilidades, Rebobinador con bonos y multiplicador, y desactivar/reactivar la UI durante una repetición. Para el jefe se comprobó selección → dados físicos → regreso al tablero → proyectil → impacto, tanto en ataques individuales como de área. Los PV y escudos permanecieron intactos durante la tirada; pausar y reanudar el controlador conservó la acción pendiente. Se verificaron el bloqueo de interacción, curación, absorción por escudo y permanencia de las cartas caídas hasta terminar su efecto. Se inspeccionaron capturas del teatro y de retículos, estelas e impactos, además de comprobar que la capa de efectos generase geometría visible. Una prueba focalizada adicional comprobó que seis cifras simultáneas de daño/escudo no se solaparan al principio y durante el avance del efecto de área.

La revisión de la presentación secuencial (beats, anuncios, cifras, reacciones de cartas, sacudida de cámara y shaders de `Resources/Vfx`) se hizo con una copia temporal del proyecto compilada en batchmode y con un build de desarrollo para Windows conducido por un script de escenario: colocación de tres cartas, inicio, tres recompensas, siete u ocho turnos de héroes (ataques y habilidades), dos fases del jefe con telegrafiado, dados, proyectil e impacto, y presentaciones sintéticas de cambio de fase, bloqueo, caída y victoria. Se capturaron pantallas a 1600 × 900 en cada etapa y no se registraron excepciones. Ese script no forma parte del repositorio. Nota: al abrir la copia con la ruta corta de Windows (`FRANCI~1`) todos los scripts aparecían como *missing*; usar siempre la ruta larga en `-projectPath`.

La revisión de legibilidad (tarjeta de título única bajo el tablero, cifras con icono pegadas a la carta, beats de ≥4 s, iconos procedurales y efectos ampliados) se verificó compilando el ensamblado de runtime con el Roslyn de Unity 6000.3.5f2 fuera del editor y comprobando los trece pictogramas con una réplica en Python de la misma matemática de distancia; **no se ejecutó en Play Mode en esta iteración**, así que conviene revisar en el editor la posición de la tarjeta (`CombatAnnouncementUI.BandOffsetY`, −270 px desde el centro a 1600 × 900) y el tamaño de las cifras sobre cartas adyacentes en un ataque de área.

Para una revisión manual adicional: probar ataque y habilidad de los tres héroes disponibles, usar Rebobinador con modificadores ya aplicados, observar las diez caras superiores de Cañón de cristal, cancelar objetos, mover antes/después de actuar y completar un combate hasta victoria o derrota. Para probar Pecador 1 y Pecador 2, usar una copia de la escena con cartas identificadas como `Carta_4` y `Carta_5`, conservando la composición de trabajo. Confirmar que el panel de resultado está oculto mientras los dados ruedan y durante el segundo de brillo, y que aparece después; el Rebobinador debe repetir esa secuencia conservando los modificadores. Al terminar la ronda, comprobar que se identifica a la víctima antes de la tirada del jefe y que sus PV cambian al recibir el impacto, con cifras individuales cuando ataca a todos.

Referencias técnicas de Unity utilizadas para la integración: [simulación de una escena física](https://docs.unity3d.com/ScriptReference/PhysicsScene.Simulate.html) y [MeshCollider convexo](https://docs.unity3d.com/ScriptReference/MeshCollider-convex.html).
