# Enviar un build de macOS desde Windows

El proyecto usa Unity 6000.3.5f2. Para una Mac M4, crear un perfil **macOS**, seleccionar **Apple silicon**, **Mono**, dejar **Create Xcode Project** y **Development Build** desactivados, e incluir `Assets/DescensoCartas3D/Scenes/MesaAuto.unity`. **Intel 64-bit + Apple silicon** también sirve si se necesita un ejecutable universal. IL2CPP para macOS requiere compilar en macOS.

1. En **File → Build Profiles**, activar el perfil de macOS con **Switch Profile**.
2. Pulsar **Build** y guardar la aplicación dentro de `Builds/Mac`.
3. Al terminar un build de macOS desde Windows, `MacBuildPackaging` crea automáticamente un ZIP junto a la `.app`, con nombre `Nombre-macOS-fecha-hora.zip`. La consola muestra su ruta.
4. Enviar **ese ZIP directamente**. El destinatario lo descomprime con Finder y abre la app.

Para empaquetar una `.app` ya compilada, usar **Tools → Descenso al Infierno → Build → Empaquetar app macOS para enviar**, seleccionar la carpeta `.app` completa y enviar el ZIP que se muestra en el Explorador.

El empaquetador asigna permisos Unix `0755` a carpetas, ejecutables Mach-O y scripts, y `0644` a los datos. También escribe el identificador de creador Unix en cada entrada ZIP: poner únicamente los atributos de ejecución en un ZIP marcado como DOS no basta para que un descompresor los interprete correctamente. Se conserva la aplicación completa, incluidas las carpetas vacías y los recursos de firma; no se modifica el contenido de sus archivos. No requiere Python, WSL ni comandos en la Mac. No volver a extraer y comprimir la app con el compresor de Windows, porque se podrían perder estos metadatos.

Está destinado a apps creadas en Windows. Si encuentra enlaces simbólicos o puntos de reanálisis, detiene el empaquetado en lugar de seguirlos o alterar la estructura de frameworks. Para apps creadas en macOS que contienen esos enlaces, usar el empaquetador nativo de macOS.

## Permisos y Gatekeeper

Este cambio corrige los permisos del paquete. **No es una firma Developer ID ni una notarización**, y no garantiza que Gatekeeper permita abrir una descarga sin confirmación. Unity incorpora una firma básica a sus builds, pero la distribución identificada requiere un certificado Developer ID y notarización. Si macOS muestra que no puede verificar al desarrollador, el destinatario puede autorizar una app de confianza desde **Configuración del Sistema → Privacidad y seguridad → Abrir de todos modos**. Para distribuir sin esa excepción, preparar firma y notarización con las credenciales del desarrollador, mediante herramientas de Apple o un servicio de compilación para Mac.

Un mensaje genérico de que la app no se puede abrir no identifica por sí solo la causa. Si persiste con el ZIP generado aquí, recoger el texto completo del aviso y el registro de ejecución en la Mac antes de atribuirlo a permisos o firma.

## Validación del empaquetador

Copiar `Tools/MacBuild/PackageValidation.cs` a `Assets/Editor` de una copia aislada y ejecutar Unity con `-batchmode -projectPath "ruta de la copia" -executeMethod PackageValidation.Run -logFile "registro.log"`. Comprueba permisos de ejecución/datos, nombres Unicode, carpetas vacías, contenido y el identificador Unix tanto en ZIP normal como en ZIP64 con 65 536 entradas. Sale con código 0 únicamente si pasa todo.

Además, se generó un build real de Apple silicon desde Windows: se comprobó la cabecera ARM64 de su ejecutable, se compararon por SHA-256 los 148 archivos de la app contra el ZIP y se verificaron sus permisos con `tar -tvf`. Esto valida la compilación y el archivo de distribución; no sustituye una prueba de arranque en la Mac del destinatario ni verifica su decisión de Gatekeeper.

## Referencias

- [Unity: generar una aplicación para macOS, arquitecturas y permisos al compilar desde Windows](https://docs.unity3d.com/6000.3/Documentation/Manual/macos-building.html).
- [Unity: requisitos de plataforma de IL2CPP](https://docs.unity3d.com/6000.3/Documentation/Manual/il2cpp-introduction.html).
- [Unity: firma de código y Developer ID](https://docs.unity3d.com/6000.3/Documentation/Manual/macoscodesigning.html).
- [Apple: abrir apps de forma segura](https://support.apple.com/es-mx/102445).
- [PKWARE: especificación ZIP, directorio central e identificador de creador](https://pkware.cachefly.net/webdocs/casestudies/APPNOTE.TXT).
