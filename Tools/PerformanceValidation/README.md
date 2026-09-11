# Validación de rendimiento

Desde PowerShell, en la raíz del repositorio:

```powershell
./Tools/PerformanceValidation/Run.ps1
```

Para validar las reglas y el recorrido de Cañón de cristal por la UI sin ejecutar las mediciones de FPS en reposo (sensibles al movimiento del ratón durante la prueba): `./Tools/PerformanceValidation/Run.ps1 -CannonOnly`.

Para sobrecuración y Botas ligeras: `./Tools/PerformanceValidation/Run.ps1 -PlayerRulesOnly`. Comprueba curaciones acumuladas, daño normal/verdadero y escudo, muerte/protección, desbordamiento numérico, Amor Dorado y Restauración en sesiones de semilla y físicas, y persistencia entre turnos/rondas. Comprueba la placa real `30/12`, el relleno verde y su rastro durante cinco transiciones de vida. Recorre mover → atacar → carta Botas ligeras → confirmación → objetivo → movimiento adicional → terminar turno, usando el tablero y los controles reales; el resultado del ataque se fija mediante el callback de la sesión para aislar esta regla de la aleatoriedad física. Las validaciones de dominio también cubren botas antes/después de actuar, con/sin movimiento previo, cancelación, cadenas, consumo, expiración y ausencia de una segunda acción principal. Cañón + Un paso atrás verifica ahora 99 + 10 = 109/100.

Para reproducir el bloqueo de recompensa tras regenerar casillas: `./Tools/PerformanceValidation/Run.ps1 -RewardsOnly`. Usa el tablero, el adaptador, los VFX y las cartas/botón de recompensa reales. Cruza los umbrales de 80 %, 60 %, 40 % y 20 % en ronda 4, espera la transformación y seis casillas nuevas, comprueba que la UI reaparece sin otra interacción, elige los cuatro objetos en orden y comienza el siguiente turno. También verifica que la herramienta de Game configura 1920 × 1080 y Play Maximized en Unity 6000.3.5f2.

`DisplayProbe.cs` se copia a `Assets` solo para validar una **compilación temporal de escritorio**. Compilar con `PerformanceBatch.BuildPlayer` y ejecutar con `-descenso-validate-display`; repetir con `-screen-fullscreen 0` y con `-descenso-native-resolution`. El probe verifica arranque, alternancia de ventana/pantalla completa, resolución, límite configurado de FPS y raycast de UI; guarda `display-fullscreen.png` (o `display-native.png`) junto al ejecutable y sale automáticamente. Solo en esta prueba se activa `runInBackground` para que pueda finalizar sin foco. No es una prueba térmica ni de latencia de presentación.

Usa Unity 6000.3.5f2. Se puede pasar otra ubicación del ejecutable con `-UnityEditor`. El script crea una copia nueva en `.utmp`, ejecuta Unity sin abrir ventanas y conserva registros y capturas. No modifica la escena abierta ni elimina copias anteriores. Requiere la licencia de Unity disponible y una GPU; no usar `-nographics` para la prueba visual.

Las fuentes C# de los probes se copian a `Assets` **solo en la copia temporal**. No forman parte del juego distribuido. El corredor ejecuta las validaciones de reglas, jefe y 108 tiradas físicas, y después prueba los límites efectivos, foco, pausa, geometría VFX vacía, tintes, cadenas, ataque con dados y 10d10. Comprueba Cañón de cristal desde la UI: diez caras suman 53, la carta Sello del oscuro permite duplicar a 106, tanto la confirmación como el resultado muestran 15 de daño, y el jefe pierde exactamente 15 PV. También fuerza una tirada fallida para comprobar que espera el botón de reintento, conserva los modificadores y entrega el resultado una sola vez. El contador de la prueba mide actualizaciones del PlayerLoop; no mide temperatura, energía ni fotogramas presentados por el monitor.

El diagnóstico normal debe estar apagado (menú **Tools → Descenso al Infierno → Rendimiento → Registrar diagnóstico al iniciar Play**, variable `DESCENSO_PERF` sin establecer). La prueba verifica expresamente que no se cree en una sesión normal. Los límites de frecuencia se verifican con tolerancia para la planificación del editor; las capturas se toman a **1920 × 1080** fuera de las ventanas de medición.

En macOS también se puede preparar esa misma copia, colocar `PerformanceProbe.cs` y `OverhealValidation.cs` en `Assets`, `PerformanceBatch.cs` en `Assets/Editor` y ejecutar el binario de Unity con `-batchmode -projectPath <copia> -executeMethod PerformanceBatch.Begin -logFile <registro>`. El script PowerShell incluido está destinado a Windows. Para medir el comportamiento real de Game View y el consumo en la Mac, seguir [el informe](../../Docs/Performance/Investigacion-rendimiento.md).
