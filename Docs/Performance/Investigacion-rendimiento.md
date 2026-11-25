# Investigación y corrección del consumo de recursos

## Diagnóstico principal

El proyecto tenía un fallo verificable en su limitación de frecuencia dentro del editor. El código intentaba conseguir 60 FPS mediante `QualitySettings.vSyncCount`, pero colocaba `Application.targetFrameRate = -1`. La Game View dispone de una sincronización propia y el valor de calidad no garantizaba que esa vista estuviera limitada. En un registro real de este proyecto, Unity ejecutó **938–964 actualizaciones por segundo** con aquella configuración. La documentación de Unity describe expresamente la sincronización de Game View como un intento y distingue su control del del reproductor. [^1][^2]

Esta es una explicación sólida del consumo desproporcionado observado incluso con pocos cubos: el coste pequeño de cada fotograma se multiplicaba innecesariamente. **No se midió la MacBook M4 Pro durante esta revisión**, por lo que no se puede afirmar un descenso concreto de temperatura, vatios o revoluciones del ventilador. Sí se corrigió el fallo de programación y se verificaron sus límites efectivos en Unity 6000.3.5f2 sobre Windows.

La investigación en foros encontró casos que deben distinguirse. Un hilo de 2017 trataba calentamiento incluso al editar en una Mac Intel: sus sugerencias no diagnostican una M4. En otro de enero de 2026, el autor de una demo URP/Metal comunicó 1000–3000 FPS sin límite y problemas de presentación en aplicaciones compiladas, explícitamente ausentes en su editor. Son antecedentes útiles para separar frecuencia, editor y presentación; ninguno demuestra la causa térmica de esta Mac. La corrección se sustenta principalmente en el registro y el código de este repositorio. [^7][^8]

El incidente comunicado ocurrió **dentro del editor, con Game visible y Scene oculta**. Ocultar Scene reduce vistas dibujadas; no convierte al editor en una aplicación compilada ni elimina sus servicios, asignaciones, ventanas auxiliares e instrumentación. La comparación térmica relevante debe incluir una compilación nativa de macOS además de Game View. [^2][^6]

## Evidencia conservada y alcance

El punto de partida del repositorio fue `810de17`. La escena de compilación es `Assets/DescensoCartas3D/Scenes/MesaAuto.unity`, con Built-in Render Pipeline y uGUI 2.0.0. No están instalados URP, HDRP ni Visual Effect Graph.

Se inventariaron los assets, ajustes de plataforma/calidad y las rutas de ejecución de los 46 archivos de runtime: inicialización, los 17 métodos `Update`/`LateUpdate`, consultas físicas, cámara de dados, animaciones, actualización de interfaz, materiales y efectos. Las reglas de combate y el código de generación se contrastaron además con sus validadores existentes. La inspección estática permite identificar trabajo evitable; no sustituye al perfil temporal de cada función sobre Metal.

La evidencia previa procede de la sesión `20ea012c` de `Editor.log` del equipo Windows: RTX 4070 Ti, pantalla de 239,97 Hz, calidad Medium. Se guardaron únicamente las líneas pertinentes en [before-editor-samples.txt](before-editor-samples.txt).

| Muestra previa | Estado | Actualizaciones/s | Scripts, promedio | GPU, promedio registrado | Draw calls | Triángulos |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 63 | PostAction | 964,35 | 0,02 ms | 0,25 ms | 29 | 1.324 |
| 64 | BossTurn | 938,10 | 0,02 ms | 0,25 ms | 32 | 1.138 |

Ambas muestras tienen `vSync=4`, `targetFps=-1` y esperas de presentación/límite prácticamente nulas. Son evidencias de un límite inefectivo, aunque no una comparación A/B de potencia. Los contadores de dibujo son instantáneos al emitir la muestra: **no describen el pico de toda una batalla**. Los tiempos y asignaciones del editor tampoco deben atribuirse enteramente a los scripts del juego.

