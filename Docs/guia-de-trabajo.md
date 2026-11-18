# Guía de trabajo con el framework

Cómo trabajar día a día en Descenso al Infierno con Claude Code Game Studios:
qué hace cada pieza, el ciclo por ticket, los comandos, las rutinas y las trampas
conocidas. Complementa a `CLAUDE.md` (las reglas que la sesión carga sola), a
`README.md` (la verdad técnica del juego) y a `Docs/referencias-externas.md`
(Confluence y Jira).

## 1. La idea

El framework convierte a Claude Code en un estudio: **reglas** que se cargan solas
(`CLAUDE.md`, `.claude/rules/`), **agentes** especializados a los que la sesión delega
(49 roles; para este proyecto importan los de Unity, gameplay, diseño, QA y arte
técnico) y **skills**, procedimientos con pasos fijos que se lanzan con `/nombre`.
Francisco dirige: cada tarea sigue *pregunta → opciones → decisión → borrador →
aprobación*, y nada se commitea sin pedirlo.

Configuración vigente, en `project.yaml`:

- `rigor: minimal`: el único documento obligatorio es `design/game-brief.md`. No se
  exigen GDDs ni ADRs; los tests no son requisito de cierre, **salvo la captura de
  pantalla** de toda historia visual o de UI, que sí bloquea.
- `automation: guided`: las decisiones menores las toma la sesión y las nombra; las
  mayores (alcance, borrar archivos, cambiar esquemas) se preguntan siempre.
- `review_mode: solo`: sin revisiones multiagente automáticas; se piden con
  `/code-review`.

Se cambian con `/project-settings`.

## 2. La sesión

- **Abrir VS Code en la raíz del repo**, nunca en una subcarpeta: hooks, reglas y modo
  de permisos solo cargan desde ahí.
- **Al arrancar** aparece el bloque `=== Claude Code Game Studios — Session Context ===`
  con rama y commits. Si además dice `no python interpreter found`, Python no está en
  el PATH de esa ventana: cerrar VS Code por completo y volver a abrirlo.
- **Permisos**: la extensión de VS Code arranca en modo automático (las ediciones no
  esperan un clic). Para aprobar cada edición, poner
  `"claudeCode.initialPermissionMode": "default"` en los ajustes de usuario. En
  cualquier modo, la sesión muestra borradores de diseño antes de escribirlos.
- **Memoria entre sesiones**: el framework escribe
  `production/session-state/active.md` como checkpoint (historia en curso, siguiente
  paso) y es lo primero que se lee tras un `/clear` o una compactación de contexto.
  Aparte, la sesión guarda memoria propia (convenciones, hallazgos del entorno, claves
  de Jira) que se carga en cada arranque.
- **Hooks que actúan solos**: antes de leer (rechaza leer entero un documento de más
  de 40 KB: se va por secciones), antes de escribir (registro de entidades), después
  de escribir (valida JSON de datos), antes de un commit (bloquea JSON de datos
  inválido; avisa de valores numéricos incrustados en código y de TODOs sin dueño) y
  al cerrar (archiva el log). Un bloqueo siempre viene con su razón.

## 3. El ciclo por ticket

1. **Elegir el ticket** en el tablero de Jira (proyecto `DAI`, tablero 68) o preguntar
   "¿qué sigue?" (`/next-step` y el orden del backlog).
2. **Pedir la historia**: "lee DAI-N y crea la historia". La sesión lee el ticket (y
   la página de Confluence si se le da el link), propone criterios de aceptación y,
   aprobados, escribe `production/epics/<épico>/story-NNN-dai-N-<slug>.md` con la clave
   y el link. Para una tanda completa de un épico: `/create-stories <épico>`.
3. **Lanzar `/dev-story <ruta de la historia>`** (solo una persona puede escribirlo).
   Lee la historia y declara `Tier: workflow minimal`; implementa contra los
   criterios; al terminar corre el *parse check* de Unity en batch (`commands.smoke`),
   lanza o captura el juego para verlo, da una sola línea `Run result:`, reemplaza la
   sección `## Files` con lo que realmente tocó, pone la historia en progreso y
   escribe el checkpoint. Durante el proceso pregunta por decisiones mayores y pide
   permiso para escribir.
4. **Evidencia**: una historia Visual/Feel o UI necesita una captura **retenida** en
   `production/qa/evidence/` (y un `-evidence.md` con el visto bueno). Se toma en la
   Game View 16:9 (1600 × 900), o la sesión la captura en batch con Unity cerrado.
   Sin captura, `/story-done` no cierra.
5. **Lanzar `/story-done <ruta>`**: comprueba que la evidencia existe, que lo tocado
   coincide con `## Files`, y marca la historia como Done.
6. **Commit**: "haz el commit". Mensaje convencional (`feat:`, `fix:`, `chore:`,
   `docs:`, `test:`) con la clave `DAI-N` en el cuerpo. Si tocó `Scripts/Combat`,
   antes se corren los tests (Unity cerrado, un minuto).
7. **Jira**: "mueve DAI-N a Listo y comenta el commit".
8. **Docs**: si cambiaron reglas, balance o escena de entrada, se actualiza el README
   (regla 9 del README); si cambió el diseño, se refleja en Confluence.

Si el parse check falla, se corrigen los errores antes de seguir; si el *run* no se
ve bien, se dice tal cual, no se da por bueno.

## 4. Comandos por situación

