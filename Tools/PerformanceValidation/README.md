# Validación de rendimiento

Desde PowerShell, en la raíz del repositorio:

```powershell
./Tools/PerformanceValidation/Run.ps1
```

Para validar las reglas y el recorrido de Cañón de cristal por la UI sin ejecutar las mediciones de FPS en reposo (sensibles al movimiento del ratón durante la prueba): `./Tools/PerformanceValidation/Run.ps1 -CannonOnly`.

Usa Unity 6000.3.5f2. Se puede pasar otra ubicación del ejecutable con `-UnityEditor`. El script crea una copia nueva en `.utmp`, ejecuta Unity sin abrir ventanas y conserva registros y capturas. No modifica la escena abierta ni elimina copias anteriores. Requiere la licencia de Unity disponible y una GPU; no usar `-nographics` para la prueba visual.

Las dos fuentes C# se copian a `Assets` **solo en la copia temporal**. No forman parte del juego distribuido. El corredor ejecuta las validaciones de reglas, jefe y 108 tiradas físicas, y después prueba los límites efectivos, foco, pausa, geometría VFX vacía, tintes, cadenas, ataque con dados y 10d10. Comprueba Cañón de cristal desde la UI: diez caras suman 53, la carta Sello del oscuro permite duplicar a 106, tanto la confirmación como el resultado muestran 15 de daño, y el jefe pierde exactamente 15 PV. También fuerza una tirada fallida para comprobar que espera el botón de reintento, conserva los modificadores y entrega el resultado una sola vez. El contador de la prueba mide actualizaciones del PlayerLoop; no mide temperatura, energía ni fotogramas presentados por el monitor.

El diagnóstico normal debe estar apagado (menú **Tools → Descenso al Infierno → Rendimiento → Registrar diagnóstico al iniciar Play**, variable `DESCENSO_PERF` sin establecer). La prueba verifica expresamente que no se cree en una sesión normal. Los límites de frecuencia se verifican con tolerancia para la planificación del editor; las capturas se toman a **1920 × 1080** fuera de las ventanas de medición.

En macOS también se puede preparar esa misma copia, colocar `PerformanceProbe.cs` en `Assets`, `PerformanceBatch.cs` en `Assets/Editor` y ejecutar el binario de Unity con `-batchmode -projectPath <copia> -executeMethod PerformanceBatch.Begin -logFile <registro>`. El script PowerShell incluido está destinado a Windows. Para medir el comportamiento real de Game View y el consumo en la Mac, seguir [el informe](../../Docs/Performance/Investigacion-rendimiento.md).