El campo antiguo `renderHz` contaba frames que `OnDemandRendering` consideraba elegibles para renderizar; no medía presentaciones físicas del monitor. Se renombró a `renderEligibleHz` para evitar esa interpretación. El indicador más directo de la repetición innecesaria detectada es `updateHz`.

## Qué estaba bien y qué necesitaba corrección

| Área | Hallazgo | Decisión |
| --- | --- | --- |
| Frecuencia del editor | Se confiaba en VSync y se retiraba el límite por software. El registro prueba que no funcionaba. | Límite explícito de 60/30/15 con VSync de calidad en cero dentro del editor. |
| Reposo | `OnDemandRendering` espaciaba renderizados, pero mantenía los demás subsistemas al ritmo de actualización. | Reducir la frecuencia del bucle completo y mantener intervalo de render 1. |
| Cadenas persistentes | Cualquier actor vivo de VFX renovaba la solicitud de frecuencia máxima, aunque solo fuera un candado que pulsa. | Distinguir cadena en reposo de envoltura, tensión y rotura. |
| Quads VFX | Cada capa recorría la colección entera y filtraba por textura/blend; se invalidaban también capas vacías. | Agrupar al emitir, recorrer solo la propia capa y vaciar la malla una sola vez. |
| Tintes de combatientes | Un tinte estabilizado podía reescribir los mismos `MaterialPropertyBlock` cada frame. | Actualizar colores solo durante cambios, destellos o restauración. |
| Diagnóstico | Un objeto permanente, 19 recorders y registro cada cinco segundos, también en uso normal. | Instrumentación optativa y contadores inactivos por defecto. |
| Resolución | Retina y resolución nativa habilitadas; pantalla completa sin presupuesto de píxeles. | Pantalla completa sin bordes con render fijo de 1920 × 1080, escalado por Unity al monitor. |
| Movimiento de cartas/objetos | Los componentes ya se desactivaban al terminar su interpolación. | Conservar esa optimización. |
| Interacción | Raycasts sin asignación, caché compartida y sincronización de transformaciones por revisión. | Conservar; no añadir búsquedas o consultas globales por frame. |
| Reglas | Estado, comandos y eventos separados de la presentación; sin `Update` del dominio. | No rehacer las reglas para tratar un problema de frecuencia/render. |

`OnDemandRendering` controla la frecuencia de dibujo de manera independiente de física, entrada y animación. Por tanto, ahorrar solo dibujos no garantiza ahorrar todas las actualizaciones. Esa diferencia explica por qué la optimización anterior era incompleta. [^3]

## Geometría, luces, shaders y texturas

El inventario original contiene **2 escenas, 5 prefabs, 8 materiales, 12 shaders propios y 1 catálogo de combate**. No hay imágenes PNG/JPEG/TGA, modelos FBX/OBJ ni texturas importadas de alta resolución dentro de `Assets`. La apariencia se construye con primitivas, UI, fuentes y pequeñas texturas procedurales.

La escena activa tiene una cámara principal, HDR y MSAA deshabilitados en esa cámara, una luz direccional sin sombras y GI en tiempo real deshabilitada. El nivel Standalone por defecto es Medium, con MSAA global en cero. Los perfiles Ultra existentes no equivalen al perfil que efectivamente estaba usando esa sesión. El material de la mesa usa `FlatColor`; los de cartas y casillas usan el shader integrado referenciado por sus materiales, con instancing habilitado. No se encontraron cadenas de postprocesado, `GrabPass`, reflejos en tiempo real instanciados ni múltiples luces costosas que expliquen por sí solos el incidente.

Las texturas VFX se pintan una vez y se reutilizan: punto 96 × 96, anillo 128 × 128, destello 128 × 32, eslabón 128 × 72 y candado 96 × 96. Los iconos son de 96 × 96. Se descarta su copia de CPU después de subir los píxeles. Estas dimensiones no justifican una campaña de recompresión de texturas.

