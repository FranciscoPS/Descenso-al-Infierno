# Diagnóstico en vivo de la Mac — 10 de septiembre de 2026

## Conclusión

La carga elevada se confirmó mientras la partida seguía abierta. El límite de reposo sí funciona en esta Mac: se midieron **30.00 actualizaciones/s, targetFps=30, inputFrames=0 y foco activo**, pero el proceso Unity seguía consumiendo aproximadamente **177–189 % de CPU**. En macOS ese porcentaje representa cerca de dos núcleos, no el porcentaje de toda la CPU.

Por tanto, corregir el antiguo bucle sin límite no resolvió todo el consumo del Editor en macOS. La evidencia apunta a trabajo adicional de la interfaz/presentación del Editor. En una segunda intervención se identificó una mitigación reproducible: **activar VSync propio de Game View redujo la CPU de aproximadamente 178–188 % a 55–59 %**, conservando la partida y 1080p. Todavía no se identificó una causa única de la actividad de GPU ni se midió potencia o descenso de temperatura.

**Dato adicional comunicado por el usuario:** un amigo ejecuta la build en una Mac del mismo modelo y no observa el calentamiento descrito en el Editor. Esta comparación refuerza la prioridad de investigar el Editor y es compatible con que las optimizaciones del juego funcionen en el ejecutable. Es una observación reportada, no una medición controlada: no se verificaron la revisión de la build, la escena/fase, la resolución ni las condiciones de uso del otro equipo. El diagnóstico de esta sesión se refiere al consumo dentro de Unity Editor; no demuestra un problema térmico del ejecutable.

## Mitigación verificada después del reporte de ventiladores

El usuario comunicó que los ventiladores ya estaban encendidos. La nueva lectura mostró Unity a 173 % CPU y utilización global de GPU de 64 %. El control **VSync (Game view only)**, dentro del selector de resolución de Game View, estaba desmarcado.

Se comparó su estado en la misma ronda 3, con Stats oculto y el Profiler cerrado, sin tocar el tablero. Las lecturas de CPU proceden de intervalos de dos segundos de `top`; se descarta la primera lectura de cada ejecución porque es cero por inicialización:

| Condición | CPU de Unity |
| --- | --- |
| Inicial, VSync de Game View desactivado | 173 % en la lectura inicial; previamente 177–189 % sostenido |
| VSync de Game View activado, primera prueba | 54.0, 57.1, 56.9, 58.1 % |
| VSync desactivado de nuevo | 177.6, 187.8, 185.8, 186.9 % |
| VSync activado de nuevo, estado que se dejó aplicado | 55.2, 58.8, 58.8, 58.9, 58.2 % |

El cambio produjo alrededor de **70 % menos CPU del proceso**, y el efecto se reprodujo al deshacer y repetir el ajuste. Es una evidencia más sólida que la prueba previa de Stats. Solo se cambió la sincronización de la vista del Editor; no se modificó `QualitySettings.vSyncCount`, el governor, la resolución ni el código del juego. Los 30 FPS del registro anterior se midieron antes de esta prueba; no se reinsertó instrumentación para medir la cadencia exacta después de activar VSync.

**Límite del resultado:** la utilización global de GPU continuó alrededor de 66–69 % en las muestras con VSync activado. No se demostró una reducción de GPU, vatios, temperatura o velocidad de ventiladores. La mejora de CPU es real, pero no equivale a una solución térmica completa.