| Situación | Comando | Quién |
|---|---|---|
| No sé qué sigue | `/next-step` | cualquiera |
| Nueva historia desde Jira | "crea la historia de DAI-N" / `/create-stories <épico>` | sesión / persona |
| Implementar | `/dev-story <ruta>` | **solo persona** |
| Cerrar | `/story-done <ruta>` | **solo persona** |
| Bug urgente en algo que ya funcionaba | `/hotfix` | **solo persona** |
| Reportar o analizar un bug | `/bug-report`; `/bug-triage` cuando se acumulen | cualquiera |
| Revisar código antes de commitear | `/code-review <archivos>` | cualquiera |
| Cambio de diseño pequeño (un número, una regla) | `/quick-design` | cualquiera |
| Balance de dados, ítems, jefes | `/balance-check` | cualquiera |
| Rendimiento | `/perf-profile` | cualquiera |
| ¿La build está sana antes de un playtest? | `/smoke-check` | cualquiera |
| Después de un playtest | `/playtest-report` | cualquiera |
| Cambiar un ajuste (rigor, automation…) | `/project-settings` | cualquiera |
| Deuda técnica | `/tech-debt` | cualquiera |
| ¿Se infló el alcance? / ¿Qué cortar para entregar? | `/scope-check` / `/cut` | cualquiera |
| Devlog, changelog | `/write-changelog`, `/patch-notes` | cualquiera |
| Feature que cruza varios sistemas | `/team-combat`, `/team-ui`, `/team-polish` | cualquiera (caro: varios agentes) |

Escribir `/` en el chat muestra la lista completa con su descripción.

## 5. Rutinas

- **Cada sesión**: abrir en la raíz, mirar el bloque de inicio y, si se retoma algo,
  "continúa con la historia del checkpoint".
- **Antes de cada commit de código**: tests en verde y, si se quiere, `/code-review`.
- **Antes de cada playtest o build**: `/smoke-check`.
- **Cada semana o cada 3-4 tickets**: `/next-step` y una mirada al tablero; si el
  backlog crece, `/scope-check`.
- **Al cerrar un épico o un hito**: `/retrospective` y `/write-changelog` (sirve para
  el devlog de la tesis).
- **Cada mes**: `/tech-debt` y comprobar que README y Confluence siguen de acuerdo.
- **Una vez, cuando convenga**: `/adopt`, el auditor de "lo que ya existe, ¿cumple?".
  Da un plan numerado; no es urgente.
- **Al cambiar de máquina**: en el Mac, `git pull`, aprobar el servidor `atlassian` y
  `/mcp` para iniciar sesión una vez; los comandos de Unity funcionan ahí por
  `Tools/unity-editor.sh`.

## 6. Qué esperar de la sesión

- Pregunta antes de decisiones mayores y muestra borradores de diseño, historias y
  mensajes de commit antes de escribirlos; las decisiones menores las toma y las nombra.
- Verifica, no supone: corre tests, parse checks y capturas, y reporta el resultado
  tal cual (si falla, lo dice con la salida).
- Lee Jira y Confluence directamente: basta la clave o el link.
- No puede lanzar `/dev-story`, `/story-done`, `/hotfix` ni `/day-one-patch`: están
  marcados para que solo los escriba una persona.
- No hace commit ni push sin que se pida; `push --force` y `reset --hard` están
  prohibidos por configuración.
- Con Unity abierto no puede correr nada en batch (tests, smoke, capturas): pedirá
  cerrarlo, o trabajará sobre una copia espejo del proyecto.
- Los `team-*` lanzan varios agentes y cuestan mucho más; solo cuando se piden para
  algo que cruza sistemas.

## 7. Qué pedir (frases que funcionan)

"Qué sigue" · "Lee DAI-12 y crea la historia" · "Resume la página de Confluence X" ·
"Revisa el código que cambió `/dev-story`" · "Corre los tests" · "Toma la captura de
evidencia" · "Haz el commit" · "Mueve DAI-6 a Listo y comenta el commit" · "Actualiza
el README con la regla nueva" · "Explícame qué hace la skill `/cut`" · "Guarda esto en
memoria" (para una convención nueva).

## 8. Trampas conocidas

- **Unity abierto** = batch falla con exit 1 y un log de 3 KB. Cerrarlo antes de
  `/dev-story`, `/smoke-check` o los tests.
- **Archivos grandes**: el README pesa 84 KB y se lee por secciones; pedir una
  sección, no el archivo entero.
- **Builders del editor**: pueden deshacer composiciones manuales; el sistema de
  archivos no distingue mayúsculas (`Vfx` frente a `VFX`). Tras cualquier builder,
  `git status` no debe mostrar assets modificados que no se querían tocar.
- **`.meta`**: todo asset nuevo lleva su `.meta` al commit; Unity los genera al
  importar (una corrida en batch basta).
- **Skills con modelo fijado**: algunas skills escritas por la persona corren en un
  modelo distinto al de la sesión (puede costar más); ver `.claude/docs/model-tiers.md`.
- **Contexto**: en sesiones largas el contexto se compacta solo; el checkpoint y la
  memoria cubren el hueco, pero conviene cerrar una historia por sesión.

## 9. Tests

43 tests EditMode (NUnit) en `Assets/Tests/EditMode/Editor/`, deterministas y sin
escena. Se corren con Unity cerrado:

```
bash Tools/unity-editor.sh -batchmode -runTests -projectPath . -testPlatform EditMode -testResults test-results/editmode.xml
```

o desde *Window > General > Test Runner > EditMode*. Los tests nuevos van junto a los
existentes; `CombatTestKit` tiene los helpers (tablero vacío, azar fijo, jugar rondas
enteras). El porqué de la subcarpeta `Editor` está en `CLAUDE.md`, bullet "Pruebas".