Los efectos sí tienen coste por píxel: auras, viñetas y estallidos transparentes incluyen operaciones como `atan2`, `pow`, `exp` y mezcla con el fondo. Son pequeños shaders, pero las regiones superpuestas se vuelven a sombrear. Una pantalla grande y cientos de frames por segundo pueden hacer costosos efectos visualmente simples. Se mantuvo su apariencia; primero se eliminó la repetición excesiva y se limitó la resolución de la aplicación. Las mejoras de agrupación de UI siguen el principio de Unity de evitar reconstrucciones innecesarias del Canvas. [^5]

Los dados crean una escena física local y una cámara auxiliar deshabilitada para el render automático. `CombatDiceView` solicita manualmente un render solo cuando cambia su contenido, a una textura fija de **1056 × 504 con MSAA 2×**. Su física usa pasos de 1/60 s, con recuperación limitada tras interrupciones. Al estabilizarse y terminar el brillo deja de renderizar; al cerrar libera textura, materiales y arena. Una prueba específica verificó ese comportamiento con 10d10. Los hasta cien rótulos de caras en esa tirada sí son un pico localizado, pero no permanecen dibujándose continuamente en reposo.

No se rebajaron iteraciones físicas, no se sustituyeron tiradas reales por valores aleatorios y no se eliminaron efectos visuales a ciegas. Tampoco se introdujo un gestor general de `Update`: con tan pocos objetos y los métodos pesados ya condicionados, añade complejidad sin resolver el fallo observado.

## Implementación de la política de frecuencia

`GamePerformancePolicy` reúne las frecuencias y el cálculo de resolución. `FramePacingGovernor` aplica:

| Condición | Objetivo |
| --- | ---: |
| Ratón/teclado activos, movimiento, dados, ataques, destellos y presentación transitoria | 60 FPS |
| Mesa quieta, lectura o cadena persistente sin tensión | 30 FPS |
| Aplicación sin foco o pausada, si Unity continúa ejecutándola | 15 FPS |

El movimiento del puntero o una animación despiertan el modo activo. Se mantiene una ventana corta de actividad para evitar alternar continuamente al terminar cada frame. La configuración existente `runInBackground=0` puede detener del todo una aplicación sin foco; los 15 FPS son un techo de respaldo cuando el entorno sí sigue ejecutando frames.

Dentro del editor se usa siempre el límite por software. En un Player se conserva VSync cuando un divisor entre 1 y 4 aproxima el objetivo dentro de 0,5 Hz; por ejemplo, 120/2 = 60 y 120/4 = 30. En 144 Hz, el objetivo de 60 usa software porque ningún divisor válido produce esa frecuencia. Unity recomienda VSync para suavidad en escritorio; el límite por software puede tener algo de variación temporal. [^1]

Una vigilancia ligera comprueba la tasa efectiva cada segundo. Si VSync permite superar el objetivo en más de un 25 %, se cambia a software y se conserva ese respaldo durante la sesión. Se detectan también cambios de refresco cada dos segundos. La validación cubre la rama de respaldo con una medición sintética de VSync ignorado; no reproduce todos los controladores gráficos existentes.

Las cadenas conservan su pulso y posición a 30 Hz. Envolver, tensar o romper la cadena solicita 60. Las reservas de VFX se renuevan desde la presentación activa, de forma que el tiempo de vida de un efecto persistente no se convierta en una reserva permanente de frecuencia máxima.

## Resolución y Retina

`defaultIsNativeResolution=1` y `macRetinaSupport=1` permitían usar la resolución nativa. Unity indica que Retina mejora nitidez con mayor consumo de recursos. Como referencia, el MacBook Pro M4 Pro de 14 pulgadas tiene 3024 × 1964 píxeles, unos 5,94 millones: aproximadamente 2,86 veces los de 1920 × 1080. Esto es una comparación de píxeles, **no una medición de uso de GPU ni la resolución confirmada de la Game View de la Mac afectada**. [^4][^9]