Se verificó también que `Interaction Mode` estaba en Default; se dejó igual porque Unity documenta que Play ignora ese ajuste. No se pausó ni se reinició la partida. Game quedó maximizada a 1920×1080, Stats oculto y VSync de Game View **activado**. Referencias: [Game View](https://docs.unity3d.com/6000.3/Documentation/Manual/GameView.html), [preferencias generales](https://docs.unity3d.com/6000.3/Documentation/Manual/preferences-general.html).

## Corrección incorporada para las siguientes pruebas locales

En la siguiente revisión Unity ya estaba cerrado: `Editor.log` registra una salida normal a las 22:56:39. El layout guardado `UserSettings/Layouts/default-6000.dwlt` conserva 1920×1080 y `m_VSyncEnabled=1`.

Se modificó `GameViewDisplayTools.cs` para activar automáticamente el VSync de las vistas Game existentes en **Unity Editor de macOS**. Se aplica al cargar el editor, antes de entrar en Play y mediante una llamada diferida tras entrar; así se cubren la recarga de dominio y las vistas que Unity abre al iniciar Play. La herramienta de preparación a 1080p también lo activa. Se usa la propiedad `GameView.vSyncEnabled`, cuyo setter actualiza la presentación nativa y el valor serializado; no se escribe solo el campo guardado. Se conservan resolución, foco, layout y governor del juego. La automatización se excluye de Windows, Player y batchmode.

Verificación realizada sin volver a abrir Unity ni arrancar otra partida:

- Compilación de todos los scripts de Editor con el compilador y las referencias de Unity 6000.3.5f2: **PASS** con símbolos de Mac y **PASS** con símbolos de Windows.
- Inspección de metadatos de la instalación local: propiedad `UnityEditor.GameView.vSyncEnabled` de tipo bool con getter/setter, **PASS**.
- Inspección de las compilaciones: callback automático presente en Mac y ausente en Windows, **PASS**.
- Revisión independiente del cambio: sin fallos detectados.

La mejora del ajuste manual se midió en vivo antes de esta modificación. La aplicación automática y su efecto durante una nueva sesión interactiva deben comprobarse en el próximo Play normal; no se presenta la compilación como una nueva prueba térmica.

## Entorno y observaciones

- Apple M4 Pro, 14 núcleos CPU, 20 núcleos GPU, 24 GB RAM. Unity 6000.3.5f2 **ARM64**, Metal; no se está ejecutando mediante Rosetta.
- Proceso observado: Unity Editor, PID 8085. La partida empezó la observación en turno del jefe, ronda 2; después avanzó a ronda 3, turno de Filippo Argenti. No se confirmó un bloqueo del combate.
- Game View maximizada, **1920×1080**, calidad Medium, VSync de calidad 0, HDR/MSAA de cámara desactivados. El presupuesto de resolución ya se cumple: Retina no explica una resolución excesiva del juego en esta sesión.
- Antes de instrumentar: Unity 177–193 % CPU; WindowServer aproximadamente 44 %. La GPU del sistema registró muestras de utilización de 48–74 %. Este contador es global y depende de la frecuencia de GPU; no equivale a vatios ni permite asignar todo el gasto al juego.
- `pmset -g therm` no informó advertencias térmicas registradas. No proporciona temperatura en grados. `powermetrics` exigió privilegios de administrador y no se ejecutó con privilegios. No se midieron temperatura, ventilador ni potencia.
- Swap usado al inicio: 0 MB. No hay evidencia de que el incidente inicial se deba a paginación.

## Mediciones del juego y del Editor

Se añadió temporalmente el componente **ya compilado** `GamePerformanceDiagnostics` al objeto runtime `FramePacingGovernor`, sin editar scripts ni reiniciar Play. Sesión de diagnóstico `c2e3950e`.

Las ventanas estables 3–5 registraron:

| Métrica | Resultado |
| --- | --- |
| Fase / ronda | PlayerAction / 3 |
| Actualizaciones reales | 30.00/s |
| Entrada detectada | 0 frames |
| Resolución / objetivo | 1920×1080 / 30 FPS |
| Update de scripts, promedio | 0.05–0.06 ms |
| PlayerLoop, promedio | 1.31–1.41 ms |
| Camera.Render, promedio | 0.40–0.41 ms de CPU |
| Dibujo instantáneo | 36 draw calls, 3,256 triángulos |

El contador de GPU reportó aproximadamente 25–29 ms, pero no se interpreta como tiempo exclusivo de sombreado: incluye las particularidades de presentación del Editor/Metal y requiere una captura específica de GPU. `renderThreadAvgMs=NA` significa dato no disponible. Los contadores propios de raycast/ticks estaban desactivados al añadir el componente directamente; sus ceros **no prueban ausencia de actividad**.

En una captura con el Profiler en modo Editor y Game visible, un intervalo de 33.31 ms contenía 19 ticks del Editor, una llamada a Update (0.03 ms) y una a LateUpdate (0.11 ms). `Semaphore.WaitForSignal` acumulaba 20.74 ms de espera y `GUIView.RepaintAll` 8.13 ms en nueve llamadas. La muestra nativa del proceso, tomada antes de abrir el Profiler, también muestra actividad considerable bajo `NativeWindowManager::ExecuteRepaintOnViews` / `GUIView::DoPaint` / `GUIMetalView`.

Esto distingue el trabajo de los scripts de los repintados y esperas; no atribuye los 33 ms completos a CPU activa. El Profiler añade coste y su captura no es un benchmark sin instrumentación.

La documentación de Unity confirma que `Application.targetFrameRate` afecta a Game View, mientras que el Editor tiene trabajo adicional. [Application.targetFrameRate](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Application-targetFrameRate.html), [perfil del Editor](https://docs.unity3d.com/6000.3/Documentation/Manual/profiling-edit-mode.html).

## Hipótesis comprobadas y descartadas

**Stats no quedó confirmado como causa.** Al ocultarlo por primera vez, CPU pasó de 175–187 % a 66–71 %. Al volver a mostrarlo permaneció baja, y posteriormente volvió a 177–189 % incluso con Stats oculto. La bajada no se reprodujo de forma aislada. No debe presentarse como una solución.

**Existe un gasto evitable adicional durante BossTurn.** `CombatFeedbackVfx.LateUpdate` solicita frecuencia activa mientras `_threat` o `_threatTarget` están activos; `CombatController.OnPhaseChanged` mantiene esa amenaza durante todo el turno del jefe. La viñeta estable impide bajar a 30 aunque no haya entrada. Se puede reservar 60 para su transición y animaciones transitorias. Este hallazgo **no explica por sí solo** el consumo alto medido después en PlayerAction a 30 FPS.

La investigación anterior, `Investigacion-rendimiento.md`, reconoce que sus pruebas se ejecutaron en Windows y que no midieron calentamiento de esta Mac. Su descripción del inventario de assets también corresponde a aquel momento: el proyecto actual ya contiene modelo de mapa y texturas importadas.

## Estado al terminar la primera intervención y evidencia

La partida quedó abierta, en ronda 3, Game maximizada y Stats oculto. No se modificaron scripts, reglas, resolución ni assets; no se pulsó Stop ni Pausa. Se retiró el componente de diagnóstico, se detuvo la grabación, se vació la captura en memoria y se cerró el Profiler. La captura temporal elevó la memoria del proceso a unos 4.8 GB; tras vaciarla bajó a unos 2.0 GB. El consumo final aún fue **177–188 % CPU**, de modo que no hay una corrección térmica verificada.

Evidencia local, excluida de Git por la carpeta Logs:

- [Muestra nativa del proceso](../../Logs/Performance/2026-09-10/unity-process-sample.txt).
- [Registro runtime completo](../../Logs/Performance/2026-09-10/runtime-diagnostics.txt).
- [Captura importable en Unity Profiler](../../Logs/Performance/2026-09-10/ProfilerCaptures/Descenso-al-Infierno_2026-09-10_22-38-57.data), aproximadamente 1.3 GB.

La investigación debe priorizar la carga de GPU y la presentación del Editor que persistan después de mantener activado VSync de Game View. La observación de la build en el otro equipo permite orientar ese trabajo; una comparación controlada del mismo contenido en un Player ARM64 a 1080p/30 FPS serviría para cuantificar la diferencia. Construirlo o recompilar durante esta partida no formó parte del diagnóstico en vivo. La corrección focal de la amenaza puede aplicarse después, pero no debe confundirse con haber resuelto el coste del Editor.