La política actual arranca el Player de escritorio en pantalla completa sin bordes (`FullScreenWindow`), con render fijo de 1920 × 1080 y `defaultIsNativeResolution=0`. Unity amplía el resultado al monitor y conserva 16:9 con bandas cuando hace falta. F11 alterna ventana y pantalla completa. `-screen-fullscreen 0` permite pedir explícitamente un arranque en ventana; `-descenso-native-resolution` desactiva el presupuesto para comparar nitidez/coste. No se necesita otra cámara ni un render adicional para escalar el resultado. [^4]

**Actualización del 25-11-2026 (Opciones, para las pruebas en monitores ultrawide).** Lo anterior sigue siendo el valor por defecto, pero ahora el jugador lo cambia en Opciones y la elección se guarda:

- **Resolución:** nativa o cualquier modo del monitor.
- **Pantalla completa.**
- **VSync:** con él manda la frecuencia del monitor.
- **Límite de FPS:** 30 a 240, la frecuencia del monitor o sin límite.
- **Ahorro en reposo:** los 30 FPS con la mesa quieta.
- **Contador de FPS.**

Con los valores por defecto el presupuesto medido arriba no cambia: 60/30/15, sin VSync. Hay una diferencia en el Player: con VSync apagado el juego ya no lo enciende por su cuenta cuando un divisor da el objetivo. Una resolución nativa en un ultrawide de 3440 × 1440 dibuja 2,39 veces los píxeles de 1080p, y una de 5120 × 1440, 3,56 veces: es una elección del jugador, no el valor por defecto. Detalle en el README, sección "Rendimiento y decisiones técnicas".

Game View tiene su propia configuración. **Tools → Descenso al Infierno → Pantalla → Game a 1080p maximizado (F11)** fija 1920 × 1080 y maximiza la vista existente dentro del editor, sin crear una segunda vista. **Preparar Game a 1080p al jugar** deja preparada esa resolución y Play Maximized para los siguientes Play. La automatización de Game usa API interna de Unity, comprobada en 6000.3.5f2; en una versión incompatible muestra la alternativa manual. La pantalla completa sin los menús del editor es la del ejecutable.

En el editor, seleccionar una **resolución fija de 1600 × 900 o 1920 × 1080** en Game View evita que el tamaño Retina de la ventana decida el trabajo por frame. Elegir solamente “16:9” conserva la proporción, pero no fija el número de píxeles. El zoom visual de Game View tampoco debe confundirse con su resolución de render. Unity ofrece además `Low Resolution Aspect Ratios` para reducir la densidad de píxeles al usar proporciones. [^2]

La reducción del Player afecta a la imagen completa, incluida la UI; el texto puede verse menos nítido que a resolución nativa. Separar el render 3D de la UI nativa sería una mejora posterior si las mediciones justifican esa complejidad. Este proyecto no tiene actualmente una infraestructura de escalado interno independiente.

## Resultados de validación

Las pruebas se ejecutaron sobre una copia aislada del proyecto, con Unity 6000.3.5f2, GPU habilitada y sin manipular la escena abierta de trabajo. [after-validation-samples.txt](after-validation-samples.txt) conserva las salidas relevantes.

| Prueba | Resultado medido |
| --- | --- |
| Reposo inicial | 30,01 actualizaciones/s |
| Actividad solicitada | 60,00 actualizaciones/s |
| Sin foco | 15,00 actualizaciones/s |
| Cadena persistente | 30,00 actualizaciones/s |
| Cadena ya eliminada | 30,00 actualizaciones/s |
| Reposo posterior al impacto | 31,24 actualizaciones/s; pequeña transición dentro de la ventana |
| Pausa y recuperación de foco | Límites correctos, retorno a actividad |
| VSync ignorado | Respaldo por software activado; prueba con medición sintética |
| Geometría VFX | Separación por textura/blend; partículas invisibles rechazadas; capa vacía se limpia una vez |
| Reacciones de carta | Tinte, destello, salto y restauración de pose correctos |
| Física | 108 tiradas d6/d8/d10, con 1/2/10 dados y 12 semillas por combinación |
| Combate | Colocación, recompensas, ataque físico, aceptación, presentación y retorno al reposo |
| 10d10 visible | Resolución física, final del render de preview y liberación de textura |
| Dominio | Validaciones existentes de objetos, casillas, jefe, cadenas, fases, escudo e inmunidad |
| Aplicación compilada | Build Windows x64 sin opciones de desarrollo: correcto |

El muestreo automatizado mide PlayerLoop dentro del editor en batchmode. Los valores previos proceden de una sesión interactiva anterior: no se presenta esto como un benchmark A/B controlado de GPU o batería. La diferencia entre 964 y 60/30 implica unas 16/32 veces menos actualizaciones por segundo, pero **no permite prometer ese mismo factor en consumo eléctrico**.

Las capturas [cadena](Captures/persistent-chain.png), [dados](Captures/physical-dice.png) y [anticipación](Captures/windup.png) se revisaron para comprobar que el nuevo agrupamiento conserva los elementos visuales. La captura redirige temporalmente la UI a una cámara de prueba de 1600 × 900 fuera de la ventana de medición; no es una medición de la presentación del monitor.

En la inicialización de una primera copia apareció una excepción de `UnityEditor.Search.SearchDatabase`, antes de las mediciones. No procede del runtime del juego y no se usó como explicación del incidente de la Mac. Los resultados de gameplay y sus aserciones terminaron en `ALL PASS`.

La construcción de Windows tuvo un primer fallo en una tarea de Bee que extraía características de `System.Net.Http`; esa tarea se ejecutó de nuevo correctamente y el build completo terminó con resultado `Success`. Se conservó [la confirmación de compilación](build-validation.txt). No se compiló ni ejecutó un Player de macOS desde este equipo.

## Cómo verificarlo en la MacBook

1. Abrir esta versión en Unity 6000.3.5f2 y esperar a que terminen importaciones/compilación. Usar el editor nativo para Apple Silicon. Para comprobar el ejecutable de la app, revisar su arquitectura al compilar; no inferirla solo por estar usando una Mac.
2. En Game View, seleccionar **1600 × 900 fijo**, maximizar al jugar y mantener la misma resolución durante la comparación. Dejar Deep Profile desactivado salvo una captura breve y específica.
3. Activar **Tools → Descenso al Infierno → Rendimiento → Registrar diagnóstico al iniciar Play**. Entrar en Play, dejar quietos ratón y teclado unos 15 segundos y revisar `updateHz` alrededor de 30, `targetFps=30`, `vSync=0` y `renderInterval=1`. Durante una tirada/acción, esperar un objetivo de 60. Las ventanas de cinco segundos que mezclan estados mostrarán promedios intermedios.
4. Jugar varias rondas hasta ver cadenas, romperlas, usar dados y regresar al reposo. Registrar una secuencia estable de al menos un minuto. El log del editor de macOS está en `~/Library/Logs/Unity/Editor.log`; guardar las líneas `[DESCENSO_PERF]`. Repetir a 1920 × 1080 para separar el efecto del número de píxeles del de la frecuencia.
5. Apagar el diagnóstico en ese mismo menú y repetir la observación térmica durante varios minutos, con condiciones comparables de energía, pantalla y aplicaciones abiertas. El diagnóstico tiene coste; no debe quedar prendido permanentemente para evaluar la mejora normal.
6. Crear una aplicación macOS para Apple Silicon y probarla con el editor cerrado. Para recoger métricas puntuales en el Player, pasar `-descenso-perf` o iniciar el proceso con `DESCENSO_PERF=1`. La ruta habitual de su registro es `~/Library/Logs/DefaultCompany/Descenso-al-Infierno/Player.log`.

Si el juego ya cumple 30/60 pero mantiene carga alta, la siguiente captura debe separar CPU activa, espera de sincronización, render thread y GPU. Un frame que ocupa 16,7 ms porque duerme hasta el siguiente objetivo no significa 16,7 ms de trabajo. `NA` en un recorder significa que el marcador no estaba disponible, no cero coste. En macOS, Instruments/Metal permiten analizar tiempos y recursos de GPU; esa medición distinguiría los shaders de pantalla de otros costes del editor. [^6][^10]

## Reproducción y mantenimiento

El menú **Rendimiento → Validar límites de FPS y resolución** ejecuta pruebas de política sin iniciar una partida. Para la suite automatizada completa en Windows, usar [Tools/PerformanceValidation/Run.ps1](../../Tools/PerformanceValidation/Run.ps1); las instrucciones y las fuentes de la prueba están [en su README](../../Tools/PerformanceValidation/README.md). Las fuentes de instrumentación de prueba viven fuera de `Assets` y solo se copian al proyecto temporal.

Para futuras animaciones, solicitar frecuencia completa mientras exista movimiento visible y usar tiempo transcurrido, no número de frames, para su duración. Los adornos persistentes deben poder ejecutarse al ritmo de reposo. Un nuevo `Update` no es automáticamente un problema: lo son sus operaciones y la frecuencia real a la que se repiten. Evitar que nuevos ajustes de calidad vuelvan a establecer un límite ilimitado.

La política de resolución de Player, el respaldo de VSync en drivers reales y la reducción térmica en M4 Pro quedan pendientes de validación específica sobre esa plataforma. No se actualizó Unity ni se alteraron las reglas de combate como sustituto de esa medición.

## Fuentes

Las decisiones técnicas se apoyan en documentación de Unity y Apple. Los foros aportan reportes de primera mano comparables, no demostraciones de que la misma versión tenga el mismo defecto. Las páginas se consultaron durante esta revisión; los reportes antiguos se indican como tales.

[^1]: Unity Technologies. [Application.targetFrameRate, Unity 6.3](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Application-targetFrameRate.html). Semántica de `-1`, interacción con VSync y límite en Game View.
[^2]: Unity Technologies. [Game view reference, Unity 6.3](https://docs.unity3d.com/6000.3/Documentation/Manual/GameView.html). Control de VSync propio, resoluciones, proporciones y densidad Retina.
[^3]: Unity Technologies. [OnDemandRendering, Unity 6.3](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Rendering.OnDemandRendering.html). Independencia entre render y demás subsistemas.
[^4]: Unity Technologies. [macOS Player settings reference, Unity 6.3](https://docs.unity3d.com/6000.3/Documentation/Manual/PlayerSettings-macOS.html). Resolución nativa, Retina y modo de ventana.
[^5]: Unity Technologies. [Unity UI performance optimization tips](https://unity.com/how-to/unity-ui-optimization-tips). Coste de reconstrucción y actualización de Canvas.
[^6]: Unity Technologies. [Collect performance data, Unity 6.3](https://docs.unity3d.com/6000.3/Documentation/Manual/profiler-profiling-applications.html). Separación de perfiles de Editor, Play Mode y dispositivo.
[^7]: Unity Discussions. [MacBook Pro heating](https://discussions.unity.com/t/macbook-pro-heating/681256), octubre de 2017. Reporte de calentamiento en Mac Intel y discusión del posible efecto de FPS ilimitados; no evidencia específica de M4.
[^8]: Unity Discussions. [Jittering of simple scrolling on macOS/tvOS using Metal](https://discussions.unity.com/t/jittering-of-simple-scrolling-on-macos-tvos-using-metal/1706620). Reporte del autor sobre Metal, sincronización y ejecución sin límite; confirma la necesidad de medir el límite efectivo, sin extrapolar su configuración a este proyecto.
[^9]: Apple. [MacBook Pro de 14 pulgadas, M4 Pro/M4 Max, 2024: especificaciones](https://support.apple.com/en-ie/121553). Resolución del ejemplo Retina.
[^10]: Apple Developer. [Analyzing the performance of your Metal app](https://developer.apple.com/documentation/xcode/analyzing-the-performance-of-your-metal-app). Herramientas para el siguiente perfil en el hardware objetivo.
